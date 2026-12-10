using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Lensa;

public partial class OverlayWindow
{
    private Border? _activeTextContainer;

    private void CreateTextBoxAt(System.Windows.Point pos)
    {
        var fontSize = Math.Clamp(16 + _strokeThickness * 1.5, 16, 48);
        var tb = new System.Windows.Controls.TextBox
        {
            Style = (Style)FindResource("InlineTextBoxStyle"),
            Foreground = new SolidColorBrush(_currentColor),
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            MinWidth = 90,
            AcceptsReturn = false,
            CaretBrush = new SolidColorBrush(_currentColor)
        };

        tb.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                CommitActiveTextBox();
                args.Handled = true;
            }
            else if (args.Key == Key.Escape && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
            {
                CommitActiveTextBox(cancel: true);
                args.Handled = true;
            }
        };

        var container = new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(205, 24, 24, 27)),
            BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 4, 10, 5),
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 16,
                ShadowDepth = 4,
                Opacity = 0.45
            },
            Child = tb
        };

        Canvas.SetLeft(container, pos.X);
        Canvas.SetTop(container, pos.Y - fontSize * 0.7);
        DrawingCanvas.Children.Add(container);
        _activeTextContainer = container;
        _activeTextBox = tb;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => tb.Focus());
    }

    private void CommitActiveTextBox(bool cancel = false)
    {
        if (_activeTextBox == null || _activeTextContainer == null)
            return;

        var tb = _activeTextBox;
        var container = _activeTextContainer;
        _activeTextBox = null;
        _activeTextContainer = null;

        var left = Canvas.GetLeft(container);
        var top = Canvas.GetTop(container);
        var text = tb.Text.Trim();
        var foreground = tb.Foreground;
        var fontSize = tb.FontSize;

        DrawingCanvas.Children.Remove(container);

        if (cancel || string.IsNullOrEmpty(text))
            return;

        var block = new TextBlock
        {
            Text = text,
            Foreground = foreground,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            IsHitTestVisible = false,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 4,
                ShadowDepth = 1,
                Opacity = 0.75
            }
        };

        Canvas.SetLeft(block, left + 10);
        Canvas.SetTop(block, top + 4);
        DrawingCanvas.Children.Add(block);
        RecordAnnotation(block);
    }
}
