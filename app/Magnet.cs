// Магнитные клавиши Skyfall 80 MAG ULTIMA: точка срабатывания, Rapid Trigger, мёртвые зоны, Snap Tap, калибровка, частота опроса.
// Формат команд тот же, что у программы HATOR. Пишется только по кнопке, перед первой записью делается копия, после записи всё сверяется.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

/// Настройка одной клавиши, всё в миллиметрах. Pair: вторая клавиша Snap Tap, 0 если её нет.
public class MagKey {
    public const double Max = 3.3;
    public double On = 2, Off = 2.8, Press = .3, Lift = .3, Top = 0, Bottom = .3; public bool Rt; public int Pair;
    public MagKey Copy() { return (MagKey)MemberwiseClone(); }
    static bool In(double v, double a, double b) { return v >= a - .0001 && v <= b + .0001; }
    public bool Good() { return In(On, .1, Max) && In(Off, .1, Max) && In(Press, .01, 2) && In(Lift, .01, 2) && In(Top, 0, 1) && In(Bottom, 0, 1) && (Pair == 0 || Board.Keys.Any(k => k.Hid == Pair)); }
}

/// Таблицы магнитных клавиш в том виде, в каком их отдаёт клавиатура.
public class Magnets {
    static readonly int[] Ops = { 7, 0, 1, 6, 2, 3, 251, 9 };                       // порядок записи, как у HATOR: сначала режим
    static bool Two(int op) { return op != 7 && op != 251 && op != 9; }
    readonly Dictionary<int, byte[]> t = new Dictionary<int, byte[]>(); public int Scale; public bool HasTop;
    public int this[int op, int slot] { get { return Two(op) ? t[op][slot * 2] | t[op][slot * 2 + 1] << 8 : t[op][slot]; } set { if (Two(op)) { t[op][slot * 2] = (byte)value; t[op][slot * 2 + 1] = (byte)(value >> 8); } else t[op][slot] = (byte)value; } }
    Magnets Clone() { var m = new Magnets { Scale = Scale, HasTop = HasTop }; foreach (var x in t) m.t[x.Key] = (byte[])x.Value.Clone(); return m; }

    /// Сколько единиц в миллиметре. Новые прошивки говорят сами, у старых определяется по версии, как в программе HATOR.
    static void Measure(IMemory k, Magnets m) {
        var a = k.Ask(0x8F); var b = k.Ask(0x80); int usb = a[7] | a[8] << 8, rf = b[0] == 0x80 ? b[1] | b[2] << 8 : 0, v = rf != 0 ? rf : usb; var f = k.Ask(0xE6);
        if (f[1] == 0xAA) { if (f[2] > 2) throw new IOException("незнакомая точность датчиков, магниты не трогаю"); m.Scale = new[] { 100, 200, 1000 }[f[2]]; } else m.Scale = v >= 1280 ? 200 : v >= 768 ? 100 : 10;
        m.HasTop = (usb >= 1024 || rf >= 1024) && m.Scale <= 200;
    }
    public static Magnets Read(IMemory k) {
        if (!Board.Mag) throw new IOException("у этой клавиатуры нет магнитных клавиш"); var m = new Magnets(); Measure(k, m);
        foreach (int op in Ops) { if (op == 251 && !m.HasTop) { m.t[op] = new byte[128]; continue; } var o = new List<byte>(); for (byte p = 0; p < (Two(op) ? 4 : 2); p++) o.AddRange(k.Ask(0xE5, (byte)op, 1, p)); m.t[op] = o.ToArray(); } return m;
    }
    byte[] Raw() { return new[] { (byte)(Scale / 10), (byte)(HasTop ? 1 : 0) }.Concat(Ops.SelectMany(o => t[o])).ToArray(); }
    static Magnets Parse(byte[] b) { var m = new Magnets { Scale = b[0] * 10, HasTop = b[1] == 1 }; int at = 2; foreach (int op in Ops) { int n = Two(op) ? 256 : 128; m.t[op] = b.Skip(at).Take(n).ToArray(); if (m.t[op].Length != n) throw new FormatException(); at += n; } return m; }
    const string Name = "магниты";
    static Magnets Before(string dir) { return Parse(File.ReadAllText(Path.Combine(dir, "копия " + Name + ".txt")).Trim().Split('-').Select(x => Convert.ToByte(x, 16)).ToArray()); }

    /// Режим из программы HATOR, который мы не умеем: DKS, MT, переключатель. Такие клавиши не меняем.
    public bool Special(Key k) { int mode = this[7, k.Slot] & 127; return mode != 0 && mode != 7; }
    public MagKey Get(Key k) {
        double q = Scale; int s = k.Slot, mode = this[7, s]; var o = new MagKey { On = this[0, s] / q, Off = this[1, s] / q, Press = this[2, s] / q, Lift = this[3, s] / q, Bottom = this[6, s] / q, Top = this[251, s] / q, Rt = (mode & 128) != 0 };
        if ((mode & 127) == 7) { int p = this[9, s]; var pair = Board.Keys.FirstOrDefault(x => x.Slot == p); if (pair != null && pair.Hid != k.Hid) o.Pair = pair.Hid; }
        if (o.Press < .01) o.Press = .3; if (o.Lift < .01) o.Lift = .3; return o;
    }
    void Set(int slot, MagKey v) {
        Func<double, int> u = x => (int)Math.Round(x * Scale); this[7, slot] = (v.Pair != 0 ? 7 : 0) | (v.Rt ? 128 : 0); this[0, slot] = u(Math.Min(v.On, MagKey.Max - v.Bottom)); this[1, slot] = u(Math.Min(v.Off, MagKey.Max - v.Bottom)); this[6, slot] = u(v.Bottom);
        if (v.Rt) { this[2, slot] = u(v.Press); this[3, slot] = u(v.Lift); } if (HasTop) this[251, slot] = u(v.Top); if (v.Pair != 0) this[9, slot] = Board.Keys.First(k => k.Hid == v.Pair).Slot;
    }
    public static byte[] Packet(int op, int slot, int value, bool last) { var b = new byte[56]; b[0] = (byte)value; if (Two(op)) b[1] = (byte)(value >> 8); return Memory.Pack(new byte[] { 0x65, (byte)op, 0, (byte)slot, (byte)(last ? 1 : 0), 0, 0 }, b, false); }

    /// Записать настройки и сверить. Клавиши, которых в списке нет, становятся такими, какими были до самой первой записи. Возвращает, сколько клавиш изменено.
    public static int Store(IMemory k, Dictionary<string, MagKey> want, string dir) {
        var now = Read(k); Memory.Backup(dir, Name, now.Raw()); var was = Before(dir); if (was.Scale != now.Scale || was.HasTop != now.HasTop) throw new IOException("после копии у клавиатуры сменилась прошивка, нужна новая копия: убери файл «копия " + Name + "»");
        var need = now.Clone(); var touched = new HashSet<int>();
        foreach (var key in Board.Keys) {
            MagKey v; if (now.Special(key)) continue; if (want.TryGetValue(key.Hid.ToString(), out v)) { if (!v.Good()) throw new IOException("у клавиши «" + key.Name + "» неверные числа"); need.Set(key.Slot, v); }
            else if (!was.Special(key)) foreach (int op in Ops) need[op, key.Slot] = was[op, key.Slot];
        }
        for (int round = 0; ; round++) {
            var diff = (from op in Ops from key in Board.Keys where now[op, key.Slot] != need[op, key.Slot] select new { Op = op, Key = key }).ToList(); if (diff.Count == 0) return touched.Count;
            if (round == 2) throw new IOException("магнитная клавиша «" + diff[0].Key.Name + "» не записалась");
            for (int i = 0; i < diff.Count; i++) { var d = diff[i]; touched.Add(d.Key.Hid); if (!k.Send(Packet(d.Op, d.Key.Slot, need[d.Op, d.Key.Slot], i == diff.Count - 1))) throw new IOException("клавиатура не приняла настройку магнитов"); Thread.Sleep(8); }
            Thread.Sleep(500); now = Read(k);
        }
    }

    // ---- калибровка: сначала две секунды клавиши не трогают, потом каждую нажимают до упора
    static void Put(IMemory k, byte cmd, byte on) { if (!k.Send(Memory.Pack(new byte[] { cmd, on }, null, false))) throw new IOException("клавиатура не приняла калибровку"); }
    public static void Begin(IMemory k) { Put(k, 0x1C, 1); Thread.Sleep(2000); Put(k, 0x1C, 0); Thread.Sleep(60); Put(k, 0x1E, 1); Thread.Sleep(60); }
    public static void End(IMemory k) { Put(k, 0x1E, 0); Thread.Sleep(300); }
    /// Насколько сейчас нажаты клавиши, по местам в памяти.
    public static int[] Depth(IMemory k) { var o = new int[128]; for (byte p = 0; p < 4; p++) { var a = k.Peek(0xE5, 254, 1, p); for (int i = 0; i < 32; i++) o[p * 32 + i] = a[i * 2] | a[i * 2 + 1] << 8; } return o; }

    // ---- частота опроса
    public static readonly int[] Rates = { 8000, 4000, 2000, 1000, 500, 250, 125 };
    public static int Rate(IMemory k) { int i = k.Ask(0x83)[2]; return i < Rates.Length ? Rates[i] : 0; }
    public static void SetRate(IMemory k, int hz) { int i = Array.IndexOf(Rates, hz); if (i < 0) throw new ArgumentException(); if (!k.Send(Memory.Pack(new byte[] { 0x03, 0, (byte)i }, null, false))) throw new IOException("частота не переключилась"); Thread.Sleep(300); if (Rate(k) != hz) throw new IOException("частота не переключилась"); }
}
