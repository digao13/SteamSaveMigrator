using System;
using System.IO;
using SteamSaveMigrator.Core.Models;
using SteamSaveMigrator.Core.Services;
using Xunit;

namespace SteamSaveMigrator.Tests;

public class SceneSaveConverterTests : IDisposable
{
    private readonly string _tempProfile;

    public SceneSaveConverterTests()
    {
        _tempProfile = Path.Combine(Path.GetTempPath(), $"ssm_scene_conv_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempProfile);
        Directory.CreateDirectory(Path.Combine(_tempProfile, "AppData", "Roaming"));
        Directory.CreateDirectory(Path.Combine(_tempProfile, "AppData", "Local"));
        Directory.CreateDirectory(Path.Combine(_tempProfile, "Documents"));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempProfile))
                Directory.Delete(_tempProfile, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void AnalyzeConversion_SameScene_ReturnsIncompatible()
    {
        var sourceDir = Path.Combine(_tempProfile, "RuneSource", "123456");
        Directory.CreateDirectory(Path.Combine(sourceDir, "remote"));
        File.WriteAllText(Path.Combine(sourceDir, "remote", "save.dat"), "data");

        var sourceSave = new NonSteamGameSave
        {
            AppId = 123456,
            GameName = "Test Game",
            CrackSource = "Rune",
            SavePath = sourceDir
        };

        var analysis = SceneSaveConverterService.AnalyzeConversion(sourceSave, "Rune", _tempProfile);

        Assert.False(analysis.CanConvert);
        Assert.Equal(SceneCompatibilityLevel.Incompatible, analysis.Compatibility);
    }

    [Fact]
    public void AnalyzeConversion_ZeroAppIdForAppIdTarget_ReturnsIncompatible()
    {
        var sourceDir = Path.Combine(_tempProfile, "TenokeSource", "MyGame");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "slot1.sav"), "save");

        var sourceSave = new NonSteamGameSave
        {
            AppId = 0,
            GameName = "MyGame",
            CrackSource = "TENOKE",
            SavePath = sourceDir
        };

        var analysis = SceneSaveConverterService.AnalyzeConversion(sourceSave, "Goldberg", _tempProfile);

        Assert.False(analysis.CanConvert);
        Assert.Equal(SceneCompatibilityLevel.Incompatible, analysis.Compatibility);
    }

    [Fact]
    public void Convert_HoodlumToGoldberg_AddsRemoteSubfolderAndPreservesSource()
    {
        var sourceDir = Path.Combine(_tempProfile, "AppData", "Local", "HOODLUM", "998877");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "profile.sav"), "hoodlum_save");

        var sourceSave = new NonSteamGameSave
        {
            AppId = 998877,
            GameName = "Hoodlum Game",
            CrackSource = "HOODLUM",
            SavePath = sourceDir
        };

        var result = SceneSaveConverterService.Convert(sourceSave, "Goldberg", _tempProfile);

        Assert.True(result.Success);
        Assert.Equal(1, result.FilesCopied);

        var expectedTargetFile = Path.Combine(_tempProfile, "AppData", "Roaming", "Goldberg SteamEmu Saves", "998877", "remote", "profile.sav");
        Assert.True(File.Exists(expectedTargetFile));
        Assert.Equal("hoodlum_save", File.ReadAllText(expectedTargetFile));
        Assert.True(File.Exists(Path.Combine(sourceDir, "profile.sav")));
    }

    [Fact]
    public void Convert_GoldbergToHoodlum_ExtractsFromRemoteSubfolder()
    {
        var sourceDir = Path.Combine(_tempProfile, "AppData", "Roaming", "Goldberg SteamEmu Saves", "554433");
        Directory.CreateDirectory(Path.Combine(sourceDir, "remote"));
        File.WriteAllText(Path.Combine(sourceDir, "remote", "slot0.bin"), "goldberg_save");

        var sourceSave = new NonSteamGameSave
        {
            AppId = 554433,
            GameName = "Goldberg Game",
            CrackSource = "Goldberg",
            SavePath = sourceDir
        };

        var result = SceneSaveConverterService.Convert(sourceSave, "HOODLUM", _tempProfile);

        Assert.True(result.Success);
        var expectedTargetFile = Path.Combine(_tempProfile, "AppData", "Local", "HOODLUM", "554433", "slot0.bin");
        Assert.True(File.Exists(expectedTargetFile));
        Assert.Equal("goldberg_save", File.ReadAllText(expectedTargetFile));
    }

    [Fact]
    public void AnalyzeConversion_WithSteamId64OrCpy_ReturnsMediumCompatibilityWithWarning()
    {
        var sourceDir = Path.Combine(_tempProfile, "OnlineFixSrc", "777888");
        Directory.CreateDirectory(Path.Combine(sourceDir, "76561198000000001"));
        File.WriteAllText(Path.Combine(sourceDir, "76561198000000001", "save.dat"), "fix");

        var sourceSave = new NonSteamGameSave
        {
            AppId = 777888,
            GameName = "Coop Game",
            CrackSource = "OnlineFix",
            SavePath = sourceDir
        };

        var analysis = SceneSaveConverterService.AnalyzeConversion(sourceSave, "CPY", _tempProfile);

        Assert.True(analysis.CanConvert);
        Assert.Equal(SceneCompatibilityLevel.Medium, analysis.Compatibility);
        Assert.Contains(analysis.Warnings, w => w.Contains("SteamID64", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Convert_WhenTargetExists_CreatesAutomaticSafetyBackup()
    {
        var sourceDir = Path.Combine(_tempProfile, "SrcArtifact", "223344");
        Directory.CreateDirectory(Path.Combine(sourceDir, "remote"));
        File.WriteAllText(Path.Combine(sourceDir, "remote", "save.sav"), "new_data");

        var targetDir = Path.Combine(_tempProfile, "AppData", "Roaming", "Goldberg SteamEmu Saves", "223344");
        Directory.CreateDirectory(Path.Combine(targetDir, "remote"));
        File.WriteAllText(Path.Combine(targetDir, "remote", "save.sav"), "old_data");

        var sourceSave = new NonSteamGameSave
        {
            AppId = 223344,
            GameName = "Artifact Game",
            CrackSource = "ARTIFACT",
            SavePath = sourceDir
        };

        var result = SceneSaveConverterService.Convert(sourceSave, "Goldberg", _tempProfile, createSafetyBackup: true);

        Assert.True(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.BackupPath));
        Assert.True(Directory.Exists(result.BackupPath));
        Assert.Equal("old_data", File.ReadAllText(Path.Combine(result.BackupPath!, "remote", "save.sav")));
        Assert.Equal("new_data", File.ReadAllText(Path.Combine(targetDir, "remote", "save.sav")));
    }
}
