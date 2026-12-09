using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Akis;

class Snap {
    static BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object Get(object o, string k) { return o.GetType().GetField(k, F).GetValue(o); }
    static void Pump(int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
    static void Shot(Form f, string file) {
        using (var bmp = new Bitmap(f.Width, f.Height)) {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(file, ImageFormat.Png);
        }
        Console.WriteLine("saved " + file + " " + f.Width + "x" + f.Height);
    }
    [STAThread] static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var asm = typeof(Chart).Assembly;
        string dir = args.Length > 0 ? args[0] : ".";
        using (var form = (Form)Activator.CreateInstance(asm.GetType("Akis.Editor"), new object[] { null })) {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-4000, -4000);
            form.Show(); Pump(300);
            Shot(form, dir + "\\editor.png");Shot(form, dir + "\\live-editor.png");
            var board = Get(form, "board");
            var fit = board.GetType().GetMethod("Fit", F);
            // add every shape on a grid to inspect rendering
            var doc = (Chart)Get(board, "Doc");
            doc.Boxes.Clear(); doc.Edges.Clear();
            var kinds = (Shape[])Enum.GetValues(typeof(Shape));
            for (int i = 0; i < kinds.Length; i++) {
                float x = (i % 4) * 260, y = (i / 4) * 150;
                var style = asm.GetType("Akis.Style");
                string label = (string)style.GetMethod("Bilingual", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { kinds[i] });
                var b = doc.Add(kinds[i], x, y, label);
                if (i > 0) doc.Link(doc.Boxes[i - 1], b, i % 3 == 0 ? "Evet" : "");
            }
            fit.Invoke(board, null); Pump(150);
            Shot(form, dir + "\\shapes.png");
        }
        var chart = Chart.Example();
        using (var runner = (Form)Activator.CreateInstance(asm.GetType("Akis.Runner"), new object[] { chart, false, false, false })) {
            runner.StartPosition = FormStartPosition.Manual;
            runner.Location = new Point(-4000,-4000);
            runner.Show(); Pump(400);
            Shot(runner, dir + "\\runner.png");
            var step = (Button)Get(runner, "step");
            step.PerformClick(); Pump(120); step.PerformClick(); Pump(120);
            Shot(runner, dir + "\\runner-step.png");Shot(runner, dir + "\\live-runner.png");
        }
        Console.WriteLine("done");
    }
}
