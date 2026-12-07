using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SteamSaveMigrator.Core.Models;
using SteamSaveMigrator.Core.Services;

namespace SteamSaveMigrator.Wpf;

public partial class SceneConverterWindow : Window
{
    private readonly NonSteamGameSave _sourceSave;
    private SceneConversionAnalysis? _currentAnalysis;
    private string? _lastCreatedTargetPath;

    public bool ConversionSucceeded { get; private set; }

    public SceneConverterWindow(NonSteamGameSave sourceSave)
    {
        InitializeComponent();
        _sourceSave = sourceSave ?? throw new ArgumentNullException(nameof(sourceSave));

        SourceGameText.Text = string.IsNullOrWhiteSpace(_sourceSave.GameName)
            ? $"AppID {_sourceSave.AppId}"
            : _sourceSave.GameName;
        SourceSceneText.Text = $"Origem: {_sourceSave.CrackSource}";
        SourceAppIdText.Text = $"AppID: {_sourceSave.AppIdDisplay}";
        SourceStatsText.Text = $"{_sourceSave.FileCount} arquivo(s) • {_sourceSave.SizeFormatted}";
        SourcePathText.Text = _sourceSave.SavePath;

        var profiles = SceneSaveConverterService.GetSupportedTargetScenes();
        TargetSceneCombo.ItemsSource = profiles;

        var defaultTarget = profiles.FirstOrDefault(p =>
            !p.Name.Equals(_sourceSave.CrackSource, StringComparison.OrdinalIgnoreCase));
        if (defaultTarget != null)
        {
            TargetSceneCombo.SelectedItem = defaultTarget;
        }
    }

    private void TargetSceneCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshAnalysis();
    }

    private void RefreshAnalysis()
    {
        if (TargetSceneCombo.SelectedItem is not SceneProfile targetProfile)
        {
            ConvertButton.IsEnabled = false;
            return;
        }

        _currentAnalysis = SceneSaveConverterService.AnalyzeConversion(_sourceSave, targetProfile.Name);

        AnalysisSummaryText.Text = _currentAnalysis.Summary;
        TargetPathText.Text = string.IsNullOrWhiteSpace(_currentAnalysis.EffectiveTargetPath)
            ? _currentAnalysis.TargetPath
            : _currentAnalysis.EffectiveTargetPath;
        RemoteAdjustText.Text = string.IsNullOrWhiteSpace(_currentAnalysis.AdjustRemoteSubfolder)
            ? string.Empty
            : $"Organização: {_currentAnalysis.AdjustRemoteSubfolder}";
        WarningsList.ItemsSource = _currentAnalysis.Warnings;

        switch (_currentAnalysis.Compatibility)
        {
            case SceneCompatibilityLevel.High:
                CompatibilityBadgeText.Text = "✅ Alta Compatibilidade";
                CompatibilityBadgeText.Foreground = FindBrush("BrushSuccessVibrant", System.Windows.Media.Brushes.LightGreen);
                break;
            case SceneCompatibilityLevel.Medium:
                CompatibilityBadgeText.Text = "⚠️ Compatível com Avisos";
                CompatibilityBadgeText.Foreground = FindBrush("BrushWarning", System.Windows.Media.Brushes.Orange);
                break;
            default:
                CompatibilityBadgeText.Text = "❌ Incompatível";
                CompatibilityBadgeText.Foreground = FindBrush("BrushError", System.Windows.Media.Brushes.IndianRed);
                break;
        }

        ConvertButton.IsEnabled = _currentAnalysis.CanConvert;
    }

    private System.Windows.Media.Brush FindBrush(string key, System.Windows.Media.Brush fallback)
    {
        return TryFindResource(key) as System.Windows.Media.Brush ?? fallback;
    }

    private void ConvertButton_Click(object sender, RoutedEventArgs e)
    {
        if (TargetSceneCombo.SelectedItem is not SceneProfile targetProfile)
        {
            return;
        }

        bool createBackup = SafetyBackupCheckBox.IsChecked == true;
        var result = SceneSaveConverterService.Convert(_sourceSave, targetProfile.Name, createSafetyBackup: createBackup);

        if (result.Success)
        {
            ConversionSucceeded = true;
            _lastCreatedTargetPath = result.TargetPath;
            OpenTargetButton.Visibility = Visibility.Visible;

            var extra = string.IsNullOrWhiteSpace(result.BackupPath)
                ? string.Empty
                : $"\n\nBackup de segurança salvo em:\n{result.BackupPath}";

            System.Windows.MessageBox.Show(
                $"{result.Message}\n\nDestino:\n{result.TargetPath}{extra}",
                "Conversão Concluída",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            RefreshAnalysis();
        }
        else
        {
            System.Windows.MessageBox.Show(
                result.Message,
                "Falha na Conversão",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OpenTargetButton_Click(object sender, RoutedEventArgs e)
    {
        var dir = _lastCreatedTargetPath ?? _currentAnalysis?.EffectiveTargetPath;
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true
            });
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
