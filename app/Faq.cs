// FAQ по маленькой кнопке «?»: ответы на вопросы и готовые примеры, которые добавляются в пресет одной кнопкой.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

/// Готовый пример. Make каждый раз собирает всё заново, чтобы примеры не делили одни и те же блоки.
public class Sample {
    public string Group, Title, About, Then; public Func<Macro> Macro; public Func<Signal> Event; public Func<Layer> Layer;

    static readonly int[] Wasd = { 26, 4, 22, 7 };
    static Node Color(string c, int till, params int[] keys) { var n = Node.Make("light"); n.Text = c; n.N = till; n.Keys = keys.ToList(); return n; }
    static Node Wait(int ms) { var n = Node.Make("wait"); n.Ms = ms; return n; }
    static Node With(string t, Action<Node> set, params Node[] body) { var n = Node.Make(t); set(n); n.Body.AddRange(body); return n; }
    static Func<Macro> Script(string name, Func<Node[]> nodes) { return () => new Macro { Name = name, Nodes = nodes().ToList() }; }
    static Func<Signal> On(string when, Action<Signal> set) { return () => { var s = Signal.Make(when); set(s); return s; }; }
    const string Game = "Выбери игру кнопкой «Выбрать из открытых». Клавиши и цвет меняются кнопкой «Выбрать клавиши и цвет».", Key = "Нажми «Назначить на клавишу», выбери клавишу на схеме, потом макрос в разделе «Макросы» и нажми «Сохранить».";

    public static readonly Sample[] All = {
        new Sample { Group = "События: срабатывают сами", Title = "Мои клавиши горят, пока я в игре", About = "Пока окно игры активно, WASD красные. Свернул игру, и вернулся обычный цвет.", Then = Game, Event = On("whilefront", s => { }), Macro = Script("Клавиши для игры", () => new[] { Color("#ff0000", 0, Wasd) }) },
        new Sample { Group = "События: срабатывают сами", Title = "Клавиатура меняет цвет, пока открыта программа", About = "Вся клавиатура фиолетовая, пока запущен Discord, даже если его окно свёрнуто.", Then = "Вместо Discord можно вписать любую программу.", Event = On("whileopen", s => s.Text = "Discord"), Macro = Script("Цвет программы", () => new[] { Color("#8040ff", 0) }) },
        new Sample { Group = "События: срабатывают сами", Title = "Напоминание о перерыве", About = "Раз в час клавиатура три раза мигает оранжевым.", Then = "Поменяй минуты в событии, если час не подходит. «Проверить сейчас» покажет, как это выглядит.", Event = On("every", s => s.Min = 60), Macro = Script("Перерыв", () => new[] { With("loop", n => n.N = 3, With("light", n => { n.Text = "#ff8000"; n.N = 1; n.Ms = 500; n.Keys.Clear(); }), Wait(900)) }) },
        new Sample { Group = "События: срабатывают сами", Title = "Отошёл от компьютера, и клавиатура погасла", About = "Пять минут без дела, и клавиши гаснут. Вернулся, и всё горит снова.", Then = "Минуты меняются в событии.", Event = On("idle", s => { s.Min = 5; s.Until = true; }), Macro = Script("Погасить", () => new[] { Color("#000000", 0) }) },
        new Sample { Group = "События: срабатывают сами", Title = "Открыть программу по расписанию", About = "По будням в 09:00 открывается блокнот.", Then = "В макросе нажми «Обзор…» и выбери свою программу, время и дни поменяй в событии.", Event = On("time", s => s.Days = new[] { 1, 2, 3, 4, 5 }), Macro = Script("Открыть утром", () => new[] { With("run", n => n.Text = "notepad") }) },

        new Sample { Group = "Макросы на клавишу", Title = "Клавиша горит, пока нажата", About = "Держишь клавишу, она зелёная. Отпустил, и цвет вернулся.", Then = Key, Macro = Script("Горит, пока нажата", () => new[] { Color("#00ff00", 3, 0) }) },
        new Sample { Group = "Макросы на клавишу", Title = "Быстрые щелчки, пока держу клавишу", About = "Левая кнопка мыши щёлкает сама, пока клавиша зажата. В играх с античитом за это могут забанить.", Then = Key, Macro = Script("Быстрые щелчки", () => new[] { With("while", n => n.Arg = "own", With("key", n => { n.Code = "1,0,240,0"; n.Ms = 20; }), Wait(60)) }) },
        new Sample { Group = "Макросы на клавишу", Title = "Не давать компьютеру уснуть", About = "Раз в полминуты мышь чуть сдвигается и возвращается. Пока это включено, клавиша горит голубым. Нажми её ещё раз, чтобы выключить.", Then = Key, Macro = Script("Не засыпать", () => new[] { Color("#00c8ff", 0, 0), With("loop", n => n.Endless = true, With("path", n => n.Path.AddRange(new[] { 2, 0, 20, -2, 0, 20 })), Wait(30000)) }) },
        new Sample { Group = "Макросы на клавишу", Title = "Калькулятор", About = "Открывает программу. Так же можно открыть файл, папку или сайт.", Then = Key, Macro = Script("Калькулятор", () => new[] { With("run", n => n.Text = "calc") }) },
        new Sample { Group = "Макросы на клавишу", Title = "Запустить свой батник", About = "Запускает .bat или .cmd. Его можно скопировать к программе, и он переедет вместе с ней на другой ПК.", Then = "В блоке нажми «Обзор…» и выбери файл. Потом «Назначить на клавишу».", Macro = Script("Мой батник", () => new[] { With("run", n => { }) }) },
        new Sample { Group = "Макросы на клавишу", Title = "Команда в консоль", About = "Показывает настройки сети в окне консоли. Команду можно заменить любой своей.", Then = Key, Macro = Script("Сеть в консоли", () => new[] { With("cmd", n => { n.Text = "ipconfig"; n.Show = true; }) }) },
        new Sample { Group = "Макросы на клавишу", Title = "Напечатать готовый текст", About = "Вставляет фразу туда, где стоит курсор. Пароли так не храни: макрос лежит в обычном файле.", Then = "Впиши свой текст в блок. Потом «Назначить на клавишу».", Macro = Script("Готовый текст", () => new[] { With("text", n => n.Text = "Привет! Отвечу чуть позже.") }) },
        new Sample { Group = "Макросы на клавишу", Title = "Следующий пресет", About = "Каждое нажатие включает следующий пресет по кругу. Удобно повесить на крутилку.", Then = Key, Macro = Script("Следующий пресет", () => new[] { Node.Make("preset") }) },

        new Sample { Group = "Подсветка", Title = "WASD всегда белые", About = "Слой поверх остальных: горят только эти клавиши, под ними видно волну или любой другой эффект.", Then = "Води мышкой по схеме, чтобы добавить клавиши. Правая кнопка убирает.", Layer = () => { var l = global::Layer.Make("static"); l.Bare = true; foreach (int k in Wasd) l.Paint[k.ToString()] = "#ffffff"; return l; } },
        new Sample { Group = "Подсветка", Title = "Нажал и загорелась, нажал ещё раз и погасла", About = "Залипание на F1–F4. Удобно отмечать, что включено.", Then = "Клавиши меняются кнопкой «Клавиш: 4» справа. После выбора нажми «Готово».", Layer = () => { var l = global::Layer.Make("latch"); l.Only.AddRange(new[] { "58", "59", "60", "61" }); return l; } },
        new Sample { Group = "Подсветка", Title = "Круги только от WASD", About = "Круги расходятся по всей клавиатуре, но запускают их только выбранные клавиши.", Then = "Клавиши меняются кнопкой «Клавиш: 4» справа, цвета внизу.", Layer = () => { var l = global::Layer.Make("ripple"); l.Only.AddRange(Wasd.Select(k => k.ToString())); return l; } } };

    /// Положить пример в пресет. Возвращает причину, если не вышло.
    public string Put(Full p) {
        if (Macro != null && p.Macros.Count >= global::Macro.Slots) return "Больше " + global::Macro.Slots + " макросов в одном пресете нельзя, удали лишний";
        if (Macro != null) { var m = Macro(); m.Sync(); p.Macros.Add(m); if (Event != null) { var s = Event(); s.Macro = p.Macros.Count - 1; p.Events.Add(s); } } if (Layer != null) p.Layers.Add(Layer()); return null;
    }

    static string Time(int ms) { return ms >= 1000 ? (ms / 1000.0).ToString("0.##") + " с" : ms + " мс"; }
    /// Блок словами, как его прочитал бы человек.
    public static string Tell(Node n) {
        string keys = n.Keys.Count == 0 ? "вся клавиатура" : string.Join(", ", n.Keys.Select(k => k == 0 ? "клавиша макроса" : Bind.KeyName(k)).ToArray());
        switch (n.T) {
            case "light": return "Цвет клавиш: " + keys + new[] { ", держать до конца макроса", " на " + Time(n.Ms), ", пока не верну", ", пока нажата" }[n.N];
            case "wait": return "Пауза " + Time(n.Ms); case "loop": return n.Endless ? "Повторять без конца" : "Повторить, раз: " + n.N; case "key": return "Нажать: " + Bind.Name(n.Code) + ", держать " + Time(n.Ms);
            case "while": return "Пока " + (n.Arg == "own" ? "нажата клавиша макроса" : n.Arg == "key" ? "нажата " + Bind.Name(n.Code) : n.Arg == "open" ? "открыта программа " + n.Text : "я в программе " + n.Text); case "path": return n.Path.Count == 6 && n.Path[0] == -n.Path[3] && n.Path[1] == -n.Path[4] ? "Чуть сдвинуть мышь и вернуть обратно" : "Движение мыши";
            case "run": return "Открыть: " + (n.Text == "" ? "твой файл" : n.Text); case "cmd": return "Команда консоли: " + n.Text; case "text": return "Напечатать: " + n.Text; case "preset": return "Сменить пресет на " + (n.Text == "" ? "следующий" : n.Text); default: return Node.Kind(n.T)[1];
        }
    }
    public static string Tell(Signal s) { string w = Signal.Kind(s.When)[1]; return s.App ? w + ": " + (s.Text == "" ? "твоя игра" : s.Text) : s.When == "time" ? w + ": " + s.Text + " по будням" : s.When == "every" ? "Каждые " + s.Min + " минут" : s.When == "idle" ? w + ": " + s.Min + " минут без дела, до возвращения" : w; }
}

public partial class Main {
    const int Faq = 8; int topic, before; Border help;                                // before: вкладка, с которой открыли справку
    class Page { public string Name, Icon; public int Open = -1; public string[] Text; }                     // Text: вопрос, ответ, вопрос, ответ
    static readonly Page[] Pages = {
        new Page { Name = "С чего начать", Icon = "\uE80F", Open = Light, Text = new[] {
            "Как подключить клавиатуру?", "Кабелем или через донгл 2.4 ГГц. Программу HATOR закрой: вдвоём они мешают друг другу. Сверху появится надпись «на связи».",
            "Что делает «Сохранить»?", "Записывает открытую вкладку в память самой клавиатуры, и это работает без программы. Живые эффекты, события и часть макросов работают, только пока Skyfall Studio запущена.",
            "Что будет, если закрыть окно?", "Программа спрячется к часам и продолжит работать. Выйти совсем: правой кнопкой по значку у часов, «Выйти».",
            "Что такое пресет?", "Полный набор: подсветка, полоски, клавиши, макросы и события. Кнопка «+» вверху делает новый. В «Настройках» можно указать игру, и пресет включится сам, когда её окно активно.",
            "Как перенести всё на другой ПК?", "Скопируй папку с программой целиком. Пресеты лежат рядом с ней в файле profiles.json, а скопированные батники и картинки в папке «файлы макросов».",
            "Сделал что-то не то, как вернуть?", "Ctrl+Z отменяет последние изменения в программе. То, что уже записано в клавиатуру, поменяется после нового «Сохранить»." } },
        new Page { Name = "Подсветка и полоски", Icon = "\uE706", Open = Light, Text = new[] {
            "Как работают слои?", "Верхний слой перекрывает нижние. Зажми слой и тащи, чтобы поменять порядок. Глазок выключает слой, крестик удаляет.",
            "Как покрасить отдельные клавиши?", "Выбери цвет и веди мышкой по схеме. Правая кнопка стирает.",
            "Как включить эффект только на части клавиш?", "Выбери слой, справа нажми «Выбрать клавиши», проведи по нужным и нажми «Готово». У «Кругов от нажатия» выбранные клавиши их запускают, а идут круги по всей клавиатуре.",
            "Почему без провода эффекты не такие плавные?", "Донгл передаёт мало данных, вся картинка уходит за несколько посылок. Заливка, раскраска и залипание почти не страдают, волна и круги идут рывками.",
            "Почему на полосках меньше режимов?", "Там только то, что клавиатура умеет сама. Режим меняется сразу, рисунок по точкам появляется после «Сохранить»." } },
        new Page { Name = "Клавиши и крутилка", Icon = "\uE765", Open = Keys, Text = new[] {
            "Как переназначить клавишу?", "Нажми её на схеме, выбери внизу, чем она станет, и нажми «Сохранить». Вернуть: «Вернуть как было» и снова «Сохранить».",
            "Можно ли менять крутилку?", "Да, у неё три места на схеме: влево, вправо и нажатие.",
            "Зачем нужны F13–F24?", "Этих клавиш нет на обычной клавиатуре, поэтому они ни с чем не пересекаются. Их удобно назначать в Discord, OBS и играх.",
            "Что за слои 1–4 и Fn?", "Слои 1–4 это четыре разных набора назначений. Работает тот, что был выбран при «Сохранить». Слой Fn действует, пока зажата Fn.",
            "Почему некоторые клавиши серые?", "Их занимает сама клавиатура, например связь и яркость на Fn. Менять их нельзя. Наведи мышку, и увидишь, что делает клавиша. Для изменённых клавиш подсказка тоже есть." } },
        new Page { Name = "Макросы", Icon = "\uE81E", Open = Macros, Text = new[] {
            "Как сделать макрос?", "«Записать новый» запоминает твои нажатия, а с галочкой и движение мыши. «Собрать вручную» собирает его из блоков справа. Блоки можно перетаскивать, числа правятся прямо в них.",
            "Как повесить его на клавишу?", "Вкладка «Клавиши»: выбери клавишу, раздел «Макросы», нужный макрос и «Сохранить». Там же выбирается запуск: по нажатию, вкл / выкл или пока держу.",
            "Как сделать «пока нажата»?", "Три способа. Цвет: в блоке «Цвет клавиш» выбери «пока нажата». Действия по кругу: блок «Пока» и внутрь то, что повторять. Весь макрос: способ запуска «Пока держу».",
            "Можно ли разные макросы на нажатие и отпускание?", "Да. Вкладка «Клавиши», раздел «Макросы», «Настроить нажатие, зажатие и отпускание».",
            "Почему макросу нужна запущенная программа?", "Клавиатура сама умеет только клавиши, кнопки мыши и паузы, до 50 событий. Всё остальное выполняет Skyfall Studio. Что нужно твоему макросу, написано под его названием.",
            "Как остановить макрос?", "Ctrl+Alt+Q останавливает всё сразу. Бесконечный макрос останавливается и повторным нажатием его клавиши.",
            "Можно ли использовать макросы в играх?", "В играх с античитом, например в R6, за автоматические нажатия могут забанить. Макрос, который только меняет цвет, в игру ничего не нажимает." } },
        new Page { Name = "События", Icon = "\uE945", Open = Events, Text = new[] {
            "Что это?", "Макрос, который запускается сам: открылась программа, наступило время, ты отошёл от компьютера. Сначала макрос, потом событие, которое его запускает.",
            "«Запустилась» и «Пока открыта»: в чём разница?", "«Запустилась программа» срабатывает один раз, в момент запуска. «Пока программа открыта» держит макрос всё время и замечает программу, открытую раньше.",
            "«Пока открыта» и «Пока я в этой программе»?", "В первом случае окно может быть свёрнуто. Во втором оно должно быть активным, для игр обычно нужно это.",
            "Как узнать имя программы?", "Запусти её и нажми «Выбрать из открытых». Если в списке её нет, нажми «Взять через 3 с» и перейди в её окно.",
            "Как проверить, не дожидаясь события?", "Кнопка «Проверить сейчас». У событий «пока» нажми её ещё раз, чтобы остановить." } },
        new Page { Name = "Готовые примеры", Icon = "\uE8F1" },
        new Page { Name = "Если не работает", Icon = "\uE7BA", Text = new[] {
            "Клавиатура не находится", "Закрой программу HATOR, у часов тоже. Переткни кабель или донгл. Если клавиатура уснула без провода, нажми любую клавишу.",
            "Подключена, но круги и другие эффекты не идут", "Посмотри вверху справа. Если написано «Живых цветов нет», прошивка этой клавиатуры их не принимает: оставь один эффект и нажми «Сохранить», клавиатура нарисует его сама. Если такой надписи нет, нажми в «Настройках» «Скопировать сведения» и пришли текст автору.",
            "Событие не срабатывает", "Проверь по порядку: глазок у события включён, программа указана, макрос выбран и в нём есть блоки. Если стоит «Только пока выбран этот пресет», должен быть выбран этот пресет. «Проверить сейчас» покажет, работает ли сам макрос.",
            "Клавиши из события не загораются", "В блоке «Цвет клавиш» выбери клавиши на схеме. «Клавиша макроса» в событии не работает: её никто не нажимал.",
            "Макрос на клавише ничего не делает", "После назначения нужно «Сохранить» во вкладке «Клавиши». Если макросу нужна программа, она должна быть запущена.",
            "В игре нажатия не доходят", "Если игра запущена от имени администратора, запусти так же и Skyfall Studio.",
            "Подсветка гаснет сама", "В «Настройках» посмотри «Гасить подсветку». Без провода цвета останавливаются через минуту без дела, чтобы клавиатура могла уснуть.",
            "Печать или подсветка запаздывает без провода", "Выключи «Живые цвета без провода» в «Настройках» или сделай для донгла пресет без волны и кругов.",
            "Windows ругается на программу", "У неё нет цифровой подписи. «Подробнее», потом «Выполнить в любом случае»." } },
        new Page { Name = "Магниты и экранчик", Icon = "\uE9E9", Open = Mag, Text = new[] {
            "Как настроить глубину?", "Вкладка «Магниты»: выбери клавиши мышкой по схеме, поставь глубину и нажми «Сохранить».",
            "Что такое Rapid Trigger?", "Клавиша отпускается, как только пошла вверх, и нажимается снова, как только пошла вниз. Удобно для быстрых остановок в шутерах.",
            "Что такое Snap Tap?", "Из двух клавиш, например A и D, работает последняя нажатая. В некоторых играх запрещён, проверь правила.",
            "Клавиша срабатывает сама", "Сделай калибровку, кабель обязателен. Если не помогло, увеличь мёртвую зону.",
            "Как поставить картинку на экранчик?", "Вкладка «Экран», кабель обязателен. Картинка идёт несколько секунд, GIF несколько минут. Макрос тоже умеет менять картинку." } } };

    void DrawFaq() {
        if (topic == 7 && !Board.Mag) topic = 0; Head(left, "FAQ");
        for (int i = 0; i < Pages.Length; i++) { if (i == 7 && !Board.Mag) continue; int n = i; var b = Look.Button(Pages[i].Name, () => { topic = n; Draw(); ((ScrollViewer)mid.Parent).ScrollToTop(); }); Look.Mark(b, i == topic); Look.Add(left, b, 0, 0, 0, 5); }
        Note(left, "Версия " + Version.Number + ". Остановить все макросы: Ctrl+Alt+Q.", 8);
        var p = Pages[topic]; if (p.Text == null) { DrawSamples(); return; } var top = Look.Add(mid, new WrapPanel(), 0, 0, 0, 4); Look.Add(top, Icons.Glyph(p.Icon, 19, Look.Hot), 0, 0, 10); Look.Add(top, new TextBlock { Text = p.Name, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Look.Ink }, 0, 0, 16); if (p.Open >= 0) Chip(top, "Открыть вкладку «" + Tabs[p.Open] + "»", false, () => Go(p.Open));
        for (int i = 0; i < p.Text.Length; i += 2) { var q = Look.Add(mid, new TextBlock { Text = p.Text[i], FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Look.Hot, TextWrapping = TextWrapping.Wrap, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left }, 0, 11, 0, 3); var a = Look.Add(mid, Look.Text(p.Text[i + 1], 14, Look.Ink), 0, 0, 0, 2); a.MaxWidth = 720; a.HorizontalAlignment = HorizontalAlignment.Left; a.LineHeight = 20; }
    }
    void DrawSamples() {
        Head(mid, "Готовые примеры"); Note(mid, "«Добавить себе» кладёт пример в пресет «" + P.Name + "» и открывает его, дальше меняй как хочешь. В память клавиатуры сразу ничего не пишется. Отменить: Ctrl+Z."); string group = null;
        foreach (var x in Sample.All) {
            var s = x; if (s.Group != group) { group = s.Group; Look.Add(mid, new TextBlock { Text = group, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Look.Hot }, 0, 10, 0, 6); }
            var card = Look.Add(mid, new Border { Background = Look.Tile, CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 12, 11) }, 0, 0, 0, 8); var d = new DockPanel(); card.Child = d; var add = Look.Button("Добавить себе", () => TakeSample(s)); add.VerticalAlignment = VerticalAlignment.Top; add.Margin = new Thickness(14, 0, 0, 0); add.Background = Look.Back; DockPanel.SetDock(add, Dock.Right); d.Children.Add(add);
            var box = new StackPanel(); d.Children.Add(box); Look.Add(box, new TextBlock { Text = s.Title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Look.Ink, TextWrapping = TextWrapping.Wrap }, 0, 0, 0, 3); Look.Add(box, Look.Text(s.About, 13.5, Look.Ink), 0, 0, 0, 6);
            if (s.Event != null) Step(box, "Когда: " + Sample.Tell(s.Event()), "#f2c100", 0); if (s.Macro != null) Steps(box, s.Macro().Nodes, s.Event != null ? 1 : 0); if (s.Layer != null) { var l = s.Layer(); Step(box, "Слой «" + Title1(l.Kind) + "»: " + string.Join(", ", (l.Only.Count > 0 ? l.Only : l.Paint.Keys.ToList()).Select(KeyName).ToArray()), "#4fc3c3", 0); }
            Look.Add(box, Look.Text("Потом: " + s.Then, 13, Look.Quiet), 0, 5);
        }
    }
    static void Step(Panel to, string s, string color, int deep) { var row = Look.Add(to, new DockPanel(), deep * 18, 0, 0, 4); var b = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = Look.B(color), Margin = new Thickness(0, 0, 9, 0) }; DockPanel.SetDock(b, Dock.Left); row.Children.Add(b); row.Children.Add(Look.Text(s, 13, Look.Ink)); }
    static void Steps(Panel to, List<Node> l, int deep) { foreach (var n in l) { Step(to, Sample.Tell(n), Node.Kind(n.T)[3], deep); Steps(to, n.Body, deep + 1); } }
    void TakeSample(Sample s) {
        string why; lock (gate) why = s.Put(P); if (why != null) { Say(why); return; }
        if (s.Layer != null) { Choose(P.Layers.Last()); tab = Light; } else { into = null; mark = pickNode = null; macro = P.Macros.Count - 1; tab = s.Event != null ? Events : Macros; } Changed(); Say(s.Then); if (s.Event != null) Dispatcher.BeginInvoke(new Action(() => ((ScrollViewer)mid.Parent).ScrollToBottom()), System.Windows.Threading.DispatcherPriority.Background);
    }
    public bool TestHelp() { Go(Events); Go(tab == Faq ? before : Faq); bool ok = tab == Faq && tabs.Children.Count == (Board.Mag ? 8 : 6); Go(Faq); Go(tab == Faq ? before : Faq); return ok && tab == Events; }
    public void FaqDemo(int page) { topic = page; Go(Faq); }
    /// Каждый пример ставится, проходит проверку и открывает свою вкладку. Пусто: всё хорошо.
    public string TestSamples() {
        var bad = new List<string>(); int room = P.Macros.Count; foreach (var s in Sample.All) {
            var p = new Full(); p.Fix(); if (s.Put(p) != null || !p.Macros.All(m => m.Valid()) || !p.Events.All(e => e.Good(p.Macros.Count) && e.Macro == 0) || !p.Layers.All(l => l.Good()) || p.Macros.Count + p.Layers.Count != 1) bad.Add(s.Title); if (s.Event != null && p.Macros[0].NoKeys()) bad.Add("без клавиш: " + s.Title);
            var back = Clean(Js().Deserialize<Full>(Js().Serialize(p))); if (back.Macros.Count != p.Macros.Count || back.Events.Count != p.Events.Count) bad.Add("файл: " + s.Title);
            while (P.Macros.Count > room) { P.Macros.RemoveAt(P.Macros.Count - 1); P.Events.Clear(); } TakeSample(s); if (tab != (s.Layer != null ? Light : s.Event != null ? Events : Macros)) bad.Add("вкладка: " + s.Title); if (s.Layer != null) P.Layers.RemoveAt(P.Layers.Count - 1);
        }
        while (P.Macros.Count < Macro.Slots) P.Macros.Add(new Macro { Nodes = new List<Node>() }); if (Sample.All[0].Put(P) == null || Sample.All.Last().Put(P) != null) bad.Add("предел макросов"); return string.Join("; ", bad.ToArray());
    }
}
