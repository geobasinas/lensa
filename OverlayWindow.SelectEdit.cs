using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Lensa;

public partial class OverlayWindow
{
    private UIElement? _draggedElement;
    private TranslateTransform? _dragTransform;
    private System.Windows.Point _dragLastPos;
    private double _dragStartTx;
    private double _dragStartTy;

    // Shape edit selection & resize handles
    private Shape? _selectedEditShape;
    private readonly List<Ellipse> _editHandles = new();
    private int _activeHandleIndex = -1;

    private UIElement? HitTestAnnotation(System.Windows.Point pos, double hitRadius = 14.0)
    {
        var hitPen = new System.Windows.Media.Pen(System.Windows.Media.Brushes.Black, hitRadius);

        for (int i = DrawingCanvas.Children.Count - 1; i >= 0; i--)
        {
            var child = DrawingCanvas.Children[i];
            if (child == _activeTextContainer)
                continue;

            var offsetX = 0.0;
            var offsetY = 0.0;
            if (child.RenderTransform is TranslateTransform tt)
            {
                offsetX = tt.X;
                offsetY = tt.Y;
            }

            var adjustedPos = new System.Windows.Point(pos.X - offsetX, pos.Y - offsetY);

            if (child is Shape shape)
            {
                var left = Canvas.GetLeft(shape);
                var top = Canvas.GetTop(shape);
                var localPt = new System.Windows.Point(
                    adjustedPos.X - (double.IsNaN(left) ? 0 : left),
                    adjustedPos.Y - (double.IsNaN(top) ? 0 : top));

                var geom = shape.RenderedGeometry;
                if (geom != null && (geom.StrokeContains(hitPen, localPt) || geom.FillContains(localPt)))
                    return child;
            }
            else if (child is FrameworkElement fe)
            {
                var left = Canvas.GetLeft(fe);
                var top = Canvas.GetTop(fe);
                if (!double.IsNaN(left) && !double.IsNaN(top))
                {
                    var rect = new Rect(left - 6, top - 6, fe.ActualWidth + 12, fe.ActualHeight + 12);
                    if (rect.Contains(adjustedPos))
                        return child;
                }
            }
        }

        return null;
    }

    private void StartMoveAt(System.Windows.Point pos)
    {
        var hit = HitTestAnnotation(pos);
        if (hit == null)
            return;

        if (hit.RenderTransform is not TranslateTransform tt)
        {
            tt = new TranslateTransform();
            hit.RenderTransform = tt;
        }

        _draggedElement = hit;
        _dragTransform = tt;
        _dragStartTx = tt.X;
        _dragStartTy = tt.Y;
        _dragLastPos = pos;
        _isDrawing = true;
        DrawingCanvas.CaptureMouse();
    }

    private void UpdateMoveTo(System.Windows.Point pos)
    {
        if (_dragTransform == null)
            return;

        _dragTransform.X += pos.X - _dragLastPos.X;
        _dragTransform.Y += pos.Y - _dragLastPos.Y;
        _dragLastPos = pos;
    }

    private void FinishMove()
    {
        if (_draggedElement != null && _dragTransform != null)
        {
            var dx = _dragTransform.X - _dragStartTx;
            var dy = _dragTransform.Y - _dragStartTy;
            if (Math.Abs(dx) > 0.5 || Math.Abs(dy) > 0.5)
            {
                _undoStack.Add(new CanvasAction(_draggedElement, ActionKind.Move, dx, dy));
                _redoStack.Clear();
                UpdateHistoryButtonStates();
            }
        }

        _draggedElement = null;
        _dragTransform = null;
    }

    private void EditAnnotationAt(System.Windows.Point pos)
    {
        // Check if user grabbed an active resize handle first
        for (int i = 0; i < _editHandles.Count; i++)
        {
            var h = _editHandles[i];
            var hx = Canvas.GetLeft(h) + h.Width / 2.0;
            var hy = Canvas.GetTop(h) + h.Height / 2.0;
            if (Math.Abs(pos.X - hx) <= 10 && Math.Abs(pos.Y - hy) <= 10)
            {
                _activeHandleIndex = i;
                _isDrawing = true;
                DrawingCanvas.CaptureMouse();
                return;
            }
        }

        ClearEditSelection();

        var hit = HitTestAnnotation(pos);
        if (hit == null)
            return;

        // Re-edit TextBlock in place
        if (hit is TextBlock block)
        {
            var offsetX = 0.0;
            var offsetY = 0.0;
            if (block.RenderTransform is TranslateTransform tt)
            {
                offsetX = tt.X;
                offsetY = tt.Y;
            }

            var left = Canvas.GetLeft(block) + offsetX;
            var top = Canvas.GetTop(block) + offsetY;
            var existingText = block.Text;

            if (block.Foreground is SolidColorBrush brush)
                _currentColor = brush.Color;

            DrawingCanvas.Children.Remove(block);
            _undoStack.Add(new CanvasAction(block, ActionKind.Remove));
            _redoStack.Clear();
            UpdateHistoryButtonStates();

            CreateTextBoxAt(new System.Windows.Point(left - 10, top + block.FontSize * 0.55));
            if (_activeTextBox != null)
            {
                _activeTextBox.Text = existingText;
                _activeTextBox.CaretIndex = existingText.Length;
            }
            return;
        }

        // Select Shape for resizing + dragging + live color/thickness editing
        if (hit is Shape shape)
        {
            _selectedEditShape = shape;
            ShowEditHandlesFor(shape);
            BeginDragElement(shape, pos);
            return;
        }

        // Allow dragging badges or other elements in Edit mode too
        BeginDragElement(hit, pos);

        // Recolor StepBadge with the active color
        if (hit is Border badge && badge.Child is TextBlock badgeText)
        {
            badge.Background = new SolidColorBrush(_currentColor);
            var luminance = 0.299 * _currentColor.R + 0.587 * _currentColor.G + 0.114 * _currentColor.B;
            badgeText.Foreground = new SolidColorBrush(luminance > 160 ? Colors.Black : Colors.White);
        }
    }

    private void BeginDragElement(UIElement element, System.Windows.Point pos)
    {
        if (element.RenderTransform is not TranslateTransform tt)
        {
            tt = new TranslateTransform();
            element.RenderTransform = tt;
        }

        _draggedElement = element;
        _dragTransform = tt;
        _dragStartTx = tt.X;
        _dragStartTy = tt.Y;
        _dragLastPos = pos;
        _isDrawing = true;
        DrawingCanvas.CaptureMouse();
    }

    private void UpdateEditHandleTo(System.Windows.Point pos)
    {
        if (_activeHandleIndex < 0)
        {
            if (_dragTransform != null)
            {
                UpdateMoveTo(pos);
                RefreshEditHandles();
            }
            return;
        }

        if (_selectedEditShape == null)
            return;

        var tx = _selectedEditShape.RenderTransform is TranslateTransform tt ? tt.X : 0.0;
        var ty = _selectedEditShape.RenderTransform is TranslateTransform tt2 ? tt2.Y : 0.0;
        var p = new System.Windows.Point(pos.X - tx, pos.Y - ty);

        if (_selectedEditShape is Line line)
        {
            if (_activeHandleIndex == 0) { line.X1 = p.X; line.Y1 = p.Y; }
            else { line.X2 = p.X; line.Y2 = p.Y; }
            RefreshEditHandles();
            return;
        }

        if (_selectedEditShape is System.Windows.Shapes.Path arrowPath && arrowPath.Tag is ArrowEndpoints ep)
        {
            if (_activeHandleIndex == 0) ep.Start = p;
            else ep.End = p;
            arrowPath.Data = DrawingGeometryHelper.BuildArrowGeometry(ep.Start, ep.End, arrowPath.StrokeThickness);
            RefreshEditHandles();
            return;
        }

        if (_selectedEditShape is Polygon poly && _activeHandleIndex < poly.Points.Count)
        {
            poly.Points[_activeHandleIndex] = p;
            RefreshEditHandles();
            return;
        }

        if (_selectedEditShape is System.Windows.Shapes.Rectangle or Ellipse)
        {
            var left = Canvas.GetLeft(_selectedEditShape);
            var top = Canvas.GetTop(_selectedEditShape);
            var right = left + _selectedEditShape.Width;
            var bottom = top + _selectedEditShape.Height;

            switch (_activeHandleIndex)
            {
                case 0: left = Math.Min(p.X, right - 8); top = Math.Min(p.Y, bottom - 8); break;
                case 1: right = Math.Max(p.X, left + 8); top = Math.Min(p.Y, bottom - 8); break;
                case 2: right = Math.Max(p.X, left + 8); bottom = Math.Max(p.Y, top + 8); break;
                case 3: left = Math.Min(p.X, right - 8); bottom = Math.Max(p.Y, top + 8); break;
            }

            Canvas.SetLeft(_selectedEditShape, left);
            Canvas.SetTop(_selectedEditShape, top);
            _selectedEditShape.Width = right - left;
            _selectedEditShape.Height = bottom - top;
            RefreshEditHandles();
        }
    }

    private void FinishEditHandle()
    {
        _activeHandleIndex = -1;
        FinishMove();
    }

    private void ApplyStyleToSelectedShape(System.Windows.Media.Color? color = null, double? thickness = null)
    {
        if (_selectedEditShape == null)
            return;

        if (color is { } c)
        {
            var isHighlighter = _selectedEditShape is System.Windows.Shapes.Path p && p.Stroke is SolidColorBrush sb && sb.Color.A < 200;
            var newColor = isHighlighter ? System.Windows.Media.Color.FromArgb(95, c.R, c.G, c.B) : c;
            var newBrush = new SolidColorBrush(newColor);
            _selectedEditShape.Stroke = newBrush;
            if (_selectedEditShape.Fill is SolidColorBrush fillBrush && fillBrush.Color.A > 0)
                _selectedEditShape.Fill = newBrush;
        }

        if (thickness is { } t)
        {
            var isHighlighter = _selectedEditShape is System.Windows.Shapes.Path p && p.Stroke is SolidColorBrush sb && sb.Color.A < 200;
            _selectedEditShape.StrokeThickness = isHighlighter ? Math.Max(12, t * 5.0) : t;
        }
    }

    private void ShowEditHandlesFor(Shape shape)
    {
        ClearEditHandlesOnly();
        var points = GetHandlePoints(shape);
        foreach (var pt in points)
        {
            var handle = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = System.Windows.Media.Brushes.White,
                Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3B, 0x82, 0xF6)),
                StrokeThickness = 2
            };
            Canvas.SetLeft(handle, pt.X - 5);
            Canvas.SetTop(handle, pt.Y - 5);
            SelectionCanvas.Children.Add(handle);
            _editHandles.Add(handle);
        }
    }

    private void RefreshEditHandles()
    {
        if (_selectedEditShape == null)
            return;

        var points = GetHandlePoints(_selectedEditShape);
        for (int i = 0; i < Math.Min(points.Count, _editHandles.Count); i++)
        {
            Canvas.SetLeft(_editHandles[i], points[i].X - 5);
            Canvas.SetTop(_editHandles[i], points[i].Y - 5);
        }
    }

    private static List<System.Windows.Point> GetHandlePoints(Shape shape)
    {
        var tx = shape.RenderTransform is TranslateTransform tt ? tt.X : 0.0;
        var ty = shape.RenderTransform is TranslateTransform tt2 ? tt2.Y : 0.0;

        if (shape is Line line)
        {
            return
            [
                new System.Windows.Point(line.X1 + tx, line.Y1 + ty),
                new System.Windows.Point(line.X2 + tx, line.Y2 + ty)
            ];
        }

        if (shape is System.Windows.Shapes.Path arrowPath && arrowPath.Tag is ArrowEndpoints ep)
        {
            return
            [
                new System.Windows.Point(ep.Start.X + tx, ep.Start.Y + ty),
                new System.Windows.Point(ep.End.X + tx, ep.End.Y + ty)
            ];
        }

        if (shape is Polygon poly)
        {
            return poly.Points.Select(pt => new System.Windows.Point(pt.X + tx, pt.Y + ty)).ToList();
        }

        if (shape is System.Windows.Shapes.Rectangle or Ellipse)
        {
            var l = Canvas.GetLeft(shape) + tx;
            var t = Canvas.GetTop(shape) + ty;
            var r = l + shape.Width;
            var b = t + shape.Height;
            return
            [
                new System.Windows.Point(l, t),
                new System.Windows.Point(r, t),
                new System.Windows.Point(r, b),
                new System.Windows.Point(l, b)
            ];
        }

        return [];
    }

    private void ClearEditSelection()
    {
        _selectedEditShape = null;
        _activeHandleIndex = -1;
        ClearEditHandlesOnly();
    }

    private void ClearEditHandlesOnly()
    {
        foreach (var h in _editHandles)
            SelectionCanvas.Children.Remove(h);
        _editHandles.Clear();
    }
}
