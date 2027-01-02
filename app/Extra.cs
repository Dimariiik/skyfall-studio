// Макросы, слой Fn, рисунок и встроенные эффекты в памяти клавиатуры; игровой режим, простой, действия на F13–F24.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

public static class More {
    public static byte[] FnPacket(int slot, byte[] code) { var b = new byte[56]; Array.Copy(code, b, 4); return Memory.Pack(new byte[] { 0x10, 0, 0, (byte)slot, 0, 0, 0 }, b, false); }
    static void Put(IMemory m, byte[] d, string what) { if (!m.Send(d)) throw new IOException("клавиатура не приняла " + what); }
    static byte[] Read(IMemory m, int pages, Func<byte, byte[]> cmd) { var o = new List<byte>(); for (byte p = 0; p < pages; p++) o.AddRange(m.Ask(cmd(p))); return o.ToArray(); }

    public static byte[] ReadFn(IMemory m) { return Read(m, 8, p => new byte[] { 0x90, 0, 0, 255, p }); }
    public static byte[] ReadMacro(IMemory m, int i) { return Read(m, 4, p => new byte[] { 0x8B, (byte)i, p }); }
    public static int WriteFn(IMemory m, Dictionary<string, string> binds, string dir) {
        Func<byte[]> read = () => Read(m, 8, p => new byte[] { 0x90, 0, 0, 255, p }); var now = read(); Memory.Backup(dir, "слой Fn", now); int n = 0; string s;
        Func<Key, byte[]> want = k => binds.TryGetValue(k.Hid.ToString(), out s) ? Bind.Code(s) : FnFactory.Code(k.Slot);
        foreach (var k in Board.Keys) if (!Memory.Same(now, k.Slot * 4, want(k))) { Put(m, FnPacket(k.Slot, want(k)), "Fn + " + k.Name); Thread.Sleep(60); n++; }
        if (n > 0) { Thread.Sleep(300); now = read(); foreach (var k in Board.Keys) if (!Memory.Same(now, k.Slot * 4, want(k))) throw new IOException("Fn + " + k.Name + " не записалась"); }
        return n;
    }
    /// Только макросы, на которые есть назначения. Каждый сверяется.
    public static int WriteMacros(IMemory m, List<Macro> list, IEnumerable<string> binds, string dir) {
        int n = 0; foreach (int i in binds.Select(Bind.MacroIndex).Where(x => x >= 0).Distinct()) {
            if (i >= list.Count || !list[i].Good()) throw new IOException("макрос " + (i + 1) + " пустой или испорчен");
            Func<byte[]> read = () => Read(m, 4, p => new byte[] { 0x8B, (byte)i, p }); var want = list[i].Bytes(); var old = read(); Memory.Backup(dir, "макрос " + (i + 1), old);
            if (old.Take(want.Length).SequenceEqual(want) && old.Skip(want.Length).Take(4).All(b => b == 0)) continue;
            int pages = (want.Length + 4 + 55) / 56; for (int p = 0; p < pages; p++) { Put(m, Memory.Pack(new byte[] { 0x0B, (byte)i, (byte)p, 56, (byte)(p == pages - 1 ? 1 : 0), 0, 0 }, want.Skip(p * 56).Take(56).ToArray(), false), "макрос"); Thread.Sleep(8); }
            Thread.Sleep(250); if (!read().Take(want.Length).SequenceEqual(want)) throw new IOException("макрос " + (i + 1) + " не записался"); n++;
        }
        return n;
    }
    public static readonly string[][] SideModes = { new[] { "4", "Волна" }, new[] { "3", "Неон" }, new[] { "5", "Змейка" }, new[] { "2", "Дыхание" }, new[] { "1", "Один цвет" }, new[] { "6", "Музыка" }, new[] { "0", "Выкл" } };
    static byte[] SideMode(int mode, Rgb c, int speed) { bool own = mode == 1 || mode == 2; return Memory.Pack(new byte[] { 0x08, (byte)mode, (byte)speed, 4, (byte)(mode == 6 ? 0 : own ? 7 : 8), Rgb.Byte(c.R), Rgb.Byte(c.G), Rgb.Byte(c.B) }, null, true); }
    /// Сравнивает с тем, что уже в клавиатуре, и пишет только отличия. Рисунок лежит в пятой ячейке, порядок клавиш там как у назначений.
    /// leds или side равны null: эту часть не трогать.
    public static int WriteColors(IMemory m, Rgb[] leds, Rgb[] side, int mode, Rgb c, int speed, string dir) {
        int n = 0; var by = new Rgb[126]; if (leds != null) foreach (var k in Board.Keys) by[k.Slot] = leds[k.Led];
        foreach (var x in new[] { new { Set = (byte)0x0C, Get = (byte)0x8C, C = leds == null ? null : by, Name = "рисунок клавиш" }, new { Set = Board.Mag ? (byte)0x3C : (byte)0x13, Get = Board.Mag ? (byte)0xBC : (byte)0x93, C = side, Name = "рисунок полосок" } }) {
            if (x.C == null) continue; Func<byte[]> read = () => Read(m, 7, p => new byte[] { x.Get, Memory.Slot, 255, p }); var want = x.C.SelectMany(q => new[] { Rgb.Byte(q.R), Rgb.Byte(q.G), Rgb.Byte(q.B) }).ToArray(); var old = read(); Memory.Backup(dir, x.Name, old);
            if (old.Take(want.Length).SequenceEqual(want)) continue;
            foreach (var d in Memory.PicturePackets(x.Set, x.C)) { Put(m, d, x.Name); Thread.Sleep(8); } Thread.Sleep(250); if (!read().Take(want.Length).SequenceEqual(want)) throw new IOException(x.Name + " не записался"); n++;
        }
        var light = m.Ask(0x87); Memory.Backup(dir, "подсветка", light); if (light[1] != 13 || light[4] >> 4 != Memory.Slot) { Put(m, Memory.Pack(new byte[] { 0x07, 13, 2, 4, Memory.Slot << 4, 0, 200, 200 }, null, true), "включение рисунка"); Thread.Sleep(100); n++; }
        if (side == null) return n; var now = m.Ask(0x88); Memory.Backup(dir, "режим полосок", now); if (mode >= 0) { var d = SideMode(mode, c, speed); if (!now.Skip(1).Take(7).SequenceEqual(d.Skip(2).Take(7))) { Put(m, d, "режим полосок"); Thread.Sleep(100); n++; } }
        return n;
    }
}

/// Эффекты, которые клавиатура рисует сама. Нужны, когда её прошивка не принимает живые цвета. Номера и порядок байтов как в программе HATOR.
public static class Native {
    static readonly Dictionary<string, int> Modes = new Dictionary<string, int> { { "breath", 2 }, { "spectrum", 3 }, { "wave", 4 }, { "ripple", 5 }, { "stars", 6 }, { "press", 8 }, { "wheel", 15 } };
    /// Верхний включённый слой, который клавиатура умеет сама. null: такого нет, остаётся рисунок.
    public static Layer Top(Profile p) { return p.Layers.LastOrDefault(l => l.On && l.Opacity >= .03 && Modes.ContainsKey(l.Kind)); }
    public static byte[] Mode(Profile p) {
        var l = Top(p); if (l == null) return null; int bright = Math.Max(1, (int)Math.Round(l.Opacity * p.Bright * 4)), option = l.Kind == "wave" ? l.Dir : l.Kind == "wheel" ? 1 - Math.Min(1, l.Dir) : 0; bool rainbow = l.Random || l.Colors.Count != 1; var c = Rgb.Parse(l.Colors[0]);
        byte r = Rgb.Byte(c.R), g = Rgb.Byte(c.G), b = Rgb.Byte(c.B); if (r == 255 && g == 255 && b == 255) { r = 250; b = 250; }
        return Memory.Pack(new byte[] { 0x07, (byte)Modes[l.Kind], (byte)(4 - Math.Round(l.Speed * 4)), (byte)bright, (byte)(option << 4 | (rainbow ? 8 : 7)), r, g, b }, null, true);
    }
    public static int Store(IMemory m, Profile p, string dir) {
        var want = Mode(p); var old = m.Ask(0x87); if (Strips.Same(old, want)) return 0; Memory.Backup(dir, "подсветка", old); if (!m.Send(want)) throw new IOException("клавиатура не приняла эффект"); Thread.Sleep(150); if (!Strips.Same(m.Ask(0x87), want)) throw new IOException("эффект не записался"); return 1;
    }
}

/// Боковые полоски живьём. У клавиатуры на обе один режим, цвет и скорость; рисунок по точкам виден, только когда программа закрыта.
public static class Strips {
    public static bool Picture(Layer l) { return l.Kind == "dots" || l.Kind == "grad"; }
    /// Команда режима, такая же, какую шлёт программа HATOR. null: на полосках рисунок, режим не трогаем.
    public static byte[] Mode(Full p, Rgb[] now) {
        var l = p.L; double power = l.Opacity * p.Bright; int mode = new Dictionary<string, int> { { "static", 1 }, { "breath", 2 }, { "spectrum", 3 }, { "wave", 4 }, { "snake", 5 }, { "off", 0 } }.Where(x => x.Key == l.Kind).Select(x => x.Value).DefaultIfEmpty(-1).First();
        var c = l.Colors.Count > 0 ? Rgb.Parse(l.Colors[0]) : new Rgb(1, 1, 1); bool rainbow = l.Random || l.Kind == "spectrum";
        if (Picture(l)) { string one = now[0].Hex(); if (one == "#000000" || now.Any(x => x.Hex() != one)) return null; mode = 1; c = now[0]; rainbow = false; power = 1; }      // все точки одного цвета: это просто цвет
        int bright = Math.Max(1, (int)Math.Round(power * 4)); if (power < .03) mode = 0; if (mode == 0) return Pack(0, 0, 0, 7, new Rgb());
        return Pack(mode, mode == 1 ? 0 : (int)Math.Round(l.Speed * 3), bright, rainbow ? 8 : 7, c);
    }
    static byte[] Pack(int mode, int speed, int bright, int kind, Rgb c) {
        byte r = Rgb.Byte(c.R), g = Rgb.Byte(c.G), b = Rgb.Byte(c.B); if (r == 255 && g == 255 && b == 255) { r = 250; b = 250; }        // чистый белый HATOR шлёт так
        return Memory.Pack(new byte[] { 0x08, (byte)mode, (byte)speed, (byte)bright, (byte)kind, r, g, b }, null, true);
    }
    /// «Синхронизация подсветки» HATOR, третий байт настроек: 1 полоски живут сами и слушают свой режим, 0 показывают рисунок по точкам. Остальные настройки не меняем.
    public static byte[] Alone(byte[] options, bool on) { var o = options.Take(7).ToArray(); o[0] = 0x09; o[Flag] = (byte)(on ? 1 : 0); return Memory.Pack(o, null, false); }
    /// У MAG этот переключатель лежит в шестом байте, а в третьем у неё другое.
    static int Flag { get { return Board.Mag ? 6 : 3; } }
    /// Довести клавиатуру до нужного вида. mode null: рисунок. Пишет только отличия, возвращает, сколько написал.
    public static int Apply(IMemory k, byte[] mode, string dir) {
        int n = 0; var opt = k.Ask(0x89); byte alone = (byte)(mode != null ? 1 : 0); if (opt[Flag] != alone) { Memory.Backup(dir, "настройки", opt); if (!k.Send(Alone(opt, alone == 1))) throw new IOException("полоски не переключились"); Thread.Sleep(60); if (k.Ask(0x89)[Flag] != alone) throw new IOException("полоски не переключились"); n++; }
        if (mode == null) return n; var old = k.Ask(0x88); if (!Same(old, mode)) { Memory.Backup(dir, "режим полосок", old); if (!k.Send(mode)) throw new IOException("полоски не приняли режим"); Thread.Sleep(20); n++; } return n;
    }
    public static bool Same(byte[] answer, byte[] want) { return answer.Skip(1).Take(7).SequenceEqual(want.Skip(2).Take(7)); }
}

/// Игровой режим: пока включён, не пускает Win, Alt+Tab, Alt+F4. Нажатия не запоминает. Выключен, значит перехвата нет совсем.
public class Guard {
    delegate IntPtr Proc(int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, int t); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h); [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    Dispatcher d; volatile bool win, tab, f4; Proc keep;
    public static bool Stops(int vk, bool alt, bool win, bool tab, bool f4) { return win && (vk == 0x5B || vk == 0x5C) || tab && alt && vk == 9 || f4 && alt && vk == 0x73; }
    public void Set(bool on, bool w, bool t, bool f) {
        win = w; tab = t; f4 = f; if (on == (d != null)) return;
        if (!on) { d.BeginInvokeShutdown(DispatcherPriority.Send); d = null; return; }
        var ready = new ManualResetEvent(false); var th = new Thread(() => {
            d = Dispatcher.CurrentDispatcher; keep = (n, a, l) => { if (n >= 0 && ((int)a == 0x100 || (int)a == 0x104) && Stops(Marshal.ReadInt32(l), (Marshal.ReadInt32(l, 8) & 0x20) != 0, win, tab, f4)) return (IntPtr)1; return CallNextHookEx(IntPtr.Zero, n, a, l); };
            var h = SetWindowsHookEx(13, keep, GetModuleHandle(null), 0); ready.Set(); Dispatcher.Run(); UnhookWindowsHookEx(h); }) { IsBackground = true }; th.Start(); ready.WaitOne(2000);
    }
}

public static class Pc {
    [StructLayout(LayoutKind.Sequential)] struct Last { public int Size, Tick; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Last l);
    /// Когда макрос сам нажимал клавиши или двигал мышь. Windows считает это делом рук человека, а мы нет.
    public static volatile int Own; static volatile int person = Environment.TickCount;
    public static int Person(int last, int own, int before) { return Math.Abs(unchecked(last - own)) <= 40 ? before : last; }
    public static double Idle() { var l = new Last { Size = 8 }; if (!GetLastInputInfo(ref l)) return 0; person = Own == 0 ? l.Tick : Person(l.Tick, Own, person); return unchecked((uint)(Environment.TickCount - person)) / 1000.0; }
    [DllImport("user32.dll")] public static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int f);

    [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Vk; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public int Flags; } [DllImport("user32.dll")] static extern int SendInput(int n, Input[] i, int size);
    public static void Type(string s) { var o = new List<Input>(); foreach (char c in s) { o.Add(new Input { Type = 1, Scan = c, Flags = 4 }); o.Add(new Input { Type = 1, Scan = c, Flags = 6 }); } if (o.Count > 0) Own = Environment.TickCount; if (o.Count > 0) SendInput(o.Count, o.ToArray(), 40); }

    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Auto { get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("SkyfallStudio") != null; } set { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Run)) if (value) k.SetValue("SkyfallStudio", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\" --tray"); else k.DeleteValue("SkyfallStudio", false); } }
}
