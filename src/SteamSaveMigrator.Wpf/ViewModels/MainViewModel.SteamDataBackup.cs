using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using SteamSaveMigrator.Core.Models;
using SteamSaveMigrator.Core.Services;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace SteamSaveMigrator.Wpf.ViewModels;

public partial class MainViewModel
{
    private SteamDataBackupInfo? _selectedSteamDataBackup;
    private bool _createSafetyBackupBeforeSteamRestore = true;
    private bool _uploadSteamDataToCloudOnBackup;
    private bool _isSteamDataBusy;
    private string _steamDataStatusMessage = "Pronto para inspecionar e fazer backup manual dos dados da Steam.";

    public ObservableCollection<SteamDataItem> SteamDataItems { get; } = new();
    public ObservableCollection<SteamDataBackupInfo> SteamDataBackups { get; } = new();

    public SteamDataBackupInfo? SelectedSteamDataBackup
    {
        get => _selectedSteamDataBackup;
        set
        {
            if (SetProperty(ref _selectedSteamDataBackup, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool CreateSafetyBackupBeforeSteamRestore
    {
        get => _createSafetyBackupBeforeSteamRestore;
        set => SetProperty(ref _createSafetyBackupBeforeSteamRestore, value);
    }

    public bool UploadSteamDataToCloudOnBackup
    {
        get => _uploadSteamDataToCloudOnBackup;
        set => SetProperty(ref _uploadSteamDataToCloudOnBackup, value);
    }

    public bool IsSteamDataBusy
    {
        get => _isSteamDataBusy;
        set
        {
            if (SetProperty(ref _isSteamDataBusy, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string SteamDataStatusMessage
    {
        get => _steamDataStatusMessage;
        set => SetProperty(ref _steamDataStatusMessage, value);
    }

    public string SteamDataBackupDirectory =>
        Path.Combine(AppSettingsService.GetEffectiveBackupDirectory(), "SteamDataBackups");

    public ICommand RefreshSteamDataCommand { get; private set; } = null!;
    public ICommand CreateSteamDataBackupCommand { get; private set; } = null!;
    public ICommand RestoreSteamDataBackupCommand { get; private set; } = null!;
    public ICommand ImportSteamDataBackupCommand { get; private set; } = null!;
    public ICommand DeleteSteamDataBackupCommand { get; private set; } = null!;
    public ICommand OpenSteamDataBackupFolderCommand { get; private set; } = null!;
    public ICommand UploadSteamDataBackupToCloudCommand { get; private set; } = null!;

    private void InitializeSteamDataBackup()
    {
        RefreshSteamDataCommand = new RelayCommand(RefreshSteamData, () => !IsSteamDataBusy);
        CreateSteamDataBackupCommand = new RelayCommand(
            async () => await CreateSteamDataBackupAsync(),
            () => !IsSteamDataBusy && SteamInfo.IsFound && SteamDataItems.Any(i => i.IsSelected && i.Exists));
        RestoreSteamDataBackupCommand = new RelayCommand(
            async () => await RestoreSelectedSteamDataBackupAsync(),
            () => !IsSteamDataBusy && SteamInfo.IsFound && SelectedSteamDataBackup != null);
        ImportSteamDataBackupCommand = new RelayCommand(
            async () => await ImportExternalSteamDataBackupAsync(),
            () => !IsSteamDataBusy && SteamInfo.IsFound);
        DeleteSteamDataBackupCommand = new RelayCommand(
            async () => await DeleteSelectedSteamDataBackupAsync(),
            () => !IsSteamDataBusy && SelectedSteamDataBackup != null);
        OpenSteamDataBackupFolderCommand = new RelayCommand(OpenSteamDataBackupFolder);
        UploadSteamDataBackupToCloudCommand = new RelayCommand(
            async () => await UploadSelectedSteamDataBackupToCloudAsync(),
            () => !IsSteamDataBusy && IsGoogleDriveConnected && SelectedSteamDataBackup != null && !SelectedSteamDataBackup.IsCloudOnly);
    }

    private void RefreshSteamData()
    {
        SteamDataItems.Clear();
        var items = SteamInstallationBackupService.InspectSteamData(SteamInfo.IsFound ? SteamInfo.SteamPath : null);
        foreach (var item in items)
        {
            SteamDataItems.Add(item);
        }

        SteamDataBackups.Clear();
        var backups = SteamInstallationBackupService.ListBackups(SteamDataBackupDirectory);
        foreach (var b in backups)
        {
            SteamDataBackups.Add(b);
        }

        SelectedSteamDataBackup = SteamDataBackups.FirstOrDefault();

        SteamDataStatusMessage = SteamInfo.IsFound
            ? $"Steam detectada em {SteamInfo.SteamPath} • {SteamDataBackups.Count} backup(s) disponível(is)."
            : "Instalação da Steam não detectada. Verifique na aba 'Status da Steam'.";

        if (IsGoogleDriveConnected)
        {
            _ = LoadCloudSteamDataBackupsAsync();
        }
    }

    private async Task LoadCloudSteamDataBackupsAsync()
    {
        try
        {
            var cloudBackups = await _engine.GoogleDrive.ListSteamDataBackupsAsync();
            if (cloudBackups.Count == 0) return;

            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
            {
                var localNames = SteamDataBackups
                    .Select(b => b.FileName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var added = 0;
                foreach (var c in cloudBackups)
                {
                    if (localNames.Contains(c.FileName)) continue;

                    SteamDataBackups.Add(new SteamDataBackupInfo
                    {
                        FileName = c.FileName,
                        ZipFilePath = string.Empty,
                        IncludedItemsSummary = string.IsNullOrWhiteSpace(c.GameName) ? "Dados da Steam" : c.GameName,
                        TotalFiles = c.AchievementsCount,
                        TotalSizeBytes = c.FileSizeBytes,
                        CreatedAt = c.CreatedTime?.ToUniversalTime() ?? DateTime.UtcNow,
                        IsCloudOnly = true,
                        CloudFileId = c.FileId
                    });
                    added++;
                }

                if (added > 0 && SelectedSteamDataBackup == null)
                {
                    SelectedSteamDataBackup = SteamDataBackups.FirstOrDefault();
                }

                if (added > 0)
                {
                    SteamDataStatusMessage = SteamInfo.IsFound
                        ? $"Steam detectada • {SteamDataBackups.Count} backup(s) ({added} na nuvem)."
                        : $"{SteamDataBackups.Count} backup(s) disponível(is) ({added} na nuvem).";
                }
            });
        }
        catch
        {
            // Silencioso para não bloquear a tela caso o token da nuvem expire ou falhe em segundo plano
        }
    }

    private async Task CreateSteamDataBackupAsync()
    {
        if (!SteamInfo.IsFound || string.IsNullOrWhiteSpace(SteamInfo.SteamPath))
        {
            MessageBox.Show("A instalação da Steam não foi encontrada.", "Dados da Steam", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var selectedKeys = SteamDataItems
            .Where(i => i.IsSelected && i.Exists)
            .Select(i => i.Key)
            .ToList();

        if (selectedKeys.Count == 0)
        {
            MessageBox.Show("Selecione ao menos uma pasta ou item existente da Steam para fazer backup.", "Dados da Steam", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        IsSteamDataBusy = true;
        var progress = new Progress<string>(msg => SteamDataStatusMessage = msg);

        try
        {
            var res = await SteamInstallationBackupService.CreateBackupAsync(
                SteamInfo.SteamPath,
                selectedKeys,
                SteamDataBackupDirectory,
                progress);

            if (res.Success)
            {
                string cloudInfo = string.Empty;
                if (UploadSteamDataToCloudOnBackup && IsGoogleDriveConnected && !string.IsNullOrWhiteSpace(res.OutputPath))
                {
                    try
                    {
                        SteamDataStatusMessage = "Enviando backup dos dados da Steam para o Google Drive...";
                        var summary = string.Join(", ", selectedKeys);
                        var uploadProg = new Progress<double>(pct =>
                            SteamDataStatusMessage = $"Enviando para o Google Drive... {pct:0}%");
                        await _engine.GoogleDrive.UploadSteamDataBackupAsync(
                            res.OutputPath,
                            summary,
                            res.FilesProcessed,
                            uploadProg);
                        cloudInfo = "\n\n☁️ Enviado com sucesso para a nuvem (SteamSaveMigrator_Backups/SteamDataBackups).";
                    }
                    catch (Exception ex)
                    {
                        cloudInfo = $"\n\n⚠️ Falha ao enviar para a nuvem: {ex.Message}";
                    }
                }

                RefreshSteamData();
                SteamDataStatusMessage = res.Message;

                var warnText = res.Warnings.Count > 0
                    ? $"\n\nAvisos ({res.Warnings.Count} arquivo(s) em uso ou ignorados):\n" + string.Join("\n", res.Warnings.Take(5))
                    : string.Empty;

                MessageBox.Show(
                    $"{res.Message}\n\nArquivo gerado:\n{res.OutputPath}{cloudInfo}{warnText}",
                    "Backup dos Dados da Steam Concluído",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                RefreshSteamData();
                SteamDataStatusMessage = res.Message;
                MessageBox.Show(res.Message, "Erro no Backup", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            IsSteamDataBusy = false;
        }
    }

    private async Task RestoreSelectedSteamDataBackupAsync()
    {
        if (SelectedSteamDataBackup == null) return;

        var targetZipPath = SelectedSteamDataBackup.ZipFilePath;
        if (SelectedSteamDataBackup.IsCloudOnly && !string.IsNullOrWhiteSpace(SelectedSteamDataBackup.CloudFileId))
        {
            IsSteamDataBusy = true;
            try
            {
                SteamDataStatusMessage = $"Baixando '{SelectedSteamDataBackup.FileName}' do Google Drive...";
                Directory.CreateDirectory(SteamDataBackupDirectory);
                var localTarget = Path.Combine(SteamDataBackupDirectory, SelectedSteamDataBackup.FileName);
                var dlProg = new Progress<double>(pct =>
                    SteamDataStatusMessage = $"Baixando da nuvem... {pct:0}%");

                targetZipPath = await _engine.GoogleDrive.DownloadBackupAsync(
                    SelectedSteamDataBackup.CloudFileId,
                    localTarget,
                    dlProg);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erro ao baixar backup da nuvem: {ex.Message}", "Erro na Nuvem", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            finally
            {
                IsSteamDataBusy = false;
            }
        }

        await RestoreSteamDataZipAsync(targetZipPath, SelectedSteamDataBackup.IncludedItemsSummary);
    }

    private async Task UploadSelectedSteamDataBackupToCloudAsync()
    {
        if (SelectedSteamDataBackup == null || SelectedSteamDataBackup.IsCloudOnly) return;

        if (!IsGoogleDriveConnected)
        {
            MessageBox.Show("Conecte sua conta do Google Drive na aba 'Nuvem & Monitor' primeiro.", "Google Drive", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        IsSteamDataBusy = true;
        try
        {
            SteamDataStatusMessage = $"Enviando '{SelectedSteamDataBackup.FileName}' para a nuvem...";
            var progress = new Progress<double>(pct =>
                SteamDataStatusMessage = $"Enviando para o Google Drive... {pct:0}%");

            await _engine.GoogleDrive.UploadSteamDataBackupAsync(
                SelectedSteamDataBackup.ZipFilePath,
                SelectedSteamDataBackup.IncludedItemsSummary,
                SelectedSteamDataBackup.TotalFiles,
                progress);

            SteamDataStatusMessage = $"Backup '{SelectedSteamDataBackup.FileName}' enviado para SteamSaveMigrator_Backups/SteamDataBackups.";
            MessageBox.Show(
                $"Backup enviado com sucesso para o Google Drive!\n\nPasta: SteamSaveMigrator_Backups/SteamDataBackups\nArquivo: {SelectedSteamDataBackup.FileName}",
                "Envio para Nuvem Concluído",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            SteamDataStatusMessage = $"Erro ao enviar para nuvem: {ex.Message}";
            MessageBox.Show($"Não foi possível enviar o backup para a nuvem: {ex.Message}", "Erro na Nuvem", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsSteamDataBusy = false;
        }
    }

    private async Task ImportExternalSteamDataBackupAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Selecionar arquivo ZIP de backup dos dados da Steam",
            Filter = "Arquivos ZIP (*.zip)|*.zip",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() != true) return;

        var info = SteamInstallationBackupService.ReadBackupInfo(dialog.FileName);
        if (info == null)
        {
            MessageBox.Show(
                "O arquivo ZIP selecionado não contém um manifesto válido nem pastas userdata/config da Steam.",
                "Arquivo Inválido",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        await RestoreSteamDataZipAsync(dialog.FileName, info.IncludedItemsSummary);
    }

    private async Task RestoreSteamDataZipAsync(string zipPath, string itemsSummary)
    {
        if (!SteamInfo.IsFound || string.IsNullOrWhiteSpace(SteamInfo.SteamPath))
        {
            MessageBox.Show("A instalação da Steam de destino não foi encontrada.", "Dados da Steam", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (SteamInstallationBackupService.IsSteamRunning())
        {
            var runningChoice = MessageBox.Show(
                "A Steam parece estar aberta no momento. Para evitar arquivos bloqueados ou corrupção de dados ao restaurar 'userdata' e 'config', é altamente recomendado fechar a Steam antes.\n\nDeseja continuar mesmo assim?",
                "Steam em Execução",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (runningChoice != MessageBoxResult.Yes) return;
        }

        var confirm = MessageBox.Show(
            $"Deseja restaurar os dados da Steam?\n\nOrigem: {Path.GetFileName(zipPath)}\nItens: {itemsSummary}\nDestino: {SteamInfo.SteamPath}\n\n" +
            (CreateSafetyBackupBeforeSteamRestore
                ? "Um backup de segurança será criado automaticamente antes de sobrescrever os arquivos atuais."
                : "Atenção: os arquivos existentes no destino serão sobrescritos sem backup prévio."),
            "Confirmar Restauração dos Dados da Steam",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        IsSteamDataBusy = true;
        var progress = new Progress<string>(msg => SteamDataStatusMessage = msg);

        try
        {
            var res = await SteamInstallationBackupService.RestoreBackupAsync(
                zipPath,
                SteamInfo.SteamPath,
                CreateSafetyBackupBeforeSteamRestore,
                progress);

            RefreshSteamData();
            SteamDataStatusMessage = res.Message;

            if (res.Success)
            {
                var warnText = res.Warnings.Count > 0
                    ? $"\n\nAvisos ({res.Warnings.Count}):\n" + string.Join("\n", res.Warnings.Take(5))
                    : string.Empty;

                MessageBox.Show(
                    $"{res.Message}{warnText}\n\nReinicie a Steam caso ela estivesse aberta.",
                    "Restauração Concluída",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(res.Message, "Erro na Restauração", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            IsSteamDataBusy = false;
        }
    }

    private async Task DeleteSelectedSteamDataBackupAsync()
    {
        if (SelectedSteamDataBackup == null) return;

        var originLabel = SelectedSteamDataBackup.IsCloudOnly ? " (na nuvem Google Drive)" : string.Empty;
        var confirm = MessageBox.Show(
            $"Tem certeza que deseja excluir o backup{originLabel}:\n{SelectedSteamDataBackup.FileName}?",
            "Confirmar Exclusão",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        IsSteamDataBusy = true;
        try
        {
            if (SelectedSteamDataBackup.IsCloudOnly && !string.IsNullOrWhiteSpace(SelectedSteamDataBackup.CloudFileId))
            {
                var deleted = await _engine.GoogleDrive.DeleteBackupAsync(SelectedSteamDataBackup.CloudFileId);
                if (!deleted)
                {
                    MessageBox.Show("Não foi possível excluir o backup na nuvem.", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
            else if (File.Exists(SelectedSteamDataBackup.ZipFilePath))
            {
                File.Delete(SelectedSteamDataBackup.ZipFilePath);
            }

            RefreshSteamData();
            SteamDataStatusMessage = "Backup removido com sucesso.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não foi possível excluir o backup: {ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsSteamDataBusy = false;
        }
    }

    private void OpenSteamDataBackupFolder()
    {
        try
        {
            Directory.CreateDirectory(SteamDataBackupDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = SteamDataBackupDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não foi possível abrir a pasta: {ex.Message}", "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
