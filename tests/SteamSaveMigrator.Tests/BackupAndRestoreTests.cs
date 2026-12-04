using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using SteamSaveMigrator.Core.Models;
using SteamSaveMigrator.Core.Paths;
using SteamSaveMigrator.Core.Services;
using Xunit;

namespace SteamSaveMigrator.Tests;

public class BackupAndRestoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _sourceUserDir;
    private readonly string _targetUserDir;
    private readonly string _backupZipPath;

    public BackupAndRestoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SSM_Tests_" + Guid.NewGuid().ToString("N"));
        _sourceUserDir = Path.Combine(_tempRoot, "Users", "USUARIO_ORIGEM");
        _targetUserDir = Path.Combine(_tempRoot, "Users", "NOVO_USUARIO");
        _backupZipPath = Path.Combine(_tempRoot, "backups", "test_backup.zip");

        Directory.CreateDirectory(_sourceUserDir);
        Directory.CreateDirectory(_targetUserDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, true);
            }
        }
        catch { }
    }

    [Fact]
    public async Task Should_Backup_And_Restore_Game_Saves_To_New_User()
    {
        // 1. Cria saves fictícios no perfil de USUARIO_ORIGEM
        var sourceLocalApp = Path.Combine(_sourceUserDir, "AppData", "Local", "EldenGame");
        var sourceDocs = Path.Combine(_sourceUserDir, "Documents", "EldenGame");
        Directory.CreateDirectory(sourceLocalApp);
        Directory.CreateDirectory(sourceDocs);

        var file1 = Path.Combine(sourceLocalApp, "profile.sav");
        var file2 = Path.Combine(sourceDocs, "progress.dat");

        await File.WriteAllTextAsync(file1, "SAVE_DATA_LEVEL_99");
        await File.WriteAllTextAsync(file2, "QUEST_PROGRESS_COMPLETED");

        var game = new SteamGame
        {
            AppId = 999999,
            Name = "Elden Game",
            DetectedSaveLocations = new()
            {
                new()
                {
                    LocationType = SaveLocationType.AppDataLocal,
                    SourcePath = sourceLocalApp,
                    Exists = true,
                    Files = new()
                    {
                        new()
                        {
                            FullPath = file1,
                            RelativePath = "profile.sav",
                            SizeBytes = new FileInfo(file1).Length,
                            LastWriteTimeUtc = File.GetLastWriteTimeUtc(file1)
                        }
                    }
                },
                new()
                {
                    LocationType = SaveLocationType.Documents,
                    SourcePath = sourceDocs,
                    Exists = true,
                    Files = new()
                    {
                        new()
                        {
                            FullPath = file2,
                            RelativePath = "progress.dat",
                            SizeBytes = new FileInfo(file2).Length,
                            LastWriteTimeUtc = File.GetLastWriteTimeUtc(file2)
                        }
                    }
                }
            }
        };

        // 2. Realiza o backup
        var backupService = new BackupService();
        var zipResult = await backupService.CreateBackupAsync(
            game,
            _backupZipPath,
            sourceUserProfile: _sourceUserDir
        );

        Assert.True(File.Exists(zipResult));

        // 3. Lê e inspeciona o manifesto
        var restoreService = new RestoreService();
        var manifest = await restoreService.ReadManifestAsync(zipResult);

        Assert.NotNull(manifest);
        Assert.Equal("USUARIO_ORIGEM", manifest.SourceUsername);
        Assert.Equal(999999u, manifest.AppId);
        Assert.Equal(2, manifest.TotalFiles);

        // 4. Restaura no novo usuário NOVO_USUARIO
        var conversionOptions = new PathConversionOptions
        {
            SourceUsername = "USUARIO_ORIGEM",
            SourceUserProfile = _sourceUserDir,
            TargetUsername = "NOVO_USUARIO",
            TargetUserProfile = _targetUserDir,
            OverwriteExisting = true
        };

        var restoreResult = await restoreService.RestoreBackupAsync(zipResult, conversionOptions);

        Assert.True(restoreResult.IsSuccess);
        Assert.Equal(2, restoreResult.SuccessCount);

        // 5. Verifica se os arquivos foram criados no diretório do NOVO_USUARIO
        var expectedDest1 = Path.Combine(_targetUserDir, "AppData", "Local", "EldenGame", "profile.sav");
        var expectedDest2 = Path.Combine(_targetUserDir, "Documents", "EldenGame", "progress.dat");

        Assert.True(File.Exists(expectedDest1), $"Arquivo não encontrado em: {expectedDest1}");
        Assert.True(File.Exists(expectedDest2), $"Arquivo não encontrado em: {expectedDest2}");

        var content1 = await File.ReadAllTextAsync(expectedDest1);
        var content2 = await File.ReadAllTextAsync(expectedDest2);

        Assert.Equal("SAVE_DATA_LEVEL_99", content1);
        Assert.Equal("QUEST_PROGRESS_COMPLETED", content2);
    }

    [Fact]
    public async Task Should_Restore_Legacy_GameInstall_Zip_To_TargetGameInstallPath_And_Filter_Secondary_SteamId64()
    {
        var targetInstallDir = Path.Combine(_tempRoot, "D_Drive", "SteamLibrary", "steamapps", "common", "PBZ");
        var legacyZipPath = Path.Combine(_tempRoot, "backups", "legacy_pbz.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyZipPath)!);

        var primaryContent = Encoding.UTF8.GetBytes("MAIN_SAVE_DATA");
        var secondaryContent = Encoding.UTF8.GetBytes("SECONDARY_SAVE_DATA");

        var manifest = new BackupManifest
        {
            AppId = 4115450,
            GameName = "Phantom Blade Zero",
            SourceUsername = "User",
            SourceUserProfile = @"C:\Users\User",
            SourceSteamId3 = 81405752,
            SourceSteamId64 = 76561198041671480,
            Entries = new()
            {
                new BackupManifestEntry
                {
                    OriginalFullPath = @"E:\SteamLibrary\steamapps\common\PBZ\ProjectPBZ\Saved\SaveGames\Steam\76561198041671480\PBZSaveGame.sav",
                    TokenizedPath = @"E:\SteamLibrary\steamapps\common\PBZ\ProjectPBZ\Saved\SaveGames\Steam\76561198041671480\PBZSaveGame.sav",
                    LocationType = SaveLocationType.Custom,
                    ZipEntryName = "data/E/SteamLibrary/steamapps/common/PBZ/ProjectPBZ/Saved/SaveGames/Steam/76561198041671480/PBZSaveGame.sav",
                    FileSizeBytes = primaryContent.Length,
                    LastWriteTimeUtc = DateTime.UtcNow
                },
                new BackupManifestEntry
                {
                    OriginalFullPath = @"E:\SteamLibrary\steamapps\common\PBZ\ProjectPBZ\Saved\SaveGames\Steam\76561199839960293\PBZSaveGame.sav",
                    TokenizedPath = @"E:\SteamLibrary\steamapps\common\PBZ\ProjectPBZ\Saved\SaveGames\Steam\76561199839960293\PBZSaveGame.sav",
                    LocationType = SaveLocationType.Custom,
                    ZipEntryName = "data/E/SteamLibrary/steamapps/common/PBZ/ProjectPBZ/Saved/SaveGames/Steam/76561199839960293/PBZSaveGame.sav",
                    FileSizeBytes = secondaryContent.Length,
                    LastWriteTimeUtc = DateTime.UtcNow
                }
            }
        };

        using (var fs = new FileStream(legacyZipPath, FileMode.Create, FileAccess.Write))
        using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            var e1 = archive.CreateEntry(manifest.Entries[0].ZipEntryName);
            using (var s = e1.Open()) await s.WriteAsync(primaryContent);

            var e2 = archive.CreateEntry(manifest.Entries[1].ZipEntryName);
            using (var s = e2.Open()) await s.WriteAsync(secondaryContent);

            var mf = archive.CreateEntry("manifest.json");
            using (var s = mf.Open()) await JsonSerializer.SerializeAsync(s, manifest);
        }

        var restoreService = new RestoreService();
        var fakeSteamDir = Path.Combine(_tempRoot, "FakeSteam");
        Directory.CreateDirectory(fakeSteamDir);
        var options = new PathConversionOptions
        {
            SourceUsername = "User",
            SourceUserProfile = @"C:\Users\User",
            SourceSteamId3 = 81405752,
            TargetUsername = "Primo",
            TargetUserProfile = _targetUserDir,
            TargetSteamPath = fakeSteamDir,
            TargetSteamId3 = 12345678,
            TargetGameInstallPath = targetInstallDir,
            OverwriteExisting = true
        };

        var result = await restoreService.RestoreBackupAsync(legacyZipPath, options);
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.SuccessCount);

        var targetId64 = PathVariableConverter.SteamId3ToSteamId64(12345678).ToString();
        var expectedFile = Path.Combine(targetInstallDir, "ProjectPBZ", "Saved", "SaveGames", "Steam", targetId64, "PBZSaveGame.sav");
        var secondaryFile = Path.Combine(targetInstallDir, "ProjectPBZ", "Saved", "SaveGames", "Steam", "76561199839960293", "PBZSaveGame.sav");

        Assert.True(File.Exists(expectedFile), $"Save esperado não encontrado em: {expectedFile}");
        Assert.False(File.Exists(secondaryFile), "Conta secundária 76561199839960293 não deveria ser restaurada.");
        Assert.Equal("MAIN_SAVE_DATA", await File.ReadAllTextAsync(expectedFile));
    }
}
