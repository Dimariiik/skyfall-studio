// Экранчик Skyfall 80 MAG ULTIMA, 128 на 128 точек: пять мест под картинки, одна анимация, часы и язык.
// Формат команд тот же, что у программы HATOR. Только по кабелю. Команды полной очистки памяти экрана здесь нет.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;

public class Clip { public List<byte[]> Frames = new List<byte[]>(); public int Delay, Was; }

public static class Tft {
    public static int Pause = 1;                     // ноль только в проверках
    public const int Side = 128, Bytes = Side * Side * 2, MaxFrames = 50, Places = 5;

    /// Картинка или GIF в кадры экрана. fill: заполнить экран, лишнее по краям обрезать; иначе вписать целиком на чёрном.
    public static Clip Load(string file, bool fill) {
        using (var s = new MemoryStream(File.ReadAllBytes(file))) using (var img = Image.FromStream(s)) {
            var c = new Clip(); int n = 1; try { n = img.GetFrameCount(FrameDimension.Time); } catch (Exception) { } c.Was = n; int step = (n + MaxFrames - 1) / MaxFrames; double total = 0;
            if (n > 1) { var p = img.PropertyItems.FirstOrDefault(x => x.Id == 0x5100); for (int i = 0; i < n; i++) { int d = p == null || p.Value.Length < i * 4 + 4 ? 10 : BitConverter.ToInt32(p.Value, i * 4); total += (d < 2 ? 10 : d) * 10; } }
            for (int i = 0; i < n; i += step) { if (n > 1) img.SelectActiveFrame(FrameDimension.Time, i); c.Frames.Add(Frame(img, fill)); }
            c.Delay = n > 1 ? (int)Math.Max(20, Math.Min(255, total / c.Frames.Count)) : 0; return c;
        }
    }
    static byte[] Frame(Image img, bool fill) {
        using (var b = new Bitmap(Side, Side, PixelFormat.Format32bppArgb)) {
            using (var g = Graphics.FromImage(b)) { g.Clear(Color.Black); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; double k = fill ? Math.Max(Side / (double)img.Width, Side / (double)img.Height) : Math.Min(Side / (double)img.Width, Side / (double)img.Height); float w = (float)(img.Width * k), h = (float)(img.Height * k); g.DrawImage(img, (Side - w) / 2, (Side - h) / 2, w, h); }
            var d = b.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var raw = new byte[Side * Side * 4]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, raw, 0, raw.Length); b.UnlockBits(d);
            var o = new byte[Bytes]; for (int x = 0; x < Side; x++) for (int y = 0; y < Side; y++) { int i = (y * Side + x) * 4, v = raw[i + 2] >> 3 << 11 | raw[i + 1] >> 2 << 5 | raw[i] >> 3, at = (x * Side + y) * 2; o[at] = (byte)(v >> 8); o[at + 1] = (byte)v; } return o;      // столбцами, старший байт первым
        }
    }
    /// Кадр обратно в обычные точки BGRA, чтобы показать ровно то, что уйдёт на экран.
    public static byte[] Look(byte[] f) { var o = new byte[Side * Side * 4]; for (int x = 0; x < Side; x++) for (int y = 0; y < Side; y++) { int at = (x * Side + y) * 2, v = f[at] << 8 | f[at + 1], i = (y * Side + x) * 4; o[i] = (byte)((v & 31) * 255 / 31); o[i + 1] = (byte)((v >> 5 & 63) * 255 / 63); o[i + 2] = (byte)((v >> 11) * 255 / 31); o[i + 3] = 255; } return o; }

    static void Need(IMemory k) { if (!Board.Mag) throw new IOException("у этой клавиатуры нет экрана"); }
    static void Put(IMemory k, byte[] d) { for (int t = 0; !k.Send(d); t++) { if (t == 5) throw new IOException("экран не принял картинку"); Thread.Sleep(20); } }
    /// Место под кадры. Клавиатура может попросить подождать.
    public static byte[] Prepare(int current, int frames, int delay) { var b = new byte[56]; b[2] = Side; b[3] = Side; return Memory.Pack(new byte[] { 0xA5, (byte)current, (byte)frames, (byte)delay, Bytes & 255, Bytes >> 8, 0 }, b, false); }
    /// place 0..4: неподвижная картинка. Несколько кадров: анимация, она одна. say получает долю готового, halt прерывает.
    public static void Write(IMemory k, Clip c, int place, Action<double> say, Func<bool> halt) {
        Need(k); int n = c.Frames.Count; if (n < 1 || n > MaxFrames || c.Frames.Any(f => f.Length != Bytes) || place < 0 || place >= Places) throw new IOException("картинка не подходит экрану");
        int first = n > 1 ? 0 : place, delay = n > 1 ? c.Delay : 0; k.Ask(0x8F);                          // после этого ответ «готово» ни с чем не спутать
        for (int t = 0; ; t++) { var a = k.Once(Prepare(first, n, delay)); if (a[1] == 1) break; if (t == 15) throw new IOException("экран не готов принять картинку"); Thread.Sleep(100 * Pause); } Thread.Sleep(100 * Pause);
        UsbKeyboard.timeBeginPeriod(1); try { int pages = (Bytes + 55) / 56; for (int f = 0; f < n; f++) { for (int p = 0; p < pages; p++) { if (halt()) throw new IOException("запись на экран прервана"); int size = Math.Min(56, Bytes - p * 56); var b = new byte[56]; Array.Copy(c.Frames[f], p * 56, b, 0, size); Put(k, Memory.Pack(new byte[] { 0x25, (byte)(n > 1 ? f : place), (byte)n, (byte)delay, (byte)p, (byte)(p >> 8), (byte)size }, b, false)); Thread.Sleep(2 * Pause); if (p % 60 == 0) say((f + p / (double)pages) / n); } Thread.Sleep(50 * Pause); }
        } finally { UsbKeyboard.timeEndPeriod(1); } say(1);
    }
    public static void Clock(IMemory k, DateTime d) { Need(k); Put(k, Memory.Pack(new byte[] { 0x28 }, new byte[] { (byte)(d.Year >> 8), (byte)d.Year, (byte)d.Month, (byte)d.Day, (byte)d.Hour, (byte)d.Minute, (byte)d.Second }, false)); }
    public static void Language(IMemory k) { Need(k); Put(k, Memory.Pack(new byte[] { 0x27, 1 }, null, false)); }
}
