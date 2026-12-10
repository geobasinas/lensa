using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Lensa;

public partial class OverlayWindow
{
    private void ToolButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tag && Enum.TryParse<DrawingTool>(tag, out var tool))
        {
            SelectTool(tool);
        }
    }

    private void DecreaseThickness_Click(object sender, RoutedEventArgs e) => SetThickness(_strokeThickness - 1);

    private void IncreaseThickness_Click(object sender, RoutedEventArgs e) => SetThickness(_strokeThickness + 1);

    private void CycleThickness_Click(object sender, RoutedEventArgs e)
    {
        var next = ThicknessPresets.FirstOrDefault(p => p > _strokeThickness);
        SetThickness(next > 0 ? next : ThicknessPresets[0]);
    }

    private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_activeTextBox != null)
            return;

        SetThickness(_strokeThickness + (e.Delta > 0 ? 1 : -1));
    }

    private void ColorPickerButton_Click(object sender, RoutedEventArgs e)
    {
        HexColorInput.Text = $"#{_currentColor.R:X2}{_currentColor.G:X2}{_currentColor.B:X2}";
        ColorPickerPopup.IsOpen = !ColorPickerPopup.IsOpen;
    }

    private void EyedropperFromPopup_Click(object sender, RoutedEventArgs e)
    {
        ColorPickerPopup.IsOpen = false;
        SelectTool(DrawingTool.Eyedropper);
    }

    private void HexColorInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        var raw = HexColorInput.Text.Trim();
        if (!raw.StartsWith('#'))
            raw = "#" + raw;

        try
        {
            if (System.Windows.Media.ColorConverter.ConvertFromString(raw) is System.Windows.Media.Color parsed)
            {
                ApplyActiveColor(parsed);
                ColorPickerPopup.IsOpen = false;
            }
        }
        catch
        {
            // Ignore invalid hex input
        }
        e.Handled = true;
    }

    private void ApplyActiveColor(System.Windows.Media.Color color, System.Windows.Controls.Button? selectedSwatch = null)
    {
        _currentColor = color;
        ActiveColorDot.Fill = new SolidColorBrush(color);
        HexColorInput.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        foreach (var child in ColorPanel.Children)
        {
            if (child is System.Windows.Controls.Button swatch)
                swatch.Tag = swatch == selectedSwatch ? "Selected" : null;
        }

        if (_activeTextBox != null)
            _activeTextBox.Foreground = new SolidColorBrush(_currentColor);

        ApplyStyleToSelectedShape(color: _currentColor);
    }

    private void ColorButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button clicked || clicked.Background is not SolidColorBrush brush)
            return;

        ApplyActiveColor(brush.Color, clicked);
        ColorPickerPopup.IsOpen = false;
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e) => UndoLast();

    private void RedoButton_Click(object sender, RoutedEventArgs e) => RedoLast();

    private void ClearCanvasButton_Click(object sender, RoutedEventArgs e)
    {
        CommitActiveTextBox(cancel: true);
        ClearAnnotations();
    }

    private void ClickThroughButton_Click(object sender, RoutedEventArgs e) => ToggleClickThrough();

    private void LoupeButton_Click(object sender, RoutedEventArgs e) => ToggleLoupePin();

    private void ClearButton_Click(object sender, RoutedEventArgs e) => ClearAndClose();

    private async void CaptureButton_Click(object sender, RoutedEventArgs e) => await CaptureAndCloseAsync();

    private void UndoLast()
    {
        CommitActiveTextBox();
        if (_undoStack.Count == 0)
            return;

        var action = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        ApplyAction(action, undo: true);
        _redoStack.Add(action);
        UpdateHistoryButtonStates();
    }

    private void RedoLast()
    {
        CommitActiveTextBox();
        if (_redoStack.Count == 0)
            return;

        var action = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        ApplyAction(action, undo: false);
        _undoStack.Add(action);
        UpdateHistoryButtonStates();
    }

    private void ApplyAction(CanvasAction action, bool undo)
    {
        switch (action.Kind)
        {
            case ActionKind.Add:
                if (undo) DrawingCanvas.Children.Remove(action.Element);
                else DrawingCanvas.Children.Add(action.Element);
                break;
            case ActionKind.Remove:
                if (undo) DrawingCanvas.Children.Add(action.Element);
                else DrawingCanvas.Children.Remove(action.Element);
                break;
            case ActionKind.Move:
                if (action.Element.RenderTransform is TranslateTransform tt)
                {
                    tt.X += undo ? -action.Dx : action.Dx;
                    tt.Y += undo ? -action.Dy : action.Dy;
                }
                break;
        }
    }

    private void RecordAnnotation(UIElement element)
    {
        _undoStack.Add(new CanvasAction(element, ActionKind.Add));
        _redoStack.Clear();
        UpdateHistoryButtonStates();
    }

    private void DragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingToolbar = true;
        var pos = e.GetPosition(RootGrid);
        _toolbarDragOffset = new System.Windows.Point(
            pos.X - FloatingToolbar.Margin.Left,
            pos.Y - FloatingToolbar.Margin.Top);
        DragHandle.CaptureMouse();
        e.Handled = true;
    }

    private void DragHandle_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDraggingToolbar)
            return;

        var pos = e.GetPosition(RootGrid);
        var newLeft = Math.Clamp(pos.X - _toolbarDragOffset.X, 8, Math.Max(8, Width - FloatingToolbar.ActualWidth - 8));
        var newTop = Math.Clamp(pos.Y - _toolbarDragOffset.Y, 8, Math.Max(8, Height - FloatingToolbar.ActualHeight - 8));
        FloatingToolbar.Margin = new Thickness(newLeft, newTop, 0, 0);
    }

    private void DragHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingToolbar)
            return;

        _isDraggingToolbar = false;
        DragHandle.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

        if (e.Key == Key.Escape && shift)
        {
            ClearAndClose();
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key == Key.Z && !shift)
        {
            UndoLast();
            e.Handled = true;
            return;
        }

        if ((ctrl && e.Key == Key.Y) || (ctrl && shift && e.Key == Key.Z))
        {
            RedoLast();
            e.Handled = true;
            return;
        }

        if (_activeTextBox == null)
        {
            switch (e.Key)
            {
                case Key.V: SelectTool(DrawingTool.Move); e.Handled = true; break;
                case Key.T: SelectTool(DrawingTool.Edit); e.Handled = true; break;
                case Key.D1: SelectTool(DrawingTool.Pen); e.Handled = true; break;
                case Key.D2: SelectTool(DrawingTool.Highlighter); e.Handled = true; break;
                case Key.D3: SelectTool(DrawingTool.Line); e.Handled = true; break;
                case Key.D4: SelectTool(DrawingTool.Arrow); e.Handled = true; break;
                case Key.D5: SelectTool(DrawingTool.Rectangle); e.Handled = true; break;
                case Key.D6: SelectTool(DrawingTool.Ellipse); e.Handled = true; break;
                case Key.D7: SelectTool(DrawingTool.Text); e.Handled = true; break;
                case Key.D9: SelectTool(DrawingTool.StepBadge); e.Handled = true; break;
                case Key.M: SelectTool(DrawingTool.Ruler); e.Handled = true; break;
                case Key.I: SelectTool(DrawingTool.Eyedropper); e.Handled = true; break;
                case Key.E: SelectTool(DrawingTool.Eraser); e.Handled = true; break;
                case Key.O: SelectTool(DrawingTool.OcrCopy); e.Handled = true; break;
                case Key.D8: SelectTool(DrawingTool.RegionCapture); e.Handled = true; break;
                case Key.Delete: ClearAnnotations(); e.Handled = true; break;
                case Key.OemOpenBrackets: SetThickness(_strokeThickness - 1); e.Handled = true; break;
                case Key.OemCloseBrackets: SetThickness(_strokeThickness + 1); e.Handled = true; break;
            }
        }
    }

    private void Window_KeyUp(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_isLoupePinned && e.Key is Key.LeftAlt or Key.RightAlt or Key.System)
        {
            HideLoupe();
        }
    }
}
