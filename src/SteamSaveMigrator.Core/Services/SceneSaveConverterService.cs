using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SteamSaveMigrator.Core.Models;
using SteamSaveMigrator.Core.Paths;

namespace SteamSaveMigrator.Core.Services;

/// <summary>
/// Serviço responsável por analisar compatibilidade e converter saves entre diferentes scenes/emuladores Non-Steam.
/// Nunca modifica ou apaga os arquivos da origem.
/// </summary>
public static class SceneSaveConverterService
{
    private static readonly Regex SteamId64Regex = new(@"7656119\d{10}", RegexOptions.Compiled);

    /// <summary>
    /// Retorna os perfis de scenes suportados como destino de conversão.
    /// </summary>
    public static List<SceneProfile> GetSupportedTargetScenes(string? userProfilePath = null)
    {
        var userProfile = !string.IsNullOrWhiteSpace(userProfilePath)
            ? userProfilePath
            : WindowsKnownFolders.GetCurrentProfile();

        var folders = WindowsKnownFolders.GetFoldersForUserProfile(userProfile);
        var commonDocs = Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments);
        if (string.IsNullOrWhiteSpace(commonDocs))
        {
            commonDocs = @"C:\Users\Public\Documents";
        }

        return new List<SceneProfile>
        {
            new("CODEX", "CODEX (Público Steam)", Path.Combine(commonDocs, "Steam", "CODEX"), true, true, false, "Usa AppID e subpasta remote/."),
            new("Rune", "RUNE (Público Steam)", Path.Combine(commonDocs, "Steam", "RUNE"), true, true, false, "Usa AppID e subpasta remote/."),
            new("PLAZA", "PLAZA (Público Steam)", Path.Combine(commonDocs, "Steam", "PLAZA"), true, true, false, "Usa AppID e subpasta remote/."),
            new("ARTIFACT", "ARTIFACT (Público Steam)", Path.Combine(commonDocs, "Steam", "ARTIFACT"), true, true, false, "Usa AppID (ou nome do jogo) e subpasta remote/."),
            new("Goldberg", "Goldberg SteamEmu (Roaming)", Path.Combine(folders.AppDataRoaming, "Goldberg SteamEmu Saves"), true, true, false, "Usa AppID e subpasta remote/."),
            new("GSE Saves", "GSE Saves / Goldberg Fork (Roaming)", Path.Combine(folders.AppDataRoaming, "GSE Saves"), true, true, false, "Usa AppID e subpasta remote/."),
            new("EMPRESS", "EMPRESS (Público)", Path.Combine(commonDocs, "EMPRESS"), true, true, false, "Usa AppID e subpasta remote/."),
            new("CPY", "CPY (Documentos)", Path.Combine(folders.Documents, "CPY_SAVES"), false, true, true, "Pode incluir pasta com SteamID/usuário e não usa remote/."),
            new("HOODLUM", "HOODLUM (AppData Local)", Path.Combine(folders.AppDataLocal, "HOODLUM"), false, true, false, "Usa AppID diretamente sem remote/."),
            new("Voices38", "Voices38 (Público Steam)", Path.Combine(commonDocs, "Steam", "Voices38"), true, true, false, "Usa AppID e subpasta remote/."),
            new("SKIDROW", "SKIDROW (AppData Local)", Path.Combine(folders.AppDataLocal, "SKIDROW"), false, true, false, "Usa AppID diretamente sem remote/."),
            new("Fairlight", "Fairlight / FLT (Roaming)", Path.Combine(folders.AppDataRoaming, "Fairlight"), false, true, false, "Usa AppID diretamente sem remote/."),
            new("SmartSteamEmu", "SmartSteamEmu (Roaming)", Path.Combine(folders.AppDataRoaming, "SmartSteamEmu"), true, true, false, "Usa AppID e subpasta remote/."),
            new("TENOKE", "TENOKE (Roaming)", Path.Combine(folders.AppDataRoaming, "TENOKE"), false, false, false, "Costuma organizar saves pelo nome do jogo."),
            new("Razor1911", "Razor1911 (.1911 Roaming)", Path.Combine(folders.AppDataRoaming, ".1911"), false, true, false, "Usa AppID diretamente sem remote/."),
            new("OnlineFix", "OnlineFix (Público)", Path.Combine(commonDocs, "OnlineFix"), true, true, true, "Pode vincular saves a um SteamID64 específico.")
        };
    }

    /// <summary>
    /// Analisa a compatibilidade entre o save de origem e o scene de destino escolhido.
    /// </summary>
    public static SceneConversionAnalysis AnalyzeConversion(
        NonSteamGameSave sourceSave,
        string targetSceneName,
        string? userProfilePath = null)
    {
        var analysis = new SceneConversionAnalysis
        {
            SourceScene = sourceSave?.CrackSource ?? string.Empty,
            TargetScene = targetSceneName ?? string.Empty,
            AppId = sourceSave?.AppId ?? 0,
            GameName = sourceSave?.GameName ?? string.Empty,
            SourcePath = sourceSave?.SavePath ?? string.Empty
        };

        if (sourceSave == null || string.IsNullOrWhiteSpace(sourceSave.SavePath) || !Directory.Exists(sourceSave.SavePath))
        {
            analysis.Compatibility = SceneCompatibilityLevel.Incompatible;
            analysis.Summary = "A pasta de save de origem não foi encontrada.";
            analysis.Warnings.Add("Verifique se o diretório de origem ainda existe no disco.");
            return analysis;
        }

        var profiles = GetSupportedTargetScenes(userProfilePath);
        var targetProfile = profiles.FirstOrDefault(p => p.Name.Equals(targetSceneName, StringComparison.OrdinalIgnoreCase));
        if (targetProfile == null)
        {
            analysis.Compatibility = SceneCompatibilityLevel.Incompatible;
            analysis.Summary = $"O scene de destino '{targetSceneName}' não é suportado.";
            return analysis;
        }

        if (sourceSave.CrackSource.Equals(targetProfile.Name, StringComparison.OrdinalIgnoreCase))
        {
            analysis.Compatibility = SceneCompatibilityLevel.Incompatible;
            analysis.Summary = "O save já pertence ao scene selecionado.";
            analysis.Warnings.Add("Escolha um scene de destino diferente do scene de origem.");
            return analysis;
        }

        if (targetProfile.UsesAppIdFolder && sourceSave.AppId == 0 && !targetProfile.Name.Equals("ARTIFACT", StringComparison.OrdinalIgnoreCase))
        {
            analysis.Compatibility = SceneCompatibilityLevel.Incompatible;
            analysis.Summary = $"O scene '{targetProfile.Name}' exige um AppID numérico da Steam, mas este save não possui AppID identificado.";
            analysis.Warnings.Add("Não é possível mapear automaticamente o diretório de destino sem o AppID.");
            return analysis;
        }

        var sourceFiles = Directory.GetFiles(sourceSave.SavePath, "*", SearchOption.AllDirectories);
        if (sourceFiles.Length == 0)
        {
            analysis.Compatibility = SceneCompatibilityLevel.Incompatible;
            analysis.Summary = "A pasta de origem não contém arquivos de save para converter.";
            return analysis;
        }

        // Determina o nome da pasta do jogo no destino
        var gameFolderName = targetProfile.UsesAppIdFolder && sourceSave.AppId > 0
            ? sourceSave.AppId.ToString()
            : SanitizeFolderName(!string.IsNullOrWhiteSpace(sourceSave.GameName) ? sourceSave.GameName : $"App_{sourceSave.AppId}");

        var targetRootPath = Path.Combine(targetProfile.BasePath, gameFolderName);

        // Verifica estrutura remote/ na origem e no destino
        var sourceRemoteDir = Path.Combine(sourceSave.SavePath, "remote");
        var sourceHasRemote = Directory.Exists(sourceRemoteDir) && Directory.GetFiles(sourceRemoteDir, "*", SearchOption.AllDirectories).Length > 0;
        var sourceHasOnlyRemote = sourceHasRemote && Directory.GetFiles(sourceSave.SavePath, "*", SearchOption.TopDirectoryOnly).Length == 0;

        string effectiveSource = sourceSave.SavePath;
        string effectiveTarget = targetRootPath;
        string adjustInfo = "Estrutura preservada";

        if (sourceHasRemote && targetProfile.UsesRemoteSubfolder)
        {
            effectiveSource = sourceSave.SavePath;
            effectiveTarget = targetRootPath;
            adjustInfo = "Subpasta remote/ preservada";
        }
        else if (!sourceHasRemote && targetProfile.UsesRemoteSubfolder)
        {
            effectiveSource = sourceSave.SavePath;
            effectiveTarget = Path.Combine(targetRootPath, "remote");
            adjustInfo = "Arquivos serão colocados dentro de remote/";
            analysis.Warnings.Add("O destino utiliza subpasta 'remote/'. Os arquivos serão organizados automaticamente dentro dela.");
        }
        else if (sourceHasRemote && !targetProfile.UsesRemoteSubfolder)
        {
            effectiveSource = sourceHasOnlyRemote ? sourceRemoteDir : sourceSave.SavePath;
            effectiveTarget = targetRootPath;
            adjustInfo = sourceHasOnlyRemote
                ? "Conteúdo extraído de remote/ para a raiz do destino"
                : "Subpasta remote/ mantida junto aos demais arquivos";
            analysis.Warnings.Add($"O destino '{targetProfile.Name}' normalmente não utiliza subpasta 'remote/'. A estrutura foi ajustada.");
        }

        var effectiveFiles = Directory.GetFiles(effectiveSource, "*", SearchOption.AllDirectories);
        long totalBytes = 0;
        bool hasSteamIdReference = false;

        foreach (var file in effectiveFiles)
        {
            var info = new FileInfo(file);
            totalBytes += info.Length;
            var rel = Path.GetRelativePath(effectiveSource, file);
            if (SteamId64Regex.IsMatch(rel))
            {
                hasSteamIdReference = true;
            }
        }

        var sourceProfile = profiles.FirstOrDefault(p => p.Name.Equals(sourceSave.CrackSource, StringComparison.OrdinalIgnoreCase));
        bool involvesSteamIdScene = (sourceProfile?.MayUseSteamId == true) || targetProfile.MayUseSteamId;

        var compatibility = SceneCompatibilityLevel.High;
        if (involvesSteamIdScene || hasSteamIdReference)
        {
            compatibility = SceneCompatibilityLevel.Medium;
            analysis.Warnings.Add("Atenção: Um dos scenes ou arquivos faz referência a SteamID64. Alguns jogos vinculam o save ao SteamID do emulador (verifique steam_emu.ini / configs.user.ini se o jogo não reconhecer o save).");
        }

        if (sourceSave.AppId == 0 && targetProfile.Name.Equals("ARTIFACT", StringComparison.OrdinalIgnoreCase))
        {
            compatibility = SceneCompatibilityLevel.Medium;
            analysis.Warnings.Add("Save sem AppID numérico: o destino ARTIFACT será salvo usando o nome do jogo.");
        }

        bool targetExists = Directory.Exists(effectiveTarget) && Directory.GetFiles(effectiveTarget, "*", SearchOption.AllDirectories).Length > 0;
        if (targetExists)
        {
            if (compatibility == SceneCompatibilityLevel.High)
            {
                compatibility = SceneCompatibilityLevel.Medium;
            }
            analysis.Warnings.Add("Já existem arquivos na pasta de destino. Um backup automático de segurança será criado antes de gravar.");
        }

        analysis.TargetPath = targetRootPath;
        analysis.EffectiveSourcePath = effectiveSource;
        analysis.EffectiveTargetPath = effectiveTarget;
        analysis.FileCount = effectiveFiles.Length;
        analysis.TotalSizeBytes = totalBytes;
        analysis.TargetAlreadyExists = targetExists;
        analysis.AdjustRemoteSubfolder = adjustInfo;
        analysis.Compatibility = compatibility;
        analysis.CanConvert = true;
        analysis.Summary = compatibility == SceneCompatibilityLevel.High
            ? $"Alta compatibilidade ({effectiveFiles.Length} arquivo(s) prontos para conversão)."
            : $"Compatível com avisos ({effectiveFiles.Length} arquivo(s)). Leia os alertas antes de converter.";

        return analysis;
    }

    /// <summary>
    /// Executa a conversão copiando os arquivos da origem para o destino do scene selecionado.
    /// Utiliza File.Copy (nunca File.Move) para garantir que a origem nunca seja alterada ou apagada.
    /// </summary>
    public static SceneConversionResult Convert(
        NonSteamGameSave sourceSave,
        string targetSceneName,
        string? userProfilePath = null,
        bool createSafetyBackup = true)
    {
        var analysis = AnalyzeConversion(sourceSave, targetSceneName, userProfilePath);
        if (!analysis.CanConvert)
        {
            return new SceneConversionResult
            {
                Success = false,
                Message = analysis.Summary,
                SourcePath = analysis.SourcePath,
                TargetPath = analysis.TargetPath,
                Warnings = analysis.Warnings
            };
        }

        string? backupPath = null;

        try
        {
            if (analysis.TargetAlreadyExists && createSafetyBackup)
            {
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                backupPath = $"{analysis.TargetPath.TrimEnd('\\', '/')}_backup_{timestamp}";
                CopyDirectoryContents(analysis.EffectiveTargetPath, backupPath);
            }

            var (filesCopied, bytesCopied) = CopyDirectoryContents(analysis.EffectiveSourcePath, analysis.EffectiveTargetPath);

            return new SceneConversionResult
            {
                Success = true,
                Message = $"Save convertido com sucesso para {targetSceneName} ({filesCopied} arquivo(s) copiado(s)).",
                SourcePath = analysis.EffectiveSourcePath,
                TargetPath = analysis.EffectiveTargetPath,
                BackupPath = backupPath,
                FilesCopied = filesCopied,
                BytesCopied = bytesCopied,
                Warnings = analysis.Warnings
            };
        }
        catch (Exception ex)
        {
            return new SceneConversionResult
            {
                Success = false,
                Message = $"Erro ao converter save: {ex.Message}",
                SourcePath = analysis.EffectiveSourcePath,
                TargetPath = analysis.EffectiveTargetPath,
                BackupPath = backupPath,
                Warnings = analysis.Warnings
            };
        }
    }

    private static (int FilesCopied, long BytesCopied) CopyDirectoryContents(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        int count = 0;
        long bytes = 0;

        foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relPath = Path.GetRelativePath(sourceDir, file);
            var destFile = Path.Combine(targetDir, relPath);
            var destParent = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrWhiteSpace(destParent))
            {
                Directory.CreateDirectory(destParent);
            }

            File.Copy(file, destFile, overwrite: true);
            count++;
            bytes += new FileInfo(file).Length;
        }

        return (count, bytes);
    }

    private static string SanitizeFolderName(string name)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "UnknownGame" : cleaned;
    }
}
