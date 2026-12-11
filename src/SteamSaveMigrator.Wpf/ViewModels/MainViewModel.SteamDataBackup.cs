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
            DeleteSelectedSteamDataBackup,
            () => !IsSteamDataBusy && SelectedSteamDataBackup != null);
        OpenSteamDataBackupFolderCommand = new RelayCommand(OpenSteamDataBackupFolder);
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

            RefreshSteamData();
            SteamDataStatusMessage = res.Message;

            if (res.Success)
            {
                var warnText = res.Warnings.Count > 0
                    ? $"\n\nAvisos ({res.Warnings.Count} arquivo(s) em uso ou ignorados):\n" + string.Join("\n", res.Warnings.Take(5))
                    : string.Empty;

                MessageBox.Show(
                    $"{res.Message}\n\nArquivo gerado:\n{res.OutputPath}{warnText}",
                    "Backup dos Dados da Steam Concluído",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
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
        await RestoreSteamDataZipAsync(SelectedSteamDataBackup.ZipFilePath, SelectedSteamDataBackup.IncludedItemsSummary);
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

    private void DeleteSelectedSteamDataBackup()
    {
        if (SelectedSteamDataBackup == null) return;

        var confirm = MessageBox.Show(
            $"Tem certeza que deseja excluir o backup:\n{SelectedSteamDataBackup.FileName}?",
            "Confirmar Exclusão",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            if (File.Exists(SelectedSteamDataBackup.ZipFilePath))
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
