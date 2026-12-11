using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

[assembly:AssemblyTitle("flowchartmakerots")]
[assembly:AssemblyProduct("flowchartmakerots")]
[assembly:AssemblyDescription("Türkçe akış şeması düzenleyicisi")]
[assembly:AssemblyVersion("3.1.0.0")]

namespace Akis {
class Editor:Form {
    readonly Board board=new Board();
    readonly Button undo,redo,connect,erase;
    readonly ToolStripMenuItem exportPng,exportSvg,exportExe,exportJson,exportDrawio,exportFprg;
    readonly Label title,counts,guide,zoom;
    readonly ToolTip tips=new ToolTip();
    string file;
    string untitled="Tek mi, çift mi?";
    bool dirty;
    static Color Dark=Color.FromArgb(28,49,51), Light=Color.FromArgb(239,242,252);
    static Chart clip;

    // a saved file keeps \n only, and a text box breaks the line only at \r\n
    static string Same(string s){return (s??"").Replace("\r\n","\n");}
    static string Lines(string s){return System.Text.RegularExpressions.Regex.Replace(s??"","\r?\n","\r\n");}
    static Label Caption(string text,int size,bool bold,Color color){
        return new Label{Text=text,AutoSize=false,Font=Style.Font(size,bold),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    }
    Button ButtonFor(string text,Action action,int width,Color bg,Color fg,string tip){
        var b=new Button{Text=text,Width=width,Height=34,FlatStyle=FlatStyle.Flat,BackColor=bg,ForeColor=fg,Font=Style.Font(13,true),Cursor=Cursors.Hand,UseVisualStyleBackColor=false,Margin=new Padding(3,0,3,0)};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.BorderColor=bg;b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(bg,0.12f);b.FlatAppearance.MouseDownBackColor=ControlPaint.Dark(bg,0.08f);b.Click+=(s,e)=>action();tips.SetToolTip(b,tip);return b;
    }
    static void Put(Control parent,Control child,int x,int y,int w,int h){child.SetBounds(x,y,w,h);parent.Controls.Add(child);}
    static Image Glyph(Shape shape){
        var img=new Bitmap(38,26);
        using(var g=Graphics.FromImage(img)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            SizeF s=Style.Size(shape);
            float k=Math.Min(30f/s.Width,17f/s.Height),w=s.Width*k,h=s.Height*k;
            var r=new RectangleF((38-w)/2,(26-h)/2,w,h);
            using(var p=Style.Path(shape,r))using(var fill=new SolidBrush(Style.Fill[(int)shape]))using(var pen=new Pen(Style.Line[(int)shape],1.4f)){
                g.FillPath(fill,p);g.DrawPath(pen,p);Style.Detail(g,pen,shape,r);
            }
        }
        return img;
    }
    static ToolStripMenuItem Item(string text,EventHandler h){return new ToolStripMenuItem(text,null,h);}
    static ToolStripMenuItem Item(string text,EventHandler h,Keys keys){return new ToolStripMenuItem(text,null,h,keys.ToString());}

    public Editor(string initial){
        Text="flowchartmakerots";Font=Style.Font(14);BackColor=Color.White;
        Icon=Program.WindowIcon;StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;MinimumSize=new Size(1120,660);AllowDrop=true;
        var screen=Screen.PrimaryScreen.WorkingArea;
        ClientSize=new Size(Math.Min(1240,screen.Width-32),Math.Min(790,screen.Height-58));

        var top=new Panel{Dock=DockStyle.Top,Height=68,BackColor=Dark};
        var brand=Caption("flowchartmakerots",21,true,Color.White);Put(top,brand,17,6,245,28);
        Put(top,Caption("Made by Osman Tuğra Şeker",12,false,Color.FromArgb(205,224,220)),18,34,244,18);
        var files=new FlowLayoutPanel{Dock=DockStyle.Right,Width=390,Padding=new Padding(0,14,0,0),WrapContents=false};
        files.Controls.Add(ButtonFor("▶  Çalıştır",()=>RunChart(true,false),95,Color.FromArgb(133,239,208),Dark,"Şemayı çalıştır (F5)"));
        files.Controls.Add(ButtonFor("Adım adım",()=>RunChart(false,false),92,Color.FromArgb(52,78,78),Color.White,"Birer adım ilerle (F10)"));

        var menu=new ContextMenuStrip();
        menu.Items.Add(Item("Yeni şema   Ctrl+N",(s,e)=>NewChart()));
        menu.Items.Add(Item("Şema aç / içe aktar…   Ctrl+O",(s,e)=>OpenDialog()));
        menu.Items.Add(Item("Kaydet   Ctrl+S",(s,e)=>Save(false)));
        menu.Items.Add(Item("Farklı kaydet…",(s,e)=>Save(true)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("Test senaryoları…",(s,e)=>LessonExamples.TestDialog(this,board.Doc)));
        menu.Items.Add(new ToolStripSeparator());
        exportPng=Item("PNG olarak aktar…",(s,e)=>ExportPng());
        exportSvg=Item("SVG olarak aktar…",(s,e)=>ExportSvg());
        exportExe=Item("EXE olarak aktar…",(s,e)=>ExportExe());exportJson=Item("JSON olarak aktar…",(s,e)=>ExportFormat("JSON dosyası (*.json)|*.json","json","JSON"));
        exportDrawio=Item("draw.io olarak aktar…",(s,e)=>ExportFormat("draw.io çizimi (*.drawio)|*.drawio","drawio","draw.io"));
        exportFprg=Item("Flowgorithm (.fprg) olarak aktar…",(s,e)=>ExportFormat("Flowgorithm dosyası (*.fprg)|*.fprg","fprg","Flowgorithm"));
        menu.Items.Add(exportExe);menu.Items.Add(exportPng);menu.Items.Add(exportSvg);menu.Items.Add(exportJson);menu.Items.Add(exportDrawio);menu.Items.Add(exportFprg);
        menu.Items.Add(Item("Yazdır…   Ctrl+P",(s,e)=>Print()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("Çıkış",(s,e)=>Close()));
        var fileMenu=ButtonFor("Dosya ▾",delegate{},78,Dark,Color.White,"Dosya işlemleri");
        fileMenu.Click+=(s,e)=>menu.Show(fileMenu,new Point(0,fileMenu.Height));
        files.Controls.Add(fileMenu);
        files.Controls.Add(ButtonFor("Kaydet",()=>Save(false),84,Color.FromArgb(52,78,78),Color.White,"Şemayı kaydet (Ctrl+S)"));
        top.Controls.Add(files);

        var bottom=new Panel{Dock=DockStyle.Bottom,Height=34,BackColor=Color.FromArgb(234,238,250)};
        guide=Caption("",12,false,Style.Muted);guide.Dock=DockStyle.Fill;guide.Padding=new Padding(14,0,0,0);
        counts=Caption("",12,true,Style.Muted);counts.Width=176;counts.Dock=DockStyle.Right;counts.TextAlign=ContentAlignment.MiddleCenter;
        bottom.Controls.Add(guide);bottom.Controls.Add(counts);

        var rail=new Panel{Dock=DockStyle.Left,Width=220,BackColor=Color.FromArgb(248,249,255)};
        var side=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.FromArgb(248,249,255)};
        var links=new Panel{Dock=DockStyle.Bottom,Height=84,BackColor=Color.FromArgb(248,249,255)};rail.Controls.Add(side);rail.Controls.Add(links);
        Put(side,Caption("Şekiller",16,true,Style.Ink),16,12,180,26);
        var palette=new[]{Shape.Start,Shape.End,Shape.Process,Shape.Decision,Shape.Data,Shape.ManualInput,Shape.Display,Shape.Document,Shape.Database,Shape.Preparation,Shape.Subprocess,Shape.Delay,Shape.Connector,Shape.ManualWork,Shape.OffPage,Shape.Note,Shape.Loop,Shape.Function,Shape.Window};
        var favorites=new List<Shape>();
        string favoritesPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"flowchartmakerots","favorites.txt");
        try { if(File.Exists(favoritesPath)) foreach(string name in File.ReadAllLines(favoritesPath)){Shape kind;if(Enum.TryParse<Shape>(name,out kind) && palette.Contains(kind) && !favorites.Contains(kind))favorites.Add(kind);} } catch(IOException){} catch(UnauthorizedAccessException){}
        var rows=new Dictionary<Shape,Panel>();
        var stars=new Dictionary<Shape,Button>();
        Action arrange=delegate {
            int scrollY=-side.AutoScrollPosition.Y;
            side.AutoScrollPosition=Point.Empty;
            int row=0;
            foreach(Shape kind in favorites.Concat(palette.Where(k=>!favorites.Contains(k)))){
                rows[kind].Top=48+row++*48;
                stars[kind].Text=favorites.Contains(kind)?"★":"☆";
                stars[kind].ForeColor=favorites.Contains(kind)?Color.FromArgb(190,125,0):Style.Muted;
            }
            side.AutoScrollMinSize=new Size(0,48+palette.Length*48+8);
            side.AutoScrollPosition=new Point(0,scrollY);
        };
        foreach(Shape k in palette){
            Shape kind=k;
            var row=new Panel{BackColor=Light};
            var button=ButtonFor(Style.Bilingual(kind),()=>{board.Add(kind);EditLabel();board.Focus();},147,Light,Style.Ink,"Şemaya ekle");
            button.Image=Glyph(kind);button.ImageAlign=ContentAlignment.MiddleLeft;button.TextAlign=ContentAlignment.MiddleLeft;
            button.TextImageRelation=TextImageRelation.ImageBeforeText;button.Padding=new Padding(3,0,0,0);
            var star=ButtonFor("☆",delegate{},30,Light,Style.Muted,"Favorilere ekle veya çıkar");
            star.Font=Style.Font(20,true);
            star.Click+=(sender,args)=>{
                if(favorites.Contains(kind))favorites.Remove(kind);else favorites.Add(kind);
                try{Directory.CreateDirectory(Path.GetDirectoryName(favoritesPath));File.WriteAllLines(favoritesPath,favorites.Select(x=>x.ToString()).ToArray());}catch(IOException){}catch(UnauthorizedAccessException){}
                arrange();
            };
            Put(row,button,0,0,148,45);Put(row,star,149,0,34,45);
            Put(side,row,15,48,183,45);rows[kind]=row;stars[kind]=star;
        }
        arrange();
        Put(links,Caption("Bağlantılar",16,true,Style.Ink),16,4,180,24);
        connect=ButtonFor("Okla bağla",()=>{board.LinkMode(!board.Linking);board.Focus();},166,Light,Style.Ink,"İlk şekle, sonra hedef şekle tıkla (B)");
        erase=ButtonFor("Ok sil",()=>{board.EraseMode();board.Focus();},183,Light,Style.Ink,"Silmek istediğin oka veya şekle tıkla");
        Put(links,connect,15,35,89,34);Put(links,erase,109,35,89,34);


        var body=new Panel{Dock=DockStyle.Fill,Padding=new Padding(1,0,0,0),BackColor=Color.FromArgb(216,224,244)};
        var tools=new Panel{Dock=DockStyle.Top,Height=54,BackColor=Color.White};
        title=Caption("",16,true,Style.Ink);title.Dock=DockStyle.Fill;title.Padding=new Padding(15,0,0,0);
        var rightTools=new FlowLayoutPanel{Dock=DockStyle.Right,Width=244,WrapContents=false,Padding=new Padding(0,10,0,0)};
        var alignMenu=new ContextMenuStrip();
        alignMenu.Items.Add(Item("Sola hizala",(s,e)=>Align("left")));
        alignMenu.Items.Add(Item("Yatay orta",(s,e)=>Align("hcenter")));
        alignMenu.Items.Add(Item("Sağa hizala",(s,e)=>Align("right")));
        alignMenu.Items.Add(new ToolStripSeparator());
        alignMenu.Items.Add(Item("Üste hizala",(s,e)=>Align("top")));
        alignMenu.Items.Add(Item("Dikey orta",(s,e)=>Align("vcenter")));
        alignMenu.Items.Add(Item("Alta hizala",(s,e)=>Align("bottom")));
        alignMenu.Items.Add(new ToolStripSeparator());
        alignMenu.Items.Add(Item("Yatayda eşit aralık",(s,e)=>Distribute(true)));
        alignMenu.Items.Add(Item("Dikeyde eşit aralık",(s,e)=>Distribute(false)));
        alignMenu.Items.Add(new ToolStripSeparator());
        alignMenu.Items.Add(Item("Otomatik düzenle",(s,e)=>AutoLayout()));
        var alignButton=ButtonFor("Hizala ▾",delegate{},76,Light,Style.Ink,"Hizala ve dağıt");
        alignButton.Click+=(s,e)=>alignMenu.Show(alignButton,new Point(0,alignButton.Height));
        rightTools.Controls.Add(alignButton);
        var viewMenu=new ContextMenuStrip();
        var gridItem=new ToolStripMenuItem("Nokta ızgarası",null,(s,e)=>{ToggleGrid();RefreshState();});
        gridItem.CheckOnClick=false;gridItem.Checked=board.ShowGrid;
        var orthoItem=new ToolStripMenuItem("Köşeli oklar",null,(s,e)=>{board.Modify(()=>board.Ortho=!board.Ortho);});
        orthoItem.CheckOnClick=false;orthoItem.Checked=board.Ortho;
        viewMenu.Items.Add(gridItem);viewMenu.Items.Add(orthoItem);
        viewMenu.Items.Add(new ToolStripSeparator());
        viewMenu.Items.Add(Item("Sorunları denetle",(s,e)=>Audit()));
        viewMenu.Opening+=(s,e)=>{gridItem.Checked=board.ShowGrid;orthoItem.Checked=board.Ortho;};
        var viewButton=ButtonFor("Görünüm ▾",delegate{},98,Light,Style.Ink,"Izgara, ok biçimi, denetim");
        viewButton.Click+=(s,e)=>viewMenu.Show(viewButton,new Point(0,viewButton.Height));
        rightTools.Controls.Add(viewButton);
        var leftTools=new FlowLayoutPanel{Dock=DockStyle.Left,Width=264,WrapContents=false,Padding=new Padding(9,10,0,0)};
        undo=ButtonFor("↶",()=>board.History(true),32,Light,Style.Ink,"Geri al (Ctrl+Z)");
        redo=ButtonFor("↷",()=>board.History(false),32,Light,Style.Ink,"Yinele (Ctrl+Y)");
        zoom=Caption("",13,true,Style.Ink);zoom.Size=new Size(44,34);zoom.Margin=Padding.Empty;zoom.TextAlign=ContentAlignment.MiddleCenter;
        leftTools.Controls.Add(undo);leftTools.Controls.Add(redo);
        leftTools.Controls.Add(ButtonFor("−",()=>ZoomBy(1/1.2f),28,Light,Style.Ink,"Uzaklaştır"));
        leftTools.Controls.Add(zoom);
        leftTools.Controls.Add(ButtonFor("+",()=>ZoomBy(1.2f),28,Light,Style.Ink,"Yakınlaştır"));
        leftTools.Controls.Add(ButtonFor("Sığdır",board.Fit,58,Light,Style.Ink,"Tüm şemayı göster"));
        tools.Controls.Add(title);tools.Controls.Add(rightTools);tools.Controls.Add(leftTools);

        board.Dock=DockStyle.Fill;body.Controls.Add(board);body.Controls.Add(tools);
        Controls.Add(body);Controls.Add(rail);Controls.Add(bottom);Controls.Add(top);

        var context=new ContextMenuStrip();
        context.Items.Add(Item("Düzenle   F2",(s,e)=>EditLabel()));
        context.Items.Add(Item("Kopyala   Ctrl+C",(s,e)=>Copy()));
        context.Items.Add(Item("Çoğalt   Ctrl+D",(s,e)=>board.Duplicate()));
        context.Items.Add(Item("Sil   Delete",(s,e)=>board.Remove()));
        context.Items.Add(new ToolStripSeparator());
        var fillMenu=new ToolStripMenuItem("Dolgu rengi");
        foreach(Color c in Style.Swatches){Color col=c;fillMenu.DropDownItems.Add(new ToolStripMenuItem(ColorLabel(col),Swatch(col),(s,e)=>ApplyFill(col)));}
        fillMenu.DropDownItems.Add(new ToolStripSeparator());
        fillMenu.DropDownItems.Add(Item("Varsayılan",(s,e)=>ResetFill()));
        var strokeMenu=new ToolStripMenuItem("Çizgi rengi");
        foreach(Color c in Style.InkSwatches){Color col=c;strokeMenu.DropDownItems.Add(new ToolStripMenuItem(ColorLabel(col),Swatch(col),(s,e)=>ApplyStroke(col)));}
        strokeMenu.DropDownItems.Add(new ToolStripSeparator());
        strokeMenu.DropDownItems.Add(Item("Varsayılan",(s,e)=>ResetStroke()));
        var fontMenu=new ToolStripMenuItem("Yazı boyutu");
        foreach(float f in new float[]{11,13,15,17,20,24}){float size=f;fontMenu.DropDownItems.Add(Item(((int)size).ToString(),(s,e)=>ApplyFont(size)));}
        fontMenu.DropDownItems.Add(new ToolStripSeparator());
        fontMenu.DropDownItems.Add(Item("Varsayılan",(s,e)=>ResetFontSize()));
        var edgeMenu=new ToolStripMenuItem("Ok biçimi");
        foreach(float w in new float[]{1,2,3,4}){float width=w;edgeMenu.DropDownItems.Add(Item(width+" px",(s,e)=>ApplyWidth(width)));}
        edgeMenu.DropDownItems.Add(new ToolStripSeparator());
        edgeMenu.DropDownItems.Add(Item("Kesikli çizgi",(s,e)=>ApplyDash(!(board.Wire!=null && board.Wire.Dashed))));
        context.Items.Add(fillMenu);context.Items.Add(strokeMenu);context.Items.Add(fontMenu);context.Items.Add(edgeMenu);
        context.Items.Add(new ToolStripSeparator());
        context.Items.Add(Item("Sorunları denetle",(s,e)=>Audit()));
        var breakpoint=Item("Bu adımda duraklat",(s,e)=>{var selected=board.Selected;if(selected!=null)board.Modify(()=>selected.Breakpoint=!selected.Breakpoint);});context.Items.Add(breakpoint);
        context.Opening+=(s,e)=>{
            bool box=board.Sel.Count>0,wire=board.Wire!=null;
            for(int i=0;i<4;i++)context.Items[i].Enabled=box||wire;
            breakpoint.Enabled=board.Selected!=null;breakpoint.Checked=board.Selected!=null && board.Selected.Breakpoint;
            fillMenu.Enabled=box;fontMenu.Enabled=box;strokeMenu.Enabled=box||wire;edgeMenu.Enabled=wire;
        };
        board.ContextMenuStrip=context;

        board.Changed+=delegate{dirty=true;RefreshState();};
        board.State+=RefreshState;board.EditRequested+=EditLabel;
        FormClosing+=(s,e)=>{if(!Confirm())e.Cancel=true;};
        Shown+=(s,e)=>{board.Fit();board.Focus();if(initial=="--demo")BeginInvoke((Action)(()=>RunChart(true,true)));else if(!String.IsNullOrEmpty(initial))OpenFile(initial);};
        DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>{var dropped=(string[])e.Data.GetData(DataFormats.FileDrop);if(dropped!=null && dropped.Length>0)OpenFile(dropped[0]);};
        RefreshState();
    }

    void RunChart(bool auto,bool demo){
        if(board.Doc.Boxes.Count==0){MessageBox.Show(this,"Önce bir şekil ekle.","Çalıştır");return;}
        var issues=Engine.Problems(board.Doc);
        // warnings alone do not interrupt F5; they are listed by "Sorunları denetle" and shown with any error
        if(issues.Any(i=>!i.Warning)){ShowIssues(issues,auto,demo);return;}
        RunNow(auto,demo);
    }
    void RunNow(bool auto,bool demo){
        using(var runner=new Runner(board.Doc.Copy(),auto,demo)){
            runner.ShowDialog(this);
            // the runner works on a copy: open the chart's own shape, or the edit would change the copy and be lost
            var fault=runner.Fault==null?null:board.Doc.ById(runner.Fault.Id);
            if(fault!=null){board.Reveal(fault);EditLabel();}
        }
    }
    // Up-front report: every shape that would stop the run, with the shape
    // selected behind the dialog so "Düzenle" lands on the right box.
    void ShowIssues(List<Engine.Issue> issues,bool auto,bool demo){
        Action after=null; // runs once this dialog has closed, so the runner or editor does not open on top of it
        using(var d=new Form{Text="Şemayı kontrol et",ClientSize=new Size(560,398),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,Font=Font,BackColor=Color.White}){
            Put(d,Caption(issues.Count==1?"1 sorun bulundu":issues.Count+" sorun bulundu",17,true,Style.Ink),18,14,520,30);
            Put(d,Caption("Hatalar çalışmayı durdurur, uyarılar durdurmaz. Satıra çift tıkla, şekil açılır.",12,false,Style.Muted),18,44,520,22);
            var list=new ListBox{BorderStyle=BorderStyle.FixedSingle,Font=Style.Font(13),IntegralHeight=false};
            foreach(var i in issues)list.Items.Add((i.Warning?"Uyarı · ":"")+(i.Box==null?"Şema":Engine.Name(i.Box))+"   —   "+i.Text);
            Put(d,list,18,70,524,250);
            int index=0;
            Action edit=()=>{
                if(index<0||index>=issues.Count)return;
                var box=issues[index].Box;
                if(box==null){MessageBox.Show(d,"Bu sorun tek bir şekle bağlı değil. Şemayı düzenle.","Şemayı kontrol et");return;}
                after=()=>{board.Reveal(box);EditLabel();};
                d.DialogResult=DialogResult.OK;
            };
            list.SelectedIndexChanged+=(s,e)=>{if(list.SelectedIndex>=0)index=list.SelectedIndex;};
            list.DoubleClick+=(s,e)=>edit();
            var fix=ButtonFor("Şekli düzenle",edit,116,Color.FromArgb(133,239,208),Dark,"Seçili sorunun şeklini aç");
            var anyway=ButtonFor("Yine de çalıştır",()=>{after=()=>RunNow(auto,demo);d.DialogResult=DialogResult.OK;},128,Light,Style.Ink,"Kuralları atlayıp çalıştır");
            var close=ButtonFor("Kapat",()=>{d.DialogResult=DialogResult.Cancel;},80,Light,Style.Ink,"Kapat");
            Put(d,fix,18,332,116,32);Put(d,anyway,142,332,128,32);Put(d,close,462,332,80,32);
            d.AcceptButton=fix;d.CancelButton=close;
            d.Shown+=(s,e)=>{if(list.Items.Count>0)list.SelectedIndex=0;};
            d.ShowDialog(this);
        }
        if(after!=null)after();
    }
    void Audit(){
        var issues=Engine.Problems(board.Doc);
        if(issues.Count==0){MessageBox.Show(this,"Şema temiz. Çalıştırmaya hazır.","Sorunları denetle",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        ShowIssues(issues,true,false);
    }
    void ZoomBy(float factor){board.ScaleAt(factor,new Point(board.Width/2,board.Height/2));}
    void ToggleGrid(){board.ShowGrid=!board.ShowGrid;board.UpdateState();}

    void RefreshState(){
        string name=file==null?untitled:Path.GetFileNameWithoutExtension(file);
        title.Text=name+(dirty?" *":"");
        string caption=title.Text+" — flowchartmakerots";
        if(Text!=caption)Text=caption;
        counts.Text=board.Doc.Boxes.Count+" şekil   ·   "+board.Doc.Edges.Count+" ok";
        zoom.Text="%"+Math.Round(board.Zoom*100);
        undo.Enabled=board.CanUndo;redo.Enabled=board.CanRedo;
        // Style panel appears only when there is something to style, so the
        // canvas keeps the full width while drawing.
        exportExe.Enabled=exportPng.Enabled=exportSvg.Enabled=exportJson.Enabled=exportDrawio.Enabled=exportFprg.Enabled=board.Doc.Boxes.Count>0;
        connect.BackColor=board.Linking?Style.Accent:Light;connect.ForeColor=board.Linking?Color.White:Style.Ink;
        erase.BackColor=board.Erasing?Style.Accent:Light;erase.ForeColor=board.Erasing?Color.White:Style.Ink;
        guide.Text=board.Erasing?"Silmek istediğin oka veya şekle tıkla.    Esc · İptal":
            board.Linking?(board.Source==null?"Okun başlayacağı şekle tıkla.    Esc  ·  İptal":"Okun gideceği şekle tıkla.    Esc  ·  İptal"):
            board.Sel.Count>1?board.Sel.Count+" şekil seçili. Sürükleyerek birlikte taşı.":
            "Boş alanı sürükle: tuvali kaydır. Şekli sürükle: taşı. Ctrl+sürükle: alan seç.";
    }

    void ApplyFill(Color c){if(board.Sel.Count==0)return;board.Modify(delegate{foreach(var b in board.Sel){b.Fill=c.ToArgb();b.WhiteFill=c.ToArgb()==-1;}});}
    void ApplyStroke(Color c){
        if(board.Sel.Count>0)board.Modify(delegate{foreach(var b in board.Sel)b.Stroke=c.ToArgb();});
        else if(board.Wire!=null){var w=board.Wire;board.Modify(delegate{w.Stroke=c.ToArgb();});}
    }
    void ApplyWidth(float w){if(board.Wire==null)return;var e=board.Wire;board.Modify(delegate{e.Width=w;});}
    void ApplyDash(bool on){if(board.Wire==null)return;var e=board.Wire;board.Modify(delegate{e.Dashed=on;});}
    void ApplyFont(float f){if(board.Sel.Count==0)return;board.Modify(delegate{foreach(var b in board.Sel)b.FontSize=f;});}
    void Align(string mode){if(board.Sel.Count<2)return;var pick=board.Sel.ToList();board.Modify(delegate{Arrange.Align(pick,mode);});}
    void Distribute(bool horizontal){if(board.Sel.Count<3)return;var pick=board.Sel.ToList();board.Modify(delegate{Arrange.Distribute(pick,horizontal);});}
    void AutoLayout(){if(board.Doc.Boxes.Count<2)return;board.Modify(delegate{Arrange.Auto(board.Doc);});board.Fit();}

    void Copy(){
        if(board.Sel.Count==0)return;
        clip=board.Doc.Fragment(board.Sel,0,0);
        guide.Text=clip.Boxes.Count+" şekil kopyalandı.    Ctrl+V ile yapıştır.";
    }
    void Paste(){if(clip==null)return;board.Paste(clip);clip=clip.Fragment(clip.Boxes,26,26);} // the next Ctrl+V lands 26 px further, not on this one

    static Image Swatch(Color c){
        var bmp=new Bitmap(16,16);
        using(var g=Graphics.FromImage(bmp)){
            using(var fill=new SolidBrush(c))g.FillRectangle(fill,1,1,14,14);
            using(var line=new Pen(Color.FromArgb(150,158,156)))g.DrawRectangle(line,0,0,15,15);
        }
        return bmp;
    }
    static string ColorLabel(Color c){
        if(c.GetSaturation()<.10f)return c.GetBrightness()>.92f?"Beyaz":c.GetBrightness()<.35f?"Koyu gri":"Gri";
        int h=(int)c.GetHue();
        if(h<15||h>=345)return "Kırmızı";
        if(h<45)return "Turuncu";
        if(h<70)return "Sarı";
        if(h<160)return "Yeşil";
        if(h<200)return "Turkuaz";
        if(h<260)return "Mavi";
        if(h<320)return "Mor";
        return "Pembe";
    }
    void ResetFill(){if(board.Sel.Count==0)return;board.Modify(delegate{foreach(var b in board.Sel){b.Fill=-1;b.WhiteFill=false;}});}
    void ResetStroke(){
        if(board.Sel.Count>0)board.Modify(delegate{foreach(var b in board.Sel)b.Stroke=-1;});
        else if(board.Wire!=null){var e=board.Wire;board.Modify(delegate{e.Stroke=-1;});}
    }
    void ResetFontSize(){if(board.Sel.Count==0)return;board.Modify(delegate{foreach(var b in board.Sel)b.FontSize=0;});}

    void EditLabel(){
        Box b=board.Selected;Edge edge=board.Wire;if(b==null && edge==null)return;
        string old=b!=null?b.Label:edge.Label;
        if(b!=null && (b.Kind==Shape.Start || b.Kind==Shape.Function || b.Kind==Shape.Window)){LessonExamples.EditSpecial(this,b,board.Modify);return;}
        bool delay=b!=null && b.Kind==Shape.Delay;
        bool varName=b!=null && (b.Kind==Shape.Data || b.Kind==Shape.ManualInput);
        bool presets=b!=null && !delay && !varName && Engine.HasRule(b.Kind);
        bool rule=b!=null && (delay || varName || presets);
        int height=presets?452:(b!=null?344:150);
        using(var d=new Form{Text=b!=null?Style.Names[(int)b.Kind]:"Ok etiketi",ClientSize=new Size(435,height),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,Font=Font,BackColor=Color.White}){
            var input=new TextBox{Text=Lines(old),Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true};
            var ok=new Button{Text="Uygula",DialogResult=DialogResult.OK};
            var cancel=new Button{Text="Vazgeç",DialogResult=DialogResult.Cancel};
            var seconds=new NumericUpDown{Minimum=0,Maximum=86400,DecimalPlaces=3,Increment=0.1m,Value=delay?b.DelaySeconds:1};
            var outputMode=new CheckBox{Text="Çıktı olarak kullan",Checked=varName && b.DataOutput};
            var formula=new TextBox{Text=b==null?"":Lines(b.Rule),Font=Style.Font(13),MaxLength=0,ScrollBars=ScrollBars.Vertical}; // "Kendim yazacağım" and own rules: no length limit
            string generated="",action=b==null?"":b.ActionId??"";
            bool customAction=b!=null && !presets && !delay && !varName;
            bool customActionVisible=false;
            if(presets){
                int picked;double number;string variableName;
                bool matched=Engine.MatchPreset(b.Kind,b.Rule??"",b.Label??"",out picked,out number,out variableName);
                if(matched && (number < -1000000d || number > 1000000d || Math.Round(number,3)!=number))matched=false;
                var list=Engine.Presets(b.Kind);
                bool asksValue=true;

                Put(d,Caption("Kutuda ne yazsın?",13,true,Style.Muted),15,10,300,18);
                Put(d,input,15,30,404,46);

                var presetBox=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Font=Style.Font(14)};
                foreach(var p in list)presetBox.Items.Add(p.Name);
                presetBox.SelectedIndex=matched?picked:0;
                var variable=new TextBox{Text=matched?variableName:Engine.GuessVariable(b.Kind,b.Rule??""),Font=Style.Font(13)};
                var amount=new NumericUpDown{Minimum=-1000000,Maximum=1000000,DecimalPlaces=3,Font=Style.Font(15),
                    Value=matched?(decimal)Math.Max(-1000000d,Math.Min(1000000d,number)):(decimal)list[0].Default};

                int top=90;
                var valueCap=Caption("Hangi sayı veya değişken? (ör. 5 ya da sayi)",13,true,Style.Muted);
                if(asksValue){
                    Put(d,valueCap,15,top,404,18);Put(d,variable,15,top+20,220,27);
                    top+=54;
                }
                Put(d,Caption("Ne yapsın?",14,true,Style.Ink),15,top,300,20);
                Put(d,presetBox,15,top+22,404,28);
                top+=58;
                var amountCap=Caption("Kaç?",14,true,Style.Ink);
                Put(d,amountCap,15,top,120,20);Put(d,amount,15,top+22,130,32);

                var big=Caption("",15,true,Style.Ink);
                var small=Caption("",12,false,Style.Muted);
                var preview=new Panel{BackColor=Color.FromArgb(240,246,244),BorderStyle=BorderStyle.FixedSingle};
                preview.Controls.Add(big);preview.Controls.Add(small);
                big.SetBounds(12,9,376,24);small.SetBounds(12,35,376,22);
                var advanced=new CheckBox{Checked=!matched && !String.IsNullOrWhiteSpace(b.Rule),Text="Kendim yazacağım",Font=Style.Font(12),ForeColor=Style.Muted};
                var hint=Caption("",12,false,Style.Muted);
                formula.Multiline=true;

                Put(d,preview,15,0,404,64);Put(d,formula,15,0,404,64);formula.Visible=false;
                Put(d,advanced,15,0,300,22);Put(d,hint,15,0,404,44);
                Put(d,cancel,224,0,90,32);Put(d,ok,327,0,92,32);

                bool amountShown=false; string customDraft=formula.Text; bool updatingFormula=false;
                Action place=delegate{
                    int previewTop=top+(amountShown?64:8);
                    preview.Top=formula.Top=previewTop;
                    advanced.Top=previewTop+72;
                    hint.Top=previewTop+96;
                    int buttons=previewTop+(advanced.Checked?148:100);
                    cancel.Top=ok.Top=buttons;
                    d.ClientSize=new Size(435,buttons+50);
                };
                Action sync=delegate{
                    var p=list[presetBox.SelectedIndex<0?0:presetBox.SelectedIndex];
                    bool adv=advanced.Checked;
                    presetBox.Enabled=!adv;variable.Enabled=!adv;
                    amount.Enabled=!adv && p.UsesNumber;
                    amountShown=!adv && p.UsesNumber;
                    amount.Visible=amountCap.Visible=amountShown;
                    valueCap.Visible=variable.Visible=asksValue && !adv;
                    ok.Enabled=adv || !(p.UsesNumber && amount.Value==0 && (p.Format.Contains("/ {n}") || p.Format.Contains("% {n}")));
                    generated=adv?formula.Text.Trim():Engine.Generate(p,variable.Text,(double)amount.Value,input.Text);
                    if(!adv){updatingFormula=true;formula.Text=generated;updatingFormula=false;}formula.Visible=adv;preview.Visible=!adv;hint.Visible=adv;
                    big.Text=adv?"Kendi kuralın":Engine.Sentence(p,(double)amount.Value);
                    small.Text=!ok.Enabled?"Bölen sıfır olamaz. Başka bir sayı seç.":adv?"":Engine.Preview(b.Kind,generated,7d);
                    hint.Text=adv?Engine.Help(b.Kind):"";
                    place();
                };
                input.TextChanged+=(s,e)=>sync();presetBox.SelectedIndexChanged+=(s,e)=>sync();
                variable.TextChanged+=(s,e)=>sync();
                amount.ValueChanged+=(s,e)=>sync();
                advanced.CheckedChanged+=(s,e)=>{if(advanced.Checked){updatingFormula=true;formula.Text=customDraft;updatingFormula=false;}else customDraft=formula.Text;sync();};
                formula.TextChanged+=(s,e)=>{if(!updatingFormula && advanced.Checked)customDraft=formula.Text;sync();};
                sync();
            }else{
                Put(d,input,15,17,404,56);
                if(delay){
                    Put(d,Caption("Bekleme süresi (saniye)",14,true,Style.Ink),15,86,404,23);
                    Put(d,seconds,15,114,185,30);
                    Put(d,Caption("Örneğin 0,5 saniye yarım saniye bekletir.",13,false,Style.Muted),15,148,398,36);
                }else if(varName){
                    if(b.Kind==Shape.Data)Put(d,outputMode,15,84,404,25);
                    var hint=Caption("",13,false,Style.Muted);
                    Action hints=()=>hint.Text=(b.Kind==Shape.Data && outputMode.Checked)?Engine.Help(Shape.Display):Engine.Help(Shape.Data);
                    outputMode.CheckedChanged+=(s,e)=>hints();hints();
                    Put(d,formula,15,114,404,27);Put(d,hint,15,146,400,58);
                }
            }
            if(!presets && b!=null){
                var choices=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
                string[] names,ids;
                if(delay){names=new[]{"Özel süre bekle","1 saniye bekle","3 saniye bekle","5 saniye bekle"};ids=new[]{"","1","3","5"};}
                else if(varName){
                    names=b.Kind==Shape.Data?new[]{"Sayı iste","Metin iste","Tam sayı iste","Puan iste","Sonucu ekrana yaz","Kendi ayarım"}:new[]{"Sayı iste","Metin iste","Tam sayı iste","Puan iste","Kendi ayarım"};
                    ids=b.Kind==Shape.Data?new[]{"sayi","metin","tam","puan","{sayi}",""}:new[]{"sayi","metin","tam","puan",""};
                }else if(b.Kind==Shape.Database){names=new[]{"Sonraki adıma geç","Sayıyı bu çalıştırmada sakla","Saklanan sayıyı geri al"};ids=new[]{"","store","read"};}
                else if(b.Kind==Shape.Start){names=new[]{"Akışı başlat","Sayıyı sıfırdan başlat","Başlangıç mesajı göster"};ids=new[]{"","zero","message"};}
                else if(b.Kind==Shape.End){names=new[]{"Akışı bitir","Bitiş mesajı göster"};ids=new[]{"","message"};}
                else{names=new[]{"Sonraki adıma geç","Şeklin metnini ekranda göster","Metni çalışma günlüğüne yaz"};ids=new[]{"","message","log"};}
                if(customAction){names=names.Concat(new[]{"Kendi mesajımı ekranda göster","Kendi notumu günlüğe yaz","Kendi işlemimi yazacağım"}).ToArray();ids=ids.Concat(new[]{"customMessage","customLog","customRule"}).ToArray();}
                int row=rule?206:88;Put(d,Caption("Ne yapsın?",14,true,Style.Ink),15,row,404,22);Put(d,choices,15,row+23,404,27);
                choices.Items.AddRange(names);
                int pick=Array.IndexOf(ids,delay?Engine.Number(seconds.Value):varName?formula.Text:action);
                if(varName && action=="text")pick=1;if(varName && action=="integer")pick=2;
                if(varName && (pick<0 || formula.Text.Length==0 || (outputMode.Checked && formula.Text!="{sayi}")))pick=ids.Length-1;
                bool changing=false;choices.SelectedIndex=Math.Max(0,pick);
                var customLabel=Caption("Gösterilecek metin",13,true,Style.Muted);
                if(customAction){Put(d,customLabel,15,149,404,20);formula.Multiline=true;Put(d,formula,15,171,404,60);}
                Action showCustom=delegate{
                    if(!customAction)return;
                    customActionVisible=action=="customMessage"||action=="customLog"||action=="customRule";
                    formula.Visible=customLabel.Visible=customActionVisible;
                    customLabel.Text=action=="customRule"?"İşlem (ör. sayi += 5; sonuc = sayi * 2)":action=="customLog"?"Günlüğe yazılacak metin":"Ekranda gösterilecek metin";
                    int y=customActionVisible?246:149;cancel.Top=ok.Top=y;d.ClientSize=new Size(435,y+50);
                };
                choices.SelectedIndexChanged+=(sender,args)=>{changing=true;string id=ids[choices.SelectedIndex];
                    if(delay && id!="")seconds.Value=decimal.Parse(id);
                    else if(varName && id!=""){action=id=="metin"?"text":id=="tam"?"integer":"";outputMode.Checked=id=="{sayi}";formula.Text=id=="tam"?"sayi":id;}
                    else if(!delay && !varName)action=id;
                    changing=false;showCustom();};
                seconds.ValueChanged+=(sender,args)=>{if(!changing && delay)choices.SelectedIndex=Math.Max(0,Array.IndexOf(ids,Engine.Number(seconds.Value)));};
                formula.TextChanged+=(sender,args)=>{if(!changing && varName)choices.SelectedIndex=ids.Length-1;};
                outputMode.CheckedChanged+=(sender,args)=>{if(!changing && varName)choices.SelectedIndex=ids.Length-1;};
                showCustom();
            }
            if(!presets){int y=b==null?101:rule?271:customActionVisible?246:149;Put(d,cancel,224,y,90,32);Put(d,ok,327,y,92,32);d.ClientSize=new Size(435,y+50);}
            // "Kendim yazacağım" on a wait or input shape: statements it runs before its own work, of any length
            bool ownable=delay||varName;
            var own=new TextBox{Text=b!=null?Lines(b.Custom):"",Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true,MaxLength=0,Font=Style.Font(13)};
            var ownCheck=new CheckBox{Text="Kendim yazacağım",Checked=b!=null && !String.IsNullOrWhiteSpace(b.Custom),Font=Style.Font(12),ForeColor=Style.Muted};
            if(ownable){
                var ownCap=Caption("Önce çalışacak işlemler (ör. sayac += 1; toplam = 0)",13,true,Style.Muted);
                Put(d,ownCheck,15,271,300,24);Put(d,ownCap,15,299,404,20);Put(d,own,15,321,404,96);
                Action ownPlace=()=>{own.Visible=ownCap.Visible=ownCheck.Checked;int y=ownCheck.Checked?427:303;cancel.Top=ok.Top=y;d.ClientSize=new Size(435,y+50);};
                ownCheck.CheckedChanged+=(s,e)=>ownPlace();ownPlace();
            }
            d.AcceptButton=ok;d.CancelButton=cancel;
            d.Shown+=(s,e)=>{input.Focus();input.SelectAll();};
            if(d.ShowDialog(this)==DialogResult.OK){
                string value=input.Text;
                string newRule=presets?generated:formula.Text.Trim();
                if(presets && Same(input.Text)==Same(old) && (old==Style.Bilingual(b.Kind) || old==b.Rule))value=newRule;
                if(Same(value)==Same(old))value=old; // the box shows \r\n line breaks; an untouched text is not a change
                if(b!=null && Same(newRule)==Same((b.Rule??"").Trim()))newRule=b.Rule??"";
                bool changed=(b!=null && action!=(b.ActionId??"")) || value!=old || (delay && seconds.Value!=b.DelaySeconds) || (varName && outputMode.Checked!=b.DataOutput) || (b!=null && !delay && newRule!=(b.Rule??""));
                string custom=ownable && ownCheck.Checked?own.Text.Trim():"";
                if(b!=null && Same(custom)==Same((b.Custom??"").Trim()))custom=b.Custom??"";
                if(ownable && custom!=(b.Custom??""))changed=true;
                if(changed)board.Modify(delegate{
                    if(b!=null){b.ActionId=action;b.Label=value;if(delay)b.DelaySeconds=seconds.Value;else if(rule||customAction)b.Rule=newRule;if(varName)b.DataOutput=outputMode.Checked;if(ownable)b.Custom=custom;}
                    else edge.Label=value;
                });
            }
        }
    }

    void LoadChart(Chart chart,string path,string name){file=path;untitled=name;dirty=false;board.Reset(chart);RefreshState();}
    void NewChart(){if(Confirm())LoadChart(new Chart(),null,"Adsız şema");}
    bool Confirm(){
        if(!dirty)return true;
        var result=MessageBox.Show(this,"Değişiklikler kaydedilsin mi?","flowchartmakerots",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
        return result==DialogResult.No || (result==DialogResult.Yes && Save(false));
    }
    void Error(string action,Exception ex){MessageBox.Show(this,action+"\n\n"+ex.GetBaseException().Message,"flowchartmakerots",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    const string Filter="Akış şeması (*.akis)|*.akis";
    bool Save(bool choose){
        string path=file;
        if(path==null || choose)using(var d=new SaveFileDialog{Filter=Filter,DefaultExt="akis",AddExtension=true,FileName=file!=null?Path.GetFileName(file):String.IsNullOrWhiteSpace(untitled)?"Akış şeması":untitled}){
            if(d.ShowDialog(this)!=DialogResult.OK)return false;path=d.FileName;}
        if(!String.Equals(Path.GetExtension(path),".akis",StringComparison.OrdinalIgnoreCase))path+=".akis"; // x.json typed here is still an .akis file: name it so, or it would not open again
        try{board.Doc.Save(path);file=path;dirty=false;RefreshState();return true;}
        catch(Exception ex){Error("Şema kaydedilemedi.",ex);return false;}
    }
    void OpenFile(string path){
        if(!File.Exists(path))return;
        try{var chart=Formats.Load(path);if(Confirm()){if(Formats.IsNative(path))LoadChart(chart,path,"");else{LoadChart(chart,null,Path.GetFileNameWithoutExtension(path));dirty=true;RefreshState();}}}
        catch(Exception ex){Error("Şema açılamadı.",ex);}
    }
    void OpenDialog(){using(var d=new OpenFileDialog{Filter=Formats.OpenFilter})if(d.ShowDialog(this)==DialogResult.OK)OpenFile(d.FileName);}
    void ExportFormat(string filter,string ext,string title){
        if(board.Doc.Boxes.Count==0)return;
        using(var d=new SaveFileDialog{Filter=filter,DefaultExt=ext,AddExtension=true,FileName=file==null?"Akış şeması":Path.GetFileNameWithoutExtension(file)}){
            if(d.ShowDialog(this)==DialogResult.OK)try{string path=d.FileName;if(!String.Equals(Path.GetExtension(path),"."+ext,StringComparison.OrdinalIgnoreCase))path+="."+ext;Formats.Save(board.Doc,path);}catch(Exception ex){Error(title+" dosyası kaydedilemedi.",ex);}
        }
    }
    void ExportExe(){
        if(board.Doc.Boxes.Count==0)return;
        var issues=Engine.Problems(board.Doc).Where(i=>!i.Warning).ToList();
        if(issues.Count>0){MessageBox.Show(this,issues[0].Text,"Önce şemayı düzelt");if(issues[0].Box!=null)board.Reveal(issues[0].Box);return;}
        using(var dialog=new SaveFileDialog{Title="Çalıştırılabilir şema",Filter="Windows uygulaması (*.exe)|*.exe",DefaultExt="exe",FileName=file==null?"Semam":Path.GetFileNameWithoutExtension(file)}){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{Program.Export(board.Doc,dialog.FileName);}catch(Exception ex){Error("EXE oluşturulamadı.",ex);}
        }
    }
    void ExportPng(){
        if(board.Doc.Boxes.Count==0)return;
        using(var d=new SaveFileDialog{Filter="PNG görüntüsü (*.png)|*.png",DefaultExt="png",FileName=file==null?"Akış şeması":Path.GetFileNameWithoutExtension(file)}){
            if(d.ShowDialog(this)==DialogResult.OK)try{board.Export(d.FileName);}catch(Exception ex){Error("Görüntü kaydedilemedi.",ex);}
        }
    }
    void ExportSvg(){
        if(board.Doc.Boxes.Count==0)return;
        using(var d=new SaveFileDialog{Filter="SVG çizimi (*.svg)|*.svg",DefaultExt="svg",FileName=file==null?"Akış şeması":Path.GetFileNameWithoutExtension(file)}){
            if(d.ShowDialog(this)==DialogResult.OK)try{Svg.Save(board.Doc,d.FileName);}catch(Exception ex){Error("SVG kaydedilemedi.",ex);}
        }
    }
    void Print(){
        if(board.Doc.Boxes.Count==0)return;
        try{
            using(var doc=new PrintDocument())
            using(var dlg=new PrintDialog{Document=doc,UseEXDialog=true}){
                doc.DocumentName=file==null?"Akış şeması":Path.GetFileName(file);
                doc.PrintPage+=(s,e)=>{
                    var r=board.Doc.Bounds();r.Inflate(30,30);
                    var m=e.MarginBounds;
                    float scale=Math.Min(m.Width/r.Width,m.Height/r.Height);
                    e.Graphics.TranslateTransform(m.X+(m.Width-r.Width*scale)/2,m.Y+(m.Height-r.Height*scale)/2);
                    e.Graphics.ScaleTransform(scale,scale);
                    e.Graphics.TranslateTransform(-r.X,-r.Y);
                    board.DrawDoc(e.Graphics,false);
                    e.HasMorePages=false;
                };
                if(dlg.ShowDialog(this)==DialogResult.OK)doc.Print();
            }
        }catch(Exception ex){Error("Yazdırılamadı.",ex);}
    }

    bool Editing {get{var c=ActiveControl;return c is NumericUpDown || c is TextBoxBase;}}

    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        Keys arrow=key&~Keys.Shift; // Shift+arrow selects text while a text box has the focus
        if(Editing && (arrow==Keys.Left||arrow==Keys.Right||arrow==Keys.Up||arrow==Keys.Down||key==Keys.Delete||key==(Keys.Control|Keys.C)||key==(Keys.Control|Keys.V)||key==(Keys.Control|Keys.A)))
            return base.ProcessCmdKey(ref msg,key);
        switch(key){
            case Keys.F5:RunChart(true,false);return true;
            case Keys.F10:RunChart(false,false);return true;
            case Keys.Control|Keys.S:Save(false);return true;
            case Keys.Control|Keys.Shift|Keys.S:Save(true);return true;
            case Keys.Control|Keys.N:NewChart();return true;
            case Keys.Control|Keys.O:OpenDialog();return true;
            case Keys.Control|Keys.P:Print();return true;
            case Keys.Control|Keys.Z:board.History(true);return true;
            case Keys.Control|Keys.Y:case Keys.Control|Keys.Shift|Keys.Z:board.History(false);return true;
            case Keys.Control|Keys.C:Copy();return true;
            case Keys.Control|Keys.V:Paste();return true;
            case Keys.Control|Keys.D:board.Duplicate();return true;
            case Keys.Control|Keys.A:board.SelectAll();return true;
            case Keys.Control|Keys.D0:board.ZoomTo(1);return true;
            case Keys.B:board.LinkMode(!board.Linking);return true;
            case Keys.G:ToggleGrid();return true;
            case Keys.Escape:board.LinkMode(false);board.ClearSel();return true;
            case Keys.Delete:board.Remove();return true;
            case Keys.F2:EditLabel();return true;
            // key holds the modifiers too, so Shift+arrow (10 units) needs its own cases
            case Keys.Left:board.Nudge(-1,0);return true;
            case Keys.Right:board.Nudge(1,0);return true;
            case Keys.Up:board.Nudge(0,-1);return true;
            case Keys.Down:board.Nudge(0,1);return true;
            case Keys.Shift|Keys.Left:board.Nudge(-10,0);return true;
            case Keys.Shift|Keys.Right:board.Nudge(10,0);return true;
            case Keys.Shift|Keys.Up:board.Nudge(0,-10);return true;
            case Keys.Shift|Keys.Down:board.Nudge(0,10);return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
}
static class Program{
    // The editor EXE is ~50 MB: only its last bytes are read at start-up, the whole file only while exporting.
    static bool canExport;
    public static readonly Icon WindowIcon=LoadIcon();
    static Icon LoadIcon(){using(var stream=typeof(Program).Assembly.GetManifestResourceStream("flowchartmakerots.Icon")){if(stream==null)return SystemIcons.Application;using(var icon=new Icon(stream))return (Icon)icon.Clone();}}
    static readonly byte[] signature=System.Text.Encoding.ASCII.GetBytes("ChartMakerOsman.Chart.1");
    public static void Export(Chart chart,string destination){
        if(!canExport)throw new IOException("Editörü bir klasöre kaydedip tekrar aç ve dışa aktar.");
        if(String.Equals(Path.GetFullPath(destination),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Şema için editörden farklı bir dosya adı seç.");
        var data=chart.ToBytes();
        using(var test=new MemoryStream(data))Chart.Read(test);
        Chart.Atomic(destination,stream=>{
            using(var editor=File.OpenRead(Application.ExecutablePath))editor.CopyTo(stream);
            stream.Write(data,0,data.Length);
            var length=BitConverter.GetBytes(data.Length);stream.Write(length,0,length.Length);stream.Write(signature,0,signature.Length);
        });
    }
    public static Chart ReadEmbedded(byte[] image){using(var stream=new MemoryStream(image,false))return ReadEmbedded(stream);}
    // Layout written by Export: editor EXE, chart XML, 4-byte length, signature.
    public static Chart ReadEmbedded(Stream file){
        long end=file.Length-signature.Length;
        if(end<4)return null;
        var tail=new byte[4+signature.Length];
        file.Seek(end-4,SeekOrigin.Begin);ReadExactly(file,tail);
        for(int i=0;i<signature.Length;i++)if(tail[4+i]!=signature[i])return null;
        int size=BitConverter.ToInt32(tail,0);
        if(size<=0 || size>end-4)throw new InvalidDataException("Gömülü şema okunamadı.");
        var data=new byte[size];
        file.Seek(end-4-size,SeekOrigin.Begin);ReadExactly(file,data);
        using(var stream=new MemoryStream(data,false))return Chart.Read(stream);
    }
    static void ReadExactly(Stream s,byte[] buffer){
        int done=0;while(done<buffer.Length){int n=s.Read(buffer,done,buffer.Length-done);if(n<=0)throw new InvalidDataException("Gömülü şema okunamadı.");done+=n;}
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            Chart chart;
            using(var self=File.OpenRead(Application.ExecutablePath))chart=ReadEmbedded(self);
            if(chart!=null){Application.Run(new Runner(chart,true,false,true));return;}
            canExport=true;
        }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        catch(Exception ex){MessageBox.Show(ex.Message,"flowchartmakerots");return;}
        Application.Run(new Editor(args.Length==1?args[0]:null));
    }
}
}
