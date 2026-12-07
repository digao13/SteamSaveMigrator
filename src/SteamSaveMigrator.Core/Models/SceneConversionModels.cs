using System.Collections.Generic;

namespace SteamSaveMigrator.Core.Models;

/// <summary>
/// Nível de compatibilidade estimado para conversão de save entre dois scenes/emuladores.
/// </summary>
public enum SceneCompatibilityLevel
{
    High,
    Medium,
    Incompatible
}

/// <summary>
/// Perfil declarativo de organização de saves de um scene/emulador Non-Steam.
/// </summary>
public record SceneProfile(
    string Name,
    string DisplayName,
    string BasePath,
    bool UsesRemoteSubfolder,
    bool UsesAppIdFolder,
    bool MayUseSteamId,
    string Notes
);

/// <summary>
/// Resultado da análise de compatibilidade antes da conversão entre scenes.
/// </summary>
public class SceneConversionAnalysis
{
    public string SourceScene { get; set; } = string.Empty;
    public string TargetScene { get; set; } = string.Empty;
    public uint AppId { get; set; }
    public string GameName { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string EffectiveSourcePath { get; set; } = string.Empty;
    public string EffectiveTargetPath { get; set; } = string.Empty;
    public SceneCompatibilityLevel Compatibility { get; set; } = SceneCompatibilityLevel.Incompatible;
    public string Summary { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = new();
    public int FileCount { get; set; }
    public long TotalSizeBytes { get; set; }
    public bool TargetAlreadyExists { get; set; }
    public string AdjustRemoteSubfolder { get; set; } = string.Empty;
    public bool CanConvert { get; set; }
}

/// <summary>
/// Resultado da execução da conversão de save entre scenes.
/// </summary>
public class SceneConversionResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public string? BackupPath { get; set; }
    public int FilesCopied { get; set; }
    public long BytesCopied { get; set; }
    public List<string> Warnings { get; set; } = new();
}
