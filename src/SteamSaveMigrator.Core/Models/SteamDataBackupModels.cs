using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using SteamSaveMigrator.Core.Utils;

namespace SteamSaveMigrator.Core.Models;

/// <summary>
/// Representa uma categoria de dados da instalação da Steam disponível para backup manual.
/// </summary>
public class SteamDataItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public bool Exists { get; set; }
    public long SizeBytes { get; set; }
    public int FileCount { get; set; }
    public bool IsRecommended { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public string SizeFormatted => ByteSizeFormatter.FormatBytes(SizeBytes);
    public string StatusBadge => Exists ? $"{FileCount} arq. • {SizeFormatted}" : "Não encontrado";

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// Manifesto salvo dentro do arquivo ZIP de backup dos dados da Steam.
/// </summary>
public class SteamDataBackupManifest
{
    public string BackupVersion { get; set; } = "1.0";
    public DateTime CreatedAtUtc { get; set; }
    public string SourceSteamPath { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public string WindowsUser { get; set; } = string.Empty;
    public List<string> IncludedItems { get; set; } = new();
    public int TotalFiles { get; set; }
    public long TotalSizeBytes { get; set; }
}

/// <summary>
/// Informações resumidas de um backup de dados da Steam listado no disco.
/// </summary>
public class SteamDataBackupInfo
{
    public string ZipFilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string IncludedItemsSummary { get; set; } = string.Empty;
    public List<string> IncludedItems { get; set; } = new();
    public int TotalFiles { get; set; }
    public long TotalSizeBytes { get; set; }
    public string SourceSteamPath { get; set; } = string.Empty;
    public bool IsCloudOnly { get; set; }
    public string? CloudFileId { get; set; }

    public string OriginBadge => IsCloudOnly ? "☁️ Nuvem" : "💻 Local";
    public string SizeFormatted => ByteSizeFormatter.FormatBytes(TotalSizeBytes);
    public string CreatedAtFormatted => CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
}

/// <summary>
/// Resultado de uma operação de backup ou restauração dos dados da Steam.
/// </summary>
public class SteamDataOperationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public int FilesProcessed { get; set; }
    public long TotalBytes { get; set; }
    public List<string> Warnings { get; set; } = new();
}
