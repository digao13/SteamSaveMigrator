using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SteamSaveMigrator.Core.Models;
using SteamSaveMigrator.Core.Utils;

namespace SteamSaveMigrator.Core.Services;

/// <summary>
/// Serviço responsável por inspecionar, fazer backup manual e restaurar dados sensíveis
/// da instalação da Steam (userdata, config, manifestos e personalizações) para formatação ou migração.
/// </summary>
public static class SteamInstallationBackupService
{
    public const string ManifestFileName = "steam_backup_manifest.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly string[] CustomizationFolders = { "skins", "controller_base" };
    private static readonly string[] CustomizationFiles = { "steam.cfg" };

    /// <summary>
    /// Verifica se o processo principal da Steam está em execução no momento.
    /// </summary>
    public static bool IsSteamRunning()
    {
        try
        {
            return Process.GetProcessesByName("steam").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Inspeciona os diretórios e arquivos importantes dentro da instalação da Steam informada.
    /// </summary>
    public static List<SteamDataItem> InspectSteamData(string? steamPath)
    {
        var items = new List<SteamDataItem>();
        var hasValidRoot = !string.IsNullOrWhiteSpace(steamPath) && Directory.Exists(steamPath);

        // 1. userdata
        var userdataPath = hasValidRoot ? Path.Combine(steamPath!, "userdata") : string.Empty;
        var userdataStats = hasValidRoot ? MeasureDirectory(userdataPath) : (Exists: false, FileCount: 0, SizeBytes: 0L);
        items.Add(new SteamDataItem
        {
            Key = "userdata",
            DisplayName = "Pasta userdata (Saves locais, Cloud, Controles e Atalhos)",
            Description = "Contém saves locais, capturas de tela, configurações de controle, categorias e atalhos não-Steam de cada conta.",
            RelativePath = "userdata",
            Exists = userdataStats.Exists,
            FileCount = userdataStats.FileCount,
            SizeBytes = userdataStats.SizeBytes,
            IsRecommended = true,
            IsSelected = true
        });

        // 2. config
        var configPath = hasValidRoot ? Path.Combine(steamPath!, "config") : string.Empty;
        var configStats = hasValidRoot ? MeasureDirectory(configPath) : (Exists: false, FileCount: 0, SizeBytes: 0L);
        items.Add(new SteamDataItem
        {
            Key = "config",
            DisplayName = "Pasta config (Contas salvas, Bibliotecas e Preferências)",
            Description = "Contém loginusers.vdf, libraryfolders.vdf, config.vdf e configurações globais da instalação.",
            RelativePath = "config",
            Exists = configStats.Exists,
            FileCount = configStats.FileCount,
            SizeBytes = configStats.SizeBytes,
            IsRecommended = true,
            IsSelected = true
        });

        // 3. appmanifests
        var appManifestStats = hasValidRoot ? MeasureAppManifests(steamPath!) : (Exists: false, FileCount: 0, SizeBytes: 0L);
        items.Add(new SteamDataItem
        {
            Key = "appmanifests",
            DisplayName = "Manifestos de Jogos (steamapps\\appmanifest_*.acf)",
            Description = "Ajuda a Steam a reconhecer imediatamente jogos já instalados em outros discos após formatar o Windows.",
            RelativePath = "steamapps\\appmanifest_*.acf",
            Exists = appManifestStats.Exists,
            FileCount = appManifestStats.FileCount,
            SizeBytes = appManifestStats.SizeBytes,
            IsRecommended = false,
            IsSelected = false
        });

        // 4. customization
        var customStats = hasValidRoot ? MeasureCustomization(steamPath!) : (Exists: false, FileCount: 0, SizeBytes: 0L);
        items.Add(new SteamDataItem
        {
            Key = "customization",
            DisplayName = "Personalizações (skins, controller_base e steam.cfg)",
            Description = "Skins customizadas, layouts base de controle e arquivo steam.cfg da instalação.",
            RelativePath = "skins / controller_base / steam.cfg",
            Exists = customStats.Exists,
            FileCount = customStats.FileCount,
            SizeBytes = customStats.SizeBytes,
            IsRecommended = false,
            IsSelected = false
        });

        return items;
    }

    /// <summary>
    /// Cria um backup ZIP manual dos itens selecionados da instalação da Steam.
    /// </summary>
    public static Task<SteamDataOperationResult> CreateBackupAsync(
        string steamPath,
        IEnumerable<string> selectedKeys,
        string outputDirectory,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return CreateBackupInternalAsync(
            steamPath,
            selectedKeys,
            outputDirectory,
            filePrefix: "SteamDataBackup",
            progress,
            cancellationToken);
    }

    private static async Task<SteamDataOperationResult> CreateBackupInternalAsync(
        string steamPath,
        IEnumerable<string> selectedKeys,
        string outputDirectory,
        string filePrefix,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var result = new SteamDataOperationResult();

        if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
        {
            result.Message = "A pasta de instalação da Steam não foi encontrada.";
            return result;
        }

        var keys = selectedKeys?
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (keys.Count == 0)
        {
            result.Message = "Selecione ao menos um item para fazer backup.";
            return result;
        }

        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            result.Message = "Diretório de saída inválido para o backup.";
            return result;
        }

        return await Task.Run(() =>
        {
            Directory.CreateDirectory(outputDirectory);

            var fullSteamPath = Path.GetFullPath(steamPath);
            var filesToArchive = CollectFilesForKeys(fullSteamPath, keys);

            if (filesToArchive.Count == 0)
            {
                result.Message = "Nenhum arquivo encontrado nos itens selecionados para backup.";
                return result;
            }

            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var zipPath = Path.Combine(outputDirectory, $"{filePrefix}_{timestamp}.zip");
            var tempZipPath = zipPath + ".tmp";

            long totalBytes = 0;
            int processedCount = 0;

            try
            {
                if (File.Exists(tempZipPath)) File.Delete(tempZipPath);

                using (var zipStream = new FileStream(tempZipPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create, leaveOpen: false))
                {
                    foreach (var (fullFilePath, relativeEntryPath) in filesToArchive)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        try
                        {
                            progress?.Report($"Compactando ({processedCount + 1}/{filesToArchive.Count}): {relativeEntryPath}");
                            var entry = archive.CreateEntry(relativeEntryPath.Replace('\\', '/'), CompressionLevel.Optimal);
                            using var entryStream = entry.Open();
                            using var sourceStream = OpenForReadWithRetry(fullFilePath);
                            sourceStream.CopyTo(entryStream);

                            totalBytes += new FileInfo(fullFilePath).Length;
                            processedCount++;
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            result.Warnings.Add($"Ignorado '{relativeEntryPath}': {ex.Message}");
                        }
                    }

                    var manifest = new SteamDataBackupManifest
                    {
                        BackupVersion = "1.0",
                        CreatedAtUtc = DateTime.UtcNow,
                        SourceSteamPath = fullSteamPath,
                        MachineName = Environment.MachineName,
                        WindowsUser = Environment.UserName,
                        IncludedItems = keys,
                        TotalFiles = processedCount,
                        TotalSizeBytes = totalBytes
                    };

                    var manifestEntry = archive.CreateEntry(ManifestFileName, CompressionLevel.Optimal);
                    using var manifestStream = manifestEntry.Open();
                    using var writer = new StreamWriter(manifestStream);
                    writer.Write(JsonSerializer.Serialize(manifest, JsonOptions));
                }

                if (File.Exists(zipPath)) File.Delete(zipPath);
                File.Move(tempZipPath, zipPath);

                result.Success = true;
                result.OutputPath = zipPath;
                result.FilesProcessed = processedCount;
                result.TotalBytes = totalBytes;
                result.Message = $"Backup dos dados da Steam criado com sucesso ({processedCount} arquivos, {ByteSizeFormatter.FormatBytes(totalBytes)}).";
                return result;
            }
            catch (OperationCanceledException)
            {
                TryDeleteFile(tempZipPath);
                result.Message = "Operação cancelada pelo usuário.";
                return result;
            }
            catch (Exception ex)
            {
                TryDeleteFile(tempZipPath);
                result.Message = $"Erro ao criar backup dos dados da Steam: {ex.Message}";
                return result;
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lista os backups de dados da Steam existentes no diretório informado.
    /// </summary>
    public static List<SteamDataBackupInfo> ListBackups(string? backupDirectory)
    {
        var list = new List<SteamDataBackupInfo>();
        if (string.IsNullOrWhiteSpace(backupDirectory) || !Directory.Exists(backupDirectory))
        {
            return list;
        }

        var files = Directory.GetFiles(backupDirectory, "SteamDataBackup*.zip", SearchOption.TopDirectoryOnly);
        foreach (var file in files)
        {
            try
            {
                var info = ReadBackupInfo(file);
                if (info != null)
                {
                    list.Add(info);
                }
            }
            catch
            {
                // Ignora arquivos ZIP corrompidos ou ilegíveis
            }
        }

        return list.OrderByDescending(b => b.CreatedAt).ToList();
    }

    /// <summary>
    /// Lê os metadados de um arquivo ZIP de backup de dados da Steam.
    /// </summary>
    public static SteamDataBackupInfo? ReadBackupInfo(string zipPath)
    {
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath)) return null;

        var fileInfo = new FileInfo(zipPath);
        using var archive = ZipFile.OpenRead(zipPath);
        var manifestEntry = archive.GetEntry(ManifestFileName);

        if (manifestEntry != null)
        {
            using var stream = manifestEntry.Open();
            var manifest = JsonSerializer.Deserialize<SteamDataBackupManifest>(stream, JsonOptions);
            if (manifest != null)
            {
                return new SteamDataBackupInfo
                {
                    ZipFilePath = zipPath,
                    FileName = fileInfo.Name,
                    CreatedAt = manifest.CreatedAtUtc != default ? manifest.CreatedAtUtc : fileInfo.CreationTimeUtc,
                    IncludedItems = manifest.IncludedItems ?? new List<string>(),
                    IncludedItemsSummary = manifest.IncludedItems != null && manifest.IncludedItems.Count > 0
                        ? string.Join(", ", manifest.IncludedItems)
                        : "Dados da Steam",
                    TotalFiles = manifest.TotalFiles,
                    TotalSizeBytes = fileInfo.Length,
                    SourceSteamPath = manifest.SourceSteamPath ?? string.Empty
                };
            }
        }

        // Fallback caso seja um ZIP sem manifesto, mas com pastas userdata/config válidas
        var detectedKeys = new List<string>();
        if (archive.Entries.Any(e => e.FullName.StartsWith("userdata/", StringComparison.OrdinalIgnoreCase)))
            detectedKeys.Add("userdata");
        if (archive.Entries.Any(e => e.FullName.StartsWith("config/", StringComparison.OrdinalIgnoreCase)))
            detectedKeys.Add("config");
        if (archive.Entries.Any(e => e.FullName.StartsWith("steamapps/", StringComparison.OrdinalIgnoreCase)))
            detectedKeys.Add("appmanifests");

        if (detectedKeys.Count == 0) return null;

        return new SteamDataBackupInfo
        {
            ZipFilePath = zipPath,
            FileName = fileInfo.Name,
            CreatedAt = fileInfo.LastWriteTimeUtc,
            IncludedItems = detectedKeys,
            IncludedItemsSummary = string.Join(", ", detectedKeys),
            TotalFiles = archive.Entries.Count(e => !string.IsNullOrEmpty(e.Name)),
            TotalSizeBytes = fileInfo.Length
        };
    }

    /// <summary>
    /// Restaura um backup ZIP de dados da Steam para a pasta da Steam de destino.
    /// </summary>
    public static async Task<SteamDataOperationResult> RestoreBackupAsync(
        string zipPath,
        string targetSteamPath,
        bool createSafetyBackup = true,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new SteamDataOperationResult();

        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
        {
            result.Message = "Arquivo de backup não encontrado.";
            return result;
        }

        if (string.IsNullOrWhiteSpace(targetSteamPath) || !Directory.Exists(targetSteamPath))
        {
            result.Message = "Pasta de destino da Steam não encontrada.";
            return result;
        }

        var fullTargetRoot = Path.GetFullPath(targetSteamPath);
        var backupInfo = ReadBackupInfo(zipPath);
        if (backupInfo == null)
        {
            result.Message = "O arquivo selecionado não parece ser um backup válido de dados da Steam (sem manifesto nem pastas userdata/config).";
            return result;
        }

        // Cria backup de segurança fora da pasta targetSteamPath antes de sobrescrever
        if (createSafetyBackup && backupInfo.IncludedItems.Count > 0)
        {
            progress?.Report("Criando backup de segurança pré-restauração...");
            var safetyDir = Path.GetDirectoryName(zipPath);
            if (string.IsNullOrWhiteSpace(safetyDir) || IsSubPathOf(safetyDir, fullTargetRoot))
            {
                safetyDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SteamSaveMigrator",
                    "SteamDataSafetyBackups");
            }

            var safetyResult = await CreateBackupInternalAsync(
                fullTargetRoot,
                backupInfo.IncludedItems,
                safetyDir,
                filePrefix: "SteamDataBackup_PreRestore",
                progress,
                cancellationToken).ConfigureAwait(false);

            if (!safetyResult.Success && !safetyResult.Message.Contains("Nenhum arquivo encontrado", StringComparison.OrdinalIgnoreCase))
            {
                result.Warnings.Add($"Aviso no backup de segurança: {safetyResult.Message}");
            }
        }

        return await Task.Run(() =>
        {
            int restoredFiles = 0;
            long restoredBytes = 0;

            try
            {
                using var archive = ZipFile.OpenRead(zipPath);
                var entries = archive.Entries
                    .Where(e => !string.IsNullOrEmpty(e.Name) && !e.FullName.Equals(ManifestFileName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!TryResolveSafeDestination(fullTargetRoot, entry.FullName, out var destFile))
                    {
                        result.Warnings.Add($"Entrada ignorada por segurança (caminho inválido): {entry.FullName}");
                        continue;
                    }

                    try
                    {
                        progress?.Report($"Restaurando ({restoredFiles + 1}/{entries.Count}): {entry.FullName}");
                        var destDir = Path.GetDirectoryName(destFile);
                        if (!string.IsNullOrEmpty(destDir))
                        {
                            Directory.CreateDirectory(destDir);
                        }

                        using var entryStream = entry.Open();
                        using var destStream = new FileStream(destFile, FileMode.Create, FileAccess.Write, FileShare.None);
                        entryStream.CopyTo(destStream);

                        restoredFiles++;
                        restoredBytes += entry.Length;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        result.Warnings.Add($"Falha ao restaurar '{entry.FullName}': {ex.Message}");
                    }
                }

                result.Success = restoredFiles > 0;
                result.OutputPath = fullTargetRoot;
                result.FilesProcessed = restoredFiles;
                result.TotalBytes = restoredBytes;
                result.Message = restoredFiles > 0
                    ? $"Dados da Steam restaurados com sucesso ({restoredFiles} arquivos, {ByteSizeFormatter.FormatBytes(restoredBytes)})."
                    : "Nenhum arquivo foi restaurado.";
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Message = "Restauração cancelada pelo usuário.";
                return result;
            }
            catch (Exception ex)
            {
                result.Message = $"Erro ao restaurar dados da Steam: {ex.Message}";
                return result;
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    private static List<(string FullPath, string RelativePath)> CollectFilesForKeys(string steamPath, List<string> keys)
    {
        var collected = new List<(string FullPath, string RelativePath)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddDirectoryFiles(string dirPath)
        {
            if (!Directory.Exists(dirPath)) return;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dirPath, "*", SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(steamPath, file);
                    if (seen.Add(rel))
                    {
                        collected.Add((file, rel));
                    }
                }
            }
            catch { }
        }

        foreach (var key in keys)
        {
            if (key.Equals("userdata", StringComparison.OrdinalIgnoreCase))
            {
                AddDirectoryFiles(Path.Combine(steamPath, "userdata"));
            }
            else if (key.Equals("config", StringComparison.OrdinalIgnoreCase))
            {
                AddDirectoryFiles(Path.Combine(steamPath, "config"));
            }
            else if (key.Equals("appmanifests", StringComparison.OrdinalIgnoreCase))
            {
                var steamapps = Path.Combine(steamPath, "steamapps");
                if (Directory.Exists(steamapps))
                {
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf", SearchOption.TopDirectoryOnly))
                        {
                            var rel = Path.GetRelativePath(steamPath, file);
                            if (seen.Add(rel))
                            {
                                collected.Add((file, rel));
                            }
                        }
                    }
                    catch { }
                }
            }
            else if (key.Equals("customization", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var folder in CustomizationFolders)
                {
                    AddDirectoryFiles(Path.Combine(steamPath, folder));
                }

                foreach (var file in CustomizationFiles)
                {
                    var full = Path.Combine(steamPath, file);
                    if (File.Exists(full))
                    {
                        var rel = Path.GetRelativePath(steamPath, full);
                        if (seen.Add(rel))
                        {
                            collected.Add((full, rel));
                        }
                    }
                }
            }
        }

        return collected;
    }

    private static (bool Exists, int FileCount, long SizeBytes) MeasureDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return (false, 0, 0L);

        int count = 0;
        long total = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var fi = new FileInfo(file);
                    count++;
                    total += fi.Length;
                }
                catch { }
            }
        }
        catch { }

        return (true, count, total);
    }

    private static (bool Exists, int FileCount, long SizeBytes) MeasureAppManifests(string steamPath)
    {
        var steamapps = Path.Combine(steamPath, "steamapps");
        if (!Directory.Exists(steamapps)) return (false, 0, 0L);

        int count = 0;
        long total = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var fi = new FileInfo(file);
                    count++;
                    total += fi.Length;
                }
                catch { }
            }
        }
        catch { }

        return (count > 0, count, total);
    }

    private static (bool Exists, int FileCount, long SizeBytes) MeasureCustomization(string steamPath)
    {
        int count = 0;
        long total = 0;
        bool exists = false;

        foreach (var folder in CustomizationFolders)
        {
            var stats = MeasureDirectory(Path.Combine(steamPath, folder));
            if (stats.Exists)
            {
                exists = true;
                count += stats.FileCount;
                total += stats.SizeBytes;
            }
        }

        foreach (var file in CustomizationFiles)
        {
            var full = Path.Combine(steamPath, file);
            if (File.Exists(full))
            {
                exists = true;
                try
                {
                    count++;
                    total += new FileInfo(full).Length;
                }
                catch { }
            }
        }

        return (exists, count, total);
    }

    private static FileStream OpenForReadWithRetry(string path)
    {
        const int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                Thread.Sleep(250);
            }
        }

        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    }

    private static bool TryResolveSafeDestination(string rootFull, string entryFullName, out string destPath)
    {
        destPath = string.Empty;
        if (string.IsNullOrWhiteSpace(entryFullName)) return false;

        var normalized = entryFullName.Replace('\\', '/').TrimStart('/');
        if (normalized.Length == 0 || Path.IsPathRooted(normalized)) return false;

        try
        {
            var root = Path.GetFullPath(rootFull)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var candidate = Path.GetFullPath(Path.Combine(root, normalized.Replace('/', Path.DirectorySeparatorChar)));

            var cmp = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (!candidate.StartsWith(root + Path.DirectorySeparatorChar, cmp))
                return false;

            destPath = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsSubPathOf(string candidatePath, string rootPath)
    {
        try
        {
            var root = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var candidate = Path.GetFullPath(candidatePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return candidate.Equals(root, cmp) || candidate.StartsWith(root + Path.DirectorySeparatorChar, cmp);
        }
        catch
        {
            return false;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }
}
