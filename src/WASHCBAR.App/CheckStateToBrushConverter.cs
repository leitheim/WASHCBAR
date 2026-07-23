using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using WASHCBAR.Domain;

namespace WASHCBAR.App;

public sealed class CheckStateToBrushConverter : IValueConverter
{
    private static readonly IBrush ReadyBrush = Brush.Parse("#2E9E59");
    private static readonly IBrush AttentionBrush = Brush.Parse("#D98200");
    private static readonly IBrush ErrorBrush = Brush.Parse("#D63B3B");
    private static readonly IBrush NeutralBrush = Brush.Parse("#75808A");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        CheckState.Ready => ReadyBrush,
        CheckState.Attention => AttentionBrush,
        CheckState.Error => ErrorBrush,
        _ => NeutralBrush,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}
