using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PingMonitor;

/// <summary>Enkel dialogruta (Avalonia har ingen färdig MessageBox).</summary>
internal static class Dialog
{
    public static async Task InfoAsync(Window owner, string title, string message) =>
        await ShowAsync(owner, title, message, "OK", null);

    /// <summary>true om användaren valde huvudknappen.</summary>
    public static Task<bool> ConfirmAsync(Window owner, string title, string message, string primary, string secondary) =>
        ShowAsync(owner, title, message, primary, secondary);

    private static async Task<bool> ShowAsync(Window owner, string title, string message, string primary, string? secondary)
    {
        var dialog = new Window
        {
            Title = title,
            Icon = owner.Icon,
            CanResize = false,
            ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            MaxWidth = 460,
        };
        if (owner.TryFindResource("CardBrush", owner.ActualThemeVariant, out var bg)) dialog.Background = (IBrush?)bg;

        var ok = new Button { Content = primary, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        ok.Click += (_, _) => dialog.Close(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        if (secondary != null)
        {
            var cancel = new Button { Content = secondary, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center, IsCancel = true };
            cancel.Click += (_, _) => dialog.Close(false);
            buttons.Children.Add(cancel);
        }

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(24, 20, 24, 20),
            Spacing = 20,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 410 },
                buttons,
            },
        };
        dialog.Opened += (_, _) => ok.Focus();
        return await dialog.ShowDialog<bool>(owner);
    }
}
