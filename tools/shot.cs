using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class Shot {
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    static string Title(IntPtr h) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString(); }

    static List<IntPtr> Windows(uint pid) {
        var found = new List<IntPtr>();
        EnumWindows(delegate(IntPtr h, IntPtr p) {
            uint id; GetWindowThreadProcessId(h, out id);
            if (id == pid && IsWindowVisible(h)) found.Add(h);
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static void Front(IntPtr h) {
        ShowWindow(h, 5);
        SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
        SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
        SetForegroundWindow(h);
        Thread.Sleep(900);
    }

    static void Grab(IntPtr h, string file) {
        RECT r; GetWindowRect(h, out r);
        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
        using (var bmp = new Bitmap(w, ht)) {
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, ht));
            bmp.Save(file, ImageFormat.Png);
        }
        Console.WriteLine("saved " + file + " " + w + "x" + ht + "  title=" + Title(h));
    }

    [STAThread] static void Main(string[] args) {
        string exe = args[0], dir = args[1];
        foreach (var spec in new[] { new[] { "", "live-editor" }, new[] { "--demo", "live-runner" } }) {
            var p = Process.Start(new ProcessStartInfo(exe, spec[0]) { UseShellExecute = false });
            Thread.Sleep(2600);
            IntPtr target = IntPtr.Zero;
            foreach (var h in Windows((uint)p.Id)) {
                if (spec[1] == "live-runner" ? Title(h).Contains("alıştır") : !Title(h).Contains("alıştır")) target = h;
            }
            if (target == IntPtr.Zero) { Console.WriteLine("no window for " + spec[1]); p.Kill(); continue; }
            Front(target);
            Grab(target, dir + "\\" + spec[1] + ".png");
            try { p.Kill(); } catch { }
            Thread.Sleep(400);
        }
        Console.WriteLine("done");
    }
}
