using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Lensa;

public static class ShapeRecognizer
{
    /// <summary>
    /// Attempts to recognize a clean geometric shape (Line, Rectangle, Ellipse, Triangle)
    /// from a freehand pen stroke. Returns null if the stroke looks like freehand writing/drawing.
    /// </summary>
    public static UIElement? TryRecognize(
        IReadOnlyList<System.Windows.Point> points,
        System.Windows.Media.Color color,
        double strokeThickness)
    {
        if (points.Count < 8)
            return null;

        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        double pathLength = 0;

        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
            if (i > 0)
                pathLength += Distance(points[i - 1], p);
        }

        var width = maxX - minX;
        var height = maxY - minY;
        var diag = Math.Sqrt(width * width + height * height);
        if (diag < 28 || pathLength < 28)
            return null;

        var start = points[0];
        var end = points[^1];
        var endGap = Distance(start, end);

        // 1. Straight Line: path length is nearly equal to direct start-to-end distance
        if (endGap >= 30 && pathLength / endGap < 1.07)
        {
            var line = DrawingGeometryHelper.CreateLineShape(color, strokeThickness);
            line.X1 = start.X;
            line.Y1 = start.Y;
            line.X2 = end.X;
            line.Y2 = end.Y;
            return line;
        }

        // Closed-shape checks require start and end to be reasonably close
        if (endGap > diag * 0.30 || width < 18 || height < 18)
            return null;

        // 2. Circle / Ellipse: points stay close to normalized ellipse radius = 1.0
        var cx = (minX + maxX) / 2.0;
        var cy = (minY + maxY) / 2.0;
        var rx = width / 2.0;
        var ry = height / 2.0;

        double ellipseErrSum = 0;
        foreach (var p in points)
        {
            var nx = (p.X - cx) / rx;
            var ny = (p.Y - cy) / ry;
            var r = Math.Sqrt(nx * nx + ny * ny);
            ellipseErrSum += Math.Abs(r - 1.0);
        }
        var ellipseMeanErr = ellipseErrSum / points.Count;

        // 3. Rectangle: points hug the 4 edges of the bounding box
        double rectErrSum = 0;
        bool hitTop = false, hitBottom = false, hitLeft = false, hitRight = false;
        var edgeTolX = width * 0.16;
        var edgeTolY = height * 0.16;

        foreach (var p in points)
        {
            var dLeft = Math.Abs(p.X - minX);
            var dRight = Math.Abs(maxX - p.X);
            var dTop = Math.Abs(p.Y - minY);
            var dBottom = Math.Abs(maxY - p.Y);

            if (dTop <= edgeTolY) hitTop = true;
            if (dBottom <= edgeTolY) hitBottom = true;
            if (dLeft <= edgeTolX) hitLeft = true;
            if (dRight <= edgeTolX) hitRight = true;

            var minEdge = Math.Min(Math.Min(dLeft, dRight), Math.Min(dTop, dBottom));
            rectErrSum += minEdge / Math.Min(width, height);
        }
        var rectMeanErr = rectErrSum / points.Count;

        var isRect = hitTop && hitBottom && hitLeft && hitRight && rectMeanErr < 0.085;
        var isEllipse = ellipseMeanErr < 0.135;

        if (isRect && (!isEllipse || rectMeanErr < ellipseMeanErr * 0.75))
        {
            var rect = DrawingGeometryHelper.CreateRectangleShape(color, strokeThickness);
            Canvas.SetLeft(rect, minX);
            Canvas.SetTop(rect, minY);
            rect.Width = width;
            rect.Height = height;
            return rect;
        }

        if (isEllipse)
        {
            // Snap nearly-circular drawings to a perfect circle
            var aspect = width / height;
            if (aspect is >= 0.85 and <= 1.18)
            {
                var side = (width + height) / 2.0;
                minX = cx - side / 2.0;
                minY = cy - side / 2.0;
                width = side;
                height = side;
            }

            var ellipse = DrawingGeometryHelper.CreateEllipseShape(color, strokeThickness);
            Canvas.SetLeft(ellipse, minX);
            Canvas.SetTop(ellipse, minY);
            ellipse.Width = width;
            ellipse.Height = height;
            return ellipse;
        }

        // 4. Triangle: simplify with Ramer-Douglas-Peucker to check for 3 distinct vertices
        var simplified = SimplifyRdp(points, diag * 0.075);
        if (simplified.Count == 4 && Distance(simplified[0], simplified[^1]) < diag * 0.30)
        {
            var poly = new Polygon
            {
                Stroke = new SolidColorBrush(color),
                StrokeThickness = strokeThickness,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = System.Windows.Media.Brushes.Transparent,
                IsHitTestVisible = false,
                Points = new PointCollection { simplified[0], simplified[1], simplified[2] }
            };
            return poly;
        }

        return null;
    }

    private static List<System.Windows.Point> SimplifyRdp(IReadOnlyList<System.Windows.Point> pts, double epsilon)
    {
        if (pts.Count < 3)
            return new List<System.Windows.Point>(pts);

        double maxDist = 0;
        int index = 0;
        var first = pts[0];
        var last = pts[^1];

        for (int i = 1; i < pts.Count - 1; i++)
        {
            var d = PerpendicularDistance(pts[i], first, last);
            if (d > maxDist)
            {
                maxDist = d;
                index = i;
            }
        }

        if (maxDist > epsilon)
        {
            var left = SimplifyRdp(pts.Take(index + 1).ToList(), epsilon);
            var right = SimplifyRdp(pts.Skip(index).ToList(), epsilon);
            left.RemoveAt(left.Count - 1);
            left.AddRange(right);
            return left;
        }

        return [first, last];
    }

    private static double PerpendicularDistance(System.Windows.Point p, System.Windows.Point a, System.Windows.Point b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-6)
            return Distance(p, a);

        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq, 0, 1);
        var proj = new System.Windows.Point(a.X + t * dx, a.Y + t * dy);
        return Distance(p, proj);
    }

    private static double Distance(System.Windows.Point a, System.Windows.Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
