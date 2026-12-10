using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lensa;

public partial class OverlayWindow
{
    private Canvas? _activeRulerGroup;
    private Line? _activeRulerLine;
    private Border? _activeRulerBadge;
    private TextBlock? _activeRulerText;

    private void StartRulerAt(System.Windows.Point pos)
    {
        var group = new Canvas { IsHitTestVisible = false };
        var line = new Line
        {
            X1 = pos.X,
            Y1 = pos.Y,
            X2 = pos.X,
            Y2 = pos.Y,
            Stroke = new SolidColorBrush(_currentColor),
            StrokeThickness = 2,
            StrokeDashArray = [4, 3],
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };

        var label = new TextBlock
        {
            Text = "0 px",
            Foreground = System.Windows.Media.Brushes.White,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold
        };

        var badge = new Border
        {
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(230, 24, 24, 27)),
            BorderBrush = new SolidColorBrush(_currentColor),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 2, 6, 2),
            Child = label
        };

        Canvas.SetLeft(badge, pos.X + 8);
        Canvas.SetTop(badge, pos.Y - 24);

        group.Children.Add(line);
        group.Children.Add(badge);
        DrawingCanvas.Children.Add(group);

        _activeRulerGroup = group;
        _activeRulerLine = line;
        _activeRulerBadge = badge;
        _activeRulerText = label;
    }

    private void UpdateRulerTo(System.Windows.Point end)
    {
        if (_activeRulerLine == null || _activeRulerBadge == null || _activeRulerText == null)
            return;

        _activeRulerLine.X2 = end.X;
        _activeRulerLine.Y2 = end.Y;

        var dxPx = Math.Abs(end.X - _startPoint.X) * _dpiScaleX;
        var dyPx = Math.Abs(end.Y - _startPoint.Y) * _dpiScaleY;
        var distPx = Math.Sqrt(dxPx * dxPx + dyPx * dyPx);

        _activeRulerText.Text = $"{Math.Round(distPx):0} px  ({Math.Round(dxPx):0} × {Math.Round(dyPx):0})";

        var midX = (_startPoint.X + end.X) / 2.0;
        var midY = (_startPoint.Y + end.Y) / 2.0;
        Canvas.SetLeft(_activeRulerBadge, midX + 8);
        Canvas.SetTop(_activeRulerBadge, Math.Max(4, midY - 24));
    }

    private void FinishRuler()
    {
        if (_activeRulerGroup == null || _activeRulerLine == null)
            return;

        var dx = _activeRulerLine.X2 - _activeRulerLine.X1;
        var dy = _activeRulerLine.Y2 - _activeRulerLine.Y1;
        if (dx * dx + dy * dy < 9)
            DrawingCanvas.Children.Remove(_activeRulerGroup);
        else
            RecordAnnotation(_activeRulerGroup);

        _activeRulerGroup = null;
        _activeRulerLine = null;
        _activeRulerBadge = null;
        _activeRulerText = null;
    }

    private void PickColorAt(System.Windows.Point dipPos)
    {
        var physX = _monitorPhysicalBounds.Left + (int)Math.Round(dipPos.X * _dpiScaleX);
        var physY = _monitorPhysicalBounds.Top + (int)Math.Round(dipPos.Y * _dpiScaleY);

        var color = ScreenInspectorService.SamplePixelColor(physX, physY);
        var hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        ApplyActiveColor(color);
        ClipboardHelper.TrySetText(hex);
        HideLoupe();
        SelectTool(_previousTool);

        StatusNotification?.Invoke("Eyedropper", $"Copied {hex} & set as active color");
    }

    private async Task RunOcrOnRegionAsync(System.Drawing.Rectangle physicalBounds)
    {
        if (_isCapturing)
            return;

        _isCapturing = true;
        try
        {
            HideSelectionOverlay();
            HideLoupe();
            ColorPickerPopup.IsOpen = false;
            FloatingToolbar.Visibility = Visibility.Collapsed;

            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Task.Delay(40);

            var text = await OcrService.RecognizeRegionAsync(physicalBounds);
            if (!string.IsNullOrWhiteSpace(text))
            {
                ClipboardHelper.TrySetText(text);
                var preview = text.Length > 60 ? text[..60] + "…" : text;
                StatusNotification?.Invoke("OCR Copied", preview);
            }
            else
            {
                StatusNotification?.Invoke("OCR", "No text detected in selected region");
            }
        }
        catch (Exception ex)
        {
            StatusNotification?.Invoke("OCR Failed", ex.Message);
        }
        finally
        {
            FloatingToolbar.Visibility = Visibility.Visible;
            _isCapturing = false;
        }
    }

    private void ToggleLoupePin()
    {
        _isLoupePinned = !_isLoupePinned;
        var styleKey = _isLoupePinned ? "ActiveToolButtonStyle" : "ToolButtonStyle";
        LoupeButton.Style = (Style)FindResource(styleKey);
        if (!_isLoupePinned)
            HideLoupe();
    }

    private void UpdateLoupeIfAltHeld(System.Windows.Point dipPos)
    {
        var altHeld = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
        var showForEyedropper = _currentTool == DrawingTool.Eyedropper;
        if ((!altHeld && !_isLoupePinned && !showForEyedropper) || _isClickThrough || _activeTextBox != null)
        {
            HideLoupe();
            return;
        }

        var physX = _monitorPhysicalBounds.Left + (int)Math.Round(dipPos.X * _dpiScaleX);
        var physY = _monitorPhysicalBounds.Top + (int)Math.Round(dipPos.Y * _dpiScaleY);

        // Hide loupe briefly while sampling so it doesn't capture itself
        LoupeContainer.Visibility = Visibility.Collapsed;
        var (img, color) = ScreenInspectorService.CaptureLoupe(physX, physY);
        LoupeImage.Source = img;
        LoupeColorDot.Fill = new SolidColorBrush(color);
        LoupeHexText.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        var offsetX = dipPos.X + 24;
        var offsetY = dipPos.Y + 24;
        if (offsetX + 150 > Width) offsetX = dipPos.X - 166;
        if (offsetY + 175 > Height) offsetY = dipPos.Y - 185;

        Canvas.SetLeft(LoupeContainer, Math.Max(4, offsetX));
        Canvas.SetTop(LoupeContainer, Math.Max(4, offsetY));
        LoupeContainer.Visibility = Visibility.Visible;
    }

    private void HideLoupe()
    {
        LoupeContainer.Visibility = Visibility.Collapsed;
    }
}
