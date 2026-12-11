using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using SteamSaveMigrator.Core.Services;
using SteamSaveMigrator.Wpf.Services;

namespace SteamSaveMigrator.Wpf.ViewModels;

/// <summary>
/// Extensão modular do MainViewModel para:
/// - Sistema de atualização automática baseada no GitHub (digao13/SteamSaveMigrator)
/// - Sistema de renderização/dimensionamento responsivo por resolução e escala de UI
/// - Integração com a janela modal de Configurações (ícone de engrenagem)
/// </summary>
public partial class MainViewModel
{
    private readonly GitHubUpdateService _updateService = new();

    // Configurações de Atualização Automática (GitHub)
    private bool _autoCheckUpdatesOnStartup = true;
    private bool _silentUpdateInstall = false;
    private bool _isCheckingUpdates;
    private bool _isDownloadingUpdate;
    private bool _hasUpdateAvailable;
    private bool _isUpdateBannerDismissed;
    private double _updateDownloadProgress;
    private string _updateStatusText = "Clique em 'Verificar Agora' para checar novas versões no GitHub.";
    private string _latestVersionDisplay = string.Empty;
    private string _latestReleaseNotes = string.Empty;
    private GitHubReleaseInfo? _latestReleaseInfo;
    private DateTime _lastAutoUpdateCheckUtc = DateTime.MinValue;
    private string _lastNotifiedUpdateVersion = string.Empty;
    private System.Windows.Threading.DispatcherTimer? _autoUpdateTimer;

    // Configurações de Resolução & Escala de Interface
    private string _selectedResolutionPreset = "Auto";
    private int _uiScalePercent = 100;
    private bool _rememberWindowSize = true;
    private double? _lastWindowWidth;
    private double? _lastWindowHeight;
    private bool _lastWindowMaximized;
    private string _appTheme = "Dark";

    // Eventos para comunicação com MainWindow
    public event Action<bool>? DisplaySettingsChanged;
    public event Action? OpenSettingsRequested;
    public event Action? RequestAppShutdownForUpdate;

    // Comandos
    public ICommand CheckForUpdatesCommand { get; private set; } = null!;
    public ICommand DownloadAndInstallUpdateCommand { get; private set; } = null!;
    public ICommand OpenGitHubReleasePageCommand { get; private set; } = null!;
    public ICommand OpenSettingsCommand { get; private set; } = null!;
    public ICommand ApplyDisplaySettingsCommand { get; private set; } = null!;
    public ICommand ResetDisplaySettingsCommand { get; private set; } = null!;
    public ICommand ToggleThemeCommand { get; private set; } = null!;
    public ICommand DismissUpdateBannerCommand { get; private set; } = null!;

    public IReadOnlyList<ResolutionPresetOption> ResolutionPresets => WindowDisplayService.Presets;
    public string CurrentScreenSummary => WindowDisplayService.GetCurrentScreenSummary();

    private void InitializeUpdatesAndDisplay(UserSettings userSettings)
    {
        _autoCheckUpdatesOnStartup = userSettings.AutoCheckUpdatesOnStartup;
        _silentUpdateInstall = userSettings.SilentUpdateInstall;
        _selectedResolutionPreset = userSettings.ResolutionPreset;
        _uiScalePercent = userSettings.UiScalePercent;
        _rememberWindowSize = userSettings.RememberWindowSize;
        _lastWindowWidth = userSettings.LastWindowWidth;
        _lastWindowHeight = userSettings.LastWindowHeight;
        _lastWindowMaximized = userSettings.LastWindowMaximized;
        _appTheme = userSettings.AppTheme;
        ThemeService.ApplyTheme(_appTheme);

        ToggleThemeCommand = new RelayCommand(() =>
        {
            AppTheme = IsLightTheme ? "Dark" : "Light";
        });
        DismissUpdateBannerCommand = new RelayCommand(() =>
        {
            _isUpdateBannerDismissed = true;
            OnPropertyChanged(nameof(ShowUpdateBanner));
        });

        CheckForUpdatesCommand = new RelayCommand(async () => await CheckForUpdatesAsync(silent: false), () => !IsCheckingUpdates && !IsDownloadingUpdate);
        DownloadAndInstallUpdateCommand = new RelayCommand(async () => await DownloadAndInstallUpdateAsync(), () => HasUpdateAvailable && !IsDownloadingUpdate && _latestReleaseInfo != null);
        OpenGitHubReleasePageCommand = new RelayCommand(OpenGitHubReleasePage);
        OpenSettingsCommand = new RelayCommand(() => OpenSettingsRequested?.Invoke());
        ApplyDisplaySettingsCommand = new RelayCommand(() =>
        {
            SaveCurrentSettings();
            DisplaySettingsChanged?.Invoke(true);
            SettingsSavedFeedback = "✓ Resolução e escala aplicadas!";
        });
        ResetDisplaySettingsCommand = new RelayCommand(() =>
        {
            SelectedResolutionPreset = "Auto";
            UiScalePercent = 100;
            RememberWindowSize = true;
            _lastWindowWidth = null;
            _lastWindowHeight = null;
            _lastWindowMaximized = false;
            SaveCurrentSettings();
            DisplaySettingsChanged?.Invoke(true);
            SettingsSavedFeedback = "✓ Exibição restaurada para Automático (100%)";
        });
    }

    // =========================================================================
    // PROPRIEDADES DE ATUALIZAÇÃO (GITHUB)
    // =========================================================================

    public bool AutoCheckUpdatesOnStartup
    {
        get => _autoCheckUpdatesOnStartup;
        set
        {
            if (SetProperty(ref _autoCheckUpdatesOnStartup, value))
            {
                SaveCurrentSettings();
            }
        }
    }

    public bool SilentUpdateInstall
    {
        get => _silentUpdateInstall;
        set
        {
            if (SetProperty(ref _silentUpdateInstall, value))
            {
                SaveCurrentSettings();
            }
        }
    }

    public bool IsCheckingUpdates
    {
        get => _isCheckingUpdates;
        set => SetProperty(ref _isCheckingUpdates, value);
    }

    public bool IsDownloadingUpdate
    {
        get => _isDownloadingUpdate;
        set
        {
            if (SetProperty(ref _isDownloadingUpdate, value))
            {
                OnPropertyChanged(nameof(UpdateBannerText));
            }
        }
    }

    public bool HasUpdateAvailable
    {
        get => _hasUpdateAvailable;
        set
        {
            if (SetProperty(ref _hasUpdateAvailable, value))
            {
                if (value) _isUpdateBannerDismissed = false;
                OnPropertyChanged(nameof(UpdateBadgeText));
                OnPropertyChanged(nameof(ShowUpdateBanner));
                OnPropertyChanged(nameof(UpdateBannerMessage));
                OnPropertyChanged(nameof(UpdateBannerText));
            }
        }
    }

    public bool ShowUpdateBanner => HasUpdateAvailable && !_isUpdateBannerDismissed;

    public string UpdateBannerMessage => HasUpdateAvailable && !string.IsNullOrWhiteSpace(LatestVersionDisplay)
        ? $"🚀 Nova atualização disponível ({LatestVersionDisplay})! Clique em 'Atualizar Agora' para instalar."
        : string.Empty;

    public string UpdateBannerText => IsDownloadingUpdate ? UpdateStatusText : UpdateBannerMessage;

    /// <summary>
    /// Registra uma entrada simplificada e legível no Histórico do Monitor (thread-safe).
    /// </summary>
    public void AddActivityLog(string icon, string summary)
    {
        if (string.IsNullOrWhiteSpace(icon) || string.IsNullOrWhiteSpace(summary)) return;
        var line = $"[{DateTime.Now:HH:mm}] {icon} {summary}";
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => AddWatcherLog(line));
        }
        else
        {
            AddWatcherLog(line);
        }
    }

    public double UpdateDownloadProgress
    {
        get => _updateDownloadProgress;
        set => SetProperty(ref _updateDownloadProgress, value);
    }

    public string UpdateStatusText
    {
        get => _updateStatusText;
        set
        {
            if (SetProperty(ref _updateStatusText, value))
            {
                OnPropertyChanged(nameof(UpdateBannerText));
            }
        }
    }

    public string LatestVersionDisplay
    {
        get => _latestVersionDisplay;
        set
        {
            if (SetProperty(ref _latestVersionDisplay, value))
            {
                OnPropertyChanged(nameof(UpdateBadgeText));
            }
        }
    }

    public string UpdateBadgeText => HasUpdateAvailable && !string.IsNullOrWhiteSpace(LatestVersionDisplay)
        ? $"⬆ Nova versão {LatestVersionDisplay}"
        : string.Empty;

    public string LatestReleaseNotes
    {
        get => _latestReleaseNotes;
        set
        {
            if (SetProperty(ref _latestReleaseNotes, value))
            {
                OnPropertyChanged(nameof(HasReleaseNotes));
            }
        }
    }

    public bool HasReleaseNotes => !string.IsNullOrWhiteSpace(LatestReleaseNotes);

    // =========================================================================
    // PROPRIEDADES DE RESOLUÇÃO & ESCALA
    // =========================================================================

    public string SelectedResolutionPreset
    {
        get => _selectedResolutionPreset;
        set
        {
            if (SetProperty(ref _selectedResolutionPreset, value))
            {
                SaveCurrentSettings();
                DisplaySettingsChanged?.Invoke(true);
            }
        }
    }

    public int UiScalePercent
    {
        get => _uiScalePercent;
        set
        {
            var clamped = Math.Clamp(value, 85, 125);
            if (SetProperty(ref _uiScalePercent, clamped))
            {
                OnPropertyChanged(nameof(UiScaleDisplay));
                SaveCurrentSettings();
                DisplaySettingsChanged?.Invoke(false);
            }
        }
    }

    public string UiScaleDisplay => $"{UiScalePercent}%";

    public bool RememberWindowSize
    {
        get => _rememberWindowSize;
        set
        {
            if (SetProperty(ref _rememberWindowSize, value))
            {
                SaveCurrentSettings();
            }
        }
    }

    public string AppTheme
    {
        get => _appTheme;
        set
        {
            var normalized = string.Equals(value, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";
            if (SetProperty(ref _appTheme, normalized))
            {
                ThemeService.ApplyTheme(normalized);
                OnPropertyChanged(nameof(IsLightTheme));
                OnPropertyChanged(nameof(ThemeToggleIcon));
                OnPropertyChanged(nameof(ThemeToggleTooltip));
                SaveCurrentSettings();
            }
        }
    }

    public bool IsLightTheme
    {
        get => string.Equals(_appTheme, "Light", StringComparison.OrdinalIgnoreCase);
        set => AppTheme = value ? "Light" : "Dark";
    }

    public string ThemeToggleIcon => IsLightTheme ? "🌙" : "☀️";
    public string ThemeToggleTooltip => IsLightTheme ? "Alternar para Tema Escuro (Obsidian)" : "Alternar para Tema Claro (Daylight)";

    public void UpdateCapturedWindowGeometry(double? width, double? height, bool isMaximized)
    {
        _lastWindowWidth = width;
        _lastWindowHeight = height;
        _lastWindowMaximized = isMaximized;
        SaveCurrentSettings();
    }

    public UserSettings BuildCurrentDisplaySettingsSnapshot()
    {
        return new UserSettings
        {
            ResolutionPreset = _selectedResolutionPreset,
            UiScalePercent = _uiScalePercent,
            RememberWindowSize = _rememberWindowSize,
            LastWindowWidth = _lastWindowWidth,
            LastWindowHeight = _lastWindowHeight,
            LastWindowMaximized = _lastWindowMaximized
        };
    }

    // =========================================================================
    // MÉTODOS DE ATUALIZAÇÃO VIA GITHUB
    // =========================================================================

    public void StartPeriodicUpdateChecks()
    {
        if (_autoUpdateTimer != null) return;
        _autoUpdateTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(30)
        };
        _autoUpdateTimer.Tick += (_, _) => _ = CheckForUpdatesIfDueAsync(minIntervalMinutes: 25);
        _autoUpdateTimer.Start();
    }

    public async Task CheckForUpdatesIfDueAsync(int minIntervalMinutes = 10)
    {
        if (!AutoCheckUpdatesOnStartup || IsCheckingUpdates || IsDownloadingUpdate || HasUpdateAvailable) return;
        if ((DateTime.UtcNow - _lastAutoUpdateCheckUtc).TotalMinutes < minIntervalMinutes) return;
        await CheckForUpdatesAsync(silent: true);
    }

    public async Task CheckForUpdatesOnStartupIfEnabledAsync()
    {
        if (!AutoCheckUpdatesOnStartup) return;
        await CheckForUpdatesAsync(silent: true);
    }

    public async Task CheckForUpdatesAsync(bool silent = false)
    {
        if (IsCheckingUpdates || IsDownloadingUpdate) return;

        _lastAutoUpdateCheckUtc = DateTime.UtcNow;
        IsCheckingUpdates = true;
        if (!silent)
        {
            UpdateStatusText = "Consultando GitHub (digao13/SteamSaveMigrator)...";
        }

        try
        {
            var result = await _updateService.CheckForUpdatesAsync(AppVersion);

            if (!result.Success)
            {
                if (!silent)
                {
                    UpdateStatusText = result.ErrorMessage;
                }
                return;
            }

            _latestReleaseInfo = result.LatestRelease;

            if (result.IsUpdateAvailable && result.LatestRelease != null)
            {
                HasUpdateAvailable = true;
                LatestVersionDisplay = $"v{result.LatestRelease.Version}";
                var formattedNotes = FormatReleaseNotesForDisplay(result.LatestRelease.ReleaseNotes);
                LatestReleaseNotes = string.IsNullOrWhiteSpace(formattedNotes)
                    ? "Nova versão disponível no GitHub."
                    : formattedNotes;
                UpdateStatusText = $"Nova versão disponível: v{result.LatestRelease.Version} (atual: v{AppVersion})";

                if (silent && !string.Equals(_lastNotifiedUpdateVersion, result.LatestRelease.Version, StringComparison.OrdinalIgnoreCase))
                {
                    _lastNotifiedUpdateVersion = result.LatestRelease.Version;
                    NotificationRequested?.Invoke(
                        "Atualização Disponível",
                        $"SteamSave Migrator v{result.LatestRelease.Version} está disponível no GitHub. Abra ⚙️ Configurações → Atualizações para instalar.",
                        true);
                }
            }
            else
            {
                HasUpdateAvailable = false;
                LatestVersionDisplay = $"v{AppVersion}";
                LatestReleaseNotes = FormatReleaseNotesForDisplay(result.LatestRelease?.ReleaseNotes);
                UpdateStatusText = $"Você já está usando a versão mais recente (v{AppVersion}).";
            }
        }
        finally
        {
            IsCheckingUpdates = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public async Task DownloadAndInstallUpdateAsync()
    {
        if (_latestReleaseInfo == null || IsDownloadingUpdate) return;

        if (string.IsNullOrWhiteSpace(_latestReleaseInfo.SetupDownloadUrl))
        {
            UpdateStatusText = "Instalador não encontrado na release. Abrindo página do GitHub...";
            OpenGitHubReleasePage();
            return;
        }

        IsDownloadingUpdate = true;
        UpdateDownloadProgress = 0;
        UpdateStatusText = $"Baixando {_latestReleaseInfo.SetupFileName}...";

        try
        {
            var progress = new Progress<double>(pct =>
            {
                UpdateDownloadProgress = pct;
                UpdateStatusText = $"Baixando atualização... {pct:0}%";
            });

            var installerPath = await _updateService.DownloadUpdateAsync(_latestReleaseInfo, progress);
            UpdateStatusText = "Download concluído! Iniciando instalador...";

            if (GitHubUpdateService.LaunchInstaller(installerPath, SilentUpdateInstall))
            {
                RequestAppShutdownForUpdate?.Invoke();
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Falha ao baixar/instalar atualização: {ex.Message}";
            System.Windows.MessageBox.Show(
                $"Não foi possível concluir a atualização automática:\n\n{ex.Message}\n\nVocê pode baixar manualmente na página de Releases do GitHub.",
                "Atualização Automática",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            IsDownloadingUpdate = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private void OpenGitHubReleasePage()
    {
        var url = !string.IsNullOrWhiteSpace(_latestReleaseInfo?.HtmlUrl)
            ? _latestReleaseInfo.HtmlUrl
            : $"https://github.com/{GitHubUpdateService.DefaultOwner}/{GitHubUpdateService.DefaultRepo}/releases";

        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch { }
    }

    private static string FormatReleaseNotesForDisplay(string? rawMarkdown)
    {
        if (string.IsNullOrWhiteSpace(rawMarkdown)) return string.Empty;

        var text = rawMarkdown.Replace("\r\n", "\n").Trim();
        text = Regex.Replace(text, @"^\s{0,3}#{1,6}\s*", string.Empty, RegexOptions.Multiline);
        text = Regex.Replace(text, @"\*\*(.+?)\*\*", "$1");
        text = Regex.Replace(text, @"^\s*[-*]\s+", "• ", RegexOptions.Multiline);
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim();
    }
}
