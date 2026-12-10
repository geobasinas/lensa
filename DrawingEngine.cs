using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Lensa;

public enum DrawingTool
{
    Move,
    Edit,
    Pen,
    Highlighter,
    Line,
    Arrow,
    Rectangle,
    Ellipse,
    Text,
    StepBadge,
    Ruler,
    Eyedropper,
    Eraser,
    OcrCopy,
    RegionCapture
}

public sealed class ArrowEndpoints(System.Windows.Point start, System.Windows.Point end)
{
    public System.Windows.Point Start { get; set; } = start;
    public System.Windows.Point End { get; set; } = end;
}

public static class DrawingGeometryHelper
{
    /// <summary>
    /// Builds a smooth quadratic Bezier PathGeometry through the given points using midpoint smoothing.
    /// </summary>
    public static PathGeometry BuildSmoothFreehandGeometry(IReadOnlyList<System.Windows.Point> points)
    {
        var geometry = new PathGeometry();
        if (points.Count == 0)
            return geometry;

        var figure = new PathFigure { StartPoint = points[0], IsClosed = false };

        if (points.Count == 1)
        {
            figure.Segments.Add(new LineSegment(new System.Windows.Point(points[0].X + 0.1, points[0].Y + 0.1), true));
        }
        else if (points.Count == 2)
        {
            figure.Segments.Add(new LineSegment(points[1], true));
        }
        else
        {
            for (int i = 1; i < points.Count - 1; i++)
            {
                var mid = new System.Windows.Point(
                    (points[i].X + points[i + 1].X) / 2.0,
                    (points[i].Y + points[i + 1].Y) / 2.0);
                figure.Segments.Add(new QuadraticBezierSegment(points[i], mid, true));
            }
            figure.Segments.Add(new LineSegment(points[^1], true));
        }

        geometry.Figures.Add(figure);
        return geometry;
    }

    /// <summary>
    /// Builds an arrow PathGeometry (shaft + crisp triangular head) from start to end.
    /// </summary>
    public static PathGeometry BuildArrowGeometry(System.Windows.Point start, System.Windows.Point end, double strokeThickness = 4.0)
    {
        var geometry = new PathGeometry();
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);

        if (length < 2.0)
            return geometry;

        var headLength = Math.Max(14.0, strokeThickness * 4.2);
        var headWidth = Math.Max(10.0, strokeThickness * 2.8);

        var ux = dx / length;
        var uy = dy / length;

        var actualHeadLen = Math.Min(headLength, length * 0.45);
        var actualHeadWidth = Math.Min(headWidth, actualHeadLen * 0.75);

        var shaftEnd = new System.Windows.Point(
            end.X - ux * actualHeadLen * 0.7,
            end.Y - uy * actualHeadLen * 0.7);

        var shaftFigure = new PathFigure { StartPoint = start, IsClosed = false };
        shaftFigure.Segments.Add(new LineSegment(shaftEnd, true));
        geometry.Figures.Add(shaftFigure);

        var baseCenter = new System.Windows.Point(
            end.X - ux * actualHeadLen,
            end.Y - uy * actualHeadLen);

        var px = -uy;
        var py = ux;

        var leftWing = new System.Windows.Point(
            baseCenter.X + px * (actualHeadWidth / 2.0),
            baseCenter.Y + py * (actualHeadWidth / 2.0));
        var rightWing = new System.Windows.Point(
            baseCenter.X - px * (actualHeadWidth / 2.0),
            baseCenter.Y - py * (actualHeadWidth / 2.0));

        var headFigure = new PathFigure { StartPoint = end, IsClosed = true, IsFilled = true };
        headFigure.Segments.Add(new LineSegment(leftWing, true));
        headFigure.Segments.Add(new LineSegment(rightWing, true));
        geometry.Figures.Add(headFigure);

        return geometry;
    }

    public static System.Windows.Shapes.Path CreateFreehandPath(System.Windows.Media.Color color, bool isHighlighter, double strokeThickness)
    {
        if (isHighlighter)
        {
            var highlightColor = System.Windows.Media.Color.FromArgb(95, color.R, color.G, color.B);
            return new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(highlightColor),
                StrokeThickness = Math.Max(12, strokeThickness * 5.0),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };
        }

        return new System.Windows.Shapes.Path
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };
    }

    public static Line CreateLineShape(System.Windows.Media.Color color, double strokeThickness)
    {
        return new Line
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false
        };
    }

    public static System.Windows.Shapes.Path CreateArrowPath(System.Windows.Media.Color color, double strokeThickness)
    {
        var brush = new SolidColorBrush(color);
        return new System.Windows.Shapes.Path
        {
            Stroke = brush,
            Fill = brush,
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };
    }

    public static System.Windows.Shapes.Rectangle CreateRectangleShape(System.Windows.Media.Color color, double strokeThickness)
    {
        return new System.Windows.Shapes.Rectangle
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = strokeThickness,
            RadiusX = 4,
            RadiusY = 4,
            Fill = System.Windows.Media.Brushes.Transparent,
            IsHitTestVisible = false
        };
    }

    public static Ellipse CreateEllipseShape(System.Windows.Media.Color color, double strokeThickness)
    {
        return new Ellipse
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = strokeThickness,
            Fill = System.Windows.Media.Brushes.Transparent,
            IsHitTestVisible = false
        };
    }
}
