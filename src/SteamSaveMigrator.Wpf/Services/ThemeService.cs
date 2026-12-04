using System;
using System.Windows;
using System.Windows.Media;

namespace SteamSaveMigrator.Wpf.Services;

/// <summary>
/// Gerencia a alternância em tempo real entre Tema Escuro (Obsidian Cyber)
/// e Tema Claro (Clean Daylight) com alto contraste WCAG AA/AAA sem bugs de cor.
/// </summary>
public static class ThemeService
{
    public static string CurrentTheme { get; private set; } = "Dark";

    public static void ApplyTheme(string? theme)
    {
        var isLight = string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase);
        CurrentTheme = isLight ? "Light" : "Dark";

        var res = System.Windows.Application.Current?.Resources;
        if (res == null) return;

        if (isLight)
        {
            SetBrush(res, "BrushBgDark", "#F1F5F9");
            SetBrush(res, "BrushSurface", "#FFFFFF");
            SetBrush(res, "BrushSurfaceCard", "#FFFFFF");
            SetBrush(res, "BrushSurfaceLight", "#E2E8F0");

            SetBrush(res, "BrushBorder", "#CBD5E1");
            SetBrush(res, "BrushBorderLight", "#94A3B8");
            SetBrush(res, "BrushBorderAccent", "#0284C7");

            SetBrush(res, "BrushAccent", "#0284C7");
            SetBrush(res, "BrushAccentHover", "#0369A1");
            SetBrush(res, "BrushAccentActive", "#075985");

            SetBrush(res, "BrushSteamGreen", "#059669");
            SetBrush(res, "BrushSteamGreenHover", "#047857");
            SetBrush(res, "BrushSteamGreenActive", "#065F46");
            SetBrush(res, "BrushSteamGreenText", "#ECFDF5");

            SetBrush(res, "BrushTextPrimary", "#0F172A");
            SetBrush(res, "BrushTextSecondary", "#334155");
            SetBrush(res, "BrushTextMuted", "#64748B");

            SetBrush(res, "BrushSuccess", "#059669");
            SetBrush(res, "BrushSuccessVibrant", "#059669");
            SetBrush(res, "BrushSuccessBg", "#DCFCE7");
            SetBrush(res, "BrushSuccessBorder", "#16A34A");

            SetBrush(res, "BrushWarning", "#D97706");
            SetBrush(res, "BrushWarningBg", "#FEF3C7");

            SetBrush(res, "BrushError", "#DC2626");
            SetBrush(res, "BrushErrorBg", "#FEE2E2");

            SetBrush(res, "BrushGold", "#B45309");
            SetBrush(res, "BrushGoldBg", "#FEF3C7");
            SetBrush(res, "BrushGoldBorder", "#D97706");
        }
        else
        {
            SetBrush(res, "BrushBgDark", "#0B0F19");
            SetBrush(res, "BrushSurface", "#111827");
            SetBrush(res, "BrushSurfaceCard", "#161F30");
            SetBrush(res, "BrushSurfaceLight", "#1E293B");

            SetBrush(res, "BrushBorder", "#2D3B52");
            SetBrush(res, "BrushBorderLight", "#3E5170");
            SetBrush(res, "BrushBorderAccent", "#38BDF8");

            SetBrush(res, "BrushAccent", "#38BDF8");
            SetBrush(res, "BrushAccentHover", "#7DD3FC");
            SetBrush(res, "BrushAccentActive", "#0284C7");

            SetBrush(res, "BrushSteamGreen", "#10B981");
            SetBrush(res, "BrushSteamGreenHover", "#059669");
            SetBrush(res, "BrushSteamGreenActive", "#047857");
            SetBrush(res, "BrushSteamGreenText", "#ECFDF5");

            SetBrush(res, "BrushTextPrimary", "#F8FAFC");
            SetBrush(res, "BrushTextSecondary", "#CBD5E1");
            SetBrush(res, "BrushTextMuted", "#94A3B8");

            SetBrush(res, "BrushSuccess", "#10B981");
            SetBrush(res, "BrushSuccessVibrant", "#34D399");
            SetBrush(res, "BrushSuccessBg", "#064E3B");
            SetBrush(res, "BrushSuccessBorder", "#10B981");

            SetBrush(res, "BrushWarning", "#F59E0B");
            SetBrush(res, "BrushWarningBg", "#451A03");

            SetBrush(res, "BrushError", "#EF4444");
            SetBrush(res, "BrushErrorBg", "#450A0A");

            SetBrush(res, "BrushGold", "#FBBF24");
            SetBrush(res, "BrushGoldBg", "#451A03");
            SetBrush(res, "BrushGoldBorder", "#D97706");
        }
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }
}
