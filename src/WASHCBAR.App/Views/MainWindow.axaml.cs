using Avalonia.Controls;
using Avalonia.Threading;
using System.ComponentModel;
using WASHCBAR.App.ViewModels;
namespace WASHCBAR.App.Views;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is INotifyPropertyChanged notifier) notifier.PropertyChanged += OnViewModelPropertyChanged;
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(MainWindowViewModel.Output)) return;
        Dispatcher.UIThread.Post(() => LogOutput.CaretIndex = LogOutput.Text?.Length ?? 0);
    }
}
