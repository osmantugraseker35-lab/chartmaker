using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Opens the real editor, double-clicks a shape, and photographs the edit dialog.
class Dlg {
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    static string Title(IntPtr h) { var sb = new StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }
    static List<IntPtr> Windows(uint pid) {
        var found = new List<IntPtr>();
        EnumWindows(delegate(IntPtr h, IntPtr p) {
            uint id; GetWindowThreadProcessId(h, out id);
            if (id == pid && IsWindowVisible(h) && Title(h).Length > 0) found.Add(h);
            return true;
        }, IntPtr.Zero);
        return found;
    }
    static Point Client(IntPtr h, int x, int y) {
        var p = new POINT { X = x, Y = y };
        ClientToScreen(h, ref p);
        return new Point(p.X, p.Y);
    }
    static void Click(Point p) {
        SetCursorPos(p.X, p.Y);
        Thread.Sleep(60);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
    }
    static void DoubleClick(Point p) { Click(p); Thread.Sleep(90); Click(p); }
    static void Shot(IntPtr h, string file) {
        RECT r; GetWindowRect(h, out r);
        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
        using (var bmp = new Bitmap(w, ht)) {
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, ht));
            bmp.Save(file, ImageFormat.Png);
        }
        Console.WriteLine("saved " + file + " " + w + "x" + ht + "  title=" + Title(h));
    }
    static IntPtr Wait(uint pid, string contains, int ms) {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < ms) {
            foreach (var h in Windows(pid)) if (Title(h).Contains(contains)) return h;
            Thread.Sleep(60);
        }
        return IntPtr.Zero;
    }

    [STAThread] static void Main(string[] args) {
        string exe = args[0], dir = args[1];
        var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false });
        Thread.Sleep(2200);
        IntPtr main = IntPtr.Zero;
        foreach (var h in Windows((uint)p.Id)) if (Title(h).Contains("Chart Maker")) main = h;
        if (main == IntPtr.Zero) { Console.WriteLine("no main window"); return; }
        ShowWindow(main, 5);
        SetWindowPos(main, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
        SetWindowPos(main, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
        SetForegroundWindow(main);
        Thread.Sleep(700);

        RECT client; GetClientRect(main, out client);
        int cw = client.Right, ch = client.Bottom;

        // decision diamond of the default chart sits near the middle
        DoubleClick(Client(main, (int)(cw * 0.585), (int)(ch * 0.545)));
        IntPtr dlg = Wait((uint)p.Id, "Karar", 2500);
        if (dlg == IntPtr.Zero) { Console.WriteLine("decision dialog not found; titles:"); foreach (var x in Windows((uint)p.Id)) Console.WriteLine("   " + Title(x)); }
        else Shot(dlg, dir + "\\dialog-decision.png");
        if (dlg != IntPtr.Zero) { SetForegroundWindow(dlg); Thread.Sleep(200); SendKeys.SendWait("{ESC}"); Thread.Sleep(400); }

        // add a process shape from the palette, then open it
        Click(Client(main, 98, 48 + 2 * 48 + 22));
        Thread.Sleep(500);
        DoubleClick(Client(main, cw / 2, ch / 2));
        dlg = Wait((uint)p.Id, "İşlem", 2500);
        if (dlg == IntPtr.Zero) { Console.WriteLine("process dialog not found; titles:"); foreach (var x in Windows((uint)p.Id)) Console.WriteLine("   " + Title(x)); }
        else Shot(dlg, dir + "\\dialog-process.png");
        if (dlg != IntPtr.Zero) { SetForegroundWindow(dlg); Thread.Sleep(200); SendKeys.SendWait("{ESC}"); Thread.Sleep(300); }

        Shot(main, dir + "\\live-clean.png");
        try { p.Kill(); } catch { }
        Console.WriteLine("done");
    }
}
