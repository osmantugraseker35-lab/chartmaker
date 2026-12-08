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

// Second-pass bug hunt: validation, engine failure modes, canvas edge cases.
class Audit4 {
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int passed, failed;
    static void Check(bool ok, string what) {
        if (ok) { passed++; Console.WriteLine("  ok   " + what); }
        else { failed++; Console.WriteLine("  FAIL " + what); }
    }
    static object Call(object o, string name, params object[] args) {
        var m = o.GetType().GetMethod(name, F);
        if (m == null) throw new Exception("missing " + name);
        return m.Invoke(o, args);
    }
    static object Field(object o, string name) { return o.GetType().GetField(name, F).GetValue(o); }
    static void SetField(object o, string name, object v) { o.GetType().GetField(name, F).SetValue(o, v); }
    static Board BoardFor(Chart c) {
        var b = new Board(); b.Doc = c; b.Size = new Size(1200, 800);
        SetField(b, "Zoom", 1f); SetField(b, "ox", 0f); SetField(b, "oy", 0f);
        return b;
    }
    static string Msg(Action a) {
        try { a(); return ""; }
        catch (Exception ex) { return (ex is TargetInvocationException ? ex.InnerException : ex).Message; }
    }
    static Chart Simple(string rule) {
        var d = new Chart();
        var s = d.Add(Shape.Start, 0, 0, "Başlangıç");
        var p = d.Add(Shape.Process, 0, 120, "Adım");
        p.Rule = rule;
        var e = d.Add(Shape.End, 0, 240, "Bitiş");
        d.Link(s, p, ""); d.Link(p, e, "");
        return d;
    }
    static string Drive(Chart c, params string[] inputs) {
        var e = new Engine(c);
        int i = 0, guard = 0;
        while (!e.Finished && guard++ < 2000) {
            string v = e.Input ? (i < inputs.Length ? inputs[i] : "0") : null;
            if (e.Input) i++;
            e.Step(v, e.Choice ? (bool?)true : null);
        }
        return e.LatestOutput;
    }

    [STAThread] static int Main() {
        Application.EnableVisualStyles();
        string dir = Path.Combine(Path.GetTempPath(), "cm-audit4-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(dir);
        try {
            Console.WriteLine("== problems: clean charts ==");
            Check(Engine.Problems(Chart.Example()).Count == 0, "example chart is clean");
            for (int t = 1; t < 4; t++) Check(Engine.Problems(Chart.Template(t)).Count == 0, "template " + t + " is clean");

            Console.WriteLine("== problems: broken charts ==");
            var bad = Simple("2");
            var issues = Engine.Problems(bad);
            Check(issues.Count == 1 && issues[0].Text.Contains("tek başına"), "bare number in Process is reported: " + (issues.Count > 0 ? issues[0].Text : "none"));
            Check(issues.Count == 1 && issues[0].Box == bad.Boxes[1], "issue points at the offending shape");
            Check(Engine.Problems(Simple("toplam + 1")).Count == 1, "missing '=' reported");
            Check(Engine.Problems(Simple("x = 2")).Count == 0, "valid assignment passes");

            var dec = new Chart();
            var ds = dec.Add(Shape.Start, 0, 0, "S"); var dd = dec.Add(Shape.Decision, 0, 120, "Karar");
            dd.Rule = "1 == 1";
            var de = dec.Add(Shape.End, 0, 240, "B"); dec.Link(ds, dd, ""); dec.Link(dd, de, "Evet");
            Check(Engine.Problems(dec).Count > 0, "decision with one exit reported");
            dec.Link(dd, de, "");
            Check(Engine.Problems(dec).Any(i => i.Text.Contains("Evet") || i.Text.Contains("Hayır")), "unlabelled decision exits reported");

            var two = Simple(""); two.Boxes.Add(new Box { Kind = Shape.Start, X = 300, Y = 0, Label = "İkinci" });
            Check(Engine.Problems(two).Any(i => i.Text.Contains("Başlangıç")), "two starts reported");

            var endExit = Simple(""); endExit.Link(endExit.Boxes[2], endExit.Boxes[1], "");
            Check(Engine.Problems(endExit).Any(i => i.Text.Contains("Bitiş")), "exit out of End reported");

            var data = new Chart();
            var d0 = data.Add(Shape.Start, 0, 0, "S"); var d1 = data.Add(Shape.Data, 0, 100, "Girdi"); d1.Rule = "2 puan";
            var d2 = data.Add(Shape.End, 0, 200, "B"); data.Link(d0, d1, ""); data.Link(d1, d2, "");
            Check(Engine.Problems(data).Any(i => i.Text.Contains("Değişken")), "bad variable name reported");

            Check(Engine.Problems(new Chart()).Count == 1, "empty chart reported");

            Console.WriteLine("== engine failure modes ==");
            var dz = Simple("x = 10 / 0");
            string m = Msg(() => Drive(dz));
            Check(m.Contains("Sıfıra bölme") && m.Contains("Adım"), "divide by zero is Turkish + names shape: " + m);
            var undef = Simple("x = bilinmeyen * 2");
            m = Msg(() => Drive(undef));
            Check(m.Contains("Tanımsız") && m.Contains("Adım"), "undefined variable names shape: " + m);
            var big = Simple("x = 79228162514264337593543950335 * 2");
            m = Msg(() => Drive(big));
            Check(m.Contains("çok büyük") && m.Contains("Adım"), "overflow is Turkish + names shape: " + m);

            Console.WriteLine("== engine behaviour ==");
            var only = new Chart(); only.Add(Shape.Start, 0, 0, "Yalnız");
            var eng = new Engine(only); eng.Step(null, null);
            Check(eng.Finished && eng.Steps == 1, "start-only chart finishes");
            var cyc = new Chart();
            var cs = cyc.Add(Shape.Start, 0, 0, "S"); var cp = cyc.Add(Shape.Process, 0, 100, "Dön");
            cyc.Link(cs, cp, ""); cyc.Link(cp, cp, "");
            m = Msg(() => Drive(cyc));
            Check(m.Contains("1.000"), "step guard fires: " + m);

            var choice = new Chart();
            var q0 = choice.Add(Shape.Start, 0, 0, "S"); var q1 = choice.Add(Shape.Decision, 0, 100, "Seç");
            var qa = choice.Add(Shape.End, -100, 200, "A"); var qb = choice.Add(Shape.End, 100, 200, "B");
            choice.Link(q0, q1, ""); choice.Link(q1, qa, "Evet"); choice.Link(q1, qb, "Hayır");
            var ce = new Engine(choice);
            ce.Step(null, null);
            Check(ce.Choice, "empty decision rule becomes a user choice");
            ce.Step(null, true);
            Check(!ce.Finished && ce.Current.Label == "A", "choice routes to Evet");

            var delay = new Chart();
            var y0 = delay.Add(Shape.Start, 0, 0, "S"); var y1 = delay.Add(Shape.Delay, 0, 100, "Bekle"); y1.DelaySeconds = 0;
            var y2 = delay.Add(Shape.End, 0, 200, "B"); delay.Link(y0, y1, ""); delay.Link(y1, y2, "");
            var ye = new Engine(delay); ye.Step(null, null); ye.Step(null, null); ye.Step(null, null);
            Check(ye.Finished, "zero delay finishes");

            var disp = new Chart();
            var g0 = disp.Add(Shape.Start, 0, 0, "S"); var g1 = disp.Add(Shape.Process, 0, 100, "H"); g1.Rule = "sayi = 7";
            var g2 = disp.Add(Shape.Display, 0, 200, "Göster"); g2.Rule = "Sonuç = {sayi} * 2";
            var g3 = disp.Add(Shape.End, 0, 300, "B"); disp.Link(g0, g1, ""); disp.Link(g1, g2, ""); disp.Link(g2, g3, "");
            Check(Drive(disp) == "Sonuç = 14", "interpolation works: " + Drive(disp));

            var dout = new Chart();
            var h0 = dout.Add(Shape.Start, 0, 0, "S"); var h1 = dout.Add(Shape.Data, 0, 100, "Çıktı");
            h1.DataOutput = true; h1.Rule = "Değer {2+3}";
            var h2 = dout.Add(Shape.End, 0, 200, "B"); dout.Link(h0, h1, ""); dout.Link(h1, h2, "");
            Check(Drive(dout) == "Değer 5", "data output interpolation: " + Drive(dout));

            Console.WriteLine("== board ==");
            var bc = Chart.Example(); var bd = BoardFor(bc);
            var target = bc.Boxes[2];
            bd.Reveal(target);
            float z = (float)Field(bd, "Zoom"), ox = (float)Field(bd, "ox"), oy = (float)Field(bd, "oy");
            var r = target.Bounds();
            Check(Math.Abs((r.X + r.Width / 2) * z + ox - bd.Width / 2f) < 1.5, "reveal centres horizontally");
            Check(Math.Abs((r.Y + r.Height / 2) * z + oy - bd.Height / 2f) < 1.5, "reveal centres vertically");
            Check(bd.Sel.Count == 1 && bd.Sel[0] == target, "reveal selects the shape");

            SetField(bd, "ox", -9000f); SetField(bd, "oy", -9000f);
            bd.KeepVisible(target);
            ox = (float)Field(bd, "ox"); oy = (float)Field(bd, "oy");
            float sx = r.X * z + ox, sy = r.Y * z + oy;
            Check(sx + r.Width * z > 0 && sy + r.Height * z > 0 && sx < bd.Width && sy < bd.Height, "keep visible pans back: " + sx + "," + sy);

            var del = new Chart();
            var a1 = del.Add(Shape.Process, 0, 0, "a"); var a2 = del.Add(Shape.Process, 0, 120, "b");
            del.Link(a1, a2, ""); var db = BoardFor(del);
            db.Sel.Clear(); db.Sel.Add(a1); db.Remove();
            Check(del.Boxes.Count == 1 && del.Edges.Count == 0, "delete removes attached edges");
            db.History(true);
            Check(db.Doc.Boxes.Count == 2 && db.Doc.Edges.Count == 1, "undo restores box and edge");

            var rz = BoardFor(new Chart());
            var rb = rz.Doc.Add(Shape.Process, 200, 200, "boyut");
            rz.Sel.Clear(); rz.Sel.Add(rb); rb.W = 180; rb.H = 80;
            var rr = rb.Bounds();
            Call(rz, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, (int)rr.Right, (int)rr.Bottom, 0));
            Call(rz, "OnMouseMove", new MouseEventArgs(MouseButtons.Left, 1, (int)rr.Left + 10, (int)rr.Top + 10, 0));
            Call(rz, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, (int)rr.Left + 10, (int)rr.Top + 10, 0));
            Check(rb.Bounds().Width >= 40 && rb.Bounds().Height >= 28, "resize clamps to a minimum: " + rb.Bounds().Width + "x" + rb.Bounds().Height);

            var cb = BoardFor(new Chart());
            var k1 = cb.Doc.Add(Shape.Process, 0, 0, "bir"); var k2 = cb.Doc.Add(Shape.Process, 160, 0, "iki");
            cb.Doc.Link(k1, k2, "ok");
            var frag = cb.Doc.Fragment(new List<Box> { k1, k2 }, 40, 40);
            var dest = new Chart(); var db2 = BoardFor(dest);
            db2.Paste(frag);
            Check(dest.Boxes.Count == 2 && dest.Edges.Count == 1, "paste keeps the internal edge");

            string empty = Path.Combine(dir, "empty.png");
            BoardFor(new Chart()).Export(empty);
            Check(File.Exists(empty) && new FileInfo(empty).Length > 500, "export empty chart");

            var esc = new Chart(); esc.Add(Shape.Process, 0, 0, "A & B < C");
            string svgFile = Path.Combine(dir, "esc.svg"); Svg.Save(esc, svgFile);
            string svg = File.ReadAllText(svgFile);
            Check(svg.Contains("&amp;") && svg.Contains("&lt;"), "svg escapes markup");

            bd.ScaleAt(1000f, new Point(10, 10));
            Check((float)Field(bd, "Zoom") <= 4f, "zoom clamps high");
            bd.ScaleAt(0.00001f, new Point(10, 10));
            Check((float)Field(bd, "Zoom") >= .02f, "zoom clamps low");

            Console.WriteLine("== runner ==");
            var broken = Simple("2");
            using (var runner = new Runner(broken, false, false)) {
                runner.StartPosition = FormStartPosition.Manual;
                runner.Location = new Point(-4000, -4000);
                runner.Show(); Pump(250);
                var stepBtn = (Button)typeof(Runner).GetField("step", F).GetValue(runner);
                stepBtn.PerformClick(); Pump(60);
                stepBtn.PerformClick(); Pump(120);
                var eng2 = (Engine)typeof(Runner).GetField("engine", F).GetValue(runner);
                Check(!eng2.Finished, "broken chart stops the run");
                Check(runner.Fault != null, "runner exposes the faulty shape");
                var status = (Label)typeof(Runner).GetField("status", F).GetValue(runner);
                Check(status.Text.Contains("Hata"), "status names the fault: " + status.Text);
                runner.Close(); Pump(40);
            }

            var ask = Chart.Example();
            using (var runner = new Runner(ask, false, false)) {
                runner.StartPosition = FormStartPosition.Manual;
                runner.Location = new Point(-4000, -4000);
                runner.Show(); Pump(200);
                var stepBtn = (Button)typeof(Runner).GetField("step", F).GetValue(runner);
                stepBtn.PerformClick(); Pump(80);
                var side = (TableLayoutPanel)typeof(Runner).GetField("side", F).GetValue(runner);
                Check(side.RowStyles[2].Height >= 40, "input row opens at an input step: " + side.RowStyles[2].Height);
                var input = (TextBox)typeof(Runner).GetField("input", F).GetValue(runner);
                Check(input.Visible && input.Focused, "input box is focused");
                runner.Close(); Pump(40);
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
    static void Pump(int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
}
