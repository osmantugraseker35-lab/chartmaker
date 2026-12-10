using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace Akis {
// Kind order is serialized by name, so new kinds are appended to keep old .akis files loading.
public enum Shape { Terminal, Process, Decision, Data, ManualInput, Display, Document, Database, Preparation, Subprocess, Delay, Connector, ManualWork, OffPage, Start, End, Note, Loop, Function, Window }

public class Box {
    public string Id = Guid.NewGuid().ToString("N");
    public Shape Kind;
    public float X, Y;
    public float W, H;              // 0 => default size for the kind
    public string Label = "";
    public string Rule;
    public decimal DelaySeconds = 1m;
    public bool DataOutput;
    public string ActionId="";
    public string Settings="";
    public string Picture="";
    public bool Breakpoint;
    public bool WhiteFill;
    public int Fill = -1;           // ARGB override, -1 => palette default
    public int Stroke = -1;
    public float FontSize;          // 0 => default
    public RectangleF Bounds() {
        SizeF s = Style.Size(Kind);
        float w = W > 0 ? W : s.Width, h = H > 0 ? H : s.Height;
        return new RectangleF(X - w / 2, Y - h / 2, w, h);
    }
    public Box Clone() { return (Box)MemberwiseClone(); }
}

public class Edge {
    public string From, To, Label = "";
    public bool Ortho;              // right-angled routing
    public int Stroke = -1;
    public float Width;             // 0 => default
    public bool Dashed;
    public Edge Clone() { return (Edge)MemberwiseClone(); }
}

public class Chart {
    public List<Box> Boxes = new List<Box>();
    public List<Edge> Edges = new List<Edge>();
    public bool? OrthogonalArrows;

    public Box Add(Shape s, float x, float y, string label) {
        Box b = new Box { Kind = s, X = x, Y = y, Label = label, Rule = "" };
        Boxes.Add(b); return b;
    }
    public Box Add(Shape s, float x, float y) { var b=Add(s,x,y,Style.Bilingual(s));
        if(s==Shape.Process)b.Label=b.Rule="sayi = 5 + 2";
        if(s==Shape.Preparation)b.Label=b.Rule="sayi = 5";
        if(s==Shape.Decision)b.Label=b.Rule="sayi > 10";
        if(s==Shape.Loop)b.Label=b.Rule="sayac <= 5";
        if(s==Shape.Display)b.Label=b.Rule="{sayi}";
        return b; }
    public Edge Link(Box a, Box b, string label) { return Link(a.Id, b.Id, label); }
    public Edge Link(string from, string to, string label) {
        Edge e = new Edge { From = from, To = to, Label = label ?? "" };
        Edges.Add(e); return e;
    }
    public Box ById(string id) { return Boxes.FirstOrDefault(b => b.Id == id); }
    public IEnumerable<Edge> Out(Box b) { return Edges.Where(e => e.From == b.Id); }
    public IEnumerable<Edge> In(Box b) { return Edges.Where(e => e.To == b.Id); }
    public RectangleF Bounds() {
        if (Boxes.Count == 0) return new RectangleF(-240, -180, 480, 360);
        RectangleF r = Boxes[0].Bounds();
        for (int i = 1; i < Boxes.Count; i++) r = RectangleF.Union(r, Boxes[i].Bounds());
        return r;
    }

    public static Chart Example() { return Template(0); }

    public static Chart Template(int which) {
        if (which == 4) return Addition();
        if (which == 5) return LessonExamples.Factorial();
        if (which >= 6) return LessonExamples.ListExample(which>=11?which+1:which);
        if (which == 1) return Loop();
        if (which == 2) return Approval();
        if (which == 3) return Reminder();
        return EvenOdd();
    }
    public static string[] TemplateNames() {
        return new[] { "Tek mi, çift mi?", "1'den 5'e toplam (döngü)", "Onay akışı", "Gecikmeli hatırlatıcı", "İki sayıyı topla", "Faktöriyel (döngü)", "Doğrusal arama", "İkili arama", "Kabarcık sıralama", "Seçmeli sıralama", "Eklemeli sıralama", "Hızlı sıralama", "Birleştirme sıralaması" };
    }

    static Chart Addition(){
        var d=new Chart();
        var start=d.Add(Shape.Start,0,0);
        var a=d.Add(Shape.Data,0,110,"Birinci sayıyı gir");a.Rule="birinci";
        var b=d.Add(Shape.Data,0,220,"İkinci sayıyı gir");b.Rule="ikinci";
        var sum=d.Add(Shape.Process,0,330,"İki sayıyı topla");sum.Rule="toplam = birinci + ikinci";
        var output=d.Add(Shape.Display,0,440,"Toplamı göster");output.Rule="Toplam = {toplam}";
        var end=d.Add(Shape.End,0,550);
        d.Link(start,a,"");d.Link(a,b,"");d.Link(b,sum,"");d.Link(sum,output,"");d.Link(output,end,"");return d;
    }
    static Chart EvenOdd() {
        Chart d = new Chart();
        Box a = d.Add(Shape.Start, 0, 0, Style.Bilingual(Shape.Start));
        Box b = d.Add(Shape.Data, 0, 116, "Bir sayı gir");
        Box c = d.Add(Shape.Decision, 0, 244, "Sayı çift mi?");
        Box l = d.Add(Shape.Display, -155, 380, "“Çift” yaz");
        Box r = d.Add(Shape.Display, 155, 380, "“Tek” yaz");
        Box z = d.Add(Shape.End, 0, 502, Style.Bilingual(Shape.End));
        b.Rule = "sayi"; b.ActionId = "integer"; c.Rule = "ciftmi(sayi)"; l.Rule = "Çift"; r.Rule = "Tek";
        d.Link(a, b, ""); d.Link(b, c, ""); d.Link(c, l, "Evet"); d.Link(c, r, "Hayır"); d.Link(l, z, ""); d.Link(r, z, "");
        return d;
    }

    static Chart Loop() {
        Chart d = new Chart();
        Box a = d.Add(Shape.Start, 0, 0, Style.Bilingual(Shape.Start));
        Box z0 = d.Add(Shape.Process, 0, 112, "Sıfırla");
        Box s1 = d.Add(Shape.Process, 0, 224, "Sayacı başlat");
        Box t = d.Add(Shape.Process, 0, 336, "Toplamı artır");
        Box inc = d.Add(Shape.Process, 0, 448, "Sayacı artır");
        Box c = d.Add(Shape.Decision, 0, 580, "Sayaç 5 veya küçük mü?");
        Box z = d.Add(Shape.Display, -180, 724, "Sonucu yaz");
        Box e = d.Add(Shape.End, -180, 842, Style.Bilingual(Shape.End));
        z0.Rule = "toplam = 0"; s1.Rule = "sayac = 1";
        t.Rule = "toplam = toplam + sayac"; inc.Rule = "sayac = sayac + 1";
        c.Rule = "sayac <= 5"; // 1+2+3+4+5 = 15
        z.Rule = "Toplam = {toplam}";
        d.Link(a, z0, ""); d.Link(z0, s1, ""); d.Link(s1, t, ""); d.Link(t, inc, ""); d.Link(inc, c, "");
        d.Link(c, z, "Hayır"); d.Link(z, e, "");
        d.Link(c, t, "Evet");
        return d;
    }

    static Chart Approval() {
        Chart d = new Chart();
        Box a = d.Add(Shape.Start, 0, 0, Style.Bilingual(Shape.Start));
        Box f = d.Add(Shape.ManualInput, 0, 120, "Tutarı gir");
        Box k = d.Add(Shape.Decision, 0, 250, "Tutar 1000'den küçük mü?");
        Box y = d.Add(Shape.Process, -170, 392, "Onaya gönder");
        Box n = d.Add(Shape.Process, 170, 392, "Yönetici onayı");
        Box o = d.Add(Shape.Display, 0, 512, "Sonucu göster");
        Box z = d.Add(Shape.End, 0, 626, Style.Bilingual(Shape.End));
        f.Rule = "tutar"; k.Rule = "tutar < 1000"; o.Rule = "Sonuç = {sonuc}";
        y.Rule = "sonuc = tutar * 0,18"; n.Rule = "sonuc = tutar * 0,08";
        d.Link(a, f, ""); d.Link(f, k, ""); d.Link(k, y, "Evet"); d.Link(k, n, "Hayır");
        d.Link(y, o, ""); d.Link(n, o, ""); d.Link(o, z, "");
        return d;
    }

    static Chart Reminder() {
        Chart d = new Chart();
        Box a = d.Add(Shape.Start, 0, 0, Style.Bilingual(Shape.Start));
        Box w = d.Add(Shape.Delay, 0, 118, "Bekle");
        Box m = d.Add(Shape.Display, 0, 236, "Hatırlatma gönder");
        Box z = d.Add(Shape.End, 0, 350, Style.Bilingual(Shape.End));
        w.DelaySeconds = 3m; m.Rule = "Süre doldu";
        d.Link(a, w, ""); d.Link(w, m, ""); d.Link(m, z, "");
        return d;
    }

    public void Validate() {
        HashSet<string> ids = new HashSet<string>();
        if (Boxes == null || Edges == null) throw new InvalidDataException("Şema verisi okunamadı.");
        foreach (Box b in Boxes) {
            if (b == null || String.IsNullOrWhiteSpace(b.Id) || !ids.Add(b.Id) || !Enum.IsDefined(typeof(Shape), b.Kind) ||
               !(Math.Abs(b.X) <= 1000000 && Math.Abs(b.Y) <= 1000000)) throw new InvalidDataException("Şema bozuk: geçersiz şekil.");
            if (b.W < 0 || b.H < 0 || b.W > 4000 || b.H > 4000) throw new InvalidDataException("Şekil boyutu geçersiz.");
            b.Label = b.Label ?? ""; b.Rule = b.Rule ?? "";
            if (b.FontSize < 0 || b.FontSize > 96) b.FontSize = 0;
            if (b.DelaySeconds < 0 || b.DelaySeconds > 86400) throw new InvalidDataException("Bekleme süresi 0–86400 saniye arasında olmalı.");
        }
        foreach (Edge e in Edges) {
            if (e == null || !ids.Contains(e.From) || !ids.Contains(e.To) || e.From == e.To) throw new InvalidDataException("Şema bozuk: geçersiz ok.");
            e.Label = e.Label ?? "";
            if (e.Width < 0 || e.Width > 20) e.Width = 0;
        }
    }

    public Chart Copy() {
        Chart c = new Chart { OrthogonalArrows = OrthogonalArrows };
        foreach (var b in Boxes) c.Boxes.Add(b.Clone());
        foreach (var e in Edges) c.Edges.Add(e.Clone());
        return c;
    }

    // Deep copy of a subset, with brand new ids, offset by dx/dy.
    public Chart Fragment(IList<Box> pick, float dx, float dy) {
        Chart c = new Chart(); var map = new Dictionary<string, string>();
        foreach (var b in pick) {
            Box n = b.Clone(); n.Id = Guid.NewGuid().ToString("N"); n.X += dx; n.Y += dy;
            map[b.Id] = n.Id; c.Boxes.Add(n);
        }
        foreach (var e in Edges) if (map.ContainsKey(e.From) && map.ContainsKey(e.To)) {
            Edge n = e.Clone(); n.From = map[e.From]; n.To = map[e.To]; c.Edges.Add(n);
        }
        return c;
    }

    static readonly XmlSerializer Ser = new XmlSerializer(typeof(Chart));
    public byte[] ToBytes(){using(var s=new MemoryStream()){Ser.Serialize(s,this);return s.ToArray();}}
    public static Chart Open(string file){using(var stream=File.OpenRead(file))return Read(stream);}
    public static Chart Read(Stream stream) {
        var opt = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 10000000 };
        try {
            using (var reader = XmlReader.Create(stream, opt)) {
                var d = (Chart)Ser.Deserialize(reader); d.Validate(); return d;
            }
        } catch (InvalidDataException) { throw; }
        catch (XmlException) { throw new InvalidDataException("Bu dosya bir akış şeması değil ya da bozuk.\nflowchartmakerots .akis dosyalarını açar."); }
        catch (InvalidOperationException) { throw new InvalidDataException("Bu dosya bir akış şeması değil ya da bozuk.\nflowchartmakerots .akis dosyalarını açar."); }
    }
    public static void Atomic(string file, Action<Stream> write) {
        string dir = Path.GetDirectoryName(Path.GetFullPath(file));
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("Klasör bulunamadı: " + dir);
        string tmp = Path.Combine(dir, Guid.NewGuid() + ".tmp");
        try {
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write)) write(stream);
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    public void Save(string file) { Atomic(file, s => Ser.Serialize(s, this)); }
}

static class Style {
    public static Color Ink = Color.FromArgb(29, 40, 55), Muted = Color.FromArgb(83, 98, 113), Accent = Color.FromArgb(18, 107, 99);
    public static Color Canvas = Color.FromArgb(249, 250, 248), Paper = Color.White;

    public static Color[] Fill = {
        Color.FromArgb(213,244,231), Color.FromArgb(221,232,252), Color.FromArgb(255,235,193), Color.FromArgb(231,224,251),
        Color.Honeydew, Color.LightCyan, Color.Lavender, Color.MistyRose, Color.PeachPuff, Color.LightSteelBlue,
        Color.LemonChiffon, Color.PaleTurquoise, Color.Bisque, Color.LavenderBlush, Color.FromArgb(220,255,220), Color.FromArgb(255,220,220),
        Color.FromArgb(255,249,196),Color.Honeydew,Color.Lavender,Color.LightCyan
    };
    public static Color[] Line = {
        Color.FromArgb(48,130,99), Color.FromArgb(73,111,174), Color.FromArgb(169,116,36), Color.FromArgb(123,96,167),
        Color.SeaGreen, Color.Teal, Color.SlateBlue, Color.IndianRed, Color.Sienna, Color.SteelBlue,
        Color.DarkGoldenrod, Color.DarkCyan, Color.Peru, Color.PaleVioletRed, Color.FromArgb(0,150,0), Color.FromArgb(200,0,0),
        Color.FromArgb(176,141,32),Color.SeaGreen,Color.SlateBlue,Color.Teal
    };

    // Fill swatches offered by the format panel.
    public static Color[] Swatches = {
        Color.FromArgb(213,244,231), Color.FromArgb(221,232,252), Color.FromArgb(255,235,193), Color.FromArgb(231,224,251),
        Color.White, Color.FromArgb(236,240,238), Color.FromArgb(255,224,224), Color.FromArgb(255,249,196)
    };
    public static Color[] InkSwatches = {
        Color.FromArgb(29,40,55), Color.FromArgb(18,107,99), Color.FromArgb(73,111,174), Color.FromArgb(169,116,36),
        Color.FromArgb(123,96,167), Color.FromArgb(178,58,58), Color.FromArgb(83,98,113), Color.FromArgb(46,125,50)
    };

    public static SizeF Size(Shape k) {
        float w = 166, h = 62;
        if (k == Shape.Decision) { w = 196; h = 96; }
        if (k == Shape.Delay) h = 82;
        if (k == Shape.Connector) { w = 118; h = 118; }
        if (k == Shape.Note) { w = 172; h = 92; }
        return new SizeF(w, h);
    }

    public static Font Font(float size, bool bold = false) {
        return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public static GraphicsPath Path(Shape shape, RectangleF r) {
        var p = new GraphicsPath(); float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        if (shape == Shape.Decision) p.AddPolygon(new[] { new PointF(x + w / 2, y), new PointF(r.Right, y + h / 2), new PointF(x + w / 2, r.Bottom), new PointF(x, y + h / 2) });
        else if (shape == Shape.Data) p.AddPolygon(new[] { new PointF(x + w * .14f, y), new PointF(r.Right, y), new PointF(r.Right - w * .14f, r.Bottom), new PointF(x, r.Bottom) });
        else if (shape == Shape.Connector) p.AddEllipse(r);
        else if (shape == Shape.Database) {
            p.AddArc(x, y, w, h * .31f, 180, 180);
            p.AddLine(r.Right, y + h * .155f, r.Right, r.Bottom - h * .155f);
            p.AddArc(x, r.Bottom - h * .31f, w, h * .31f, 0, 180);
            p.CloseFigure();
        } else if (shape == Shape.Document) {
            p.AddLines(new[] { new PointF(x, r.Bottom - h * .14f), new PointF(x, y), new PointF(r.Right, y), new PointF(r.Right, r.Bottom - h * .14f) });
            p.AddBezier(r.Right, r.Bottom - h * .14f, x + w * .65f, y + h * .48f, x + w * .35f, y + h * 1.21f, x, r.Bottom - h * .14f);
            p.CloseFigure();
        } else if (shape == Shape.Delay) {
            float cap=Math.Min(h,w*.8f);
            p.AddLine(x, y, x + w - cap / 2, y);
            p.AddArc(r.Right - Math.Min(h,w*.8f), y, Math.Min(h,w*.8f), h, 270, 180);
            p.AddLine(r.Right - Math.Min(h,w*.8f)/2, r.Bottom, x, r.Bottom);
            p.CloseFigure();
        } else if (shape == Shape.ManualInput) p.AddPolygon(new[] { new PointF(x, y + h * .27f), new PointF(r.Right, y), new PointF(r.Right, r.Bottom), new PointF(x, r.Bottom) });
        else if (shape == Shape.Display) {
            p.AddLines(new[] { new PointF(x, y + h / 2), new PointF(x + w * .12f, y), new PointF(r.Right - Math.Min(h,w*.8f)/2, y) });
            p.AddArc(r.Right - Math.Min(h,w*.8f), y, Math.Min(h,w*.8f), h, 270, 180);
            p.AddLine(r.Right - Math.Min(h,w*.8f)/2, r.Bottom, x + w * .12f, r.Bottom);
            p.CloseFigure();
        } else if (shape == Shape.Preparation || shape == Shape.Loop) p.AddPolygon(new[] { new PointF(x, y + h / 2), new PointF(x + w * .12f, y), new PointF(r.Right - w * .12f, y), new PointF(r.Right, y + h / 2), new PointF(r.Right - w * .12f, r.Bottom), new PointF(x + w * .12f, r.Bottom) });
        else if (shape == Shape.ManualWork) p.AddPolygon(new[] { new PointF(x, y), new PointF(r.Right, y), new PointF(r.Right - w * .15f, r.Bottom), new PointF(x + w * .15f, r.Bottom) });
        else if (shape == Shape.OffPage) p.AddPolygon(new[] { new PointF(x, y), new PointF(r.Right, y), new PointF(r.Right, r.Bottom - h * .26f), new PointF(x + w / 2, r.Bottom), new PointF(x, r.Bottom - h * .26f) });
        else if (shape == Shape.Note) {
            float f = Math.Min(18, h * .28f);
            p.AddPolygon(new[] { new PointF(x, y), new PointF(r.Right - f, y), new PointF(r.Right, y + f), new PointF(r.Right, r.Bottom), new PointF(x, r.Bottom) });
        } else if (shape == Shape.Subprocess) p.AddRectangle(r);
        else {
            float d = (shape == Shape.Terminal || shape == Shape.Start || shape == Shape.End) ? Math.Min(w,h) : Math.Min(w, Math.Min(12, h * .3f));
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(r.Right - d, y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(x, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
        }
        return p;
    }

    public static void Detail(Graphics g, Pen pen, Shape shape, RectangleF r) {
        float pad = r.Width * .085f;
        if (shape == Shape.Subprocess) { g.DrawLine(pen, r.X + pad, r.Y, r.X + pad, r.Bottom); g.DrawLine(pen, r.Right - pad, r.Y, r.Right - pad, r.Bottom); }
        if (shape == Shape.Function) { g.DrawLine(pen,r.X+pad,r.Y,r.X+pad,r.Bottom); g.DrawLine(pen,r.Right-pad,r.Y,r.Right-pad,r.Bottom); }
        if (shape == Shape.Window) { float header=Math.Min(r.Height*.22f,14);g.DrawLine(pen,r.X,r.Y+header,r.Right,r.Y+header); }
        if (shape == Shape.Database) g.DrawArc(pen, r.X, r.Y, r.Width, r.Height * .31f, 0, 180);
        if (shape == Shape.Note) { float f = Math.Min(18, r.Height * .28f); g.DrawLine(pen, r.Right - f, r.Y, r.Right - f, r.Y + f); g.DrawLine(pen, r.Right - f, r.Y + f, r.Right, r.Y + f); }
    }

    public static RectangleF TextRect(Shape k, RectangleF r) {
        float w = r.Width, h = r.Height;
        switch (k) {
            case Shape.Decision: return new RectangleF(r.X + w * .24f, r.Y + h * .25f, w * .52f, h * .5f);
            case Shape.Data: return new RectangleF(r.X + w * .16f, r.Y + 6, w * .68f, h - 12);
            case Shape.ManualInput: return new RectangleF(r.X + 8, r.Y + h * .3f, w - 16, h * .66f);
            case Shape.ManualWork: return new RectangleF(r.X + w * .17f, r.Y + 6, w * .66f, h - 12);
            case Shape.OffPage: return new RectangleF(r.X + w * .1f, r.Y + 5, w * .8f, h * .64f);
            case Shape.Display: return new RectangleF(r.X + w * .17f, r.Y + h * .14f, w * .64f, h * .72f);
            case Shape.Loop:
            case Shape.Preparation: return new RectangleF(r.X + w * .15f, r.Y + 6, w * .7f, h - 12);
            case Shape.Document: return new RectangleF(r.X + 10, r.Y + 5, w - 20, h * .78f);
            case Shape.Database: return new RectangleF(r.X + 10, r.Y + h * .2f, w - 20, h * .62f);
            case Shape.Connector: return new RectangleF(r.X + 15, r.Y + 15, w - 30, h - 30);
            case Shape.Delay: return new RectangleF(r.X + 10, r.Y + 5, w - 26, h - 10);
            case Shape.Note: return new RectangleF(r.X + 11, r.Y + 10, w - 22, h - 18);
            default: return new RectangleF(r.X + 9, r.Y + 5, w - 18, h - 10);
        }
    }

    public static float BaseFont(Shape k) {
        if (k == Shape.Connector) return 12;
        if (k == Shape.Note) return 13;
        return 15;
    }

    public static Font Fit(Graphics g, string text, Shape k, RectangleF area, float overrideSize) {
        float size = overrideSize > 0 ? overrideSize : BaseFont(k);
        bool bold = k != Shape.Note;
        float limit = overrideSize > 0 ? Math.Min(9, overrideSize) : 9;
        for (float s = size; s >= limit; s -= .5f) {
            using (var f = Font(s, bold)) {
                SizeF m = g.MeasureString(text, f, new SizeF(Math.Max(8, area.Width), 4000));
                if (m.Height <= area.Height && m.Width <= area.Width + 1) return Font(s, bold);
            }
        }
        return Font(limit, bold);
    }

    public static string[] English = { "Start / End", "Process", "Decision", "Input / Output", "Manual Input", "Display", "Document", "Database", "Preparation", "Subprocess", "Delay", "Connector", "Manual Operation", "Off-page Connector", "Start", "End", "Note", "Loop", "Function", "Window" };
    public static string[] Names = { "Başlangıç / Bitiş", "İşlem", "Karar", "Girdi / Çıktı", "Elle giriş", "Ekran çıktısı", "Belge", "Veri tabanı", "Hazırlık", "Alt süreç", "Gecikme", "Bağlayıcı", "Elle işlem", "Sayfa geçişi", "Başlangıç", "Bitiş", "Not", "Döngü", "Fonksiyon", "Pencere" };
    public static string Bilingual(Shape k) { return Names[(int)k] + "\n" + English[(int)k]; }

    public static StringFormat Center() {
        return new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
    }
}
}
