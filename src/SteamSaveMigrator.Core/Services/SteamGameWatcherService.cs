using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using SteamSaveMigrator.Core.Models;

namespace SteamSaveMigrator.Core.Services;

/// <summary>
/// Monitor em segundo plano que vigia jogos da Steam em execução e dispara backups automáticos
/// (locais e na nuvem Google Drive) assim que o jogo é fechado.
/// </summary>
[SupportedOSPlatform("windows")]
public class SteamGameWatcherService : IDisposable
{
    private readonly SteamSaveMigratorEngine _engine;
    private readonly IGoogleDriveService _driveService;
    private readonly GameWatcherConfig _config;

    private readonly HashSet<uint> _currentlyRunningAppIds = new();
    private readonly ConcurrentDictionary<uint, string> _lastSaveSnapshotHashes = new();
    private readonly ConcurrentDictionary<uint, DateTime> _gameStartTimesUtc = new();
    private readonly ConcurrentDictionary<uint, DateTime> _recentlyRestoredAtUtc = new();
    private CancellationTokenSource? _watcherCts;
    private Task? _watcherTask;
    private bool _isDisposed;

    /// <summary>
    /// Duração mínima (em segundos) de uma sessão pós-restauração antes de voltar a gerar backups automáticos.
    /// </summary>
    public int PostRestoreMinSessionSeconds { get; set; } = 90;

    /// <summary>
    /// Marca um jogo como recém-restaurado para evitar geração imediata de backups redundantes ao testar o save.
    /// </summary>
    public void MarkGameRecentlyRestored(uint appId, string? snapshotHash = null)
    {
        if (appId == 0) return;

        var now = DateTime.UtcNow;
        foreach (var kvp in _recentlyRestoredAtUtc)
        {
            if (now - kvp.Value > TimeSpan.FromHours(2))
            {
                _recentlyRestoredAtUtc.TryRemove(kvp.Key, out _);
            }
        }

        _recentlyRestoredAtUtc[appId] = now;
        if (!string.IsNullOrWhiteSpace(snapshotHash))
        {
            _lastSaveSnapshotHashes[appId] = snapshotHash;
        }
    }

    /// <summary>
    /// Calcula um hash SHA-256 determinístico do conjunto de arquivos de save do jogo (ignorando metadados da Steam).
    /// </summary>
    public static string ComputeSaveSnapshotHash(SteamGame? scannedGame)
    {
        if (scannedGame?.DetectedSaveLocations == null) return string.Empty;

        try
        {
            var files = scannedGame.DetectedSaveLocations
                .Where(loc => loc.Exists && loc.Files != null)
                .SelectMany(loc => loc.Files)
                .Where(f => !string.IsNullOrWhiteSpace(f.FullPath) && File.Exists(f.FullPath))
                .Where(f =>
                {
                    var name = Path.GetFileName(f.FullPath);
                    return !name.Equals("remotecache.vdf", StringComparison.OrdinalIgnoreCase)
                        && !name.Equals("steam_autocloud.vdf", StringComparison.OrdinalIgnoreCase);
                })
                .GroupBy(f => Path.GetFullPath(f.FullPath), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(f => Path.GetFullPath(f.FullPath), StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (files.Count == 0) return string.Empty;

            using var masterSha = SHA256.Create();
            foreach (var file in files)
            {
                var normalized = Path.GetFullPath(file.FullPath);
                var fileNameBytes = Encoding.UTF8.GetBytes(Path.GetFileName(normalized).ToLowerInvariant());
                masterSha.TransformBlock(fileNameBytes, 0, fileNameBytes.Length, null, 0);

                var fi = new FileInfo(normalized);
                var lenBytes = BitConverter.GetBytes(fi.Length);
                masterSha.TransformBlock(lenBytes, 0, lenBytes.Length, null, 0);

                using var fileSha = SHA256.Create();
                using var fs = new FileStream(normalized, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var hash = fileSha.ComputeHash(fs);
                masterSha.TransformBlock(hash, 0, hash.Length, null, 0);
            }

            masterSha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(masterSha.Hash ?? Array.Empty<byte>()).ToLowerInvariant();
        }
        catch
        {
            return string.Empty;
        }
    }

    public event Action<GameWatcherEvent>? OnWatcherEvent;

    public bool IsWatching => _watcherTask != null && !_watcherTask.IsCompleted;
    public IReadOnlyCollection<uint> RunningAppIds => _currentlyRunningAppIds.ToList();
    public GameWatcherConfig Config => _config;

    public SteamGameWatcherService(
        SteamSaveMigratorEngine engine,
        IGoogleDriveService driveService,
        GameWatcherConfig? config = null)
    {
        _engine = engine;
        _driveService = driveService;
        _config = config ?? new GameWatcherConfig();

        if (string.IsNullOrWhiteSpace(_config.LocalBackupOutputDir))
        {
            _config.LocalBackupOutputDir = Path.Combine(Environment.CurrentDirectory, "backups");
        }
    }

    /// <summary>
    /// Atualiza em tempo de execução o diretório de destino onde os backups automáticos são gravados.
    /// </summary>
    public void UpdateOutputDir(string newOutputDir)
    {
        if (string.IsNullOrWhiteSpace(newOutputDir)) return;

        _config.LocalBackupOutputDir = newOutputDir;
        try
        {
            if (!Directory.Exists(newOutputDir))
            {
                Directory.CreateDirectory(newOutputDir);
            }
        }
        catch { }
    }

    /// <summary>
    /// Inicia o monitoramento em segundo plano.
    /// </summary>
    public void Start()
    {
        if (IsWatching) return;

        _watcherCts = new CancellationTokenSource();
        _watcherTask = Task.Run(() => WatcherLoopAsync(_watcherCts.Token));
    }

    /// <summary>
    /// Interrompe o monitoramento em segundo plano.
    /// </summary>
    public async Task StopAsync()
    {
        if (_watcherCts != null)
        {
            _watcherCts.Cancel();
            if (_watcherTask != null)
            {
                try
                {
                    await _watcherTask;
                }
                catch (OperationCanceledException)
                {
                    // Esperado
                }
            }
            _watcherCts.Dispose();
            _watcherCts = null;
            _watcherTask = null;
        }

        _currentlyRunningAppIds.Clear();
    }

    private async Task WatcherLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var installedGames = _engine.GetInstalledGames();
                var activeAppIds = DetectRunningAppIds(installedGames);

                // Detecta jogos que acabaram de abrir
                foreach (var appId in activeAppIds)
                {
                    if (!_currentlyRunningAppIds.Contains(appId))
                    {
                        _currentlyRunningAppIds.Add(appId);
                        _gameStartTimesUtc[appId] = DateTime.UtcNow;
                        var game = installedGames.FirstOrDefault(g => g.AppId == appId);
                        if (game != null)
                        {
                            Notify(new GameWatcherEvent
                            {
                                Type = GameWatcherEventType.GameStarted,
                                Game = game,
                                Message = $"Jogo iniciado: {game.Name} (AppID: {game.AppId})"
                            });
                        }
                    }
                }

                // Detecta jogos que fecharam
                var closedAppIds = _currentlyRunningAppIds.Where(id => !activeAppIds.Contains(id)).ToList();
                foreach (var closedAppId in closedAppIds)
                {
                    _currentlyRunningAppIds.Remove(closedAppId);
                    var game = installedGames.FirstOrDefault(g => g.AppId == closedAppId);
                    if (game != null)
                    {
                        Notify(new GameWatcherEvent
                        {
                            Type = GameWatcherEventType.GameExited,
                            Game = game,
                            Message = $"Jogo fechado: {game.Name} (AppID: {game.AppId})"
                        });

                        // Se configurado para backup automático ao fechar
                        if (_config.AutoBackupOnGameExit)
                        {
                            _ = Task.Run(() => HandleGameExitedBackupAsync(game, cancellationToken), cancellationToken);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Erro no ciclo de polling
                Debug.WriteLine($"Erro no WatcherLoop: {ex.Message}");
            }

            var delayMs = Math.Max(1000, _config.PollIntervalSeconds * 1000);
            await Task.Delay(delayMs, cancellationToken);
        }
    }

    internal async Task HandleGameExitedBackupAsync(SteamGame game, CancellationToken cancellationToken = default)
    {
        try
        {
            // Aguarda alguns segundos para o jogo terminar de gravar os saves no disco
            if (_config.PostExitDelaySeconds > 0)
            {
                await Task.Delay(_config.PostExitDelaySeconds * 1000, cancellationToken);
            }

            Notify(new GameWatcherEvent
            {
                Type = GameWatcherEventType.BackupStarted,
                Game = game,
                Message = $"Iniciando backup automático de {game.Name}..."
            });

            // Escaneia os saves mais recentes do jogo
            var scannedGame = _engine.ScanSavesForGame(game);
            if (!scannedGame.HasSaves && game.HasSaves)
            {
                scannedGame = game;
            }

            if (!scannedGame.HasSaves)
            {
                Notify(new GameWatcherEvent
                {
                    Type = GameWatcherEventType.BackupCompleted,
                    Game = game,
                    Message = $"Nenhum save local encontrado para {game.Name}.",
                    Success = false
                });
                return;
            }

            var currentHash = ComputeSaveSnapshotHash(scannedGame);
            double? sessionSeconds = null;
            if (_gameStartTimesUtc.TryRemove(game.AppId, out var startedAt))
            {
                sessionSeconds = (DateTime.UtcNow - startedAt).TotalSeconds;
            }

            if (_recentlyRestoredAtUtc.TryGetValue(game.AppId, out var restoredAt))
            {
                if (DateTime.UtcNow - restoredAt > TimeSpan.FromHours(2))
                {
                    _recentlyRestoredAtUtc.TryRemove(game.AppId, out _);
                }
                else
                {
                    bool isShortSession = !sessionSeconds.HasValue || sessionSeconds.Value < PostRestoreMinSessionSeconds;
                    bool isSameSnapshot = !string.IsNullOrEmpty(currentHash)
                        && _lastSaveSnapshotHashes.TryGetValue(game.AppId, out var restoredHash)
                        && string.Equals(restoredHash, currentHash, StringComparison.Ordinal);

                    if (isShortSession || isSameSnapshot)
                    {
                        Notify(new GameWatcherEvent
                        {
                            Type = GameWatcherEventType.BackupCompleted,
                            Game = game,
                            Message = $"⏭️ Backup automático ignorado para {game.Name}: teste pós-restauração sem novo progresso real.",
                            Success = true
                        });
                        return;
                    }

                    _recentlyRestoredAtUtc.TryRemove(game.AppId, out _);
                }
            }

            if (!string.IsNullOrEmpty(currentHash)
                && _lastSaveSnapshotHashes.TryGetValue(game.AppId, out var lastHash)
                && string.Equals(lastHash, currentHash, StringComparison.Ordinal))
            {
                Notify(new GameWatcherEvent
                {
                    Type = GameWatcherEventType.BackupCompleted,
                    Game = game,
                    Message = $"⏭️ Backup automático ignorado para {game.Name}: nenhuma alteração nos arquivos de save desde o último backup.",
                    Success = true
                });
                return;
            }

            if (!Directory.Exists(_config.LocalBackupOutputDir))
            {
                Directory.CreateDirectory(_config.LocalBackupOutputDir);
            }

            var sanitizedGameName = string.Join("_", game.Name.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            var zipFileName = $"{sanitizedGameName}_{game.AppId}_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
            var localZipPath = Path.Combine(_config.LocalBackupOutputDir, zipFileName);

            // Cria o backup local (.zip)
            var generatedZip = await _engine.BackupGameAsync(
                scannedGame,
                localZipPath,
                cancellationToken: cancellationToken);

            if (!string.IsNullOrEmpty(currentHash))
            {
                _lastSaveSnapshotHashes[game.AppId] = currentHash;
            }

            Notify(new GameWatcherEvent
            {
                Type = GameWatcherEventType.BackupCompleted,
                Game = game,
                LocalZipPath = generatedZip,
                Message = $"Backup local salvo: {Path.GetFileName(generatedZip)}"
            });

            // Envia para o Google Drive se configurado e autenticado
            if (_config.AutoUploadToGoogleDrive)
            {
                var isAuth = await _driveService.IsAuthenticatedAsync(cancellationToken);
                if (isAuth)
                {
                    Notify(new GameWatcherEvent
                    {
                        Type = GameWatcherEventType.CloudUploadStarted,
                        Game = game,
                        LocalZipPath = generatedZip,
                        Message = $"Fazendo upload do save de {game.Name} para o Google Drive..."
                    });

                    var manifest = await _engine.ReadBackupManifestAsync(generatedZip, cancellationToken);
                    var persona = manifest?.SourceSteamPersonaName ?? _engine.SteamInfo.ActiveAccount?.PersonaName;
                    var id3 = manifest?.SourceSteamId3 ?? _engine.SteamInfo.ActiveAccount?.SteamId3;
                    var id64 = manifest?.SourceSteamId64 ?? _engine.SteamInfo.ActiveAccount?.SteamId64;
                    var user = manifest?.SourceUsername ?? Environment.UserName;

                    var cloudBackup = await _driveService.UploadBackupAsync(
                        generatedZip,
                        game.Name,
                        game.AppId,
                        sourceSteamPersona: persona,
                        sourceSteamId3: id3,
                        sourceSteamId64: id64,
                        sourceUsername: user,
                        cancellationToken: cancellationToken);

                    Notify(new GameWatcherEvent
                    {
                        Type = GameWatcherEventType.CloudUploadCompleted,
                        Game = game,
                        LocalZipPath = generatedZip,
                        CloudBackup = cloudBackup,
                        Message = $"✅ Backup de {game.Name} salvo no Google Drive com sucesso!"
                    });
                }
                else
                {
                    Notify(new GameWatcherEvent
                    {
                        Type = GameWatcherEventType.Error,
                        Game = game,
                        Message = "Google Drive não autenticado. O backup foi salvo localmente.",
                        Success = false
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Notify(new GameWatcherEvent
            {
                Type = GameWatcherEventType.Error,
                Game = game,
                Message = $"Erro no backup automático pós-fechamento: {ex.Message}",
                Success = false
            });
        }
    }

    /// <summary>
    /// Detecta os AppIDs dos jogos em execução utilizando registro da Steam e processos do sistema.
    /// </summary>
    public HashSet<uint> DetectRunningAppIds(List<SteamGame> installedGames)
    {
        var result = new HashSet<uint>();

        // 1. Método via Registro do Windows (HKCU\Software\Valve\Steam\Apps)
        try
        {
            using var appsKey = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps");
            if (appsKey != null)
            {
                foreach (var subKeyName in appsKey.GetSubKeyNames())
                {
                    if (uint.TryParse(subKeyName, out var appId))
                    {
                        using var appKey = appsKey.OpenSubKey(subKeyName);
                        var runningVal = appKey?.GetValue("Running");
                        if (runningVal is int intVal && intVal == 1)
                        {
                            result.Add(appId);
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore
        }

        // 2. Método complementar: checagem de processos com executáveis dentro da pasta dos jogos
        try
        {
            var processes = Process.GetProcesses();
            var gameInstallDirs = installedGames
                .Where(g => !string.IsNullOrWhiteSpace(g.InstallDir) && Directory.Exists(g.InstallDir))
                .Select(g => new { g.AppId, InstallDir = g.InstallDir.TrimEnd('\\', '/') + "\\" })
                .ToList();

            foreach (var proc in processes)
            {
                try
                {
                    // Alguns processos do sistema recusam acesso ao MainModule
                    string? modulePath = null;
                    try
                    {
                        modulePath = proc.MainModule?.FileName;
                    }
                    catch
                    {
                        // Acesso negado para processos do sistema
                    }

                    if (!string.IsNullOrWhiteSpace(modulePath))
                    {
                        foreach (var g in gameInstallDirs)
                        {
                            if (modulePath.StartsWith(g.InstallDir, StringComparison.OrdinalIgnoreCase))
                            {
                                result.Add(g.AppId);
                            }
                        }
                    }
                }
                catch
                {
                    // Processo finalizado ou inacessível
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
            // Ignore
        }

        return result;
    }

    private void Notify(GameWatcherEvent ev)
    {
        OnWatcherEvent?.Invoke(ev);
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _watcherCts?.Cancel();
        _watcherCts?.Dispose();
    }
}
