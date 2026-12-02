using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace StackLyra_ERP_WinUI.Services;

/// <summary>
/// Resolves native Windows 11 Fluent ThemeResource brushes safely from code-behind.
/// </summary>
public static class ThemeHelper
{
    public static Brush GetBrush(FrameworkElement scope, string key, Color fallback)
    {
        if (Application.Current.Resources.TryGetValue(key, out var val) && val is Brush b)
            return b;

        var themeKey = scope.ActualTheme == ElementTheme.Dark ? "Dark" : "Light";
        foreach (var dict in Application.Current.Resources.MergedDictionaries)
        {
            if (dict.ThemeDictionaries.TryGetValue(themeKey, out var td) &&
                td is ResourceDictionary themeDict &&
                themeDict.TryGetValue(key, out var tv) &&
                tv is Brush tb)
            {
                return tb;
            }
            if (dict.TryGetValue(key, out var topVal) && topVal is Brush topBrush)
            {
                return topBrush;
            }
        }
        return new SolidColorBrush(fallback);
    }

    public static Brush TextPrimary(FrameworkElement scope) =>
        GetBrush(scope, "TextFillColorPrimaryBrush", Color.FromArgb(255, 28, 28, 28));

    public static Brush TextSecondary(FrameworkElement scope) =>
        GetBrush(scope, "TextFillColorSecondaryBrush", Color.FromArgb(255, 96, 96, 96));

    public static Brush CardBg(FrameworkElement scope) =>
        GetBrush(scope, "CardBackgroundFillColorDefaultBrush", Color.FromArgb(255, 252, 252, 252));

    public static Brush CardBorder(FrameworkElement scope) =>
        GetBrush(scope, "CardStrokeColorDefaultBrush", Color.FromArgb(25, 0, 0, 0));

    public static Brush SubtleBg(FrameworkElement scope) =>
        GetBrush(scope, "SubtleFillColorSecondaryBrush", Color.FromArgb(14, 0, 0, 0));

    public static Brush AccentFill(FrameworkElement scope) =>
        GetBrush(scope, "AccentFillColorDefaultBrush", Color.FromArgb(255, 0, 103, 192));

    public static Brush AccentText(FrameworkElement scope) =>
        GetBrush(scope, "AccentTextFillColorPrimaryBrush", Color.FromArgb(255, 0, 95, 184));

    public static Brush SuccessText(FrameworkElement scope) =>
        GetBrush(scope, "SystemFillColorSuccessBrush", Color.FromArgb(255, 15, 123, 15));

    public static Brush CautionText(FrameworkElement scope) =>
        GetBrush(scope, "SystemFillColorCautionBrush", Color.FromArgb(255, 157, 93, 0));

    public static Brush CriticalText(FrameworkElement scope) =>
        GetBrush(scope, "SystemFillColorCriticalBrush", Color.FromArgb(255, 196, 43, 28));
}
