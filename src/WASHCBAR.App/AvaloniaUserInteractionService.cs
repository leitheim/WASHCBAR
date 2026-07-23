using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using WASHCBAR.App.ViewModels;

namespace WASHCBAR.App;

public sealed class AvaloniaUserInteractionService : IUserInteractionService
{
    public async Task<bool> ConfirmAsync(string title, string message)
    {
        Window owner = GetOwner();
        var result = new TaskCompletionSource<bool>();
        var dialog = new Window { Title = title, Width = 460, Height = 190, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false };
        var yes = new Button { Content = "Continue", MinWidth = 90 };
        var no = new Button { Content = "Cancel", MinWidth = 90 };
        yes.Click += (_, _) => { result.TrySetResult(true); dialog.Close(); };
        no.Click += (_, _) => { result.TrySetResult(false); dialog.Close(); };
        dialog.Closed += (_, _) => result.TrySetResult(false);
        dialog.Content = new StackPanel { Margin = new(18), Spacing = 16, Children = { new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { no, yes } } } };
        dialog.Show(owner);
        return await result.Task;
    }

    public async Task CopyAsync(string text)
    {
        if (GetOwner().Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
    }

    public async Task<string?> ChooseDiagnosticsPathAsync()
    {
        IStorageFile? file = await GetOwner().StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export sanitized diagnostics", SuggestedFileName = "washcbar-diagnostics.json", DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        });
        return file?.TryGetLocalPath();
    }

    private static Window GetOwner() => ((IClassicDesktopStyleApplicationLifetime)Avalonia.Application.Current!.ApplicationLifetime!).MainWindow!;
}
