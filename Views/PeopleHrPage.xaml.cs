using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class PeopleHrPage : Page
{
    private Dictionary<string, int> _sessionCounts = new();

    public PeopleHrPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (AppSessionStore.Current.HasPermission("users:manage"))
        {
            try
            {
                var res = await AppSessionStore.Current.Api.GetUserSessionCountsAsync();
                _sessionCounts = res.SessionCounts;
            }
            catch { }
        }
        RenderUsers();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await AppSessionStore.Current.RefreshWorkspaceAsync();
        await LoadAsync();
    }

    private void RenderUsers()
    {
        UsersPanel.Children.Clear();
        var users = AppSessionStore.Current.State?.Users ?? new();
        var subtle = ThemeHelper.SubtleBg(this);
        var secondary = ThemeHelper.TextSecondary(this);
        var accent = ThemeHelper.AccentText(this);

        if (users.Count == 0)
        {
            UsersPanel.Children.Add(new TextBlock { Text = "No staff profiles visible for your role.", Foreground = secondary });
            return;
        }

        foreach (var u in users)
        {
            var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
            var g = new Grid { ColumnSpacing = 12 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var pic = new PersonPicture
            {
                Width = 36,
                Height = 36,
                DisplayName = u.Name,
                Initials = string.IsNullOrWhiteSpace(u.AvatarInitials) ? "US" : u.AvatarInitials
            };
            Grid.SetColumn(pic, 0);

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock { Text = $"{u.Name}  (@{u.Username ?? u.Email})", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            left.Children.Add(new TextBlock { Text = $"{u.Title} · {u.Email} · Auth: {u.AuthType ?? "PASSWORD"}", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(left, 1);

            int sessions = _sessionCounts.TryGetValue(u.Id, out var c) ? c : 0;
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(new TextBlock { Text = u.Role, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = accent });
            if (sessions > 0)
                right.Children.Add(new TextBlock { Text = $"{sessions} active device(s)", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(right, 2);

            g.Children.Add(pic);
            g.Children.Add(left);
            g.Children.Add(right);
            card.Child = g;
            UsersPanel.Children.Add(card);
        }
    }
}
