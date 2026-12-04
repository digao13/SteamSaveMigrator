using System;
using System.Windows;
using System.Windows.Media;

namespace SteamSaveMigrator.Wpf.Services;

/// <summary>
/// Gerencia a alternância em tempo real entre Tema Escuro (Carbon Graphite — neutro elegante sem azulão)
/// e Tema Claro (Clean Daylight) com 100% dos controles usando DynamicResource e alto contraste WCAG.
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
            SetBrush(res, "BrushBgDark", "#F4F5F7");
            SetBrush(res, "BrushSurface", "#FFFFFF");
            SetBrush(res, "BrushSurfaceCard", "#FFFFFF");
            SetBrush(res, "BrushSurfaceLight", "#EEF0F4");

            SetBrush(res, "BrushInputBg", "#FFFFFF");
            SetBrush(res, "BrushHeaderBg", "#E9ECF1");
            SetBrush(res, "BrushSecondaryBtnBg", "#FFFFFF");
            SetBrush(res, "BrushSecondaryBtnHover", "#E9ECF1");
            SetBrush(res, "BrushSecondaryBtnActive", "#DDE2EA");
            SetBrush(res, "BrushRowHover", "#EDF2FA");
            SetBrush(res, "BrushRowSelected", "#E0E7FF");

            SetBrush(res, "BrushBorder", "#D1D5DB");
            SetBrush(res, "BrushBorderLight", "#9CA3AF");
            SetBrush(res, "BrushBorderAccent", "#6366F1");

            SetBrush(res, "BrushAccent", "#4F46E5");
            SetBrush(res, "BrushAccentHover", "#4338CA");
            SetBrush(res, "BrushAccentActive", "#3730A3");

            SetBrush(res, "BrushSteamGreen", "#059669");
            SetBrush(res, "BrushSteamGreenHover", "#047857");
            SetBrush(res, "BrushSteamGreenActive", "#065F46");
            SetBrush(res, "BrushSteamGreenText", "#047857");

            SetBrush(res, "BrushTextPrimary", "#111827");
            SetBrush(res, "BrushTextSecondary", "#4B5563");
            SetBrush(res, "BrushTextMuted", "#6B7280");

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
            // Carbon Graphite (Preto/Grafite Neutro Moderno + Violeta + Esmeralda)
            SetBrush(res, "BrushBgDark", "#0D0D11");
            SetBrush(res, "BrushSurface", "#141419");
            SetBrush(res, "BrushSurfaceCard", "#1A1A21");
            SetBrush(res, "BrushSurfaceLight", "#23232C");

            SetBrush(res, "BrushInputBg", "#111116");
            SetBrush(res, "BrushHeaderBg", "#16161C");
            SetBrush(res, "BrushSecondaryBtnBg", "#23232C");
            SetBrush(res, "BrushSecondaryBtnHover", "#2E2E3A");
            SetBrush(res, "BrushSecondaryBtnActive", "#191920");
            SetBrush(res, "BrushRowHover", "#262632");
            SetBrush(res, "BrushRowSelected", "#312E59");

            SetBrush(res, "BrushBorder", "#2D2D38");
            SetBrush(res, "BrushBorderLight", "#3E3E4D");
            SetBrush(res, "BrushBorderAccent", "#A78BFA");

            SetBrush(res, "BrushAccent", "#A78BFA");
            SetBrush(res, "BrushAccentHover", "#C4B5FD");
            SetBrush(res, "BrushAccentActive", "#7C3AED");

            SetBrush(res, "BrushSteamGreen", "#10B981");
            SetBrush(res, "BrushSteamGreenHover", "#059669");
            SetBrush(res, "BrushSteamGreenActive", "#047857");
            SetBrush(res, "BrushSteamGreenText", "#34D399");

            SetBrush(res, "BrushTextPrimary", "#F4F4F6");
            SetBrush(res, "BrushTextSecondary", "#B4B4BE");
            SetBrush(res, "BrushTextMuted", "#7E7E8B");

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
