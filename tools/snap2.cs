using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Akis;

class Snap2 {
    static void Pump(int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
    static void Shot(Form f, string file) {
        using (var bmp = new Bitmap(f.Width, f.Height)) {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(file, ImageFormat.Png);
        }
        Console.WriteLine("saved " + file);
    }
    [STAThread] static void Main(string[] args) {
        string dir = args[0];
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var form = new Editor(null);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(0, 0);
        form.Show(); Pump(300);
        var board = (Board)typeof(Editor).GetField("board", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);

        var chart = Chart.Template(2);
        board.Reset(chart);
        chart.Boxes[2].Fill = Color.FromArgb(255, 235, 193).ToArgb();
        chart.Boxes[2].Stroke = Color.FromArgb(169, 116, 36).ToArgb();
        chart.Boxes[2].FontSize = 17;
        chart.Boxes[2].W = 230; chart.Boxes[2].H = 108;
        chart.Boxes[4].Fill = Color.FromArgb(255, 224, 224).ToArgb();
        board.Ortho = true;
        board.Sel.Clear(); board.Sel.Add(chart.Boxes[2]);
        board.UpdateState(); board.Fit(); Pump(250);
        Shot(form, Path.Combine(dir, "features.png"));

        board.Sel.Clear();
        board.Sel.AddRange(chart.Boxes); board.UpdateState(); Pump(100);
        Shot(form, Path.Combine(dir, "features-multi.png"));

        var doc = Chart.Example();
        doc.Boxes[3].Fill = Color.FromArgb(255, 235, 193).ToArgb();
        board.Doc = doc; board.Sel.Clear(); board.Ortho = false; board.Fit(); Pump(100);
        board.Export(Path.Combine(dir, "sample.png"));
        Svg.Save(doc, Path.Combine(dir, "sample.svg"));
        board.Ortho = true; board.Fit(); Pump(100);
        board.Export(Path.Combine(dir, "sample-ortho.png"));
        Console.WriteLine("done");
    }
}
