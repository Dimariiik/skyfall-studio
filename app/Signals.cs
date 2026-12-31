// Чем ещё можно запустить макрос: разные действия одной клавиши и события компьютера.
using System;
using System.Collections.Generic;
using System.Linq;

/// Одна клавиша, три повода: нажал, держу, отпустил. Номера макросов, -1: ничего.
public class Multi {
    public int Press = -1, Hold = -1, Release = -1, HoldMs = 350; public bool Loop, Split;       // Loop: повторять, пока держу; Split: после зажатия отпускание не считается
    public bool Good(int macros) { return new[] { Press, Hold, Release }.All(i => i >= -1 && i < macros) && HoldMs >= 50 && HoldMs <= 10000; }
    static int Move(int i, int gone) { return i == gone ? -1 : i > gone ? i - 1 : i; }
    public void Drop(int gone) { Press = Move(Press, gone); Hold = Move(Hold, gone); Release = Move(Release, gone); }
}

/// Правило: случилось событие, запускаем макрос.
public class Signal {
    public string When = "open", Text = ""; public int Macro = -1, Min = 30; public int[] Days = { 1, 2, 3, 4, 5, 6, 0 }; public bool On = true, Here;       // Here: только пока выбран этот пресет
    public static readonly string[][] Kinds = {                                         // вид, фраза, значок, раздел
        new[]{"open","Запустилась программа","\uE768","Программы"}, new[]{"close","Закрылась программа","\uE711","Программы"}, new[]{"front","Программа вышла на передний план","\uE8A7","Программы"},
        new[]{"time","Наступило время","\uE823","Время"}, new[]{"every","Каждые несколько минут","\uE72C","Время"}, new[]{"idle","Я отошёл от компьютера","\uE708","Время"}, new[]{"back","Я вернулся","\uE706","Время"},
        new[]{"start","Запустилась Skyfall Studio","\uE7E8","Клавиатура"}, new[]{"link","Клавиатура подключилась кабелем","\uE765","Клавиатура"}, new[]{"preset","Включился этот пресет","\uE8AB","Клавиатура"} };
    public static string[] Kind(string w) { return Kinds.FirstOrDefault(k => k[0] == w); }
    public bool App { get { return When == "open" || When == "close" || When == "front"; } }
    public static Signal Make(string w) { return new Signal { When = w, Text = w == "time" ? "09:00" : "", Min = w == "every" ? 30 : 5 }; }
    public static bool Clock(string s, out int minutes) { TimeSpan t; minutes = 0; if (!TimeSpan.TryParseExact((s ?? "").Trim(), new[] { "h\\:mm", "hh\\:mm" }, null, out t)) return false; minutes = (int)t.TotalMinutes; return minutes < 1440; }
    public bool Good(int macros) { int m; return Kind(When) != null && Text != null && Text.Length < 300 && Macro >= -1 && Macro < macros && Min >= 1 && Min <= 1440 && Days != null && Days.All(d => d >= 0 && d < 7) && (When != "time" || Clock(Text, out m)); }

    /// Что происходит на компьютере прямо сейчас.
    public class State { public HashSet<string> Apps = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public string Front = "", Preset = ""; public DateTime Time; public double Idle; public bool Link; }
    static string Exe(string s) { s = s.Trim().Trim('"'); int i = s.LastIndexOfAny(new[] { '\\', '/' }); s = s.Substring(i + 1); return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s; }
    /// Случилось ли событие между двумя взглядами. was равно null: программа только что запустилась. owner: чей это пресет.
    public bool Fired(State was, State now, DateTime begin, string owner) {
        if (!On || Macro < 0) return false; if (was == null) return When == "start"; string a = App ? Exe(Text) : ""; if (App && a == "") return false; int m;
        switch (When) {
            case "open": return now.Apps.Contains(a) && !was.Apps.Contains(a);
            case "close": return !now.Apps.Contains(a) && was.Apps.Contains(a);
            case "front": return string.Equals(now.Front, a, StringComparison.OrdinalIgnoreCase) && !string.Equals(was.Front, a, StringComparison.OrdinalIgnoreCase);
            case "time": if (!Clock(Text, out m)) return false; var at = now.Time.Date.AddMinutes(m); return was.Time < at && now.Time >= at && (now.Time - at).TotalMinutes < 2 && Days.Contains((int)now.Time.DayOfWeek);
            case "every": return Math.Floor((now.Time - begin).TotalMinutes / Min) > Math.Floor((was.Time - begin).TotalMinutes / Min);
            case "idle": return was.Idle < Min * 60 && now.Idle >= Min * 60;
            case "back": return was.Idle >= Min * 60 && now.Idle < Min * 60;
            case "link": return now.Link && !was.Link;
            case "preset": return now.Preset == owner && was.Preset != owner;
        }
        return false;
    }
}
