using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Akis {
// Arrangement helpers shared by the toolbar and the menus.
static class Arrange {
    public static RectangleF Union(IEnumerable<Box> sel) {
        RectangleF u = RectangleF.Empty; bool first = true;
        foreach (var b in sel) { if (first) { u = b.Bounds(); first = false; } else u = RectangleF.Union(u, b.Bounds()); }
        return u;
    }

    public static void Align(IList<Box> sel, string mode) {
        if (sel.Count < 2) return;
        RectangleF u = Union(sel);
        foreach (var b in sel) {
            RectangleF r = b.Bounds();
            switch (mode) {
                case "left": b.X = u.Left + r.Width / 2; break;
                case "right": b.X = u.Right - r.Width / 2; break;
                case "hcenter": b.X = u.X + u.Width / 2; break;
                case "top": b.Y = u.Top + r.Height / 2; break;
                case "bottom": b.Y = u.Bottom - r.Height / 2; break;
                case "vcenter": b.Y = u.Y + u.Height / 2; break;
            }
        }
    }

    public static void Distribute(IList<Box> sel, bool horizontal) {
        if (sel.Count < 3) return;
        var list = sel.OrderBy(b => horizontal ? b.X : b.Y).ToList();
        float first = horizontal ? list[0].X : list[0].Y;
        float last = horizontal ? list[list.Count - 1].X : list[list.Count - 1].Y;
        float step = (last - first) / (list.Count - 1);
        for (int i = 1; i < list.Count - 1; i++) {
            if (horizontal) list[i].X = first + step * i; else list[i].Y = first + step * i;
        }
    }

    // Longest-path layering: every shape sits one row below its deepest parent.
    public static void Auto(Chart doc) {
        if (doc.Boxes.Count < 2) return;
        var depth = new Dictionary<string, int>();
        foreach (var b in doc.Boxes) depth[b.Id] = 0;
        var roots = doc.Boxes.Where(b => !doc.Edges.Any(e => e.To == b.Id)).ToList();
        if (roots.Count == 0) roots.Add(doc.Boxes.OrderBy(b => b.Y).First());
        for (int pass = 0; pass < doc.Boxes.Count + 1; pass++) {
            bool changed = false;
            foreach (var e in doc.Edges) {
                if (!depth.ContainsKey(e.From) || !depth.ContainsKey(e.To)) continue;
                int want = depth[e.From] + 1;
                if (depth[e.To] < want && want <= doc.Boxes.Count) { depth[e.To] = want; changed = true; }
            }
            if (!changed) break;
        }
        var rows = new Dictionary<int, List<Box>>();
        foreach (var b in doc.Boxes) {
            int d = depth[b.Id];
            if (!rows.ContainsKey(d)) rows[d] = new List<Box>();
            rows[d].Add(b);
        }
        float y = 0;
        foreach (var key in rows.Keys.OrderBy(k => k)) {
            var row = rows[key].OrderBy(b => b.X).ToList();
            float spacing = 210;
            for (int i = 0; i < row.Count; i++) {
                row[i].X = (i - (row.Count - 1) / 2f) * spacing;
                row[i].Y = y;
            }
            float tallest = row.Max(b => b.Bounds().Height);
            y += tallest + 74;
        }
    }
}
}
