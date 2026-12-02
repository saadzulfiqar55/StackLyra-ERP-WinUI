using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using StackLyra_ERP_WinUI.Services;
using StackLyra_ERP_WinUI.Views;
using Windows.Graphics;
using Windows.UI;

namespace StackLyra_ERP_WinUI;

public sealed partial class MainWindow : Window
{
    public static MainWindow? Instance { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        Instance = this;

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new SizeInt32(1380, 860));

        RootContainer.ActualThemeChanged += (_, _) => UpdateTitleBarCaptionColors();

        ApplyTheme(AppSessionStore.Current.SavedTheme);
        RootFrame.Navigate(typeof(SignInPage));
    }

    public void ApplyTheme(ElementTheme theme)
    {
        RootContainer.RequestedTheme = theme;
        AppSessionStore.Current.SavedTheme = theme;
        UpdateTitleBarCaptionColors();
    }

    private void UpdateTitleBarCaptionColors()
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
            return;

        var titleBar = AppWindow.TitleBar;
        var effectiveTheme = RootContainer.RequestedTheme == ElementTheme.Default
            ? RootContainer.ActualTheme
            : RootContainer.RequestedTheme;

        bool isDark = effectiveTheme == ElementTheme.Dark;

        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

        if (isDark)
        {
            titleBar.PreferredTheme = TitleBarTheme.Dark;
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.ButtonHoverForegroundColor = Colors.White;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF);
            titleBar.ButtonPressedForegroundColor = Colors.White;
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF);
        }
        else
        {
            titleBar.PreferredTheme = TitleBarTheme.Light;
            titleBar.ButtonForegroundColor = Color.FromArgb(0xFF, 0x19, 0x19, 0x19);
            titleBar.ButtonHoverForegroundColor = Colors.Black;
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x0F, 0x00, 0x00, 0x00);
            titleBar.ButtonPressedForegroundColor = Colors.Black;
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x1A, 0x00, 0x00, 0x00);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0x88, 0x00, 0x00, 0x00);
        }
    }

    public void SetTitleSubtitle(string subtitle)
    {
        AppTitleBar.Subtitle = subtitle;
    }

    public void NavigateToShell()
    {
        RootFrame.Navigate(typeof(ShellPage));
    }

    public void NavigateToSignIn()
    {
        AppTitleBar.Subtitle = "Windows";
        RootFrame.Navigate(typeof(SignInPage));
    }
}
