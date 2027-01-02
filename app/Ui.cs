// Окно: живая копия клавиатуры, кисть, слои эффектов, назначение клавиш.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HKey = Key;

/// Палитра: слева направо оттенок, сверху вниз от светлого к тёмному.
public class Palette : FrameworkElement {
    public event Action Done; public event Action<Rgb> Pick; static readonly BitmapSource Map = Make();
    static Rgb At(double x, double y) { var h = Rgb.Hue(x); return y < .5 ? Rgb.Mix(new Rgb(1, 1, 1), h, y * 2) : Rgb.Mix(h, new Rgb(0, 0, 0), (y - .5) * 2); }
    static BitmapSource Make() { int w = 220, h = 90; var b = new byte[w * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = At(x / (double)w, y / (h - 1.0)); int i = (y * w + x) * 4; b[i] = Rgb.Byte(c.B); b[i + 1] = Rgb.Byte(c.G); b[i + 2] = Rgb.Byte(c.R); } var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, b, w * 4); s.Freeze(); return s; }
    protected override void OnRender(DrawingContext d) { d.DrawImage(Map, new Rect(0, 0, ActualWidth, ActualHeight)); }
    void Go(MouseEventArgs e) { if (e.LeftButton != MouseButtonState.Pressed || Pick == null) return; var p = e.GetPosition(this); Pick(At(Math.Max(0, Math.Min(.999, p.X / ActualWidth)), Math.Max(0, Math.Min(1, p.Y / ActualHeight)))); }
    protected override void OnMouseDown(MouseButtonEventArgs e) { CaptureMouse(); Go(e); } protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Go(e); } protected override void OnMouseUp(MouseButtonEventArgs e) { if (!IsMouseCaptured) return; ReleaseMouseCapture(); if (Done != null) Done(); }
}

public class Saved { public int Current, Idle; public bool Dark = true, Told, RecMove, RecClick = true, RecWait = true; public string KeysId = ""; public string WrittenKeys = "", WrittenLight = "", WrittenSide = "", WrittenMag = "", Model = "WL"; public bool BySlot, AirLive = true, Clock = true; public Dictionary<string, string[]> Shelf = new Dictionary<string, string[]>(); public List<string> Swatches = new List<string>(); public List<Full> Profiles = new List<Full>(); }
public class Full : Profile { public string[] Side = new string[38]; public string Left = "dots", Right = "dots"; public Dictionary<string, string> Binds = new Dictionary<string, string>(), Fn = new Dictionary<string, string>(), Acts = new Dictionary<string, string>(); public Dictionary<string, string>[] Deep; public int KeyLayer; public Dictionary<string, MagKey> Mag = new Dictionary<string, MagKey>(); public string Id; public Dictionary<string, int> Trig = new Dictionary<string, int>(); public List<Multi> Multi = new List<Multi>(); public List<Signal> Events = new List<Signal>(); public List<Macro> Macros = new List<Macro>(); public int SideMode = -1; public string SideColor = "#ffffff"; public int SideSpeed = 1; public Layer L, R; public bool Play, NoWin = true, NoTab = true, NoF4 = true;
    static Layer Old(string s) { return Layer.Make(s == "volume" ? "volume" : s == "sound" ? "level" : "dots"); } static string Old(Layer l) { return l.Kind == "volume" ? "volume" : l.Kind == "level" ? "sound" : "dots"; }
    /// Дополнить из файла прошлых версий и, наоборот, оставить им понятное.
    /// Макросы программы клавиатура запустить не может, поэтому на клавишу кладём свободную F13–F24, а программа её ловит. Trig: назначение -> код такой F.
    /// Однажды выданная остаётся за макросом, чтобы не пересохранять клавиатуру. Возвращает, скольким не хватило.
    public int Arm() {
        foreach (var m in Macros) m.Sync(); var all = Sets().SelectMany(d => d.Values).ToList(); var need = all.Where(c => Bind.MultiIndex(c) >= 0 || Bind.MacroIndex(c) >= 0 && Bind.MacroIndex(c) < Macros.Count && !Macros[Bind.MacroIndex(c)].InBoard).Distinct().ToList();
        Func<int, bool> taken = h => all.Contains("0,0," + h + ",0"); foreach (var k in Trig.Keys.ToList()) if (!need.Contains(k) || taken(Trig[k])) Trig.Remove(k); int miss = 0;
        foreach (var c in need) if (!Trig.ContainsKey(c)) { int free = Enumerable.Range(104, 12).Reverse().FirstOrDefault(h => !taken(h) && !Trig.ContainsValue(h)); if (free == 0) miss++; else Trig[c] = free; } return miss;
    }
    /// Место под новый набор действий: первое, на которое никто не ссылается.
    public int AddMulti(Multi x) { var used = new HashSet<int>(Sets().SelectMany(d => d.Values).Select(Bind.MultiIndex)); for (int i = 0; i < Multi.Count; i++) if (!used.Contains(i)) { Multi[i] = x; return i; } Multi.Add(x); return Multi.Count - 1; }
    /// Какую клавишу нажали на самом деле, если в компьютер пришёл такой код. Перебинженная клавиша присылает чужой код, поэтому смотрим в назначения.
    /// Если тот же код шлёт и обычная клавиша, различить их нельзя, считаем, что нажата обычная.
    public List<int> Pressed(string code) {
        var keys = Base(KeyLayer); int own = Bind.IsKey(code) ? Bind.Code(code)[2] : 0; bool natural = own != 0 && Board.Keys.Any(k => k.Hid == own) && !keys.ContainsKey(own.ToString());
        if (!natural) foreach (var d in new[] { keys, Fn }) { var hit = d.Where(x => Wire(x.Value) == code).Select(x => int.Parse(x.Key)).Where(k => k < 1000).ToList(); if (hit.Count > 0) return hit; }
        return own == 0 ? new List<int>() : new List<int> { own };
    }
    /// Что на самом деле записать на клавишу.
    public string Wire(string code) { int h; return Trig.TryGetValue(code, out h) ? "0,0," + h + ",0" : code; }
    public Dictionary<string, string> Wired(Dictionary<string, string> d) { return d.ToDictionary(x => x.Key, x => Wire(x.Value)); }
    public void Fix() { Mag = Mag ?? new Dictionary<string, MagKey>(); Id = Id ?? Guid.NewGuid().ToString("N"); Trig = Trig ?? new Dictionary<string, int>(); Macros = Macros ?? new List<Macro>(); Multi = Multi ?? new List<Multi>(); Events = Events ?? new List<Signal>(); foreach (var m in Macros) if (m != null) m.Fix(); Binds = Binds ?? new Dictionary<string, string>(); Fn = Fn ?? new Dictionary<string, string>(); if (Deep == null || Deep.Length != 3) Deep = new Dictionary<string, string>[3]; for (int i = 0; i < 3; i++) Deep[i] = Deep[i] ?? new Dictionary<string, string>(); KeyLayer = Math.Max(0, Math.Min(3, KeyLayer)); if (Side == null || Side.Length != 38) Side = new string[38]; Layers = Layers ?? new List<Layer>(); L = L ?? Old(Left); R = R ?? Old(Right); foreach (var l in Layers.Concat(new[] { L, R })) l.Fix(); if (L.Kind == "dots" && R.Kind != "dots" && Side.All(x => x == null)) L = R; L.FixStrip(); R = L.Copy(); }
    /// Назначения базового слоя 0..3. Первый лежит там же, где в прошлых версиях.
    public Dictionary<string, string> Base(int i) { return i == 0 ? Binds : Deep[i - 1]; }
    public IEnumerable<Dictionary<string, string>> Sets() { yield return Binds; foreach (var d in Deep) yield return d; yield return Fn; }
    public void Sync() { Left = Old(L); Right = Old(R); foreach (var l in Layers) l.Sync(); Arm(); }
}

public partial class Main : Window {
    static readonly string[] Tabs = { "Подсветка", "Боковые полоски", "Клавиши", "Макросы", "События", "Настройки", "Магниты", "Экран", "FAQ" }; const int Light = 0, Sides = 1, Keys = 2, Macros = 3, Events = 4, Setup = 5, Mag = 6, Scr = 7;
    readonly Engine engine = new Engine(); readonly BoardView view = new BoardView(); readonly string dir; Saved data; Full P { get { return data.Profiles[data.Current]; } }
    readonly TextBlock status = Look.Text("", 13, Look.Quiet); readonly StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal }, left = new StackPanel(), mid = new StackPanel(), side = new StackPanel(); readonly DockPanel preset = new DockPanel(); readonly WrapPanel profiles = new WrapPanel(), tools = new WrapPanel();
    readonly RowDefinition boardRow = new RowDefinition(); readonly ColumnDefinition sideCol = new ColumnDefinition(); Border sideCard, saveB, swatch;
    int tab, sel, macro, aim, cat; string brush = "#00e5a8"; Layer chosen; bool pick, fn, quit, grab; readonly List<int> grabMods = new List<int>(); Macro rec; readonly List<Take> takes = new List<Take>(); TextBlock recInfo; Node mark, pickNode; List<Node> into; int pickCat; readonly Stopwatch recTime = new Stopwatch(); readonly HashSet<int> recDown = new HashSet<int>();
    readonly object gate = new object(); volatile bool stop, screenOff; IMemory link; int breaks; readonly ConcurrentQueue<Action> jobs = new ConcurrentQueue<Action>(); Thread loop; public bool Quiet, StartHidden, Smoke; volatile string wish; readonly Guard guard = new Guard(); System.Windows.Forms.NotifyIcon tray;
    readonly List<string> undo = new List<string>(); string last; Dictionary<string, string> Set { get { return fn ? P.Fn : P.Base(P.KeyLayer); } }

    public Main(string folder, bool quiet) {
        dir = folder; Quiet = quiet; Load(); Title = "Skyfall Studio, версия " + Version.Number; Width = 1260; Height = 840; MinWidth = 960; MinHeight = 660; Background = Look.Back; FontFamily = new FontFamily("Segoe UI"); UseLayoutRounding = true; Resources = Theme.Styles(); SourceInitialized += (o, e) => Theme.Frame(this);
        var all = new DockPanel { Background = Theme.Glow() }; Content = all; var strip = new Border { Background = Look.B("#a0060708"), Padding = new Thickness(18, 6, 18, 0) }; DockPanel.SetDock(strip, Dock.Top); all.Children.Add(strip); var sp = new DockPanel(); strip.Child = sp; var logo = new TextBlock { Text = "SKYFALL", FontSize = 21, FontWeight = FontWeights.Black, FontStyle = FontStyles.Italic, Foreground = Look.Hot, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 26, 4) }; help = Look.Button("?", () => Go(tab == Faq ? before : Faq)); help.Width = help.Height = 30; help.Padding = new Thickness(0, 3, 0, 0); help.CornerRadius = new CornerRadius(15); help.VerticalAlignment = VerticalAlignment.Center; help.Margin = new Thickness(8, 0, 0, 5); help.ToolTip = "FAQ: ответы и готовые примеры. Ещё раз: вернуться"; ((TextBlock)help.Child).TextAlignment = TextAlignment.Center; DockPanel.SetDock(help, Dock.Right); sp.Children.Add(logo); sp.Children.Add(help); sp.Children.Add(tabs);
        var body = new Grid { Margin = new Thickness(16, 12, 16, 14) }; all.Children.Add(body); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) }); body.ColumnDefinitions.Add(new ColumnDefinition()); body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); body.RowDefinitions.Add(new RowDefinition());
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; Grid.SetColumnSpan(head, 2); body.Children.Add(head); saveB = Look.Button("Сохранить", SendAll); saveB.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(saveB, Dock.Right); head.Children.Add(saveB); DockPanel.SetDock(status, Dock.Right); status.MaxWidth = 420; status.Margin = new Thickness(12, 0, 14, 0); status.TextAlignment = TextAlignment.Right; head.Children.Add(status); head.Children.Add(profiles);
        var lc = new DockPanel(); Grid.SetRow(lc, 1); body.Children.Add(lc); DockPanel.SetDock(preset, Dock.Top); preset.Margin = new Thickness(0, 0, 0, 10); lc.Children.Add(preset); lc.Children.Add(Card(left));
        var main = new Grid { Margin = new Thickness(16, 0, 0, 0) }; Grid.SetRow(main, 1); Grid.SetColumn(main, 1); body.Children.Add(main); main.RowDefinitions.Add(boardRow); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.15, GridUnitType.Star) });
        main.Children.Add(view); view.Touch += Touch; view.HubDone += Changed; tools.Margin = new Thickness(0, 10, 0, 6); Grid.SetRow(tools, 1); main.Children.Add(tools); swatch = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(7), BorderBrush = Look.Ink, BorderThickness = new Thickness(2), ToolTip = "Цвет кисти" };
        var low = new Grid(); Grid.SetRow(low, 2); main.Children.Add(low); low.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) }); low.ColumnDefinitions.Add(sideCol); low.Children.Add(Card(mid)); sideCard = Card(side); sideCard.Margin = new Thickness(12, 0, 0, 0); Grid.SetColumn(sideCard, 1); low.Children.Add(sideCard);
        Top(); Go(Light); PreviewKeyDown += OnKeys; PreviewMouseDown += (o, e) => { var b = Keyboard.FocusedElement as TextBox; if (b != null && !b.IsMouseOver) Keyboard.ClearFocus(); }; StateChanged += (o, e) => { if (WindowState == WindowState.Minimized && tray != null) Away(); }; Closing += (o, e) => { if (!Quiet && !quit && tray != null) { e.Cancel = true; Away(); } };
        Loaded += (o, e) => { if (Quiet) return; Tray(); Raw(); if (!Smoke) Listen(); if (Application.Current != null) Application.Current.SessionEnding += (x, y) => quit = true; if (StartHidden) Hide(); loop = new Thread(Run) { IsBackground = true }; loop.Start(); new Thread(Watch) { IsBackground = true }.Start(); };
        Closed += (o, e) => { stop = true; foreach (var p in players.Values) p.Stop(); foreach (var p in players.Values) p.Join(300); if (loop != null) loop.Join(1500); guard.Set(false, false, false, false); if (tray != null) tray.Dispose(); Save(); };
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; tick.Tick += (o, e) => { if (IsVisible && WindowState != WindowState.Minimized) { view.InvalidateVisual(); Preview(); } if (rec != null && recInfo != null) recInfo.Text = (recTime.ElapsedMilliseconds / 1000.0).ToString("0.0") + " с, событий: " + takes.Count; }; if (!Quiet) tick.Start();
    }
    static Border Card(StackPanel p) { p.Margin = new Thickness(0, 0, 8, 0); return new Border { Background = Look.Panel, BorderBrush = Look.B("#1f2024"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 6, 10), Child = new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } }; }

    void Tray() {
        if (!Smoke && Pc.Auto) Pc.Auto = true;                                            // автозапуск всегда ведёт на последнюю открытую версию
        var m = new System.Windows.Forms.ContextMenu(); m.Popup += (o, e) => {
            m.MenuItems.Clear(); for (int i = 0; i < data.Profiles.Count; i++) { int n = i; m.MenuItems.Add(new System.Windows.Forms.MenuItem(data.Profiles[i].Name, (x, y) => Switch(n)) { Checked = i == data.Current, RadioCheck = true }); }
            m.MenuItems.Add("-"); m.MenuItems.Add(new System.Windows.Forms.MenuItem("Игровой режим", (x, y) => { P.Play = !P.Play; Changed(); }) { Checked = P.Play }); m.MenuItems.Add("Остановить макросы", (x, y) => HaltAll()); m.MenuItems.Add("-"); m.MenuItems.Add("Открыть", (x, y) => Back()); m.MenuItems.Add("Выйти", (x, y) => Quit()); }; m.MenuItems.Add("Открыть");
        tray = new System.Windows.Forms.NotifyIcon { Icon = Picture(), Text = "Skyfall Studio, версия " + Version.Number, Visible = true, ContextMenu = m }; tray.MouseClick += (o, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Back(); };
    }
    static System.Drawing.Icon Picture() { using (var b = new System.Drawing.Bitmap(32, 32)) { using (var g = System.Drawing.Graphics.FromImage(b)) { g.Clear(System.Drawing.Color.FromArgb(10, 11, 12)); for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) { using (var q = new System.Drawing.SolidBrush(x == 1 && y == 0 || y == 1 ? System.Drawing.Color.FromArgb(242, 193, 0) : System.Drawing.Color.FromArgb(70, 72, 78))) g.FillRectangle(q, 3 + x * 9, 3 + y * 9, 8, 8); } } return System.Drawing.Icon.FromHandle(b.GetHicon()); } }
    void Away() { Hide(); if (data.Told) return; data.Told = true; Save(); tray.ShowBalloonTip(5000, "Skyfall Studio работает", "Подсветка не выключится. Открыть или выйти можно через значок у часов.", System.Windows.Forms.ToolTipIcon.Info); }
    void Quit() { quit = true; Close(); }
    /// Вторая запущенная копия просит эту показаться или выйти.
    void Listen() { foreach (var n in new[] { "SkyfallStudioShow", "SkyfallStudioQuit" }) { var name = n; var ev = new EventWaitHandle(false, EventResetMode.AutoReset, name); new Thread(() => { while (true) { ev.WaitOne(); Dispatcher.BeginInvoke(new Action(() => { if (name == "SkyfallStudioQuit") Quit(); else Back(); })); } }) { IsBackground = true }.Start(); } }
    public static void Call(string name) { EventWaitHandle ev; if (EventWaitHandle.TryOpenExisting(name, out ev)) using (ev) ev.Set(); }
    void Back() { Show(); WindowState = WindowState.Normal; Activate(); }
    void OnKeys(object o, KeyEventArgs e) {
        if (rec != null || grab) { e.Handled = true; return; } bool text = Keyboard.FocusedElement is TextBox; if (text && e.Key == System.Windows.Input.Key.Enter && !((TextBox)Keyboard.FocusedElement).AcceptsReturn) { Keyboard.ClearFocus(); e.Handled = true; }
        if (!text && e.Key == System.Windows.Input.Key.Z && Keyboard.Modifiers == ModifierKeys.Control) { Undo(); e.Handled = true; }
    }
    public void Undo() {
        if (undo.Count == 0) { Say("Отменять больше нечего"); return; } var s = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
        lock (gate) { var was = data; data = Js().Deserialize<Saved>(s); data.WrittenKeys = was.WrittenKeys; data.WrittenLight = was.WrittenLight; data.WrittenSide = was.WrittenSide; data.KeysId = was.KeysId; data.WrittenMag = was.WrittenMag; data.Model = was.Model; data.Shelf = was.Shelf; foreach (var p in data.Profiles) p.Fix(); } last = s; Top(); Store(s); Draw();
    }

    // ---- профили
    string File1 { get { return Path.Combine(dir, "profiles.json"); } }
    void Load() {
        try { if (File.Exists(File1)) data = Js().Deserialize<Saved>(File.ReadAllText(File1, Encoding.UTF8)); } catch (Exception) { File.Copy(File1, File1 + ".испорчен", true); data = null; }
        if (data == null || data.Profiles.Count == 0) { data = new Saved(); data.Profiles.Add(new Full { Layers = { new Layer() } }); data.Profiles.Add(new Full { Name = "Музыка", Left = "sound", Right = "sound", Layers = { new Layer { Kind = "static", A = "#0a1030" }, new Layer { Kind = "eq" } } }); data.Profiles.Add(new Full { Name = "Игра", Layers = { new Layer { Kind = "screen" }, new Layer { Kind = "press" } } }); }
        data.Current = Math.Max(0, Math.Min(data.Profiles.Count - 1, data.Current)); foreach (var p in data.Profiles) p.Fix(); Board.Use(data.Model == "MAG" ? MagBoard.New[0] : 0); Board.BySlot = data.BySlot; last = Json(data);
    }
    void Save() { string s; lock (gate) { foreach (var p in data.Profiles) p.Sync(); s = Json(data); } if (s != last) { undo.Add(last); if (undo.Count > 60) undo.RemoveAt(0); last = s; } Store(s); }
    void Store(string s) { if (Quiet) return; try { var f = File1 + ".new"; File.WriteAllText(f, s, Encoding.UTF8); if (File.Exists(File1)) File.Replace(f, File1, null); else File.Move(f, File1); } catch (IOException e) { Say("Профили не сохранились: " + e.Message); } catch (UnauthorizedAccessException) { Say("Нет прав на запись рядом с программой, перенеси её в другую папку"); } }
    void Changed() { Mirror(); Save(); Draw(); }
    void Say(string s) { Dispatcher.BeginInvoke(new Action(() => status.Text = s)); }
    void Switch(int n) { lock (gate) data.Current = n; Top(); Changed(); }
    void Top() { Choose(P.Layers.LastOrDefault()); macro = 0; }
    void Choose(Layer l) { mark = pickNode = null; into = null; chosen = l; aim = l != null && l.Kind == "static" && l.Bare ? 1 : 0; sel = 0; pick = grab = false; }

    public void Go(int t) { if (rec != null) { Say("Сначала останови запись макроса"); return; } if (t == Faq && tab != Faq) before = tab; tab = t; sel = 0; pick = grab = false; Draw(); ((ScrollViewer)mid.Parent).ScrollToTop(); }
    bool Filling { get { return chosen != null && chosen.Kind == "static" && P.Layers.Contains(chosen); } }
    /// Куда красить мышкой: в выбранную заливку, иначе в верхнюю без общего цвета, иначе в новую такую же поверх всего.
    Layer PaintLayer() { var l = Filling ? chosen : P.Layers.LastOrDefault(x => x.Kind == "static" && x.Bare); if (l == null) { l = Layer.Make("static"); l.Bare = true; P.Layers.Add(l); } l.On = true; return l; }
    void Touch(HKey k, int s, bool erase) {
        if (tab == Mag) { if (k == null || k.Hid > 1000 || calib != 0) return; if (erase) magSel.Remove(k.Hid.ToString()); else magSel.Add(k.Hid.ToString()); Draw(); return; }
        if (tab == Keys) { if (k != null && Locked(k, fn)) { Say(Hint(k).Replace("\n", ". ")); return; } if (k != null) { view.Chosen = k; grab = false; Draw(); } return; }
        if (tab == Sides) { if (s < 0) return; lock (gate) { P.Side[s] = erase ? null : brush; if (P.L.Kind != "dots") P.L = Layer.Make("dots"); } Changed(); return; }
        if (tab == Macros) { if (k == null || pickNode == null || k.Hid > 1000) return; pickNode.Keys.Remove(0); if (erase) pickNode.Keys.Remove(k.Hid); else if (!pickNode.Keys.Contains(k.Hid)) pickNode.Keys.Add(k.Hid); Changed(); return; }
        if (k == null) return; var id = k.Hid.ToString();
        lock (gate) { if (pick && chosen != null) { if (erase) chosen.Only.Remove(id); else if (!chosen.Only.Contains(id)) chosen.Only.Add(id); } else if (erase) { if (Filling) chosen.Paint.Remove(id); else { var l = P.Layers.LastOrDefault(x => x.Paint.ContainsKey(id)); if (l != null) l.Paint.Remove(id); } } else { var l = PaintLayer(); l.Paint[id] = brush; if (l != chosen) Choose(l); aim = 1; } } Changed();
    }

    // ---- общие кусочки
    static TextBlock Head(Panel to, string s, double top = 0) { return Look.Add(to, new TextBlock { Text = s, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Look.Ink, TextWrapping = TextWrapping.Wrap }, 0, top, 0, 6); }
    static TextBlock Note(Panel to, string s, double top = 0) { return Look.Add(to, Look.Text(s, 13, Look.Quiet), 0, top, 0, 5); }
    static Border Toggle(Panel to, string s, bool on, Action go) { var b = Look.Add(to, Look.Button(s, go), 0, 0, 5, 5); Look.Mark(b, on); return b; }
    /// Кнопка со значком, подпись рядом или во всплывающей подсказке.
    static Border Tile(Panel to, Func<Brush, FrameworkElement> icon, string text, string tip, bool on, Action go) {
        var b = Toggle(to, "", on, go); var ink = on ? Look.Hot : Look.Ink; var q = new StackPanel { Orientation = Orientation.Horizontal }; q.Children.Add(icon(ink)); if (text != null) Look.Add(q, Look.Text(text, 13.5, ink), 7); b.Child = q; b.ToolTip = tip; b.MinHeight = 32; return b;
    }
    static Border Plain(string s, Action go) { var b = Look.Button(s, go); b.Background = Brushes.Transparent; b.Tag = b.BorderBrush = Brushes.Transparent; b.Padding = new Thickness(6, 4, 6, 4); b.MouseLeave += (o, e) => b.BorderBrush = Brushes.Transparent; return b; }
    static Border Small(string s, double w, string tip, Action go) { var b = Look.Button(s, go); b.Width = w; b.Padding = new Thickness(0, 6, 0, 6); b.ToolTip = tip; b.Margin = new Thickness(4, 0, 0, 0); ((TextBlock)b.Child).TextAlignment = TextAlignment.Center; DockPanel.SetDock(b, Dock.Right); return b; }
    static string Title1(string k) { return Engine.Kinds.Concat(Engine.SideKinds).Where(x => x[0] == k).Select(x => x[1]).FirstOrDefault() ?? k; }
    static string Pct(double v) { return Math.Round(v * 100) + "%"; }
    void Slide(Panel to, string name, double v, double min, double max, Func<double, string> show, Action<double> set) {
        var g = Look.Add(to, new DockPanel(), 0, 4); var o = Look.Text(show(v), 13, Look.Hot); o.Width = 62; o.TextAlignment = TextAlignment.Right; DockPanel.SetDock(o, Dock.Right); g.Children.Add(o); var n = Look.Text(name, 13.5, Look.Ink); n.Width = 96; g.Children.Add(n);
        var s = new Slider { Minimum = min, Maximum = max, Value = v, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center }; s.ValueChanged += (a, e) => { o.Text = show(e.NewValue); lock (gate) set(e.NewValue); Mirror(); }; s.LostMouseCapture += (a, e) => Save(); g.Children.Add(s);
    }
    static TextBox Box(string v) { return new TextBox { Text = v, Background = Look.Back, Foreground = Look.Ink, CaretBrush = Look.Ink, BorderBrush = Look.Line, Padding = new Thickness(6, 4, 6, 4), FontSize = 13.5 }; }
    void Commit(TextBox b, string v, Action<string> set) { b.LostKeyboardFocus += (o, e) => { if (b.Text == v) return; v = b.Text; lock (gate) set(b.Text); Mirror(); Save(); Dispatcher.BeginInvoke(new Action(Draw)); }; }
    void Field(Panel to, string name, string v, Action<string> set) { Note(to, name, 6); Commit(Look.Add(to, Box(v)), v, set); }
    static Brush Grad(string[] c) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i < c.Length; i++) g.GradientStops.Add(new GradientStop(Look.C(Rgb.Parse(c[i])), i / Math.Max(1.0, c.Length - 1))); return g; }

    // ---- цвета: одинаково для слоёв и для полосок
    void Colors(Panel to, Layer l, bool strip = false) {
        var r = l == null ? null : Rule.Of(l.Kind); bool own = r != null && r.Max > 0; Border live = null; GradBar bar = null; if (own) sel = Math.Max(0, Math.Min(l.Colors.Count - 1, sel));
        bool fill = own && !strip && l.Kind == "static"; Head(to, own ? "Цвета" : "Цвет кисти");
        if (fill) {
            if (l.Bare) aim = 1; var w = Look.Add(to, new WrapPanel(), 0, 0, 0, 3); Func<string, Border> dot = c => new Border { Width = 26, Height = 20, CornerRadius = new CornerRadius(3), Background = Look.B(c), BorderBrush = Look.Dark, BorderThickness = new Thickness(1) };
            if (l.Bare) Toggle(w, "+  Общий цвет", false, () => { lock (gate) l.Bare = false; aim = 0; Changed(); }).ToolTip = "Залить всю клавиатуру одним цветом";
            else {
                var all = dot(l.Colors[0]); var b = Tile(w, x => all, "Общий цвет", "Цвет всей клавиатуры", aim == 0, () => { aim = 0; Draw(); }); if (aim == 0) live = all;
                var x1 = Look.Add((Panel)b.Child, new Border { Background = Brushes.Transparent, Padding = new Thickness(9, 0, 0, 0), Child = Look.Text("✕", 12, Look.Quiet), ToolTip = "Убрать общий цвет: гореть будут только закрашенные клавиши" }); x1.MouseLeftButtonUp += (o, e) => { e.Handled = true; lock (gate) l.Bare = true; aim = 1; Changed(); };
            }
            var own1 = dot(brush); Tile(w, x => own1, "Кисть", "Этим цветом красишь клавиши мышкой", aim == 1, () => { aim = 1; Draw(); }); if (aim == 1) live = own1;
            if (l.Paint.Count > 0) Toggle(w, "Сбросить клавиши: " + l.Paint.Count, false, () => { lock (gate) l.Paint.Clear(); Changed(); }).ToolTip = "Стереть всё, что накрашено кистью";
            own = aim == 0;
        }
        if (strip && l != null && l.Kind == "spectrum") own = false; else if (own && (r.Random || strip && l.Kind != "static" && l.Kind != "grad")) { var w = Look.Add(to, new WrapPanel()); Toggle(w, strip ? "Один цвет" : "Свои цвета", !l.Random, () => { lock (gate) l.Random = false; Changed(); }); Toggle(w, strip ? "Радуга" : l.Kind == "stars" || l.Kind == "latch" ? "Случайные" : "Случайный на каждое нажатие", l.Random, () => { lock (gate) l.Random = true; Changed(); }); if (l.Random) own = false; }
        bool single = strip && own && l.Kind != "grad"; if (own && r.Max > 3 && !single) {
            var w = Look.Add(to, new WrapPanel(), 0, 0, 0, 4); foreach (var c in new[] { Rule.Rainbow, Rule.Meter, new[] { "#0000ff", "#ffffff", "#ff0000" }, new[] { "#003a00", "#00ff00" }, Rule.Fire }) { var set = c; var b = Look.Add(w, new Border { Width = 46, Height = 18, CornerRadius = new CornerRadius(3), Background = Grad(c), BorderBrush = l.Colors.SequenceEqual(c) ? Look.Ink : Look.Line, BorderThickness = new Thickness(l.Colors.SequenceEqual(c) ? 2 : 1), Cursor = Cursors.Hand, ToolTip = "Готовый узор" }, 0, 0, 6, 4); b.MouseLeftButtonUp += (o, e) => { lock (gate) l.Use(set); sel = 0; Changed(); }; }
        }
        if (own && !fill) {
            var w = Look.Add(to, new WrapPanel()); var chips = new List<FrameworkElement>();
            for (int i = 0; i < l.Colors.Count; i++) {
                int n = i; var c = Look.Add(w, new Border { BorderBrush = i == sel ? Look.Hot : Look.Line, BorderThickness = new Thickness(i == sel ? 2 : 1), CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 4, 5, 4), Background = Look.Back, Cursor = Cursors.Hand }, 0, 0, 5, 5); var q = new StackPanel { Orientation = Orientation.Horizontal }; c.Child = q;
                var dot = Look.Add(q, new Border { Width = 26, Height = 20, CornerRadius = new CornerRadius(3), Background = Look.B(l.Colors[i]) }); if (i == sel) live = dot; if (r.Max > 1) { c.ToolTip = "Нажми, чтобы менять. Зажми и тащи, чтобы переставить"; Look.Add(q, Look.Text((i + 1).ToString(), 12.5, Look.Quiet), 6, 0, 2); }
                if (l.Colors.Count > 1) { var x = Look.Add(q, new Border { Background = Brushes.Transparent, Padding = new Thickness(5, 0, 3, 0), Child = Look.Text("✕", 12, Look.Quiet), ToolTip = "Убрать цвет" }); x.MouseLeftButtonUp += (o, e) => { e.Handled = true; lock (gate) l.Drop(n); if (sel >= n && sel > 0) sel--; Changed(); }; }
                c.MouseLeftButtonUp += (o, e) => { sel = n; brush = l.Colors[n]; Draw(); }; chips.Add(c);
            }
            if (chips.Count > 1) Drag.Order(chips, (a, b) => { lock (gate) l.MoveColor(a, b); sel = b; Changed(); });
            if (l.Colors.Count < r.Max && !single) { var plus = Look.Add(w, Look.Button("+", () => { lock (gate) sel = l.Add(); brush = l.Colors[sel]; Changed(); }), 0, 0, 0, 5); plus.ToolTip = "Добавить цвет, всего до " + r.Max; }
            if (r.Grad && l.Colors.Count > 1) {
                bar = Look.Add(to, new GradBar { L = l, Sel = sel, Height = 34, ToolTip = "Тащи ползунки. Нажми на пустом месте, чтобы добавить цвет" }, 0, 2, 0, 6); bar.Moved += (i, v) => { lock (gate) l.Slide(i, v); Mirror(); }; bar.Done += Changed;
                bar.Picked += i => { if (i == sel) return; sel = i; brush = l.Colors[i]; swatch.Background = Look.B(brush); live = (Border)((StackPanel)((Border)chips[i]).Child).Children[0]; for (int n = 0; n < chips.Count; n++) { ((Border)chips[n]).BorderBrush = n == i ? Look.Hot : Look.Line; ((Border)chips[n]).BorderThickness = new Thickness(n == i ? 2 : 1); } };
                bar.Added += v => { if (l.Colors.Count >= r.Max) { Say("Больше " + r.Max + " цветов нельзя"); return; } lock (gate) sel = l.AddAt(v); brush = l.Colors[sel]; Changed(); };
            }
        }
        Action<Rgb> put = c => { string h = c.Hex(); if (!own || !fill) brush = h; swatch.Background = Look.B(brush); if (live != null) live.Background = Look.B(h); if (!own) return; lock (gate) l.Colors[sel] = h; Mirror(); if (bar != null) bar.InvalidateVisual(); };
        var p = Look.Add(to, new Palette { Height = 92, Cursor = Cursors.Cross }, 0, 2, 0, 6); var row = Look.Add(to, new WrapPanel()); var hex = Look.Add(row, Box(own ? l.Colors[sel] : brush), 0, 0, 6, 5); hex.Width = 84; hex.ToolTip = "Цвет кодом, например #ff8000";
        p.Pick += c => { put(c); hex.Text = c.Hex(); }; p.Done += Changed; hex.LostKeyboardFocus += (o, e) => { var s = hex.Text.Trim().TrimStart('#'); int v; if (s.Length != 6 || !int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v)) { hex.Text = own ? l.Colors[sel] : brush; return; } if ("#" + s.ToLower() == (own ? l.Colors[sel] : brush)) return; put(Rgb.Parse(s)); Dispatcher.BeginInvoke(new Action(Changed)); };
        foreach (var c in new[] { "#ffffff", "#ff0000", "#ff8000", "#ffff00", "#00ff00", "#00ffff", "#0000ff", "#ff00ff" }.Concat(data.Swatches)) { var h = c; var b = Look.Add(row, new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(4), Background = Look.B(c), BorderBrush = Look.Line, BorderThickness = new Thickness(1), Cursor = Cursors.Hand }, 0, 0, 5, 5); b.MouseLeftButtonUp += (o, e) => { put(Rgb.Parse(h)); Changed(); }; if (data.Swatches.Contains(c)) { b.ToolTip = "Правая кнопка убирает"; b.MouseRightButtonUp += (o, e) => { data.Swatches.Remove(h); Changed(); }; } }
        if (data.Swatches.Count < 12) { var add = Look.Add(row, Look.Button("+", () => { var c = own ? l.Colors[sel] : brush; if (!data.Swatches.Contains(c)) data.Swatches.Add(c); Changed(); }), 0, 0, 0, 5); add.Padding = new Thickness(7, 1, 7, 3); add.ToolTip = "Запомнить этот цвет"; }
    }
    void Tuning(Panel to, Layer l, bool strip) {
        Action<string[]> dirs = names => { var q = Look.Add(to, new WrapPanel(), 0, 4); for (int i = 0; i < names.Length; i++) { int n = i; Toggle(q, names[i], l.Dir == n, () => { lock (gate) l.Dir = n; Changed(); }); } };
        if (l.Kind == "wave" && !strip) dirs(new[] { "→", "←", "↓", "↑" }); if (l.Kind == "wheel") { dirs(new[] { "↻", "↺" }); Note(to, "Центр колеса тащи мышкой прямо по клавиатуре."); }
        if (l.Kind == "latch") { Note(to, l.Random ? "Нажал: клавиша зажглась случайным цветом. Нажал ещё раз: погасла, видно слой ниже." : l.Colors.Count > 1 ? "Каждое нажатие берёт следующий цвет, после последнего клавиша гаснет, и видно слой ниже." : "Нажал: клавиша зажглась. Нажал ещё раз: погасла, видно слой ниже."); Toggle(Look.Add(to, new WrapPanel()), "Погасить все", false, engine.Unlatch); }
        if (l.Kind == "eq" || l.Kind == "level") Slide(to, "Чуткость", l.Size, 0, 1, Pct, v => l.Size = v);
        if (Array.IndexOf(new[] { "wave", "wheel", "spectrum", "breath", "fire", "press", "ripple", "stars", "snake" }, l.Kind) >= 0) Slide(to, "Скорость", l.Speed, .05, 1, Pct, v => l.Speed = v); if (!strip && l.Kind == "wave" || l.Kind == "ripple") Slide(to, "Ширина", l.Size, 0, 1, Pct, v => l.Size = v);
    }

    // ---- вкладки
    /// Режим полосок уходит в клавиатуру сам, несохранённым бывает только рисунок.
    bool SideFresh { get { return Strips.Picture(P.L) && data.WrittenSide != SideState(); } }
    void Draw() {
        bool nl = data.WrittenLight != LightState(), ns = SideFresh, nk = data.WrittenKeys != KeysState(), nm = MagFresh; tabs.Children.Clear(); Look.Mark(help, tab == Faq); profiles.Children.Clear(); tools.Children.Clear(); left.Children.Clear(); mid.Children.Clear(); side.Children.Clear();
        foreach (int i in Board.Mag ? new[] { 0, 1, 2, 6, 7, 3, 4, 5 } : new[] { 0, 1, 2, 3, 4, 5 }) { int n = i; bool on = i == tab; var ink = on ? Look.Hot : Look.Quiet; bool fresh = i == Light ? nl : i == Sides ? ns : i == Mag ? nm : i == Keys && nk; var b = Look.Add(tabs, new Border { Background = Brushes.Transparent, BorderBrush = on ? Look.Hot : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(13, 10, 13, 11), Cursor = Cursors.Hand }, 0, 0, 4); var row = new StackPanel { Orientation = Orientation.Horizontal }; b.Child = row; row.Children.Add(Icons.Glyph(new[] { "\uE706", "\uE790", "\uE765", "\uE81E", "\uE945", "\uE713", "\uE9E9", "\uE7F4" }[i], 17, ink)); Look.Add(row, Look.Text(Tabs[i], 14.5, ink), 9); if (fresh) Look.Add(row, new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Look.Hot, VerticalAlignment = VerticalAlignment.Top }, 5, 2); if (fresh) b.ToolTip = "Есть изменения, не сохранённые в клавиатуру"; b.MouseLeftButtonUp += (o, e) => Go(n); }
        for (int i = 0; i < data.Profiles.Count; i++) { int n = i; Toggle(profiles, data.Profiles[i].Name, i == data.Current, () => Switch(n)); }
        Look.Add(profiles, Look.Button("+", () => { var p = new Full { Name = "Пресет " + (data.Profiles.Count + 1), Layers = { new Layer() } }; p.Fix(); lock (gate) { data.Profiles.Add(p); data.Current = data.Profiles.Count - 1; } Top(); Changed(); }), 0, 0, 0, 5).ToolTip = "Новый пресет"; DrawPreset();
        saveB.Visibility = tab == Setup || tab == Events || tab == Scr || tab == Faq ? Visibility.Hidden : Visibility.Visible; Look.Fill(saveB, tab == Light ? nl : tab == Sides ? ns : tab == Mag ? nm : nk); saveB.ToolTip = "Записать эту вкладку в память клавиатуры, только то, что изменилось.\nБудет работать и без программы.";
        if (tab == Macros) CheckPick(); bool paint = tab == Macros && pickNode != null && pickNode.T == "light"; bool board = tab <= Keys || tab == Mag && calib != 1 || paint; boardRow.Height = new GridLength(board ? 1 : 0, GridUnitType.Star); boardRow.MaxHeight = board ? 320 : 0; view.Visibility = board ? Visibility.Visible : Visibility.Collapsed; bool two = tab <= Sides || tab == Macros || tab == Events || tab == Mag && calib == 0; sideCol.Width = new GridLength(tab == Macros || tab == Events ? .72 : two ? 1 : 0, GridUnitType.Star); sideCard.Visibility = two ? Visibility.Visible : Visibility.Collapsed;
        swatch.Background = Look.B(brush); view.Flat = tab == Keys || tab == Mag; view.Tip = tab == Keys ? Hint : (Func<HKey, string>)null; view.Mark = tab == Mag ? MagMark : (Func<HKey, string>)null; view.Chosen = tab == Keys ? view.Chosen ?? Board.Keys[1] : null; view.Binds = tab == Keys ? Set : new Dictionary<string, string>(); view.Picked = tab == Mag ? magSel.ToList() : paint ? pickNode.Keys.Select(h => h.ToString()).ToList() : pick && chosen != null ? chosen.Only : null; view.Hub = tab == Light && chosen != null && chosen.Kind == "wheel" ? chosen : null; guard.Set(P.Play && !Quiet, P.NoWin, P.NoTab, P.NoF4);
        if (tab == Light) DrawLight(); else if (tab == Sides) DrawSides(); else if (tab == Keys) DrawKeys(); else if (tab == Macros) DrawMacros(); else if (tab == Events) DrawEvents(); else if (tab == Mag) DrawMag(); else if (tab == Scr) DrawScreen(); else if (tab == Faq) DrawFaq(); else DrawSetup(); view.InvalidateVisual();
    }
    /// Под пресетами: название, его можно править прямо здесь, и корзина.
    void DrawPreset() {
        preset.Children.Clear(); if (data.Profiles.Count > 1) { var x = Small("\uE74D", 34, "Удалить этот пресет", () => { if (MessageBox.Show(this, "Удалить пресет «" + P.Name + "»?", "Skyfall Studio", MessageBoxButton.YesNo) == MessageBoxResult.Yes) RemovePreset(); }); ((TextBlock)x.Child).FontFamily = Icons.Font; preset.Children.Add(x); }
        var b = Box(P.Name); b.FontSize = 14.5; b.ToolTip = "Название пресета. Нажми, исправь и нажми Enter"; Commit(b, P.Name, Rename); preset.Children.Add(b);
    }
    void Rename(string s) { string old = P.Name; if (s.Trim() == "") return; P.Name = s.Trim(); foreach (var p in data.Profiles) foreach (var m in p.Macros) Renamed(m.Nodes, old, P.Name); }
    /// Блоки «Сменить пресет» помнят пресет по имени, поэтому переименовываем и в них.
    static void Renamed(List<Node> l, string old, string now) { foreach (var n in l) { if (n.T == "preset" && n.Text == old) n.Text = now; Renamed(n.Body, old, now); } }
    void RemovePreset() { lock (gate) { data.Profiles.RemoveAt(data.Current); data.Current = Math.Max(0, data.Current - 1); } Top(); Changed(); }
    void DrawLight() {
        Head(left, "Слои").Margin = new Thickness(0, 0, 0, 1); Note(left, "Верхний перекрывает нижние. Зажми и тащи, чтобы переставить."); var rows = new List<FrameworkElement>();
        for (int i = P.Layers.Count - 1; i >= 0; i--) {
            var l = P.Layers[i]; var row = Look.Add(left, new DockPanel { Background = Brushes.Transparent }, 0, 0, 0, 5); row.Children.Add(Small("✕", 32, "Удалить слой. Вернуть: Ctrl+Z", () => { lock (gate) P.Layers.Remove(l); if (chosen == l) Choose(P.Layers.LastOrDefault()); Changed(); }));
            var eye = Small(l.On ? "\uE7B3" : "\uED1A", 36, l.On ? "Слой включён" : "Слой выключен", () => { lock (gate) l.On = !l.On; Changed(); }); ((TextBlock)eye.Child).FontFamily = Icons.Font; ((TextBlock)eye.Child).Foreground = l.On ? Look.Hot : Look.Quiet; row.Children.Add(eye); var b = Look.Button(Title1(l.Kind), () => { Choose(l); Draw(); }); Look.Mark(b, l == chosen); row.Children.Add(b); rows.Add(row);
        }
        if (rows.Count > 1) Drag.Order(rows, (a, b) => { int n = P.Layers.Count - 1; lock (gate) { var l = P.Layers[n - a]; P.Layers.RemoveAt(n - a); P.Layers.Insert(n - b, l); } Changed(); });
        if (Mute) { var top = Native.Top(P); Look.Add(left, Look.Text("Прошивка этой клавиатуры не принимает живые цвета. " + (top != null ? "После «Сохранить» эффект «" + Title1(top.Kind) + "» нарисует она сама, только один и на всех клавишах." : "После «Сохранить» будет виден неподвижный рисунок. Круги, вспышку, волну, колесо, дыхание, звёзды и смену цветов она умеет сама."), 13, Look.Hot), 0, 6, 0, 4); }
        Note(left, "Добавить слой", 8); foreach (var k in Engine.Kinds) { var id = k[0]; Look.Add(left, Plain("+  " + k[1], () => { var l = Layer.Make(id); if (id == "static") l.Colors[0] = brush; lock (gate) if (id == "static") P.Layers.Insert(0, l); else P.Layers.Add(l); Choose(l); Changed(); })); }
        if (pick) Look.Add(tools, Look.Text(chosen != null && chosen.Kind == "ripple" ? "Води по клавишам, от которых пойдут круги. Правая кнопка убирает" : "Води по клавишам, где нужен этот слой. Правая кнопка убирает", 13, Look.Hot), 0, 0, 0, 4);
        var c = chosen != null && P.Layers.Contains(chosen) ? chosen : null; Colors(mid, c); Head(side, c == null ? "Общее" : Title1(c.Kind));
        if (c != null) {
            if (c.Kind == "static") {
                Note(side, c.Bare ? "Горят только закрашенные клавиши, остальные показывают слои ниже. Веди мышкой по схеме, правая кнопка стирает." : "Веди мышкой по схеме, чтобы перекрасить отдельные клавиши. Правая кнопка возвращает общий цвет.");
            } else { var w = Look.Add(side, new WrapPanel()); Toggle(w, c.Kind == "ripple" ? "От любой клавиши" : "На всей клавиатуре", c.Only.Count == 0 && !pick, () => { lock (gate) c.Only.Clear(); pick = false; Changed(); }); Toggle(w, pick ? "Готово" : c.Only.Count == 0 ? "Выбрать клавиши" : "Клавиш: " + c.Only.Count, pick || c.Only.Count > 0, () => { pick = !pick; Draw(); }); if (c.Kind == "ripple") Note(side, "Круги идут по всей клавиатуре. Выбери клавиши, если запускать их должны только они."); }
            Tuning(side, c, false); Slide(side, "Яркость слоя", c.Opacity, 0, 1, Pct, v => c.Opacity = v);
        }
        Slide(side, "Яркость всего", P.Bright, .05, 1, Pct, v => P.Bright = v);
    }
    /// У клавиатуры на обе полоски один режим, поэтому правая всегда повторяет левую. Разными бывают только точки.
    void Mirror() { lock (gate) P.R = P.L.Copy(); }
    void DrawSides() {
        var l = P.L; Head(left, "Что показывают полоски"); int n = 0;
        foreach (var k in Engine.SideKinds) { var id = k[0]; if (n == 0) Note(left, "Неподвижный рисунок, появляется по кнопке «Сохранить»"); if (n == 2) Note(left, "Живые, меняются сразу и на обеих полосках одинаково", 8); n++; var b = Look.Add(left, Look.Button(k[1], () => { lock (gate) P.L = Layer.Strip(id, brush); sel = 0; Changed(); }), 0, 0, 0, 5); Look.Mark(b, l.Kind == id); }
        tools.Children.Add(swatch); swatch.Margin = new Thickness(0, 0, 10, 4); Action<string> fill = c => { lock (gate) { for (int i = 0; i < 38; i++) P.Side[i] = c; P.L = Layer.Make("dots"); } Changed(); };
        if (l.Kind == "dots") { Look.Add(tools, Look.Button("Все точки этим цветом", () => fill(brush)), 0, 0, 6, 4); Look.Add(tools, Look.Button("Стереть точки", () => fill(null)), 0, 0, 12, 4); } Look.Add(tools, Look.Text("Точки на полосках можно красить мышкой по одной", 13, Look.Quiet), 0, 0, 0, 4);
        Colors(mid, l.Kind == "dots" || l.Kind == "off" ? null : l, true); Head(side, Title1(l.Kind));
        if (l.Kind == "dots") Note(side, "Выбери цвет слева и води по точкам. Если все точки одного цвета, он загорится сразу."); else if (l.Kind != "off") { Tuning(side, l, true); Slide(side, "Яркость", l.Opacity, 0, 1, Pct, v => l.Opacity = v); }
        Note(side, Strips.Picture(l) ? "Нажми «Сохранить», и рисунок появится на полосках. Он останется и при закрытой программе. До этого на них прошлый сохранённый рисунок." : "Режим уходит в клавиатуру сразу и остаётся в ней без программы. «Сохранить» отправит его ещё раз, если вдруг не дошёл.", 12);
    }
    static string KeyName(string hid) { return Bind.KeyName(int.Parse(hid)); }
    static readonly string[] Cats = { "Клавиши", "F1–F24", "Цифровой блок", "Музыка", "Мышь", "Сочетания", "Макросы" };
    /// Клавиша одного размера, как на схеме.
    static Border Cap(Panel to, string s, bool on, Action go) { var b = Look.Add(to, Look.Button(s, go), 0, 0, 6, 6); b.MinWidth = 46; b.Height = 42; b.Padding = new Thickness(9, 0, 9, 0); var t = (TextBlock)b.Child; t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; Look.Mark(b, on); return b; }
    static bool Locked(HKey k, bool fn) { return k.Hid == 1000 || fn && (k.Hid > 2000 || Array.IndexOf(new[] { 10, 13, 14 }, (int)FnFactory.Code(k.Slot)[0]) >= 0); }
    /// Подсказка к клавише на схеме: чем занята или что на ней стоит. null: обычная клавиша, говорить нечего.
    string Hint(HKey k) {
        if (k.Hid == 1000) return "Fn: пока зажата, работает слой Fn\nЗанята самой клавиатурой, менять нельзя"; string id = k.Hid.ToString(), now, name = (fn ? "Fn + " : "") + KeyName(id);
        if (Locked(k, fn)) return k.Hid > 2000 ? name + "\nНа слое Fn крутилка не меняется" : name + ": " + Bind.Built(FnFactory.Code(k.Slot)) + "\nЗанята самой клавиатурой, менять нельзя"; if (Set.TryGetValue(id, out now)) return name + "  →  " + Means(now);
        var c = Bind.Str(FnFactory.Code(k.Slot)); return fn && k.Hid < 1000 && c != Bind.Off ? name + ": " + Bind.Name(c) + "\nТак с завода, можно поменять" : null;
    }
    /// Назначение словами, у макроса сразу видно, что внутри.
    string Means(string code) {
        int u = Bind.MultiIndex(code), m = Bind.MacroIndex(code); Func<int, string> name = i => i >= 0 && i < P.Macros.Count ? "«" + P.Macros[i].Name + "»" : "ничего";
        if (u >= 0) { if (u >= P.Multi.Count) return "разные макросы"; var x = P.Multi[u]; return "разные макросы\nНажал: " + name(x.Press) + "\nДержу: " + name(x.Hold) + "\nОтпустил: " + name(x.Release); }
        if (m >= 0) { if (m >= P.Macros.Count) return "макрос, которого уже нет"; var l = new List<string>(); Lines(P.Macros[m].Nodes, "", l); return "макрос " + name(m) + ", " + new[] { "по нажатию", "включить и выключить", "пока держу" }[Math.Min(2, (int)Bind.Code(code)[1])] + (l.Count == 0 ? "\nОн пустой" : "\n" + string.Join("\n", l.Take(6).ToArray()) + (l.Count > 6 ? "\n…и ещё " + (l.Count - 6) : "")); }
        if (code == Bind.Off) return "отключена, ничего не делает"; var q = Bind.Combos.FirstOrDefault(x => x[2] == code); if (q != null) return q[0] + ", " + q[1].ToLower(); string s = Bind.Name(code), a; if (!P.Acts.TryGetValue(s, out a) || string.IsNullOrEmpty(a)) return s;
        return s + (a == "next" ? ", следующий профиль" : a == "play" ? ", игровой режим" : a.StartsWith("run:") ? ", открыть " + Path.GetFileName(a.Substring(4)) : a.StartsWith("text:") ? ", напечатать текст" : "");
    }
    static void Lines(List<Node> l, string pad, List<string> to) { foreach (var n in l) if (!n.Off) { string s = Sample.Tell(n); to.Add(pad + "• " + (s.Length > 70 ? s.Substring(0, 69) + "…" : s)); Lines(n.Body, pad + "    ", to); } }
    public string TestHint(string hid, bool onFn) { fn = onFn; Go(Keys); return Hint(Board.All.First(k => k.Hid.ToString() == hid)); }
    public void HintDemo() { fn = false; P.Macros.Clear(); P.Multi.Clear(); Sample.All.First(x => x.Title.StartsWith("Быстрые")).Put(P); P.Binds["60"] = "9,0,0,0"; P.Binds["61"] = "0,224,6,0"; P.Binds["62"] = Bind.MultiCode(P.AddMulti(new Multi { Press = 0, Release = 0 })); P.Binds["63"] = Bind.Off; P.Binds["64"] = "0,0,104,0"; P.Acts["F13"] = "play"; Changed(); }
    public void TipShot(string f, string s) { var t = view.TipBox(s); t.Measure(new Size(500, 300)); t.Arrange(new Rect(t.DesiredSize)); t.UpdateLayout(); var r = new RenderTargetBitmap(Math.Max(1, (int)t.ActualWidth), Math.Max(1, (int)t.ActualHeight), 96, 96, PixelFormats.Pbgra32); r.Render(t); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var z = File.Create(f)) e.Save(z); }
    void DrawKeys() {
        view.Locked = k => Locked(k, fn); if (Locked(view.Chosen, fn)) view.Chosen = Board.Keys.First(k => k.Hid == 58);
        // слева то, что уже назначено на этом слое
        Head(left, fn ? "Назначено на Fn" : "Назначено на слое " + (P.KeyLayer + 1)); if (Set.Count == 0) Note(left, "Пока ничего. Нажми клавишу или крутилку на схеме и выбери снизу, чем она станет.");
        foreach (var x in Set.ToList()) {
            var e = x; var row = Look.Add(left, new DockPanel(), 0, 0, 0, 6); var trash = Small("\uE74D", 34, "Вернуть как было", () => { Set.Remove(e.Key); Changed(); }); ((TextBlock)trash.Child).FontFamily = Icons.Font; row.Children.Add(trash); Action pick1 = () => { view.Chosen = Board.All.First(k => k.Hid.ToString() == e.Key); grab = false; Draw(); }; bool on = view.Chosen.Hid.ToString() == e.Key;
            var a = Look.Button(int.Parse(e.Key) > 2000 ? new[] { "⟲", "⟳", "◉" }[int.Parse(e.Key) - 2001] : KeyName(e.Key), pick1); a.Width = 74; a.Padding = new Thickness(4, 7, 4, 7); ((TextBlock)a.Child).TextAlignment = TextAlignment.Center; ((TextBlock)a.Child).TextWrapping = TextWrapping.NoWrap; a.Margin = new Thickness(0, 0, 5, 0); Look.Mark(a, on); row.Children.Add(a); var b = Look.Button(Bind.Name(e.Value), pick1); Look.Mark(b, on); row.Children.Add(b);
        }
        var read = Look.Add(left, Look.Button("Считать из клавиатуры", ReadBoard), 0, 8, 0, 6); read.ToolTip = "Взять в этот пресет то, что назначено в самой клавиатуре, например программой HATOR. Отменить: Ctrl+Z"; if (P.Sets().Any(d => d.Count > 0)) Look.Add(left, Look.Button("Убрать все назначения", () => { foreach (var d in P.Sets()) d.Clear(); Changed(); })).ToolTip = "На всех слоях этого пресета. Отменить: Ctrl+Z";
        // над списком: слой и подсказка к цветам
        Look.Add(tools, Look.Text("Базовый слой", 13.5, fn ? Look.Quiet : Look.Hot), 0, 0, 8, 5); for (int i = 0; i < 4; i++) { int n = i; Toggle(tools, (i + 1).ToString(), !fn && P.KeyLayer == i, () => { fn = grab = false; P.KeyLayer = n; Changed(); }).ToolTip = "После «Сохранить» клавиатура будет работать на этом слое"; } var fnb = Toggle(tools, "Слой Fn", fn, () => { fn = true; grab = false; Draw(); }); fnb.Margin = new Thickness(8, 0, 18, 5); fnb.ToolTip = "Что делают клавиши, пока зажата Fn";
        foreach (var g in new[] { new { C = Look.Hot, L = Look.Hot, S = "изменена" }, new { C = Look.Dark, L = Look.Hot, S = "отключена" }, new { C = (Brush)Look.B("#3f4247"), L = (Brush)Look.B("#3f4247"), S = "системная" } }) { Look.Add(tools, new Border { Width = 13, Height = 13, CornerRadius = new CornerRadius(7), Background = g.C, BorderBrush = g.L, BorderThickness = new Thickness(1.5) }, 0, 0, 6, 5); Look.Add(tools, Look.Text(g.S, 12.5, Look.Quiet), 0, 0, 14, 5); }

        var c = view.Chosen; var id = c.Hid.ToString(); string now; Set.TryGetValue(id, out now); Action<string> put = code => { if (code == null) { Say("Вместе можно не больше трёх клавиш"); return; } Set[id] = code; grab = false; Changed(); };
        Head(mid, (fn ? "Fn + " : "") + KeyName(id) + "   →   " + (now != null ? Bind.Name(now) : fn ? Bind.FnUsual(c) : c.Hid > 2000 ? "как было, обычно «" + Bind.Name(Bind.Str(Memory.Factory(c))) + "»" : "обычная клавиша")); var top = Look.Add(mid, new WrapPanel(), 0, 0, 0, 6);
        CatchButton(top, "Нажать нужную клавишу"); Tile(top, b => Icons.Glyph("\uE711", 12, b), "Отключить", "Клавиша перестанет что-либо делать", now == Bind.Off, () => put(Bind.Off)); if (now != null) Tile(top, b => Icons.Glyph("\uE7A7", 13, b), "Вернуть как было", "Убрать назначение", false, () => { Set.Remove(id); Changed(); });
        Pills(mid, cat, Cats.Length);
        int f13 = now != null && now.StartsWith("0,0,") ? Bind.Code(now)[2] - 91 : 0; if (f13 >= 13 && f13 <= 24) DrawAct("F" + f13);
        if (cat < 6) KeyTiles(mid, cat, now, c.Hid < 1000 ? "0,0," + c.Hid + ",0" : null, put);
        else {
            int at = now == null ? -1 : Bind.MacroIndex(now); var w = Look.Add(mid, new WrapPanel()); if (now == null || Bind.MultiIndex(now) < 0) for (int i = 0; i < P.Macros.Count; i++) { int n = i; Cap(w, (i + 1) + ". " + P.Macros[i].Name + (P.Macros[i].InBoard ? "" : "  ◆"), at == i, () => put("9,0," + n + ",0")).ToolTip = P.Macros[i].InBoard ? "Работает и без программы" : "Работает, пока запущена Skyfall Studio"; } Cap(w, "●  Записать новый", false, () => { Go(Macros); StartRec(); });
            if (at >= 0) { int type = Bind.Code(now)[1]; Note(mid, "Как запускать", 4); w = Look.Add(mid, new WrapPanel()); string[] how = { "По нажатию", "Вкл / выкл", "Пока держу" }; for (int i = 0; i < 3; i++) { int n = i; if (i < 2 || c.Hid < 2000) Toggle(w, how[i], type == i, () => put("9," + n + "," + at + ",0")); } if (c.Hid > 2000) Note(mid, "«Пока держу» у крутилки не бывает: её нельзя удержать."); }
            DrawMulti(id, now, put);
        }
    }
    void CatchButton(Panel to, string text) { Tile(to, b => Icons.Glyph("\uE765", 16, b), grab ? "Жду, нажми клавишу или сочетание…" : text, grab ? "Нажми сюда ещё раз, чтобы отменить" : "Нажми сюда, потом клавишу на клавиатуре. Можно вместе с одним или двумя из Ctrl, Shift, Alt, Win", grab, () => { grab = !grab; grabMods.Clear(); Draw(); }); }
    void Caught(string code) {
        if (code == null) return; if (code == "") { Say("Вместе можно не больше трёх клавиш, для большего запиши макрос"); return; } grab = false;
        if (tab == Macros) { if (pickNode != null && pickNode.T != "light") pickNode.Code = code; } else Set[view.Chosen.Hid.ToString()] = code; Changed();
    }
    void ReadBoard() {
        if (link == null) { Say("Подключи клавиатуру кабелем"); return; } Say("Читаю клавиатуру…");
        jobs.Enqueue(() => { var p = new Full(); p.Fix(); ReadAll(link, p); Dispatcher.BeginInvoke(new Action(() => { P.Binds = p.Binds; P.Deep = p.Deep; P.Fn = p.Fn; P.Macros = p.Macros; P.KeyLayer = p.KeyLayer; Changed(); Say("Считано назначений: " + p.Sets().Sum(d => d.Count)); })); });
    }
    /// Всё, что в клавиатуре отличается от обычного, вместе с макросами.
    public static void ReadAll(IMemory m, Full p) {
        var map = new Dictionary<int, int>(); p.KeyLayer = Math.Min(3, (int)m.Ask(0x84)[1]);
        Action<byte[], Func<HKey, byte[]>, Dictionary<string, string>, bool> take = (raw, usual, to, fn) => {
            foreach (var k in Board.All) {
                if (Locked(k, fn) || Memory.Same(raw, k.Slot * 4, usual(k))) continue; var code = Bind.Str(raw.Skip(k.Slot * 4).Take(4).ToArray()); int i = Bind.MacroIndex(code), at;
                if (i >= 0) { if (!map.TryGetValue(i, out at)) { var x = i < Macro.Slots ? Macro.Parse(More.ReadMacro(m, i)) : null; if (x == null) continue; x.Fix(); x.Name = "Из клавиатуры " + (i + 1); at = map[i] = p.Macros.Count; p.Macros.Add(x); } if (Bind.Code(code)[1] <= 2) to[k.Hid.ToString()] = "9," + Bind.Code(code)[1] + "," + at + ",0"; }
                else if (Bind.Valid(code)) to[k.Hid.ToString()] = code;
            }
        };
        for (int i = 0; i < 4; i++) take(Memory.ReadKeys(m, i), Memory.Factory, p.Base(i), false); take(More.ReadFn(m), k => FnFactory.Code(k.Slot), p.Fn, true);
    }
    /// Что программа делает, когда приходит F13–F24.
    void DrawAct(string f) {
        string a; P.Acts.TryGetValue(f, out a); a = a ?? ""; Look.Add(mid, Look.Text("Что сделать по " + f + ", пока программа запущена", 13, Look.Quiet), 0, 7, 0, 4); var w = Look.Add(mid, new WrapPanel());
        foreach (var m in new[] { new[] { "", "Ничего" }, new[] { "next", "Следующий профиль" }, new[] { "play", "Игровой режим" } }) { var v = m[1]; var id = m[0]; Look.Mark(Look.Add(w, Look.Button(v, () => { P.Acts[f] = id; Changed(); }), 0, 0, 4, 4), a == id); }
        Look.Mark(Look.Add(w, Look.Button("Открыть программу…", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Любой файл|*.*" }; if (d.ShowDialog(this) == true) { P.Acts[f] = "run:" + d.FileName; Changed(); } }), 0, 0, 4, 4), a.StartsWith("run:"));
        if (a.StartsWith("run:")) Look.Add(mid, Look.Text(a.Substring(4), 12.5, Look.Quiet)); Field(mid, "Или напечатать текст", a.StartsWith("text:") ? a.Substring(5) : "", v => P.Acts[f] = v == "" ? "" : "text:" + v);
    }
    void Act(int n) {
        string a; if (!P.Acts.TryGetValue("F" + n, out a) || string.IsNullOrEmpty(a)) return;
        if (a == "next") { lock (gate) data.Current = (data.Current + 1) % data.Profiles.Count; Top(); Changed(); } else if (a == "play") { P.Play = !P.Play; Changed(); Say(P.Play ? "Игровой режим включён" : "Игровой режим выключен"); }
        else if (a.StartsWith("text:")) Pc.Type(a.Substring(5)); else if (a.StartsWith("run:")) try { Process.Start(a.Substring(4)); } catch (Exception e) { Say("Не открылось: " + e.Message); }
    }
    // ---- запись макроса
    void StartRec() {
        if (P.Macros.Count >= Macro.Slots) { Say("Больше " + Macro.Slots + " макросов в одном пресете нельзя"); return; } rec = new Macro { Name = "Макрос " + (P.Macros.Count + 1) }; takes.Clear(); recDown.Clear(); recTime.Restart(); grab = false; pickNode = null; MouseRaw(true); Draw();
    }
    void MouseRaw(bool on) { if (Quiet) return; var h = (HwndSource)PresentationSource.FromVisual(this); if (h != null) RegisterRawInputDevices(new[] { new Rid { Page = 1, Usage = 2, Flags = on ? 0x100 : 1, H = on ? h.Handle : IntPtr.Zero } }, 1, Marshal.SizeOf(typeof(Rid))); }
    void Took(char kind, int hid, bool down, int x, int y) { if (takes.Count >= 40000) return; if (kind == 'k' && (down ? !recDown.Add(hid) : !recDown.Remove(hid))) return; takes.Add(new Take { At = (int)recTime.ElapsedMilliseconds, Kind = kind, Hid = hid, Down = down, X = x, Y = y }); }
    /// Убрать из хвоста то, чем запись остановили: щелчок по «Стоп» и дорогу к нему либо Ctrl+Alt.
    public static void Trim(List<Take> t, bool keys) {
        if (keys) { for (int i = 0; i < t.Count; i++) if (t[i].Kind == 'k' && t[i].Down && (t[i].Hid == 224 || t[i].Hid == 226 || t[i].Hid == 228 || t[i].Hid == 230) && !t.Skip(i + 1).Any(x => x.Kind == 'k' && !x.Down && x.Hid == t[i].Hid)) { t.RemoveRange(i, t.Count - i); return; } return; }
        int c = t.FindLastIndex(x => x.Kind == 'k' && x.Hid == 240 && x.Down); if (c >= 0 && !t.Skip(c + 1).Any(x => x.Kind == 'k' && x.Hid != 240)) t.RemoveRange(c, t.Count - c); int e = t.FindLastIndex(x => x.Kind != 'm'); if (e >= 0) t.RemoveRange(e + 1, t.Count - e - 1);
    }
    void StopRec(bool keys) {
        var m = rec; rec = null; MouseRaw(false); Trim(takes, keys); int at = takes.Count > 0 ? takes[takes.Count - 1].At + 20 : 0; var open = new HashSet<int>(); foreach (var x in takes) if (x.Kind == 'k') { if (x.Down) open.Add(x.Hid); else open.Remove(x.Hid); } foreach (int h in open) takes.Add(new Take { At = at, Hid = h });
        m.Nodes = Recorder.Build(takes, data.RecWait); if (m.Nodes.Count > 0 && m.Valid()) { P.Macros.Add(m); macro = P.Macros.Count - 1; mark = null; into = null; } else Say("Ничего не записано"); takes.Clear(); Changed();
    }

    // ---- разные действия одной клавиши
    class Finger { public bool Down, Held; public DispatcherTimer Timer; }
    readonly Dictionary<string, Finger> fingers = new Dictionary<string, Finger>();
    void RunMacro(Full p, int n, string key, int times, int[] origin, bool keep = false) {
        if (n < 0 || n >= p.Macros.Count) return; Player r; var m = p.Macros[n]; if (players.TryGetValue(key, out r) && r.Alive) { if (m.HasEndless()) r.Stop(); return; } players[key] = r = NewPlayer(origin); if (keep) { r.Keep = true; r.Own = () => true; } r.Start(m.Nodes, times < 0 ? m.Repeat : times);
    }
    static int[] KeysOf(Full p, string code) { return p.Sets().SelectMany(d => d.Where(x => x.Value == code).Select(x => int.Parse(x.Key))).Distinct().ToArray(); }
    void FireMulti(Full p, string code, bool down) {
        int i = Bind.MultiIndex(code); if (i >= p.Multi.Count) return; var u = p.Multi[i]; Finger f; if (!fingers.TryGetValue(code, out f)) fingers[code] = f = new Finger(); if (f.Timer != null) f.Timer.Stop(); var who = KeysOf(p, code); Player h;
        if (down) { f.Down = true; f.Held = false; RunMacro(p, u.Press, code + " нажал", -1, who); if (u.Hold >= 0) f.Timer = After(u.HoldMs, () => { if (!f.Down) return; f.Held = true; RunMacro(p, u.Hold, code + " держу", u.Loop ? 0 : -1, who); }); return; }
        f.Down = false; if (u.Loop && players.TryGetValue(code + " держу", out h)) h.Stop(); if (!(u.Split && f.Held)) RunMacro(p, u.Release, code + " отпустил", -1, who);
    }
    void DrawMulti(string id, string now, Action<string> put) {
        int at = now == null ? -1 : Bind.MultiIndex(now); if (at < 0) { Note(mid, "Разные макросы на одну клавишу", 8); Toggle(Look.Add(mid, new WrapPanel()), "Настроить нажатие, зажатие и отпускание", false, () => { int cur = now == null ? -1 : Bind.MacroIndex(now); var x = new Multi { Press = cur }; put(Bind.MultiCode(P.AddMulti(x))); }); return; }
        var u = P.Multi[at]; bool knob = int.Parse(id) > 2000; Note(mid, "Что запускать. Работает, пока запущена Skyfall Studio", 4);
        foreach (var x in new[] { new { S = "Нажал", G = "\uE74B", V = u.Press, A = (Action<int>)(v => u.Press = v) }, new { S = "Держу", G = "\uE916", V = u.Hold, A = (Action<int>)(v => u.Hold = v) }, new { S = "Отпустил", G = "\uE74A", V = u.Release, A = (Action<int>)(v => u.Release = v) } }) {
            if (knob && x.S != "Нажал") continue; var set = x.A; var card = Look.Add(mid, new Border { Background = Look.Tile, BorderBrush = Look.Hot, BorderThickness = new Thickness(5, 0, 0, 0), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 7, 8, 3) }, 0, 0, 0, 6); var w = new WrapPanel(); card.Child = w; Look.Add(w, Icons.Glyph(x.G, 13, Look.Hot), 0, 0, 8, 4); var t = Look.Add(w, Look.Text(x.S, 14, Look.Ink), 0, 0, 8, 4); t.Width = 74;
            for (int i = -1; i < P.Macros.Count; i++) { int n = i; Chip(w, i < 0 ? "ничего" : P.Macros[i].Name, x.V == i, () => { set(n); Changed(); }).Margin = new Thickness(0, 0, 6, 4); }
            if (x.S == "Держу" && u.Hold >= 0) { Look.Add(w, Look.Text("через", 13, Look.Quiet), 6, 0, 7, 4); Num(w, u.HoldMs, 56, 50, 10000, "мс", v => u.HoldMs = v); Chip(w, "Повторять, пока держу", u.Loop, () => { u.Loop = !u.Loop; Changed(); }); } if (x.S == "Отпустил" && u.Release >= 0 && u.Hold >= 0) Chip(w, "Только после короткого нажатия", u.Split, () => { u.Split = !u.Split; Changed(); });
        }
        if (knob) Note(mid, "Крутилку нельзя удержать, поэтому у неё только «Нажал»."); if (P.Macros.Count == 0) Note(mid, "Сначала создай макросы во вкладке «Макросы».");
    }

    // ---- события
    void DrawEvents() {
        Head(left, "Макросы по событиям"); Note(left, "Макрос запускается сам, когда что-то случилось на компьютере. Работает, пока запущена Skyfall Studio, хотя бы у часов."); Note(left, "Макросы берутся из этого пресета. Остановить всё: Ctrl+Alt+Q."); Look.Add(left, Look.Button("Перейти к макросам", () => Go(Macros)), 0, 6);
        Head(mid, "Когда и что запускать"); if (P.Events.Count == 0) Note(mid, "Пока пусто. Выбери событие справа."); if (P.Macros.Count == 0) Note(mid, "В этом пресете ещё нет макросов, запускать нечего. Создай их во вкладке «Макросы».");
        foreach (var x in P.Events) {
            var s = x; var k = Signal.Kind(s.When); var card = Look.Add(mid, new Border { Background = Look.Tile, CornerRadius = new CornerRadius(8), Opacity = s.On ? 1 : .5 }, 0, 0, 0, 8); var d = new DockPanel(); card.Child = d; var strip = new Border { Width = 6, Background = Look.Hot, CornerRadius = new CornerRadius(7, 0, 0, 7) }; DockPanel.SetDock(strip, Dock.Left); d.Children.Add(strip);
            var tail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 7, 6, 0) }; DockPanel.SetDock(tail, Dock.Right); d.Children.Add(tail); foreach (var t in new[] { new { G = s.On ? "\uE7B3" : "\uED1A", S = s.On ? "Включено" : "Выключено", A = (Action)(() => s.On = !s.On) }, new { G = "\uE74D", S = "Удалить. Вернуть: Ctrl+Z", A = (Action)(() => P.Events.Remove(s)) } }) { var act = t.A; var b = Plain(t.G, () => { act(); Changed(); }); ((TextBlock)b.Child).FontFamily = Icons.Font; ((TextBlock)b.Child).Foreground = s.On ? Look.Hot : Look.Quiet; b.ToolTip = t.S; tail.Children.Add(b); }
            var box = new StackPanel { Margin = new Thickness(12, 8, 4, 6) }; d.Children.Add(box); var q = Look.Add(box, new WrapPanel()); Look.Add(q, Icons.Glyph(k[2], 15, Look.Hot), 0, 0, 9); Look.Add(q, Look.Text(k[1], 14.5, Look.Ink), 0, 0, 10);
            if (s.App) { Line(q, s.Text, 150, "Имя программы, например chrome", v => s.Text = v.Trim()); AppPick(q, v => s.Text = v); if (s.Text.Trim() == "") Look.Add(q, Look.Text("укажи программу", 13, Look.Hot)); }
            if (s.When == "time") { Line(q, s.Text, 66, "Часы и минуты, например 21:30", v => { int m; if (Signal.Clock(v, out m)) s.Text = v.Trim(); else Say("Время пиши так: 21:30"); }); string[] days = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" }; for (int i = 0; i < 7; i++) { int n = (i + 1) % 7; Chip(q, days[i], s.Days.Contains(n), () => { s.Days = s.Days.Contains(n) ? s.Days.Where(y => y != n).ToArray() : s.Days.Concat(new[] { n }).ToArray(); Changed(); }).Margin = new Thickness(0, 1, 4, 1); } }
            if (s.When == "every") Num(q, s.Min, 56, 1, 1440, "мин", v => s.Min = v); if (s.When == "idle" || s.When == "back") { Look.Add(q, Look.Text(s.When == "idle" ? "нет дел уже" : "после простоя от", 13, Look.Quiet), 0, 0, 7); Num(q, s.Min, 56, 1, 1440, "мин", v => s.Min = v); }
            var go = Look.Add(box, new WrapPanel(), 0, 7); Look.Add(go, Look.Text("Запустить", 13, Look.Quiet), 0, 0, 9, 4); for (int i = 0; i < P.Macros.Count; i++) { int n = i; Chip(go, P.Macros[i].Name, s.Macro == i, () => { s.Macro = n; Changed(); }).Margin = new Thickness(0, 0, 6, 4); } if (s.Macro >= 0 && s.Macro < P.Macros.Count && P.Macros[s.Macro].Nodes.Any(n => n.T == "light")) Chip(go, "Выбрать клавиши и цвет", false, () => OpenLight(s.Macro)).ToolTip = "Откроет этот макрос: закрась нужные клавиши на схеме"; if (s.Macro < 0 && P.Macros.Count > 0) Look.Add(go, Look.Text("выбери макрос", 13, Look.Hot), 4, 0, 0, 4);
            if (s.Macro >= 0 && s.Macro < P.Macros.Count && P.Macros[s.Macro].Nodes.Count == 0) Note(box, "Макрос «" + P.Macros[s.Macro].Name + "» пустой: добавь в него блоки, иначе ничего не произойдёт."); if (s.Macro >= 0 && s.Macro < P.Macros.Count && P.Macros[s.Macro].NoKeys()) Note(box, "В макросе не выбрано, какие клавиши красить: у события нет «клавиши макроса». Открой макрос, нажми в блоке «Цвет клавиш» на «клавиша макроса» и выбери их на схеме."); if (s.While) Note(box, "Цвет клавиш из макроса горит всё это время и гаснет сам.");
            string end; if (Signal.Ends.TryGetValue(s.When, out end)) { var till = Look.Add(box, new WrapPanel()); Check(till, "Остановить макрос, когда " + end, s.Until, null, () => { s.Until = !s.Until; Changed(); }); }
            var test = Look.Add(box, new WrapPanel()); if (s.Macro >= 0 && s.Macro < P.Macros.Count) Chip(test, "Проверить сейчас", false, () => { string key = EventKey(P, s); Player r; EventMacro(P, s, !(players.TryGetValue(key, out r) && r.Alive)); }).ToolTip = "Запустить макрос так, как это сделает событие. Ещё раз: остановить";
            if (s.When != "preset") { var only = Look.Add(box, new WrapPanel()); Check(only, "Только пока выбран этот пресет", s.Here, null, () => { s.Here = !s.Here; Changed(); }); }
        }
        Head(side, "Готовый пример"); Toggle(Look.Add(side, new WrapPanel()), "Подсветить мои клавиши в игре", false, () => { if (AddGame()) Say("Теперь выбери игру, потом клавиши и цвет"); });
        Head(side, "Добавить событие", 14); string group = null; WrapPanel w = null; foreach (var x in Signal.Kinds) { var k = x; if (k[3] != group) { group = k[3]; Note(side, group, 6); w = Look.Add(side, new WrapPanel()); } var b = Tile(w, i => Icons.Glyph(k[2], 14, Look.Hot), k[1], null, false, () => { var s = Signal.Make(k[0]); if (P.Macros.Count == 1) s.Macro = 0; P.Events.Add(s); Changed(); }); b.Tag = b.BorderBrush = Look.Line; }
    }
    bool AddGame() {
        if (P.Macros.Count >= Macro.Slots) { Say("Больше " + Macro.Slots + " макросов в одном пресете нельзя"); return false; } var n = Node.Make("light"); n.Keys = new List<int> { 26, 4, 22, 7 }; var m = new Macro { Name = "Клавиши для игры", Nodes = new List<Node> { n } };
        P.Macros.Add(m); var s = Signal.Make("whilefront"); s.Macro = P.Macros.Count - 1; P.Events.Add(s); Changed(); return true;
    }
    /// Открыть макрос события сразу на выборе клавиш и цвета.
    void OpenLight(int at) { Go(Macros); macro = at; into = null; grab = false; mark = pickNode = P.Macros[at].Nodes.FirstOrDefault(n => n.T == "light"); Draw(); }
    /// Имя программы: из списка открытых окон или из того окна, куда перейдут.
    void AppPick(Panel q, Action<string> set) {
        Border b = null; b = Chip(q, "Выбрать из открытых", false, () => {
            var menu = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, Background = Look.Tile, Foreground = Look.Ink, BorderBrush = Look.Line, MaxHeight = 420 }; foreach (var x in Windows()) { string name = x.Key; var i = new MenuItem { Header = new TextBlock { Text = name + "   " + x.Value, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Look.Ink }, Background = Look.Tile }; i.Click += (o, e) => { set(name); Changed(); }; menu.Items.Add(i); }
            if (menu.Items.Count == 0) Say("Открытых окон не нашёл"); else menu.IsOpen = true;
        });
        Chip(q, "Взять через 3 с", false, () => { Say("Перейди в нужную программу…"); After(3000, () => { string f = Front(); set(f); Changed(); Say("Записал: " + f); }); });
    }
    static SortedDictionary<string, string> Windows() { var d = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase); string me = Process.GetCurrentProcess().ProcessName; foreach (var p in Process.GetProcesses()) using (p) try { if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle != "" && p.ProcessName != me) d[p.ProcessName] = p.MainWindowTitle; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } return d; }
    /// Раз в секунду смотрит на компьютер и запускает макросы.
    void Watch() {
        Signal.State was = null;
        while (!stop) {
            try {
                List<Full> all; string cur; lock (gate) { cur = P.Id; all = data.Profiles.ToList(); } var u = link as UsbKeyboard; bool cable = link != null && (u == null || !u.Air);
                var now = Signal.Look(was, all.Any(p => p.Events.ToArray().Any(s => s.On && (s.When == "open" || s.When == "close" || s.When == "whileopen"))), Front(), cur, cable, Pc.Idle(), DateTime.Now);
                foreach (var x in all) foreach (var y in x.Events.ToArray()) {
                    var p = x; var s = y; bool go = s.Fired(was, now, p.Id) && !(s.Here && p.Id != now.Preset), over = s.Over(was, now, p.Id); if (!go && !over) continue;
                    Dispatcher.BeginInvoke(new Action(() => { if (rec == null) EventMacro(p, s, go); }));
                }
                var act = all.SelectMany(p => p.Events.ToArray().Where(s => s.Active(now, p.Id)).Select(s => new KeyValuePair<Full, Signal>(p, s))).ToList(); Dispatcher.BeginInvoke(new Action(() => Hold(act)));
                was = now;
            } catch (InvalidOperationException) { }                                            // список событий меняли в эту же секунду: посмотрим в следующую
            for (int i = 0; i < 10 && !stop; i++) Thread.Sleep(100);
        }
    }
    readonly Dictionary<Signal, string[]> going = new Dictionary<Signal, string[]>();                  // событие «пока»: ключ исполнителя и каким был макрос
    static string EventKey(Full p, Signal s) { return "событие " + p.Id + " " + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(s); }
    void StopEvent(string key) { Player r; if (players.TryGetValue(key, out r) && r.Alive) { r.Stop(); r.Join(500); } }
    /// События «пока»: что стало правдой, запускаем, что перестало, было удалено или выключено, останавливаем. Поправили цвета на ходу: показываем новые.
    void Hold(List<KeyValuePair<Full, Signal>> act) {
        if (rec != null || stop) return; act = act.Where(x => x.Value.Macro < x.Key.Macros.Count && x.Key.Macros[x.Value.Macro].Nodes.Count > 0).ToList();
        foreach (var s in going.Keys.Where(s => !act.Any(x => x.Value == s)).ToList()) { StopEvent(going[s][0]); going.Remove(s); }
        foreach (var x in act) { var m = x.Key.Macros[x.Value.Macro]; string key = EventKey(x.Key, x.Value), sign = x.Value.Macro + (m.Calm() ? " " + m.Repeat + Js().Serialize(m.Nodes) : ""); string[] old; if (going.TryGetValue(x.Value, out old)) { if (old[1] == sign) continue; StopEvent(key); } going[x.Value] = new[] { key, sign }; EventMacro(x.Key, x.Value, true); }
    }
    /// Макрос от события. Если он ещё идёт, второй раз не запускаем и не останавливаем. go false: повод закончился.
    void EventMacro(Full p, Signal s, bool go) {
        string key = EventKey(p, s); Player r; bool on = players.TryGetValue(key, out r) && r.Alive; if (!go) { if (on) r.Stop(); return; }
        if (on || s.Macro < 0 || s.Macro >= p.Macros.Count) return; RunMacro(p, s.Macro, key, -1, new int[0], s.While || s.Until); Say("Событие «" + Signal.Kind(s.When)[1].ToLower() + "»: запущен макрос «" + p.Macros[s.Macro].Name + "»");
    }

    // ---- запуск
    readonly Dictionary<string, Player> players = new Dictionary<string, Player>();
    readonly bool[] downs = new bool[256]; readonly Dictionary<int, List<int>> reals = new Dictionary<int, List<int>>();      // какие клавиши нажаты сейчас, с учётом назначений
    static bool Running(string name) { var l = Process.GetProcessesByName(name); foreach (var p in l) p.Dispose(); return l.Length > 0; }
    Player NewPlayer(int[] origin = null) { var from = origin ?? new int[0]; return new Player { Origin = from, Own = () => from.Any(h => h < 256 && downs[h]), Down = h => h < 256 && downs[h], Open = Running, Picture = MacroPicture, Dir = dir, Front = Front, Light = engine.Paint, Dim = engine.Unpaint, Fail = s => Say("Макрос остановился: " + s), Preset = s => Dispatcher.BeginInvoke(new Action(() => { int i = s == "" ? (data.Current + 1) % data.Profiles.Count : data.Profiles.FindIndex(p => p.Name == s); if (i >= 0 && rec == null) Switch(i); })) }; }
    /// Клавиша с макросом программы: down нажали, иначе отпустили.
    void Fire(Full p, string code, bool down) {
        var c = Bind.Code(code); if (c == null || c[2] >= p.Macros.Count) return; var m = p.Macros[c[2]]; Player r; bool on = players.TryGetValue(code, out r) && r.Alive;
        if (!down) { if (c[1] == 2 && on) r.Stop(); return; } if (on) { if (c[1] == 1 || m.HasEndless()) r.Stop(); return; } players[code] = r = NewPlayer(KeysOf(p, code)); r.Start(m.Nodes, c[1] == 0 ? m.Repeat : 0);
    }
    void HaltAll() { bool any = players.Values.Any(p => p.Alive); foreach (var p in players.Values) p.Stop(); engine.Unpaint(null); if (any) Say("Макросы остановлены"); }
    static DispatcherTimer After(int ms, Action go) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (o, e) => { t.Stop(); go(); }; t.Start(); return t; }

    // ---- редактор
    static List<Node> Home(List<Node> l, Node n) { if (l.Contains(n)) return l; foreach (var b in l) { var x = Home(b.Body, n); if (x != null) return x; } return null; }
    void Put(Node n) { var all = P.Macros[macro].Nodes; if (into != null) into.Add(n); else { var l = mark == null ? null : Home(all, mark); if (l != null) l.Insert(l.IndexOf(mark) + 1, n); else all.Add(n); mark = n; } }
    static Border Check(Panel to, string s, bool on, string tip, Action go) { var b = Plain("", go); var q = new StackPanel { Orientation = Orientation.Horizontal }; b.Child = q; q.Children.Add(Icons.Glyph(on ? "\uE73D" : "\uE739", 17, on ? Look.Hot : Look.Quiet)); Look.Add(q, Look.Text(s, 13.5, on ? Look.Ink : Look.Quiet), 9); b.ToolTip = tip; to.Children.Add(b); return b; }
    static Border Glyph(string g, double w, string tip, Action go) { var b = Small(g, w, tip, go); ((TextBlock)b.Child).FontFamily = Icons.Font; return b; }
    void CheckPick() { macro = Math.Max(0, Math.Min(P.Macros.Count - 1, macro)); if (P.Macros.Count == 0 || rec != null || pickNode != null && Home(P.Macros[macro].Nodes, pickNode) == null) pickNode = null; }
    void DrawMacros() {
        var go = Look.Add(left, Look.Button(rec == null ? "●   Записать новый" : "■   Стоп", () => { if (rec == null) StartRec(); else StopRec(false); }), 0, 2, 0, 6); Look.Fill(go, true); go.Padding = new Thickness(14, 11, 14, 11); ((TextBlock)go.Child).TextAlignment = TextAlignment.Center;
        Check(left, "Записывать движение мыши", data.RecMove, "Путь курсора запишется векторами, как двигалась сама мышь", () => { data.RecMove = !data.RecMove; Changed(); }); Check(left, "Записывать кнопки и колесо мыши", data.RecClick, null, () => { data.RecClick = !data.RecClick; Changed(); }); Check(left, "Записывать паузы", data.RecWait, "Выключи, и между нажатиями будет ровно по 20 мс", () => { data.RecWait = !data.RecWait; Changed(); });
        if (rec == null) Look.Add(left, Look.Button("+   Собрать вручную", () => { if (P.Macros.Count >= Macro.Slots) { Say("Больше " + Macro.Slots + " макросов в одном пресете нельзя"); return; } var x = new Macro { Name = "Макрос " + (P.Macros.Count + 1), Nodes = new List<Node>() }; P.Macros.Add(x); macro = P.Macros.Count - 1; mark = null; into = null; pickNode = null; Changed(); }), 0, 8, 0, 12);
        for (int i = 0; i < P.Macros.Count && rec == null; i++) { int n = i; var row = Look.Add(left, new DockPanel(), 0, 0, 0, 6); row.Children.Add(Glyph("\uE74D", 34, "Удалить макрос. Вернуть: Ctrl+Z", () => { DropMacro(n); mark = null; into = null; Changed(); })); var b = Look.Button((i + 1) + ".  " + P.Macros[i].Name, () => { macro = n; grab = false; mark = null; into = null; pickNode = null; Draw(); }); Look.Mark(b, i == macro); row.Children.Add(b); }
        Note(left, "Остановить все макросы и запись: Ctrl+Alt+Q.", 8); Note(left, "Осторожно: в играх с античитом, например в R6, за макросы могут забанить.");
        if (rec != null) { Head(mid, "Идёт запись"); recInfo = Look.Add(mid, Look.Text("", 15, Look.Hot), 0, 0, 0, 10); Note(mid, "Записываю во всех окнах, так что можно перейти в другую программу. Пароли сейчас не набирай: они попадут в макрос."); Note(mid, "Остановить: «Стоп» или Ctrl+Alt+Q."); Head(side, "Что пишется"); Note(side, "Клавиши" + (data.RecClick ? ", кнопки и колесо мыши" : "") + (data.RecMove ? ", движение мыши" : "") + (data.RecWait ? ", паузы" : "")); return; }
        if (P.Macros.Count == 0) { Head(mid, "Макросов пока нет"); Note(mid, "Запиши новый или собери вручную из блоков. Потом во вкладке «Клавиши» повесь его на любую клавишу или на крутилку."); return; }

        var m = P.Macros[macro]; var line = Look.Add(mid, new DockPanel(), 0, 0, 0, 8); var rep = Box(m.Repeat.ToString()); rep.Width = 70; rep.ToolTip = "От 1 до 1000"; Commit(rep, rep.Text, v => { int n; if (int.TryParse(v, out n)) m.Repeat = Math.Max(1, Math.Min(1000, n)); }); DockPanel.SetDock(rep, Dock.Right); line.Children.Add(rep); var rt = Look.Text("Повторить раз", 13, Look.Quiet); rt.Margin = new Thickness(14, 0, 8, 0); DockPanel.SetDock(rt, Dock.Right); line.Children.Add(rt); var name = Box(m.Name); name.FontSize = 15; name.ToolTip = "Название макроса"; Commit(name, m.Name, v => { if (v.Trim() != "") m.Name = v.Trim(); }); line.Children.Add(name);
        string why = m.Sync(); var where = Look.Add(mid, new WrapPanel(), 0, 0, 0, 4); Look.Add(where, Icons.Glyph(why == null ? "\uE765" : "\uE7F4", 15, why == null ? Look.B("#58c26a") : Look.B("#ff8a3d")), 0, 0, 8, 4); Look.Add(where, Look.Text(why == null ? "Живёт в клавиатуре, работает и без программы" : m.Nodes.Count == 0 ? "Пустой: добавь блоки справа" : "Нужна запущенная программа: " + why, 13, Look.Quiet), 0, 0, 0, 4);
        var used = new List<string>(); var sets = P.Sets().ToList(); for (int i = 0; i < sets.Count; i++) foreach (var x in sets[i]) if (Bind.MacroIndex(x.Value) == macro) used.Add((i == 4 ? "Fn + " : i > 0 ? "слой " + (i + 1) + ": " : "") + KeyName(x.Key));
        var o = Look.Add(mid, new WrapPanel(), 0, 0, 0, 6); Tile(o, b => Icons.Glyph("\uE768", 13, b), "Попробовать", "Запустится через 2 секунды, успей перейти в нужное окно. Клавиша макроса считается нажатой 3 секунды. Остановить: Ctrl+Alt+Q", false, () => { Say("Запускаю через 2 секунды…"); After(2000, () => { Player r; if (players.TryGetValue("проба", out r)) r.Stop(); players["проба"] = r = NewPlayer(); var until = DateTime.Now.AddSeconds(3); r.Own = () => DateTime.Now < until; r.Start(m.Nodes, m.Repeat); }); }); Tile(o, b => Icons.Glyph("\uE71A", 13, b), "Стоп", "Остановить все макросы", false, HaltAll);
        Toggle(o, used.Count == 0 ? "Назначить на клавишу" : "Стоит на: " + string.Join(", ", used.ToArray()), false, () => { cat = 6; Go(Keys); }).ToolTip = "Открыть вкладку «Клавиши»";
        var rows = new List<FrameworkElement>(); var spots = new List<Spot>(); var canvas = Look.Add(mid, new StackPanel(), 0, 4); Rows(canvas, m.Nodes, new List<string>(), rows, spots); if (m.Nodes.Count > 0) Zone(canvas, m.Nodes, new List<string>(), "+  в конец", rows, spots);
        Drag.Order(rows, (a, b) => { var A = spots[a]; var B = spots[b]; if (B.Home == A.N.Body || Home(A.N.Body, B.N ?? A.N) != null || Inside(A.N, B.Home)) { Say("Блок нельзя вложить в самого себя"); Draw(); return; } A.Home.Remove(A.N); B.Home.Insert(B.N == null ? B.Home.Count : B.Home.IndexOf(B.N) + (b > a ? 1 : 0), A.N); mark = A.N; into = null; Changed(); }, i => spots[i].N != null);
        if (pickNode != null) DrawPicker(); else DrawPalette();
    }
    class Spot { public List<Node> Home; public Node N; }
    static bool Inside(Node n, List<Node> l) { return n.Body == l || n.Body.Any(b => Inside(b, l)); }
    static DockPanel Bars(Panel to, List<string> bars) { var row = Look.Add(to, new DockPanel { Background = Brushes.Transparent }, 0, 0, 0, 5); foreach (var c in bars) { var b = new Border { Width = 5, CornerRadius = new CornerRadius(3), Background = Look.B(c), Opacity = .55, Margin = new Thickness(5, -5, 12, 0) }; DockPanel.SetDock(b, Dock.Left); row.Children.Add(b); } return row; }
    void Zone(Panel to, List<Node> home, List<string> bars, string text, List<FrameworkElement> rows, List<Spot> spots) {
        var row = Bars(to, bars); var here = into == home; var z = new Border { BorderBrush = here ? Look.Hot : Look.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 5, 12, 6), Background = here ? Look.Soft : Brushes.Transparent, Cursor = Cursors.Hand, Child = Look.Text(here ? "сюда встанут новые блоки" : text, 12.5, here ? Look.Hot : Look.Quiet) }; z.MouseLeftButtonUp += (o, e) => { into = here ? null : home; mark = null; Draw(); }; row.Children.Add(z); rows.Add(row); spots.Add(new Spot { Home = home });
    }
    void Rows(Panel to, List<Node> l, List<string> bars, List<FrameworkElement> rows, List<Spot> spots) {
        foreach (var x in l) {
            var n = x; var k = Node.Kind(n.T); var row = Bars(to, bars); rows.Add(row); spots.Add(new Spot { Home = l, N = n }); var card = new Border { Background = Look.Tile, BorderBrush = n == mark ? Look.Hot : Look.Tile, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Cursor = Cursors.SizeAll, Opacity = n.Off ? .45 : 1 }; row.Children.Add(card); var d = new DockPanel(); card.Child = d; card.MouseLeftButtonUp += (o, e) => { mark = n; into = null; if (pickNode != n) pickNode = null; Draw(); };
            var strip = new Border { Width = 6, Background = Look.B(k[3]), CornerRadius = new CornerRadius(7, 0, 0, 7) }; DockPanel.SetDock(strip, Dock.Left); d.Children.Add(strip); var tail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 6, 4) }; DockPanel.SetDock(tail, Dock.Right); d.Children.Add(tail);
            foreach (var t in new[] { new { G = n.Off ? "\uED1A" : "\uE7B3", S = n.Off ? "Блок выключен" : "Блок включён", A = (Action)(() => n.Off = !n.Off) }, new { G = "\uE8C8", S = "Сделать копию", A = (Action)(() => { var c = n.Copy(); l.Insert(l.IndexOf(n) + 1, c); mark = c; into = null; }) }, new { G = "\uE74D", S = "Убрать блок. Вернуть: Ctrl+Z", A = (Action)(() => { l.Remove(n); if (mark == n) mark = null; if (into != null && Inside(n, into)) into = null; }) } }) { var act = t.A; var b = Plain(t.G, () => { act(); Changed(); }); ((TextBlock)b.Child).FontFamily = Icons.Font; ((TextBlock)b.Child).Foreground = Look.Quiet; b.ToolTip = t.S; tail.Children.Add(b); }
            var q = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 5, 4, 5) }; d.Children.Add(q); Look.Add(q, Icons.Glyph(k[2], 15, Look.B(k[3])), 0, 0, 9); Look.Add(q, Look.Text(k[1], 14, Look.Ink), 0, 0, 10); Fields(q, n);
            if (n.Box) { var deep = bars.Concat(new[] { k[3] }).ToList(); Rows(to, n.Body, deep, rows, spots); Zone(to, n.Body, deep, "+  внутрь", rows, spots); }
        }
    }
    void Num(Panel q, int v, double w, int lo, int hi, string after, Action<int> set) { var t = Look.Add(q, Box(v.ToString()), 0, 1, 7, 1); t.Width = w; t.Padding = new Thickness(6, 3, 6, 3); Commit(t, t.Text, s => { int n; if (int.TryParse(s.Trim(), out n)) set(Math.Max(lo, Math.Min(hi, n))); }); if (after != null) Look.Add(q, Look.Text(after, 13, Look.Quiet), 0, 0, 10); }
    void Line(Panel q, string v, double w, string tip, Action<string> set) { var t = Look.Add(q, Box(v), 0, 1, 7, 1); t.Width = w; t.Padding = new Thickness(7, 3, 7, 3); t.ToolTip = tip; Commit(t, v, set); }
    static Border Chip(Panel q, string s, bool on, Action go) { var b = Look.Add(q, Look.Button(s, go), 0, 1, 7, 1); b.Padding = new Thickness(10, 4, 10, 5); b.Background = Look.Back; b.Tag = b.BorderBrush = on ? Look.Hot : Look.Line; ((TextBlock)b.Child).Foreground = on ? Look.Hot : Look.Ink; return b; }
    void Fields(Panel q, Node n) {
        switch (n.T) {
            case "key": case "down": case "up": Chip(q, Bind.Name(n.Code), pickNode == n, () => { pickNode = pickNode == n ? null : n; mark = n; into = null; grab = false; Draw(); }).ToolTip = "Выбрать другую клавишу"; if (n.T == "key") { Look.Add(q, Look.Text("держать", 13, Look.Quiet), 3, 0, 7); Num(q, n.Ms, 58, 1, 600000, "мс", v => n.Ms = v); } break;
            case "wait": Num(q, n.Ms, 66, 0, 600000, "мс", v => n.Ms = v); Look.Add(q, Look.Text("и ещё случайно до", 13, Look.Quiet), 0, 0, 7); Num(q, n.Rnd, 58, 0, 600000, "мс", v => n.Rnd = v); break;
            case "wheel": Num(q, n.N, 52, -1000, 1000, "щелчков, с минусом вниз", v => n.N = v); break;
            case "path": Look.Add(q, Trail(n), 0, 0, 10); int ms = 0, dx = 0, dy = 0; for (int i = 0; i + 2 < n.Path.Count; i += 3) { dx += n.Path[i]; dy += n.Path[i + 1]; ms += n.Path[i + 2]; } if (n.Path.Count == 0) Look.Add(q, Look.Text("пусто, запиши его с галочкой «Записывать движение мыши»", 13, Look.Quiet)); else { Look.Add(q, Look.Text((ms / 1000.0).ToString("0.0") + " с, сдвиг " + dx + " ; " + dy + ", скорость", 13, Look.Quiet), 0, 0, 7); Num(q, n.Ms, 52, 5, 2000, "%", v => n.Ms = v); } break;
            case "goto": Look.Add(q, Look.Text("X", 13, Look.Quiet), 0, 0, 6); Num(q, n.X, 58, -20000, 20000, null, v => n.X = v); Look.Add(q, Look.Text("Y", 13, Look.Quiet), 0, 0, 6); Num(q, n.Y, 58, -20000, 20000, null, v => n.Y = v); Chip(q, "Взять через 3 с", false, () => { Say("Наведи курсор на нужное место…"); After(3000, () => { Send.Pt p; Send.GetCursorPos(out p); n.X = p.X; n.Y = p.Y; Changed(); Say("Точка записана"); }); }); break;
            case "text": var tb = Look.Add(q, Box(n.Text), 0, 1, 7, 1); tb.Width = 300; tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.MaxHeight = 120; tb.ToolTip = "Что напечатать. Enter начинает новую строку, и макрос тоже нажмёт Enter"; Commit(tb, n.Text, v => n.Text = v); break;
            case "light": var ls = new Border { Width = 30, Height = 22, CornerRadius = new CornerRadius(4), Background = Look.B(n.Text), BorderBrush = Look.Line, BorderThickness = new Thickness(1) }; Look.Add(q, ls, 0, 0, 8); Chip(q, Whose(n), pickNode == n, () => { pickNode = pickNode == n ? null : n; mark = n; into = null; Draw(); }).ToolTip = "Выбрать клавиши и цвет"; string[] till = { "до конца макроса", "на время", "пока не верну", "пока нажата" }, tips = { "В событиях «Пока программа…» горит, пока это правда", "Погаснет само через столько миллисекунд", "Погасит блок «Вернуть обычный цвет»", "Горит, пока держишь клавишу, на которой стоит макрос" }; for (int i = 0; i < 4; i++) { int v = i; Chip(q, till[i], n.N == i, () => { n.N = v; Changed(); }).ToolTip = tips[i]; } if (n.N == 1) Num(q, n.Ms, 62, 20, 600000, "мс", v => n.Ms = v); break;
            case "unlight": Chip(q, Whose(n), false, () => { if (n.Keys.Count == 0) n.Keys.Add(0); else n.Keys.Clear(); Changed(); }).ToolTip = "Нажимай, чтобы переключить: вся клавиатура или клавиша макроса"; break;
            case "loop": if (!n.Endless) Num(q, n.N, 62, 1, 100000, "раз", v => n.N = v); Chip(q, "Без конца", n.Endless, () => { n.Endless = !n.Endless; Changed(); }).ToolTip = "Крутится, пока не нажмёшь клавишу макроса ещё раз или Ctrl+Alt+Q"; break;
            case "while": string[] on = { "own", "нажата клавиша макроса", "key", "нажата другая", "open", "программа открыта", "front", "я в программе" }; for (int i = 0; i < 8; i += 2) { string v = on[i]; Chip(q, on[i + 1], n.Arg == v, () => { n.Arg = v; if (v == "key" && !Bind.IsKey(n.Code)) n.Code = "0,0,4,0"; if (pickNode == n) pickNode = null; Changed(); }); }
                if (n.Arg == "key") Chip(q, Bind.Name(n.Code), pickNode == n, () => { pickNode = pickNode == n ? null : n; mark = n; into = null; grab = false; Draw(); }).ToolTip = "Какая клавиша"; if (n.Arg == "open" || n.Arg == "front") { Line(q, n.Text, 150, "Имя программы, например chrome", v => n.Text = v.Trim()); AppPick(q, v => n.Text = v); } break;
            case "ifwin": Line(q, n.Text, 150, "Имя программы, например chrome", v => n.Text = v.Trim()); AppPick(q, v => n.Text = v); break;
            case "picture": Line(q, n.Text, 190, "Картинка или GIF для экранчика Skyfall 80 MAG ULTIMA", v => n.Text = v); Chip(q, "Обзор…", false, () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp;*.gif" }; if (d.ShowDialog(this) == true) { n.Text = d.FileName; Changed(); } }); if (Path.IsPathRooted(n.Text.Trim()) && File.Exists(n.Text.Trim())) Chip(q, "Скопировать к себе", false, () => { try { n.Text = Keep(dir, n.Text.Trim()); Changed(); Say("Картинка лежит рядом с программой"); } catch (IOException e) { Say("Не скопировалось: " + e.Message); } }).ToolTip = "Чтобы макрос работал и на другом ПК";
                Chip(q, "место " + n.N, false, () => { n.N = n.N % Tft.Places + 1; Changed(); }).ToolTip = "Куда записать, от 1 до 5. У GIF место своё, номер не важен.\nТолько MAG ULTIMA по кабелю. Картинка идёт несколько секунд, GIF несколько минут."; break;
            case "preset": Chip(q, n.Text == "" ? "следующий" : n.Text, false, () => { var names = new[] { "" }.Concat(data.Profiles.Select(p => p.Name)).ToList(); n.Text = names[(names.IndexOf(n.Text) + 1) % names.Count]; Changed(); }).ToolTip = "Нажимай, чтобы перебрать пресеты"; break;
            case "cmd": Line(q, n.Text, 300, "Как в консоли, например: ipconfig /flushdns", v => n.Text = v); Chip(q, "Показать окно", n.Show, () => { n.Show = !n.Show; Changed(); }); Chip(q, "Ждать конца", n.Hold, () => { n.Hold = !n.Hold; Changed(); }).ToolTip = "Следующий блок начнётся, когда команда закончится"; break;
            case "run":
                Line(q, n.Text, 230, "Программа, батник, файл, папка или ссылка. Например: calc", v => n.Text = v); Chip(q, "Обзор…", false, () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Программы и батники|*.exe;*.bat;*.cmd;*.lnk;*.ps1|Любой файл|*.*" }; if (d.ShowDialog(this) == true) { n.Text = d.FileName; Changed(); } }); Look.Add(q, Look.Text("параметры", 13, Look.Quiet), 0, 0, 7); Line(q, n.Arg, 110, "С чем запустить, можно пусто", v => n.Arg = v); Chip(q, "Ждать конца", n.Hold, () => { n.Hold = !n.Hold; Changed(); });
                if (Path.IsPathRooted(n.Text.Trim()) && File.Exists(n.Text.Trim())) Chip(q, "Скопировать к себе", false, () => { try { n.Text = Keep(dir, n.Text.Trim()); Changed(); Say("Файл лежит рядом с программой, в папке «файлы макросов»"); } catch (IOException e) { Say("Не скопировалось: " + e.Message); } catch (UnauthorizedAccessException) { Say("Нет прав на запись рядом с программой"); } }).ToolTip = "Макрос будет запускать копию рядом с программой, и она переедет вместе с ней"; break;
        }
    }
    /// Копия файла рядом с программой. Возвращает путь от её папки; одноимённый другой файл не затирает.
    public static string Keep(string dir, string file) { string sub = "файлы макросов", name = Path.GetFileName(file); Directory.CreateDirectory(Path.Combine(dir, sub)); for (int i = 2; File.Exists(Path.Combine(dir, sub, name)) && !File.ReadAllBytes(Path.Combine(dir, sub, name)).SequenceEqual(File.ReadAllBytes(file)); i++) name = Path.GetFileNameWithoutExtension(file) + " " + i + Path.GetExtension(file); if (!File.Exists(Path.Combine(dir, sub, name))) File.Copy(file, Path.Combine(dir, sub, name)); return Path.Combine(sub, name); }
    /// Маленький рисунок пути мыши.
    static FrameworkElement Trail(Node n) {
        double x = 0, y = 0, x0 = 0, y0 = 0, x1 = 0, y1 = 0; var p = new List<Point> { new Point() }; for (int i = 0; i + 2 < n.Path.Count; i += 3) { x += n.Path[i]; y += n.Path[i + 1]; x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); p.Add(new Point(x, y)); }
        double k = Math.Min(66 / Math.Max(1, x1 - x0), 30 / Math.Max(1, y1 - y0)); var l = new System.Windows.Shapes.Polyline { Stroke = Look.B("#58c26a"), StrokeThickness = 1.6, Points = new PointCollection(p.Select(q => new Point(4 + (q.X - x0) * k, 4 + (q.Y - y0) * k))) }; return new Border { Width = 74, Height = 38, Background = Look.Back, CornerRadius = new CornerRadius(5), Child = l, ClipToBounds = true };
    }
    void DrawPalette() {
        Head(side, "Добавить блок"); Note(side, into != null ? "Встанет в отмеченное место." : mark != null ? "Встанет после выбранного блока." : "Встанет в конец. Блоки можно перетаскивать."); string group = null; WrapPanel w = null;
        foreach (var x in Node.Kinds) { var k = x; if (k[4] != group) { group = k[4]; Note(side, group, 6); w = Look.Add(side, new WrapPanel()); } var b = Tile(w, i => Icons.Glyph(k[2], 14, Look.B(k[3])), k[1], null, false, () => { var n = Node.Make(k[0]); Put(n); if (n.T == "key" || n.T == "down" || n.T == "up" || n.T == "light") { pickNode = n; } Changed(); }); b.Tag = b.BorderBrush = Look.Line; }
        Note(side, "Готовые примеры", 10); w = Look.Add(side, new WrapPanel()); Toggle(w, "Калькулятор", false, () => { Put(new Node { T = "run", Text = "calc" }); Changed(); }); Toggle(w, "Быстрые щелчки", false, () => { var n = Node.Make("loop"); n.Endless = true; n.Body.Add(new Node { T = "key", Code = "1,0,240,0", Ms = 20 }); n.Body.Add(new Node { T = "wait", Ms = 60 }); Put(n); Changed(); }); Toggle(w, "Мой IP в консоли", false, () => { Put(new Node { T = "cmd", Text = "ipconfig", Show = true }); Changed(); });
    }
    static string Whose(Node n) { return n.Keys.Count == 0 ? "вся клавиатура" : n.Keys.Count == 1 ? n.Keys[0] == 0 ? "клавиша макроса" : Bind.KeyName(n.Keys[0]) : "клавиш: " + n.Keys.Count; }
    void DrawLightPick() {
        var n = pickNode; var top = Look.Add(side, new DockPanel(), 0, 0, 0, 8); var ok = Look.Button("Готово", () => { pickNode = null; Draw(); }); Look.Fill(ok, true); DockPanel.SetDock(ok, Dock.Right); top.Children.Add(ok); top.Children.Add(new TextBlock { Text = "Цвет клавиш", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Look.Ink, VerticalAlignment = VerticalAlignment.Center });
        var w = Look.Add(side, new WrapPanel()); Toggle(w, "Клавиша макроса", n.Keys.Count == 1 && n.Keys[0] == 0, () => { n.Keys = new List<int> { 0 }; Changed(); }).ToolTip = "Та, на которую повешен макрос"; Toggle(w, "Вся клавиатура", n.Keys.Count == 0, () => { n.Keys.Clear(); Changed(); }); Note(side, "Или води мышкой по схеме, чтобы выбрать клавиши. Правая кнопка убирает.");
        var swat = Look.Add(side, new Border { Height = 26, CornerRadius = new CornerRadius(6), Background = Look.B(n.Text), BorderBrush = Look.Line, BorderThickness = new Thickness(1) }, 0, 4, 0, 6); var p = Look.Add(side, new Palette { Height = 92, Cursor = Cursors.Cross }, 0, 0, 0, 8); p.Pick += c => { n.Text = c.Hex(); swat.Background = Look.B(n.Text); }; p.Done += Changed;
        var row = Look.Add(side, new WrapPanel()); foreach (var c in new[] { "#ffffff", "#ff0000", "#ff8000", "#ffff00", "#00ff00", "#00ffff", "#0000ff", "#ff00ff", "#000000" }.Concat(data.Swatches)) { var h = c; var b = Look.Add(row, new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(5), Background = Look.B(c), BorderBrush = Look.Line, BorderThickness = new Thickness(1), Cursor = Cursors.Hand }, 0, 0, 6, 6); b.MouseLeftButtonUp += (o, e) => { n.Text = h; Changed(); }; }
    }
    void DrawPicker() {
        if (pickNode.T == "light") { DrawLightPick(); return; }
        var n = pickNode; var top = Look.Add(side, new DockPanel(), 0, 0, 0, 6); var ok = Look.Button("Готово", () => { pickNode = null; grab = false; Draw(); }); Look.Fill(ok, true); DockPanel.SetDock(ok, Dock.Right); top.Children.Add(ok); top.Children.Add(new TextBlock { Text = Node.Kind(n.T)[1] + ": " + Bind.Name(n.Code), FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Look.Ink, VerticalAlignment = VerticalAlignment.Center });
        CatchButton(Look.Add(side, new WrapPanel()), "Нажать нужную клавишу"); int most = n.T == "while" ? 3 : 5; pickCat = Pills(side, Math.Min(pickCat, most - 1), most); KeyTiles(side, pickCat, n.Code, null, code => { if (code == null) { Say("Вместе можно не больше трёх клавиш"); return; } n.Code = code; grab = false; Changed(); });
    }
    int Pills(Panel to, int now, int count) { var pills = Look.Add(to, new WrapPanel(), 0, 0, 0, 8); for (int i = 0; i < count; i++) { int n = i; var b = Look.Add(pills, new Border { BorderBrush = now == i ? Look.Hot : Look.Line, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(11, 6, 11, 7), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = Look.Text(Cats[i], 13.5, now == i ? Look.Hot : Look.Quiet) }); b.MouseLeftButtonUp += (o, e) => { if (tab == Macros) pickCat = n; else cat = n; Draw(); }; } return now; }
    /// Все клавиши раздела. self: код самой клавиши, чтобы к ней можно было добавить Ctrl и прочие.
    void KeyTiles(Panel to, int c, string now, string self, Action<string> put) {
        bool isKey = now != null && Bind.IsKey(now); string bare = isKey ? Bind.Bare(now) : now, base1 = isKey ? now : self; Action<string> key = code => put(isKey ? Bind.Swap(now, code) : code); Action<IEnumerable<string>> caps = l => { var w = Look.Add(to, new WrapPanel()); foreach (var x in l) { var code = x; Cap(w, Bind.Name(code), bare == code, () => key(code)); } };
        if (c <= 2 && base1 != null) { var w = Look.Add(to, new WrapPanel(), 0, 0, 0, 4); Look.Add(w, Look.Text("Вместе с", 13, Look.Quiet), 0, 0, 8, 6); foreach (var x in new[] { 224, 225, 226, 227 }) { int m = x; Cap(w, Bind.KeyName(m), isKey && Bind.Has(now, m), () => put(Bind.Toggle(base1, m))); } Look.Add(w, Look.Text("всего до трёх клавиш", 12.5, Look.Quiet), 4, 0, 0, 6); }
        if (c == 0) { Note(to, "Стрелки и управление"); caps(Bind.Control); Note(to, "Буквы, цифры и знаки", 4); caps(Bind.Letters); } else if (c == 1) caps(Bind.Fkeys.Where((x, i) => i % 2 == 1)); else if (c == 2) caps(Bind.Numpad);
        else if (c == 3) { var w = Look.Add(to, new WrapPanel()); for (int i = 0; i < Bind.Media.Length; i += 2) { var code = Bind.Media[i + 1]; Tile(w, x => Icons.Glyph(Bind.Icon(code), 20, x), Bind.Media[i], null, now == code, () => put(code)).Height = 48; } }
        else if (c == 4) { var w = Look.Add(to, new WrapPanel()); string[] what = { "левая", "правая", "колесо", "назад", "вперёд" }; for (int i = 0; i < 5; i++) { int n = i; var code = Bind.Mouse[i * 2 + 1]; Tile(w, x => Icons.Mouse(n + 1, x, Look.Hot), Bind.Mouse[i * 2] + "  " + what[i], null, now == code, () => put(code)).Height = 48; } }
        else { var w = Look.Add(to, new WrapPanel()); foreach (var x in Bind.Combos) { var code = x[2]; Cap(w, x[0], now == code, () => put(code)).ToolTip = x[1]; } Note(to, "Своё сочетание: «Нажать нужную клавишу» или вкладка «Клавиши», там можно добавить Ctrl, Shift, Alt и Win.", 6); }
    }
    void DrawSetup() {
        Head(left, "Пресет"); Field(left, "Включать для игры (имя exe)", P.Game, v => P.Game = v.Trim());
        var f = Look.Add(left, new WrapPanel(), 0, 10); Toggle(f, "Копия", false, () => { var c = Js().Deserialize<Full>(Json(P)); c.Id = null; c.Fix(); c.Name += " 2"; c.Game = ""; lock (gate) { data.Profiles.Add(c); data.Current = data.Profiles.Count - 1; } Top(); Changed(); }); Toggle(f, "Сохранить в файл", false, Export); Toggle(f, "Открыть файл", false, Import);
        Head(mid, "Игровой режим"); var g = Look.Add(mid, new WrapPanel()); Toggle(g, P.Play ? "Включён" : "Выключен", P.Play, () => { P.Play = !P.Play; Changed(); }); Look.Add(g, Look.Text("Не пускать:", 13, Look.Quiet), 8, 0, 6, 5); Toggle(g, "Win", P.NoWin, () => { P.NoWin = !P.NoWin; Changed(); }); Toggle(g, "Alt+Tab", P.NoTab, () => { P.NoTab = !P.NoTab; Changed(); }); Toggle(g, "Alt+F4", P.NoF4, () => { P.NoF4 = !P.NoF4; Changed(); });
        Head(mid, "Гасить подсветку", 14); Slide(mid, "Без дела", data.Idle, 0, 60, v => v < 1 ? "никогда" : Math.Round(v) + " мин", v => data.Idle = (int)Math.Round(v)); var h = Look.Add(mid, new WrapPanel(), 0, 6); Toggle(h, "Вместе с монитором", data.Dark, () => { data.Dark = !data.Dark; Changed(); });
        Head(mid, "Клавиатура", 14); Note(mid, (link == null ? "Не подключена. Последняя: " : "Подключена ") + Board.Title + ". Модель определяется сама."); var kb = Look.Add(mid, new WrapPanel());
        if (UsbKeyboard.Both) foreach (var x in new[] { new[] { "WL", "Skyfall 80 WL" }, new[] { "MAG", "Skyfall 80 MAG ULTIMA" } }) { var z = x; Toggle(kb, z[1], data.Model == z[0], () => { if (data.Model == z[0]) return; lock (gate) { Swap(data, z[0]); last = Json(data); } Store(last); wish = z[0]; }); }
        Toggle(kb, "Живые цвета без провода", data.AirLive, () => { data.AirLive = !data.AirLive; Changed(); }).ToolTip = "Через донгл цвета идут медленнее, чем по кабелю, и тратят заряд.\nВыключи, если клавиши печатают с задержкой: останется сохранённая подсветка."; Note(mid, "Без провода нажатия, залипание и раскраска работают быстро, а эффекты на всю клавиатуру идут рядами и не так плавно, как по кабелю. Через минуту без дела цвета перестают идти, чтобы клавиатура могла уснуть.");
        if (Board.Mag) Toggle(kb, "Цвета не на тех клавишах", data.BySlot, () => { data.BySlot = Board.BySlot = !data.BySlot; Changed(); }).ToolTip = "Попробуй, если красишь одну клавишу, а загорается другая";
        Toggle(kb, "Скопировать сведения", false, Facts).ToolTip = "Модель, прошивка и ошибки связи. Пригодится, если что-то не работает. Личных данных там нет";
        Head(mid, "Программа", 14); var a = Look.Add(mid, new WrapPanel()); if (!Quiet) Toggle(a, "Запускать с Windows", Pc.Auto, () => { Pc.Auto = !Pc.Auto; Draw(); }); Note(mid, "Крестик окна прячет программу к часам, подсветка продолжает работать. Совсем выйти: правой кнопкой по значку. Ctrl+Z отменяет последнее действие."); Note(mid, "Обрывов связи с клавиатурой с момента запуска: " + breaks, 6);
    }
    /// Номера макросов после удалённого сдвигаются, назначения сдвигаются вместе с ними.
    public void DropMacro(int at) { P.Macros.RemoveAt(at); foreach (var u in P.Multi) u.Drop(at); foreach (var s in P.Events) s.Macro = s.Macro == at ? -1 : s.Macro > at ? s.Macro - 1 : s.Macro; foreach (var d in P.Sets()) foreach (var k in d.Keys.ToList()) { int i = Bind.MacroIndex(d[k]); if (i == at) d.Remove(k); else if (i > at) d[k] = "9," + Bind.Code(d[k])[1] + "," + (i - 1) + ",0"; } var old = P.Trig; P.Trig = new Dictionary<string, int>(); foreach (var x in old) { int i = Bind.MacroIndex(x.Key); if (i < 0) { P.Trig[x.Key] = x.Value; continue; } if (i != at) P.Trig[i < at ? x.Key : "9," + Bind.Code(x.Key)[1] + "," + (i - 1) + ",0"] = x.Value; } }
    void Export() { var d = new Microsoft.Win32.SaveFileDialog { FileName = P.Name + ".skyfall", Filter = "Профиль|*.skyfall" }; if (d.ShowDialog(this) == true) File.WriteAllText(d.FileName, Js().Serialize(P), Encoding.UTF8); }
    void Import() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Профиль|*.skyfall" }; if (d.ShowDialog(this) != true) return; try { var p = Clean(Js().Deserialize<Full>(File.ReadAllText(d.FileName, Encoding.UTF8))); lock (gate) { data.Profiles.Add(p); data.Current = data.Profiles.Count - 1; } Top(); Changed(); } catch (Exception) { MessageBox.Show(this, "Это не профиль Skyfall Studio или он испорчен.", "Skyfall Studio"); } }
    /// Чужой файл: проверяем всё, что потом попадёт в расчёт и в клавиатуру.
    public static Full Clean(Full p) { if (p == null || p.Layers == null) throw new FormatException(); if (p.Side == null || p.Side.Length != 38) p.Side = new string[38]; foreach (var s in p.Side) if (s != null) Rgb.Parse(s); if (p.Layers.Contains(null)) throw new FormatException(); p.Id = null; p.Trig = null; p.Fix(); if (!p.Layers.All(l => l.Good() && l.Kind != "dots") || !p.L.Good() || !p.R.Good() || !Engine.SideKinds.Any(x => x[0] == p.L.Kind) || !Engine.SideKinds.Any(x => x[0] == p.R.Kind) || p.SideSpeed < 0 || p.SideSpeed > 4 || !(p.Bright >= 0 && p.Bright <= 1)) throw new FormatException(); if (p.Binds == null) p.Binds = new Dictionary<string, string>(); if (p.Fn == null) p.Fn = new Dictionary<string, string>(); if (p.SideMode < -1 || p.SideMode > 6) throw new FormatException(); Rgb.Parse(p.SideColor); if (p.Macros == null) p.Macros = new List<Macro>(); if (p.Macros.Count > Macro.Slots || p.Macros.Any(m => m == null || !m.Valid()) || p.Multi.Count > 100 || p.Multi.Any(u => u == null || !u.Good(p.Macros.Count)) || p.Events.Count > 100 || p.Events.Any(s => s == null || !s.Good(p.Macros.Count))) throw new FormatException(); foreach (var m in p.Macros) { Node.Disarm(m.Nodes); m.Sync(); } foreach (var s in p.Events) s.On = false; p.Acts = (p.Acts ?? new Dictionary<string, string>()).Where(x => x.Value == "next" || x.Value == "play").ToDictionary(x => x.Key, x => x.Value);   // запуск программ и текст из чужого файла не берём
         var names = new HashSet<string>(Board.All.Select(k => k.Hid.ToString())); if (p.Mag.Any(x => !Board.Keys.Any(k => k.Hid.ToString() == x.Key) || x.Value == null || !x.Value.Good())) throw new FormatException(); if (p.Sets().Any(d => d.Keys.Any(k => !names.Contains(k) || k == "1000")) || p.Fn.Keys.Any(k => Locked(Board.All.First(x => x.Hid.ToString() == k), true))) throw new FormatException(); foreach (var b in p.Sets().SelectMany(d => d.Values)) { if (Bind.MultiIndex(b) >= 0) { if (Bind.MultiIndex(b) >= p.Multi.Count) throw new FormatException(); continue; } int i = Bind.MacroIndex(b); if (i >= 0 ? i >= p.Macros.Count || Bind.Code(b)[1] > 2 || Bind.Code(b)[3] != 0 : !Bind.Valid(b)) throw new FormatException(); } p.Name = string.IsNullOrWhiteSpace(p.Name) ? "Профиль" : p.Name; p.Game = p.Game ?? ""; return p; }

    // ---- магнитные клавиши, только для MAG ULTIMA
    readonly HashSet<string> magSel = new HashSet<string> { "26", "4", "22", "7" }; volatile Magnets magNow; volatile int magRate, calib; volatile int[] depth; int[] deepest;
    string MagState() { return Json(P.Mag); }
    bool MagFresh { get { return Board.Mag && (data.WrittenMag == "" ? "{}" : data.WrittenMag) != MagState(); } }
    /// Что на клавише: наша настройка, иначе то, что сейчас в клавиатуре, иначе обычные 2 мм.
    MagKey Mk(HKey k) { MagKey v; if (P.Mag.TryGetValue(k.Hid.ToString(), out v)) return v; var m = magNow; return m == null || m.Special(k) ? new MagKey() : m.Get(k); }
    static string Mm(double v) { return v.ToString("0.00") + " мм"; }
    string MagMark(HKey k) {
        if (calib == 2) { var d = deepest; var m0 = magNow; int at = k.Slot; return d == null || m0 == null || d[at] == 0 ? "" : (d[at] / (double)m0.Scale).ToString("0.0"); }
        var m = magNow; if (m != null && !P.Mag.ContainsKey(k.Hid.ToString()) && m.Special(k)) return "HATOR"; var v = Mk(k); return v.On.ToString("0.0#") + (v.Rt ? " RT" : "") + (v.Pair != 0 ? " ⇄" : "");
    }
    List<HKey> MagKeys() { return Board.Keys.Where(k => magSel.Contains(k.Hid.ToString())).ToList(); }
    void MagEdit(Action<MagKey> set) { foreach (var k in MagKeys()) { MagKey v; var id = k.Hid.ToString(); if (!P.Mag.TryGetValue(id, out v)) P.Mag[id] = v = Mk(k).Copy(); set(v); } }
    /// Snap Tap: связать две клавиши или развязать. Прежние пары обеих клавиш распадаются.
    public static void Pair(Dictionary<string, MagKey> all, Func<int, MagKey> now, int a, int b, bool on) {
        foreach (int h in new[] { a, b }) { var v = now(h); if (v.Pair != 0 && v.Pair != a && v.Pair != b) { var o = now(v.Pair).Copy(); o.Pair = 0; all[v.Pair.ToString()] = o; } }
        foreach (int h in new[] { a, b }) { var v = now(h).Copy(); v.Pair = !on ? 0 : h == a ? b : a; all[h.ToString()] = v; }
    }
    void SetPair(int a, int b, bool on) { lock (gate) Pair(P.Mag, h => Mk(Board.Keys.First(k => k.Hid == h)), a, b, on); Changed(); }
    void MagRead() { jobs.Enqueue(() => Soft("Магниты не прочитались", () => { var m = Magnets.Read(link); int r = Magnets.Rate(link); magNow = m; magRate = r; Dispatcher.BeginInvoke(new Action(() => { if (tab == Mag && calib == 0) Draw(); })); })); }
    void Select(params int[] h) { magSel.Clear(); foreach (int x in h) magSel.Add(x.ToString()); Draw(); }
    void DrawMag() {
        if (calib != 0) {
            Head(left, "Калибровка"); Note(left, calib == 1 ? "Не трогай клавиши две секунды…" : "Теперь по одному разу медленно нажми каждую клавишу до упора. На схеме появится, насколько глубоко она опускалась."); if (calib == 2) { var done = Look.Add(left, Look.Button("Готово", () => { calib = 3; Draw(); }), 0, 8); Look.Fill(done, true); }
            Head(mid, "Что происходит"); Note(mid, "Клавиатура запоминает, где у каждой клавиши верх и низ. Подсветка в это время замирает. Кабель не отключай."); return;
        }
        var sel = MagKeys(); var m = magNow; bool odd = m != null && sel.Any(k => m.Special(k) && !P.Mag.ContainsKey(k.Hid.ToString()));
        Head(left, "Выбрано клавиш: " + sel.Count); Note(left, "Веди мышкой по схеме, чтобы добавить клавиши. Правая кнопка убирает.");
        Look.Add(tools, Look.Button("Все", () => Select(Board.Keys.Select(k => k.Hid).ToArray())), 0, 0, 6, 4); Look.Add(tools, Look.Button("WASD", () => Select(26, 4, 22, 7)), 0, 0, 6, 4); Look.Add(tools, Look.Button("Снять выбор", () => Select()), 0, 0, 12, 4); Look.Add(tools, Look.Text("Число на клавише: глубина срабатывания в мм", 13, Look.Quiet), 0, 0, 0, 4);
        if (sel.Count > 0 && !odd) {
            Note(left, "Готовые настройки", 8); foreach (var x in new[] { new { N = "Обычная, 2 мм", On = 2.0, Rt = false }, new { N = "Быстрее, 1,2 мм", On = 1.2, Rt = false }, new { N = "Для игр, 0,5 мм и RT", On = .5, Rt = true } }) { var p = x; Look.Add(left, Look.Button(p.N, () => { lock (gate) MagEdit(v => { v.On = p.On; v.Rt = p.Rt; v.Press = v.Lift = .3; }); Changed(); }), 0, 0, 0, 5); }
            if (sel.Any(k => P.Mag.ContainsKey(k.Hid.ToString()))) Look.Add(left, Look.Button("Вернуть как было", () => { lock (gate) foreach (var k in sel) { var v = Mk(k); if (v.Pair != 0) Pair(P.Mag, h => Mk(Board.Keys.First(q => q.Hid == h)), k.Hid, v.Pair, false); P.Mag.Remove(k.Hid.ToString()); } Changed(); }), 0, 8).ToolTip = "После «Сохранить» эти клавиши станут такими, какими были до первой записи";
        }
        if (sel.Count == 0) { Head(mid, "Чувствительность"); Note(mid, "Выбери клавиши на схеме."); }
        else if (odd) { Head(mid, "Чувствительность"); Note(mid, "Среди выбранных есть клавиша с особым режимом из программы HATOR (DKS, MT или переключатель). Skyfall Studio его пока не умеет и такую клавишу не меняет. Сними с неё выбор или убери режим в программе HATOR."); }
        else {
            var c = Mk(sel[0]); Head(mid, sel.Count == 1 ? "Клавиша " + Bind.KeyName(sel[0].Hid) : "Чувствительность выбранных");
            Slide(mid, "Нажатие", c.On, .1, MagKey.Max, Mm, v => MagEdit(x => x.On = Math.Round(v, 2))); var w = Look.Add(mid, new WrapPanel(), 0, 8); Toggle(w, c.Rt ? "Rapid Trigger включён" : "Rapid Trigger выключен", c.Rt, () => { lock (gate) { bool on = !c.Rt; MagEdit(x => x.Rt = on); } Changed(); });
            if (c.Rt) { Note(mid, "Клавиша отпускается, как только палец пошёл вверх, и снова нажимается, как только пошёл вниз."); Slide(mid, "Пошёл вниз", c.Press, .05, 2, Mm, v => MagEdit(x => x.Press = Math.Round(v, 2))); Slide(mid, "Пошёл вверх", c.Lift, .05, 2, Mm, v => MagEdit(x => x.Lift = Math.Round(v, 2))); }
            else Slide(mid, "Отпускание", c.Off, .1, MagKey.Max, Mm, v => MagEdit(x => x.Off = Math.Round(v, 2)));
            Note(mid, "Мёртвые зоны: на этом участке движение не считается", 10); if (m == null || m.HasTop) Slide(mid, "Сверху", c.Top, 0, 1, Mm, v => MagEdit(x => x.Top = Math.Round(v, 2))); Slide(mid, "Снизу", c.Bottom, 0, 1, Mm, v => MagEdit(x => x.Bottom = Math.Round(v, 2))); Note(mid, "Ноль делает клавишу пугливой: она может сработать от тряски.");
        }
        Head(side, "Snap Tap"); Note(side, "Из двух клавиш работает та, что нажата последней. Например, A и D."); var pairs = Board.Keys.Select(k => new { A = k.Hid, B = m != null && m.Special(k) && !P.Mag.ContainsKey(k.Hid.ToString()) ? 0 : Mk(k).Pair }).Where(x => x.B != 0 && x.A < x.B).ToList();
        foreach (var x in pairs) { var p = x; var row = Look.Add(side, new DockPanel(), 0, 0, 0, 5); row.Children.Add(Small("✕", 32, "Развязать", () => SetPair(p.A, p.B, false))); var b = Look.Button(Bind.KeyName(p.A) + "  ⇄  " + Bind.KeyName(p.B), () => Select(p.A, p.B)); row.Children.Add(b); }
        if (sel.Count == 2 && !odd && Mk(sel[0]).Pair != sel[1].Hid) Look.Add(side, Look.Button("Связать " + Bind.KeyName(sel[0].Hid) + " и " + Bind.KeyName(sel[1].Hid), () => SetPair(sel[0].Hid, sel[1].Hid, true)), 0, 0, 0, 5); else if (sel.Count != 2) Note(side, "Чтобы связать, выбери ровно две клавиши."); Note(side, "В некоторых играх, например в CS2, Snap Tap запрещён.");
        Head(side, "Частота опроса", 12); var r = Look.Add(side, new WrapPanel()); foreach (int hz in new[] { 1000, 2000, 4000, 8000 }) { int z = hz; Toggle(r, (z / 1000) + " кГц", magRate == z, () => { if (link == null) { Say("Подключи клавиатуру кабелем"); return; } jobs.Enqueue(() => { Magnets.SetRate(link, z); magRate = z; Say("Частота опроса: " + z / 1000 + " кГц"); Dispatcher.BeginInvoke(new Action(Draw)); }); }); } Note(side, "Меняется сразу. Чем выше, тем больше нагрузка на процессор.");
        Head(side, "Калибровка", 12); Note(side, "Нужна, если клавиша срабатывает сама или не с той глубины."); Look.Add(side, Look.Button("Начать калибровку", () => { if (link == null) { Say("Подключи клавиатуру кабелем"); return; } if (magNow == null) { Say("Сначала программа должна прочитать магниты"); return; } if (link is UsbKeyboard && ((UsbKeyboard)link).Air) { Say("Калибровка работает только по кабелю"); return; } deepest = new int[128]; calib = 1; Draw(); }));
    }
    /// Шаг калибровки в потоке клавиатуры. Живые цвета в это время не шлём.
    void Calibrate(IMemory k) {
        if (calib == 1) { Magnets.Begin(k); calib = 2; Say("Нажми каждую клавишу до упора"); Dispatcher.BeginInvoke(new Action(Draw)); }
        else if (calib == 2) { var d = Magnets.Depth(k); var t = deepest; for (int i = 0; t != null && i < 128; i++) t[i] = Math.Max(t[i], d[i]); }
        else if (calib == 3) { Magnets.End(k); calib = 0; Say("Калибровка закончена"); Dispatcher.BeginInvoke(new Action(Draw)); }
    }

    // ---- экранчик MAG ULTIMA
    Clip clip; string clipFile; bool clipFill = true; int place, clipAt; volatile bool writing; DateTime clipNext; System.Windows.Controls.Image screenView; TextBlock screenInfo;
    void Preview() { if (clip == null || screenView == null || tab != Scr || DateTime.UtcNow < clipNext) return; clipAt = (clipAt + 1) % clip.Frames.Count; clipNext = DateTime.UtcNow.AddMilliseconds(Math.Max(20, clip.Delay)); ShowClip(); }
    void ShowClip() { screenView.Source = BitmapSource.Create(Tft.Side, Tft.Side, 96, 96, PixelFormats.Bgra32, null, Tft.Look(clip.Frames[clipAt]), Tft.Side * 4); }
    public void TakeClip(string file) { try { clip = Tft.Load(file, clipFill); clipFile = file; clipAt = 0; } catch (Exception e) { if (!(e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is ExternalException || e is OutOfMemoryException)) throw; clip = null; Say("Не получилось открыть картинку"); } Draw(); }
    bool Wired() { if (link == null) { Say("Подключи клавиатуру кабелем"); return false; } if (link is UsbKeyboard && ((UsbKeyboard)link).Air) { Say("Экран настраивается только по кабелю"); return false; } return true; }
    void DrawScreen() {
        bool moving = clip != null && clip.Frames.Count > 1; Head(left, "Куда записать"); Note(left, "На экране пять мест под картинки и одно под анимацию."); var w = Look.Add(left, new WrapPanel()); for (int i = 0; i < Tft.Places; i++) { int n = i; Toggle(w, (i + 1).ToString(), !moving && place == i, () => { if (moving) { Say("GIF всегда записывается на место анимации"); return; } place = n; Draw(); }); } Toggle(w, "Анимация", moving, () => { if (!moving) Say("Чтобы записать анимацию, выбери GIF"); });
        Head(left, "Часы", 12); Toggle(Look.Add(left, new WrapPanel()), "Подстраивать самому", data.Clock, () => { data.Clock = !data.Clock; Changed(); }).ToolTip = "При каждом подключении клавиатуры кабелем"; Look.Add(left, Look.Button("Подстроить сейчас", () => { if (Wired()) jobs.Enqueue(() => { Tft.Clock(link, DateTime.Now); Say("Часы на экране подстроены"); }); }), 0, 0, 0, 5);
        Head(left, "Язык экрана", 12); Look.Add(left, Look.Button("Переключить язык", () => { if (Wired()) jobs.Enqueue(() => { Tft.Language(link); Say("Язык экрана переключён"); }); }));
        Head(mid, "Картинка"); var row = Look.Add(mid, new WrapPanel()); Look.Add(row, Look.Button("Выбрать картинку или GIF", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp;*.gif" }; if (d.ShowDialog(this) == true) TakeClip(d.FileName); }), 0, 0, 8, 5); foreach (bool z in new[] { true, false }) { bool f = z; Toggle(row, f ? "Заполнить экран" : "Вписать целиком", clipFill == f, () => { clipFill = f; if (clipFile != null) TakeClip(clipFile); else Draw(); }); }
        screenView = new System.Windows.Controls.Image { Width = 256, Height = 256, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(screenView, BitmapScalingMode.NearestNeighbor); var frame = Look.Add(mid, new Border { Width = 272, Height = 272, Background = Brushes.Black, BorderBrush = Look.Line, BorderThickness = new Thickness(8), CornerRadius = new CornerRadius(14), HorizontalAlignment = HorizontalAlignment.Left, Child = clip != null ? (UIElement)screenView : new TextBlock { Text = "128 × 128", Foreground = Look.Quiet, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, 0, 8, 0, 10); if (clip != null) ShowClip();
        if (clip != null) { if (moving) Note(mid, "Кадров: " + clip.Frames.Count + (clip.Was > clip.Frames.Count ? " из " + clip.Was + ", лишние пропущены, скорость та же" : "") + ". Запись займёт несколько минут."); screenInfo = Look.Text(writing ? "Записываю, кабель не отключай…" : "", 13.5, Look.Hot); if (!writing) { var go = Look.Add(mid, Look.Button(moving ? "Записать анимацию" : "Записать на место " + (place + 1), WriteClip), 0, 4); go.HorizontalAlignment = HorizontalAlignment.Left; Look.Fill(go, true); } Look.Add(mid, screenInfo, 0, 8); }
        Note(mid, "Прошлая картинка на этом месте заменится. Пока идёт запись, подсветка замирает.", 8);
    }
    /// Картинка из макроса. Ту же самую второй раз не пишем, а чаще раза в пять секунд не пишем совсем: память экрана не вечная.
    readonly Dictionary<int, string> onScreen = new Dictionary<int, string>(); DateTime pictured = DateTime.MinValue;
    void MacroPicture(string file, int at) {
        var full = Path.IsPathRooted(file) ? file : Path.Combine(dir, file); Clip c; string mark; try { mark = full + "|" + File.GetLastWriteTimeUtc(full).Ticks; c = Tft.Load(full, true); } catch (Exception e) { if (!(e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is ExternalException || e is OutOfMemoryException || e is NotSupportedException)) throw; Say("Макрос: картинка для экранчика не открылась"); return; }
        Dispatcher.BeginInvoke(new Action(() => {
            int key = c.Frames.Count > 1 ? -1 : at; if (!Board.Mag) { Say("Макрос: у этой клавиатуры нет экранчика"); return; } if (!Wired()) return; if (!Fresh(onScreen, key, mark, writing, (DateTime.UtcNow - pictured).TotalSeconds)) return; writing = true; pictured = DateTime.UtcNow; onScreen[key] = mark;
            jobs.Enqueue(() => { try { Tft.Write(link, c, at, d => { }, () => stop); Say("Макрос сменил картинку на экранчике"); } catch (IOException e) { Dispatcher.BeginInvoke(new Action(() => onScreen.Remove(key))); throw new IOException("Картинка не записана: " + e.Message); } finally { writing = false; pictured = DateTime.UtcNow; } });
        }));
    }
    public static bool Fresh(Dictionary<int, string> on, int key, string mark, bool busy, double since) { string was; return !busy && since > 5 && !(on.TryGetValue(key, out was) && was == mark); }
    void WriteClip() {
        if (!Wired() || writing) return; var c = clip; int p = place; writing = true; onScreen.Remove(c.Frames.Count > 1 ? -1 : p); Draw();
        jobs.Enqueue(() => { try { Tft.Write(link, c, p, d => Dispatcher.BeginInvoke(new Action(() => { if (screenInfo != null) screenInfo.Text = "Записываю: " + Pct(d) + ", кабель не отключай"; })), () => stop); Say("Картинка записана на экран"); } catch (IOException e) { throw new IOException("Не записано: " + e.Message); } finally { writing = false; Dispatcher.BeginInvoke(new Action(Draw)); } });
    }

    // ---- какая клавиатура подключена
    /// Копии памяти у каждой модели свои.
    string CopyDir { get { if (!Board.Mag) return dir; var d = Path.Combine(dir, "копии MAG ULTIMA"); Directory.CreateDirectory(d); return d; } }
    /// «Сохранено в клавиатуре» тоже у каждой своё.
    public static void Swap(Saved d, string now) {
        if (d.Model == now) return; d.Shelf = d.Shelf ?? new Dictionary<string, string[]>(); d.Shelf[d.Model] = new[] { d.KeysId, d.WrittenKeys, d.WrittenLight, d.WrittenSide, d.WrittenMag }; string[] s; if (!d.Shelf.TryGetValue(now, out s) || s == null || s.Length != 5) s = new[] { "", "", "", "", "" };
        d.KeysId = s[0]; d.WrittenKeys = s[1]; d.WrittenLight = s[2]; d.WrittenSide = s[3]; d.WrittenMag = s[4]; d.Model = now;
    }
    public void Model(int id) { lock (gate) { Board.Use(id); Swap(data, Board.Mag ? "MAG" : "WL"); last = Json(data); } if (!Board.Mag && (tab == Mag || tab == Scr)) tab = Keys; Store(last); Draw(); }

    // ---- клавиатура
    public static Rgb[] SideColors(Full p, Engine e) { var o = new Rgb[38]; for (int i = 0; i < 38; i++) { var l = i < 19 ? p.L : p.R; var c = l.Kind != "dots" ? e.Strip(l, 1 - (i % 19) / 18.0) : p.Side[i] != null ? Rgb.Parse(p.Side[i]) : new Rgb(); o[i] = new Rgb(c.R * p.Bright, c.G * p.Bright, c.B * p.Bright); } return o; }
    static JavaScriptSerializer Js() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }                 // записанная мышь занимает много места
    static string Json(object o) { return Js().Serialize(o); }
    /// Только то, что правда лежит в клавиатуре: правка макроса программы пересохранять её не требует.
    string KeysState() { P.Arm(); var used = P.Sets().SelectMany(d => d.Values).Select(Bind.MacroIndex).Where(i => i >= 0 && i < P.Macros.Count && P.Macros[i].InBoard).Distinct().OrderBy(i => i); return Json(new object[] { P.Sets().Select(P.Wired).ToArray(), P.KeyLayer, used.Select(i => i + ":" + Convert.ToBase64String(P.Macros[i].Bytes())).ToArray() }); }
    string LightState() { return Json(new object[] { P.Layers, P.Bright }); }
    string SideState() { return Json(new object[] { P.L, P.Side, P.Bright }); }
    /// Клавиши, слой Fn и макросы. Пишет только то, что в клавиатуре другое; возвращает, сколько написал.
    public static int StoreKeys(IMemory m, Full p, string dir) {
        p.Fix(); if (p.Arm() > 0) throw new IOException("на клавишах больше 12 макросов, которым нужна программа"); int n = More.WriteMacros(m, p.Macros, p.Sets().SelectMany(d => p.Wired(d).Values).ToList(), dir) + Memory.WriteKeys(m, p.Wired(p.Binds), dir); for (int i = 1; i < 4; i++) if (p.Base(i).Count > 0 || Memory.Touched(dir, i)) n += Memory.WriteKeys(m, p.Wired(p.Base(i)), dir, i);      // слои, которых не касались, не трогаем
        return n + More.WriteFn(m, p.Wired(p.Fn), dir) + Memory.UseLayer(m, p.KeyLayer);
    }
    /// Картинка клавиш. Живые слои (звук, экран, нажатия, звёзды) на неподвижной картинке смысла не имеют, их пропускаем.
    public static int StoreLight(IMemory m, Full p, string dir) {
        var skip = new[] { "eq", "level", "volume", "screen", "press", "ripple", "stars", "latch" }; var still = new Profile { Bright = p.Bright }; still.Layers.AddRange(p.Layers.Where(l => Array.IndexOf(skip, l.Kind) < 0));
        return More.WriteColors(m, Live.Visible(new Engine().Frame(still, 0, false)), null, -1, new Rgb(), 1, dir);
    }
    public static int StoreSides(IMemory m, Full p, string dir) { var e = new Engine { T = .6 }; if (!Strips.Picture(p.L)) return Strips.Apply(m, Strips.Mode(p, SideColors(p, e)), dir); return More.WriteColors(m, null, Live.Visible(SideColors(p, e)), -1, new Rgb(), 1, dir); }
    void SendAll() {
        if (link == null) { Say("Не сохранено: клавиатура не на связи"); return; } if (rec != null) { Say("Сначала останови запись макроса"); return; }
        if (calib != 0) { Say("Сначала закончи калибровку"); return; } int t = tab; var state = t == Light ? LightState() : t == Sides ? SideState() : t == Mag ? MagState() : KeysState(); var p = Js().Deserialize<Full>(Json(P)); Say("Сохраняю, не отключай клавиатуру…");
        jobs.Enqueue(() => { int n; try { n = t == Light ? (Mute && Native.Top(p) != null ? Native.Store(link, p, CopyDir) : StoreLight(link, p, CopyDir)) : t == Sides ? StoreSides(link, p, CopyDir) : t == Mag ? Magnets.Store(link, p.Mag, CopyDir) : StoreKeys(link, p, CopyDir); if (t == Mag) magNow = Magnets.Read(link); } catch (IOException e) { throw new IOException("Не сохранено: " + e.Message); }
            Say(n == 0 ? "В клавиатуре уже так, ничего не писал" : t == Sides ? "Полоски сохранены" : t == Light ? "Подсветка сохранена" : t == Mag ? "Магниты сохранены, клавиш: " + n : "Клавиши и макросы сохранены, изменений: " + n); Dispatcher.BeginInvoke(new Action(() => { if (t == Light) data.WrittenLight = state; else if (t == Sides) data.WrittenSide = state; else if (t == Mag) data.WrittenMag = state; else { data.WrittenKeys = state; data.KeysId = p.Id; } last = Json(data); Store(last); Draw(); })); });
    }
    /// Прошивка клавиатуры не принимает живые цвета.
    bool Mute { get { var u = link as UsbKeyboard; return u != null && !u.Lives; } }
    readonly List<string> faults = new List<string>(); void Fault(string s) { lock (faults) { faults.Add(DateTime.Now.ToString("HH:mm:ss  ") + s); if (faults.Count > 30) faults.RemoveAt(0); } }
    /// Дополнительное действие, без которого можно жить. Если клавиатура на связи, его неудача не должна рвать связь и гасить живые цвета.
    void Soft(string what, Action a) { try { a(); } catch (IOException e) { Fault(what + ": " + e.Message); link.Ask(0x8F); Say(what + ": " + e.Message); } }
    /// Всё, что нужно знать о клавиатуре, которой нет под рукой. Ничего в неё не пишет.
    void Facts() {
        Action go = () => {
            var k = link; var o = new List<string> { "Skyfall Studio, версия " + Version.Number, "Клавиатура: " + (k == null ? "не найдена, незнакомая модель " + UsbKeyboard.Stranger : k.Name), "Модель: " + Board.Id + ", живые цвета: " + (k == null ? "?" : Mute ? "нет" : "да") + ", обрывов: " + breaks + ", порядок цветов: " + (Board.BySlot ? "запасной" : "обычный") };
            if (k != null) foreach (byte c in new byte[] { 0x8F, 0x87, 0x88, 0x89 }) try { o.Add(c.ToString("X2") + ": " + BitConverter.ToString(k.Ask(c), 0, 20)); } catch (IOException e) { o.Add(c.ToString("X2") + ": " + e.Message); }
            lock (gate) o.Add("Слои: " + string.Join(", ", P.Layers.Select(l => l.Kind + (l.On ? "" : " выключен")).ToArray())); lock (faults) o.AddRange(faults); string s = string.Join("\r\n", o.ToArray());
            Dispatcher.BeginInvoke(new Action(() => { if (!Quiet) { try { File.WriteAllText(Path.Combine(dir, "сведения о клавиатуре.txt"), s, Encoding.UTF8); Clipboard.SetText(s); Say("Сведения скопированы, их можно вставить в чат"); } catch (ExternalException) { Say("Сведения в файле «сведения о клавиатуре.txt» рядом с программой"); } catch (IOException e) { Say("Не записалось: " + e.Message); } } }));
        };
        if (link == null) go(); else jobs.Enqueue(go);
    }
    /// Кадр в клавиатуру. Одна неудачная посылка ещё не обрыв: повторяем её, иначе клавиатура успеет показать свой эффект.
    public static void SendFrame(ILink k, Rgb[] f) { foreach (var d in Live.Packets(Board.Order(Live.Visible(f)))) for (int t = 1; !k.Send(d); t++) { if (t == 6) throw new IOException("связь прервалась"); Thread.Sleep(3); } }
    /// Режим полосок уходит сам, как только настройка постояла на месте. Одинаковый второй раз не шлём.
    void Side(double now, Rgb[] colors, ref byte[] want, ref byte[] sent, ref double since) {
        byte[] m; lock (gate) m = Strips.Mode(P, colors);
        if (m == null && colors.All(x => x.Hex() == "#000000")) { want = null; return; }                                  // точки не закрашены: полоски не трогаем
        var key = m ?? new byte[0]; if (want == null || !want.SequenceEqual(key)) { want = key; since = now; }
        if (now - since > .3 && (sent == null || !sent.SequenceEqual(key))) { sent = key; Soft("Полоски не настроились", () => Strips.Apply(link, m, CopyDir)); }
    }
    readonly GamePreset auto = new GamePreset();
    void Run() {
        var w = Stopwatch.StartNew(); double last = 0, find = 0, game = 0, lit = 1, fell = -9, since = 0; bool fine = false; byte[] want = null, sent = null;
        while (!stop) {
            double now = w.Elapsed.TotalSeconds, dt = Math.Min(.2, now - last); last = now;
            if (link == null && now >= find) { find = now + 2; link = Smoke ? new FakeKeyboard() : UsbKeyboard.Find(data.Model == "MAG") as IMemory; var u = link as UsbKeyboard; if (u != null) { Board.Use(u.Id); magNow = null; int id = u.Id; Dispatcher.BeginInvoke(new Action(() => { Model(id); onScreen.Clear(); if (Board.Mag) { MagRead(); if (data.Clock && link is UsbKeyboard && !((UsbKeyboard)link).Air) jobs.Enqueue(() => Soft("Часы на экранчике не настроились", () => Tft.Clock(link, DateTime.Now))); } })); } Say(link != null ? Board.Title + " на связи" + (u != null && u.Air ? " без провода, заряд " + u.Battery + "%" : "") + (u != null && !u.Lives ? ". Живых цветов нет, эффект появится после «Сохранить»" : "") : UsbKeyboard.Stranger != 0 ? "Эту модель HATOR программа пока не знает, номер " + UsbKeyboard.Stranger : UsbKeyboard.Asleep ? "Клавиатура спит или выключена, нажми на ней любую клавишу" : "Подключи клавиатуру кабелем или вставь донгл"); }
            var air = link as UsbKeyboard; if (air != null && !air.Air) air = null; if (air != null && now >= find) { find = now + 2; if (UsbKeyboard.Cable) { air.Close(); link = null; sent = null; find = now; continue; } }      // воткнули кабель: переходим на него
            if (wish != null && link is UsbKeyboard && calib == 0) { ((UsbKeyboard)link).Close(); link = null; sent = null; find = now; wish = null; continue; }
            if (now > game) { game = now + 1; var g = Front(); string go; lock (gate) go = auto.Next(data.Profiles.Select(p => new[] { p.Id, p.Game }).ToList(), P.Id, g, now); if (go != null) Dispatcher.BeginInvoke(new Action(() => { int i = data.Profiles.FindIndex(p => p.Id == go); if (rec == null && i >= 0) Switch(i); })); }
            Rgb[] f, s; lock (gate) { f = engine.Frame(P, dt, true); s = SideColors(P, engine); }
            bool dark = data.Dark && screenOff || data.Idle > 0 && Pc.Idle() > data.Idle * 60; lit = Math.Max(0, Math.Min(1, lit + (dark ? -dt : dt * 3))); if (lit < 1) for (int i = 0; i < f.Length; i++) f[i] = new Rgb(f[i].R * lit, f[i].G * lit, f[i].B * lit); view.Leds = f; view.Side = s;
            int sentRow = 0; if (link != null) { Action job; try { if (calib != 0) Calibrate(link); else { if (air != null) { if (data.AirLive && air.Lives && Pc.Idle() < 60) sentRow = air.Step(Live.Packets(Board.Order(Live.Visible(f))), now); } else if (!(link is UsbKeyboard) || ((UsbKeyboard)link).Lives) SendFrame(link, f); Side(now, s, ref want, ref sent, ref since); } while (jobs.TryDequeue(out job)) job(); } catch (IOException e) { Fault(e.Message); Say(e.Message); breaks++; if (calib != 0) { calib = 0; Dispatcher.BeginInvoke(new Action(Draw)); } ((UsbKeyboard)link).Close(); link = null; sent = null; find = now - fell > 5 ? now : now + 2; fell = now; } }   // первый обрыв: сразу обратно
            if (fine != (link is UsbKeyboard && ((UsbKeyboard)link).Air)) { fine = !fine; if (fine) UsbKeyboard.timeBeginPeriod(1); else UsbKeyboard.timeEndPeriod(1); }      // без провода важна каждая миллисекунда, паузы должны быть точными
            if (fine) { if (sentRow == 0) Thread.Sleep(8); } else Thread.Sleep((int)Math.Max(1, 33 - (w.Elapsed.TotalSeconds - now) * 1000));
        }
        if (link != null && calib > 1) try { Magnets.End(link); } catch (IOException) { } engine.Sound.Close(); if (link is UsbKeyboard) ((UsbKeyboard)link).Close();
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int p);
    static string Front() { int p; GetWindowThreadProcessId(GetForegroundWindow(), out p); try { using (var x = Process.GetProcessById(p)) return x.ProcessName; } catch (ArgumentException) { return ""; } catch (InvalidOperationException) { return ""; } }

    // ---- нажатия, только номер клавиши для вспышки, никуда не пишутся
    [StructLayout(LayoutKind.Sequential)] struct Rid { public ushort Page, Usage; public int Flags; public IntPtr H; } [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Rid[] r, int n, int size); [DllImport("user32.dll")] static extern int GetRawInputData(IntPtr h, int cmd, byte[] b, ref int n, int head);
    static readonly int[] Scan = { 0, 41, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 45, 46, 42, 43, 20, 26, 8, 21, 23, 28, 24, 12, 18, 19, 47, 48, 40, 224, 4, 22, 7, 9, 10, 11, 13, 14, 15, 51, 52, 53, 225, 49, 29, 27, 6, 25, 5, 17, 16, 54, 55, 56, 229, 0, 226, 44, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67 };
    public static int Hid(int scan, bool ext) { if (ext) switch (scan) { case 0x1D: return 228; case 0x38: return 230; case 0x48: return 82; case 0x50: return 81; case 0x4B: return 80; case 0x4D: return 79; case 0x49: return 75; case 0x51: return 78; case 0x52: return 73; case 0x53: return 76; case 0x5B: return 227; case 0x37: return 70; case 0x47: return 74; case 0x4F: return 77; case 0x5C: return 231; case 0x5D: return 101; case 0x35: return 84; case 0x1C: return 88; default: return 0; } if (scan == 0x37) return 85; if (scan >= 0x45 && scan <= 0x53) return new[] { 83, 71, 95, 96, 97, 86, 92, 93, 94, 87, 89, 90, 91, 98, 99 }[scan - 0x45]; if (scan >= 0x64 && scan <= 0x6E) return scan + 4; if (scan == 0x76) return 115; return scan == 0x57 ? 68 : scan == 0x58 ? 69 : scan < Scan.Length ? Scan[scan] : 0; }
    void Raw() { var h = (HwndSource)PresentationSource.FromVisual(this); RegisterRawInputDevices(new[] { new Rid { Page = 1, Usage = 6, Flags = 0x100, H = h.Handle }, new Rid { Page = 12, Usage = 1, Flags = 0x100, H = h.Handle } }, 2, Marshal.SizeOf(typeof(Rid))); h.AddHook(Hook); var g = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); Pc.RegisterPowerSettingNotification(h.Handle, ref g, 0); }
    readonly HashSet<int> held = new HashSet<int>();                              // автоповтор удержанной клавиши не новое нажатие
    IntPtr Hook(IntPtr w, int m, IntPtr a, IntPtr l, ref bool done) {
        if (m == 0x218 && (int)a == 0x8013) screenOff = Marshal.ReadInt32(l, 20) == 0; if (m != 0xFF) return IntPtr.Zero;
        int h = 8 + 2 * IntPtr.Size, n = 128; var b = new byte[n]; if (GetRawInputData(l, 0x10000003, b, ref n, h) <= 0) return IntPtr.Zero; bool real = BitConverter.ToInt64(b, 8) != 0;      // без устройства: это нажал макрос
        if (b[0] == 0) { if (rec != null && real) MouseTook(BitConverter.ToUInt16(b, h), BitConverter.ToUInt16(b, h + 4), BitConverter.ToInt16(b, h + 6), BitConverter.ToInt32(b, h + 12), BitConverter.ToInt32(b, h + 16)); return IntPtr.Zero; }
        if (b[0] == 2) { int u = Usage(b, h + 8, BitConverter.ToInt32(b, h)); if (u != 0 && real) foreach (int key in InBoard.Pressed("3,0," + (u & 255) + "," + (u >> 8))) engine.Press(key); return IntPtr.Zero; }
        if (b[0] != 1) return IntPtr.Zero; int f = b[h + 2], k = Hid(b[h], (f & 2) != 0); bool down = (f & 1) == 0; if (k == 0) return IntPtr.Zero; if (!real) { if (down) engine.Press(k); return IntPtr.Zero; } KeyEvent(k, down); return IntPtr.Zero;
    }
    void MouseTook(int flags, int buttons, int wheel, int x, int y) {
        if (data.RecMove && (flags & 1) == 0 && (x != 0 || y != 0)) Took('m', 0, false, x, y); if (!data.RecClick) return;
        for (int i = 0; i < 5; i++) { if ((buttons & 1 << i * 2) != 0) Took('k', 240 + i, true, 0, 0); if ((buttons & 2 << i * 2) != 0) Took('k', 240 + i, false, 0, 0); } if ((buttons & 0x400) != 0 && wheel / 120 != 0) Took('w', 0, false, 0, wheel / 120);
    }
    /// Пресет, чьи назначения сейчас лежат в клавиатуре.
    Full InBoard { get { return data.Profiles.FirstOrDefault(x => x.Id == data.KeysId) ?? P; } }
    /// Кнопки музыки приходят отдельно от клавиш: номер отчёта и код. 0: кнопку отпустили.
    public static int Usage(byte[] b, int at, int size) { return size >= 3 && at + 2 < b.Length ? b[at + 1] | b[at + 2] << 8 : 0; }
    /// Настоящая клавиша нажата или отпущена. Автоповтор сюда приходит, но новым нажатием не считается.
    void KeyEvent(int k, bool down) {
        bool fresh = down ? held.Add(k) : held.Remove(k); List<int> own; if (fresh && down) { reals[k] = own = InBoard.Pressed("0,0," + k + ",0"); foreach (int real in own) { engine.Press(real); if (real < 256) downs[real] = true; } downs[k] = true; } else if (fresh) { downs[k] = false; if (reals.TryGetValue(k, out own)) foreach (int real in own) if (real < 256) downs[real] = false; }
        if (grab && IsActive) { Caught(Bind.Catch(grabMods, k, down)); return; }
        if (fresh && down && k == 20 && (held.Contains(224) || held.Contains(228)) && (held.Contains(226) || held.Contains(230))) { if (rec != null) StopRec(true); else HaltAll(); return; } if (rec != null) { Took('k', k, down, 0, 0); return; }
        if (!fresh || k < 104 || k > 115) return; var p = InBoard; var code = p.Trig.Where(x => x.Value == k).Select(x => x.Key).FirstOrDefault(); if (code != null) { if (Bind.MultiIndex(code) >= 0) FireMulti(p, code, down); else Fire(p, code, down); } else if (down) Act(k - 91);      // чьи клавиши записаны в клавиатуру, того и макросы
    }

    public string Report() { return "OK " + status.Text + ", кадров " + ((FakeKeyboard)link).Frames + ", обрывов " + breaks + ", режим полосок " + ((FakeKeyboard)link).SideLight[1] + ", сами по себе " + ((FakeKeyboard)link).Opts[3] + "" + "\r\n" + string.Join("\r\n", data.Profiles.SelectMany(p => p.Layers.Select(l => p.Name + ": " + l.Kind + " " + string.Join(" ", l.Colors.ToArray()) + (l.Random ? " случайный" : ""))).ToArray()); } public void Bye() { Quit(); }
    public void FlowDemo() {
        Go(Macros); var m = new Macro { Name = "Пример", Nodes = new List<Node>() }; P.Macros.Add(m); macro = P.Macros.Count - 1; var path = Node.Make("path"); for (int i = 0; i < 60; i++) path.Path.AddRange(new[] { (int)(9 * Math.Cos(i / 6.0)), (int)(6 * Math.Sin(i / 4.0)), 16 }); Put(new Node { T = "run", Text = "calc" }); Put(new Node { T = "wait", Ms = 500, Rnd = 120 }); var l = Node.Make("loop"); Put(l); into = l.Body; Put(new Node { T = "key", Code = "0,224,6,0" }); Put(path); into = null; mark = l; Put(new Node { T = "cmd", Text = "echo привет", Show = true }); Changed();
    }
    public void Picker() { pickNode = P.Macros[macro].Nodes[2].Body[0]; Draw(); }
    public bool TestFire() {      // клавиша с макросом программы: ловим её F и запускаем
        var p = new Full { Macros = { new Macro { Nodes = new List<Node> { new Node { T = "loop", Endless = true, Body = { new Node { T = "wait", Ms = 5 } } } } } } }; p.Fix(); p.Binds["58"] = "9,0,0,0"; p.Arm(); Fire(p, "9,0,0,0", true); var r = players["9,0,0,0"]; bool ok = r.Alive; Fire(p, "9,0,0,0", false); ok &= r.Alive; Fire(p, "9,0,0,0", true); r.Join(500); return ok && !r.Alive && p.Trig["9,0,0,0"] == 115;
    }
    /// Игра вышла вперёд: WASD горят, пока она впереди. Потом то же с клавишей. Возвращает цвет W на каждом шаге.
    public string TestHold() {
        var p = new Full(); p.Fix(); var n = Node.Make("light"); n.Keys = new List<int> { 26 }; p.Macros.Add(new Macro { Nodes = new List<Node> { n } }); var s = Signal.Make("whilefront"); s.Macro = 0; s.Text = "game.exe"; p.Events.Add(s); p.Fix(); var dark = new Profile(); int led = Board.Keys.First(k => k.Hid == 26).Led; var o = new List<string>();
        Action see = () => { Pump(120); o.Add(engine.Frame(dark, .01, false)[led].Hex().Substring(1)); }; Action<string> front = f => { var st = new Signal.State { Front = f, Preset = "" }; Hold(p.Events.Where(x => x.Active(st, "a")).Select(x => new KeyValuePair<Full, Signal>(p, x)).ToList()); see(); };
        front("chrome"); front("GAME"); front("game"); n.Text = "#00ff00"; front("game"); s.On = false; front("game"); s.On = true; front("game"); p.Events.Clear(); front("game");
        n.Text = "#0000ff"; n.N = 3; p.Binds["58"] = "9,0,0,0"; p.Arm(); string keep = data.KeysId; data.Profiles.Add(p); data.KeysId = p.Id; int f13 = p.Trig.Values.First(); KeyEvent(f13, true); see(); KeyEvent(f13, true); see(); KeyEvent(f13, false); see();
        n.N = 0; var w = Node.Make("while"); w.Arg = "key"; w.Code = "0,0,4,0"; w.Body.Add(n); p.Macros[0].Nodes = new List<Node> { w }; KeyEvent(4, true); KeyEvent(f13, true); see(); KeyEvent(f13, false); see(); KeyEvent(4, false); see(); data.Profiles.Remove(p); data.KeysId = keep; return string.Join(" ", o.ToArray());
    }
    public void WhileDemo() { Go(Macros); P.Macros.Add(new Macro { Name = "Пока", Nodes = new List<Node>() }); macro = P.Macros.Count - 1; mark = null; into = null; pickNode = null; foreach (var a in new[] { "own", "front" }) { var w = Node.Make("while"); w.Arg = a; w.Text = a == "front" ? "RainbowSix" : ""; var l = Node.Make("light"); l.Keys = new List<int> { 26, 4, 22, 7 }; w.Body.Add(l); P.Macros[macro].Nodes.Add(w); } Changed(); }
    static void Pump(int ms) { var f = new DispatcherFrame(); After(ms, () => f.Continue = false); Dispatcher.PushFrame(f); }
    /// Нажал, держу, отпустил: что сработало при коротком и при долгом нажатии.
    public string TestMulti(bool split) {
        Func<string, Macro> mk = c => new Macro { Nodes = new List<Node> { new Node { T = "light", Text = c, N = 2, Keys = new List<int> { 0 } } } }; var p = new Full { Macros = { mk("#ff0000"), mk("#00ff00"), mk("#0000ff") } }; p.Fix(); p.Binds["58"] = Bind.MultiCode(p.AddMulti(new Multi { Press = 0, Hold = 1, Release = 2, HoldMs = 80, Split = split })); p.Arm(); var c1 = p.Trig.Keys.First(); int led = Board.Keys.First(k => k.Hid == 58).Led; var dark = new Profile(); Func<string> see = () => { foreach (var x in players.Values) x.Join(500); return engine.Frame(dark, .01, false)[led].Hex(); };
        FireMulti(p, c1, true); string s = see(); FireMulti(p, c1, false); s += " " + see(); FireMulti(p, c1, true); see(); Pump(200); s += " " + see(); FireMulti(p, c1, false); s += " " + see(); engine.Unpaint(null); return s + " " + see();
    }
    public void MagDemo(IMemory k) { Model(3627); magNow = Magnets.Read(k); magRate = Magnets.Rate(k); P.Mag.Clear(); lock (gate) MagEdit(x => { x.On = .5; x.Rt = true; }); magSel.Clear(); magSel.Add("4"); magSel.Add("7"); SetPair(4, 7, true); Go(Mag); }
    public void MagCal() { deepest = new int[128]; deepest[MagBoard.Slots[4]] = 330; calib = 2; Draw(); calib = 0; } public bool OnlyWl() { Model(2759); bool ok = tab != Mag && !tabs.Children.OfType<Border>().Any(b => ((StackPanel)b.Child).Children.OfType<TextBlock>().Any(x => x.Text == "Магниты")); return ok; }
    public void ScreenDemo(string f) { Model(3627); Go(Scr); TakeClip(f); } public string Status(string s) { status.Text = s; return s; }
    public void EventsDemo() { Go(Events); if (AddGame()) P.Events.Last().Text = "RainbowSix"; foreach (var k in new[] { "open", "time", "idle" }) { var s = Signal.Make(k); s.Macro = 0; if (k == "open") s.Text = "steam"; P.Events.Add(s); } Changed(); }
    public void MultiDemo() { fn = false; Go(Keys); cat = 6; view.Chosen = Board.Keys.First(k => k.Hid == 60); P.Binds["60"] = Bind.MultiCode(P.AddMulti(new Multi { Press = 0, Hold = 1, Loop = true })); Changed(); }
    public void LightDemo() { Go(Macros); macro = P.Macros.Count - 1; mark = null; var n = Node.Make("light"); n.Keys = new List<int> { 26, 4, 22, 7 }; P.Macros[macro].Nodes.Insert(0, n); pickNode = n; Changed(); }
    public void Shape() { Go(Keys); P.Binds["2003"] = "3,0,205,0"; P.Binds["57"] = "0,0,0,0"; P.Binds["80"] = "0,224,225,22"; view.Chosen = Board.Knob[1]; Changed(); } public void OnFn() { fn = true; cat = 3; view.Chosen = Board.Keys.First(k => k.Hid == 5); Changed(); fn = true; Draw(); } public void Base1() { fn = false; cat = 0; }
    public void Bound() { P.Binds["59"] = "3,0,205,0"; P.Binds["60"] = "1,0,240,0"; P.Binds["61"] = "0,224,6,0"; Changed(); } public void Down(double y) { ((ScrollViewer)mid.Parent).ScrollToVerticalOffset(y); }
    public bool TestPaint() {
        P.Layers.Clear(); var f = Layer.Make("static"); f.Colors[0] = "#ff0000"; P.Layers.Add(f); P.Layers.Add(Layer.Make("wave")); Choose(f); brush = "#0000ff"; var a = Board.Keys.First(k => k.Hid == 4); Touch(a, -1, false); bool ok = P.Layers.Count == 2 && f.Paint["4"] == "#0000ff" && f.Colors[0] == "#ff0000" && aim == 1; Touch(a, -1, true); ok &= f.Paint.Count == 0;
        Choose(P.Layers[1]); Touch(a, -1, false); ok &= P.Layers.Count == 3 && P.Layers[2].Bare && chosen == P.Layers[2]; Choose(P.Layers[1]); Touch(Board.Keys.First(k => k.Hid == 5), -1, false); return ok && P.Layers.Count == 3 && P.Layers[2].Paint.Count == 2;
    }
    public void ShowFill(bool bare) { P.Layers.Clear(); var f = Layer.Make("static"); f.Colors[0] = "#1030ff"; f.Bare = bare; P.Layers.Add(Layer.Make("wave")); P.Layers.Add(f); foreach (var h in new[] { 26, 4, 22, 7 }) f.Paint[h.ToString()] = "#ff3000"; Choose(f); view.Leds = engine.Frame(P, 0, false); Draw(); }
    public bool TestPreset() { int n = data.Profiles.Count; string was = P.Name; Rename("  Мой  "); Changed(); bool ok = P.Name == "Мой"; Rename("   "); ok &= P.Name == "Мой"; RemovePreset(); ok &= data.Profiles.Count == n - 1 && data.Profiles.All(p => p.Name != "Мой"); Undo(); ok &= data.Profiles.Count == n && P.Name == "Мой"; Rename(was); Changed(); return ok && P.Name == was; }
    public bool TestUndo() { Save(); int n = P.Layers.Count; P.Layers.RemoveAt(0); Changed(); bool gone = P.Layers.Count == n - 1; Undo(); return gone && P.Layers.Count == n; }
    public bool TestDrop() { P.Macros.Clear(); for (int i = 0; i < 3; i++) P.Macros.Add(new Macro { Name = "М" + i, Steps = { new Step { Hid = 4, Down = true }, new Step { Hid = 4 } } }); P.Binds["5"] = "9,0,0,0"; P.Fn["6"] = "9,2,2,0"; DropMacro(0); bool ok = !P.Binds.ContainsKey("5") && P.Fn["6"] == "9,2,1,0" && P.Macros[1].Name == "М2"; P.Fn.Clear(); P.Binds["58"] = "9,0,0,0"; Draw(); return ok; }
    public bool TestSideDot() { Go(Sides); P.L = Layer.Strip("wave", "#ffffff"); Changed(); bool ok = !SideFresh && saveB.Visibility == Visibility.Visible; P.L = Layer.Strip("grad", "#ffffff"); Changed(); ok &= SideFresh && saveB.Visibility == Visibility.Visible; data.WrittenSide = SideState(); ok &= !SideFresh; return ok; }
    public bool TestMirror() { Go(Sides); P.L = Layer.Strip("wave", "#123456"); P.L.Random = false; Changed(); return P.R.Kind == "wave" && P.R.Colors[0] == "#123456" && P.R != P.L; }
    public void SideKind(string k) { P.L = Layer.Strip(k, brush); view.Side = SideColors(P, engine); Changed(); }
    public void Demo() {
        P.Layers.Clear(); P.Layers.Add(Layer.Make("static")); P.Layers.Add(Layer.Make("wheel")); P.Layers[1].CX = .3; P.Layers[1].Slide(2, .45); Choose(null); foreach (var h in new[] { 26, 4, 22, 7 }) PaintLayer().Paint[h.ToString()] = "#ffffff"; P.L = Layer.Strip("wave", "#ffffff"); engine.Sound.Volume = .6; P.Binds["58"] = "0,0,104,0";
        Choose(P.Layers[1]); view.Leds = engine.Frame(P, 1, false); view.Side = SideColors(P, engine); Draw();
    }
    public void Shot(string f) { var c = (FrameworkElement)Content; c.Measure(new Size(1200, 760)); c.Arrange(new Rect(0, 0, 1200, 760)); c.UpdateLayout(); var r = new RenderTargetBitmap(1236, 790, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(Look.Back, null, new Rect(0, 0, 1236, 790)); } r.Render(v); r.Render(c); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var s = File.Create(f)) e.Save(s); }
}

public static class Program {
    [STAThread] public static int Main(string[] a) {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        if (a.Length == 2 && a[0] == "--test") { try { Tests.All(a[1]); File.WriteAllText(Path.Combine(a[1], "test.txt"), "OK\r\n" + Tests.Log); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(a[1], "test.txt"), "FAIL\r\n" + Tests.Log + e); return 1; } }
        if (a.Length == 1 && a[0] == "--smoke") {                                 // настоящее окно без клавиатуры: пройтись по вкладкам и выйти
            var m = new Main(dir, false) { Smoke = true, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowActivated = false, ShowInTaskbar = false }; int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += (o, e) => { if (++n < 7) { if (n == 6) m.FaqDemo(5); else m.Go(n); if (n == 2) m.SideKind("static"); if (n == 4) m.SideKind("snake"); } else { t.Stop(); File.WriteAllText(Path.Combine(dir, "smoke.txt"), m.Report()); m.Bye(); } }; t.Start(); new Application().Run(m); return 0;
        }
        bool first; using (var one = new Mutex(true, "SkyfallStudio", out first)) {
            if (!first) {                                                       // та же версия: показать её окно; другая: попросить выйти и занять место
                bool same = false; var me = Process.GetCurrentProcess(); foreach (var p in Process.GetProcesses()) if (p.Id != me.Id && p.ProcessName == me.ProcessName) same = true;
                bool bye = a.Length == 1 && a[0] == "--quit"; global::Main.Call(same && !bye ? "SkyfallStudioShow" : "SkyfallStudioQuit"); if (same || bye) return 0;
                try { if (!one.WaitOne(8000)) { MessageBox.Show("Открыта другая версия Skyfall Studio. Закрой её и запусти эту ещё раз.", "Skyfall Studio"); return 0; } } catch (AbandonedMutexException) { }
            } else if (a.Length == 1 && a[0] == "--quit") return 0; new Application().Run(new Main(dir, false) { StartHidden = a.Length == 1 && a[0] == "--tray" }); GC.KeepAlive(one); } return 0;
    }
}
