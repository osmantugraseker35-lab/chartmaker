using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Akis;

// Full functional pass over the shipped sources. Compiled together with them so
// internal types are reachable; /main:Audit3 picks this entry point.
class Audit3 {
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int passed, failed;

    static void Check(bool ok, string what) {
        if (ok) { passed++; Console.WriteLine("  ok   " + what); }
        else { failed++; Console.WriteLine("  FAIL " + what); }
    }
    static void Pump(int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
    static object Call(object o, string name, params object[] args) {
        var m = o.GetType().GetMethod(name, F);
        if (m == null) throw new Exception("missing method " + name);
        return m.Invoke(o, args);
    }
    static void SetField(object o, string name, object v) { o.GetType().GetField(name, F).SetValue(o, v); }

    static Board NewBoard(Chart c) {
        var b = new Board(); b.Doc = c; b.Size = new Size(1200, 800);
        SetField(b, "Zoom", 1f); SetField(b, "ox", 0f); SetField(b, "oy", 0f);
        return b;
    }
    static void Mouse(Board b, string which, int x, int y) {
        Call(b, which, new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
    }

    // ---- engine driver -------------------------------------------------
    static string Drive(Chart c, params string[] inputs) {
        var e = new Engine(c);
        int i = 0, guard = 0;
        while (!e.Finished && guard++ < 1500) {
            string value = e.Input ? (i < inputs.Length ? inputs[i] : "0") : null;
            if (e.Input) i++;
            bool? pick = e.Choice ? (bool?)true : null;
            e.Step(value, pick);
        }
        if (!e.Finished) throw new Exception("did not finish after " + guard + " steps");
        return e.LatestOutput;
    }

    [STAThread] static int Main() {
        Application.EnableVisualStyles();
        string dir = Path.Combine(Path.GetTempPath(), "cm-audit-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(dir);
        try {
            Console.WriteLine("== model ==");
            var c = Chart.Example();
            c.Boxes[1].W = 220; c.Boxes[1].H = 74; c.Boxes[1].Fill = Color.Aquamarine.ToArgb();
            c.Boxes[1].Stroke = Color.DarkSlateGray.ToArgb(); c.Boxes[1].FontSize = 18;
            c.Edges[0].Ortho = true; c.Edges[0].Width = 3; c.Edges[0].Dashed = true;
            string file = Path.Combine(dir, "rt.akis");
            c.Save(file);
            var back = Chart.Open(file);
            Check(back.Boxes.Count == c.Boxes.Count && back.Edges.Count == c.Edges.Count, "roundtrip counts");
            Check(Math.Abs(back.Boxes[1].W - 220) < .01 && Math.Abs(back.Boxes[1].H - 74) < .01, "roundtrip size");
            Check(back.Boxes[1].Fill == Color.Aquamarine.ToArgb() && back.Boxes[1].Stroke == Color.DarkSlateGray.ToArgb(), "roundtrip colours");
            Check(Math.Abs(back.Boxes[1].FontSize - 18) < .01, "roundtrip font");
            Check(back.Edges[0].Ortho && back.Edges[0].Dashed && Math.Abs(back.Edges[0].Width - 3) < .01, "roundtrip edge style");
            Check(back.Boxes[1].Bounds().Width == 220, "custom bounds honoured");

            Console.WriteLine("== templates ==");
            Check(Drive(Chart.Template(0), "8") == "Çift", "even/odd template -> Çift");
            Check(Drive(Chart.Template(0), "7") == "Tek", "even/odd template -> Tek");
            Check(Drive(Chart.Template(1)) == "Toplam = 10", "loop template sums 1..4");
            Check(Drive(Chart.Template(2), "500") == "", "approval template finishes");
            Check(Drive(Chart.Template(3)) == "Süre doldu", "reminder template output");

            Console.WriteLine("== engine ==");
            var every = new Chart();
            Box st = every.Add(Shape.Start, 0, -260, "Start");
            Box prev = st, dec = null;
            foreach (Shape k in Enum.GetValues(typeof(Shape))) {
                if (k == Shape.Terminal || k == Shape.Start || k == Shape.End) continue;
                Box n = every.Add(k, 0, 0, "n" + (int)k);
                if (k == Shape.Process || k == Shape.Preparation) n.Rule = "x = 2 * (3 + 1)";
                if (k == Shape.Display) n.Rule = "test {2+2}";
                if (k == Shape.Decision) { n.Rule = "1 < 2"; dec = n; }
                if (k == Shape.Delay) n.DelaySeconds = 0;
                every.Link(prev, n, prev.Kind == Shape.Decision ? "Evet" : "");
                prev = n;
            }
            Box en = every.Add(Shape.End, 0, 260, "End");
            every.Link(prev, en, prev.Kind == Shape.Decision ? "Evet" : "");
            if (dec != null) { Box alt = every.Add(Shape.End, 240, 260, "Alt"); every.Link(dec, alt, "Hayır"); }
            every.Validate();
            Drive(every);
            Check(true, "every shape kind traverses");

            Console.WriteLine("== board ==");
            var doc = new Chart();
            Box b1 = doc.Add(Shape.Process, 100, 100, "A");
            Box b2 = doc.Add(Shape.Process, 100, 260, "B");
            doc.Link(b1, b2, "");
            var board = NewBoard(doc);
            Mouse(board, "OnMouseDown", 100, 100);
            Mouse(board, "OnMouseMove", 140, 130);
            Mouse(board, "OnMouseUp", 140, 130);
            Check(Math.Abs(b1.X - 144) < 2 && Math.Abs(b1.Y - 128) < 2, "drag + grid snap -> " + b1.X + "," + b1.Y);
            Check(board.CanUndo, "drag recorded undo");
            board.History(true);
            Check(Math.Abs(board.Doc.Boxes[0].X - 100) < .01, "undo restores position");

            board.Sel.Clear(); board.Sel.Add(b1);
            RectangleF r0 = b1.Bounds();
            Mouse(board, "OnMouseDown", (int)r0.Left, (int)r0.Top);
            Mouse(board, "OnMouseMove", (int)r0.Left - 20, (int)r0.Top - 20);
            Mouse(board, "OnMouseUp", (int)r0.Left - 20, (int)r0.Top - 20);
            Check(b1.Bounds().Width > r0.Width && b1.Bounds().Height > r0.Height, "corner resize grows box");

            var multi = new Chart();
            multi.Add(Shape.Process, 0, 0, "a"); multi.Add(Shape.Process, 200, 0, "b"); multi.Add(Shape.Process, 400, 0, "c");
            var mb = NewBoard(multi);
            Mouse(mb, "OnMouseDown", 700, 600);
            Mouse(mb, "OnMouseMove", 5, 5);
            Mouse(mb, "OnMouseUp", 5, 5);
            Check(mb.Sel.Count == 0, "rubber band from empty corner selects nothing");

            mb.Sel.Clear(); mb.Sel.AddRange(multi.Boxes);
            Arrange.Align(mb.Sel, "left");
            Check(multi.Boxes.Select(x => x.X).Distinct().Count() == 1, "align left");
            multi.Boxes[0].X = 0; multi.Boxes[1].X = 150; multi.Boxes[2].X = 900;
            mb.Sel.Clear(); mb.Sel.AddRange(multi.Boxes);
            Arrange.Distribute(mb.Sel, true);
            Check(Math.Abs(multi.Boxes[1].X - 450) < .01, "distribute evens spacing");
            mb.Sel.Clear(); mb.Sel.AddRange(multi.Boxes);
            Arrange.Auto(multi);
            Check(multi.Boxes.Select(x => Math.Round(x.Y)).Distinct().Count() >= 1, "auto layout runs");

            Console.WriteLine("== routing + export ==");
            mb.Ortho = true;
            var pts = mb.RouteFor(multi.Edges.Count > 0 ? multi.Edges[0] : multi.Link(multi.Boxes[0], multi.Boxes[1], ""));
            Check(pts != null && pts.Length == 4, "orthogonal route has 4 points");
            mb.Ortho = false;
            var straight = mb.RouteFor(multi.Edges[0]);
            Check(straight != null && straight.Length == 2, "straight route has 2 points");

            string png = Path.Combine(dir, "out.png");
            mb.Export(png);
            Check(File.Exists(png) && new FileInfo(png).Length > 2000, "png export");
            string svg = Path.Combine(dir, "out.svg");
            Svg.Save(multi, svg);
            string svgText = File.ReadAllText(svg);
            Check(svgText.Contains("<svg") && svgText.Contains("</svg>") && svgText.Contains("<text"), "svg export");

            Console.WriteLine("== editor ==");
            using (var form = new Editor(null)) {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.Show(); Pump(200);
                var ed = new Chart(); // fresh doc so palette adds are countable
                var eb = (Board)typeof(Editor).GetField("board", F).GetValue(form);
                eb.Reset(ed);
                var buttons = new List<Button>();
                Collect(form, buttons);
                int added = 0;
                foreach (Shape k in Enum.GetValues(typeof(Shape))) {
                    if (k == Shape.Terminal) continue;
                    var b = buttons.FirstOrDefault(x => x.Text.EndsWith("\n" + Style.English[(int)k]));
                    if (b == null) { Check(false, "palette button for " + k); continue; }
                    if (!b.Visible) { var more = buttons.First(x => x.Text.StartsWith("Diğer şekiller")); more.PerformClick(); }
                    b.PerformClick(); added++;
                    Check(ed.Boxes.Count == added && eb.Sel.Count == 1, "add " + k);
                }
                eb.Sel.Clear(); eb.Sel.AddRange(ed.Boxes);
                Call(form, "Copy");
                Call(form, "Paste");
                Check(ed.Boxes.Count == added * 2, "copy/paste doubles");
                Call(form, "Align", "left");
                Check(eb.Sel.Select(x => Math.Round(x.Bounds().Left)).Distinct().Count() == 1, "editor align left");
                Call(form, "AutoLayout");
                Call(form, "ApplyFill", Color.Gold);
                Check(eb.Sel.All(x => x.Fill == Color.Gold.ToArgb()), "fill applied to selection");
                Call(form, "ResetFormat");
                Check(eb.Sel.All(x => x.Fill == -1), "format reset");
                var doc2 = ed;
                string f2 = Path.Combine(dir, "editor.akis");
                doc2.Save(f2);
                SetField(form, "dirty", false);
                Call(form, "OpenFile", f2);
                Check(eb.Doc.Boxes.Count == added * 2, "editor open file");
                Check(eb.Doc.Boxes.Count == added * 2, "editor open file");
                form.Close(); Pump(50);
            }

            Console.WriteLine("== runner ==");
            var runChart = Chart.Example();
            using (var runner = new Runner(runChart, true, true)) {
                runner.StartPosition = FormStartPosition.Manual;
                runner.Location = new Point(-4000, -4000);
                runner.Show(); Pump(7000);
                var eng = (Engine)typeof(Runner).GetField("engine", F).GetValue(runner);
                Check(eng.Finished, "runner auto demo completes");
                Check(eng.LatestOutput == "Çift", "runner output " + eng.LatestOutput);
                runner.Close(); Pump(50);
            }
            using (var runner = new Runner(Chart.Example(), false, false)) {
                runner.StartPosition = FormStartPosition.Manual;
                runner.Location = new Point(-4000, -4000);
                runner.Show(); Pump(200);
                var eng = (Engine)typeof(Runner).GetField("engine", F).GetValue(runner);
                var stepBtn = (Button)typeof(Runner).GetField("step", F).GetValue(runner);
                stepBtn.PerformClick(); Pump(80);
                Check(eng.Steps == 1, "runner step advances");
                var inputBox = (TextBox)typeof(Runner).GetField("input", F).GetValue(runner);
                inputBox.Text = "4";
                var send = (Button)typeof(Runner).GetField("send", F).GetValue(runner);
                send.PerformClick(); Pump(80);
                Check(eng.Steps == 2, "runner accepts input");
                runner.Close(); Pump(50);
            }

            Console.WriteLine();
            Console.WriteLine(failed == 0 ? ("ALL PASS  (" + passed + " checks)") : ("FAILED " + failed + " / " + (passed + failed)));
            return failed == 0 ? 0 : 1;
        } catch (Exception ex) {
            Console.WriteLine("EXCEPTION: " + ex);
            return 2;
        } finally {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    static void Collect(Control c, List<Button> into) {
        foreach (Control x in c.Controls) { if (x is Button) into.Add((Button)x); Collect(x, into); }
    }
}
