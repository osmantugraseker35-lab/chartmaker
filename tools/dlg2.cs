using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using Akis;

// Drives the real Editor in-process so the edit dialogs can be photographed
// without depending on mouse coordinates.
class Dlg2 {
    static Editor ed;
    static Board board;
    static string dir;
    static MethodInfo editLabel;

    static void Shot(Form f, string name) {
         f.Refresh(); Application.DoEvents();
        using (var bmp = new Bitmap(f.Width, f.Height)) {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(dir + "\\" + name + ".png", ImageFormat.Png);
        }
        Console.WriteLine("saved " + name + "  " + f.Width + "x" + f.Height + "  title=" + f.Text);
    }

    static void Open(string name, Box target) {
        board.Sel.Clear(); board.Wire = null; if(target!=null)board.Sel.Add(target);else board.Wire=board.Doc.Edges[0]; board.UpdateState();
        var closer = new Timer { Interval = 900 };
        closer.Tick += delegate {
            closer.Stop();
            foreach (Form f in Application.OpenForms) {
                if (object.ReferenceEquals(f, ed)) continue;
                Shot(f, name);
                f.Close();
                break;
            }
        };
        closer.Start();
        editLabel.Invoke(ed, null);   // blocks in ShowDialog until closer closes it
        closer.Stop();
        Application.DoEvents();
    }

    [STAThread] static void Main(string[] args) {
        dir = args[0];
        Application.EnableVisualStyles();
        ed = new Editor(null);
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        board = (Board)typeof(Editor).GetField("board", flags).GetValue(ed);
        editLabel = typeof(Editor).GetMethod("EditLabel", flags);
        ed.StartPosition=FormStartPosition.Manual;ed.Location=new Point(-4000,-4000);ed.Show();
        Application.DoEvents();

        Open("dialog-decision", board.Add(Shape.Decision));
        Open("dialog-process", board.Add(Shape.Process));
        Open("dialog-data", board.Add(Shape.Data));
        Open("dialog-edge", null);

        board.ClearSel();
        ed.Refresh();
        Application.DoEvents();
        Shot(ed, "live-clean");
        ed.Dispose();
        Console.WriteLine("done");
    }
}
