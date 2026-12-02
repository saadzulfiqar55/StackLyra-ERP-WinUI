using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using StackLyra_ERP_WinUI.Services;
using Windows.System;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class SignInPage : Page
{
    public SignInPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var store = AppSessionStore.Current;
        TenantSlugBox.Text = store.SavedTenantSlug;

        if (!string.IsNullOrWhiteSpace(store.PendingSignInNotice))
        {
            ErrorBar.Severity = InfoBarSeverity.Warning;
            ErrorBar.Title = "Session ended";
            ErrorBar.Message = store.PendingSignInNotice;
            ErrorBar.IsOpen = true;
            store.PendingSignInNotice = null;
            return;
        }

        RestoreStatusText.Visibility = Visibility.Visible;
        SetBusy(true, "Checking session...");
        try
        {
            if (await store.TryRestoreSessionAsync())
            {
                MainWindow.Instance?.NavigateToShell();
                return;
            }
        }
        finally
        {
            RestoreStatusText.Visibility = Visibility.Collapsed;
            SetBusy(false);
        }
    }

    private void OnFieldKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        if (ReferenceEquals(sender, TenantSlugBox)) UsernameBox.Focus(FocusState.Programmatic);
        else if (ReferenceEquals(sender, UsernameBox)) PasswordBox.Focus(FocusState.Programmatic);
    }

    private void OnPasswordKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && SignInButton.IsEnabled)
            OnSignInClick(sender, e);
    }

    private async void OnSignInClick(object sender, RoutedEventArgs e)
    {
        ErrorBar.IsOpen = false;
        var slug = TenantSlugBox.Text.Trim();
        var user = UsernameBox.Text.Trim();
        var pass = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
        {
            ShowError("Enter your workspace ID, username or email, and password.");
            return;
        }

        SetBusy(true, "Signing in...");
        try
        {
            var auth = await AppSessionStore.Current.SignInAsync(slug, user, pass);
            if (!auth.Authenticated)
            {
                ShowError(auth.Error ?? "Authentication failed.");
                return;
            }
            MainWindow.Instance?.NavigateToShell();
        }
        catch (ApiException ex)
        {
            ShowError(ex.Message);
        }
        catch (HttpRequestException ex)
        {
            ShowError($"Unable to reach StackLyra servers. Check your internet connection ({ex.Message}).");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ShowError(string message)
    {
        ErrorBar.Severity = InfoBarSeverity.Error;
        ErrorBar.Title = "Sign-in failed";
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private void SetBusy(bool busy, string? label = null)
    {
        SignInButton.IsEnabled = !busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        SignInButton.Content = busy ? (label ?? "Working...") : "Sign in";
    }
}
