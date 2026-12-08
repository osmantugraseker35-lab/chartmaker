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

// Third pass: the flows a person actually clicks through, plus file damage.
class Audit5 {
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
    static void Down(Board b, Box x) {
        var r = x.Bounds();
        Call(b, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, (int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2), 0));
    }

    [STAThread] static int Main() {
        Application.EnableVisualStyles();
        string dir = Path.Combine(Path.GetTempPath(), "cm-audit5-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(dir);
        try {
            Console.WriteLine("== connecting shapes ==");
            var c = new Chart();
            var a = c.Add(Shape.Process, 0, 0, "A"); var b = c.Add(Shape.Process, 0, 160, "B");
            var board = BoardFor(c);
            Call(board, "LinkMode", true);
            Check(board.Linking, "arrow tool turns linking on");
            Down(board, a); Down(board, b);
            Check(c.Edges.Count == 1 && c.Edges[0].From == a.Id && c.Edges[0].To == b.Id, "two clicks create an arrow");
            Check(!board.Linking, "linking turns itself off after one arrow");

            Down(board, a); Down(board, b);
            Check(c.Edges.Count == 1, "duplicate arrow is not created");
            Call(board, "LinkMode", true);
            Down(board, a); Down(board, a);
            Check(c.Edges.Count == 1, "self arrow is refused");

            var dec = new Chart();
            var s0 = dec.Add(Shape.Start, 0, 0, "S"); var d1 = dec.Add(Shape.Decision, 0, 140, "Karar");
            var y1 = dec.Add(Shape.End, -160, 300, "Evet dalı"); var n1 = dec.Add(Shape.End, 160, 300, "Hayır dalı");
            var db = BoardFor(dec);
            Call(db, "LinkMode", true); Down(db, d1); Down(db, y1);
            Call(db, "LinkMode", true); Down(db, d1); Down(db, n1);
            Check(dec.Edges.Count == 2 && dec.Edges[0].Label == "Evet" && dec.Edges[1].Label == "Hayır", "decision arrows label Evet/Hayır automatically: " + String.Join("/", dec.Edges.Select(e => e.Label)));
            dec.Link(s0, d1, "");
            Check(Engine.Problems(dec).Count == 0, "auto-labelled decision passes validation");

            Console.WriteLine("== file damage ==");
            string junk = Path.Combine(dir, "junk.akis");
            File.WriteAllText(junk, "bu bir şema değil");
            string msg = "";
            try { Chart.Open(junk); } catch (Exception ex) { msg = (ex is TargetInvocationException ? ex.InnerException : ex).Message; }
            Check(msg.ToLowerInvariant().Contains("şema") && msg.Contains("akis"), "junk file gives a Turkish message: " + msg.Replace("\n", " "));

            string dangling = Path.Combine(dir, "dangling.akis");
            File.WriteAllText(dangling, "<?xml version=\"1.0\"?><Chart><Boxes><Box><Id>a</Id><Kind>Process</Kind><X>0</X><Y>0</Y><Label>A</Label></Box></Boxes><Edges><Edge><From>a</From><To>yok</To><Label></Label></Edge></Edges></Chart>");
            msg = "";
            try { Chart.Open(dangling); } catch (Exception ex) { msg = (ex is TargetInvocationException ? ex.InnerException : ex).Message; }
            Check(msg.Contains("ok") || msg.Contains("Şema"), "dangling arrow rejected: " + msg);

            // File written by the previous version: no W/H/Rule/FontSize/Note fields.
            string legacy = Path.Combine(dir, "legacy.akis");
            File.WriteAllText(legacy, "<?xml version=\"1.0\"?><Chart><Boxes>" +
                "<Box><Id>s</Id><Kind>Terminal</Kind><X>0</X><Y>0</Y><Label>Başlangıç</Label></Box>" +
                "<Box><Id>p</Id><Kind>Process</Kind><X>0</X><Y>120</Y><Label>İşlem</Label></Box>" +
                "<Box><Id>e</Id><Kind>Terminal</Kind><X>0</X><Y>240</Y><Label>Bitiş</Label></Box>" +
                "</Boxes><Edges><Edge><From>s</From><To>p</To><Label></Label></Edge><Edge><From>p</From><To>e</To><Label></Label></Edge></Edges></Chart>");
            var old = Chart.Open(legacy);
            Check(old.Boxes.Count == 3 && old.Edges.Count == 2, "old file opens");
            var oldEngine = new Engine(old); oldEngine.Step(null, null); oldEngine.Step(null, null); oldEngine.Step(null, null);
            Check(oldEngine.Finished, "old file runs");
            string resaved = Path.Combine(dir, "resaved.akis");
            old.Save(resaved);
            Check(Chart.Open(resaved).Boxes.Count == 3, "old file resaves and reopens");

            Console.WriteLine("== editor keys ==");
            using (var form = new Editor(null)) {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.Show(); Pump(150);
                var eb = (Board)typeof(Editor).GetField("board", F).GetValue(form);
                var doc = new Chart(); eb.Reset(doc);
                var k1 = doc.Add(Shape.Process, 100, 100, "bir"); var k2 = doc.Add(Shape.Process, 300, 260, "iki");
                var edge = doc.Link(k1, k2, "");
                eb.Sel.Clear(); eb.Sel.Add(k1); eb.UpdateState();
                float x0 = k1.X;
                eb.Nudge(8f, 0f);
                Check(Math.Abs(eb.Doc.Boxes[0].X - (x0 + 8)) < .01, "nudge moves the selection");
                eb.History(true);
                Check(Math.Abs(eb.Doc.Boxes[0].X - x0) < .01, "undo after nudge");

                var live = eb.Doc;
                eb.Sel.Clear(); eb.Wire = live.Edges[0]; eb.Remove();
                Check(live.Edges.Count == 0, "delete removes the selected arrow");
                eb.History(true);
                Check(eb.Doc.Edges.Count == 1, "undo brings the arrow back");

                eb.Sel.Clear(); eb.Sel.AddRange(new[] { k1, k2 });
                var c1 = eb.Doc.Boxes[0]; var c2 = eb.Doc.Boxes[1];
                eb.Sel.Clear(); eb.Sel.AddRange(new[] { c1, c2 });
                Call(form, "Align", "hcenter");
                Check(Math.Abs(c1.X - c2.X) < .01, "align centre matches");
                eb.History(true);
                Check(eb.Doc.Boxes[0].X != eb.Doc.Boxes[1].X, "undo splits them again");
                form.Close(); Pump(30);
            }

            Console.WriteLine("== runner restart after failure ==");
            var broken = new Chart();
            var q0 = broken.Add(Shape.Start, 0, 0, "S"); var q1 = broken.Add(Shape.Process, 0, 120, "Bozuk");
            q1.Rule = "x + 1"; var q2 = broken.Add(Shape.End, 0, 240, "B");
            broken.Link(q0, q1, ""); broken.Link(q1, q2, "");
            using (var runner = new Runner(broken, false, false)) {
                runner.StartPosition = FormStartPosition.Manual;
                runner.Location = new Point(-4000, -4000);
                runner.Show(); Pump(200);
                var step = (Button)typeof(Runner).GetField("step", F).GetValue(runner);
                step.PerformClick(); Pump(50); step.PerformClick(); Pump(80);
                Check(runner.Fault != null, "failure recorded");
                var restart = FindButton(runner, "Baştan başlat");
                restart.PerformClick(); Pump(150);
                Check(runner.Fault == null, "restart clears the fault marker");
                var status = (Label)typeof(Runner).GetField("status", F).GetValue(runner);
                Check(!status.Text.Contains("Hata"), "restart clears the error status: " + status.Text);
                runner.Close(); Pump(30);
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
    static Button FindButton(Control root, string text) {
        foreach (Control c in root.Controls) {
            var b = c as Button; if (b != null && b.Text == text) return b;
            var deep = FindButton(c, text); if (deep != null) return deep;
        }
        return null;
    }
    static void Pump(int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
}
