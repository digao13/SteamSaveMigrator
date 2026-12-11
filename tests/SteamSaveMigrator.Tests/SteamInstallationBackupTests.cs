using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SteamSaveMigrator.Core.Services;
using Xunit;

namespace SteamSaveMigrator.Tests;

public class SteamInstallationBackupTests : IDisposable
{
    private readonly string _root;

    public SteamInstallationBackupTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "SteamDataBackupTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
        catch { }
    }

    [Fact]
    public async Task Inspect_CreateBackup_List_And_Restore_WorksCorrectly()
    {
        var sourceSteam = Path.Combine(_root, "SteamSource");
        var targetSteam = Path.Combine(_root, "SteamTarget");
        var backupDir = Path.Combine(_root, "Backups");

        Directory.CreateDirectory(Path.Combine(sourceSteam, "userdata", "123456", "730", "remote"));
        Directory.CreateDirectory(Path.Combine(sourceSteam, "config"));
        Directory.CreateDirectory(Path.Combine(sourceSteam, "steamapps"));
        Directory.CreateDirectory(targetSteam);

        File.WriteAllText(Path.Combine(sourceSteam, "userdata", "123456", "730", "remote", "cfg.dat"), "userdata-content");
        File.WriteAllText(Path.Combine(sourceSteam, "config", "loginusers.vdf"), "\"users\" {}");
        File.WriteAllText(Path.Combine(sourceSteam, "steamapps", "appmanifest_730.acf"), "\"AppState\" {}");

        var items = SteamInstallationBackupService.InspectSteamData(sourceSteam);
        Assert.Equal(4, items.Count);
        Assert.True(items.First(i => i.Key == "userdata").Exists);
        Assert.True(items.First(i => i.Key == "config").Exists);
        Assert.True(items.First(i => i.Key == "appmanifests").Exists);
        Assert.False(items.First(i => i.Key == "customization").Exists);

        var backupRes = await SteamInstallationBackupService.CreateBackupAsync(
            sourceSteam,
            new[] { "userdata", "config", "appmanifests" },
            backupDir);

        Assert.True(backupRes.Success, backupRes.Message);
        Assert.Equal(3, backupRes.FilesProcessed);
        Assert.True(File.Exists(backupRes.OutputPath));

        var backups = SteamInstallationBackupService.ListBackups(backupDir);
        Assert.Single(backups);
        Assert.Contains("userdata", backups[0].IncludedItems);
        Assert.Contains("config", backups[0].IncludedItems);

        var restoreRes = await SteamInstallationBackupService.RestoreBackupAsync(
            backupRes.OutputPath,
            targetSteam,
            createSafetyBackup: false);

        Assert.True(restoreRes.Success, restoreRes.Message);
        Assert.Equal(3, restoreRes.FilesProcessed);
        Assert.Equal("userdata-content", File.ReadAllText(Path.Combine(targetSteam, "userdata", "123456", "730", "remote", "cfg.dat")));
        Assert.Equal("\"users\" {}", File.ReadAllText(Path.Combine(targetSteam, "config", "loginusers.vdf")));
        Assert.Equal("\"AppState\" {}", File.ReadAllText(Path.Combine(targetSteam, "steamapps", "appmanifest_730.acf")));
    }
}
