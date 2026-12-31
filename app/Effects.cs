// Слои, списки цветов с градиентом и расчёт эффектов.
using System;
using System.Collections.Generic;
using System.Linq;

/// Что умеет эффект: сколько цветов, градиент ли это, замкнут ли он в круг, бывает ли случайный цвет.
public class Rule {
    public static readonly string[] Rainbow = { "#ff0000", "#ffff00", "#00ff00", "#00ffff", "#0000ff", "#ff00ff" }, Meter = { "#00ff00", "#ffff00", "#ff0000" }, Fire = { "#ff1400", "#ffbf1a" };
    public int Max; public bool Grad, Loop, Random; public string[] Base;
    static readonly Rule None = new Rule { Base = new string[0] };
    static readonly Dictionary<string, Rule> All = new Dictionary<string, Rule> {
        { "static", new Rule { Max = 1, Base = new[] { "#00e5a8" } } }, { "screen", None }, { "dots", None }, { "off", None }, { "grad", new Rule { Max = 8, Grad = true, Base = Rainbow } }, { "snake", new Rule { Max = 1, Random = true, Base = new[] { "#ffffff" } } },
        { "wave", new Rule { Max = 8, Grad = true, Loop = true, Base = Rainbow } }, { "wheel", new Rule { Max = 8, Grad = true, Loop = true, Base = Rainbow } }, { "spectrum", new Rule { Max = 8, Grad = true, Loop = true, Base = Rainbow } },
        { "breath", new Rule { Max = 8, Base = Rainbow } }, { "stars", new Rule { Max = 8, Random = true, Base = new[] { "#ffffff" } } }, { "fire", new Rule { Max = 8, Grad = true, Base = Fire } },
        { "latch", new Rule { Max = 8, Random = true, Base = new[] { "#f2c100" } } }, { "press", new Rule { Max = 3, Random = true, Base = new[] { "#ffffff" } } }, { "ripple", new Rule { Max = 3, Random = true, Base = new[] { "#ffffff" } } },
        { "eq", new Rule { Max = 8, Grad = true, Base = Meter } }, { "level", new Rule { Max = 8, Grad = true, Base = Meter } }, { "volume", new Rule { Max = 8, Grad = true, Base = Meter } } };
    public static Rule Of(string kind) { Rule r; return kind != null && All.TryGetValue(kind, out r) ? r : null; }
}

public class Layer {
    public string Kind = "wave", A = "#00e5a8", B = "#5b5bff"; public bool On = true, Rainbow = true;      // A, B, Rainbow читают версии до седьмой
    public double Speed = .5, Size = .5, Opacity = 1, CX = .5, CY = .5; public int Dir; public bool Random, Bare;                   // Bare: у заливки нет общего цвета, горят только закрашенные клавиши
    public List<string> Only = new List<string>();                                      // где работает; пусто: везде
    public Dictionary<string, string> Paint = new Dictionary<string, string>();          // код клавиши -> цвет
    public List<string> Colors = new List<string>(); public List<double> Stops = new List<double>();        // цвета по порядку и их места 0..1

    public static Layer Make(string kind) { var l = new Layer { Kind = kind }; l.Fix(); if (kind == "latch") l.Random = false; return l; }
    public Layer Copy() { var l = (Layer)MemberwiseClone(); l.Paint = new Dictionary<string, string>(Paint); l.Only = new List<string>(Only); l.Colors = new List<string>(Colors); l.Stops = new List<double>(Stops); return l; }
    /// Дополняет слой из старого файла. Слой со списком цветов не меняет.
    public void Fix() {
        Only = Only ?? new List<string>(); Paint = Paint ?? new Dictionary<string, string>(); Colors = Colors ?? new List<string>(); Stops = Stops ?? new List<double>();
        if (Kind == "paint") { Kind = "static"; Bare = true; }                               // до версии 14 раскраска была отдельным слоем
        var r = Rule.Of(Kind); if (r == null) return;
        if (Colors.Count == 0 && r.Max > 0) {
            if (Kind == "static") Colors.Add(A); else if (Kind == "fire") Colors.AddRange(r.Base); else if (Rainbow) { Random = r.Random; Colors.AddRange(r.Base); } else { Colors.Add(A); Colors.Add(B); }
        }
        if (Colors.Count > r.Max) Colors.RemoveRange(r.Max, Colors.Count - r.Max); if (Stops.Count != Colors.Count) Even();
        if (Kind == "static" && Only.Count > 0) { foreach (var k in Only) if (!Paint.ContainsKey(k)) Paint[k] = Colors[0]; Only.Clear(); Bare = true; }
    }
    /// Чтобы прошлая версия программы показала похоже.
    public void Sync() { if (Colors.Count == 0) return; A = Colors[0]; B = Colors[Colors.Count - 1]; Rainbow = Random || Kind != "static" && Colors.SequenceEqual(Rule.Of(Kind).Base); }

    double Place(int i, int n) { return i / (double)(Rule.Of(Kind).Loop ? n : Math.Max(1, n - 1)); }
    /// Слой боковых полосок. Сама клавиатура умеет там один цвет или радугу, больше не держим.
    public static Layer Strip(string kind, string color) { var l = Make(kind); if (l.Colors.Count > 0 && kind != "grad") { l.Use(new[] { color }); l.Random = kind != "static"; } return l; }
    public void FixStrip() { if (Kind == "volume" || Kind == "level") { Kind = "wave"; Use(new[] { "#ffffff" }); Random = true; }                 // от звука отказались: клавиатура это не тянет
        if (!Engine.SideKinds.Any(k => k[0] == Kind)) { Kind = "dots"; Colors.Clear(); Stops.Clear(); } if (Kind != "grad" && Colors.Count > 1) { var c = Colors[0]; Use(new[] { c }); Random = true; } }
    public void Even() { Stops = Colors.Select((c, i) => Place(i, Colors.Count)).ToList(); }
    bool IsEven() { return !Stops.Where((s, i) => Math.Abs(s - Place(i, Stops.Count)) > .001).Any(); }
    public void Use(string[] c) { Colors = c.Take(Rule.Of(Kind).Max).ToList(); Random = false; Even(); }
    /// Новый цвет в конец; если места двигали руками, то в самый большой промежуток. Возвращает его номер.
    public int Add() {
        string c = Rule.Rainbow.Concat(new[] { "#ffffff", "#ff8000" }).First(x => !Colors.Contains(x)); if (IsEven()) { Colors.Add(c); Even(); return Colors.Count - 1; }
        int at = Colors.Count; double best = 1 - Stops[at - 1] + (Rule.Of(Kind).Loop ? Stops[0] : 0), pos = Math.Min(1, Stops[at - 1] + best / 2); if (Stops[0] > best) { best = Stops[0]; at = 0; pos = best / 2; }
        for (int i = 1; i < Colors.Count; i++) if (Stops[i] - Stops[i - 1] > best) { best = Stops[i] - Stops[i - 1]; at = i; pos = Stops[i - 1] + best / 2; }
        Colors.Insert(at, c); Stops.Insert(at, pos); return at;
    }
    public int AddAt(double pos) { var c = Fade.At(this, pos).Hex(); int at = Stops.Count(s => s <= pos); Colors.Insert(at, c); Stops.Insert(at, pos); return at; }
    public void Drop(int i) { if (Colors.Count < 2) return; bool e = IsEven(); Colors.RemoveAt(i); Stops.RemoveAt(i); if (e) Even(); }
    public void MoveColor(int from, int to) { var c = Colors[from]; Colors.RemoveAt(from); Colors.Insert(to, c); }
    /// Ползунок не перескакивает через соседей.
    public void Slide(int i, double pos) { Stops[i] = Math.Max(i > 0 ? Stops[i - 1] : 0, Math.Min(i < Stops.Count - 1 ? Stops[i + 1] : 1, pos)); }

    static bool Unit(double v) { return v >= 0 && v <= 1; }
    public bool Good() {
        var r = Rule.Of(Kind); if (r == null || Colors.Count > r.Max || Colors.Count == 0 && r.Max > 0 || Stops.Count != Colors.Count || Dir < 0 || Dir > 3 || !new[] { Speed, Size, Opacity, CX, CY }.Concat(Stops).All(Unit)) return false;
        for (int i = 1; i < Stops.Count; i++) if (Stops[i] < Stops[i - 1]) return false; foreach (var c in Colors.Concat(Paint.Values)) Rgb.Parse(c); return true;
    }
}

/// Градиент слоя, разобранный один раз на кадр.
public class Fade {
    public Rgb[] C; double[] s; bool loop;
    public Fade(Layer l) { C = l.Colors.Select(Rgb.Parse).ToArray(); s = l.Stops.ToArray(); loop = Rule.Of(l.Kind).Loop; }
    public static Rgb At(Layer l, double v) { return new Fade(l).At(v); }
    public Rgb At(double v) {
        int n = C.Length; if (n == 0) return new Rgb(1, 1, 1); if (n == 1) return C[0]; if (loop) v -= Math.Floor(v);
        if (v < s[0]) return loop ? Mix(n - 1, 0, v + 1 - s[n - 1], s[0] + 1 - s[n - 1]) : C[0];
        for (int i = 1; i < n; i++) if (v < s[i]) return Mix(i - 1, i, v - s[i - 1], s[i] - s[i - 1]);
        return loop ? Mix(n - 1, 0, v - s[n - 1], s[0] + 1 - s[n - 1]) : C[n - 1];
    }
    Rgb Mix(int a, int b, double d, double w) { return w < 1e-9 ? C[b] : Rgb.Mix(C[a], C[b], d / w); }
    /// Цвета подряд за время жизни вспышки, без учёта ползунков.
    public Rgb Age(double t) { double v = Math.Max(0, Math.Min(1, t)) * (C.Length - 1); int i = Math.Min(C.Length - 2, (int)v); return C.Length < 2 ? C[0] : Rgb.Mix(C[i], C[i + 1], v - i); }
}

public class Profile { public string Name = "Обычный", Game = ""; public double Bright = 1; public List<Layer> Layers = new List<Layer>(); }

public class Engine {
    public static readonly string[][] Kinds = {
        new[]{"static","Заливка"}, new[]{"wave","Волна"}, new[]{"wheel","Колесо"}, new[]{"spectrum","Смена цветов"}, new[]{"breath","Дыхание"},
        new[]{"stars","Звёзды"}, new[]{"fire","Огонь"}, new[]{"press","Вспышка от нажатия"}, new[]{"ripple","Круги от нажатия"}, new[]{"latch","Залипание"}, new[]{"eq","Эквалайзер звука"}, new[]{"level","Уровень звука"},
        new[]{"volume","Громкость Windows"}, new[]{"screen","Цвет экрана"} };
    public static readonly string[][] SideKinds = { new[]{"dots","Мои точки"}, new[]{"grad","Мой градиент"}, new[]{"static","Один цвет"}, new[]{"wave","Волна"}, new[]{"snake","Змейка"}, new[]{"breath","Дыхание"}, new[]{"spectrum","Смена цветов"}, new[]{"off","Выключены"} };
    public readonly Sound Sound = new Sound(); public readonly Screen16 Screen = new Screen16(); public double T;
    struct Hit { public int Hid; public double At, Hue; } readonly List<Hit> hits = new List<Hit>(); readonly double[] star = new double[Live.Leds], starHue = new double[Live.Leds]; readonly Random rnd = new Random(), luck = new Random(77);
    /// Каждое нажатие получает свой случайный оттенок, заметно не похожий на прошлый.
    readonly Dictionary<int, int> taps = new Dictionary<int, int>(); readonly Dictionary<int, double> tapHue = new Dictionary<int, double>(); int cycle;           // залипание: какой по счёту цвет горит, нет в списке: погасла; cycle 0: слоя нет
    public void Unlatch() { lock (hits) taps.Clear(); }
    class Cover { public Rgb C; public double Until; } readonly Dictionary<int, Cover> covers = new Dictionary<int, Cover>();
    /// Цвет поверх всех слоёв от имени макроса. keys пусто: вся клавиатура; ms 0: пока не вернут.
    public void Paint(IEnumerable<int> keys, Rgb c, int ms) { lock (covers) foreach (int k in keys ?? Board.Keys.Select(x => x.Hid)) covers[k] = new Cover { C = c, Until = ms > 0 ? T + ms / 1000.0 : double.MaxValue }; }
    public void Unpaint(IEnumerable<int> keys) { lock (covers) if (keys == null) covers.Clear(); else foreach (int k in keys) covers.Remove(k); }
    public void Press(int hid) { lock (hits) { if (cycle > 0) { int n; taps.TryGetValue(hid, out n); n = (n + 1) % cycle; if (n == 0) taps.Remove(hid); else { taps[hid] = n; tapHue[hid] = luck.NextDouble(); } } double old = hits.Count > 0 ? hits[hits.Count - 1].Hue : 0; hits.Add(new Hit { Hid = hid, At = T, Hue = (old + .15 + luck.NextDouble() * .7) % 1 }); if (hits.Count > 40) hits.RemoveAt(0); } }

    static bool Has(Profile p, params string[] k) { foreach (var l in p.Layers) if (l.On && Array.IndexOf(k, l.Kind) >= 0) return true; return false; }

    public Rgb[] Frame(Profile p, double dt, bool live) {
        T += dt; if (live && Has(p, "eq", "level", "volume")) Sound.Update(dt); if (live && Has(p, "screen")) Screen.Update(dt);
        Hit[] now; lock (hits) { var la = p.Layers.LastOrDefault(l => l.On && l.Kind == "latch"); cycle = la == null ? 0 : la.Random ? 2 : la.Colors.Count + 1; if (cycle == 0) taps.Clear(); hits.RemoveAll(h => T - h.At > 4); now = hits.ToArray(); }
        var sky = p.Layers.FirstOrDefault(l => l.On && l.Kind == "stars"); double rate = sky == null ? 1 : .3 + sky.Speed * 1.4;
        for (int i = 0; i < star.Length; i++) star[i] = Math.Max(0, star[i] - dt * .9 * rate);
        if (sky != null) for (int i = 0; i < 3; i++) if (rnd.NextDouble() < dt * 9 * rate) { int n = Board.Keys[rnd.Next(Board.Keys.Length)].Led; star[n] = 1; starHue[n] = rnd.NextDouble(); }
        var o = new Rgb[Live.Leds];
        foreach (var l in p.Layers) if (l.On) {
            var g = new Fade(l); bool from = l.Kind == "ripple" && l.Only.Count > 0; var mine = from ? now.Where(h => l.Only.Contains(h.Hid.ToString())).ToArray() : now;      // у кругов выбранные клавиши их запускают, а видны круги везде
            foreach (var k in Board.Keys) { if (!from && l.Only.Count > 0 && !l.Only.Contains(k.Hid.ToString())) continue; double q; var c = Color(l, g, k.CX, k.CY, k, mine, out q); o[k.Led] = Rgb.Mix(o[k.Led], c, Math.Max(0, Math.Min(1, q)) * l.Opacity); }
        }
        lock (covers) if (covers.Count > 0) { foreach (var k in covers.Where(x => x.Value.Until <= T).Select(x => x.Key).ToList()) covers.Remove(k); Cover v; foreach (var k in Board.Keys) if (covers.TryGetValue(k.Hid, out v)) o[k.Led] = Rgb.Mix(o[k.Led], v.C, Math.Min(1, (v.Until - T) / .15)); }
        for (int i = 0; i < o.Length; i++) o[i] = new Rgb(o[i].R * p.Bright, o[i].G * p.Bright, o[i].B * p.Bright);
        return o;
    }
    /// Точка боковой полоски: up от 0 внизу до 1 вверху.
    public Rgb Strip(Layer l, double up) {
        double s = l.Speed * 2, q = 1, d = up - T * s * 1.2; var c = l.Colors.Count > 0 ? Rgb.Parse(l.Colors[0]) : new Rgb();
        switch (l.Kind) {
            case "grad": c = Fade.At(l, up); break;
            case "static": break;
            case "wave": if (l.Random) c = Rgb.Hue(d); else q = .5 + .5 * Math.Cos(d * 2 * Math.PI); break;
            case "snake": int head = (int)(T * s * 24) % 19, at = (int)Math.Round((1 - up) * 18); q = (head - at + 19) % 19 < 4 ? 1 : 0; if (l.Random) c = Rgb.Hue((int)(T * s * 24) / 19 * .17); break;      // сверху вниз, короткая, скачками
            case "breath": d = T * s * 2.5 / (2 * Math.PI); q = .5 - .5 * Math.Cos(d * 2 * Math.PI); if (l.Random) c = Rgb.Hue(Math.Floor(d) * .15); break;
            case "spectrum": c = Rgb.Hue(T * s * .15); break;
            default: q = 0; break;
        }
        return Rgb.Mix(new Rgb(), c, q * l.Opacity);
    }

    Rgb Color(Layer l, Fade g, double x, double y, Key k, Hit[] now, out double q) {
        double s = l.Speed * 2, w = .3 + l.Size * 1.7, d, turn = l.Dir % 2 == 0 ? 1 : -1; q = 1; Hit best; bool any;
        switch (l.Kind) {
            case "static": string c; if (l.Paint.TryGetValue(k.Hid.ToString(), out c)) return Rgb.Parse(c); q = l.Bare ? 0 : 1; return g.C[0];
            case "wave": return g.At((l.Dir < 2 ? x : y * .37) / w - turn * T * s * .5);
            case "wheel": return g.At(Math.Atan2((y - l.CY) * .37, x - l.CX) / (2 * Math.PI) - turn * T * s * .4);
            case "spectrum": return g.At(T * s * .15);
            case "breath": d = T * s * 2.5 / (2 * Math.PI); q = .5 - .5 * Math.Cos(d * 2 * Math.PI); return g.C[(int)(Math.Floor(d) % g.C.Length)];
            case "stars": q = star[k.Led]; return l.Random ? Rgb.Hue(starHue[k.Led]) : g.C[(int)(starHue[k.Led] * .9999 * g.C.Length)];
            case "fire": d = .5 + .25 * Math.Sin(x * 23 + T * s * 7) + .25 * Math.Sin(x * 41 - T * s * 11 + y * 5); q = Math.Max(0, Math.Min(1, d * (.35 + y))); return g.At(q * q);
            case "press":
                double life = 1 / (.6 + s), age = 9; best = new Hit(); foreach (var h in now) if (h.Hid == k.Hid && T - h.At < age) { age = T - h.At; best = h; }
                d = age / life; if (d >= 1) { q = 0; return new Rgb(); } if (l.Random || g.C.Length == 1) { q = 1 - d; return l.Random ? Rgb.Hue(best.Hue) : g.C[0]; }
                q = Math.Min(1, (1 - d) / .3); return g.Age(d / .7);                      // проходит все цвета и гаснет последним
            case "latch": int count; double hue; lock (hits) { taps.TryGetValue(k.Hid, out count); tapHue.TryGetValue(k.Hid, out hue); } if (count == 0) { q = 0; return new Rgb(); } return l.Random ? Rgb.Hue(hue) : g.C[Math.Min(count, g.C.Length) - 1];      // после последнего цвета снова слой ниже
            case "ripple":
                q = 0; any = false; best = new Hit(); double far = 0;
                foreach (var h in now) foreach (var o in Board.Keys) if (o.Hid == h.Hid) { double r = (T - h.At) * (.25 + s * .6); if (r >= 1.2) continue; double v = (1 - Math.Abs(Math.Sqrt((x - o.CX) * (x - o.CX) + (y - o.CY) * (y - o.CY) * .134) - r) / (.04 + l.Size * .1)) * (1 - r / 1.2); if (v > q) { q = v; best = h; far = r; any = true; } }
                return !any ? new Rgb() : l.Random ? Rgb.Hue(best.Hue) : g.Age(far / 1.1);
            case "eq": d = Math.Min(1, Sound.Spectrum[(int)Math.Min(Sound.Bands - 1, x * Sound.Bands)] * (.5 + l.Size)); q = d < .03 ? 0 : Math.Max(0, Math.Min(1, (d - (1 - y) * .9) * 6 + .5)); return g.At(1 - y);
            case "level": q = Fill(Math.Min(1.1, Sound.Level * (.5 + l.Size)), x); return g.At(x);
            case "volume": if (k.Hid < 58 || k.Hid > 69) { q = 0; return new Rgb(); } d = (k.Hid - 58) / 12.0; q = Sound.Mute ? 0 : Fill(Sound.Volume, d); return g.At(d);
            case "screen": return Screen.At(x, y);
        }
        q = 0; return new Rgb();
    }
    static double Fill(double v, double at) { return Math.Max(0, Math.Min(1, (v - at) * 12)); }
}
