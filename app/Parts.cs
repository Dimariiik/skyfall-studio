// Полоса градиента с ползунками и перетаскивание мышью.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

/// Градиент слоя. Ползунки двигаются, нажатие на пустом месте добавляет цвет.
public class GradBar : FrameworkElement {
    public Layer L; public int Sel; public event Action<int, double> Moved; public event Action<int> Picked; public event Action<double> Added; public event Action Done; int drag = -1; bool changed; const double Pad = 8;
    double X(double v) { return Pad + v * (ActualWidth - 2 * Pad); }
    protected override void OnRender(DrawingContext d) {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (ActualWidth < 40) return; var f = new Fade(L); int n = 120; double w = (ActualWidth - 2 * Pad) / n;
        for (int i = 0; i < n; i++) d.DrawRectangle(new SolidColorBrush(Look.C(f.At(Math.Min(.9999, (i + .5) / n)))), null, new Rect(Pad + i * w, 7, w + .6, ActualHeight - 14));
        for (int i = 0; i < L.Stops.Count; i++) { double x = X(L.Stops[i]); d.DrawRoundedRectangle(new SolidColorBrush(Look.C(Rgb.Parse(L.Colors[i]))), new Pen(i == Sel ? Look.Hot : Look.Ink, i == Sel ? 3 : 1.5), new Rect(x - 5, 2, 10, ActualHeight - 4), 3, 3); }
    }
    int Near(double x) { int b = -1; double best = 9; for (int i = 0; i < L.Stops.Count; i++) { double q = Math.Abs(X(L.Stops[i]) - x); if (q < best || q == best && i == Sel) { best = q; b = i; } } return b; }
    double At(MouseEventArgs e) { return Math.Max(0, Math.Min(1, (e.GetPosition(this).X - Pad) / (ActualWidth - 2 * Pad))); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; int i = Near(e.GetPosition(this).X); if (i < 0) { if (Added != null) Added(At(e)); return; } drag = i; Sel = i; changed = false; CaptureMouse(); if (Picked != null) Picked(i); InvalidateVisual(); }
    protected override void OnMouseMove(MouseEventArgs e) { Cursor = Near(e.GetPosition(this).X) >= 0 || drag >= 0 ? Cursors.SizeWE : Cursors.Cross; if (drag < 0) return; changed = true; Moved(drag, At(e)); InvalidateVisual(); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (drag < 0) return; drag = -1; ReleaseMouseCapture(); if (changed && Done != null) Done(); }
}

public static class Icons {
    public static readonly FontFamily Font = new FontFamily("Segoe MDL2 Assets"); public static readonly Typeface Face = new Typeface("Segoe MDL2 Assets");
    public static TextBlock Glyph(string s, double size, Brush b) { return new TextBlock { Text = s, FontFamily = Font, FontSize = size, Foreground = b, VerticalAlignment = VerticalAlignment.Center }; }
    /// Мышка с выделенной кнопкой: 1 левая, 2 правая, 3 колесо, 4 и 5 боковые.
    public static FrameworkElement Mouse(int n, Brush ink, Brush hot) {
        var g = new DrawingGroup(); using (var d = g.Open()) {
            var p = new Pen(ink, 1.5); d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 20, 26)); var body = new RectangleGeometry(new Rect(3, 1, 15, 24), 7.5, 7.5);
            if (n == 1) d.DrawGeometry(hot, null, Geometry.Combine(body, new RectangleGeometry(new Rect(3, 1, 7.5, 10)), GeometryCombineMode.Intersect, null)); if (n == 2) d.DrawGeometry(hot, null, Geometry.Combine(body, new RectangleGeometry(new Rect(10.5, 1, 7.5, 10)), GeometryCombineMode.Intersect, null));
            d.DrawGeometry(null, p, body); d.DrawLine(p, new Point(3, 11), new Point(18, 11)); d.DrawLine(p, new Point(10.5, 1), new Point(10.5, 11)); d.DrawRoundedRectangle(n == 3 ? hot : ink, null, new Rect(n == 3 ? 8 : 9.2, 3.5, n == 3 ? 5 : 2.6, 6), 1.3, 1.3);
            if (n > 3) d.DrawRoundedRectangle(hot, null, new Rect(0, n == 4 ? 16.5 : 11.5, 4.5, 4.5), 1.5, 1.5);
        }
        g.Freeze(); return new Image { Source = new DrawingImage(g), Width = 20, Height = 26, Stretch = Stretch.Uniform };
    }
}

public static class Drag {
    /// Зажал и потащил: элемент едет за мышью, на отпускании move(откуда, куда). Короткое нажатие остаётся обычным нажатием.
    public static void Order(List<FrameworkElement> all, Action<int, int> move, Func<int, bool> can = null) {
        for (int n = 0; n < all.Count; n++) {
            if (can != null && !can(n)) continue;                                // сюда можно бросить, но сам он не едет
            int me = n; var item = all[n]; var tr = new TranslateTransform(); var start = new Point(); bool down = false, on = false; Point[] mid = null;
            Action reset = () => { down = on = false; item.RenderTransform = null; Panel.SetZIndex(item, 0); foreach (var x in all) x.Opacity = 1; };
            item.PreviewMouseLeftButtonDown += (o, e) => { for (var v = e.OriginalSource as DependencyObject; v != null && v != item; v = VisualTreeHelper.GetParent(v)) if (v is TextBox) return; start = e.GetPosition((IInputElement)item.Parent); down = true; on = false; Mouse.Capture(item, CaptureMode.SubTree); };
            item.PreviewMouseMove += (o, e) => {
                if (!down) return; if (e.LeftButton != MouseButtonState.Pressed) { reset(); return; } var p = e.GetPosition((IInputElement)item.Parent);
                if (!on) { if (Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y) < 7) return; mid = all.Select(x => x.TranslatePoint(new Point(x.ActualWidth / 2, x.ActualHeight / 2), (UIElement)item.Parent)).ToArray(); on = true; item.RenderTransform = tr; Panel.SetZIndex(item, 9); item.CaptureMouse(); }
                tr.X = p.X - start.X; tr.Y = p.Y - start.Y; int t = Near(mid, new Point(mid[me].X + tr.X, mid[me].Y + tr.Y)); for (int i = 0; i < all.Count; i++) all[i].Opacity = i == me ? .8 : i == t ? .45 : 1; e.Handled = true;
            };
            item.PreviewMouseLeftButtonUp += (o, e) => { if (!on) { down = false; item.ReleaseMouseCapture(); return; } int t = Near(mid, new Point(mid[me].X + tr.X, mid[me].Y + tr.Y)); reset(); item.ReleaseMouseCapture(); e.Handled = true; if (t != me) move(me, t); };
        }
    }
    public static int Near(Point[] mid, Point p) { int b = 0; for (int i = 1; i < mid.Length; i++) if ((mid[i] - p).LengthSquared < (mid[b] - p).LengthSquared) b = i; return b; }
}
