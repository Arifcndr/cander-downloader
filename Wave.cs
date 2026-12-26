using System.Windows;
using System.Windows.Media;

namespace com.canderlabs.core;

// Retained vector drawing. Only rebuilt if WPF invalidates the header.
public sealed class Wave : FrameworkElement
{
    protected override void OnRender(DrawingContext dc)
    {
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        var halo = new RadialGradientBrush(Color.FromArgb(49, 25, 205, 189), Color.FromArgb(0, 25, 205, 189));
        dc.DrawEllipse(halo, null, new Point(335, 90), 268, 113);
        var threads = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(1, 0),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0, 83, 158, 227), .19),
                new GradientStop(Color.FromArgb(45, 83, 158, 227), .4),
                new GradientStop(Color.FromArgb(196, 65, 239, 207), .74),
                new GradientStop(Color.FromArgb(60, 74, 200, 210), 1)
            }
        };
        var pen = new Pen(threads, .82);
        pen.Freeze();
        for (int i = 0; i < 29; i++)
        {
            var path = new StreamGeometry();
            using (var c = path.Open())
            {
                c.BeginFigure(new Point(0, 87 + 2.6 * i), false, false);
                c.BezierTo(new Point(125, 157 - 4 * i), new Point(157, 25 + 4 * i), new Point(262, 100 + i * .7), true, false);
                c.BezierTo(new Point(368, 170 - 2.3 * i), new Point(374, -42 + i * 5), new Point(514, 60 + i * 2.3), true, false);
            }
            path.Freeze();
            dc.DrawGeometry(null, pen, path);
        }
        dc.Pop();
    }
}
