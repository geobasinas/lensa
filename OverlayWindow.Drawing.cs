using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Lensa;

public partial class OverlayWindow
{
    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(DrawingCanvas);

        // Double-click any annotation to jump straight into Edit mode on it
        if (e.ClickCount == 2 && _currentTool is not (DrawingTool.RegionCapture or DrawingTool.OcrCopy or DrawingTool.Eyedropper) && HitTestAnnotation(pos) != null)
        {
            SelectTool(DrawingTool.Edit);
            EditAnnotationAt(pos);
            return;
        }

        if (_currentTool == DrawingTool.Move)
        {
            CommitActiveTextBox();
            StartMoveAt(pos);
            return;
        }

        if (_currentTool == DrawingTool.Edit)
        {
            CommitActiveTextBox();
            EditAnnotationAt(pos);
            return;
        }

        if (_currentTool == DrawingTool.Text)
        {
            CommitActiveTextBox();
            CreateTextBoxAt(pos);
            return;
        }

        if (_currentTool == DrawingTool.StepBadge)
        {
            CommitActiveTextBox();
            PlaceStepBadgeAt(pos);
            return;
        }

        if (_currentTool == DrawingTool.Eyedropper)
        {
            CommitActiveTextBox();
            PickColorAt(pos);
            return;
        }

        CommitActiveTextBox();
        _isDrawing = true;
        _startPoint = pos;
        DrawingCanvas.CaptureMouse();

        switch (_currentTool)
        {
            case DrawingTool.Pen:
            case DrawingTool.Highlighter:
                _freehandPoints.Clear();
                _freehandPoints.Add(pos);
                _activePath = DrawingGeometryHelper.CreateFreehandPath(_currentColor, _currentTool == DrawingTool.Highlighter, _strokeThickness);
                _activePath.Data = DrawingGeometryHelper.BuildSmoothFreehandGeometry(_freehandPoints);
                DrawingCanvas.Children.Add(_activePath);
                break;

            case DrawingTool.Line:
                _activeLine = DrawingGeometryHelper.CreateLineShape(_currentColor, _strokeThickness);
                _activeLine.X1 = pos.X;
                _activeLine.Y1 = pos.Y;
                _activeLine.X2 = pos.X;
                _activeLine.Y2 = pos.Y;
                DrawingCanvas.Children.Add(_activeLine);
                break;

            case DrawingTool.Arrow:
                _activePath = DrawingGeometryHelper.CreateArrowPath(_currentColor, _strokeThickness);
                DrawingCanvas.Children.Add(_activePath);
                break;

            case DrawingTool.Rectangle:
                _activeRect = DrawingGeometryHelper.CreateRectangleShape(_currentColor, _strokeThickness);
                Canvas.SetLeft(_activeRect, pos.X);
                Canvas.SetTop(_activeRect, pos.Y);
                _activeRect.Width = 0;
                _activeRect.Height = 0;
                DrawingCanvas.Children.Add(_activeRect);
                break;

            case DrawingTool.Ellipse:
                _activeEllipse = DrawingGeometryHelper.CreateEllipseShape(_currentColor, _strokeThickness);
                Canvas.SetLeft(_activeEllipse, pos.X);
                Canvas.SetTop(_activeEllipse, pos.Y);
                _activeEllipse.Width = 0;
                _activeEllipse.Height = 0;
                DrawingCanvas.Children.Add(_activeEllipse);
                break;

            case DrawingTool.Ruler:
                StartRulerAt(pos);
                break;

            case DrawingTool.Eraser:
                EraseAt(pos);
                break;

            case DrawingTool.OcrCopy:
            case DrawingTool.RegionCapture:
                Canvas.SetLeft(SelectionRect, pos.X);
                Canvas.SetTop(SelectionRect, pos.Y);
                SelectionRect.Width = 0;
                SelectionRect.Height = 0;
                SelectionRect.Visibility = Visibility.Visible;
                SelectionSizeBadge.Visibility = Visibility.Visible;
                break;
        }
    }

    private void Canvas_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var pos = e.GetPosition(DrawingCanvas);
        UpdateLoupeIfAltHeld(pos);

        if (!_isDrawing)
            return;

        var shiftHeld = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

        switch (_currentTool)
        {
            case DrawingTool.Move:
                UpdateMoveTo(pos);
                break;

            case DrawingTool.Edit:
                UpdateEditHandleTo(pos);
                break;

            case DrawingTool.Pen:
            case DrawingTool.Highlighter:
                if (_activePath != null)
                {
                    var last = _freehandPoints[^1];
                    var dx = pos.X - last.X;
                    var dy = pos.Y - last.Y;
                    if (dx * dx + dy * dy >= 4.0)
                    {
                        _freehandPoints.Add(pos);
                        _activePath.Data = DrawingGeometryHelper.BuildSmoothFreehandGeometry(_freehandPoints);
                    }
                }
                break;

            case DrawingTool.Line:
                if (_activeLine != null)
                {
                    var end = shiftHeld ? SnapTo45Degrees(_startPoint, pos) : pos;
                    _activeLine.X2 = end.X;
                    _activeLine.Y2 = end.Y;
                }
                break;

            case DrawingTool.Arrow:
                if (_activePath != null)
                {
                    var end = shiftHeld ? SnapTo45Degrees(_startPoint, pos) : pos;
                    _activePath.Data = DrawingGeometryHelper.BuildArrowGeometry(_startPoint, end, _strokeThickness);
                    _activePath.Tag = new ArrowEndpoints(_startPoint, end);
                }
                break;

            case DrawingTool.Rectangle:
                if (_activeRect != null)
                {
                    var (x, y, w, h) = ComputeBox(_startPoint, pos, shiftHeld);
                    Canvas.SetLeft(_activeRect, x);
                    Canvas.SetTop(_activeRect, y);
                    _activeRect.Width = w;
                    _activeRect.Height = h;
                }
                break;

            case DrawingTool.Ellipse:
                if (_activeEllipse != null)
                {
                    var (x, y, w, h) = ComputeBox(_startPoint, pos, shiftHeld);
                    Canvas.SetLeft(_activeEllipse, x);
                    Canvas.SetTop(_activeEllipse, y);
                    _activeEllipse.Width = w;
                    _activeEllipse.Height = h;
                }
                break;

            case DrawingTool.Ruler:
                UpdateRulerTo(shiftHeld ? SnapTo45Degrees(_startPoint, pos) : pos);
                break;

            case DrawingTool.Eraser:
                EraseAt(pos);
                break;

            case DrawingTool.OcrCopy:
            case DrawingTool.RegionCapture:
                var (rx, ry, rw, rh) = ComputeBox(_startPoint, pos, square: false);
                Canvas.SetLeft(SelectionRect, rx);
                Canvas.SetTop(SelectionRect, ry);
                SelectionRect.Width = rw;
                SelectionRect.Height = rh;

                var physW = (int)Math.Round(rw * _dpiScaleX);
                var physH = (int)Math.Round(rh * _dpiScaleY);
                SelectionSizeText.Text = $"{physW} × {physH}";
                Canvas.SetLeft(SelectionSizeBadge, rx);
                Canvas.SetTop(SelectionSizeBadge, Math.Max(4, ry - 26));
                break;
        }
    }

    private async void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawing)
            return;

        _isDrawing = false;
        DrawingCanvas.ReleaseMouseCapture();

        if (_currentTool is DrawingTool.RegionCapture or DrawingTool.OcrCopy)
        {
            var rx = Canvas.GetLeft(SelectionRect);
            var ry = Canvas.GetTop(SelectionRect);
            var rw = SelectionRect.Width;
            var rh = SelectionRect.Height;
            HideSelectionOverlay();

            if (rw >= 8 && rh >= 8)
            {
                var physX = _monitorPhysicalBounds.Left + (int)Math.Round(rx * _dpiScaleX);
                var physY = _monitorPhysicalBounds.Top + (int)Math.Round(ry * _dpiScaleY);
                var physW = Math.Max(1, (int)Math.Round(rw * _dpiScaleX));
                var physH = Math.Max(1, (int)Math.Round(rh * _dpiScaleY));
                var bounds = new System.Drawing.Rectangle(physX, physY, physW, physH);

                if (_currentTool == DrawingTool.OcrCopy)
                    await RunOcrOnRegionAsync(bounds);
                else
                    await CaptureAndCloseAsync(bounds);
            }
            return;
        }

        if (_currentTool == DrawingTool.Move)
        {
            FinishMove();
            return;
        }

        if (_currentTool == DrawingTool.Edit)
        {
            FinishEditHandle();
            return;
        }

        if (_currentTool == DrawingTool.Ruler)
        {
            FinishRuler();
            return;
        }

        if (_activePath != null)
        {
            if (_currentTool == DrawingTool.Pen &&
                ShapeRecognizer.TryRecognize(_freehandPoints, _currentColor, _strokeThickness) is { } snapped)
            {
                DrawingCanvas.Children.Remove(_activePath);
                DrawingCanvas.Children.Add(snapped);
                RecordAnnotation(snapped);
            }
            else
            {
                RecordAnnotation(_activePath);
            }
            _activePath = null;
        }
        else if (_activeLine != null)
        {
            var dx = _activeLine.X2 - _activeLine.X1;
            var dy = _activeLine.Y2 - _activeLine.Y1;
            if (dx * dx + dy * dy < 9)
                DrawingCanvas.Children.Remove(_activeLine);
            else
                RecordAnnotation(_activeLine);
            _activeLine = null;
        }
        else if (_activeRect != null)
        {
            if (_activeRect.Width < 3 && _activeRect.Height < 3)
                DrawingCanvas.Children.Remove(_activeRect);
            else
                RecordAnnotation(_activeRect);
            _activeRect = null;
        }
        else if (_activeEllipse != null)
        {
            if (_activeEllipse.Width < 3 && _activeEllipse.Height < 3)
                DrawingCanvas.Children.Remove(_activeEllipse);
            else
                RecordAnnotation(_activeEllipse);
            _activeEllipse = null;
        }
    }

    private void PlaceStepBadgeAt(System.Windows.Point pos)
    {
        var diameter = Math.Clamp(24 + _strokeThickness * 2.0, 26, 52);
        var luminance = 0.299 * _currentColor.R + 0.587 * _currentColor.G + 0.114 * _currentColor.B;
        var textColor = luminance > 160 ? Colors.Black : Colors.White;

        var badge = new Border
        {
            Width = diameter,
            Height = diameter,
            CornerRadius = new CornerRadius(diameter / 2.0),
            Background = new SolidColorBrush(_currentColor),
            BorderBrush = new SolidColorBrush(Colors.White),
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 8,
                ShadowDepth = 2,
                Opacity = 0.45
            },
            Child = new TextBlock
            {
                Text = _nextStepNumber.ToString(),
                Foreground = new SolidColorBrush(textColor),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = Math.Max(12, diameter * 0.48),
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        _nextStepNumber++;
        Canvas.SetLeft(badge, pos.X - diameter / 2.0);
        Canvas.SetTop(badge, pos.Y - diameter / 2.0);
        DrawingCanvas.Children.Add(badge);
        RecordAnnotation(badge);
    }

    private void EraseAt(System.Windows.Point pos)
    {
        var hitRadius = Math.Max(10.0, _strokeThickness * 2.5);
        while (HitTestAnnotation(pos, hitRadius) is { } hit)
        {
            DrawingCanvas.Children.Remove(hit);
            _undoStack.Add(new CanvasAction(hit, ActionKind.Remove));
            _redoStack.Clear();
            UpdateHistoryButtonStates();
        }
    }

    private static (double X, double Y, double W, double H) ComputeBox(System.Windows.Point start, System.Windows.Point end, bool square)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var w = Math.Abs(dx);
        var h = Math.Abs(dy);

        if (square)
        {
            var side = Math.Max(w, h);
            w = side;
            h = side;
        }

        var x = dx >= 0 ? start.X : start.X - w;
        var y = dy >= 0 ? start.Y : start.Y - h;
        return (x, y, w, h);
    }

    private static System.Windows.Point SnapTo45Degrees(System.Windows.Point start, System.Windows.Point end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1)
            return end;

        var angle = Math.Atan2(dy, dx);
        var snapped = Math.Round(angle / (Math.PI / 4.0)) * (Math.PI / 4.0);
        return new System.Windows.Point(
            start.X + Math.Cos(snapped) * length,
            start.Y + Math.Sin(snapped) * length);
    }
}
