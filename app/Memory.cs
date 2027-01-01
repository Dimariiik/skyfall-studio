// Запись в память клавиатуры: назначения клавиш и рисунок полосок. Только по кнопке, перед первой записью делается копия.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

public interface IMemory : ILink { byte[] Ask(params byte[] cmd); byte[] Peek(params byte[] cmd); byte[] Once(byte[] packet); }

public static class Memory {
    /// Команда на 64 байта с нулевым номером отчёта. eighth: контрольная сумма в восьмом байте, как у подсветки.
    public static byte[] Pack(byte[] head, byte[] body, bool eighth) {
        var d = new byte[65]; Array.Copy(head, 0, d, 1, Math.Min(8, head.Length)); if (body != null) Array.Copy(body, 0, d, 9, Math.Min(56, body.Length));
        int at = eighth ? 9 : 8, sum = 0; for (int i = 1; i < at; i++) sum += d[i]; d[at] = (byte)(255 - (sum & 255)); return d;
    }
    public static byte[] KeyPacket(int layer, int slot, byte[] code) { var b = new byte[56]; Array.Copy(code, b, 4); return Pack(new byte[] { 0x0A, (byte)layer, (byte)slot, 0, 0, 1, 0 }, b, false); }
    public static byte[] Factory(Key k) { if (k.Hid > 2000) return new byte[] { 3, 0, new byte[] { 0xEA, 0xE9, 0xE2 }[k.Hid - 2001], 0 }; return k.Hid == 1000 ? new byte[] { 10, 1, 0, 0 } : new byte[] { 0, 0, (byte)k.Hid, 0 }; }

    public static byte[] ReadKeys(IMemory m, int layer) {
        var o = new List<byte>(); for (byte p = 0; p < 8; p++) o.AddRange(m.Ask(0x8A, (byte)layer, 255, p)); return o.ToArray();
    }
    static string CopyName(int layer) { return layer == 0 ? "клавиши" : "клавиши, слой " + (layer + 1); }
    public static bool Touched(string dir, int layer) { return File.Exists(Path.Combine(dir, "копия " + CopyName(layer) + ".txt")); }
    /// Каким слой был до самой первой записи.
    static byte[] Before(string dir, int layer, byte[] now) { try { var b = File.ReadAllText(Path.Combine(dir, "копия " + CopyName(layer) + ".txt")).Trim().Split('-').Select(x => Convert.ToByte(x, 16)).ToArray(); return b.Length == now.Length ? b : now; } catch (FormatException) { return now; } }
    /// Записать назначения слоя и сверить. Возвращает, сколько клавиш изменено.
    public static int WriteKeys(IMemory m, Dictionary<string, string> binds, string dir, int layer = 0) {
        var now = ReadKeys(m, layer); Backup(dir, CopyName(layer), now); var was = Before(dir, layer, now); int n = 0; string s;
        Func<Key, byte[]> want = k => (binds.TryGetValue(k.Hid.ToString(), out s) ? Bind.Code(s) : null) ?? was.Skip(k.Slot * 4).Take(4).ToArray(); var keys = Board.All.Where(k => k.Hid != 1000).ToArray();
        foreach (var k in keys) { var w = want(k); if (Same(now, k.Slot * 4, w)) continue; if (!m.Send(KeyPacket(layer, k.Slot, w))) throw new IOException("клавиатура не приняла клавишу " + k.Name); Thread.Sleep(60); n++; }
        if (n > 0) { Thread.Sleep(300); var after = ReadKeys(m, layer); foreach (var k in keys) if (!Same(after, k.Slot * 4, want(k))) throw new IOException("клавиша " + k.Name + " не записалась"); }
        return n;
    }
    /// Каким базовым слоем клавиатура пользуется.
    public static int UseLayer(IMemory m, int layer) { if (m.Ask(0x84)[1] == layer) return 0; if (!m.Send(Pack(new byte[] { 0x04, (byte)layer }, null, false))) throw new IOException("слой клавиш не переключился"); Thread.Sleep(150); if (m.Ask(0x84)[1] != layer) throw new IOException("слой клавиш не переключился"); return 1; }
    public static bool Same(byte[] a, int at, byte[] b) { for (int i = 0; i < 4; i++) if (a[at + i] != b[i]) return false; return true; }

    public const byte Slot = 4;                       // пятая ячейка рисунков
    public static IEnumerable<byte[]> PicturePackets(byte cmd, Rgb[] side) {
        var raw = new byte[378]; for (int i = 0; i < side.Length; i++) { raw[i * 3] = Rgb.Byte(side[i].R); raw[i * 3 + 1] = Rgb.Byte(side[i].G); raw[i * 3 + 2] = Rgb.Byte(side[i].B); }
        for (int p = 0; p < 7; p++) { int n = p == 6 ? 42 : 56; var b = new byte[56]; Array.Copy(raw, p * 56, b, 0, n); yield return Pack(new byte[] { cmd, Slot, 255, (byte)p, (byte)n, (byte)(p == 6 ? 1 : 0), 0 }, b, false); }
    }
    public static void Backup(string dir, string what, byte[] data) {
        var f = Path.Combine(dir, "копия " + what + ".txt"); if (!File.Exists(f)) File.WriteAllText(f, BitConverter.ToString(data), Encoding.UTF8);   // самая первая, больше не трогаем
    }
}

/// Что можно повесить на клавишу. Записано как "код клавиатуры": четыре байта через запятую.
public static class Bind {
    static string K(int hid) { return "0,0," + hid + ",0"; }
    static string C(int use) { return "3,0," + (use & 255) + "," + (use >> 8); }
    static string M(int mod, int hid) { return "0," + mod + "," + hid + ",0"; }
    public const string Off = "0,0,0,0";
    public static readonly string[] Fkeys = Enumerable.Range(1, 24).SelectMany(i => new[] { "F" + i, K(i < 13 ? 57 + i : 91 + i) }).ToArray();
    public static readonly string[] Extra = { "Home", K(74), "End", K(77), "Scroll Lock", K(71), "Pause", K(72), "Меню", K(101), "Правый Win", K(231), "Num Lock", K(83), "Num 0", K(98), "Num 1", K(89), "Num 2", K(90), "Num 3", K(91), "Num 4", K(92), "Num 5", K(93), "Num 6", K(94), "Num 7", K(95), "Num 8", K(96), "Num 9", K(97), "Num .", K(99), "Num Enter", K(88), "Num +", K(87), "Num −", K(86), "Num ×", K(85), "Num ÷", K(84) };
    public static readonly string[] Media = { "Предыдущий", C(0xB6), "Пауза / играть", C(0xCD), "Следующий", C(0xB5), "Стоп", C(0xB7), "Тише", C(0xEA), "Громче", C(0xE9), "Без звука", C(0xE2) };
    public static readonly string[] Mouse = { "Mouse 1", "1,0,240,0", "Mouse 2", "1,0,241,0", "Mouse 3", "1,0,242,0", "Mouse 4", "1,0,243,0", "Mouse 5", "1,0,244,0" };
    /// Сочетание, что делает, код.
    static readonly int[] ControlHid = { 80, 81, 82, 79, 41, 43, 57, 42, 40, 44, 73, 76, 74, 77, 75, 78, 70, 71, 72, 101, 224, 225, 226, 227, 228, 229, 230, 231 };
    public static readonly string[] Control = ControlHid.Select(K).ToArray(), Letters = Enumerable.Range(4, 36).Concat(Enumerable.Range(45, 12)).Where(h => Board.Keys.Any(k => k.Hid == h)).Select(K).ToArray(), Numpad = Enumerable.Range(83, 17).Select(K).ToArray();
    public static readonly string[][] Combos = { new[] { "Ctrl+C", "Копировать", M(224, 6) }, new[] { "Ctrl+V", "Вставить", M(224, 25) }, new[] { "Ctrl+X", "Вырезать", M(224, 27) }, new[] { "Ctrl+Z", "Отменить", M(224, 29) }, new[] { "Ctrl+Y", "Вернуть отменённое", M(224, 28) }, new[] { "Ctrl+A", "Выделить всё", M(224, 4) }, new[] { "Ctrl+S", "Сохранить", M(224, 22) }, new[] { "Ctrl+F", "Найти", M(224, 9) }, new[] { "Alt+Tab", "Переключить окно", M(226, 43) }, new[] { "Alt+F4", "Закрыть окно", M(226, 61) }, new[] { "Win+D", "Рабочий стол", M(227, 7) }, new[] { "Win+E", "Проводник", M(227, 8) }, new[] { "Win+L", "Заблокировать ПК", M(227, 15) }, new[] { "Win+V", "Журнал буфера обмена", M(227, 25) } };
    /// Из списка убраны, но в старых профилях могут встретиться.
    static readonly string[] Old = { "Яркость экрана меньше", C(0x70), "Яркость экрана больше", C(0x6F), "Калькулятор", C(0x192), "Проводник", C(0x194), "Почта", C(0x18A), "Плеер", C(0x183), "Браузер", C(0x223), "Назад", C(0x224), "Вперёд", C(0x225), "Обновить", C(0x227), "Поиск", C(0x221) };
    static readonly Dictionary<string, string> Names = Pairs(Media, Mouse, Old, Extra, Fkeys);
    static Dictionary<string, string> Pairs(params string[][] all) { var d = new Dictionary<string, string>(); foreach (var g in all) for (int i = 0; i + 1 < g.Length; i += 2) d[g[i + 1]] = g[i]; return d; }

    public static byte[] Code(string s) { var p = (s ?? "").Split(','); byte v; if (p.Length != 4) return null; var o = new byte[4]; for (int i = 0; i < 4; i++) { if (!byte.TryParse(p[i], out v)) return null; o[i] = v; } return o; }
    /// Своя пометка для клавиши с разными макросами на нажатие, зажатие и отпускание. В клавиатуру не пишется, вместо неё идёт F13–F24.
    public static int MultiIndex(string code) { var c = Code(code); return c != null && c[0] == 99 ? c[1] : -1; }
    public static string MultiCode(int i) { return "99," + i + ",0,0"; }
    public static int MacroIndex(string code) { var c = Code(code); return c != null && c[0] == 9 ? c[2] : -1; }
    /// Известный код или обычная клавиша, одна либо с одним Ctrl, Shift, Alt, Win. Макросы проверяются отдельно.
    public static bool Valid(string code) { var c = Code(code); return c != null && (Names.ContainsKey(code) || code == Off || c[0] == 0 && (c[1] == 0 && c[3] == 0 || Mod(c[1])) && c[2] >= 4 && c[2] <= 231 && (c[3] == 0 || c[3] >= 4 && c[3] <= 231)); }
    static bool Mod(int h) { return h >= 224 && h <= 231; }
    /// Что клавиша делает вместе с Fn без наших назначений.
    public static string FnUsual(Key k) { var c = Str(FnFactory.Code(k.Slot)); return c == Off ? "ничего" : "как было, «" + Name(c) + "»"; }
    /// Что делает системная клавиша, которую занимает сама клавиатура. Названия из программы HATOR и инструкций к Skyfall 80; чего там нет, помечено «похоже» или «точно не известно».
    public static string Built(byte[] c) {
        string s = Str(c); if (c[0] == 14) return c[2] < 3 ? "Bluetooth, устройство " + (c[2] + 1) : c[2] == 5 ? "похоже, связь через донгл 2.4 ГГц" : "переключение связи";
        if (c[0] == 13 && c[1] == 6) return c[2] == 128 ? "что-то со своими рисунками подсветки, точно не известно" : "похоже, твой рисунок подсветки " + (c[2] + 1);
        switch (s) {
            case "10,2,0,0": return "сброс клавиатуры до заводских настроек, если держать 3 секунды"; case "10,5,3,0": return "раскладка Windows или Mac, если держать 3 секунды"; case "10,3,0,0": return "блокировка клавиши Win"; case "10,8,0,0": return "показать заряд батареи";
            case "13,1,0,0": return "следующий эффект подсветки"; case "13,2,1,0": return "подсветка ярче"; case "13,2,2,0": return "подсветка тусклее"; case "13,3,1,0": case "13,3,2,0": return "скорость эффекта подсветки"; case "10,12,0,0": return "похоже, включить или выключить подсветку для экономии заряда";
        }
        return c[0] == 13 ? "что-то с подсветкой, точно не известно" : "служебная функция, точно не известно какая";
    }
    public static string Str(byte[] c) { return c[0] + "," + c[1] + "," + c[2] + "," + c[3]; }
    // Сочетание: до трёх клавиш, модификаторы впереди.
    static List<int> Parts(string code) { return Code(code).Skip(1).Where(x => x != 0).Select(x => (int)x).ToList(); }
    static string Join(List<int> p) { p = p.Where(Mod).Concat(p.Where(x => !Mod(x))).ToList(); return p.Count == 0 || p.Count > 3 ? null : p.Count == 1 ? K(p[0]) : p.Count == 2 ? M(p[0], p[1]) : "0," + p[0] + "," + p[1] + "," + p[2]; }
    public static bool IsKey(string code) { var c = Code(code); return c != null && c[0] == 0 && code != Off; }
    public static bool Has(string code, int hid) { return IsKey(code) && Parts(code).Contains(hid); }
    /// Добавить к сочетанию модификатор или убрать его. null: клавиш стало бы больше трёх.
    public static string Toggle(string code, int mod) { var p = Parts(code); if (p.Contains(mod)) { if (p.Count > 1) p.Remove(mod); } else p.Insert(0, mod); return Join(p); }
    /// Главная клавиша сочетания без модификаторов.
    public static string Bare(string code) { return K(Parts(code).Last()); }
    /// Сменить главную клавишу, модификаторы оставить.
    public static string Swap(string code, string key) { var p = Parts(code); var mods = p.Take(p.Count - 1).Where(Mod).ToList(); int h = Code(key)[2]; mods.Remove(h); mods.Add(h); return Join(mods); }
    public static string KeyName(int hid) { string n; if (hid == 1000) return "Fn"; if (hid >= 240 && hid <= 244) return "Mouse " + (hid - 239); foreach (var k in Board.All) if (k.Hid == hid) return k.Name == "" ? "Пробел" : (hid == 228 || hid == 229 || hid == 230 ? "Правый " : "") + k.Name; return Names.TryGetValue(K(hid), out n) ? n : "клавиша " + hid; }
    public static string Name(string code) {
        string n; if (MultiIndex(code) >= 0) return "Нажал / держу / отпустил"; int m = MacroIndex(code); if (m >= 0) return "Макрос " + (m + 1); if (code == Off) return "Отключена"; if (Names.TryGetValue(code, out n)) return n; var c = Code(code);
        return c == null || c[0] != 0 ? code : (c[1] == 0 ? "" : KeyName(c[1]) + "+") + KeyName(c[2]) + (c[3] == 0 ? "" : "+" + KeyName(c[3]));
    }
    /// Значок из шрифта Segoe MDL2 Assets, он есть в Windows 10 и 11. null: значка нет, писать словами.
    public static string Icon(string code) { int i = Array.IndexOf(Media, code); return i < 0 ? null : new[] { "\uE892", "\uE768\uE769", "\uE893", "\uE71A", "\uE993", "\uE995", "\uE74F" }[i / 2]; }
    /// Коротко, для рисунка клавиши.
    public static string Short(string code) { int i = Array.IndexOf(Mouse, code); return Icon(code) ?? (MultiIndex(code) >= 0 ? "↓•↑" : i >= 0 ? "M" + (i / 2 + 1) : code == Off ? "✕" : Name(code)); }

    /// Ловля нажатия: копит модификаторы, возвращает код. null: ждём дальше, пусто: столько вместе клавиатура не умеет.
    public static string Catch(List<int> mods, int hid, bool press) {
        bool mod = hid >= 224 && hid <= 231; if (mod && press) { if (!mods.Contains(hid)) mods.Add(hid); return null; }
        if (mod) { bool alone = mods.Count == 1 && mods[0] == hid; mods.Remove(hid); return alone ? K(hid) : null; }
        return !press ? null : Join(mods.Concat(new[] { hid }).ToList()) ?? "";
    }
}
