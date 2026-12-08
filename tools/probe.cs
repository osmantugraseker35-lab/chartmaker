using System;
using System.Drawing;
using System.Windows.Forms;

class Probe {
    [STAThread] static void Main() {
        var f = new Form { ClientSize = new Size(300, 120), BackColor = Color.FromArgb(28, 49, 51) };
        var a = new Button { Text = "A", Left = 10, Top = 10, Width = 120, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(228, 240, 234), ForeColor = Color.FromArgb(29, 40, 55), UseVisualStyleBackColor = false };
        a.FlatAppearance.BorderSize = 0;
        var b = new Button { Text = "B", Left = 150, Top = 10, Width = 120, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(177, 238, 207), ForeColor = Color.FromArgb(29, 40, 55), UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderSize = 0;
        var c = new Button { Text = "C", Left = 10, Top = 60, Width = 120, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(228, 240, 234), ForeColor = Color.FromArgb(29, 40, 55) };
        c.FlatAppearance.BorderSize = 0;
        f.Controls.Add(a); f.Controls.Add(b); f.Controls.Add(c);
        f.Show(); Application.DoEvents();
        using (var bmp = new Bitmap(300, 120)) {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, 300, 120));
            Console.WriteLine("A center " + bmp.GetPixel(70, 27));
            Console.WriteLine("A edge   " + bmp.GetPixel(10, 27));
            Console.WriteLine("B center " + bmp.GetPixel(210, 27));
            Console.WriteLine("C center " + bmp.GetPixel(70, 77));
            Console.WriteLine("C edge   " + bmp.GetPixel(10, 77));
        }
        f.Close();
    }
}
