// Макросы из блоков. Простые собираются в шаги и живут в клавиатуре, остальные выполняет программа.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

public class Step { public int Hid, Wait; public bool Down; }

/// Один блок. Какие поля нужны, зависит от вида.
public class Node {
    public string T = "wait", Code = "0,0,4,0", Text = "", Arg = ""; public int Ms = 30, Rnd, N = 1, X, Y; public bool Off, Show, Hold, Endless;
    public List<int> Keys = new List<int>(), Path = new List<int>(); public List<Node> Body = new List<Node>();                   // Path: тройки dx, dy, мс; Keys: какие клавиши красить, 0: та, что запустила макрос, пусто: все; N у цвета: 0 до конца макроса, 1 на Ms, 2 пока не вернут, 3 пока нажата клавиша макроса; Arg у «Пока»: own клавиша макроса, key клавиши из Code, open или front программа из Text
    public static readonly string[][] Kinds = {                                         // вид, название, значок, цвет, раздел
        new[]{"key","Нажать","\uE765","#f2c100","Клавиши и мышь"}, new[]{"down","Зажать","\uE74B","#f2c100","Клавиши и мышь"}, new[]{"up","Отпустить","\uE74A","#f2c100","Клавиши и мышь"}, new[]{"wheel","Колесо мыши","\uE962","#58c26a","Клавиши и мышь"}, new[]{"path","Движение мыши","\uE7C2","#58c26a","Клавиши и мышь"}, new[]{"goto","Курсор в точку","\uE81D","#58c26a","Клавиши и мышь"}, new[]{"text","Напечатать текст","\uE8D2","#b98cff","Клавиши и мышь"},
        new[]{"wait","Пауза","\uE916","#6fa8dc","Порядок"}, new[]{"loop","Цикл","\uE8EE","#e05ca0","Порядок"}, new[]{"while","Пока","\uE895","#e05ca0","Порядок"}, new[]{"ifwin","Если открыта программа","\uE8B2","#e05ca0","Порядок"}, new[]{"stop","Остановить макрос","\uE71A","#e5534b","Порядок"},
        new[]{"run","Открыть программу или файл","\uE8A7","#ff8a3d","Компьютер"}, new[]{"cmd","Команда консоли","\uE756","#ff8a3d","Компьютер"}, new[]{"light","Цвет клавиш","\uE790","#f2c100","Подсветка"}, new[]{"unlight","Вернуть обычный цвет","\uE7A7","#f2c100","Подсветка"}, new[]{"preset","Сменить пресет","\uE8AB","#4fc3c3","Подсветка"}, new[]{"picture","Картинка на экранчике","\uE7F4","#f2c100","Подсветка"} };
    public static string[] Kind(string t) { return Kinds.FirstOrDefault(k => k[0] == t); }
    public bool Box { get { return T == "loop" || T == "ifwin" || T == "while"; } }
    public static Node Make(string t) { return new Node { T = t, Ms = t == "wait" ? 100 : t == "path" ? 100 : t == "light" ? 400 : 30, N = t == "loop" ? 3 : t == "light" ? 0 : 1, Text = t == "light" ? "#ff0000" : "", Arg = t == "while" ? "own" : "", Keys = t == "light" ? new List<int> { 0 } : new List<int>() }; }
    public Node Copy() { var n = (Node)MemberwiseClone(); n.Path = new List<int>(Path); n.Keys = new List<int>(Keys); n.Body = Body.Select(b => b.Copy()).ToList(); return n; }
    public void Fix() { Code = Code ?? ""; Text = Text ?? ""; Arg = Arg ?? ""; Path = Path ?? new List<int>(); Keys = Keys ?? new List<int>(); Body = Body ?? new List<Node>(); foreach (var b in Body) if (b != null) b.Fix(); }
    /// Какие клавиши нажимает блок, по порядку. null: это не клавиша клавиатуры или мыши.
    public int[] Hids() { var c = Bind.Code(Code); return c == null || c[0] > 1 ? null : c.Skip(1).Where(x => x != 0).Select(x => (int)x).ToArray(); }
    public static int Count(List<Node> l) { return l.Sum(n => 1 + Count(n.Body)); }
    public bool Good(int depth) {
        if (Kind(T) == null || depth > 8 || Ms < 0 || Ms > 600000 || Rnd < 0 || Rnd > 600000 || N < -1000 || N > 100000 || Path.Count % 3 != 0 || Path.Count > 30000 || Text.Length > 4000 || Arg.Length > 4000 || !Box && Body.Count > 0 || Keys.Count > 120 || Keys.Any(h => h != 0 && !Board.Keys.Any(k => k.Hid == h))) return false; if (T == "picture" && (N < 1 || N > Tft.Places)) return false; if (T == "light" && !System.Text.RegularExpressions.Regex.IsMatch(Text, "^#[0-9a-fA-F]{6}$")) return false;
        if (T == "while" && (Array.IndexOf(new[] { "own", "key", "open", "front" }, Arg) < 0 || Arg == "key" && (Hids() == null || Hids().Length == 0))) return false;
        if ((T == "key" || T == "down" || T == "up") && (Code == Bind.Off || Bind.MacroIndex(Code) >= 0 || !Bind.Valid(Code))) return false; return Body.All(b => b != null && b.Good(depth + 1));
    }
    /// Запуск программ из чужого файла выключаем: пусть человек сначала посмотрит.
    public static void Disarm(List<Node> l) { foreach (var n in l) { if (n.T == "run" || n.T == "cmd" || n.T == "picture") n.Off = true; Disarm(n.Body); } }
}

public class Macro {
    public const int Max = 50, Slots = 20;
    public string Name = "Макрос"; public int Repeat = 1; public List<Step> Steps = new List<Step>(); public List<Node> Nodes;       // Steps: то же для клавиатуры, пусто, если она так не умеет
    /// Как в клавиатуре: число повторов, потом события. Короткая пауза в одном байте, длинная или нулевая в двух отдельных.
    public byte[] Bytes() {
        var o = new List<byte> { (byte)(Repeat & 255), (byte)(Repeat >> 8) };
        foreach (var s in Steps) { int d = s.Down ? 128 : 0; o.Add((byte)s.Hid); if (s.Wait > 0 && s.Wait < 128) o.Add((byte)(d | s.Wait)); else { o.Add((byte)d); o.Add((byte)(s.Wait & 255)); o.Add((byte)(s.Wait >> 8)); } }
        return o.ToArray();
    }
    /// Годится ли для памяти клавиатуры.
    public bool Good() { return Name != null && Steps != null && Steps.Count > 0 && Steps.Count <= Max && Repeat >= 1 && Repeat <= 1000 && Steps.All(s => s != null && (s.Hid >= 4 && s.Hid <= 231 || s.Hid >= 240 && s.Hid <= 244) && s.Wait >= 0 && s.Wait <= 60000) && Paired(Steps); }
    public bool Valid() { return Name != null && Repeat >= 1 && Repeat <= 1000 && Nodes != null && Node.Count(Nodes) <= 2000 && Nodes.All(n => n != null && n.Good(0)); }
    /// Каждая нажатая клавиша должна быть отпущена, иначе она залипнет.
    static bool Paired(List<Step> l) { var d = new HashSet<int>(); foreach (var s in l) if (s.Down ? !d.Add(s.Hid) : !d.Remove(s.Hid)) return false; return d.Count == 0; }
    /// Из памяти клавиатуры. null: пусто или непонятно.
    public static Macro Parse(byte[] b) { var m = new Macro { Repeat = Math.Max(1, b[0] | b[1] << 8) }; for (int i = 2; i + 3 < b.Length && b[i] != 0;) { var s = new Step { Hid = b[i], Down = b[i + 1] >= 128, Wait = b[i + 1] & 127 }; if (s.Wait > 0) i += 2; else { s.Wait = b[i + 2] | b[i + 3] << 8; i += 4; } m.Steps.Add(s); } return m.Good() ? m : null; }

    static string One(int hid) { return hid >= 240 ? "1,0," + hid + ",0" : "0,0," + hid + ",0"; }
    /// Старый макрос из шагов превращается в блоки.
    public void Fix() {
        Steps = Steps ?? new List<Step>(); if (Nodes != null) { foreach (var n in Nodes) if (n != null) n.Fix(); return; } Nodes = new List<Node>();
        for (int i = 0; i < Steps.Count; i++) { var s = Steps[i]; int w = s.Wait; if (s.Down && i + 1 < Steps.Count && !Steps[i + 1].Down && Steps[i + 1].Hid == s.Hid) { Nodes.Add(new Node { T = "key", Code = One(s.Hid), Ms = s.Wait }); w = Steps[++i].Wait; } else Nodes.Add(new Node { T = s.Down ? "down" : "up", Code = One(s.Hid) }); if (w > 0) Nodes.Add(new Node { T = "wait", Ms = w }); }
    }
    /// Пересобрать шаги для клавиатуры. Возвращает, почему не вышло; null: макрос живёт в клавиатуре.
    public string Sync() {
        Fix(); var l = new List<Step>(); string why = Flat(Nodes, l); if (why == null && l.Count == 0) why = "в нём нет нажатий"; if (why == null && l.Count > Max) why = "в клавиатуру помещается " + Max + " событий, здесь " + l.Count; if (why == null && !Paired(l)) why = "какая-то клавиша зажата и не отпущена"; if (why == null && l.Any(s => s.Wait > 60000)) why = "пауза длиннее минуты";
        Steps = why == null ? l : new List<Step>(); return why;
    }
    static string Flat(List<Node> nodes, List<Step> to) {
        foreach (var n in nodes) {
            if (n.Off) continue; if (to.Count > 2000) return "он слишком длинный"; var h = n.T == "key" || n.T == "down" || n.T == "up" ? n.Hids() : null;
            if (h != null) { if (n.T != "up") for (int i = 0; i < h.Length; i++) to.Add(new Step { Hid = h[i], Down = true, Wait = n.T == "key" && i == h.Length - 1 ? n.Ms : 0 }); if (n.T != "down") foreach (int x in h.Reverse()) to.Add(new Step { Hid = x }); }
            else if (n.T == "wait" && n.Rnd == 0) { if (to.Count == 0) return "он начинается с паузы"; to[to.Count - 1].Wait += n.Ms; }
            else if (n.T == "loop" && !n.Endless) { for (int i = 0; i < n.N; i++) { string w = Flat(n.Body, to); if (w != null) return w; } }
            else return "есть блок «" + Node.Kind(n.T)[1] + "»" + (n.T == "wait" ? " со случайной длиной" : n.T == "loop" ? " без конца" : "");
        }
        return null;
    }
    /// Только цвет и порядок: такой макрос можно спокойно запустить заново, если его поправили.
    public bool Calm() { Func<List<Node>, bool> f = null; f = l => l.All(n => (n.T == "light" || n.T == "unlight" || n.T == "wait" || n.Box) && f(n.Body)); return f(Nodes); }
    /// Красит только «клавишу макроса». У события такой клавиши нет, и ничего не загорится.
    public bool NoKeys() { Func<List<Node>, bool> f = null; f = l => l.Any(n => !n.Off && (n.T == "light" && n.Keys.Count == 1 && n.Keys[0] == 0 || f(n.Body))); return f(Nodes); }
    public bool InBoard { get { return Steps.Count > 0; } }
    public bool HasEndless() { Func<List<Node>, bool> f = null; f = l => l.Any(n => !n.Off && (n.T == "loop" && n.Endless || n.T == "while" || f(n.Body))); return f(Nodes); }
}

/// Одно записанное событие.
public class Take { public int At, Hid, X, Y; public bool Down; public char Kind = 'k'; }       // k клавиша или кнопка, m движение, w колесо
public static class Recorder {
    static Node Wait(int ms) { return new Node { T = "wait", Ms = ms }; }
    static string One(int hid) { return hid >= 240 ? "1,0," + hid + ",0" : "0,0," + hid + ",0"; }
    /// Из событий делает блоки. Нажал и сразу отпустил: один блок. Движение подряд: один блок с точками раз в 8 мс.
    public static List<Node> Build(List<Take> t, bool waits) {
        var o = new List<Node>(); int last = t.Count > 0 ? t[0].At : 0; Action<int> gap = at => { int ms = at - last; if (o.Count > 0 && (waits ? ms > 0 : true)) o.Add(Wait(waits ? ms : 20)); };
        for (int i = 0; i < t.Count; i++) {
            var x = t[i];
            if (x.Kind == 'm') {
                gap(x.At); var n = Node.Make("path"); int dx = 0, dy = 0, from = x.At; for (; i < t.Count && t[i].Kind == 'm'; i++) { if (t[i].At - from >= 8 && (dx != 0 || dy != 0)) { n.Path.AddRange(new[] { dx, dy, t[i].At - from }); dx = dy = 0; from = t[i].At; if (n.Path.Count >= 29997) break; } dx += t[i].X; dy += t[i].Y; last = t[i].At; }
                i--; if (dx != 0 || dy != 0) n.Path.AddRange(new[] { dx, dy, Math.Max(1, last - from) }); if (n.Path.Count > 0) o.Add(n); continue;
            }
            if (x.Kind == 'w') { var p = o.LastOrDefault(); if (p != null && p.T == "wheel" && x.At - last < 90 && Math.Sign(p.N) == Math.Sign(x.Y)) p.N += x.Y; else { gap(x.At); o.Add(new Node { T = "wheel", N = x.Y }); } last = x.At; continue; }
            gap(x.At); last = x.At; if (x.Down && i + 1 < t.Count && t[i + 1].Kind == 'k' && !t[i + 1].Down && t[i + 1].Hid == x.Hid) { i++; o.Add(new Node { T = "key", Code = One(x.Hid), Ms = waits ? Math.Max(1, t[i].At - x.At) : 30 }); last = t[i].At; } else o.Add(new Node { T = x.Down ? "down" : "up", Code = One(x.Hid) });
        }
        return o;
    }
}

/// Нажатия и мышь от имени программы. Клавиши идут скан-кодами, их понимают и игры.
public static class Send {
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct In { [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Vk; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public int KFlags; [FieldOffset(8)] public int X; [FieldOffset(12)] public int Y; [FieldOffset(16)] public int Data; [FieldOffset(20)] public int MFlags; }
    [DllImport("user32.dll")] static extern int SendInput(int n, In[] i, int size); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [StructLayout(LayoutKind.Sequential)] public struct Pt { public int X, Y; } [DllImport("user32.dll")] public static extern bool GetCursorPos(out Pt p);
    static readonly Dictionary<int, int> Scans = Make(); static Dictionary<int, int> Make() { var d = new Dictionary<int, int>(); foreach (bool ext in new[] { false, true }) for (int s = 1; s < 0x80; s++) { int h = Main.Hid(s, ext); if (h != 0 && !d.ContainsKey(h)) d[h] = s | (ext ? 0x100 : 0); } return d; }
    public static bool Knows(int hid) { return hid >= 240 && hid <= 244 || hid == 72 || Scans.ContainsKey(hid); }
    static readonly Dictionary<int, int> Consumer = new Dictionary<int, int> { { 0xCD, 0xB3 }, { 0xB5, 0xB0 }, { 0xB6, 0xB1 }, { 0xB7, 0xB2 }, { 0xE9, 0xAF }, { 0xEA, 0xAE }, { 0xE2, 0xAD }, { 0x192, 0xB7 }, { 0x18A, 0xB4 }, { 0x183, 0xB5 }, { 0x223, 0xAC }, { 0x224, 0xA6 }, { 0x225, 0xA7 }, { 0x227, 0xA8 }, { 0x221, 0xAA } };
    static void One(In i) { Pc.Own = Environment.TickCount; SendInput(1, new[] { i }, 40); }
    public static void Key(int hid, bool down) {
        int s; if (hid >= 240) { int n = hid - 240; One(new In { Type = 0, MFlags = n > 2 ? (down ? 0x80 : 0x100) : new[] { 2, 8, 0x20 }[n] << (down ? 0 : 1), Data = n > 2 ? n - 2 : 0 }); return; }
        if (hid == 72) { One(new In { Type = 1, Vk = 0x13, KFlags = down ? 0 : 2 }); return; } if (Scans.TryGetValue(hid, out s)) One(new In { Type = 1, Scan = (ushort)(s & 255), KFlags = 8 | (s >> 8) | (down ? 0 : 2) });
    }
    public static void Media(int use, bool down) { int v; if (Consumer.TryGetValue(use, out v)) One(new In { Type = 1, Vk = (ushort)v, KFlags = 1 | (down ? 0 : 2) }); }
    public static void Move(int x, int y) { One(new In { Type = 0, X = x, Y = y, MFlags = 1 }); }
    public static void Wheel(int n) { One(new In { Type = 0, Data = n * 120, MFlags = 0x800 }); }
}

/// Выполняет макрос в своём потоке. Остановленный макрос отпускает всё, что зажал.
public class Player {
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int n); [DllImport("winmm.dll")] static extern int timeEndPeriod(int n);
    class Halt : Exception { }
    readonly ManualResetEvent halt = new ManualResetEvent(false); readonly List<string> held = new List<string>(); readonly Random rnd = new Random(); Thread th;
    public string Dir = ""; public Action<string> Preset = s => { }, Fail = s => { }; public Func<string> Front = () => ""; public int[] Origin = new int[0]; public Action<int[], Rgb, int> Light = (k, c, ms) => { }; public Action<int[]> Dim = k => { }; public Action<string, int> Picture = (f, p) => { }; readonly HashSet<Node> lit = new HashSet<Node>(); public bool Keep; public Func<bool> Own = () => false; public Func<int, bool> Down = h => false; public Func<string, bool> Open = s => false; public Action<string> Sink;       // Sink: для проверок, вместо настоящих действий; Keep: после последнего блока не заканчивать, пока не остановят; Own: нажата ли клавиша макроса
    public bool Alive { get { return th != null && th.IsAlive; } }
    public void Stop() { halt.Set(); } public void Join(int ms) { if (th != null) th.Join(ms); }
    /// times: сколько раз, 0: пока не остановят.
    public void Start(List<Node> nodes, int times) {
        var copy = nodes.Select(n => n.Copy()).ToList(); th = new Thread(() => {
            timeBeginPeriod(1); try { for (int i = 0; times == 0 || i < times; i++) { Do(copy); Sleep(1); } if (Keep) halt.WaitOne(); else while (lit.Any(n => n.N == 3) && Own()) Sleep(1); } catch (Halt) { } catch (Exception e) { Fail(e.Message); } finally { for (int i = held.Count - 1; i >= 0; i--) Press(held[i], false); foreach (var n in lit) Dim(Who(n)); timeEndPeriod(1); }
        }) { IsBackground = true }; th.Start();
    }
    void Sleep(int ms) { if (Sink != null) { if (ms > 1) Sink("p" + ms); ms = Math.Min(ms, 1); } if (halt.WaitOne(ms)) throw new Halt(); }
    void Press(string code, bool down) {
        if (Sink != null) { Sink((down ? "+" : "-") + Bind.Name(code)); return; } var c = Bind.Code(code); if (c[0] == 3) { Send.Media(c[2] | c[3] << 8, down); return; } var h = c.Skip(1).Where(x => x != 0).Select(x => (int)x); foreach (int x in down ? h : h.Reverse()) { Send.Key(x, down); Thread.Sleep(1); }
    }
    void Hold(string code, bool down) { if (down) held.Add(code); else held.Remove(code); Press(code, down); }
    public static string Full(string dir, string path) { path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')); return path.Contains("://") || System.IO.Path.IsPathRooted(path) || !File.Exists(System.IO.Path.Combine(dir, path)) ? path : System.IO.Path.Combine(dir, path); }
    void Do(List<Node> l) {
        foreach (var n in l) {
            if (n.Off) continue; if (halt.WaitOne(0)) throw new Halt();
            switch (n.T) {
                case "key": Hold(n.Code, true); Sleep(Math.Max(1, n.Ms)); Hold(n.Code, false); break;
                case "down": Hold(n.Code, true); break;
                case "up": Hold(n.Code, false); break;
                case "wait": Sleep(n.Ms + (n.Rnd > 0 ? rnd.Next(n.Rnd + 1) : 0)); break;
                case "wheel": for (int i = 0; i < Math.Abs(n.N); i++) { if (Sink != null) Sink("колесо" + Math.Sign(n.N)); else Send.Wheel(Math.Sign(n.N)); Sleep(8); } break;
                case "path": double k = 100.0 / Math.Max(5, n.Ms); var w = Stopwatch.StartNew(); double due = 0; for (int i = 0; i + 2 < n.Path.Count; i += 3) { if (Sink != null) Sink("м" + n.Path[i] + "," + n.Path[i + 1]); else Send.Move(n.Path[i], n.Path[i + 1]); due += n.Path[i + 2] * k; if (Sink != null) Sleep(0); else Sleep(Math.Max(0, (int)(due - w.ElapsedMilliseconds))); } break;
                case "goto": if (Sink != null) Sink("точка" + n.X + "," + n.Y); else Send.SetCursorPos(n.X, n.Y); Sleep(5); break;
                case "text": if (Sink != null) Sink("т:" + n.Text); else foreach (char c in n.Text.Replace("\r", "")) { if (c == '\n') { Send.Key(40, true); Sleep(15); Send.Key(40, false); } else Pc.Type(c.ToString()); Sleep(4); } break;
                case "loop": for (int i = 0; n.Endless || i < n.N; i++) { Do(n.Body); Sleep(1); } break;
                case "while": n.Y = 0; while (True(n)) { Do(n.Body); Sleep(1); if (Sink == null) Sleep(9); } break;
                case "ifwin": if (string.Equals(Front(), System.IO.Path.GetFileNameWithoutExtension(n.Text.Trim()), StringComparison.OrdinalIgnoreCase)) Do(n.Body); break;
                case "light": var who = Who(n); if (who != null && who.Length == 0) break; Light(who, Rgb.Parse(n.Text), n.N == 1 ? Math.Max(20, n.Ms) : 0); if (n.N == 0 || n.N == 3 || Keep && n.N == 2) lit.Add(n); break;
                case "unlight": Dim(Who(n)); break;
                case "preset": Preset(n.Text); break;
                case "picture": if (n.Text.Trim() == "") break; if (Sink != null) { Sink("picture:" + n.Text + ":" + n.N); break; } Picture(n.Text.Trim(), n.N - 1); break;
                case "stop": throw new Halt();
                case "run": case "cmd": if (n.Text.Trim() == "") break; if (Sink != null) { Sink(n.T + ":" + n.Text); break; } Launch(n); break;
            }
        }
    }
    /// Условие блока «Пока». На программы смотрим пять раз в секунду, X и Y у этого блока свободны: там время и ответ.
    bool True(Node n) {
        if (n.Arg == "own") return Own(); if (n.Arg == "key") return n.Hids().All(h => Down(h)); string a = Signal.Exe(n.Text); if (a == "") return false;
        if (n.Y == 0 || unchecked(Environment.TickCount - n.X) > 200) { n.X = Environment.TickCount; n.Y = (n.Arg == "open" ? Open(a) : string.Equals(Front(), a, StringComparison.OrdinalIgnoreCase)) ? 1 : 2; } return n.Y == 1;
    }
    /// null: вся клавиатура. 0 в списке: клавиша, с которой запустили.
    int[] Who(Node n) { return n.Keys.Count == 0 ? null : n.Keys.SelectMany(k => k == 0 ? Origin : new[] { k }).Distinct().ToArray(); }
    void Launch(Node n) {
        ProcessStartInfo s; if (n.T == "cmd") s = new ProcessStartInfo("cmd.exe", (n.Show && !n.Hold ? "/k " : "/c ") + "\"" + n.Text + "\"") { UseShellExecute = false, CreateNoWindow = !n.Show, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
        else { string f = Full(Dir, n.Text); s = new ProcessStartInfo(f, n.Arg) { UseShellExecute = true }; if (File.Exists(f)) s.WorkingDirectory = System.IO.Path.GetDirectoryName(f); }
        using (var p = Process.Start(s)) if (n.Hold && p != null) while (!p.WaitForExit(50)) if (halt.WaitOne(0)) throw new Halt();
    }
}
