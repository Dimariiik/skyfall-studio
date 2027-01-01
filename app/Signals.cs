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
    public string When = "open", Text = ""; public int Macro = -1, Min = 30; public int[] Days = { 1, 2, 3, 4, 5, 6, 0 }; public bool On = true, Here, Until;       // Here: только пока выбран этот пресет
    /// Until: остановить макрос, когда повод закончился. Since: с какого момента считаем минуты, Last: когда срабатывало, в файл не пишутся.
    [System.Web.Script.Serialization.ScriptIgnore] public DateTime Since, Last; [System.Web.Script.Serialization.ScriptIgnore] public int Every;
    public static readonly string[][] Kinds = {                                         // вид, фраза, значок, раздел
        new[]{"whileopen","Пока программа открыта","\uE7B3","Программы"}, new[]{"whilefront","Пока я в этой программе","\uE7F4","Программы"},
        new[]{"open","Запустилась программа","\uE768","Программы"}, new[]{"close","Закрылась программа","\uE711","Программы"}, new[]{"front","Программа вышла на передний план","\uE8A7","Программы"},
        new[]{"time","Наступило время","\uE823","Время"}, new[]{"every","Каждые несколько минут","\uE72C","Время"}, new[]{"idle","Я отошёл от компьютера","\uE708","Время"}, new[]{"back","Я вернулся","\uE706","Время"},
        new[]{"start","Запустилась Skyfall Studio","\uE7E8","Клавиатура"}, new[]{"link","Клавиатура подключилась кабелем","\uE765","Клавиатура"}, new[]{"preset","Включился этот пресет","\uE8AB","Клавиатура"} };
    public static string[] Kind(string w) { return Kinds.FirstOrDefault(k => k[0] == w); }
    /// Длится, а не случается: макрос держится всё время, пока это правда.
    [System.Web.Script.Serialization.ScriptIgnore] public bool While { get { return When == "whileopen" || When == "whilefront"; } }
    public bool Active(State now, string owner) { string a = Exe(Text); return While && On && Macro >= 0 && a != "" && !(Here && now.Preset != owner) && (When == "whileopen" ? now.Apps.Contains(a) : Same(now.Front, a)); }
    public bool App { get { return While || When == "open" || When == "close" || When == "front"; } }
    public static Signal Make(string w) { return new Signal { When = w, Text = w == "time" ? "09:00" : "", Min = w == "every" ? 30 : 5 }; }
    public static bool Clock(string s, out int minutes) { TimeSpan t; minutes = 0; if (!TimeSpan.TryParseExact((s ?? "").Trim(), new[] { "h\\:mm", "hh\\:mm" }, null, out t)) return false; minutes = (int)t.TotalMinutes; return minutes < 1440; }
    public bool Good(int macros) { int m; return Kind(When) != null && Text != null && Text.Length < 300 && Macro >= -1 && Macro < macros && Min >= 1 && Min <= 1440 && Days != null && Days.All(d => d >= 0 && d < 7) && (When != "time" || Clock(Text, out m)); }

    /// Что происходит на компьютере прямо сейчас.
    public class State { public HashSet<string> Apps = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public string Front = "", Preset = ""; public DateTime Time, Gone; public double Idle; public bool Link, Listed; }
    /// Посмотреть на компьютер. Список программ берём, только если он кому-то нужен. Программа, которая закрывается прямо сейчас, остальных из списка не выбивает.
    public static State Look(State was, bool apps, string front, string preset, bool cable, double idle, DateTime time) {
        var s = new State { Time = time, Idle = idle, Preset = preset, Listed = apps, Front = front == "" && was != null ? was.Front : front };      // между окнами переднего нет совсем, это не уход из программы
        if (apps) foreach (var x in System.Diagnostics.Process.GetProcesses()) using (x) try { s.Apps.Add(x.ProcessName); } catch (InvalidOperationException) { }
        if (was != null && apps && !was.Listed) was.Apps = s.Apps;                            // список только что понадобился: всё, что уже открыто, событием не считаем
        s.Link = cable; s.Gone = was == null || was.Link ? time : was.Gone; if (cable && was != null && !was.Link && (time - was.Gone).TotalSeconds < 4) was.Link = true; return s;      // обрыв на пару секунд и клавиатура, найденная сразу после запуска, подключением не считаются
    }
    /// Повод ещё длится? Только для событий, у которых есть конец.
    public static readonly Dictionary<string, string> Ends = new Dictionary<string, string> { { "open", "программа закроется" }, { "front", "перейду в другое окно" }, { "idle", "я вернусь" }, { "link", "кабель отключат" }, { "preset", "пресет сменится" } };
    public bool Over(State was, State now, string owner) {
        if (!Until || was == null) return false; string a = App ? Exe(Text) : "";
        switch (When) { case "open": return !now.Apps.Contains(a) && was.Apps.Contains(a); case "front": return !Same(now.Front, a) && Same(was.Front, a); case "idle": return was.Idle >= Min * 60 && now.Idle < Min * 60; case "link": return !now.Link && was.Link; case "preset": return now.Preset != owner && was.Preset == owner; } return false;
    }
    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    public static string Exe(string s) { s = s.Trim().Trim('"'); int i = s.LastIndexOfAny(new[] { '\\', '/' }); s = s.Substring(i + 1); return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s; }
    /// Случилось ли событие между двумя взглядами. was равно null: программа только что запустилась. owner: чей это пресет.
    public bool Fired(State was, State now, string owner) {
        if (!On || Macro < 0) { Since = DateTime.MinValue; return false; } if (Since == DateTime.MinValue || Every != Min) { Since = now.Time; Every = Min; } if (was == null) return When == "start"; string a = App ? Exe(Text) : ""; if (App && a == "") return false; int m;
        switch (When) {
            case "open": return now.Apps.Contains(a) && !was.Apps.Contains(a);
            case "close": return !now.Apps.Contains(a) && was.Apps.Contains(a);
            case "front": if (!Same(now.Front, a) || Same(was.Front, a) || (now.Time - Last).TotalSeconds < 3) return false; Last = now.Time; return true;      // мелькнуло другое окно: второй раз не запускаем
            case "time": if (!Clock(Text, out m)) return false; var at = now.Time.Date.AddMinutes(m); return was.Time < at && now.Time >= at && (now.Time - at).TotalMinutes < 2 && Days.Contains((int)now.Time.DayOfWeek);
            case "every": if ((now.Time - Since).TotalMinutes < Min && now.Time >= Since) return false; Since = now.Time; return true;      // считаем от включения события
            case "idle": return was.Idle < Min * 60 && now.Idle >= Min * 60;
            case "back": return was.Idle >= Min * 60 && now.Idle < Min * 60;
            case "link": return now.Link && !was.Link;
            case "preset": return now.Preset == owner && was.Preset != owner;
        }
        return false;
    }
}

/// Пресет для игры: включается, когда игра вышла вперёд, и возвращается прежний, когда из неё ушли. Если выбрать другой пресет руками, не спорит.
public class GamePreset {
    string front = "", before, mine; double away = -1; static readonly string me = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
    /// Какой пресет включить. null: оставить как есть.
    public string Next(List<string[]> all, string current, string now, double at) {
        if (now == "" || now == me) return null; var hit = all.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p[1]) && string.Equals(p[1].Trim().Replace(".exe", ""), now, StringComparison.OrdinalIgnoreCase)); bool fresh = now != front; front = now;
        if (hit != null) { away = -1; if (!fresh || hit[0] == current) return null; if (mine == null || current != mine) before = current; mine = hit[0]; return mine; }
        if (mine == null) return null; if (current != mine) { mine = null; return null; } if (away < 0) away = at; if (at - away < 3) return null; var back = before; mine = null; away = -1; return all.Any(p => p[0] == back) ? back : null;
    }
}
