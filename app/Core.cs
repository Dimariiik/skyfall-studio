// Связь с клавиатурой, звук, экран, нажатия и расчёт эффектов.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

public class Key {
    public int Hid, Led; readonly int slot; public string Name; public double X, Y, W, H;
    public Key(int hid, int led, int slot, string name, double x, double y, double w, double h) { Hid = hid; Led = led; this.slot = slot; Name = name; X = x; Y = y; W = w; H = h; }
    public int Slot { get { return Board.Mag ? MagBoard.Slots[Hid] : slot; } }
    public double CX { get { return (X + W / 2) / 794; } }
    public double CY { get { return (Y + H / 2) / 291; } }
}

public struct Rgb {
    public double R, G, B;
    public Rgb(double r, double g, double b) { R = r; G = g; B = b; }
    public static Rgb Mix(Rgb a, Rgb b, double k) { return new Rgb(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k); }
    public static Rgb Hue(double h) {
        h = (h - Math.Floor(h)) * 6; double x = 1 - Math.Abs(h % 2 - 1);
        switch ((int)h) { case 0: return new Rgb(1, x, 0); case 1: return new Rgb(x, 1, 0); case 2: return new Rgb(0, 1, x); case 3: return new Rgb(0, x, 1); case 4: return new Rgb(x, 0, 1); default: return new Rgb(1, 0, x); }
    }
    public static Rgb Parse(string s) { int v = Convert.ToInt32(s.TrimStart('#'), 16); return new Rgb((v >> 16) / 255.0, (v >> 8 & 255) / 255.0, (v & 255) / 255.0); }
    public static byte Byte(double v) { return (byte)Math.Round(Math.Max(0, Math.Min(1, v)) * 255); }
    public string Hex() { return string.Format("#{0:x2}{1:x2}{2:x2}", Byte(R), Byte(G), Byte(B)); }
}

// ---------------------------------------------------------------- клавиатура

public interface ILink { bool Send(byte[] report); string Name { get; } }

/// Живые цвета: команда 0x0F. В память клавиатуры она не пишет, других команд здесь нет.
public static class Live {
    public const int Leds = 126; const double Floor = .15;
    /// Ниже 14% светодиоды гаснут совсем. Поэтому всё, что не чёрное, поднимаем выше этого порога, оттенок не меняется.
    public static Rgb[] Visible(Rgb[] c) { var o = new Rgb[c.Length]; for (int i = 0; i < c.Length; i++) { double m = Math.Max(c[i].R, Math.Max(c[i].G, c[i].B)); if (m < .006) continue; double k = (Floor + (1 - Floor) * Math.Min(1, m)) / m; o[i] = new Rgb(c[i].R * k, c[i].G * k, c[i].B * k); } return o; }
    public static List<byte[]> Packets(Rgb[] c) {
        var raw = new byte[Leds * 3];
        for (int i = 0; i < Leds; i++) { raw[i * 3] = Rgb.Byte(c[i].R); raw[i * 3 + 1] = Rgb.Byte(c[i].G); raw[i * 3 + 2] = Rgb.Byte(c[i].B); }
        var o = new List<byte[]>(); int n = (raw.Length + 55) / 56;
        for (int p = 0; p < n; p++) {
            var d = new byte[65]; d[1] = 0x0F; d[2] = 1; d[3] = (byte)p; d[4] = 56; d[5] = (byte)(p == n - 1 ? 1 : 0);
            int sum = 0; for (int i = 1; i < 8; i++) sum += d[i]; d[8] = (byte)(255 - (sum & 255));
            Array.Copy(raw, p * 56, d, 9, Math.Min(56, raw.Length - p * 56)); o.Add(d);
        }
        return o;
    }
}

public class UsbKeyboard : IMemory {
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
    [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n);
    [StructLayout(LayoutKind.Sequential)] struct Iface { public int cb; public Guid g; public int f; public IntPtr r; }
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, int f);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr h, IntPtr d, ref Guid g, int i, ref Iface x);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr h, ref Iface x, IntPtr p, int n, out int need, IntPtr d);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string n, uint a, int s, IntPtr q, int c, int f, IntPtr t);
    readonly SafeFileHandle h; public int Id; public bool Lives; readonly Func<byte[], bool> put; readonly Func<byte[]> take;
    /// Без провода говорим с донглом: он передаёт команды клавиатуре и сам отвечает, можно ли слать и готов ли ответ.
    public readonly bool Air; public int Battery; byte[] state = new byte[64]; public static int Pause = 1; [DllImport("winmm.dll")] public static extern int timeBeginPeriod(int ms); [DllImport("winmm.dll")] public static extern int timeEndPeriod(int ms);
    UsbKeyboard(SafeFileHandle x, bool air) { h = x; Air = air; put = r => HidD_SetFeature(h, r, 65); take = () => { var a = new byte[65]; return HidD_GetFeature(h, a, 65) ? a : null; }; }
    public UsbKeyboard(Func<byte[], bool> set, Func<byte[]> get, bool air) { put = set; take = get; Air = air; }
    public string Name { get { return Board.Title + (Air ? ", без провода" : ", по кабелю"); } }
    static byte[] Short(byte a, byte b) { var r = new byte[65]; r[1] = a; r[2] = b; return r; }
    /// Состояние донгла: 1 ответ готов, 2 заряд, 4 ноль значит клавиатура на связи, 6 можно слать.
    bool State() { if (!put(Short(0xF7, 0))) return false; var a = take(); if (a == null) return false; state = a; Battery = a[2]; return true; }
    public bool Online { get { return State() && state[4] == 0; } }
    bool Wait(int at, int ms) { var w = System.Diagnostics.Stopwatch.StartNew(); do { if (State() && state[4] == 0 && state[at] == 1) return true; } while (w.ElapsedMilliseconds < ms); return false; }
    public bool Send(byte[] r) { return Air ? Wait(6, 400) && put(r) : put(r); }
    /// Один ответ без проверки повтором: для того, что всё время меняется.
    public byte[] Peek(params byte[] c) { if (c[0] != 0xE5 || Air) throw new ArgumentException("не команда чтения"); Thread.Sleep(2); if (!Send(Memory.Pack(c, null, false))) throw new System.IO.IOException("клавиатура не отвечает"); Thread.Sleep(3); var a = take(); if (a == null) throw new System.IO.IOException("клавиатура не отвечает"); var o = new byte[64]; Array.Copy(a, 1, o, 0, 64); return o; }
    /// Подготовка места на экране: посылается ровно один раз за вызов, повторять её как чтение нельзя.
    public byte[] Once(byte[] d) { if (Air || !Board.Mag || d[1] != 0xA5) throw new ArgumentException("не подготовка экрана"); Thread.Sleep(10); if (!Send(d)) throw new System.IO.IOException("клавиатура не отвечает"); Thread.Sleep(100); var a = take(); if (a == null) throw new System.IO.IOException("клавиатура не отвечает"); return a.Skip(1).ToArray(); }
    /// Ответы этих команд начинаются с их же номера, остальные присылают голые данные.
    static bool Echo(byte c) { return c < 0x8A || c == 0x8F || c == 0xE6; }
    byte[] Answer(byte[] c) {
        if (!Air) { Thread.Sleep(12); if (!Send(Memory.Pack(c, null, false))) return null; Thread.Sleep(12); return take(); }
        put(Short(0xF6, 10)); Thread.Sleep(5 * Pause); if (!Send(Memory.Pack(c, null, false)) || !Wait(1, 600)) return null; var was = state; put(Short(0xFC, 0)); Thread.Sleep(10 * Pause); var a = take(); return a == null || a.SequenceEqual(was) || Echo(c[0]) && a[1] != c[0] ? new byte[0] : a;
    }
    /// Ответ принимаем, только если он пришёл одинаковым два раза подряд.
    public byte[] Ask(params byte[] c) {
        if ((c[0] < 0x80 || c[0] > 0x97) && !(Board.Mag && (c[0] == 0xE5 || c[0] == 0xE6 || c[0] == 0xBC))) throw new ArgumentException("не команда чтения"); byte[] old = null;
        for (int t = 0; t < (Air ? 12 : 8); t++) { var a = Answer(c); if (a == null) break; if (a.Length == 0) continue; if (old != null && a.SequenceEqual(old)) { var o = new byte[64]; Array.Copy(a, 1, o, 0, 64); return o; } old = a; }
        throw new System.IO.IOException(Air ? "клавиатура не отвечает через донгл" : "клавиатура не отвечает");
    }

    // ---- живые цвета без провода
    readonly byte[][] shown = new byte[7][]; readonly double[] sentAt = new double[7];
    /// Какие части ушли в последний раз.
    public readonly List<int> Rows = new List<int>();
    /// Отправить одну часть картинки, ту, что сильнее всех отличается от показанной и дольше ждёт. В посылке стоит отметка «показывай»: без неё клавиатура новое не покажет (проверено глазами на настоящей).
    /// Так нажатие не ждёт, пока уйдёт устаревший кадр. Мелкие шаги затухания копятся, чтобы не забивать канал. Если всё показано, изредка повторяет старое на случай потери. Возвращает, сколько посылок ушло.
    public int Step(List<byte[]> now, double at) {
        Rows.Clear(); var score = new double[7]; bool first = shown.Any(x => x == null);
        for (int i = 0; i < 7; i++) {
            double wait = at - sentAt[i]; if (shown[i] == null) { score[i] = 1e9 - i; continue; } int diff = 0, peak = 0; for (int q = 9; q < 65; q++) { int x = Math.Abs(now[i][q] - shown[i][q]); diff += x; peak = Math.Max(peak, x); }
            score[i] = diff == 0 ? wait > 3 ? .001 * wait : 0 : peak < 48 && wait < .25 ? 0 : diff * (1 + 8 * wait);
        }
        var order = Enumerable.Range(0, 7).Where(i => score[i] > 0).OrderByDescending(i => score[i]).ToList(); if (order.Count == 0) return 0;
        foreach (int i in order.Take(first ? 7 : 1)) Put(now, i, at); return Rows.Count;
    }
    /// Та же посылка, но клавиатура покажет её сразу.
    public static byte[] Showing(byte[] d) { var o = (byte[])d.Clone(); o[5] = 1; int sum = 0; for (int i = 1; i < 8; i++) sum += o[i]; o[8] = (byte)(255 - (sum & 255)); return o; }
    void Put(List<byte[]> now, int i, double at) { var d = Showing(now[i]); if (!Send(d) && !Send(d)) throw new System.IO.IOException(State() && state[4] != 0 ? "Клавиатура уснула" : "связь через донгл прервалась"); shown[i] = now[i]; sentAt[i] = at; Rows.Add(i); }
    public void Close() { if (h != null) h.Close(); }

    public const string Wl = "pid_1813", Mag = "pid_1803"; public static volatile int Stranger; public static volatile bool Both, Asleep;
    /// Донглы HATOR: у обычных клавиатур и у магнитных. Какая клавиатура за донглом, узнаём по её номеру.
    static readonly string[] Sticks = { "pid_1807", "pid_1804", "pid_1810" }; static readonly int[] KnownWl = { 2759, 3045 };
    public static bool Cable { get { return Paths().Any(x => x.Contains(Wl) || x.Contains(Mag)); } }
    /// Находит клавиатуру и спрашивает номер модели. first: какую взять, если подключены обе. Незнакомую магнитную не трогает, только запоминает её номер.
    public static UsbKeyboard Find(bool first = false) {
        var all = Paths(); bool wl = all.Any(x => x.Contains(Wl)), mag = all.Any(x => x.Contains(Mag)); Both = wl && mag; Stranger = 0; Asleep = false;
        foreach (var path in all.Where(x => x.Contains(Wl) || x.Contains(Mag)).OrderBy(x => x.Contains(Mag) == first ? 0 : 1)) {
            var f = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (f.IsInvalid) continue;
            bool isMag = path.Contains(Mag), lives; int id = Ident(() => { var q = new byte[65]; q[1] = 0x8F; q[8] = 255 - 0x8F; Thread.Sleep(12); if (!HidD_SetFeature(f, q, 65)) return null; Thread.Sleep(12); var a = new byte[65]; return HidD_GetFeature(f, a, 65) ? a : new byte[65]; }, isMag, out lives);
            if (id > 0) return new UsbKeyboard(f, false) { Id = id, Lives = lives }; if (id < 0) Stranger = -id;
            f.Close();
        }
        if (!wl && !mag) foreach (var path in all.Where(x => Sticks.Any(x.Contains))) {
            var f = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (f.IsInvalid) continue; var k = new UsbKeyboard(f, true); if (k.Meet()) return k; f.Close();
        }
        return null;
    }
    /// Какая это клавиатура и умеет ли она живые цвета. Первые ответы бывают от прошлой команды, поэтому «не умеет» верим только после двенадцати попыток. Меньше нуля: незнакомая магнитная, 0: не ответила.
    public static int Ident(Func<byte[]> ask, bool mag, out bool lives) {
        lives = false; int seen = 0, odd = 0, busy = 0; for (int t = 0; t < 12; t++) {
            var a = ask(); if (a == null) { if (++busy > 4) break; Thread.Sleep(15); continue; } if (a[1] != 0x8F) continue; int id = a[2] | a[3] << 8 | a[4] << 16 | a[5] << 24; bool known = mag ? Board.KnownMag(id) : Array.IndexOf(KnownWl, id) >= 0; if (!known && mag) { odd = id; continue; }
            if (a[12] == 1) { lives = true; return id; } if (known) seen = id;
        }
        return seen != 0 ? seen : -odd;
    }
    /// Познакомиться с клавиатурой за донглом. false: спит, выключена или незнакомая.
    public bool Meet() {
        if (!Online) { Asleep = true; return false; } byte[] a; try { a = Ask(0x8F); } catch (System.IO.IOException) { Asleep = true; return false; }
        Id = a[1] | a[2] << 8 | a[3] << 16 | a[4] << 24; Lives = a[11] == 1; if (Board.KnownMag(Id) || Array.IndexOf(KnownWl, Id) >= 0) return true; Stranger = Id; return false;
    }
    static List<string> Paths() {
        var found = new List<string>();
        Guid g; HidD_GetHidGuid(out g); var s = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
        try {
            var x = new Iface(); x.cb = Marshal.SizeOf(typeof(Iface));
            for (int i = 0; SetupDiEnumDeviceInterfaces(s, IntPtr.Zero, ref g, i, ref x); i++) {
                int n, k; SetupDiGetDeviceInterfaceDetail(s, ref x, IntPtr.Zero, 0, out n, IntPtr.Zero);
                var b = Marshal.AllocHGlobal(n); string path;
                try { Marshal.WriteInt32(b, IntPtr.Size == 8 ? 8 : 6); if (!SetupDiGetDeviceInterfaceDetail(s, ref x, b, n, out k, IntPtr.Zero)) continue; path = Marshal.PtrToStringUni(new IntPtr(b.ToInt64() + 4)); }
                finally { Marshal.FreeHGlobal(b); }
                path = path.ToLowerInvariant(); if (path.Contains("vid_379a&" + Wl + "&mi_02") || path.Contains("vid_379a&" + Mag + "&mi_02") || Sticks.Any(y => path.Contains("vid_379a&" + y + "&mi_02"))) found.Add(path);
            }
        } finally { SetupDiDestroyDeviceInfoList(s); }
        return found;
    }
}

// ---------------------------------------------------------------- звук

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMEnum { }
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMEnum { int a(); [PreserveSig] int GetDefault(int flow, int role, out IMMDev d); }
[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDev { [PreserveSig] int Activate(ref Guid g, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); int b(); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string s); }
[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMeter { [PreserveSig] int GetPeak(out float f); }
[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume { int a(); int b(); int c(); int d(); int e(); int f(); [PreserveSig] int GetLevel(out float v); int g(); int h(); int i(); int j(); int k(); [PreserveSig] int GetMute(out bool m); }
[Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IClient { [PreserveSig] int Init(int mode, int flags, long dur, long per, IntPtr fmt, IntPtr s); int b(); int c(); int d(); int e(); [PreserveSig] int GetMix(out IntPtr f); int g(); [PreserveSig] int Start(); [PreserveSig] int Stop(); int j(); int k(); [PreserveSig] int GetService(ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICapture { [PreserveSig] int GetBuffer(out IntPtr p, out int n, out int f, IntPtr a, IntPtr b); [PreserveSig] int Release(int n); [PreserveSig] int Next(out int n); }

/// Громкость Windows, уровень звука и спектр того, что играет сейчас.
public class Sound {
    public const int Bands = 15;
    public double Volume, Level; public bool Mute; public readonly double[] Spectrum = new double[Bands];
    IMeter meter; IVolume vol; IClient client; ICapture cap; int ch = 2, rate = 48000; bool floats; string id; DateTime check = DateTime.MinValue;
    readonly float[] ring = new float[2048]; int pos;

    void Open() {
        check = DateTime.UtcNow.AddSeconds(2); IMMDev d; string now;
        if (((IMMEnum)new MMEnum()).GetDefault(0, 1, out d) != 0) { Close(); return; }
        d.GetId(out now); if (now == id) return;
        Close(); object o; Guid g = typeof(IMeter).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out o) == 0) meter = (IMeter)o;
        g = typeof(IVolume).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out o) == 0) vol = (IVolume)o;
        g = typeof(IClient).GUID; IntPtr f;
        if (d.Activate(ref g, 23, IntPtr.Zero, out o) == 0 && ((IClient)o).GetMix(out f) == 0) {
            int tag = (ushort)Marshal.ReadInt16(f), bits = Marshal.ReadInt16(f, 14); ch = Marshal.ReadInt16(f, 2); rate = Marshal.ReadInt32(f, 4);
            floats = bits == 32 && (tag == 3 || tag == 0xFFFE && Marshal.ReadInt32(f, 24) == 3);
            if (floats && ((IClient)o).Init(0, 0x20000, 2000000, 0, f, IntPtr.Zero) == 0) {
                object c; g = typeof(ICapture).GUID;
                if (((IClient)o).GetService(ref g, out c) == 0) { client = (IClient)o; cap = (ICapture)c; client.Start(); }
            }
            Marshal.FreeCoTaskMem(f);
        }
        id = now;
    }
    public void Close() { if (client != null) client.Stop(); meter = null; vol = null; client = null; cap = null; id = null; Level = 0; Array.Clear(Spectrum, 0, Bands); }

    public void Update(double dt) {
        try {
            if (DateTime.UtcNow > check) Open();
            float v; bool m;
            if (vol != null) { if (vol.GetLevel(out v) == 0) Volume = v; if (vol.GetMute(out m) == 0) Mute = m; }
            double peak = 0; if (meter != null && meter.GetPeak(out v) == 0) peak = v;
            Level = Fall(Level, Loud(peak), dt);
            bool any = false; int n, f; IntPtr p;
            while (cap != null && cap.Next(out n) == 0 && n > 0 && cap.GetBuffer(out p, out n, out f, IntPtr.Zero, IntPtr.Zero) == 0) {
                var b = new float[n * ch]; if ((f & 2) == 0) Marshal.Copy(p, b, 0, b.Length); cap.Release(n); any = true;
                for (int i = 0; i < n; i++) { float s = 0; for (int c = 0; c < ch; c++) s += b[i * ch + c]; ring[pos] = s / ch; pos = (pos + 1) % ring.Length; }
            }
            if (!any && peak < 1e-4) Array.Clear(ring, 0, ring.Length);
            var now = Analyse(ring, pos, rate); for (int i = 0; i < Bands; i++) Spectrum[i] = Fall(Spectrum[i], now[i], dt);
        } catch (COMException) { Close(); } catch (InvalidCastException) { Close(); }
    }
    static double Loud(double x) { return Math.Max(0, Math.Min(1, (20 * Math.Log10(x + 1e-6) + 48) / 48)); }   // -48 дБ пусто, 0 дБ полно
    static double Fall(double old, double now, double dt) { return now > old ? old + (now - old) * (1 - Math.Exp(-dt / .02)) : Math.Max(now, old - dt * 1.6); }

    public static double[] Analyse(float[] ring, int pos, int rate) {
        int n = ring.Length; var re = new double[n]; var im = new double[n]; var o = new double[Bands];
        for (int i = 0; i < n; i++) re[i] = ring[(pos + i) % n] * (.5 - .5 * Math.Cos(2 * Math.PI * i / n));
        for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { var t = re[i]; re[i] = re[j]; re[j] = t; } }
        for (int len = 2; len <= n; len <<= 1) for (int k = 0; k < len / 2; k++) {
            double wr = Math.Cos(2 * Math.PI * k / len), wi = -Math.Sin(2 * Math.PI * k / len);
            for (int i = k; i < n; i += len) { int j = i + len / 2; double xr = re[j] * wr - im[j] * wi, xi = re[j] * wi + im[j] * wr; re[j] = re[i] - xr; im[j] = im[i] - xi; re[i] += xr; im[i] += xi; }
        }
        for (int b = 0; b < Bands; b++) {
            int lo = Math.Max(1, (int)(45 * Math.Pow(14000 / 45.0, b / (double)Bands) * n / rate)), hi = Math.Max(lo + 1, (int)(45 * Math.Pow(14000 / 45.0, (b + 1.0) / Bands) * n / rate)); double m = 0;
            for (int i = lo; i < hi && i < n / 2; i++) m = Math.Max(m, Math.Sqrt(re[i] * re[i] + im[i] * im[i]) * 4 / n);
            o[b] = Loud(m * (1 + b * .25));                                     // верх всегда тише, приподнимаем
        }
        return o;
    }
}

// ---------------------------------------------------------------- экран

public class Screen16 : IDisposable {
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, int op); [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr d, int m);
    public const int W = 32, H = 12; readonly Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppRgb); readonly byte[] raw = new byte[W * H * 4]; readonly Rgb[] cur = new Rgb[W * H];
    public void Update(double dt) {
        var s = GetDC(IntPtr.Zero); if (s == IntPtr.Zero) return;
        using (var g = Graphics.FromImage(b)) { var d = g.GetHdc(); SetStretchBltMode(d, 4); StretchBlt(d, 0, 0, W, H, s, 0, 0, GetSystemMetrics(0), GetSystemMetrics(1), 0xCC0020); g.ReleaseHdc(d); }
        ReleaseDC(IntPtr.Zero, s); var l = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(l.Scan0, raw, 0, raw.Length); b.UnlockBits(l);
        double k = 1 - Math.Exp(-dt / .09); for (int i = 0; i < cur.Length; i++) cur[i] = Rgb.Mix(cur[i], new Rgb(raw[i * 4 + 2] / 255.0, raw[i * 4 + 1] / 255.0, raw[i * 4] / 255.0), k);
    }
    public Rgb At(double x, double y) { return cur[(int)Math.Max(0, Math.Min(H - 1, y * H)) * W + (int)Math.Max(0, Math.Min(W - 1, x * W))]; }
    public void Dispose() { b.Dispose(); }
}
