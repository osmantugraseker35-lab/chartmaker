using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Akis {
// Import and export of .json, .drawio (diagrams.net) and .fprg (Flowgorithm).
// The native format stays .akis; everything here converts to and from Chart.
static class Formats {
    public const string OpenFilter = "Tüm şemalar (*.akis;*.json;*.drawio;*.fprg)|*.akis;*.json;*.drawio;*.fprg|Akış şeması (*.akis)|*.akis|JSON (*.json)|*.json|draw.io (*.drawio)|*.drawio|Flowgorithm (*.fprg)|*.fprg";
    const long MaxFile = 32L * 1024 * 1024;

    public static bool IsNative(string file) { return string.Equals(Path.GetExtension(file), ".akis", StringComparison.OrdinalIgnoreCase); }

    public static Chart Load(string file) {
        string ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext != ".json" && ext != ".drawio" && ext != ".fprg" && ext != ".xml") return Chart.Open(file);
        if (new FileInfo(file).Length > MaxFile) throw new InvalidDataException("Dosya çok büyük (en fazla 32 MB).");
        using (var stream = File.OpenRead(file)) {
            Chart chart;
            if (ext == ".json") chart = ReadJson(stream);
            else if (ext == ".fprg") chart = ReadFprg(stream);
            else chart = ReadDrawio(stream);
            Clean(chart);
            chart.Validate();
            return chart;
        }
    }
    // Characters XML cannot hold (e.g. \u0001 inside a JSON string) would make the next .akis/.svg save fail.
    static void Clean(Chart c) { c.Sanitize(); }

    // ext: ".json", ".drawio" or ".fprg".
    public static void Save(Chart chart, string file) {
        chart.Sanitize();
        string ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext == ".json") Chart.Atomic(file, s => WriteJson(chart, s));
        else if (ext == ".drawio") Chart.Atomic(file, s => WriteDrawio(chart, s));
        else if (ext == ".fprg") { var doc = FprgDocument(chart); Chart.Atomic(file, s => WriteXml(doc, s)); }
        else chart.Save(file);
    }

    static readonly XmlReaderSettings SafeXml = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64000000 };
    static InvalidDataException Bad(string what) { return new InvalidDataException(what); }
    static string F(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
    static void WriteXml(XDocument doc, Stream s) {
        var set = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
        using (var w = XmlWriter.Create(s, set)) doc.Save(w);
    }
    static XDocument LoadXml(Stream s, string what) {
        string text;
        using (var rd = new StreamReader(s, new UTF8Encoding(false), true)) text = rd.ReadToEnd();
        try { Shallow(text, what); using (var r = XmlReader.Create(new StringReader(text), SafeXml)) return XDocument.Load(r); }
        catch (XmlException) { }
        // Old Flowgorithm versions wrote "i <= n" and bare & inside attributes, and some files start with a blank line.
        try { string fixedText = FixAttributes(text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n')); Shallow(fixedText, what); using (var r = XmlReader.Create(new StringReader(fixedText), SafeXml)) return XDocument.Load(r); }
        catch (XmlException) { throw Bad("Bu dosya geçerli bir " + what + " dosyası değil ya da bozuk."); }
    }
    // A file nested thousands of levels deep would take minutes to load and overflow the stack while reading its steps: a quick pass rejects it first.
    static void Shallow(string text, string what) {
        using (var r = XmlReader.Create(new StringReader(text), SafeXml))
            while (r.Read()) if (r.Depth > 400) throw Bad("Bu " + what + " dosyası çok iç içe (400 düzeyden fazla); açılamaz.");
    }
    static string FixAttributes(string xml) {
        return Regex.Replace(xml, "=\"([^\"]*)\"", m => "=\"" + Regex.Replace(m.Groups[1].Value.Replace("<", "&lt;"), "&(?!(?:amp|lt|gt|quot|apos|#\\d+|#x[0-9a-fA-F]+);)", "&amp;") + "\"", RegexOptions.Singleline);
    }

    // ------------------------------------------------------------------ JSON
    public static void WriteJson(Chart c, Stream s) {
        var opt = new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var w = new Utf8JsonWriter(s, opt)) {
            w.WriteStartObject();
            w.WriteString("format", "flowchartmakerots");
            w.WriteNumber("version", 1);
            if (c.OrthogonalArrows.HasValue) w.WriteBoolean("orthogonalArrows", c.OrthogonalArrows.Value);
            w.WriteStartArray("boxes");
            foreach (var b in c.Boxes) {
                w.WriteStartObject();
                w.WriteString("id", b.Id);
                w.WriteString("kind", b.Kind.ToString());
                w.WriteNumber("x", b.X); w.WriteNumber("y", b.Y);
                w.WriteNumber("w", b.W); w.WriteNumber("h", b.H);
                w.WriteString("label", b.Label ?? "");
                w.WriteString("rule", b.Rule ?? "");
                w.WriteNumber("delaySeconds", b.DelaySeconds);
                w.WriteBoolean("dataOutput", b.DataOutput);
                w.WriteString("actionId", b.ActionId ?? "");
                w.WriteString("settings", b.Settings ?? "");
                if (!string.IsNullOrEmpty(b.Picture)) w.WriteString("picture", b.Picture);
                if (!string.IsNullOrEmpty(b.Custom)) w.WriteString("custom", b.Custom);
                w.WriteBoolean("breakpoint", b.Breakpoint);
                w.WriteBoolean("whiteFill", b.WhiteFill);
                w.WriteNumber("fill", b.Fill); w.WriteNumber("stroke", b.Stroke);
                w.WriteNumber("fontSize", b.FontSize);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("edges");
            foreach (var e in c.Edges) {
                w.WriteStartObject();
                w.WriteString("from", e.From); w.WriteString("to", e.To);
                w.WriteString("label", e.Label ?? "");
                w.WriteBoolean("ortho", e.Ortho);
                w.WriteNumber("stroke", e.Stroke); w.WriteNumber("width", e.Width);
                w.WriteBoolean("dashed", e.Dashed);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
    }

    static JsonElement? Prop(JsonElement o, params string[] names) {
        if (o.ValueKind != JsonValueKind.Object) return null;
        foreach (var n in names)
            foreach (var p in o.EnumerateObject())
                if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }
    // System.Text.Json will not decode a lone surrogate (\ud800, written by some JavaScript tools); read the text
    // by hand then, and Sanitize drops the half character, instead of failing the whole file.
    static string JText(JsonElement v) {
        try { return v.GetString(); }
        catch (InvalidOperationException) {
            string raw = v.GetRawText(); var sb = new StringBuilder();
            for (int i = 1; i < raw.Length - 1; i++) {
                char c = raw[i];
                if (c != '\\' || i + 1 >= raw.Length - 1) { sb.Append(c); continue; }
                char n = raw[++i]; int code;
                switch (n) {
                    case 'b': sb.Append('\b'); break; case 'f': sb.Append('\f'); break; case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break; case 't': sb.Append('\t'); break;
                    case 'u': if (i + 4 < raw.Length && int.TryParse(raw.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) { sb.Append((char)code); i += 4; } break;
                    default: sb.Append(n); break;
                }
            }
            return sb.ToString();
        }
    }
    static string JStr(JsonElement o, string d, params string[] names) {
        var v = Prop(o, names); if (v == null) return d;
        if (v.Value.ValueKind == JsonValueKind.String) return JText(v.Value) ?? d;
        if (v.Value.ValueKind == JsonValueKind.Number) return v.Value.GetRawText();
        return d;
    }
    static double JNum(JsonElement o, double d, params string[] names) {
        var v = Prop(o, names); if (v == null) return d;
        double r;
        if (v.Value.ValueKind == JsonValueKind.Number && v.Value.TryGetDouble(out r) && !double.IsNaN(r) && !double.IsInfinity(r)) return r;
        if (v.Value.ValueKind == JsonValueKind.String && double.TryParse(JText(v.Value), NumberStyles.Float, CultureInfo.InvariantCulture, out r) && !double.IsNaN(r) && !double.IsInfinity(r)) return r; // "NaN" and "Infinity" parse too
        return d;
    }
    static bool JBool(JsonElement o, bool d, params string[] names) {
        var v = Prop(o, names); if (v == null) return d;
        if (v.Value.ValueKind == JsonValueKind.True) return true;
        if (v.Value.ValueKind == JsonValueKind.False) return false;
        return d;
    }

    public static Chart ReadJson(Stream s) {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(s, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 64 }); }
        catch (JsonException) { throw Bad("Bu dosya geçerli bir JSON dosyası değil ya da bozuk."); }
        using (doc) try {
            var root = doc.RootElement;
            var boxes = Prop(root, "boxes", "nodes", "shapes");
            var edges = Prop(root, "edges", "links", "connections", "arrows");
            if (boxes == null || boxes.Value.ValueKind != JsonValueKind.Array) throw Bad("JSON içinde \"boxes\" listesi yok.");
            var c = new Chart(); bool placed = false;
            var ob = Prop(root, "orthogonalArrows");
            if (ob != null && (ob.Value.ValueKind == JsonValueKind.True || ob.Value.ValueKind == JsonValueKind.False)) c.OrthogonalArrows = ob.Value.GetBoolean();
            foreach (var item in boxes.Value.EnumerateArray()) {
                var b = new Box();
                string id = JStr(item, "", "id"); if (id.Length > 0) b.Id = id;
                string kind = JStr(item, "Process", "kind", "type", "shape");
                Shape k;
                int number;
                if (int.TryParse(kind, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) { if (!Enum.IsDefined(typeof(Shape), number)) throw Bad("Bilinmeyen şekil türü: " + kind); k = (Shape)number; }
                else if (!Enum.TryParse(kind, true, out k) || !Enum.IsDefined(typeof(Shape), k)) { if (!KindAlias(kind, out k)) throw Bad("Bilinmeyen şekil türü: " + kind); }
                bool outputAlias = string.Equals(kind.Trim(), "output", StringComparison.OrdinalIgnoreCase); // "output" is an Input/Output shape that shows its text
                b.Kind = k;
                b.X = (float)JNum(item, 0, "x"); b.Y = (float)JNum(item, 0, "y");
                if (Prop(item, "x") != null || Prop(item, "y") != null) placed = true; // same names, any case, as the values read above
                b.W = (float)JNum(item, 0, "w", "width"); b.H = (float)JNum(item, 0, "h", "height");
                b.Label = JStr(item, "", "label", "text", "name"); b.Rule = JStr(item, "", "rule");
                double delay = JNum(item, 1, "delaySeconds", "delay");
                if (delay < 0 || delay > 86400) throw Bad("Bekleme süresi 0–86400 saniye arasında olmalı.");
                b.DelaySeconds = (decimal)delay;
                b.DataOutput = JBool(item, outputAlias, "dataOutput"); b.ActionId = JStr(item, "", "actionId");
                b.Settings = JStr(item, "", "settings"); b.Picture = JStr(item, "", "picture"); b.Custom = JStr(item, "", "custom");
                b.Breakpoint = JBool(item, false, "breakpoint"); b.WhiteFill = JBool(item, false, "whiteFill");
                b.Fill = (int)JNum(item, -1, "fill"); b.Stroke = (int)JNum(item, -1, "stroke");
                b.FontSize = (float)JNum(item, 0, "fontSize");
                c.Boxes.Add(b);
            }
            if (edges != null && edges.Value.ValueKind == JsonValueKind.Array)
                foreach (var item in edges.Value.EnumerateArray()) {
                    var e = new Edge { From = JStr(item, null, "from", "source"), To = JStr(item, null, "to", "target"), Label = JStr(item, "", "label", "text") };
                    e.Ortho = JBool(item, false, "ortho"); e.Stroke = (int)JNum(item, -1, "stroke");
                    e.Width = (float)JNum(item, 0, "width"); e.Dashed = JBool(item, false, "dashed");
                    c.Edges.Add(e);
                }
            // yes/no, true/false ... become Evet/Hayır only on arrows that leave a decision or loop; other arrows keep their text
            var branchIds = new HashSet<string>(c.Boxes.Where(x => Engine.IsBranch(x.Kind)).Select(x => x.Id));
            foreach (var e in c.Edges) if (e.From != null && branchIds.Contains(e.From)) e.Label = BranchLabel(e.Label);
            // flowchart JSON written by other tools has no coordinates: lay it out instead of stacking every shape at 0,0
            // checked first: a repeated id or an arrow without "from" gets the usual message instead of failing inside the layout
            if (!placed && c.Boxes.Count > 1) { c.Validate(); Arrange.Auto(c); c.OrthogonalArrows = true; }
            return c;
        } catch (InvalidOperationException) { throw Bad("Bu JSON dosyasında okunamayan bir ad var (yarım Unicode karakteri)."); }
    }

    // Names other flowchart tools use for shapes (Mermaid, flowchart.js, plain JSON editors).
    static bool KindAlias(string name, out Shape k) {
        switch ((name ?? "").Trim().ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "")) {
            case "rect": case "rectangle": case "box": case "step": case "action": case "task": case "operation": case "square": case "roundrect": case "rounded": k = Shape.Process; return true;
            case "diamond": case "rhombus": case "condition": case "if": case "gateway": case "choice": k = Shape.Decision; return true;
            case "terminal": case "oval": case "ellipse": case "stadium": case "pill": case "terminator": k = Shape.Terminal; return true;
            case "begin": k = Shape.Start; return true;
            case "stop": case "finish": k = Shape.End; return true;
            case "parallelogram": case "io": case "inputoutput": case "input": case "output": k = Shape.Data; return true;
            case "doc": case "file": k = Shape.Document; return true;
            case "db": case "cylinder": case "storage": case "datastore": k = Shape.Database; return true;
            case "predefinedprocess": case "subroutine": case "call": k = Shape.Subprocess; return true;
            case "hexagon": case "prepare": k = Shape.Preparation; return true;
            case "circle": case "junction": case "onpage": k = Shape.Connector; return true;
            case "comment": case "annotation": case "text": k = Shape.Note; return true;
            case "wait": case "timer": k = Shape.Delay; return true;
        }
        k = Shape.Process; return false;
    }
    // Branch labels from other tools: 是/否, yes/no, true/false, y/n become the Evet/Hayır the engine looks for.
    static string BranchLabel(string label) {
        switch ((label ?? "").Trim().ToLowerInvariant()) {
            case "是": case "yes": case "y": case "true": case "doğru": case "dogru": case "ja": case "oui": case "sí": case "si": return "Evet";
            case "否": case "no": case "n": case "false": case "yanlış": case "yanlis": case "nein": case "non": return "Hayır";
        }
        return label;
    }

    // --------------------------------------------------------------- draw.io
    static string DrawioShape(Shape k) {
        switch (k) {
            case Shape.Terminal: case Shape.Start: case Shape.End: return "rounded=1;arcSize=50;";
            case Shape.Decision: return "rhombus;";
            case Shape.Data: return "shape=parallelogram;perimeter=parallelogramPerimeter;";
            case Shape.ManualInput: return "shape=manualInput;";
            case Shape.Display: return "shape=display;";
            case Shape.Document: return "shape=document;";
            case Shape.Database: return "shape=cylinder3;";
            case Shape.Preparation: case Shape.Loop: return "shape=hexagon;perimeter=hexagonPerimeter2;";
            case Shape.Subprocess: case Shape.Function: return "shape=process;";
            case Shape.Delay: return "shape=delay;";
            case Shape.Connector: return "ellipse;";
            case Shape.ManualWork: return "shape=trapezoid;perimeter=trapezoidPerimeter;flipV=1;";
            case Shape.OffPage: return "shape=offPageConnector;";
            case Shape.Note: return "shape=note;size=18;";
            default: return "rounded=0;";
        }
    }
    static string Hex(int argb) { return "#" + ((argb >> 16) & 255).ToString("X2") + ((argb >> 8) & 255).ToString("X2") + (argb & 255).ToString("X2"); }

    public static void WriteDrawio(Chart c, Stream s) {
        var root = new XElement("root", new XElement("mxCell", new XAttribute("id", "0")), new XElement("mxCell", new XAttribute("id", "1"), new XAttribute("parent", "0")));
        // draw.io keeps "0" and "1" for its own layers and every id once: a shape called 0 or 1, or e1 (as a JSON import can name them), gets another
        var used = new HashSet<string>(c.Boxes.Select(x => x.Id)) { "0", "1" }; var cellId = new Dictionary<string, string>();
        foreach (var b in c.Boxes) { string id = b.Id; if (id == "0" || id == "1") { int k2 = 1; do id = "akis" + b.Id + "_" + k2++; while (used.Contains(id)); used.Add(id); } cellId[b.Id] = id; }
        Func<string, string> cid = id => { string v; return cellId.TryGetValue(id ?? "", out v) ? v : id; };
        foreach (var b in c.Boxes) {
            int k = (int)b.Kind; var r = b.Bounds();
            int fill = (b.Fill != -1 || b.WhiteFill) ? b.Fill : Style.Fill[k].ToArgb();
            int line = b.Stroke != -1 ? b.Stroke : Style.Line[k].ToArgb();
            string style = DrawioShape(b.Kind) + "whiteSpace=wrap;html=0;fillColor=" + Hex(fill) + ";strokeColor=" + Hex(line) + ";fontColor=#1D2837;" + (b.FontSize > 0 ? "fontSize=" + F(b.FontSize) + ";" : "");
            var cell = new XElement("mxCell", new XAttribute("style", style), new XAttribute("vertex", "1"), new XAttribute("parent", "1"),
                new XElement("mxGeometry", new XAttribute("x", F(r.X)), new XAttribute("y", F(r.Y)), new XAttribute("width", F(r.Width)), new XAttribute("height", F(r.Height)), new XAttribute("as", "geometry")));
            var obj = new XElement("object", new XAttribute("label", b.Label ?? ""), new XAttribute("id", cid(b.Id)), new XAttribute("akisKind", b.Kind.ToString()));
            if (!string.IsNullOrEmpty(b.Rule)) obj.Add(new XAttribute("akisRule", b.Rule));
            if (!string.IsNullOrEmpty(b.ActionId)) obj.Add(new XAttribute("akisAction", b.ActionId));
            if (!string.IsNullOrEmpty(b.Settings)) obj.Add(new XAttribute("akisSettings", b.Settings));
            if (b.Kind == Shape.Delay) obj.Add(new XAttribute("akisDelay", b.DelaySeconds.ToString(CultureInfo.InvariantCulture)));
            if (b.DataOutput) obj.Add(new XAttribute("akisOutput", "1"));
            if (b.Breakpoint) obj.Add(new XAttribute("akisBreakpoint", "1"));
            if (!string.IsNullOrEmpty(b.Picture)) obj.Add(new XAttribute("akisPicture", b.Picture)); // Window image
            if (!string.IsNullOrEmpty(b.Custom)) obj.Add(new XAttribute("akisCustom", b.Custom));
            obj.Add(cell); root.Add(obj);
        }
        int n = 0;
        foreach (var e in c.Edges) {
            string style = "html=0;endArrow=block;endFill=1;" + ((c.OrthogonalArrows ?? e.Ortho) ? "edgeStyle=orthogonalEdgeStyle;rounded=0;" : "") // as the editor draws it (Board.RouteFor)
                + (e.Stroke != -1 ? "strokeColor=" + Hex(e.Stroke) + ";" : "") + (e.Width > 0 ? "strokeWidth=" + F(e.Width) + ";" : "") + (e.Dashed ? "dashed=1;" : "");
            string eid; do eid = "e" + (++n); while (!used.Add(eid));
            root.Add(new XElement("mxCell", new XAttribute("id", eid), new XAttribute("value", e.Label ?? ""), new XAttribute("style", style),
                new XAttribute("edge", "1"), new XAttribute("parent", "1"), new XAttribute("source", cid(e.From)), new XAttribute("target", cid(e.To)),
                new XElement("mxGeometry", new XAttribute("relative", "1"), new XAttribute("as", "geometry"))));
        }
        var model = new XElement("mxGraphModel", new XAttribute("dx", "1200"), new XAttribute("dy", "800"), new XAttribute("grid", "1"), new XAttribute("gridSize", "10"),
            new XAttribute("guides", "1"), new XAttribute("tooltips", "1"), new XAttribute("connect", "1"), new XAttribute("arrows", "1"), new XAttribute("fold", "1"),
            new XAttribute("page", "0"), new XAttribute("math", "0"), new XAttribute("shadow", "0"), root);
        var doc = new XDocument(new XElement("mxfile", new XAttribute("host", "flowchartmakerots"), new XElement("diagram", new XAttribute("id", "akis1"), new XAttribute("name", "Sayfa-1"), model)));
        WriteXml(doc, s);
    }

    class Cell {
        public string Id, Value, Style, Parent, Source, Target;
        public bool Vertex, Edge;
        public XElement Geom, Wrap;
        public string Attr(string name) { var a = Wrap == null ? null : Wrap.Attribute(name); return a == null ? null : a.Value; }
    }
    static Dictionary<string, string> ParseStyle(string style) {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in (style ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) {
            int i = part.IndexOf('=');
            string key = (i < 0 ? part : part.Substring(0, i)).Trim(), val = i < 0 ? "" : part.Substring(i + 1).Trim();
            if (key.Length > 0) d[key] = val;
        }
        return d;
    }
    static float Num(XElement e, string name) {
        var a = e == null ? null : e.Attribute(name); float v;
        return a != null && float.TryParse(a.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v) ? v : 0;
    }
    static string PlainText(string v, bool html) {
        if (v == null) return "";
        if (html) {
            v = Regex.Replace(v, @"<\s*(br|/p|/div|/li|/h\d)\s*/?>", "\n", RegexOptions.IgnoreCase);
            v = Regex.Replace(v, "<[^>]+>", "");
            v = WebUtility.HtmlDecode(v);
        }
        v = v.Replace("\r", ""); return html ? v.Trim('\n', ' ') : v; // html=0 (as this app writes) keeps the label exactly; HTML markup leaves stray breaks and spaces at the ends
    }
    static Shape GuessKind(Dictionary<string, string> st, float w, float h) {
        string shape; st.TryGetValue("shape", out shape); shape = (shape ?? "").ToLowerInvariant();
        if (st.ContainsKey("rhombus") || shape == "rhombus" || shape.Contains("decision")) return Shape.Decision;
        if (shape.Contains("parallelogram") || shape == "data") return Shape.Data;
        if (shape.Contains("manualinput")) return Shape.ManualInput;
        if (shape.Contains("display")) return Shape.Display;
        if (shape.Contains("document")) return Shape.Document;
        if (shape.Contains("cylinder") || shape.Contains("datastore")) return Shape.Database;
        if (shape.Contains("hexagon") || shape.Contains("preparation")) return Shape.Preparation;
        if (shape.Contains("delay")) return Shape.Delay;
        if (shape.Contains("offpage")) return Shape.OffPage;
        if (shape.Contains("trapezoid") || shape.Contains("manualoperation")) return Shape.ManualWork;
        if (shape == "note" || st.ContainsKey("text")) return Shape.Note;
        if (shape == "process" || shape.Contains("predefined")) return Shape.Subprocess;
        if (st.ContainsKey("ellipse") || shape == "ellipse" || shape.Contains("terminator") || shape == "start") return w > h * 1.3f ? Shape.Terminal : Shape.Connector;
        string rounded, arc; st.TryGetValue("rounded", out rounded); st.TryGetValue("arcSize", out arc);
        if (rounded == "1" && arc != null && arc.Trim() == "50") return Shape.Terminal;
        return Shape.Process;
    }
    static int ColorArgb(Dictionary<string, string> st, string key) {
        string v; if (!st.TryGetValue(key, out v)) return -1;
        var m = Regex.Match(v ?? "", @"^#([0-9a-fA-F]{6})$");
        return m.Success ? (int)(0xFF000000u | Convert.ToUInt32(m.Groups[1].Value, 16)) : -1;
    }

    static XElement DecodeDiagram(string text) {
        try {
            byte[] raw = Convert.FromBase64String(text.Trim());
            using (var input = new MemoryStream(raw))
            using (var inflate = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream()) {
                var buffer = new byte[16384]; int read;
                while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0) {
                    output.Write(buffer, 0, read);
                    if (output.Length > 64L * 1024 * 1024) throw Bad("Sıkıştırılmış çizim çok büyük.");
                }
                string xml = Uri.UnescapeDataString(Encoding.UTF8.GetString(output.ToArray()));
                using (var r = XmlReader.Create(new StringReader(xml), SafeXml)) return XDocument.Load(r).Root;
            }
        } catch (FormatException) { throw Bad("draw.io çizimi okunamadı (sıkıştırılmış veri bozuk)."); }
        catch (InvalidDataException) { throw; }
        catch (XmlException) { throw Bad("draw.io çizimi okunamadı (sıkıştırılmış veri bozuk)."); }
    }

    public static Chart ReadDrawio(Stream s) {
        var doc = LoadXml(s, "draw.io");
        XElement model = doc.Descendants("mxGraphModel").FirstOrDefault();
        if (model == null) {
            var d = doc.Descendants("diagram").FirstOrDefault();
            if (d != null && !string.IsNullOrWhiteSpace(d.Value)) model = DecodeDiagram(d.Value);
            if (model != null && model.Name.LocalName != "mxGraphModel") model = model.Descendants("mxGraphModel").FirstOrDefault();
        }
        var rootEl = model == null ? null : model.Element("root");
        if (rootEl == null) throw Bad("Bu dosyada draw.io çizimi bulunamadı.");

        var cells = new List<Cell>();
        foreach (var e in rootEl.Elements()) {
            XElement wrap = null, cell = e;
            string n = e.Name.LocalName;
            if (n == "object" || n == "UserObject") { wrap = e; cell = e.Element("mxCell"); if (cell == null) continue; }
            else if (n != "mxCell") continue;
            var c = new Cell { Wrap = wrap, Geom = cell.Element("mxGeometry") };
            c.Id = (wrap != null ? (string)wrap.Attribute("id") : null) ?? (string)cell.Attribute("id");
            c.Value = (wrap != null ? (string)wrap.Attribute("label") : null) ?? (string)cell.Attribute("value") ?? "";
            c.Style = (string)cell.Attribute("style") ?? "";
            c.Parent = (string)cell.Attribute("parent"); c.Source = (string)cell.Attribute("source"); c.Target = (string)cell.Attribute("target");
            c.Vertex = (string)cell.Attribute("vertex") == "1"; c.Edge = (string)cell.Attribute("edge") == "1";
            if (!string.IsNullOrEmpty(c.Id)) cells.Add(c);
        }
        var byId = new Dictionary<string, Cell>();
        foreach (var c in cells) if (!byId.ContainsKey(c.Id)) byId[c.Id] = c;

        var chart = new Chart();
        var made = new Dictionary<string, Box>();
        foreach (var c in cells) {
            if (!c.Vertex || c.Geom == null) continue;
            var st = ParseStyle(c.Style);
            Cell parentCell; if (c.Parent != null && byId.TryGetValue(c.Parent, out parentCell) && parentCell.Edge && c.Style.IndexOf("edgeLabel", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            float w = Num(c.Geom, "width"), h = Num(c.Geom, "height"), x = Num(c.Geom, "x"), y = Num(c.Geom, "y");
            string pid = c.Parent; int guard = 0;
            while (pid != null && guard++ < 20 && byId.TryGetValue(pid, out parentCell) && parentCell.Vertex && parentCell.Geom != null) { x += Num(parentCell.Geom, "x"); y += Num(parentCell.Geom, "y"); pid = parentCell.Parent; }
            Shape kind; string kindName = c.Attr("akisKind");
            if (kindName == null || !Enum.TryParse(kindName, true, out kind) || !Enum.IsDefined(typeof(Shape), kind)) kind = GuessKind(st, w, h);
            if (made.ContainsKey(c.Id)) continue;
            var b = new Box { Id = c.Id, Kind = kind };
            b.W = w > 0 ? Math.Min(w, 4000) : 0; b.H = h > 0 ? Math.Min(h, 4000) : 0;
            b.X = x + w / 2; b.Y = y + h / 2;
            string html; st.TryGetValue("html", out html);
            b.Label = PlainText(c.Value, html == "1");
            b.Rule = c.Attr("akisRule") ?? ""; b.ActionId = c.Attr("akisAction") ?? ""; b.Settings = c.Attr("akisSettings") ?? "";
            b.DataOutput = c.Attr("akisOutput") == "1"; b.Breakpoint = c.Attr("akisBreakpoint") == "1"; b.Picture = c.Attr("akisPicture") ?? ""; b.Custom = c.Attr("akisCustom") ?? "";
            decimal delay; if (c.Attr("akisDelay") != null && decimal.TryParse(c.Attr("akisDelay"), NumberStyles.Number, CultureInfo.InvariantCulture, out delay) && delay >= 0 && delay <= 86400) b.DelaySeconds = delay;
            int fill = ColorArgb(st, "fillColor"), stroke = ColorArgb(st, "strokeColor");
            if (fill != -1 && fill != Style.Fill[(int)kind].ToArgb()) b.Fill = fill;
            string fillText; if (st.TryGetValue("fillColor", out fillText) && string.Equals((fillText ?? "").Trim(), "#FFFFFF", StringComparison.OrdinalIgnoreCase)) { b.Fill = -1; b.WhiteFill = true; } // white is ARGB -1, the same as "no colour", so it needs the flag
            if (stroke != -1 && stroke != Style.Line[(int)kind].ToArgb()) b.Stroke = stroke;
            string fs; float size; if (st.TryGetValue("fontSize", out fs) && float.TryParse(fs, NumberStyles.Float, CultureInfo.InvariantCulture, out size) && size > 0 && size <= 96) b.FontSize = size;
            made[c.Id] = b; chart.Boxes.Add(b);
        }
        if (chart.Boxes.Count == 0) throw Bad("draw.io çiziminde şekil bulunamadı.");

        var edgeLabels = new Dictionary<string, string>();
        foreach (var c in cells)
            if (c.Vertex && c.Parent != null && byId.ContainsKey(c.Parent) && byId[c.Parent].Edge && c.Style.IndexOf("edgeLabel", StringComparison.OrdinalIgnoreCase) >= 0) {
                string html; ParseStyle(c.Style).TryGetValue("html", out html);
                if (!edgeLabels.ContainsKey(c.Parent)) edgeLabels[c.Parent] = PlainText(c.Value, html == "1");
            }
        foreach (var c in cells) {
            if (!c.Edge || c.Source == null || c.Target == null || c.Source == c.Target || !made.ContainsKey(c.Source) || !made.ContainsKey(c.Target)) continue;
            var st = ParseStyle(c.Style);
            string html; st.TryGetValue("html", out html);
            string label = PlainText(c.Value, html == "1");
            string fromChild; if (label.Length == 0 && edgeLabels.TryGetValue(c.Id, out fromChild)) label = fromChild;
            if (Engine.IsBranch(made[c.Source].Kind)) label = BranchLabel(label); // yes/no, true/false, y/n -> Evet/Hayır, as for JSON
            string es; st.TryGetValue("edgeStyle", out es);
            var edge = new Edge { From = c.Source, To = c.Target, Label = label, Ortho = es != null && es.IndexOf("orthogonal", StringComparison.OrdinalIgnoreCase) >= 0 };
            string dash; if (st.TryGetValue("dashed", out dash) && dash == "1") edge.Dashed = true;
            edge.Stroke = ColorArgb(st, "strokeColor");
            string sw; float width; if (st.TryGetValue("strokeWidth", out sw) && float.TryParse(sw, NumberStyles.Float, CultureInfo.InvariantCulture, out width) && width > 0 && width <= 20) edge.Width = width;
            chart.Edges.Add(edge);
        }
        return chart;
    }

    // ------------------------------------------------------------ Flowgorithm
    static readonly Regex Assign = new Regex(@"^\s*(?<name>[\p{L}_][\p{L}\p{Nd}_]*(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])?)\s*(?<op><<=|>>=|&=|\|=|\^=|\+=|-=|\*=|/=|%=|=)\s*(?<expr>.+?)\s*$");
    static readonly Regex Incr = new Regex(@"^\s*(?:(?<pre>\+\+|--)\s*(?<first>[\p{L}_][\p{L}\p{Nd}_]*(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])?)|(?<second>[\p{L}_][\p{L}\p{Nd}_]*(?:\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\])?)\s*(?<post>\+\+|--))\s*$");

    // Reads an expression only far enough to know where each operator's operands begin and end, so that
    // a % b and a ^ b ^ c can be written the way the other side reads them. Text it cannot read is left as it is.
    sealed class ExprNode {
        public int Start, End; public string Kind, Op = "", Name = "";
        public readonly List<ExprNode> Kids = new List<ExprNode>();
    }
    sealed class ExprReader {
        // loosest first; * / % and ^ are what the rewrites need, the rest only has to keep them in their place
        static readonly string[][] Levels = {
            new[] { "||" }, new[] { "&&" }, new[] { "==", "!=", "<>", "<=", ">=", "<", ">", "=" }, new[] { "&" }, new[] { "+", "-" }, new[] { "*", "/", "%" } };
        readonly string s; readonly bool leftPower; int p;
        int depth; // brackets inside brackets: a file with thousands of them is left as written instead of running out of stack
        ExprReader(string text, bool leftPower) { s = text; this.leftPower = leftPower; }
        // leftPower: a ^ b ^ c is (a ^ b) ^ c, as Flowgorithm reads it; otherwise a ^ (b ^ c), as the runner does
        public static ExprNode Read(string text, bool leftPower) {
            if ((text ?? "").Length > 20000) return null; // an expression up to 2.000 characters, as written out (floor(x) is longer in the file)
            var r = new ExprReader(text ?? "", leftPower);
            try { var n = r.Binary(0); r.Space(); return r.p == r.s.Length ? n : null; }
            catch (FormatException) { return null; }
        }
        void Space() { while (p < s.Length && char.IsWhiteSpace(s[p])) p++; }
        bool At(string t) { return string.CompareOrdinal(s, p, t, 0, t.Length) == 0; }
        string Operator(string[] ops) {
            Space();
            if (At("<<") || At(">>")) throw new FormatException(); // shifts: not read here
            foreach (var op in ops) {
                if (!At(op)) continue;
                if (op == "&" && At("&&")) return null; // && belongs to the looser level
                return op;
            }
            return null;
        }
        ExprNode Pair(string op, ExprNode a, ExprNode b) {
            var n = new ExprNode { Kind = "bin", Op = op, Start = a.Start, End = b.End }; n.Kids.Add(a); n.Kids.Add(b); return n;
        }
        ExprNode Binary(int level) {
            if (++depth > 64) throw new FormatException();
            try { return Level(level); } finally { depth--; }
        }
        ExprNode Level(int level) {
            if (level == Levels.Length) return Power();
            if (level == 2) { // the runner's ! takes the whole comparison after it: !x == 3 is !(x == 3)
                Space();
                if (p < s.Length && s[p] == '!' && !At("!=")) {
                    int st = p; p++; var k = Level(level);
                    var not = new ExprNode { Kind = "unary", Op = "!", Start = st, End = k.End }; not.Kids.Add(k); return not;
                }
            }
            var left = Level(level + 1);
            for (;;) {
                string op = Operator(Levels[level]); if (op == null) return left;
                p += op.Length; left = Pair(op, left, Level(level + 1));
            }
        }
        // a sign binds closer than ^ on both sides: -2 ^ 2 is 4 in the runner and in Flowgorithm
        ExprNode Power() {
            var left = Signed();
            if (leftPower) { while (Operator(new[] { "^" }) != null) { p++; left = Pair("^", left, Signed()); } return left; }
            if (Operator(new[] { "^" }) != null) { p++; return Pair("^", left, Power()); }
            return left;
        }
        ExprNode Signed() {
            Space(); int st = p;
            if (p < s.Length && (s[p] == '-' || s[p] == '+')) {
                string op = s[p].ToString(); p++; var k = Signed();
                var n = new ExprNode { Kind = "unary", Op = op, Start = st, End = k.End }; n.Kids.Add(k); return n;
            }
            return Primary();
        }
        void Expect(char c) { Space(); if (p >= s.Length || s[p] != c) throw new FormatException(); p++; }
        ExprNode Primary() {
            Space(); if (p >= s.Length) throw new FormatException();
            int st = p; char c = s[p];
            if (c == '(') { p++; var inner = Binary(0); Expect(')'); var g = new ExprNode { Kind = "group", Start = st, End = p }; g.Kids.Add(inner); return g; }
            if (c == '"' || c == '\'') { int e = s.IndexOf(c, p + 1); if (e < 0) throw new FormatException(); p = e + 1; return new ExprNode { Kind = "str", Start = st, End = p }; }
            if (char.IsDigit(c) || (c == '.' && p + 1 < s.Length && char.IsDigit(s[p + 1]))) {
                while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.')) p++;
                return new ExprNode { Kind = "num", Start = st, End = p, Name = s.Substring(st, p - st) };
            }
            if (!char.IsLetter(c) && c != '_') throw new FormatException();
            while (p < s.Length && (char.IsLetterOrDigit(s[p]) || s[p] == '_')) p++;
            var n = new ExprNode { Kind = "id", Start = st, End = p, Name = s.Substring(st, p - st) };
            int save = p; Space();
            if (p < s.Length && s[p] == '(') {
                p++; n.Kind = "call"; Space();
                if (p < s.Length && s[p] == ')') p++;
                else for (;;) { n.Kids.Add(Binary(0)); Space(); if (p < s.Length && s[p] == ',') { p++; continue; } Expect(')'); break; }
                n.End = p; return n;
            }
            if (p < s.Length && s[p] == '[') { p++; n.Kind = "elem"; n.Kids.Add(Binary(0)); Expect(']'); n.End = p; return n; }
            p = save; return n;
        }
    }
    // The text of node n with every child written again by change (bottom up); change returns null to keep a node as it reads.
    static string Rewrite(string s, ExprNode n, Func<ExprNode, List<string>, string> change) {
        var kids = n.Kids.Select(k => Rewrite(s, k, change)).ToList();
        string mine = change(n, kids);
        if (mine != null) return mine;
        var sb = new StringBuilder(); int at = n.Start;
        for (int i = 0; i < n.Kids.Count; i++) { sb.Append(s, at, n.Kids[i].Start - at).Append(kids[i]); at = n.Kids[i].End; }
        return sb.Append(s, at, n.End - at).ToString();
    }
    static string Rewrite(string s, bool leftPower, Func<ExprNode, List<string>, string> change) {
        var root = ExprReader.Read(s, leftPower);
        return root == null ? s : s.Substring(0, root.Start) + Rewrite(s, root, change) + s.Substring(root.End);
    }
    static string Between(string s, ExprNode a, ExprNode b) { return s.Substring(a.End, b.Start - a.End); }
    static bool IsPower(ExprNode n) { return n.Kind == "bin" && n.Op == "^"; }
    // Never below zero: a number as written, or a call that cannot give a negative result
    static bool NotNegative(ExprNode n) {
        if (n.Kind == "group") return NotNegative(n.Kids[0]);
        if (n.Kind == "num") return true;
        return n.Kind == "call" && new[] { "Abs", "Len", "Size", "Random" }.Any(f => string.Equals(f, n.Name, StringComparison.OrdinalIgnoreCase));
    }
    static bool HasRandom(ExprNode n) { return (n.Kind == "call" && string.Equals(n.Name, "Random", StringComparison.OrdinalIgnoreCase)) || n.Kids.Any(HasRandom); }
    // Flowgorithm stops on a % b when a or b is below zero, and reads a ^ b ^ c as (a ^ b) ^ c. The runner gives a % b the
    // sign of a (-7 % 3 is -1) and reads a ^ (b ^ c): written as Sgn(a) * (Abs(a) % Abs(b)) and a ^ (b ^ c), both agree.
    static string FlowOperators(string s) {
        return Rewrite(s, false, (n, k) => {
            if (n.Kind != "bin") return null;
            string mid = Between(s, n.Kids[0], n.Kids[1]);
            if (n.Op == "^" && IsPower(n.Kids[1])) return k[0] + mid + "(" + k[1] + ")";
            if (n.Op != "%") return null;
            bool left = NotNegative(n.Kids[0]), right = NotNegative(n.Kids[1]);
            if (left && right) return null;
            string divisor = right ? k[1] : "Abs(" + k[1] + ")";
            if (left) return k[0] + mid + divisor;
            if (HasRandom(n.Kids[0])) return null; // written twice it would draw twice: left as written
            return "(Sgn(" + k[0] + ") * (Abs(" + k[0] + ")" + mid + divisor + "))";
        });
    }
    // Flowgorithm -> runner: (a ^ b) ^ c spelled out, or the runner would read a ^ (b ^ c)
    static string RunnerPowers(string s) {
        return Rewrite(s, true, (n, k) => IsPower(n) && IsPower(n.Kids[0]) ? "(" + k[0] + ")" + Between(s, n.Kids[0], n.Kids[1]) + k[1] : null);
    }

    // Flowgorithm -> runner: the runner compares two conditions, (a > 1) != (b > 2), but takes a Boolean variable beside one
    // for a number, so f != (b > 2) is written (f != 0) != (b > 2).
    static string RunnerTruth(string s) {
        return Rewrite(s, true, (n, k) => {
            if (n.Kind != "bin" || (n.Op != "!=" && n.Op != "<>" && n.Op != "==")) return null;
            ExprNode a = Bare(n.Kids[0]), b = Bare(n.Kids[1]);
            if (!IsCondition(a, false) && !IsCondition(b, false)) return null;
            if (IsCondition(a, true) && IsCondition(b, true)) return null;
            string x = TruthSide(a, k[0]), y = TruthSide(b, k[1]);
            return x == null || y == null ? null : x + Between(s, n.Kids[0], n.Kids[1]) + y;
        });
    }
    static ExprNode Bare(ExprNode n) { while (n.Kind == "group") n = n.Kids[0]; return n; }
    static bool IsCondition(ExprNode n, bool literal) {
        if (n.Kind == "unary") return n.Op == "!";
        if (n.Kind == "bin") return new[] { "==", "!=", "<>", "<", ">", "<=", ">=", "=", "&&", "||" }.Contains(n.Op);
        return literal && n.Kind == "id" && Regex.IsMatch(n.Name, "^(?:true|false|doğru|yanlış)$", RegexOptions.IgnoreCase);
    }
    // one side of that comparison as a condition the runner reads; null when it is not one
    static string TruthSide(ExprNode m, string text) {
        if (IsCondition(m, true)) return text;
        if (m.Kind == "id" || m.Kind == "elem") return "(" + text.Trim() + " != 0)"; // a Boolean variable: Flowgorithm compares no other kind with a condition
        return null;
    }
    // Text joins as the runner reads them (Engine.TextExpression): parts split at a top-level & (or at + when there is no &);
    // one part that is text makes the whole a text. Flowgorithm joins text only with &, and has no 'single quotes'.
    [ThreadStatic] static Func<string, bool> TextName; // a String variable or text array element of the file being written (FprgDocument)
    static readonly Regex TextCallRx = new Regex(@"^(?:tostring|char|tochar|tofixed)\s*\(", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static int Closing(string s, int open) {
        int d = 0; char q = '\0';
        for (int i = open; i < s.Length; i++) { char c = s[i]; if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; continue; } if (q != '\0') continue; if (c == '(' || c == '[') d++; else if ((c == ')' || c == ']') && --d == 0) return i; }
        return -1;
    }
    static bool IsTextPart(string p) {
        p = p.Trim(); if (p.Length == 0) return false;
        if (p.Length >= 2 && (p[0] == '"' || p[0] == '\'') && p.IndexOf(p[0], 1) == p.Length - 1) return true;
        if (TextCallRx.IsMatch(p)) { int open = p.IndexOf('('); return Closing(p, open) == p.Length - 1; }
        return TextName != null && TextName(p);
    }
    static List<string> TextParts(string s) {
        var parts = new List<string>(); var cur = new StringBuilder(); char q = '\0'; int lv = 0;
        bool amp = Regex.IsMatch(Regex.Replace(s, "\"[^\"]*\"|'[^']*'", ""), "&");
        foreach (char c in s) {
            if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; cur.Append(c); continue; }
            if (q == '\0') { if (c == '(' || c == '[') lv++; else if (c == ')' || c == ']') lv--;
                if (lv == 0 && (c == '&' || (c == '+' && !amp))) { parts.Add(cur.ToString().Trim()); cur.Clear(); continue; } }
            cur.Append(c);
        }
        parts.Add(cur.ToString().Trim()); return parts;
    }
    static bool IsTextExpr(string e) { var parts = TextParts(e ?? ""); return !parts.Any(p => p.Length == 0) && parts.Any(IsTextPart); }
    static bool SimplePart(string p) {
        if (Regex.IsMatch(p, @"^(?:""[^""]*""|[\p{L}_][\p{L}\p{Nd}_]*|\d+(?:\.\d+)?)$")) return true;
        var m = Regex.Match(p, @"^[\p{L}_][\p{L}\p{Nd}_]*\s*[\(\[]"); return m.Success && Closing(p, m.Length - 1) == p.Length - 1; // a call or an element
    }
    // 'abc' -> "abc"; a " inside becomes ToChar(34), as FlowString writes it
    static string SingleQuotes(string s) {
        if (s.IndexOf('\'') < 0) return s;
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++) {
            char c = s[i];
            if (c == '"' || c == '\'') {
                int j = s.IndexOf(c, i + 1); if (j < 0) { sb.Append(s.Substring(i)); break; }
                if (c == '"') sb.Append(s, i, j - i + 1);
                else { string f = FlowString(s.Substring(i + 1, j - i - 1)); sb.Append(f.Contains(" & ") ? "(" + f + ")" : f); }
                i = j; continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
    // a + "d" -> a & "d" in every comparison side: a + "d" == "abcd" -> a & "d" == "abcd"
    static string Concat(string s) {
        var segs = new List<string>(); var ops = new List<string>(); var cur = new StringBuilder(); char q = '\0'; int lv = 0;
        for (int i = 0; i < s.Length; i++) {
            char c = s[i];
            if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; cur.Append(c); continue; }
            if (q == '\0') {
                if (c == '(' || c == '[') lv++; else if (c == ')' || c == ']') lv--;
                if (lv == 0) {
                    string op = null; foreach (var o in new[] { "&&", "||", "==", "!=", "<=", ">=", "<>", "<", ">" }) if (string.CompareOrdinal(s, i, o, 0, o.Length) == 0) { op = o; break; }
                    if (op != null) { segs.Add(cur.ToString()); cur.Clear(); ops.Add(op); i += op.Length - 1; continue; }
                }
            }
            cur.Append(c);
        }
        segs.Add(cur.ToString());
        var sb = new StringBuilder();
        for (int k = 0; k < segs.Count; k++) { if (k > 0) sb.Append(ops[k - 1]); sb.Append(ConcatPart(segs[k])); }
        return sb.ToString();
    }
    // every call in an arithmetic expression gets its arguments' joins written with &
    static string ConcatCalls(string s) {
        var sb = new StringBuilder(); char q = '\0';
        for (int i = 0; i < s.Length; i++) {
            char c = s[i];
            if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; sb.Append(c); continue; }
            if (q == '\0' && (char.IsLetter(c) || c == '_') && (i == 0 || !(char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_'))) {
                var m = Regex.Match(s.Substring(i), @"^[\p{L}_][\p{L}\p{Nd}_]*\s*\(");
                if (m.Success) { int close = Closing(s, i + m.Length - 1); if (close > 0) { sb.Append(ConcatPart(s.Substring(i, close - i + 1))); i = close; continue; } }
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
    static string ConcatPart(string seg) {
        string lead = Regex.Match(seg, @"^[\s!]*").Value; string rest = seg.Substring(lead.Length);
        string trail = Regex.Match(rest, @"\s*$").Value; string core = rest.Substring(0, rest.Length - trail.Length);
        if (core.Length >= 2 && core[0] == '(' && Closing(core, 0) == core.Length - 1) return lead + "(" + Concat(core.Substring(1, core.Length - 2)) + ")" + trail;
        var parts = TextParts(core);
        if (parts.Count < 2) {
            // len(s + "x"): a join inside a call's arguments is a Flowgorithm & too
            var call = Regex.Match(core, @"^[\p{L}_][\p{L}\p{Nd}_]*\s*\(");
            if (!call.Success || Closing(core, call.Length - 1) != core.Length - 1) return lead + ConcatCalls(core) + trail; // len("42" + s) - 1
            var args = new List<string>(); var a = new StringBuilder(); char q = '\0'; int lv = 0; string inner = core.Substring(call.Length, core.Length - call.Length - 1);
            foreach (char c in inner) {
                if ((c == '"' || c == '\'') && (q == '\0' || q == c)) q = q == '\0' ? c : '\0';
                else if (q == '\0') { if (c == '(' || c == '[') lv++; else if (c == ')' || c == ']') lv--; else if (c == ',' && lv == 0) { args.Add(a.ToString()); a.Clear(); continue; } }
                a.Append(c);
            }
            args.Add(a.ToString());
            return lead + call.Value + string.Join(",", args.Select(Concat)) + ")" + trail;
        }
        if (parts.Any(p => p.Length == 0) || !parts.Any(IsTextPart)) return seg;
        return lead + string.Join(" & ", parts.Select(p => SimplePart(p) ? ConcatPart(p) : "(" + Concat(p) + ")")) + trail;
    }
    // our rule dialect -> Flowgorithm expression; truthAsNumber is false for a condition, which keeps True and False
    static string ToFlowExpr(string s, bool truthAsNumber = true) {
        // the runner takes an expression of any length; Flowgorithm's spelling of one is worked out up to this size
        if ((s ?? "").Length > 2000) throw new InvalidDataException("Flowgorithm'e aktarılamadı: bir ifade 2.000 karakterden uzun. Onu birkaç işleme böl (ör. t = ...; sonuc = t * 2).");
        { // 3,5 -> 3.5, but not the comma between function arguments: ToFixed(x/6.96,2)
            var sb0 = new StringBuilder(); int lv = 0; char qt = '\0'; string src = s ?? "";
            for (int i = 0; i < src.Length; i++) { char ch = src[i];
                if ((ch == '"' || ch == '\'') && (qt == '\0' || qt == ch)) qt = qt == '\0' ? ch : '\0';
                else if (qt == '\0') { if (ch == '(' || ch == '[') lv++; else if (ch == ')' || ch == ']') lv--;
                    else if (ch == ',' && lv == 0 && i > 0 && i + 1 < src.Length && char.IsDigit(src[i - 1]) && char.IsDigit(src[i + 1])) { sb0.Append('.'); continue; } }
                sb0.Append(ch); }
            s = sb0.ToString(); }
        s = Concat(SingleQuotes(s)); // 'a' + "b" -> "a" & "b"
        // in a calculation the runner counts true as 1 and false as 0; Flowgorithm has no doğru/yanlış and no True in sums
        // Flowgorithm reads a whole number of 16 digits or more as a 64-bit Integer (one of 20 digits overflows); with .0 it is a
        // Real with 15 digits, as the runner keeps every number (Arithmetic.R)
        s = OutsideQuotes(s, p => Regex.Replace(p, @"(?<![\p{L}\p{Nd}_.])(\d{16,})(?![\p{L}\p{Nd}_.])", "$1.0"));
        if (truthAsNumber) s = OutsideQuotes(s, p => Regex.Replace(Regex.Replace(p, @"\b(?:doğru|true)\b", "1", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), @"\b(?:yanl[ıiIİ]ş|false)\b", "0", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        return FlowOperators(RewriteCalls(s.Trim()));
    }
    // Functions Flowgorithm does not have are written with the ones it has, so the file gives the same result there.
    static string RewriteCalls(string s) {
        var sb = new StringBuilder(); char q = '\0'; int i = 0;
        while (i < s.Length) {
            char ch = s[i];
            if ((ch == '"' || ch == '\'') && (q == '\0' || q == ch)) { q = q == '\0' ? ch : '\0'; sb.Append(ch); i++; continue; }
            if (q != '\0' || !(char.IsLetter(ch) || ch == '_') || (i > 0 && (char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_'))) { sb.Append(ch); i++; continue; }
            int j = i; while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
            string id = s.Substring(i, j - i); int k = j; while (k < s.Length && s[k] == ' ') k++;
            if (k >= s.Length || s[k] != '(') { sb.Append(id); i = j; continue; }
            int d = 0, m = k; char q2 = '\0';
            for (; m < s.Length; m++) { char c2 = s[m]; if ((c2 == '"' || c2 == '\'') && (q2 == '\0' || q2 == c2)) q2 = q2 == '\0' ? c2 : '\0'; if (q2 != '\0') continue; if (c2 == '(') d++; else if (c2 == ')' && --d == 0) break; }
            if (m >= s.Length) { sb.Append(s.Substring(i)); break; }
            var args = TopArgs(s.Substring(k + 1, m - k - 1)).Select(RewriteCalls).ToList();
            sb.Append(MapCall(id, args) ?? id + "(" + string.Join(", ", args) + ")");
            i = m + 1;
        }
        return sb.ToString();
    }
    static List<string> TopArgs(string a) {
        var list = new List<string>(); int d = 0; char q = '\0'; var cur = new StringBuilder();
        foreach (char ch in a) {
            if ((ch == '"' || ch == '\'') && (q == '\0' || q == ch)) q = q == '\0' ? ch : '\0';
            if (q == '\0') { if (ch == '(' || ch == '[') d++; else if (ch == ')' || ch == ']') d--; else if (ch == ',' && d == 0) { list.Add(cur.ToString().Trim()); cur.Clear(); continue; } }
            cur.Append(ch);
        }
        if (cur.ToString().Trim().Length > 0 || list.Count > 0) list.Add(cur.ToString().Trim());
        return list;
    }
    // floor, ceiling and int without Int, which Flowgorithm keeps in 32 bits (Int(3000000000) is -2147483648 there):
    // Abs(x) % 1 is the fraction, exact for a number of any size. a is a bracketed group.
    static string FlowTrunc(string a) { return "(Sgn" + a + " * (Abs" + a + " - Abs" + a + " % 1))"; }
    static string FlowFloor(string a) { return "(Sgn" + a + " * (Abs" + a + " - Abs" + a + " % 1) - (1 - Sgn" + a + ") / 2 * Sgn(Abs" + a + " % 1))"; }
    // how earlier versions wrote floor: still read back
    static string FlowFloorInt(string x) { return "(Int(" + x + ") + Int(Sgn(" + x + " - Int(" + x + ")) - 0.5))"; }
    static readonly Dictionary<string, string> FlowNames = new[] { "Abs", "Arcsin", "Arccos", "Arctan", "Cos", "Int", "Ln", "Log", "Log10", "Sgn", "Sin", "Sqrt", "Tan", "Len", "Char", "ToChar", "ToCode", "ToFixed", "ToInteger", "ToReal", "ToString", "Random", "Size" }
        .ToDictionary(n => n, StringComparer.OrdinalIgnoreCase);
    static string MapCall(string id, List<string> args) {
        string a = args.Count > 0 ? "(" + args[0] + ")" : "";
        switch (id.ToLowerInvariant()) {
            case "sign": if (args.Count == 1) return "Sgn" + a; break;
            case "karekok": if (args.Count == 1) return "Sqrt" + a; break;
            case "asin": if (args.Count == 1) return "Arcsin" + a; break;
            case "acos": if (args.Count == 1) return "Arccos" + a; break;
            case "atan": if (args.Count == 1) return "Arctan" + a; break;
            case "toint": case "int": if (args.Count == 1) return FlowTrunc(a); break;
            case "length": if (args.Count == 1) return "Len(" + args[0] + ")"; break;
            case "floor": if (args.Count == 1) return FlowFloor(a); break;
            case "ceiling": case "ceil": if (args.Count == 1) return "(-" + FlowFloor("(-" + a + ")") + ")"; break;
            case "exp": if (args.Count == 1) return "(2.718281828459045 ^ " + a + ")"; break;
            case "round": // away from zero, as the runner rounds
                // ToFixed rounds the 15 digits half away from zero, as the runner does (1.005 to 1.01); it wants 1 to 20 places,
                // so 0 places is one place of x / 10
                int places;
                if (args.Count == 2 && int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out places) && places >= 1 && places <= 20) return "(ToReal(ToFixed(" + a + " * 1.0, " + places + ")))"; // * 1.0: ToFixed wants a Real, and 1 or Sgn(x) is an Integer
                if (args.Count == 1 || (args.Count == 2 && args[1] == "0")) return "(ToReal(ToFixed(" + a + " / 10, 1)) * 10)";
                if (args.Count == 2) return "(ToReal(ToFixed(" + a + " / 10, Int((" + args[1] + ") + 1))) * 10)"; // ToFixed wants an Integer, and only Int gives one there (1 + 1 is a Real)
                break;
            case "tofixed": // Flowgorithm wants a Real (not 1 or Sgn(x)) and an Integer from 1 to 20 (Int(d): d + 1 is a Real there)
                if (args.Count != 2) break;
                if (args[1] == "0") return "ToString(ToReal(ToFixed(" + a + " / 10, 1)) * 10)";
                return "ToFixed(" + a + " * 1.0, " + (int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out places) ? args[1] : "Int(" + args[1] + ")") + ")";
            // Abs first: Flowgorithm stops on % with a number below zero, and |x| % 2 is |x % 2| for every x
            case "tekmi": if (args.Count == 1) return "(Abs" + a + " % 2 == 1)";  break;
            case "ciftmi": if (args.Count == 1) return "(Abs" + a + " % 2 == 0)"; break;
        }
        string flow; // Flowgorithm's own spelling of the functions both have
        if (FlowNames.TryGetValue(id, out flow)) return flow + "(" + string.Join(", ", args) + ")";
        return null;
    }
    // Applies f to the text outside quoted strings only, so "a=b" or "true" inside quotes is never changed.
    static string OutsideQuotes(string s, Func<string, string> f) {
        var parts = Regex.Split(s ?? "", "(\"[^\"]*\"|'[^']*')");
        for (int i = 0; i < parts.Length; i += 2) parts[i] = f(parts[i]);
        return string.Concat(parts);
    }
    // The runner reads a ^ between two conditions as "one or the other but not both" (Arithmetic.Condition); Flowgorithm's ^ is
    // always a power, so that ^ is written (a) != (b). Split the way the runner splits: || first, then &&, then ^, then !.
    static string FlowXor(string t, int depth = 0) {
        string s = t.Trim();
        if (s.Length == 0 || depth > 64) return t;
        int lead = t.Length - t.TrimStart().Length;
        string pre = t.Substring(0, lead), post = t.Substring(lead + s.Length);
        string inner = Arithmetic.Unwrap(s);
        if (inner != s) return pre + "(" + FlowXor(inner, depth + 1) + ")" + post;
        foreach (var op in new[] { "||", "&&", "^" }) {
            int n = Arithmetic.FindOperator(s, op); if (n < 0) continue;
            string a = s.Substring(0, n), b = s.Substring(n + op.Length);
            if (op == "^") {
                if (!(Arithmetic.IsLogical(a) && Arithmetic.IsLogical(b))) continue; // a power inside a number
                return pre + "(" + FlowXor(a, depth + 1).Trim() + ") != (" + FlowXor(b, depth + 1).Trim() + ")" + post;
            }
            return pre + FlowXor(a, depth + 1) + op + FlowXor(b, depth + 1) + post;
        }
        if (s.StartsWith("!") && !s.StartsWith("!=")) return pre + "!" + FlowXor(s.Substring(1), depth + 1) + post;
        return t;
    }
    static string ToFlowCond(string rule) {
        string s = FlowXor(Arithmetic.UpdatedParity((rule ?? "").Trim()));
        s = OutsideQuotes(s, p => {
            p = Regex.Replace(p, @"(?<![=!<>])=(?!=)", "==");
            p = p.Replace("<>", "!=");
            p = Regex.Replace(p, @"\bdoğru\b", "True", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); p = Regex.Replace(p, @"\byanl[ıiIİ]ş\b", "False", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); // Doğru, YANLIŞ: the runner reads any case
            p = Regex.Replace(p, @"\btrue\b", "True", RegexOptions.IgnoreCase); return Regex.Replace(p, @"\bfalse\b", "False", RegexOptions.IgnoreCase);
        });
        return ToFlowExpr(s, false);
    }
    // A Flowgorithm string: it cannot hold a double quote or a line break, so those become ToChar(34) and ToChar(10).
    static string FlowString(string s) {
        s = (s ?? "").Replace("\r", "");
        var parts = new List<string>(); var cur = new StringBuilder();
        foreach (char c in s) {
            if (c == '"' || c == '\n') { if (cur.Length > 0) { parts.Add("\"" + cur + "\""); cur.Clear(); } parts.Add(c == '"' ? "ToChar(34)" : "ToChar(10)"); }
            else cur.Append(c);
        }
        if (cur.Length > 0 || parts.Count == 0) parts.Add("\"" + cur + "\"");
        return string.Join(" & ", parts);
    }
    // isText: given for output shapes, whose "Sonuç = {x} * 2" the runner calculates (Engine.SplitCalculation);
    // null for messages, which the runner only fills in.
    // truth writes a {x > 3} piece as a condition: the runner shows it as true or false, and so does Flowgorithm
    static string FlowOutput(string text, Func<string, bool> isText, Func<string, string> truth = null) {
        text = text ?? ""; string head, calc = null, expr;
        if (isText != null && Engine.SplitCalculation(text, isText, out head, out expr)) { text = head; calc = expr; }
        var parts = new List<string>(); int pos = 0;
        text = Engine.HideEscapes(text); // \{ \- ... are plain characters, as the runner shows them
        Func<string, string> lit = t => FlowString(Engine.ShowEscapes(t));
        foreach (Match m in Regex.Matches(text, @"\{([^{}]+)\}")) {
            if (m.Index > pos) parts.Add(lit(text.Substring(pos, m.Index - pos)));
            string piece = m.Groups[1].Value.Trim(); // as Engine.Piece reads it: true and false are words there, not 1 and 0
            if (Regex.IsMatch(piece, "^(?:true|false)$", RegexOptions.IgnoreCase)) parts.Add(piece.Equals("true", StringComparison.OrdinalIgnoreCase) ? "True" : "False");
            else if (truth != null && Arithmetic.IsBoolean(piece)) { string t = truth(piece); parts.Add(Regex.IsMatch(t, @"^[\p{L}_][\p{L}\p{Nd}_]*$") ? t : "(" + t + ")"); } // in brackets: & binds closer than ==; a Boolean of Guard reads back as one
            else parts.Add(ToFlowExpr(m.Groups[1].Value));
            pos = m.Index + m.Length;
        }
        if (pos < text.Length) parts.Add(lit(text.Substring(pos)));
        if (calc != null) parts.Add("(" + ToFlowExpr(calc) + ")");
        return parts.Count == 0 ? "\"\"" : string.Join(" & ", parts);
    }

    class FlowWriter {
        readonly Chart chart;
        readonly Dictionary<string, List<Edge>> outs = new Dictionary<string, List<Edge>>();
        readonly Dictionary<string, Box> boxes = new Dictionary<string, Box>();
        readonly HashSet<Edge> back = new HashSet<Edge>();
        readonly Dictionary<string, List<Edge>> headers = new Dictionary<string, List<Edge>>();
        readonly HashSet<string> visited = new HashSet<string>(), handled = new HashSet<string>();
        public readonly List<string> VarOrder = new List<string>();
        public readonly Dictionary<string, string> VarType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public FlowWriter(Chart c) {
            chart = c;
            foreach (var b in c.Boxes) { boxes[b.Id] = b; outs[b.Id] = new List<Edge>(); }
            foreach (var e in c.Edges) if (outs.ContainsKey(e.From) && boxes.ContainsKey(e.To)) outs[e.From].Add(e);
            foreach (var b in c.Boxes) foreach (Match m in Regex.Matches((b.Rule ?? "") + " " + (b.Settings ?? "") + " " + (b.Label ?? ""), @"[\p{L}_][\p{L}\p{Nd}_]*")) used.Add(m.Value);
        }
        // Every name the chart uses: helper variables (fn1_i, ...) get a prefix none of them starts with.
        readonly HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string FreshPrefix(string stem) { for (int n = 1; ; n++) { string p = stem + n + "_"; if (!used.Any(u => u.StartsWith(p, StringComparison.OrdinalIgnoreCase))) { used.Add(p); return p; } } }
        // A placeholder the runner shows as text (or true/false), so it is never part of a calculation.
        bool IsTextPiece(string p) {
            p = p.Trim(); string t;
            if (Engine.IsQuoted(p)) return true; // "a" == "b" is a condition, not text
            if (Engine.IsTextCall(p)) return true;
            if (VarType.TryGetValue(p, out t) && (t == "String" || t == "Boolean")) return true;
            int br = p.IndexOf('['); if (br > 0) { string n = p.Substring(0, br).Trim(); return TextArray.Contains(n) || BoolArray.Contains(n); }
            return false;
        }
        public readonly Dictionary<string, int> ArrayDecl = new Dictionary<string, int>();
        // FixedArray: size known when writing (a[5] in Start, a list in a Function shape). InlineArray: declared where the chart
        // makes it (a[(n) - 1] = 0). Size() of any other array would give the 100 placeholder, so it is refused.
        public readonly HashSet<string> FixedArray = new HashSet<string>(), InlineArray = new HashSet<string>();
        static readonly Regex SizedDecl = new Regex(@"^\s*(?<name>[\p{L}_][\p{L}\p{Nd}_]*)\s*\[\s*\((?<size>.+)\)\s*-\s*1\s*\]\s*=\s*(?<value>0|""""|False)\s*$");
        public string ArrayType(string a) { return TextArray.Contains(a) ? "String" : IntArray.Contains(a) ? "Integer" : BoolArray.Contains(a) ? "Boolean" : "Real"; }
        public readonly HashSet<string> TextArray = new HashSet<string>();
        public bool IsTextName(string p) {
            p = p.Trim(); string t; int b = p.IndexOf('[');
            if (b > 0) return p.EndsWith("]") && TextArray.Contains(p.Substring(0, b).Trim());
            return Regex.IsMatch(p, @"^[\p{L}_][\p{L}\p{Nd}_]*$") && VarType.TryGetValue(p, out t) && t == "String";
        }
        public readonly HashSet<string> IntArray = new HashSet<string>(); public readonly HashSet<string> BoolArray = new HashSet<string>();
        void Declare(string name, string type) {
            int br = name.IndexOf('[');
            if (br >= 0) { name = name.Substring(0, br).Trim(); if (!ArrayDecl.ContainsKey(name)) ArrayDecl[name] = 100; return; }
            if (ArrayDecl.ContainsKey(name)) return;
            if (!VarType.ContainsKey(name)) { VarType[name] = type; VarOrder.Add(name); }
            else if (type == "String") VarType[name] = "String";
        }
        static Exception Unsupported(string text) { return new InvalidDataException("Flowgorithm'e aktarılamadı: " + text); }

        // Same entry as the runner, so a stray note or title does not block an export that runs fine.
        public Box FindStart() {
            if (chart.Boxes.Count(b => b.Kind == Shape.Start) > 1) throw Unsupported("şemada birden fazla Başlangıç var.");
            var entry = Engine.Entry(chart);
            if (entry != null) return entry;
            throw Unsupported("tek bir başlangıç şekli bulunamadı.");
        }

        public List<XElement> Run(Box start) {
            FindBackEdges(start);
            var list = new List<XElement>();
            Seq(start, new HashSet<string>(), list);
            return list;
        }

        void FindBackEdges(Box start) {
            var state = new Dictionary<string, int>();
            var stack = new Stack<KeyValuePair<Box, int>>();
            state[start.Id] = 1; stack.Push(new KeyValuePair<Box, int>(start, 0));
            while (stack.Count > 0) {
                var top = stack.Pop(); var list = outs[top.Key.Id];
                if (top.Value >= list.Count) { state[top.Key.Id] = 2; continue; }
                stack.Push(new KeyValuePair<Box, int>(top.Key, top.Value + 1));
                var e = list[top.Value]; int st; state.TryGetValue(e.To, out st);
                if (st == 1) { back.Add(e); List<Edge> hl; if (!headers.TryGetValue(e.To, out hl)) headers[e.To] = hl = new List<Edge>(); hl.Add(e); }
                else if (st == 0) { state[e.To] = 1; stack.Push(new KeyValuePair<Box, int>(boxes[e.To], 0)); }
            }
        }
        // avoid: a shape the walk must not pass through (the loop header itself, so an exit that re-enters via an outer loop does not count)
        bool Reaches(string from, string target, string avoid = null) {
            var seen = new HashSet<string>(); var q = new Queue<string>(); q.Enqueue(from); seen.Add(from); if (avoid != null) seen.Add(avoid);
            while (q.Count > 0) { var id = q.Dequeue(); if (id == target) return true; foreach (var e in outs[id]) if (seen.Add(e.To)) q.Enqueue(e.To); }
            return false;
        }
        string FindMerge(string a, string b) {
            var reachB = new HashSet<string>(); var q = new Queue<string>(); q.Enqueue(b); reachB.Add(b);
            while (q.Count > 0) { var id = q.Dequeue(); foreach (var e in outs[id]) if (!back.Contains(e) && reachB.Add(e.To)) q.Enqueue(e.To); }
            var seen = new HashSet<string>(); q.Enqueue(a); seen.Add(a);
            while (q.Count > 0) { var id = q.Dequeue(); if (reachB.Contains(id)) return id; foreach (var e in outs[id]) if (!back.Contains(e) && seen.Add(e.To)) q.Enqueue(e.To); }
            return null;
        }
        static bool IsBranch(Box b) { return Engine.IsBranch(b.Kind); }
        string Cond(Box b) { string r = (b.Rule ?? "").Trim(); return FlowTruth(ToFlowCond(r.Length == 0 ? b.Label : r)); }
        // a {x > 3} piece of an output; pre gets what Guard needs before that output
        Func<string, string> Truth(List<XElement> pre) { return piece => Guard(FlowTruth(ToFlowCond(piece)), pre); }
        // The runner counts true as 1 and false as 0; Flowgorithm refuses to compare a number with True or False (and a
        // Boolean with 1 or 0), so the side that does not fit is written the other way.
        // A number where Flowgorithm wants True or False (if g, a && b, !g) is written as "not zero", the runner's rule.
        string FlowTruth(string c) {
            var root = ExprReader.Read(c, true);
            if (root == null) return c;
            string body = c.Substring(0, root.Start) + Rewrite(c, root, (n, k) => {
                if (n.Kind == "unary" && n.Op == "!") { // Flowgorithm's ! takes only what follows it: !(x == 3) spelled out
                    if (IsNumber(n.Kids[0])) return "!((" + k[0] + ") != 0)";
                    return n.Kids[0].Kind == "bin" || n.Kids[0].Kind == "unary" ? "!(" + k[0] + ")" : null; // also !(!a): Flowgorithm gives no Boolean for !!a
                }
                if (n.Kind == "bin" && (n.Op == "&&" || n.Op == "||")) {
                    bool a = IsNumber(n.Kids[0]), b = IsNumber(n.Kids[1]);
                    return a || b ? (a ? "(" + k[0] + ") != 0" : k[0]) + Between(c, n.Kids[0], n.Kids[1]) + (b ? "(" + k[1] + ") != 0" : k[1]) : null;
                }
                if (n.Kind != "bin" || (n.Op != "==" && n.Op != "!=")) return null;
                string mid = Between(c, n.Kids[0], n.Kids[1]);
                for (int side = 0; side < 2; side++) {
                    ExprNode lit = n.Kids[side], other = n.Kids[1 - side]; string put = null;
                    if (lit.Kind == "id" && (lit.Name == "True" || lit.Name == "False") && IsNumber(other)) put = lit.Name == "True" ? "1" : "0";
                    else if (lit.Kind == "num" && (lit.Name == "1" || lit.Name == "0") && IsFlag(other)) put = lit.Name == "1" ? "True" : "False";
                    if (put != null) return side == 0 ? put + mid + k[1] : k[0] + mid + put;
                }
                return null;
            }) + c.Substring(root.End);
            return IsNumber(root) ? "(" + body.Trim() + ") != 0" : body;
        }
        static readonly string[] NumberCalls = { "Abs", "Arccos", "Arcsin", "Arctan", "Cos", "Int", "Len", "Ln", "Log", "Log10", "Random", "Sgn", "Sin", "Size", "Sqrt", "Tan", "ToCode", "ToInteger", "ToReal" };
        bool IsNumber(ExprNode n) {
            string t;
            switch (n.Kind) {
                case "group": return IsNumber(n.Kids[0]);
                case "num": return true;
                case "unary": return n.Op != "!" && IsNumber(n.Kids[0]);
                case "bin": return n.Op == "*" || n.Op == "/" || n.Op == "%" || n.Op == "^" || ((n.Op == "+" || n.Op == "-") && IsNumber(n.Kids[0]) && IsNumber(n.Kids[1]));
                case "id": return !ArrayDecl.ContainsKey(n.Name) && VarType.TryGetValue(n.Name, out t) && (t == "Real" || t == "Integer");
                case "elem": return ArrayDecl.ContainsKey(n.Name) && (ArrayType(n.Name) == "Real" || ArrayType(n.Name) == "Integer");
                case "call": return NumberCalls.Contains(n.Name, StringComparer.OrdinalIgnoreCase);
                default: return false;
            }
        }
        static bool IsTruth(string e) { return Regex.IsMatch(e.Trim(), @"^(?:doğru|yanl[ıiIİ]ş|true|false)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
        // a Boolean variable, or an element of a Boolean array
        bool IsFlagName(string name) {
            int br = name.IndexOf('['); string t;
            if (br > 0) return BoolArray.Contains(name.Substring(0, br).Trim());
            return !ArrayDecl.ContainsKey(name) && VarType.TryGetValue(name, out t) && t == "Boolean";
        }
        // A value for a Boolean: true and false as they are, a comparison as it is, a number as "not zero" (the runner's rule)
        string FlowFlag(string expr) {
            string e = expr.Trim();
            if (IsTruth(e)) return Regex.IsMatch(e, @"^(?:doğru|true)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ? "True" : "False";
            if (Arithmetic.IsBoolean(e)) return FlowTruth(ToFlowCond(e));
            string v = ToFlowExpr(e, false);
            return IsFlag(ExprReader.Read(v, true)) ? v : "(" + ToFlowExpr(e) + ") != 0";
        }
        bool IsFlag(ExprNode n) {
            string t;
            if (n == null) return false;
            if (n.Kind == "group") return IsFlag(n.Kids[0]);
            if (n.Kind == "id") return !ArrayDecl.ContainsKey(n.Name) && VarType.TryGetValue(n.Name, out t) && t == "Boolean";
            return n.Kind == "elem" && BoolArray.Contains(n.Name);
        }
        static string Not(string c) { return "!(" + c + ")"; }
        // Flowgorithm works out both sides of && and || (x != 0 && 10 / x > 1 stops on 10 / 0 there); the runner, as most
        // languages, stops once the left side decides. A right side that can fail is therefore worked out only when needed,
        // into a Boolean of its own: t = a, then if t (if !(t) for ||) t = b. pre gets those statements, which go just before
        // the place the condition is read; what comes back is the condition to write there.
        string Guard(string c, List<XElement> pre) {
            var root = ExprReader.Read(c, true);
            if (root == null || !NeedsGuard(root)) return c;
            return c.Substring(0, root.Start) + Lift(c, root, pre) + c.Substring(root.End);
        }
        static bool IsShortCircuit(ExprNode n) { return n.Kind == "bin" && (n.Op == "&&" || n.Op == "||") && MayFail(n.Kids[1]); }
        static bool NeedsGuard(ExprNode n) { return IsShortCircuit(n) || n.Kids.Any(NeedsGuard); }
        string Lift(string s, ExprNode n, List<XElement> pre) {
            if (IsShortCircuit(n)) {
                string a = Lift(s, n.Kids[0], pre); // the left side is always worked out
                string t = FreshPrefix("kosul") + "b"; Declare(t, "Boolean");
                pre.Add(Assignment(t, a));
                var later = new List<XElement>();
                later.Add(Assignment(t, Lift(s, n.Kids[1], later)));
                pre.Add(If(n.Op == "&&" ? t : Not(t), later));
                return t;
            }
            if (!NeedsGuard(n)) return s.Substring(n.Start, n.End - n.Start);
            var sb = new StringBuilder(); int at = n.Start;
            foreach (var k in n.Kids) { sb.Append(s, at, k.Start - at).Append(Lift(s, k, pre)); at = k.End; }
            return sb.Append(s, at, n.End - at).ToString();
        }
        // what can stop a Flowgorithm run: a division or remainder by what may be 0, a power, an array element (its index), and
        // any function but these
        static readonly string[] SafeCalls = { "Abs", "Arctan", "Cos", "Int", "Len", "Sgn", "Sin", "Size", "Tan", "ToString" };
        static bool MayFail(ExprNode n) {
            switch (n.Kind) {
                case "elem": return true;
                case "call":
                    bool literalChar = n.Name == "ToChar" && n.Kids.Count == 1 && n.Kids[0].Kind == "num"; // ToChar(34), how a quote is written
                    if (!literalChar && !SafeCalls.Contains(n.Name)) return true;
                    break;
                case "bin":
                    double v = 0; var r = n.Kids[1];
                    bool number = r.Kind == "num" && double.TryParse(r.Name, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                    if ((n.Op == "/" || n.Op == "%") && !(number && v != 0)) return true;
                    if (n.Op == "^" && !(number && r.Name.IndexOf('.') < 0)) return true; // x ^ 2 is fine, x ^ 0.5 and x ^ -1 may not be
                    break;
            }
            return n.Kids.Any(MayFail);
        }
        void Yn(Box b, out Edge yes, out Edge no) {
            var ex = outs[b.Id];
            yes = ex.FirstOrDefault(e => Engine.IsYes(e.Label)); no = ex.FirstOrDefault(e => Engine.IsNo(e.Label));
            if (ex.Count != 2 || yes == null || no == null) throw Unsupported("\"" + Engine.Name(b) + "\" kararından Evet ve Hayır olmak üzere iki ok çıkmalı.");
        }
        // Real Flowgorithm files put loop statements directly under <while>/<do>/<for>; only <then>/<else> are wrapped.
        static XElement Body(string name, List<XElement> items) { return new XElement(name, items); }
        static XElement Loop(string kind, string expression, List<XElement> items) { return new XElement(kind, new XAttribute("expression", expression), items); }

        // tail: nothing runs after this sequence. Flowgorithm has no statement that stops the program, so an End (or a shape with no way out)
        // inside a loop, or inside a branch that later joins the rest, would run on there; the runner stops. That is refused, not written wrong.
        bool tail = true;
        void Finish(Box b) { if (!tail) throw Unsupported("\"" + Engine.Name(b) + "\" programı bir döngünün ya da sonra birleşen bir kararın içinde bitiriyor; Flowgorithm'de programı ortada durduran komut yok. Bitiş'e giden yolu şemanın sonuna taşı."); }
        void Seq(Box cur, HashSet<string> stops, List<XElement> list) {
            while (cur != null && !stops.Contains(cur.Id)) {
                if (headers.ContainsKey(cur.Id) && !handled.Contains(cur.Id)) {
                    handled.Add(cur.Id); var backs = headers[cur.Id];
                    if (backs.Count != 1) throw Unsupported("\"" + Engine.Name(cur) + "\" şekline birden fazla geri dönüş oku geliyor.");
                    if (IsBranch(cur)) {
                        Edge yes, no; Yn(cur, out yes, out no);
                        string latchId = backs[0].From;
                        bool yesLoops = yes.To == cur.Id || Reaches(yes.To, latchId, cur.Id), noLoops = no.To == cur.Id || Reaches(no.To, latchId, cur.Id);
                        if (yesLoops == noLoops) throw Unsupported("\"" + Engine.Name(cur) + "\" döngüsü anlaşılamadı.");
                        var bodyEdge = yesLoops ? yes : no; var exitEdge = yesLoops ? no : yes;
                        visited.Add(cur.Id);
                        var inner = new List<XElement>(); var s2 = new HashSet<string>(stops) { cur.Id };
                        bool was = tail; tail = false; Seq(boxes[bodyEdge.To], s2, inner); tail = was;
                        Action(cur, inner); // the runner does the action each time it checks the condition
                        Action(cur, list);
                        var pre = new List<XElement>(); string c = Guard(Cond(cur), pre); // before the loop and again at the end of its body
                        inner.AddRange(pre.Select(x => new XElement(x))); list.AddRange(pre);
                        list.Add(Loop("while", yesLoops ? c : Not(c), inner));
                        cur = boxes[exitEdge.To]; continue;
                    } else {
                        var latch = boxes[backs[0].From];
                        if (!IsBranch(latch)) throw Unsupported("sonsuz döngü: \"" + Engine.Name(cur) + "\" şekline dönüş koşulsuz.");
                        Edge yes, no; Yn(latch, out yes, out no);
                        bool yesBack = back.Contains(yes);
                        var exitEdge = yesBack ? no : yes;
                        var inner = new List<XElement>(); var s2 = new HashSet<string>(stops) { latch.Id };
                        bool was = tail; tail = false; Seq(cur, s2, inner); tail = was;
                        visited.Add(latch.Id);
                        Action(latch, inner);
                        string c = Guard(Cond(latch), inner);
                        list.Add(Loop("do", yesBack ? c : Not(c), inner));
                        cur = boxes[exitEdge.To]; continue;
                    }
                }
                if (!visited.Add(cur.Id)) throw Unsupported("\"" + Engine.Name(cur) + "\" birden fazla yoldan ulaşılan, yapısal olmayan bir birleşim.");
                if (cur.Kind == Shape.End) { Finish(cur); Statement(cur, list); return; } // an End can still show a message
                if (IsBranch(cur)) {
                    Edge yes, no; Yn(cur, out yes, out no);
                    string merge = FindMerge(yes.To, no.To);
                    var s2 = new HashSet<string>(stops); if (merge != null) s2.Add(merge);
                    var thenList = new List<XElement>(); var elseList = new List<XElement>();
                    bool was = tail; tail = was && merge == null; Seq(boxes[yes.To], s2, thenList); Seq(boxes[no.To], s2, elseList); tail = was;
                    Action(cur, list);
                    string c = Guard(Cond(cur), list);
                    list.Add(new XElement("if", new XAttribute("expression", c), Body("then", thenList), Body("else", elseList)));
                    cur = merge == null ? null : boxes[merge]; continue;
                }
                Statement(cur, list);
                var ex = outs[cur.Id];
                if (ex.Count == 0) { Finish(cur); return; }
                if (ex.Count > 1) throw Unsupported("\"" + Engine.Name(cur) + "\" şeklinden birden fazla ok çıkıyor.");
                if (back.Contains(ex[0]) && !stops.Contains(ex[0].To)) throw Unsupported("\"" + Engine.Name(cur) + "\" geri dönüşü bir döngü koşulundan gelmiyor.");
                cur = boxes[ex[0].To];
            }
        }

        static XElement Comment(string text) { return new XElement("comment", new XAttribute("text", (text ?? "").Replace("\r", "").Replace("\n", " "))); }
        // What Engine.Step does first on any shape, Start, End and decisions included; the shape's own work follows it
        void Action(Box b, List<XElement> list) {
            // a shape that shows its own text replaces a message in the same step, so that message is never seen
            bool shows = b.Kind == Shape.Display || (b.Kind == Shape.Data && b.DataOutput);
            switch (b.ActionId) {
                case "customRule": foreach (var raw in Engine.Statements((b.Rule ?? "").Trim())) Assignments(raw, list); break;
                case "message": if (!shows) list.Add(new XElement("output", new XAttribute("expression", FlowString(b.Label)), new XAttribute("newline", "True"))); break;
                case "customMessage": if (!shows) { string e = FlowOutput(b.Rule, null, Truth(list)); list.Add(new XElement("output", new XAttribute("expression", e), new XAttribute("newline", "True"))); } break;
                case "log": list.Add(Comment(b.Label)); break;
                case "customLog": list.Add(Comment(b.Rule)); break;
                case "zero": Declare("sayi", "Real"); list.Add(Assignment("sayi", "0")); break;
                case "store": Declare("sayi", "Real"); Declare("kayit", "Real"); list.Add(Assignment("kayit", "sayi")); break;
                case "read": Declare("sayi", "Real"); Declare("kayit", "Real"); list.Add(Assignment("sayi", "kayit")); break;
            }
            // "Kendim yazacağım" on a shape with work of its own: after the action, before that work, as Engine.Step runs it
            if (!string.IsNullOrWhiteSpace(b.Custom) && b.Kind != Shape.Function) foreach (var raw in Engine.Statements(b.Custom.Trim())) Assignments(raw, list);
        }
        // the Start shape's initial values: the runner sets them in the Start step, after its action
        public List<XElement> StartInit; public bool StartInitWritten;
        void Statement(Box b, List<XElement> list) {
            string rule = (b.Rule ?? "").Trim();
            Action(b, list);
            if (b.Kind == Shape.Start && StartInit != null && !StartInitWritten) { list.AddRange(StartInit); StartInitWritten = true; }
            switch (b.Kind) {
                case Shape.Data: case Shape.ManualInput:
                    if (b.DataOutput) { string e = FlowOutput(rule.Length == 0 ? (string.IsNullOrEmpty(b.Rule) ? b.Label : b.Rule) : rule, IsTextPiece, Truth(list)); list.Add(new XElement("output", new XAttribute("expression", e), new XAttribute("newline", "True"))); return; }
                    string name = rule.Length == 0 ? (b.ActionId == "text" ? "metin" : "sayi") : rule; if (name.IndexOf('[') < 0) Engine.CheckName(name); // the runner's own default names
                    Declare(name, b.ActionId == "text" ? "String" : b.ActionId == "integer" ? "Integer" : "Real");
                    list.Add(new XElement("input", new XAttribute("variable", FlowTarget(name)))); return;
                case Shape.Window: { // a value window is an input; a button-only window sets its variable to 1
                    string w = rule.Length == 0 ? (b.ActionId == "text" ? "metin" : "sayi") : rule; if (w.IndexOf('[') < 0) Engine.CheckName(w); // as the runner stores it
                    if (b.ActionId == "click") { Declare(w, "Real"); list.Add(Assignment(w, "1")); return; }
                    Declare(w, b.ActionId == "text" ? "String" : "Real");
                    list.Add(new XElement("input", new XAttribute("variable", w))); return; }
                case Shape.Display: {
                    string e = FlowOutput(rule.Length == 0 ? (string.IsNullOrEmpty(b.Rule) ? b.Label : b.Rule) : rule, IsTextPiece, Truth(list));
                    list.Add(new XElement("output", new XAttribute("expression", e), new XAttribute("newline", "True"))); return; }
                case Shape.Process: case Shape.Preparation: case Shape.Subprocess: case Shape.ManualWork:
                    if (b.ActionId == "customRule") return; // the action above already ran this rule, and the runner runs it once
                    if (rule.Length == 0) { if (!string.IsNullOrWhiteSpace(b.Label)) list.Add(Comment(b.Label)); return; }
                    foreach (var raw in Engine.Statements(rule)) Assignments(raw, list);
                    return;
                case Shape.Delay: list.Add(Comment("Bekle: " + Engine.Number(b.DelaySeconds) + " sn")); return;
                case Shape.Function: FunctionStatement(b, list); return;
                case Shape.Note: if (!string.IsNullOrWhiteSpace(b.Label)) list.Add(Comment(b.Label)); return;
                default: return;
            }
        }
        static XElement Assignment(string name, string expr) { return new XElement("assign", new XAttribute("variable", name), new XAttribute("expression", expr)); }
        static XElement If(string cond, List<XElement> then, List<XElement> otherwise = null) { return new XElement("if", new XAttribute("expression", cond), Body("then", then), Body("else", otherwise ?? new List<XElement>())); }
        static List<XElement> L(params XElement[] items) { return items.ToList(); }

        // Function shape (LessonExamples.Function) written out as plain Flowgorithm steps with the same result.
        void FunctionStatement(Box b, List<XElement> list) {
            int type; string key = string.IsNullOrWhiteSpace(b.Rule) ? "sonuc" : b.Rule.Trim(); Engine.CheckName(key);
            if (!int.TryParse(b.ActionId, out type)) throw Unsupported("\"" + Engine.Name(b) + "\" fonksiyonunda işlem seçilmemiş.");
            var a = LessonExamples.Inputs(b.Settings ?? "").ToList(); // "a;b" is one input, as the runner splits them
            Func<int, string> arg = i => { if (i >= a.Count || a[i].Length == 0) throw Unsupported("\"" + Engine.Name(b) + "\" fonksiyonunun girdileri eksik."); return ToFlowExpr(a[i]); };
            if (type == LessonExamples.OwnFormula) { // the formula as an assignment, as the runner does it
                foreach (var raw in Engine.Statements(key + " = " + LessonExamples.OwnExpression(b))) Assignments(raw, list);
                return;
            }
            string p = FreshPrefix("fn");
            switch (type) {
                case 0: Declare(key, "Real"); list.Add(Assignment(key, "(" + arg(0) + ") ^ (" + arg(1) + ")")); return;
                case 1: Declare(key, "Real"); list.Add(Assignment(key, "Sqrt(" + arg(0) + ")")); return;
                case 2: Declare(key, "Real"); list.Add(Assignment(key, "Log10(" + arg(0) + ")")); return;
                case 5: {
                    string v = a[0], t; bool textVar = (VarType.TryGetValue(v, out t) && t == "String") || IsTextName(v); // t[i] of a text array too
                    if (!textVar && VarType.ContainsKey(v)) throw Unsupported(v + " bir sayı. Metnin uzunluğu metin ister."); // as LessonExamples.TextInput
                    string text = textVar ? ToFlowExpr(v, false) : v.StartsWith("\"") || v.StartsWith("'") ? ToFlowExpr(v, false) : "\"" + v.Trim('"').Replace("\"", "'") + "\"";
                    Declare(key, "Real"); list.Add(Assignment(key, "Len(" + text + ")")); return; }
                case 6: case 7: Search(type == 7, a, arg, p, key, list); return;
                case 8: case 9: case 10: case 12: case 13: Sort(type, a, arg, p, key, list); return;
                default: // 3 date, 4 upper case, 11 text to number: Flowgorithm has no such function
                    list.Add(Comment("Fonksiyon (Flowgorithm'de karşılığı yok, elle ekle): " + b.Label)); return;
            }
        }
        string FillArray(List<string> a, int from, Func<int, string> arg, string arr, List<XElement> list) {
            int n = a.Count - from; ArrayDecl[arr] = Math.Max(1, n); FixedArray.Add(arr);
            for (int k = 0; k < n; k++) list.Add(Assignment(arr + "[" + k + "]", arg(from + k)));
            return n.ToString(CultureInfo.InvariantCulture);
        }
        void Search(bool binary, List<string> a, Func<int, string> arg, string p, string key, List<XElement> list) {
            string arr = p + "liste", hedef = p + "hedef", i = p + "i";
            Declare(hedef, "Real"); Declare(key, "Real"); Declare(i, "Integer");
            list.Add(Assignment(hedef, arg(0)));
            string n = FillArray(a, 1, arg, arr, list);
            list.Add(Assignment(key, "-1"));
            if (!binary) { // from the end, so the first match is the one that stays
                list.Add(Assignment(i, n + " - 1"));
                list.Add(Loop("while", i + " >= 0", L(If(arr + "[" + i + "] == " + hedef, L(Assignment(key, i))), Assignment(i, i + " - 1"))));
                return;
            }
            // the runner stops with an error on an unsorted list; Flowgorithm cannot stop, so it prints the same message and keeps -1
            string sorted = p + "sirali", lo = p + "alt", hi = p + "ust"; Declare(sorted, "Boolean"); Declare(lo, "Integer"); Declare(hi, "Integer");
            list.Add(Assignment(sorted, "True")); list.Add(Assignment(i, "1"));
            list.Add(Loop("while", i + " < " + n, L(If(arr + "[" + i + " - 1] > " + arr + "[" + i + "]", L(Assignment(sorted, "False"))), Assignment(i, i + " + 1"))));
            list.Add(If("!" + sorted, L(new XElement("output", new XAttribute("expression", FlowString("İkili arama için liste küçükten büyüğe sıralanmalı.")), new XAttribute("newline", "True")))));
            list.Add(Assignment(lo, "0")); list.Add(Assignment(hi, n + " - 1"));
            list.Add(Loop("while", sorted + " && " + lo + " <= " + hi + " && " + key + " == -1", L(
                Assignment(i, "Int((" + lo + " + " + hi + ") / 2)"),
                If(arr + "[" + i + "] == " + hedef, L(Assignment(key, i)),
                   L(If(arr + "[" + i + "] < " + hedef, L(Assignment(lo, i + " + 1")), L(Assignment(hi, i + " - 1"))))))));
        }
        void Sort(int type, List<string> a, Func<int, string> arg, string p, string key, List<XElement> list) {
            string arr = p + "liste", i = p + "i", j = p + "j", m = p + "m", t = p + "gecici";
            Declare(i, "Integer"); Declare(j, "Integer"); Declare(t, "Real"); Declare(key, "String");
            string n = FillArray(a, 0, arg, arr, list);
            Func<string, string, List<XElement>> swap = (x, y) => L(Assignment(t, arr + "[" + x + "]"), Assignment(arr + "[" + x + "]", arr + "[" + y + "]"), Assignment(arr + "[" + y + "]", t));
            if (type == 8) { // bubble
                list.Add(Assignment(i, "0"));
                list.Add(Loop("while", i + " < " + n + " - 1", L(Assignment(j, "0"),
                    Loop("while", j + " < " + n + " - 1 - " + i, L(If(arr + "[" + j + "] > " + arr + "[" + j + " + 1]", swap(j, j + " + 1")), Assignment(j, j + " + 1"))),
                    Assignment(i, i + " + 1"))));
            } else if (type == 9) { // selection
                Declare(m, "Integer");
                list.Add(Assignment(i, "0"));
                var pass = L(Assignment(m, i), Assignment(j, i + " + 1"),
                    Loop("while", j + " < " + n, L(If(arr + "[" + j + "] < " + arr + "[" + m + "]", L(Assignment(m, j))), Assignment(j, j + " + 1"))));
                pass.AddRange(swap(i, m)); pass.Add(Assignment(i, i + " + 1"));
                list.Add(Loop("while", i + " < " + n + " - 1", pass));
            } else { // insertion; quick and merge sort give the same list and are written as insertion sort
                if (type != 10) list.Add(Comment((type == 12 ? "Hızlı" : "Birleştirme") + " sıralaması burada eklemeli sıralama olarak yazıldı; sonuç aynıdır."));
                list.Add(Assignment(i, "1"));
                list.Add(Loop("while", i + " < " + n, L(Assignment(j, i),
                    Loop("while", j + " > 0", L(If(arr + "[" + j + " - 1] > " + arr + "[" + j + "]", swap(j + " - 1", j).Concat(L(Assignment(j, j + " - 1"))).ToList(), L(Assignment(j, "0"))))),
                    Assignment(i, i + " + 1"))));
            }
            list.Add(Assignment(key, "\"\"")); list.Add(Assignment(i, "0"));
            list.Add(Loop("while", i + " < " + n, L(If(i + " > 0", L(Assignment(key, key + " & \"; \""))), Assignment(key, key + " & ToString(" + arr + "[" + i + "])"), Assignment(i, i + " + 1"))));
        }
        void Assignments(string statement, List<XElement> list) {
            if (statement.Length == 0) return;
            var sized = SizedDecl.Match(statement); // a[(n) - 1] = 0 is how an imported "declare a[n]" reads: write the declaration back there
            if (sized.Success && !FixedArray.Contains(sized.Groups["name"].Value)) {
                string an = sized.Groups["name"].Value; if (sized.Groups["value"].Value == "\"\"") TextArray.Add(an);
                if (InlineArray.Add(an)) { if (!ArrayDecl.ContainsKey(an)) ArrayDecl[an] = 100; list.Add(new XElement("declare", new XAttribute("name", an), new XAttribute("type", ArrayType(an)), new XAttribute("array", "True"), new XAttribute("size", ToFlowExpr(sized.Groups["size"].Value)))); }
            }
            var inc = Incr.Match(statement); string name, op, expr;
            if (inc.Success) {
                name = inc.Groups["first"].Success ? inc.Groups["first"].Value : inc.Groups["second"].Value;
                op = (inc.Groups["pre"].Success ? inc.Groups["pre"].Value : inc.Groups["post"].Value) == "++" ? "+=" : "-="; expr = "1";
            } else {
                var m = Assign.Match(statement);
                if (!m.Success) { list.Add(Comment(statement)); return; }
                name = m.Groups["name"].Value; op = m.Groups["op"].Value; expr = m.Groups["expr"].Value;
            }
            name = FlowTarget(name);
            if (op == "=" && expr.StartsWith("=")) throw Unsupported("'" + statement + "' bir karşılaştırma. Değer vermek için tek = kullan."); // as the runner stops
            // true/false: a Boolean keeps it; any other variable gets 1 or 0, as the runner stores it (Flowgorithm puts no True in a number)
            if (op == "=" && (IsFlagName(name) || Arithmetic.IsBoolean(expr) || IsTruth(expr) || IsFlag(ExprReader.Read(ToFlowExpr(expr, false), true)))) {
                if (IsFlagName(name)) { string f = Guard(FlowFlag(expr), list); list.Add(Assignment(name, f)); return; }
                string t;
                if (!(VarType.TryGetValue(name, out t) && t == "String")) {
                    Declare(name, "Real"); string f = Guard(FlowFlag(expr), list); list.Add(If(f, L(Assignment(name, "1")), L(Assignment(name, "0")))); return;
                }
            }
            // a quoted piece or a text call makes the variable a String; otherwise Flowgorithm rejects the file
            Declare(name, IsTextExpr(expr) ? "String" : "Real"); // s = a & b with a text, 'x', ToString(n) + "y"; len("abc") + 1 stays a number
            bool text = VarType.ContainsKey(name) ? VarType[name] == "String" : name.IndexOf('[') > 0 && TextArray.Contains(name.Substring(0, name.IndexOf('[')).Trim());
            if (text && (inc.Success || (op != "=" && op != "+="))) throw Unsupported(name + " bir metin değişkeni. " + (inc.Success ? "++ ve --" : op) + " yalnızca sayılarla çalışır."); // as the runner says
            if (text && op == "+=") { list.Add(Assignment(name, name + " & " + ToFlowExpr(expr))); return; } // text += joins
            expr = ToFlowExpr(expr);
            switch (op) {
                case "=": list.Add(Assignment(name, expr)); return;
                case "+=": case "-=": case "*=": case "/=": case "%=":
                    list.Add(Assignment(name, op == "%=" ? FlowOperators(name + " % (" + expr + ")") : name + " " + op.Substring(0, 1) + " (" + expr + ")")); return;
                case "<<=": list.Add(Assignment(name, name + " * 2 ^ (" + expr + ")")); return; // x << n is x times 2 to the n
                default: throw Unsupported("Flowgorithm'de bit işlemi yok (" + op + "): " + statement); // silently dropping it would change the result
            }
        }
        // a[floor(i / 2)] = 7: the index is an expression like any other (Flowgorithm has no floor), the name stays as typed
        static string FlowTarget(string name) {
            int b = name.IndexOf('['); if (b < 0 || !name.EndsWith("]")) return name;
            return name.Substring(0, b).Trim() + "[" + ToFlowExpr(name.Substring(b + 1, name.Length - b - 2)) + "]";
        }
        // The value every element of a Start array begins with, as the runner gives it: a[3]=7 is 7, a[3]="x" is "x", an Integer array keeps the whole part.
        string StartFill(string arr, string v) {
            double n; string words; bool text = TextArray.Contains(arr);
            Engine.StartFill(arr, v, text, out n, out words);
            if (text) return FlowString(words);
            if (BoolArray.Contains(arr)) return n != 0 ? "True" : "False";
            if (IntArray.Contains(arr)) return ToFlowExpr(Math.Truncate(n).ToString("0", CultureInfo.InvariantCulture), true);
            return v.Length == 0 ? "0" : ToFlowExpr(v, true); // the number as typed: 1E-08 would be no number in Flowgorithm
        }
        void FillStart(string arr, int size, string value, List<XElement> assigns) {
            if (size <= 0) return;
            string i = FreshPrefix("bas") + "i"; Declare(i, "Integer");
            assigns.Add(Assignment(i, "0"));
            assigns.Add(Loop("while", i + " < " + size.ToString(CultureInfo.InvariantCulture), L(Assignment(arr + "[" + i + "]", value), Assignment(i, i + " + 1"))));
        }
        // The runner reads n:integer and ad:string in any case and any other type as a number; the file gets Flowgorithm's spelling.
        static string FlowType(string t) {
            foreach (var k in new[] { "Integer", "Real", "String", "Boolean" }) if (string.Equals(t, k, StringComparison.OrdinalIgnoreCase)) return k;
            return "Real";
        }
        // Start shape "Settings" initial values.
        public void StartSettings(Box start, List<XElement> declares, List<XElement> assigns) {
            if (start.Kind != Shape.Start || string.IsNullOrWhiteSpace(start.Settings)) return;
            foreach (var item in Engine.SettingItems(start.Settings)) { // the runner's own split: ad="Ali;Can" and a=1, b=2 read the same
                var kv = item.Split(new[] { '=' }, 2); string name = kv[0].Trim(), declared = null;
                int colon = name.IndexOf(':'); if (colon > 0) { declared = FlowType(name.Substring(colon + 1).Trim()); name = name.Substring(0, colon).Trim(); }
                var arr = Regex.Match(name, @"^([\p{L}_][\p{L}\p{Nd}_]*)\[(\d{1,5})\]$");
                var dyn = Regex.Match(name, @"^([\p{L}_][\p{L}\p{Nd}_]*)\[\]$");
                if (dyn.Success) { ArrayDecl[dyn.Groups[1].Value] = 100; if (string.Equals(declared, "Integer", StringComparison.OrdinalIgnoreCase)) IntArray.Add(dyn.Groups[1].Value); if (string.Equals(declared, "Boolean", StringComparison.OrdinalIgnoreCase)) BoolArray.Add(dyn.Groups[1].Value); if (kv.Length == 2 && kv[1].Trim().StartsWith("\"")) TextArray.Add(dyn.Groups[1].Value); continue; } // size known only at run time
                if (arr.Success) { ArrayDecl[arr.Groups[1].Value] = int.Parse(arr.Groups[2].Value); FixedArray.Add(arr.Groups[1].Value); if ((kv.Length == 2 && (kv[1].Trim().StartsWith("\"") || kv[1].Trim().StartsWith("'"))) || string.Equals(declared, "String", StringComparison.OrdinalIgnoreCase)) TextArray.Add(arr.Groups[1].Value); if (string.Equals(declared, "Integer", StringComparison.OrdinalIgnoreCase)) IntArray.Add(arr.Groups[1].Value); if (string.Equals(declared, "Boolean", StringComparison.OrdinalIgnoreCase)) BoolArray.Add(arr.Groups[1].Value); 
                    FillStart(arr.Groups[1].Value, int.Parse(arr.Groups[2].Value), StartFill(arr.Groups[1].Value, kv.Length == 2 ? kv[1].Trim() : ""), assigns); continue; } // the runner starts every element at 0 or ""
                Engine.CheckName(name);
                if (kv.Length == 1) { Declare(name, declared ?? "Real"); assigns.Add(Assignment(name, string.Equals(declared, "String", StringComparison.OrdinalIgnoreCase) ? "\"\"" : string.Equals(declared, "Boolean", StringComparison.OrdinalIgnoreCase) ? "False" : "0")); continue; } // the runner starts it at 0
                string init = kv[1].Trim();
                bool text = Engine.StartText(init);
                if (!text && declared == null) { Assignments(name + " = " + init, assigns); continue; } // as the runner: s="a"+"b", t=s, b=a>1
                Declare(name, text ? "String" : declared ?? "Real");
                string value = text ? FlowString(init.Substring(1, init.Length - 2)) : declared == "Boolean" ? Guard(FlowFlag(init), assigns) : ToFlowExpr(init);
                assigns.Add(Assignment(name, value));
            }
        }
    }

    // Names Flowgorithm refuses for a variable (tried in Flowgorithm 4.5): its operators and constants, its functions and types.
    static readonly HashSet<string> FlowReserved = new HashSet<string>(new[] { "and", "or", "not", "mod", "true", "false", "pi", "eof", "lf",
        "abs", "arccos", "arccosh", "arcsin", "arcsinh", "arctan", "arctanh", "char", "cos", "cosh", "int", "len", "ln", "log", "log10", "random",
        "sgn", "sin", "sinh", "sqrt", "tan", "tanh", "tochar", "tocode", "tofixed", "tointeger", "toreal", "tostring",
        "integer", "real", "string", "boolean" }, StringComparer.OrdinalIgnoreCase);
    // Flowgorithm names have letters and digits only: no _ (ilk_sayi is refused when the file opens)
    static bool FlowName(string n) { return n.Length > 0 && char.IsLetter(n[0]) && n.All(char.IsLetterOrDigit) && !FlowReserved.Contains(n); }
    // Every variable Flowgorithm would refuse gets a name it takes, the same in every statement of the file.
    static void RenameForFlow(FlowWriter w, List<XElement> all) {
        var bad = w.VarOrder.Concat(w.ArrayDecl.Keys).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => !FlowName(n)).ToList();
        // and, or, not and mod are renamed like any other: the file writes the operators as &&, ||, ! and %. True and False
        // are in the file as values, so a variable of that name could not be told apart from them.
        foreach (var n in bad)
            if (n.Equals("true", StringComparison.OrdinalIgnoreCase) || n.Equals("false", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Flowgorithm'e aktarılamadı: \"" + n + "\" Flowgorithm'de bir değer (doğru/yanlış), değişken adı olamaz. Değişkenin adını değiştir.");
        var elements = all.SelectMany(x => x.DescendantsAndSelf()).ToList();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // every word in the file, so a new name meets none of them
        foreach (var at in elements.SelectMany(x => x.Attributes())) foreach (Match m in Regex.Matches(at.Value, @"[\p{L}_][\p{L}\p{Nd}_]*")) taken.Add(m.Value);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in bad) {
            string stem = n.Replace("_", ""); if (stem.Length == 0 || !char.IsLetter(stem[0])) stem = "v" + stem;
            string pick = stem; for (int k = 2; !FlowName(pick) || taken.Contains(pick); k++) pick = stem + k;
            taken.Add(pick); map[n] = pick;
        }
        // Flowgorithm tells Iki from iki (and on a Turkish system I from i): every use is written as the variable was first written
        foreach (var name in w.VarOrder.Concat(w.ArrayDecl.Keys)) if (!map.ContainsKey(name)) map[name] = name;
        foreach (var el in elements)
            foreach (var at in el.Attributes()) {
                string a = at.Name.LocalName;
                if (a == "expression" || a == "variable" || a == "size" || a == "start" || a == "end" || a == "step" || (a == "name" && el.Name.LocalName == "declare"))
                    at.Value = Renamed(at.Value, map);
            }
    }
    // the variables in map renamed outside quoted text; a word followed by ( is a function, not a variable
    static string Renamed(string s, Dictionary<string, string> map) {
        var sb = new StringBuilder(); char q = '\0';
        for (int i = 0; i < s.Length; ) {
            char c = s[i];
            if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; sb.Append(c); i++; continue; }
            if (q != '\0' || !(char.IsLetter(c) || c == '_') || (i > 0 && char.IsDigit(s[i - 1]))) { sb.Append(c); i++; continue; }
            int j = i; while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
            string word = s.Substring(i, j - i), to; int k = j; while (k < s.Length && s[k] == ' ') k++;
            sb.Append(map.TryGetValue(word, out to) && (k >= s.Length || s[k] != '(') ? to : word); i = j;
        }
        return sb.ToString();
    }

    public static XDocument FprgDocument(Chart chart) {
        if (chart.Boxes.Count == 0) throw Bad("Şema boş.");
        var w = new FlowWriter(chart);
        TextName = w.IsTextName;
        var start = w.FindStart();
        var initDeclares = new List<XElement>(); var initAssigns = new List<XElement>();
        w.StartSettings(start, initDeclares, initAssigns);
        w.StartInit = initAssigns;
        var body = w.Run(start);
        // Size(a) is only right when the file gives a its real size
        foreach (var at in body.Concat(initAssigns).SelectMany(x => x.DescendantsAndSelf()).SelectMany(x => x.Attributes()))
            foreach (Match m in Regex.Matches(at.Value, @"\bSize\s*\(\s*([\p{L}_][\p{L}\p{Nd}_]*)\s*\)", RegexOptions.IgnoreCase)) {
                string a = m.Groups[1].Value;
                if (!w.FixedArray.Contains(a) && !w.InlineArray.Contains(a))
                    throw new InvalidDataException("Flowgorithm'e aktarılamadı: Size(" + a + "): " + a + " dizisinin boyutu belli değil. Başlangıç ayarlarında boyutunu ver, örneğin " + a + "[10].");
            }
        var all = new List<XElement>();
        foreach (var a in w.ArrayDecl.Where(x => !w.InlineArray.Contains(x.Key))) // inline ones are declared where the chart makes them
            all.Add(new XElement("declare", new XAttribute("name", a.Key), new XAttribute("type", w.ArrayType(a.Key)), new XAttribute("array", "True"), new XAttribute("size", a.Value.ToString(CultureInfo.InvariantCulture))));
        foreach (var name in w.VarOrder.Where(n => !w.ArrayDecl.ContainsKey(n)))
            all.Add(new XElement("declare", new XAttribute("name", name), new XAttribute("type", w.VarType[name]), new XAttribute("array", "False"), new XAttribute("size", "")));
        if (!w.StartInitWritten) all.AddRange(initAssigns); // normally written in the Start step
        all.AddRange(body);
        RenameForFlow(w, all);
        string stamp = DateTime.Now.ToString("yyyy-MM-dd hh:mm:ss tt", CultureInfo.InvariantCulture);
        var attrs = new XElement("attributes",
            new XElement("attribute", new XAttribute("name", "name"), new XAttribute("value", "")),
            new XElement("attribute", new XAttribute("name", "authors"), new XAttribute("value", "flowchartmakerots")),
            new XElement("attribute", new XAttribute("name", "about"), new XAttribute("value", "")),
            new XElement("attribute", new XAttribute("name", "saved"), new XAttribute("value", stamp + "|")));
        var main = new XElement("function", new XAttribute("name", "Main"), new XAttribute("type", "None"), new XAttribute("variable", ""), new XElement("parameters"), new XElement("body", all));
        return new XDocument(new XElement("flowgorithm", new XAttribute("fileversion", "3.0"), attrs, main));
    }

    // Flowgorithm -> our dialect
    // The writer spells floor, ceiling, round, exp and tekmi with Flowgorithm's own functions (MapCall). Reading the
    // file back, those exact texts become the short calls again: ceiling(ceiling(x)) stays short instead of growing
    // three times with every level until it no longer fits in an expression.
    static int GroupEnd(string s, int i) {
        if (i >= s.Length || s[i] != '(') return -1;
        int d = 0; char q = '\0';
        for (int m = i; m < s.Length; m++) {
            char c = s[m];
            if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; continue; }
            if (q != '\0') continue;
            if (c == '(') d++; else if (c == ')' && --d == 0) return m + 1;
        }
        return -1;
    }
    static string Inner(string group) { return group.Substring(1, group.Length - 2); }
    // round as the writer spells it: (ToReal(ToFixed(a * 1.0, 2))), (ToReal(ToFixed(a / 10, 1)) * 10), (ToReal(ToFixed(a / 10, Int((d) + 1))) * 10)
    static string RoundBack(string s, int i, string a, out int len) {
        len = 0; string lead = "(ToReal(ToFixed(" + a; int p = i + lead.Length;
        Func<string, bool> at = t => string.CompareOrdinal(s, p, t, 0, t.Length) == 0;
        string x = CollapseOwn(Inner(a), false);
        if (at(" / 10, 1)) * 10)")) { len = lead.Length + " / 10, 1)) * 10)".Length; return "round(" + x + ")"; }
        if (at(" / 10, Int(")) {
            int g = p + " / 10, Int(".Length, e = GroupEnd(s, g); const string tail = " + 1))) * 10)";
            if (e > 0 && string.CompareOrdinal(s, e, tail, 0, tail.Length) == 0) { len = e + tail.Length - i; return "round(" + x + ", " + CollapseOwn(Inner(s.Substring(g, e - g)), false) + ")"; }
        }
        if (at(" * 1.0, ")) {
            int d0 = p + " * 1.0, ".Length, d1 = d0; while (d1 < s.Length && char.IsDigit(s[d1])) d1++;
            if (d1 > d0 && string.CompareOrdinal(s, d1, ")))", 0, 3) == 0) { len = d1 + 3 - i; return "round(" + x + ", " + s.Substring(d0, d1 - d0) + ")"; }
        }
        return null;
    }
    static string CollapseOwn(string s, bool ceilingPass) {
        var sb = new StringBuilder(); char q = '\0';
        for (int i = 0; i < s.Length; ) {
            char c = s[i];
            if ((c == '"' || c == '\'') && (q == '\0' || q == c)) { q = q == '\0' ? c : '\0'; sb.Append(c); i++; continue; }
            string call = null; int len = 0;
            bool callBracket = i > 0 && (char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_'); // ToString(ToReal(... is a call, not a form of ours
            if (q == '\0' && c == '(' && !callBracket) {
                Func<string, string> groupAfter = lead => { if (string.CompareOrdinal(s, i, lead, 0, lead.Length) != 0) return null; int e = GroupEnd(s, i + lead.Length); return e < 0 ? null : s.Substring(i + lead.Length, e - i - lead.Length); };
                Func<string, bool> here = t => string.CompareOrdinal(s, i, t, 0, t.Length) == 0;
                string a;
                if (ceilingPass) {
                    if ((a = groupAfter("(-floor(-")) != null && here("(-floor(-" + a + "))")) { call = "ceiling(" + CollapseOwn(Inner(a), true) + ")"; len = ("(-floor(-" + a + "))").Length; }
                } else if ((a = groupAfter("(ToReal(ToFixed(")) != null && (call = RoundBack(s, i, a, out len)) != null) { }
                else if ((a = groupAfter("(Int(")) != null && here(FlowFloorInt(a))) { call = "floor(" + CollapseOwn(Inner(a), false) + ")"; len = FlowFloorInt(a).Length; }
                else if ((a = groupAfter("(Sgn")) != null) {
                    string fl = FlowFloor(a), tr = FlowTrunc(a);
                    if (here(fl)) { call = "floor(" + CollapseOwn(Inner(a), false) + ")"; len = fl.Length; }
                    else if (here(tr)) { call = "int(" + CollapseOwn(Inner(a), false) + ")"; len = tr.Length; }
                    string one = "(Sgn" + a + " * Int(Abs" + a + " + 0.5))", lead2 = "(Sgn" + a + " * Int(Abs" + a + " * 10 ^ ";
                    string dg = groupAfter(lead2);
                    if (call != null) { }
                    else if (here(one)) { call = "round(" + CollapseOwn(Inner(a), false) + ")"; len = one.Length; }
                    else if (dg != null) {
                        string two = lead2 + dg + " + 0.5) / 10 ^ " + dg + ")";
                        if (here(two)) { call = "round(" + CollapseOwn(Inner(a), false) + ", " + CollapseOwn(Inner(dg), false) + ")"; len = two.Length; }
                    }
                    string lead3 = "(Sgn" + a + " * (Abs" + a; // a % b as FlowOperators writes it: (Sgn(a) * (Abs(a) % b)), b a number or Abs(b)
                    if (call == null && here(lead3)) {
                        int op = i + lead3.Length, d0 = op; while (d0 < s.Length && s[d0] == ' ') d0++;
                        if (d0 < s.Length && s[d0] == '%') {
                            d0++; while (d0 < s.Length && s[d0] == ' ') d0++;
                            int d1 = -1; string divisor = null;
                            if (string.CompareOrdinal(s, d0, "Abs(", 0, 4) == 0) { d1 = GroupEnd(s, d0 + 3); if (d1 > 0) divisor = Inner(s.Substring(d0 + 3, d1 - d0 - 3)); }
                            else { d1 = d0; while (d1 < s.Length && (char.IsDigit(s[d1]) || s[d1] == '.')) d1++; if (d1 > d0) divisor = s.Substring(d0, d1 - d0); }
                            if (divisor != null && string.CompareOrdinal(s, d1, "))", 0, 2) == 0) {
                                // n % (m - 3): the divisor and dividend keep their brackets, and the whole stays one term in 2 * ...
                                Func<string, string> grp = t => Regex.IsMatch(t.Trim(), @"^(?:[\p{L}_][\p{L}\p{Nd}_]*|\d+(?:\.\d+)?)$") ? t.Trim() : "(" + t.Trim() + ")";
                                call = "(" + grp(CollapseOwn(Inner(a), false)) + " % " + grp(CollapseOwn(divisor, false)) + ")"; len = d1 + 2 - i;
                            }
                        }
                    }
                }
                else if ((a = groupAfter("(Abs")) != null && (here("(Abs" + a + " % 2 == 1)") || here("(Abs" + a + " % 2 == 0)"))) { // tekmi / ciftmi
                    call = (here("(Abs" + a + " % 2 == 1)") ? "tekmi(" : "ciftmi(") + CollapseOwn(Inner(a), false) + ")"; len = ("(Abs" + a + " % 2 == 1)").Length;
                }
                else if ((a = groupAfter("(2.718281828459045 ^ ")) != null && here("(2.718281828459045 ^ " + a + ")")) { call = "exp(" + CollapseOwn(Inner(a), false) + ")"; len = ("(2.718281828459045 ^ " + a + ")").Length; }
                else if ((a = groupAfter("(Abs(")) != null && here("(Abs(" + a + " % 2) == 1)")) { call = "tekmi(" + CollapseOwn(Inner(a), false) + ")"; len = ("(Abs(" + a + " % 2) == 1)").Length; }
            }
            if (call != null) { sb.Append(call); i += len; } else { sb.Append(c); i++; }
        }
        return sb.ToString();
    }
    static string FromFlowExpr(string s) {
        s = (s ?? "").Trim();
        int level = 0; char quote = '\0'; // a bracket nesting deep enough to overflow the stack is an error, not a crash
        foreach (char c in s) { if (c == '"' || c == '\x27') { if (quote == '\0') quote = c; else if (quote == c) quote = '\0'; } else if (quote == '\0') { if (c == '(' && ++level > 200) throw Bad("Flowgorithm dosyasında çok iç içe bir ifade var (200 parantezden fazla)."); if (c == ')') level--; } }
        if (s.IndexOf("(Int(", StringComparison.Ordinal) >= 0 || s.IndexOf("(Sgn", StringComparison.Ordinal) >= 0 || s.IndexOf("(2.718281828459045 ^ ", StringComparison.Ordinal) >= 0 || s.IndexOf("(Abs(", StringComparison.Ordinal) >= 0 || s.IndexOf("(ToReal(ToFixed(", StringComparison.Ordinal) >= 0)
            s = CollapseOwn(CollapseOwn(s, false), true);
        var sb = new StringBuilder(); var parts = Regex.Split(s, "(\"[^\"]*\")");
        foreach (var p in parts) {
            if (p.Length > 0 && p[0] == '"') { sb.Append(p); continue; }
            string t = Regex.Replace(p, @"\b(and)\b", "&&", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"\b(or)\b", "||", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"\bnot\b", "!", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"\bmod\b", "%", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"\bTrue\b", "true"); t = Regex.Replace(t, @"\bFalse\b", "false");
            sb.Append(t);
        }
        return RunnerTruth(RunnerPowers(sb.ToString()));
    }
    static string FromFlowOutput(string expr) {
        var parts = SplitConcat(expr ?? "").Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        for (int k = 0; k < parts.Count; k++) { // ("a" & 1) & "b", as the writer brackets a mixed join
            string p = parts[k];
            if (p.Length >= 2 && p[0] == '(' && Closing(p, 0) == p.Length - 1) { var inner = SplitConcat(p.Substring(1, p.Length - 2)).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); if (inner.Count > 1) { parts.RemoveAt(k); parts.InsertRange(k, inner); k--; } }
        }
        Func<bool, string> build = escapeOperators => {
            var sb = new StringBuilder();
            foreach (var p in parts) {
                if (p.Length >= 2 && p[0] == '"' && p[p.Length - 1] == '"') {
                    string raw = p.Substring(1, p.Length - 2);
                    // " 5" at either end: the shape's text would lose the space, {" 5"} keeps it
                    if (raw.IndexOfAny(new[] { '{', '}' }) < 0 && ((p == parts[0] && raw.Length > raw.TrimStart().Length) || (p == parts[parts.Count - 1] && raw.Length > raw.TrimEnd().Length))) { sb.Append("{" + p + "}"); continue; }
                    string lit = raw.Replace("{", "\\{").Replace("}", "\\}");
                    sb.Append(escapeOperators ? Regex.Replace(lit, @"[-+*/%^]", "\\$0") : lit);
                }
                else sb.Append('{').Append(FromFlowExpr(p)).Append('}');
            }
            return sb.ToString();
        };
        // Flowgorithm prints "Fark = " & a & " - " & b as written; the runner would calculate that text, so there the
        // operators typed between quotes get a backslash (Engine.HideEscapes) and print as they are.
        string text = build(false), head, calc;
        return Engine.SplitCalculation(text, p => false, out head, out calc) ? build(true) : text;
    }
    // "Total: " + total (older Flowgorithm) joins; Len("abc") + 1 adds: only a quoted operand of a top-level + makes it a join
    static bool PlusLiteral(string s) {
        var cur = new StringBuilder(); bool q = false; int depth = 0; var ops = new List<string>();
        foreach (char ch in s) {
            if (ch == '"') q = !q;
            if (!q && (ch == '(' || ch == '[')) depth++; if (!q && (ch == ')' || ch == ']')) depth--;
            if (!q && depth == 0 && ch == '+') { ops.Add(cur.ToString().Trim()); cur.Length = 0; continue; }
            cur.Append(ch);
        }
        ops.Add(cur.ToString().Trim());
        return ops.Count > 1 && ops.Any(o => o.Length >= 2 && o[0] == '"' && o[o.Length - 1] == '"');
    }
    static List<string> SplitConcat(string s) {
        var list = new List<string>(); var cur = new StringBuilder(); bool q = false; int depth = 0;
        bool plusJoins = s.IndexOf('&') < 0 && PlusLiteral(s); // with & present, + is arithmetic // Flowgorithm also joins text with + ("Total: " + total)
        for (int i = 0; i < s.Length; i++) {
            char ch = s[i];
            if (ch == '"') q = !q;
            if (!q && (ch == '(' || ch == '[')) depth++;
            if (!q && (ch == ')' || ch == ']')) depth--;
            if (!q && ch == '&' && i + 1 < s.Length && s[i + 1] == '&') { cur.Append("&&"); i++; continue; } // "and", not a join
            if (!q && depth == 0 && (ch == '&' || (plusJoins && ch == '+'))) { list.Add(cur.ToString()); cur.Length = 0; continue; }
            cur.Append(ch);
        }
        list.Add(cur.ToString()); return list;
    }

    class Blk {
        public Box First;
        public List<KeyValuePair<Box, string>> Exits = new List<KeyValuePair<Box, string>>();
        public List<Box> Made = new List<Box>();
        public float Left, Right, Bottom;
        public void Absorb(Blk o) { Made.AddRange(o.Made); Left = Math.Min(Left, o.Left); Right = Math.Max(Right, o.Right); Bottom = Math.Max(Bottom, o.Bottom); }
        public void Shift(float dx) { foreach (var b in Made) b.X += dx; Left += dx; Right += dx; }
    }

    class FlowReader {
        public readonly Chart C = new Chart();
        readonly Dictionary<string, string> types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        const float Step = 110, Side = 44;
        int count;

        public IEnumerable<KeyValuePair<string, string>> Types { get { return types; } }
        readonly Dictionary<string, int> arrays = new Dictionary<string, int>();
        public readonly HashSet<string> textArrays = new HashSet<string>();
        public readonly HashSet<string> intArrays = new HashSet<string>();
        public readonly HashSet<string> boolArrays = new HashSet<string>(); // fixed-size Boolean arrays keep their type on import
        public readonly Dictionary<string, string> dynArrays = new Dictionary<string, string>();
        public IEnumerable<KeyValuePair<string, int>> Arrays { get { return arrays; } }
        Dictionary<string, XElement> funcs = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);
        // every name in the file: helper variables (for_end_1, ret_2, PlusOne_3_v) are numbered past the ones the program already uses
        readonly HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int fresh;
        public void NoteNames(XDocument doc) { foreach (var at in doc.Descendants().SelectMany(x => x.Attributes())) foreach (Match m in Regex.Matches(at.Value, @"[\p{L}_][\p{L}\p{Nd}_]*")) used.Add(m.Value); }
        string Fresh(string stem, bool prefix = false) { for (;;) { string n = stem + (++fresh) + (prefix ? "_" : ""); if (prefix ? !used.Any(u => u.StartsWith(n, StringComparison.OrdinalIgnoreCase)) : !used.Contains(n)) { used.Add(n); return n; } } }
        public void SetFunctions(IEnumerable<XElement> all) {
            foreach (var f in all) { string n = (string)f.Attribute("name") ?? ""; if (!string.Equals(n, "Main", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(n, @"^[\p{L}_][\p{L}\p{Nd}_]*$")) funcs[n] = f; }
        }

        // ---- user functions are inlined: parameters become assignments, locals get a name prefix, the result goes to a fresh variable
        // for i = a to b step s, as Flowgorithm runs it: i = a, then while i <= b (>= when counting down) { body; i = i + s }.
        // Flowgorithm works out b and s again on every pass (checked against Flowgorithm: n = n - 1 in the body ends the loop sooner).
        static List<XElement> ForAsWhile(XElement e) {
            string v = (string)e.Attribute("variable") ?? "i", start = (string)e.Attribute("start") ?? "0", end = (string)e.Attribute("end") ?? "0", step = (string)e.Attribute("step") ?? "1";
            bool dec = string.Equals((string)e.Attribute("direction"), "dec", StringComparison.OrdinalIgnoreCase);
            Func<string, string, XElement> assign = (name, expr) => new XElement("assign", new XAttribute("variable", name), new XAttribute("expression", expr));
            var body = new List<XElement>(LoopKids(e).Select(x => new XElement(x))); body.Add(assign(v, v + (dec ? " - " : " + ") + "(" + step + ")"));
            return new List<XElement> { assign(v, start), Loop("while", v + (dec ? " >= " : " <= ") + "(" + end + ")", body) };
        }
        public List<XElement> Expand(IEnumerable<XElement> stmts, int depth) {
            var res = new List<XElement>();
            foreach (var st in stmts) {
                string nm = st.Name.LocalName.ToLowerInvariant();
                if (nm == "assign" || nm == "output" || nm == "call") {
                    string ex = (string)st.Attribute("expression") ?? "";
                    if (nm == "call" && funcs.ContainsKey(ex.Trim())) ex = ex.Trim() + "()"; // "call AddNumbers" without parentheses
                    var pre = new List<XElement>();
                    if (funcs.Count > 0) ex = Hoist(ex, pre, depth, nm == "call");
                    res.AddRange(pre);
                    if (nm == "call" && ex.Length == 0) continue;
                    var c = new XElement(st); c.SetAttributeValue("expression", ex); res.Add(c);
                } else if (nm == "if") {
                    var c = new XElement(st.Name, st.Attributes());
                    var preIf = new List<XElement>();
                    if (funcs.Count > 0) { c.SetAttributeValue("expression", Hoist((string)st.Attribute("expression") ?? "", preIf, depth, false)); res.AddRange(preIf); }
                    foreach (var part in st.Elements()) { var q = new XElement(part.Name, part.Attributes()); q.Add(Expand(part.Elements(), depth)); c.Add(q); }
                    res.Add(c);
                } else if (nm == "for") res.AddRange(Expand(ForAsWhile(st), depth)); // a call in its start, end or step is then inlined like any other
                else if (nm == "while" || nm == "do") {
                    var c = new XElement(st.Name, st.Attributes()); var kids = Expand(LoopKids(st), depth);
                    if (funcs.Count > 0 && nm != "for" && Regex.IsMatch((string)st.Attribute("expression") ?? "", @"[\p{L}_]\s*\(")) {
                        // the condition calls a user function: evaluate it before the loop and again at the end of every pass
                        var first = new List<XElement>(); string cond = Hoist((string)st.Attribute("expression") ?? "", first, depth, false);
                        if (nm == "while") res.AddRange(first);
                        c.SetAttributeValue("expression", cond); kids.AddRange(first.Select(x => new XElement(x)));
                    }
                    c.Add(kids); res.Add(c);
                } else res.Add(st);
            }
            return res;
        }
        static List<string> SplitArgs(string a) {
            var list = new List<string>(); int d = 0; char q = '\0'; var cur = new StringBuilder();
            foreach (char ch in a) {
                if ((ch == '"' || ch == '\'') && (q == '\0' || q == ch)) q = q == '\0' ? ch : '\0';
                if (q == '\0') { if (ch == '(' || ch == '[') d++; else if (ch == ')' || ch == ']') d--; else if (ch == ',' && d == 0) { list.Add(cur.ToString().Trim()); cur.Clear(); continue; } }
                cur.Append(ch);
            }
            if (cur.ToString().Trim().Length > 0 || list.Count > 0) list.Add(cur.ToString().Trim());
            return list;
        }
        string Hoist(string ex, List<XElement> pre, int depth, bool wholeCall) {
            for (int guard = 0; guard < 50; guard++) {
                int at = -1, endAt = -1; string fn = null; List<string> args = null; char q = '\0';
                for (int i = 0; i < ex.Length && at < 0; i++) {
                    char ch = ex[i];
                    if ((ch == '"' || ch == '\'') && (q == '\0' || q == ch)) { q = q == '\0' ? ch : '\0'; continue; }
                    if (q != '\0' || !(char.IsLetter(ch) || ch == '_') || (i > 0 && (char.IsLetterOrDigit(ex[i - 1]) || ex[i - 1] == '_'))) continue;
                    int j = i; while (j < ex.Length && (char.IsLetterOrDigit(ex[j]) || ex[j] == '_')) j++;
                    string id = ex.Substring(i, j - i); int k = j; while (k < ex.Length && ex[k] == ' ') k++;
                    if (!funcs.ContainsKey(id) || k >= ex.Length || ex[k] != '(') { i = j - 1; continue; }
                    int d = 0, m = k; char q2 = '\0';
                    for (; m < ex.Length; m++) { char c2 = ex[m]; if ((c2 == '"' || c2 == '\'') && (q2 == '\0' || q2 == c2)) q2 = q2 == '\0' ? c2 : '\0'; if (q2 != '\0') continue; if (c2 == '(') d++; else if (c2 == ')' && --d == 0) break; }
                    if (m >= ex.Length) throw Bad("Flowgorithm işlev çağrısında kapanış parantezi eksik: " + ex);
                    at = i; endAt = m + 1; fn = id; args = SplitArgs(ex.Substring(k + 1, m - k - 1));
                }
                if (at < 0) return ex;
                string res = Inline(funcs[fn], args, pre, depth + 1);
                if (wholeCall && at == 0 && ex.Substring(endAt).Trim().Length == 0) return "";
                ex = ex.Substring(0, at) + (res ?? "0") + ex.Substring(endAt);
            }
            throw Bad("Flowgorithm ifadesinde çok fazla işlev çağrısı var.");
        }
        readonly HashSet<string> inlining = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string Inline(XElement f, List<string> args, List<XElement> pre, int depth) {
            if (depth > 40) throw Bad("Flowgorithm işlevleri çok iç içe (40 düzeyden fazla).");
            string fname = (string)f.Attribute("name"), retVar = ((string)f.Attribute("variable") ?? "").Trim();
            string prefix = Fresh(fname + "_", true);
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var parms = f.Element("parameters") == null ? new List<XElement>() : f.Element("parameters").Elements("parameter").ToList();
            for (int i = 0; i < parms.Count; i++) {
                string pn = (string)parms[i].Attribute("name") ?? ""; string arg = i < args.Count ? args[i] : "0";
                if (funcs.Count > 0) arg = Hoist(arg, pre, depth, false); // PlusOne(PlusOne(2)): the inner call runs first
                if (string.Equals((string)parms[i].Attribute("array"), "True", StringComparison.OrdinalIgnoreCase)) { map[pn] = arg; continue; }
                map[pn] = prefix + pn; Declare(new XElement("declare", new XAttribute("name", prefix + pn), new XAttribute("type", (string)parms[i].Attribute("type") ?? "Real")));
                pre.Add(new XElement("assign", new XAttribute("variable", prefix + pn), new XAttribute("expression", arg)));
            }
            var body = f.Element("body") == null ? new XElement[0] : f.Element("body").Elements().Select(x => new XElement(x)).ToArray();
            foreach (var d in body.SelectMany(x => x.DescendantsAndSelf("declare")))
                foreach (var part in (((string)d.Attribute("name")) ?? (string)d.Attribute("variables") ?? "").Split(',')) { string t = part.Trim(); if (t.Length > 0 && !map.ContainsKey(t)) map[t] = prefix + t; }
            if (retVar.Length > 0 && !map.ContainsKey(retVar)) map[retVar] = prefix + retVar;
            foreach (var el in body.SelectMany(x => x.DescendantsAndSelf())) {
                foreach (string an in new[] { "expression", "variable", "name", "variables", "start", "end", "step" }) {
                    var at = el.Attribute(an); if (at == null) continue;
                    if ((an == "name" || an == "variables") && el.Name.LocalName != "declare") continue;
                    if (an == "name" || an == "variables") { at.Value = string.Join(",", at.Value.Split(',').Select(x => { string t = x.Trim(); return map.ContainsKey(t) ? map[t] : t; })); continue; }
                    at.Value = RenameIds(at.Value, map);
                }
            }
            foreach (var d in body.SelectMany(x => x.DescendantsAndSelf("declare")).ToList()) Declare(d);
            // recursion is a function whose body is being written calling itself again (f -> g -> f too); Add(Add(Add(1,1),1),1) is not
            if (!inlining.Add(fname ?? "")) throw Bad("Flowgorithm işlevi \"" + fname + "\" kendini çağırıyor (özyineleme desteklenmiyor).");
            List<XElement> expanded; try { expanded = Expand(body.Where(b => b.Name.LocalName != "declare"), depth); } finally { inlining.Remove(fname ?? ""); }
            pre.AddRange(expanded);
            if (retVar.Length == 0) return null;
            string rv = Fresh("ret_");
            Declare(new XElement("declare", new XAttribute("name", rv), new XAttribute("type", (string)f.Attribute("type") ?? "Real")));
            pre.Add(new XElement("assign", new XAttribute("variable", rv), new XAttribute("expression", map[retVar])));
            return rv;
        }
        static string RenameIds(string ex, Dictionary<string, string> map) {
            var sb = new StringBuilder(); var parts = Regex.Split(ex ?? "", "(\"[^\"]*\")");
            foreach (var p in parts) {
                if (p.Length > 0 && p[0] == '"') { sb.Append(p); continue; }
                sb.Append(Regex.Replace(p, @"(?<![\p{L}\p{Nd}_])[\p{L}_][\p{L}\p{Nd}_]*", m => map.ContainsKey(m.Value) ? map[m.Value] : m.Value));
            }
            return sb.ToString();
        }
        public void Declare(XElement e) {
            // Flowgorithm allows "a,b,c" in one declaration; arrays have no counterpart here and are skipped.
            if (string.Equals((string)e.Attribute("array"), "True", StringComparison.OrdinalIgnoreCase)) {
                string type = ((string)e.Attribute("type") ?? "").Trim(); int size;
                bool fixedSize = int.TryParse(((string)e.Attribute("size") ?? "").Trim(), out size) && size > 0 && size <= 10000;
                foreach (var part in (((string)e.Attribute("name")) ?? (string)e.Attribute("variables") ?? "").Split(',')) { // "A, B" declares two arrays
                    string nm = part.Trim(); if (!Regex.IsMatch(nm, @"^[\p{L}_][\p{L}\p{Nd}_]*$")) continue;
                    if (fixedSize) arrays[nm] = size; else dynArrays[nm] = type; // size="n": created while running
                    if (string.Equals(type, "String", StringComparison.OrdinalIgnoreCase)) textArrays.Add(nm);
                    if (string.Equals(type, "Integer", StringComparison.OrdinalIgnoreCase)) intArrays.Add(nm); if (string.Equals(type, "Boolean", StringComparison.OrdinalIgnoreCase)) boolArrays.Add(nm);
                }
                return;
            }
            var names = (((string)e.Attribute("name")) ?? (string)e.Attribute("variables") ?? "").Split(',');
            var kinds = ((string)e.Attribute("type") ?? "Real").Split(','); // 2.x files list one type per name
            for (int i = 0; i < names.Length; i++) {
                string part = names[i].Trim();
                if (Regex.IsMatch(part, @"^[\p{L}_][\p{L}\p{Nd}_]*$")) types[part] = (kinds.Length == names.Length ? kinds[i] : kinds[0]).Trim();
            }
        }

        Blk One(Box b) {
            var r = b.Bounds(); var k = new Blk { First = b, Left = r.Left, Right = r.Right, Bottom = r.Bottom };
            k.Made.Add(b); k.Exits.Add(new KeyValuePair<Box, string>(b, "")); return k;
        }
        Box Add(Shape s, float x, float y, string label, string rule) {
            if (++count > 5000) throw Bad("Flowgorithm dosyası çok büyük.");
            var b = C.Add(s, x, y, (label ?? "").Replace("\r\n", "\n").Replace("\r", "\n")); b.Rule = (rule ?? "").Replace("\r\n", "\n").Replace("\r", "\n"); return b;
        }
        void Connect(List<KeyValuePair<Box, string>> tails, Box to) { foreach (var t in tails) C.Link(t.Key, to, t.Value); }
        static XElement Loop(string kind, string expression, List<XElement> items) { return new XElement(kind, new XAttribute("expression", expression), items); }
        static IEnumerable<XElement> LoopKids(XElement e) { var b = e.Element("body"); return b != null ? b.Elements() : e.Elements(); }
        static IEnumerable<XElement> Kids(XElement e, string name) { var n = e == null ? null : e.Element(name); return n == null ? new XElement[0] : n.Elements(); }

        public Blk Build(IEnumerable<XElement> stmts, float cx, float y) {
            var r = new Blk { Left = cx, Right = cx, Bottom = y - Step }; List<KeyValuePair<Box, string>> tails = null; float cy = y;
            foreach (var st in stmts) {
                var piece = Stmt(st, cx, cy);
                if (piece == null || piece.First == null) continue;
                if (r.First == null) { r.First = piece.First; r.Left = piece.Left; r.Right = piece.Right; r.Bottom = piece.Bottom; r.Made.AddRange(piece.Made); }
                else { Connect(tails, piece.First); r.Absorb(piece); }
                tails = piece.Exits; cy = piece.Bottom + Step - 4;
            }
            if (tails != null) r.Exits = tails;
            return r;
        }

        Blk Stmt(XElement e, float cx, float y) {
            string name = e.Name.LocalName.ToLowerInvariant();
            switch (name) {
                case "declare": {
                    Declare(e); return SizedArray(e, cx, y); }
                case "assign": {
                    string v = (string)e.Attribute("variable") ?? "", ex = FromFlowExpr((string)e.Attribute("expression"));
                    string text = v + " = " + ex; return One(Add(Shape.Process, cx, y, text, text)); }
                case "input": {
                    string v = (string)e.Attribute("variable") ?? "sayi"; string t; types.TryGetValue(v, out t);
                    if (t == null && v.IndexOf('[') > 0 && textArrays.Contains(v.Substring(0, v.IndexOf('[')).Trim())) t = "String"; // element of a text array
                    var b = Add(Shape.Data, cx, y, v + " değerini gir", v);
                    if (string.Equals(t, "String", StringComparison.OrdinalIgnoreCase)) b.ActionId = "text";
                    else if (string.Equals(t, "Integer", StringComparison.OrdinalIgnoreCase)) b.ActionId = "integer";
                    return One(b); }
                case "output": {
                    string text = FromFlowOutput((string)e.Attribute("expression")); return One(Add(Shape.Display, cx, y, text, text)); }
                case "call": return One(Add(Shape.Subprocess, cx, y, (string)e.Attribute("expression") ?? "Çağrı", ""));
                case "comment": return One(Add(Shape.Note, cx, y, (string)e.Attribute("text") ?? "", ""));
                case "if": return IfBlock(e, cx, y);
                case "while": return WhileBlock(e, cx, y);
                case "do": return DoBlock(e, cx, y);
                case "for": return ForBlock(e, cx, y);
                default: return One(Add(Shape.Note, cx, y, "Desteklenmeyen adım: " + e.Name.LocalName, ""));
            }
        }

        // An array whose size is an expression (size="n") is made here, where the program declares it: writing its last
        // element creates it in the runner, so Size(a) gives n.
        Blk SizedArray(XElement e, float cx, float y) {
            if (!string.Equals((string)e.Attribute("array"), "True", StringComparison.OrdinalIgnoreCase)) return null;
            string size = ((string)e.Attribute("size") ?? "").Trim(); int fixedSize;
            if (size.Length == 0 || int.TryParse(size, out fixedSize)) return null;
            string type = ((string)e.Attribute("type") ?? "").Trim(); var rules = new List<string>();
            foreach (var part in (((string)e.Attribute("name")) ?? (string)e.Attribute("variables") ?? "").Split(',')) {
                string nm = part.Trim(); if (!Regex.IsMatch(nm, @"^[\p{L}_][\p{L}\p{Nd}_]*$")) continue;
                rules.Add(nm + "[(" + FromFlowExpr(size) + ") - 1] = " + (string.Equals(type, "String", StringComparison.OrdinalIgnoreCase) ? "\"\"" : "0"));
            }
            if (rules.Count == 0) return null;
            string rule = string.Join("; ", rules);
            return One(Add(Shape.Process, cx, y, rule, rule));
        }

        Blk IfBlock(XElement e, float cx, float y) {
            string cond = FromFlowExpr((string)e.Attribute("expression"));
            var d = Add(Shape.Decision, cx, y, cond, cond); var dr = d.Bounds();
            var thenB = Build(Kids(e, "then"), cx, y + Step + 20); var elseB = Build(Kids(e, "else"), cx, y + Step + 20);
            if (thenB.First != null && elseB.First != null) { thenB.Shift(-(thenB.Right - cx) - Side); elseB.Shift((cx - elseB.Left) + Side); }
            else if (thenB.First != null) thenB.Shift(-(thenB.Right - cx) - Side);
            else if (elseB.First != null) elseB.Shift((cx - elseB.Left) + Side);
            var r = new Blk { First = d, Left = Math.Min(dr.Left, Math.Min(thenB.First != null ? thenB.Left : dr.Left, elseB.First != null ? elseB.Left : dr.Left)), Right = Math.Max(dr.Right, Math.Max(thenB.First != null ? thenB.Right : dr.Right, elseB.First != null ? elseB.Right : dr.Right)), Bottom = dr.Bottom };
            r.Made.Add(d);
            if (thenB.First != null) { C.Link(d, thenB.First, "Evet"); r.Exits.AddRange(thenB.Exits); r.Made.AddRange(thenB.Made); r.Bottom = Math.Max(r.Bottom, thenB.Bottom); }
            else r.Exits.Add(new KeyValuePair<Box, string>(d, "Evet"));
            if (elseB.First != null) { C.Link(d, elseB.First, "Hayır"); r.Exits.AddRange(elseB.Exits); r.Made.AddRange(elseB.Made); r.Bottom = Math.Max(r.Bottom, elseB.Bottom); }
            else r.Exits.Add(new KeyValuePair<Box, string>(d, "Hayır"));
            return r;
        }

        Blk WhileBlock(XElement e, float cx, float y) {
            string cond = FromFlowExpr((string)e.Attribute("expression"));
            var d = Add(Shape.Decision, cx, y, cond, cond); var dr = d.Bounds();
            var body = Build(LoopKids(e), cx, y + Step + 20);
            if (body.First == null) { var n = Add(Shape.Note, cx, y + Step + 20, "Boş döngü gövdesi", ""); body = One(n); }
            body.Shift((cx - body.Left) + Side + 16);
            C.Link(d, body.First, "Evet"); Connect(body.Exits, d);
            var r = new Blk { First = d, Left = dr.Left, Right = Math.Max(dr.Right, body.Right), Bottom = Math.Max(dr.Bottom, body.Bottom) };
            r.Made.Add(d); r.Made.AddRange(body.Made); r.Exits.Add(new KeyValuePair<Box, string>(d, "Hayır"));
            return r;
        }

        Blk DoBlock(XElement e, float cx, float y) {
            string cond = FromFlowExpr((string)e.Attribute("expression"));
            var body = Build(LoopKids(e), cx, y);
            if (body.First == null) body = One(Add(Shape.Note, cx, y, "Boş döngü gövdesi", ""));
            var d = Add(Shape.Decision, cx, body.Bottom + 90, cond, cond); var dr = d.Bounds();
            Connect(body.Exits, d); C.Link(d, body.First, "Evet");
            var r = new Blk { First = body.First, Left = Math.Min(body.Left, dr.Left), Right = Math.Max(body.Right, dr.Right), Bottom = dr.Bottom };
            r.Made.AddRange(body.Made); r.Made.Add(d); r.Exits.Add(new KeyValuePair<Box, string>(d, "Hayır"));
            return r;
        }

        Blk ForBlock(XElement e, float cx, float y) { return Build(ForAsWhile(e), cx, y); }
    }

    public static Chart ReadFprg(Stream s) {
        var doc = LoadXml(s, "Flowgorithm");
        if (doc.Root == null || doc.Root.Name.LocalName != "flowgorithm") throw Bad("Bu dosya bir Flowgorithm (.fprg) dosyası değil.");
        var functions = doc.Root.Elements("function").ToList();
        var main = functions.FirstOrDefault(f => string.Equals((string)f.Attribute("name"), "Main", StringComparison.OrdinalIgnoreCase)) ?? functions.FirstOrDefault();
        // Flowgorithm 1.x/2.x files keep the program in <main> with the statements directly inside.
        var oldMain = doc.Root.Element("main");
        if (main == null && oldMain != null) main = new XElement("function", new XAttribute("name", "Main"), new XElement("body", oldMain.Elements()));
        if (main == null) throw Bad("Flowgorithm dosyasında fonksiyon bulunamadı.");
        var r = new FlowReader();
        r.NoteNames(doc);
        r.SetFunctions(functions);
        var stmts = r.Expand(main.Element("body") == null ? new XElement[0] : main.Element("body").Elements(), 0).ToArray();
        // declarations first so input types are known when the steps are built
        foreach (var d in stmts.Where(x => x.Name.LocalName == "declare")) r.Declare(d);
        var c = r.C;
        var start = c.Add(Shape.Start, 0, 0, Style.Bilingual(Shape.Start));
        var init = new List<string>();
        foreach (var kv in r.Types) {
            string t = (kv.Value ?? "").Trim();
            if (string.Equals(t, "String", StringComparison.OrdinalIgnoreCase)) init.Add(kv.Key + "=\"\"");
            else if (string.Equals(t, "Integer", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "Boolean", StringComparison.OrdinalIgnoreCase)) init.Add(kv.Key + ":" + (char.ToUpperInvariant(t[0]) + t.Substring(1).ToLowerInvariant()));
            else init.Add(kv.Key);
        }
        foreach (var a in r.dynArrays) { string t = a.Value ?? ""; if (string.Equals(t, "Integer", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "Boolean", StringComparison.OrdinalIgnoreCase)) init.Add(a.Key + "[]:" + char.ToUpperInvariant(t[0]) + t.Substring(1).ToLowerInvariant()); else if (string.Equals(t, "String", StringComparison.OrdinalIgnoreCase)) init.Add(a.Key + "[]=\"\""); }
        foreach (var a in r.Arrays) init.Add(a.Key + "[" + a.Value + "]" + (r.intArrays.Contains(a.Key) ? ":Integer" : r.boolArrays.Contains(a.Key) ? ":Boolean" : "") + (r.textArrays.Contains(a.Key) ? "=\"\"" : ""));
        start.Settings = string.Join(";", init);
        var block = r.Build(stmts, 0, 112);
        var end = c.Add(Shape.End, 0, block.First == null ? 112 : block.Bottom + 88, Style.Bilingual(Shape.End));
        if (block.First == null) c.Link(start, end, "");
        else { c.Link(start, block.First, ""); foreach (var t in block.Exits) c.Link(t.Key, end, t.Value); }
        c.OrthogonalArrows = true;
        return c;
    }
}
}
