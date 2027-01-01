// Чёрно-жёлтое оформление: цвета, кнопки, ползунки, полосы прокрутки, поля и схема клавиатуры.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using HKey = Key;

public static class Look {
    public static SolidColorBrush B(string h) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)); b.Freeze(); return b; }
    public static readonly Brush Back = B("#0c0d0f"), Panel = B("#141518"), Tile = B("#1e1f23"), Line = B("#2c2e33"), Ink = B("#f1f1f1"), Quiet = B("#90939a"), Hot = B("#f2c100"), Dark = B("#08090a"), Soft = B("#2a2408");
    public static Color C(Rgb c) { return Color.FromRgb(Rgb.Byte(c.R), Rgb.Byte(c.G), Rgb.Byte(c.B)); }
    public static TextBlock Text(string s, double size, Brush b) { return new TextBlock { Text = s, FontSize = size, Foreground = b, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }; }
    public static T Add<T>(Panel p, T e, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); p.Children.Add(e); return e; }
    public static Border Button(string s, Action go) {
        var b = new Border { Background = Tile, BorderBrush = Tile, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 7, 12, 7), Cursor = Cursors.Hand, Child = Text(s, 13.5, Ink), Focusable = true, FocusVisualStyle = null, Tag = Tile };
        b.MouseLeftButtonUp += (o, e) => { b.Focus(); go(); e.Handled = true; }; b.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space) { go(); e.Handled = true; } };
        b.MouseEnter += (o, e) => { if (b.Tag != Hot) b.BorderBrush = Quiet; }; b.MouseLeave += (o, e) => b.BorderBrush = (Brush)b.Tag; b.GotKeyboardFocus += (o, e) => { if (!b.IsMouseOver) b.BorderBrush = Ink; }; b.LostKeyboardFocus += (o, e) => b.BorderBrush = (Brush)b.Tag; return b;
    }
    /// Выбранное: жёлтая рамка и жёлтая надпись.
    public static void Mark(Border b, bool on) { b.Background = on ? Soft : Tile; b.Tag = on ? Hot : Tile; b.BorderBrush = (Brush)b.Tag; var t = b.Child as TextBlock; if (t != null) t.Foreground = on ? Hot : Ink; }
    /// Главная кнопка: жёлтая целиком.
    public static void Fill(Border b, bool on) { b.Background = on ? Hot : Tile; b.Tag = on ? Hot : Tile; b.BorderBrush = (Brush)b.Tag; var t = b.Child as TextBlock; if (t != null) { t.Foreground = on ? Dark : Quiet; t.FontWeight = FontWeights.SemiBold; } }
}

public static class Theme {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    /// Тёмная рамка окна. На старых Windows просто ничего не изменится.
    public static void Frame(Window w) { var h = new WindowInteropHelper(w).Handle; int on = 1, black = 0x0a0908; try { DwmSetWindowAttribute(h, 20, ref on, 4); DwmSetWindowAttribute(h, 35, ref black, 4); } catch (DllNotFoundException) { } }
    public static Brush Glow() { var g = new RadialGradientBrush { Center = new Point(.92, 0), GradientOrigin = new Point(.92, 0), RadiusX = .75, RadiusY = .8 }; g.GradientStops.Add(new GradientStop(Color.FromRgb(38, 32, 10), 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(12, 13, 15), 1)); g.Freeze(); return g; }
    public static ResourceDictionary Styles() { return (ResourceDictionary)XamlReader.Parse(Xaml); }
    const string Xaml = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Bare' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Done' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'><Border Background='#f2c100' Height='4' CornerRadius='2'/></Border></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Dot' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Ellipse Width='16' Height='16' Fill='#f2c100' Stroke='#0c0d0f' StrokeThickness='3'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='Grip' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border x:Name='b' Background='#3b3d43' CornerRadius='4' Margin='1'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#f2c100'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='Slider'><Setter Property='Height' Value='22'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'><Grid Background='Transparent'><Border Background='#2c2e33' Height='4' CornerRadius='2' VerticalAlignment='Center'/><Track x:Name='PART_Track'><Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource Done}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource Bare}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource Dot}'/></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ScrollBar'><Setter Property='Width' Value='9'/><Setter Property='MinWidth' Value='9'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource Bare}' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource Bare}' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource Grip}'/></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='TextBox'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='7'><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}'/></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#f2c100'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ToolTip'><Setter Property='Foreground' Value='#f1f1f1'/><Setter Property='FontSize' Value='12.5'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='#1e1f23' BorderBrush='#f2c100' BorderThickness='1' CornerRadius='6' Padding='10,6'><ContentPresenter/></Border></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";
}

/// Схема клавиатуры. Обычный вид показывает свет, плоский (вкладка «Клавиши») показывает назначения.
public class BoardView : FrameworkElement {
    public Rgb[] Leds = new Rgb[Live.Leds], Side = new Rgb[38]; public Dictionary<string, string> Binds = new Dictionary<string, string>(); public HKey Chosen, Over; public List<string> Picked; public int OverSide = -1; public bool Flat; public Func<HKey, bool> Locked = k => false; public Func<HKey, string> Mark, Tip; ToolTip tip; System.Windows.Threading.DispatcherTimer wait; public Layer Hub; bool hub;
    public event Action HubDone; public event Action<HKey, int, bool> Touch;              // клавиша, точка полоски, стереть
    const double PX = 46, PY = 26, FullW = 794 + 2 * PX, FullH = 291 + 2 * PY, KX = PX + 773, KY = PY + 29, KR = 25;
    static readonly Typeface Face = new Typeface("Segoe UI"), Bold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly Brush Case = Look.B("#0a0b0c"), Plate = Look.B("#050506"), Cap = Look.B("#17181b"), Grey = Look.B("#3f4247"), GreyInk = Look.B("#7b7f86"); static readonly Pen Edge = new Pen(Look.B("#33353a"), 1.5), Sel = new Pen(Look.Hot, 2.5), Hov = new Pen(Look.Ink, 1.5), Thin = new Pen(Look.B("#2c2e33"), 1);
    double Scale { get { return Math.Min(ActualWidth / FullW, ActualHeight / FullH); } }
    Point Origin { get { return new Point((ActualWidth - FullW * Scale) / 2, (ActualHeight - FullH * Scale) / 2); } }
    static Rect SideRect(int i) { double h = (FullH - 24) / 19; return new Rect(i < 19 ? 9 : FullW - 25, 12 + (i % 19) * h, 16, h - 2); }
    static Rect KeyRect(HKey k) { return new Rect(PX + k.X, PY + k.Y, k.W, k.H); }
    /// Крутилка: 0 влево, 1 вправо, 2 нажатие.
    static Geometry KnobPart(int i) {
        var c = new Point(KX, KY); if (i == 2) return new EllipseGeometry(c, 10, 10); var half = new RectangleGeometry(new Rect(i == 0 ? KX - KR : KX + 1, KY - KR, KR - 1, 2 * KR));
        return Geometry.Combine(Geometry.Combine(new EllipseGeometry(c, KR, KR), new EllipseGeometry(c, 12, 12), GeometryCombineMode.Exclude, null), half, GeometryCombineMode.Intersect, null);
    }
    static FormattedText Label(string s, Typeface f, double size, Brush b, double w) { return new FormattedText(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, size, b) { MaxTextWidth = Math.Max(8, w), MaxLineCount = 2, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis }; }
    protected override Size MeasureOverride(Size s) { return new Size(double.IsInfinity(s.Width) ? FullW : s.Width, double.IsInfinity(s.Height) ? FullH : s.Height); }
    protected override void OnRender(DrawingContext d) {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (ActualWidth < 10 || ActualHeight < 10) return;
        d.PushTransform(new TranslateTransform(Origin.X, Origin.Y)); d.PushTransform(new ScaleTransform(Scale, Scale));
        d.DrawRoundedRectangle(Case, Edge, new Rect(0, 0, FullW, FullH), 15, 15); d.DrawRoundedRectangle(Plate, null, new Rect(PX - 9, PY - 9, 794 + 18, 291 + 18), 9, 9);
        if (!Flat) for (int i = 0; i < 38; i++) d.DrawRoundedRectangle(new SolidColorBrush(Look.C(Lift(Side[i]))), i == OverSide ? Hov : null, SideRect(i), 3, 3);
        foreach (var k in Board.Keys) if (Flat) FlatKey(d, k); else LightKey(d, k); Knob(d);
        if (Board.Mag) { var q = new Rect(PX + 752, PY + 203, 42, 42); d.DrawRoundedRectangle(Brushes.Black, Thin, q, 7, 7); var n = Label(DateTime.Now.ToString("HH:mm"), Bold, 11.5, Look.Hot, 42); d.DrawText(n, new Point(q.X, q.Y + (42 - n.Height) / 2)); }      // экранчик
        if (Hub != null) { var c = HubAt(); d.DrawEllipse(Look.B("#a0101318"), new Pen(Look.Hot, 3), c, 15, 15); d.DrawEllipse(Look.Hot, null, c, 4, 4); }
        d.Pop(); d.Pop();
    }
    void LightKey(DrawingContext d, HKey k) {
        var c = Look.C(Leds[k.Led]); var r = KeyRect(k); var glow = r; glow.Inflate(3.5, 3.5); d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(235, c.R, c.G, c.B)), null, glow, 8, 8);
        d.DrawRoundedRectangle(Cap, Picked != null && Picked.Contains(k.Hid.ToString()) ? Sel : k == Over ? Hov : null, r, 6, 6); d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(70, c.R, c.G, c.B)), null, new Rect(r.X + 4, r.Y + 3, r.Width - 8, r.Height - 10), 5, 5);
        var ink = Rgb.Mix(Leds[k.Led], new Rgb(1, 1, 1), .72); var t = Label(k.Name, Bold, k.Name.Length > 3 && k.W < 60 ? 10.5 : 13.5, new SolidColorBrush(Look.C(ink)), k.W - 4); d.DrawText(t, new Point(r.X + 2, r.Y + (r.Height - 5 - t.Height) / 2));
    }
    void FlatKey(DrawingContext d, HKey k) {
        if (Mark != null) {
            var q = KeyRect(k); q.Inflate(-1, -1); bool on = Picked != null && Picked.Contains(k.Hid.ToString()); d.DrawRoundedRectangle(on ? Look.Soft : Cap, on ? new Pen(Look.Hot, 2) : k == Over ? Hov : Thin, q, 7, 7);
            var n = Label(k.Name == "" ? "Пробел" : k.Name, Bold, k.Name.Length > 3 && k.W < 60 ? 9.5 : 12, Look.Ink, k.W - 5); n.MaxLineCount = 1; d.DrawText(n, new Point(q.X + 1.5, q.Y + 4)); var z = Label(Mark(k), Face, 9.5, Look.Hot, k.W - 3); z.MaxLineCount = 1; d.DrawText(z, new Point(q.X + .5, q.Y + 23)); return;
        }
        string b; bool own = Binds.TryGetValue(k.Hid.ToString(), out b), off = own && b == Bind.Off, sys = Locked(k); var r = KeyRect(k); r.Inflate(-1, -1); bool pick = k == Chosen;
        d.DrawRoundedRectangle(sys ? Grey : off ? Look.Dark : own ? Look.Hot : Cap, pick ? new Pen(own && !off ? Look.Ink : Look.Hot, 2.5) : k == Over && !sys ? Hov : off ? new Pen(Look.Hot, 1) : Thin, r, 7, 7); var ink = sys ? GreyInk : off ? Look.Hot : own ? Look.Dark : pick ? Look.Hot : Look.Ink;
        if (!own || off) { var t = Label(k.Name, Bold, k.Name.Length > 3 && k.W < 60 ? 10.5 : 13, ink, k.W - 6); d.DrawText(t, new Point(r.X + 2, r.Y + (r.Height - t.Height) / 2)); return; }
        string s = Bind.Short(b); bool sign = Bind.Icon(b) != null; var m = Label(s, sign ? Icons.Face : Bold, sign ? 14 : s.Length > 5 && k.W < 60 ? 8.5 : s.Length > 3 && k.W < 60 ? 10.5 : 13, ink, k.W - 5); d.DrawText(m, new Point(r.X + 1.5, r.Y + 8 + (r.Height - 8 - m.Height) / 2)); var o = Label(k.Name == "" ? "Пробел" : k.Name, Face, 8, Look.Dark, k.W - 6); o.TextAlignment = TextAlignment.Left; o.MaxLineCount = 1; d.DrawText(o, new Point(r.X + 4, r.Y + 1.5));
    }
    void Knob(DrawingContext d) {
        if (!Flat) { d.DrawEllipse(Cap, new Pen(Look.B("#4a4d54"), 2), new Point(KX, KY), KR - 3, KR - 3); d.DrawLine(new Pen(Look.Hot, 2), new Point(KX, KY - 19), new Point(KX, KY - 12)); return; }
        for (int i = 0; i < 3; i++) {
            var k = Board.Knob[i]; string b; bool own = Binds.TryGetValue(k.Hid.ToString(), out b), sys = Locked(k); d.DrawGeometry(sys ? Grey : own ? (b == Bind.Off ? Look.Dark : Look.Hot) : Cap, k == Chosen ? new Pen(own ? Look.Ink : Look.Hot, 2.5) : k == Over && !sys ? Hov : Thin, KnobPart(i));
            var t = Label(new[] { "\uE7A7", "\uE7A6", "" }[i], Icons.Face, 10, sys ? GreyInk : own && b != Bind.Off ? Look.Dark : Look.Ink, 14); if (i < 2) d.DrawText(t, new Point(KX + (i == 0 ? -25 : 11.5), KY - t.Height / 2)); else d.DrawEllipse(sys ? GreyInk : own && b != Bind.Off ? Look.Dark : Look.Ink, null, new Point(KX, KY), 2.5, 2.5);
        }
    }
    static Rgb Lift(Rgb c) { return new Rgb(.07 + c.R * .93, .07 + c.G * .93, .08 + c.B * .92); }
    Point HubAt() { return new Point(PX + Hub.CX * 794, PY + Hub.CY * 291); }
    Point In(MouseEventArgs e) { var p = e.GetPosition(this); return new Point((p.X - Origin.X) / Scale, (p.Y - Origin.Y) / Scale); }
    public void At(Point p, out HKey key, out int side) {
        key = null; side = -1; if (Flat) { double x = p.X - KX, y = p.Y - KY, r = Math.Sqrt(x * x + y * y); if (r <= KR + 1) { key = Board.Knob[r < 11 ? 2 : x < 0 ? 0 : 1]; return; } }
        foreach (var k in Board.Keys) { var r = KeyRect(k); r.Inflate(2, 2); if (r.Contains(p)) { key = k; return; } } if (Flat) return;
        for (int i = 0; i < 38; i++) { var r = SideRect(i); r.Inflate(7, 1); if (r.Contains(p)) { side = i; return; } }
    }
    /// Подсказка в стиле программы.
    public ToolTip TipBox(string s) { return new ToolTip { Style = TryFindResource(typeof(ToolTip)) as Style, Content = new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, MaxWidth = 340, LineHeight = 18 }, PlacementTarget = this, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 5 }; }
    void HideTip() { if (wait != null) wait.Stop(); if (tip != null) { tip.IsOpen = false; tip = null; } }
    /// Навели на клавишу: чуть подождать и показать под ней, что она делает.
    void ShowTip(HKey k) {
        HideTip(); string s = k == null || Tip == null ? null : Tip(k); if (s == null) return; if (wait == null) { wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; wait.Tick += (o, e) => { wait.Stop(); if (tip != null && IsMouseOver) tip.IsOpen = true; }; }
        var r = k.Hid > 2000 ? new Rect(KX - KR, KY - KR, 2 * KR, 2 * KR) : KeyRect(k); tip = TipBox(s); tip.PlacementRectangle = new Rect(Origin.X + r.X * Scale, Origin.Y + r.Y * Scale, r.Width * Scale, r.Height * Scale); wait.Start();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (hub) { var h = In(e); Hub.CX = Math.Max(0, Math.Min(1, (h.X - PX) / 794)); Hub.CY = Math.Max(0, Math.Min(1, (h.Y - PY) / 291)); return; }
        HKey k; int s; At(In(e), out k, out s); bool moved = k != Over || s != OverSide; if (k != Over) ShowTip(k); Over = k; OverSide = s; Cursor = s >= 0 || k != null && !(Flat && Locked(k)) ? Cursors.Hand : Cursors.Arrow;
        if (moved && (!Flat || Mark != null) && (k != null || s >= 0) && Touch != null && (e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed)) Touch(k, s, e.RightButton == MouseButtonState.Pressed);
    }
    protected override void OnMouseLeave(MouseEventArgs e) { HideTip(); Over = null; OverSide = -1; }
    protected override void OnMouseDown(MouseButtonEventArgs e) { HideTip(); if (Hub != null && e.ChangedButton == MouseButton.Left && (In(e) - HubAt()).Length < 18) { hub = true; CaptureMouse(); return; } HKey k; int s; At(In(e), out k, out s); if ((k != null || s >= 0) && Touch != null) Touch(k, s, e.ChangedButton == MouseButton.Right); }
    protected override void OnMouseUp(MouseButtonEventArgs e) { if (!hub) return; hub = false; ReleaseMouseCapture(); if (HubDone != null) HubDone(); }
}
