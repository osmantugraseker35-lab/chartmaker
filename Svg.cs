using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;

namespace Akis {
// Vector export: every shape is written as native SVG so the result stays editable elsewhere.
static class Svg {
    static string N(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
    static string Esc(string s) { return (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"); }

    static string Points(RectangleF r, params float[] xy) {
        var sb = new StringBuilder();
        for (int i = 0; i + 1 < xy.Length; i += 2) {
            if (i > 0) sb.Append(' ');
            sb.Append(N(r.X + r.Width * xy[i])).Append(',').Append(N(r.Y + r.Height * xy[i + 1]));
        }
        return sb.ToString();
    }

    static string Body(Shape k, RectangleF r) {
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        switch (k) {
            case Shape.Decision:
                return "<polygon points=\"" + N(x + w / 2) + "," + N(y) + " " + N(x + w) + "," + N(y + h / 2) + " " + N(x + w / 2) + "," + N(y + h) + " " + N(x) + "," + N(y + h / 2) + "\"";
            case Shape.Data:
                return "<polygon points=\"" + Points(r, .14f, 0, 1, 0, .86f, 1, 0, 1) + "\"";
            case Shape.ManualInput:
                return "<polygon points=\"" + Points(r, 0, .27f, 1, 0, 1, 1, 0, 1) + "\"";
            case Shape.Loop:
            case Shape.Preparation:
                return "<polygon points=\"" + Points(r, 0, .5f, .12f, 0, .88f, 0, 1, .5f, .88f, 1, .12f, 1) + "\"";
            case Shape.ManualWork:
                return "<polygon points=\"" + Points(r, 0, 0, 1, 0, .85f, 1, .15f, 1) + "\"";
            case Shape.OffPage:
                return "<polygon points=\"" + Points(r, 0, 0, 1, 0, 1, .74f, .5f, 1, 0, .74f) + "\"";
            case Shape.Note: {
                float f = Math.Min(18, h * .28f);
                return "<polygon points=\"" + N(x) + "," + N(y) + " " + N(x + w - f) + "," + N(y) + " " + N(x + w) + "," + N(y + f) + " " + N(x + w) + "," + N(y + h) + " " + N(x) + "," + N(y + h) + "\"";
            }
            case Shape.Connector:
                return "<ellipse cx=\"" + N(x + w / 2) + "\" cy=\"" + N(y + h / 2) + "\" rx=\"" + N(w / 2) + "\" ry=\"" + N(h / 2) + "\"";
            case Shape.Database:
                return "<path d=\"M" + N(x) + "," + N(y + h * .155f) + " A" + N(w / 2) + "," + N(h * .155f) + " 0 0 1 " + N(x + w) + "," + N(y + h * .155f) +
                       " L" + N(x + w) + "," + N(y + h - h * .155f) + " A" + N(w / 2) + "," + N(h * .155f) + " 0 0 1 " + N(x) + "," + N(y + h - h * .155f) + " Z\"";
            case Shape.Document:
                return "<path d=\"M" + N(x) + "," + N(y) + " L" + N(x + w) + "," + N(y) + " L" + N(x + w) + "," + N(y + h * .86f) +
                       " C" + N(x + w * .65f) + "," + N(y + h * .48f) + " " + N(x + w * .35f) + "," + N(y + h * 1.21f) + " " + N(x) + "," + N(y + h * .86f) + " Z\"";
            case Shape.Display:
                return "<path d=\"M" + N(x) + "," + N(y + h / 2) + " L" + N(x + w * .12f) + "," + N(y) + " L" + N(x + w - Math.Min(h,w*.8f) / 2) + "," + N(y) +
                       " A" + N(Math.Min(h,w*.8f) / 2) + "," + N(h / 2) + " 0 0 1 " + N(x + w - Math.Min(h,w*.8f) / 2) + "," + N(y + h) + " L" + N(x + w * .12f) + "," + N(y + h) + " Z\"";
            case Shape.Delay:
                return "<path d=\"M" + N(x) + "," + N(y) + " L" + N(x + w - Math.Min(h,w*.8f) / 2) + "," + N(y) +
                       " A" + N(Math.Min(h,w*.8f) / 2) + "," + N(h / 2) + " 0 0 1 " + N(x + w - Math.Min(h,w*.8f) / 2) + "," + N(y + h) + " L" + N(x) + "," + N(y + h) + " Z\"";
            default: {
                float rx = (k == Shape.Terminal || k == Shape.Start || k == Shape.End) ? Math.Min(w,h)/2 : Math.Min(Math.Min(w,h)/2,Math.Min(10,h*.3f));
                return "<rect x=\"" + N(x) + "\" y=\"" + N(y) + "\" width=\"" + N(w) + "\" height=\"" + N(h) + "\" rx=\"" + N(rx) + "\" ry=\"" + N(rx) + "\"";
            }
        }
    }

    static IEnumerable<string> Lines(string text, float width, float size) {
        float per = Math.Max(4, size * .54f);
        int max = Math.Max(4, (int)(width / per));
        foreach (var hard in (text ?? "").Split('\n')) {
            var words = hard.Split(' ');
            var line = new StringBuilder();
            foreach (var word in words) {
                if (line.Length > 0 && line.Length + 1 + word.Length > max) { yield return line.ToString(); line.Length = 0; }
                if (line.Length > 0) line.Append(' ');
                line.Append(word);
            }
            yield return line.ToString();
        }
    }

    static void Text(StringBuilder sb, string text, RectangleF area, float size, bool bold, string color) {
        var lines = Lines(text, area.Width, size).ToList();
        float lh = size * 1.22f;
        float cy = area.Y + area.Height / 2 - (lines.Count - 1) * lh / 2;
        sb.Append("<text x=\"").Append(N(area.X + area.Width / 2)).Append("\" font-family=\"Segoe UI, Arial, sans-serif\" font-size=\"").Append(N(size)).Append("\"");
        if (bold) sb.Append(" font-weight=\"600\"");
        sb.Append(" fill=\"").Append(color).Append("\" text-anchor=\"middle\">");
        for (int i = 0; i < lines.Count; i++) {
            sb.Append("<tspan x=\"").Append(N(area.X + area.Width / 2)).Append("\" y=\"").Append(N(cy + i * lh)).Append("\" dominant-baseline=\"middle\">").Append(Esc(lines[i])).Append("</tspan>");
        }
        sb.Append("</text>\n");
    }

    public static void Save(Chart doc, string file) {
        doc.Sanitize();
        RectangleF r = doc.Bounds(); r.Inflate(40, 40);
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(N(r.Width)).Append("\" height=\"").Append(N(r.Height))
          .Append("\" viewBox=\"").Append(N(r.X)).Append(' ').Append(N(r.Y)).Append(' ').Append(N(r.Width)).Append(' ').Append(N(r.Height)).Append("\">\n");
        sb.Append("<rect x=\"").Append(N(r.X)).Append("\" y=\"").Append(N(r.Y)).Append("\" width=\"").Append(N(r.Width)).Append("\" height=\"").Append(N(r.Height)).Append("\" fill=\"#ffffff\"/>\n");

        using (var board = new Board()) {
        board.Doc = doc;
        foreach (var e in doc.Edges) {
            var pts = board.RouteFor(e); if (pts == null) continue;
            Color c = e.Stroke!=-1 ? Color.FromArgb(e.Stroke) : Color.FromArgb(83, 99, 110);
            float width = e.Width > 0 ? e.Width : 2;
            var d = new StringBuilder();
            for (int i = 0; i < pts.Length; i++) d.Append(i == 0 ? "M" : " L").Append(N(pts[i].X)).Append(',').Append(N(pts[i].Y));
            sb.Append("<path d=\"").Append(d).Append("\" fill=\"none\" stroke=\"").Append(Hex(c)).Append("\" stroke-width=\"").Append(N(width)).Append('"');
            if (e.Dashed) sb.Append(" stroke-dasharray=\"6,4\"");
            sb.Append("/>\n");
            float dx = pts[pts.Length - 1].X - pts[pts.Length - 2].X, dy = pts[pts.Length - 1].Y - pts[pts.Length - 2].Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len > .1f) {
                dx /= len; dy /= len;
                var tip = pts[pts.Length - 1];
                sb.Append("<polygon points=\"")
                  .Append(N(tip.X)).Append(',').Append(N(tip.Y)).Append(' ')
                  .Append(N(tip.X - 11 * dx + 5 * dy)).Append(',').Append(N(tip.Y - 11 * dy - 5 * dx)).Append(' ')
                  .Append(N(tip.X - 11 * dx - 5 * dy)).Append(',').Append(N(tip.Y - 11 * dy + 5 * dx))
                  .Append("\" fill=\"").Append(Hex(c)).Append("\"/>\n");
            }
            if (e.Label.Length > 0) {
                var label = Board.EdgeLabelBounds(pts,new SizeF(Math.Max(34,e.Label.Length*9.4f),24));
                Text(sb, e.Label, label, 13, true, Hex(Color.FromArgb(29, 40, 55)));
            }
        }

        }
        foreach (var b in doc.Boxes) {
            int k = (int)b.Kind;
            Color fill = (b.Fill!=-1 || b.WhiteFill) ? Color.FromArgb(b.Fill) : Style.Fill[k];
            Color line = b.Stroke!=-1 ? Color.FromArgb(b.Stroke) : Style.Line[k];
            sb.Append(Body(b.Kind, b.Bounds())).Append(" fill=\"").Append(Hex(fill)).Append("\" stroke=\"").Append(Hex(line)).Append("\" stroke-width=\"1.6\" stroke-linejoin=\"round\"/>\n");
            if (b.Kind == Shape.Subprocess || b.Kind == Shape.Function) {
                float pad = b.Bounds().Width * .085f;
                sb.Append("<path d=\"M").Append(N(b.Bounds().X + pad)).Append(',').Append(N(b.Bounds().Y)).Append(" L").Append(N(b.Bounds().X + pad)).Append(',').Append(N(b.Bounds().Bottom))
                  .Append(" M").Append(N(b.Bounds().Right - pad)).Append(',').Append(N(b.Bounds().Y)).Append(" L").Append(N(b.Bounds().Right - pad)).Append(',').Append(N(b.Bounds().Bottom))
                  .Append("\" stroke=\"").Append(Hex(line)).Append("\" stroke-width=\"1.6\" fill=\"none\"/>\n");
            }
            if (b.Kind == Shape.Note) {
                var nb = b.Bounds(); float f = Math.Min(18, nb.Height * .28f);
                sb.Append("<path d=\"M").Append(N(nb.Right - f)).Append(',').Append(N(nb.Y)).Append(" L").Append(N(nb.Right - f)).Append(',').Append(N(nb.Y + f))
                  .Append(" L").Append(N(nb.Right)).Append(',').Append(N(nb.Y + f)).Append("\" stroke=\"").Append(Hex(line)).Append("\" stroke-width=\"1.6\" fill=\"none\"/>\n");
            }
            if (b.Kind == Shape.Window) {
                float y = b.Bounds().Y + Math.Min(b.Bounds().Height * .22f,14);
                sb.Append("<path d=\"M").Append(N(b.Bounds().X)).Append(',').Append(N(y)).Append(" L").Append(N(b.Bounds().Right)).Append(',').Append(N(y))
                  .Append("\" stroke=\"").Append(Hex(line)).Append("\" stroke-width=\"1.6\" fill=\"none\"/>\n");
            }
            if (b.Kind == Shape.Database) {
                sb.Append("<path d=\"M").Append(N(b.Bounds().X)).Append(',').Append(N(b.Bounds().Y + b.Bounds().Height * .155f))
                  .Append(" A").Append(N(b.Bounds().Width / 2)).Append(',').Append(N(b.Bounds().Height * .155f)).Append(" 0 0 0 ")
                  .Append(N(b.Bounds().Right)).Append(',').Append(N(b.Bounds().Y + b.Bounds().Height * .155f))
                  .Append("\" stroke=\"").Append(Hex(line)).Append("\" stroke-width=\"1.6\" fill=\"none\"/>\n");
            }
            string caption = b.Kind == Shape.Delay ? b.Label + "\n" + Engine.Number(b.DelaySeconds) + " sn" : b.Label;
            Text(sb, caption, Style.TextRect(b.Kind, b.Bounds()), b.FontSize > 0 ? b.FontSize : Style.BaseFont(b.Kind), b.Kind != Shape.Note, Hex(Style.Ink));
        }

        sb.Append("</svg>\n");
        Chart.Atomic(file, s => { using (var w = new StreamWriter(s, new UTF8Encoding(false))) w.Write(sb.ToString()); });
    }
}
}
