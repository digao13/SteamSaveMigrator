using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using SteamSaveMigrator.Core.Services;

namespace SteamSaveMigrator.Wpf.Services;

public record ResolutionPresetOption(string Key, string Label, string Description);

/// <summary>
/// Serviço responsável por calcular e aplicar dimensões responsivas e escala da interface
/// de acordo com a resolução e área útil (WorkArea / DPI) do monitor do usuário.
/// </summary>
public static class WindowDisplayService
{
    public static IReadOnlyList<ResolutionPresetOption> Presets { get; } = new[]
    {
        new ResolutionPresetOption("Auto", "Automático (Adaptativo à tela)", "Calcula ~84% da área útil do monitor respeitando DPI e barra de tarefas"),
        new ResolutionPresetOption("Compact", "Compacto (1024 × 680)", "Ideal para notebooks 1366×768 ou 1280×720"),
        new ResolutionPresetOption("HD", "Padrão HD (1200 × 760)", "Equilíbrio confortável para monitores 1600×900 ou 1080p com escala 125%"),
        new ResolutionPresetOption("FullHD", "Amplo Full HD (1380 × 840)", "Espaçoso para monitores 1920×1080 (100% DPI)"),
        new ResolutionPresetOption("QHD", "Ultra Amplo QHD (1560 × 920)", "Ideal para monitores 2560×1440 ou 4K")
    };

    /// <summary>
    /// Calcula a largura e altura alvo garantindo que a janela sempre caiba na área útil do monitor.
    /// </summary>
    public static (double Width, double Height) CalculateTargetSize(
        string? preset,
        Rect workArea,
        double? savedWidth,
        double? savedHeight,
        bool rememberSize)
    {
        var maxW = Math.Max(640, workArea.Width - 24);
        var maxH = Math.Max(480, workArea.Height - 24);

        double targetW;
        double targetH;

        if (rememberSize && string.Equals(preset, "Auto", StringComparison.OrdinalIgnoreCase)
            && savedWidth.HasValue && savedHeight.HasValue
            && savedWidth.Value >= 640 && savedHeight.Value >= 480)
        {
            targetW = savedWidth.Value;
            targetH = savedHeight.Value;
        }
        else
        {
            (targetW, targetH) = (preset ?? "Auto") switch
            {
                "Compact" => (1024.0, 680.0),
                "HD" => (1200.0, 760.0),
                "FullHD" => (1380.0, 840.0),
                "QHD" => (1560.0, 920.0),
                _ => (
                    Math.Clamp(workArea.Width * 0.84, 880.0, 1440.0),
                    Math.Clamp(workArea.Height * 0.84, 600.0, 900.0)
                )
            };
        }

        // Nunca ultrapassa a área útil real do monitor
        var finalW = Math.Min(targetW, maxW);
        var finalH = Math.Min(targetH, maxH);

        return (Math.Round(finalW), Math.Round(finalH));
    }

    /// <summary>
    /// Aplica resolução, limites mínimos seguros, centralização na WorkArea e escala de UI na janela.
    /// </summary>
    public static void ApplyToWindow(Window window, UserSettings settings, FrameworkElement? scaleTarget = null, bool forcePreset = false)
    {
        var workArea = SystemParameters.WorkArea;

        // Limites mínimos dinâmicos que nunca impedem a janela de caber em telas menores
        window.MinWidth = Math.Min(820, Math.Max(600, workArea.Width - 40));
        window.MinHeight = Math.Min(580, Math.Max(460, workArea.Height - 40));

        var remember = settings.RememberWindowSize && !forcePreset;
        var (w, h) = CalculateTargetSize(
            settings.ResolutionPreset,
            workArea,
            settings.LastWindowWidth,
            settings.LastWindowHeight,
            remember);

        if (window.WindowState == WindowState.Maximized && forcePreset)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Width = w;
        window.Height = h;

        // Centraliza na área útil do monitor
        window.Left = workArea.Left + Math.Max(0, (workArea.Width - w) / 2.0);
        window.Top = workArea.Top + Math.Max(0, (workArea.Height - h) / 2.0);

        if (remember && settings.LastWindowMaximized)
        {
            window.WindowState = WindowState.Maximized;
        }

        ApplyUiScale(scaleTarget, settings.UiScalePercent);
    }

    /// <summary>
    /// Aplica escala proporcional (85% a 125%) ao conteúdo raiz da janela.
    /// </summary>
    public static void ApplyUiScale(FrameworkElement? scaleTarget, int scalePercent)
    {
        if (scaleTarget == null) return;
        var clamped = Math.Clamp(scalePercent, 85, 125);
        var factor = clamped / 100.0;

        if (Math.Abs(factor - 1.0) < 0.001)
        {
            scaleTarget.LayoutTransform = Transform.Identity;
        }
        else
        {
            scaleTarget.LayoutTransform = new ScaleTransform(factor, factor);
        }
    }

    /// <summary>
    /// Captura as dimensões atuais da janela para persistência segura (quando RememberWindowSize está ativo).
    /// </summary>
    public static void CaptureWindowGeometry(Window window, UserSettings settings)
    {
        if (!settings.RememberWindowSize) return;

        settings.LastWindowMaximized = window.WindowState == WindowState.Maximized;

        if (window.WindowState == WindowState.Normal)
        {
            if (window.ActualWidth >= 640 && window.ActualHeight >= 480)
            {
                settings.LastWindowWidth = Math.Round(window.ActualWidth);
                settings.LastWindowHeight = Math.Round(window.ActualHeight);
            }
        }
        else if (window.RestoreBounds.Width >= 640 && window.RestoreBounds.Height >= 480)
        {
            settings.LastWindowWidth = Math.Round(window.RestoreBounds.Width);
            settings.LastWindowHeight = Math.Round(window.RestoreBounds.Height);
        }
    }

    /// <summary>
    /// Retorna uma descrição legível da resolução atual da área útil do monitor.
    /// </summary>
    public static string GetCurrentScreenSummary()
    {
        var wa = SystemParameters.WorkArea;
        return $"{Math.Round(SystemParameters.PrimaryScreenWidth)}×{Math.Round(SystemParameters.PrimaryScreenHeight)} (área útil: {Math.Round(wa.Width)}×{Math.Round(wa.Height)})";
    }
}
