using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Akis {
class Runner:Form {
    readonly Board canvas=new Board();
    readonly Chart model;
    readonly Timer clock=new Timer{Interval=780};
    readonly NumericUpDown speed=new NumericUpDown{Minimum=1,Maximum=10000,Value=780,Increment=50,Width=74,Height=29,Margin=new Padding(5,5,0,0)};
    readonly Label status,output,variables;
    readonly TextBox input,trace;
    readonly Button play,step,send;
    readonly FlowLayoutPanel inputs;
    readonly TableLayoutPanel side;
    readonly Label heading;
    Engine engine;
    bool automatic,demo,failed,waiting;
    public Box Fault;
    readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
    bool IsDelay {get{return engine!=null && !engine.Finished && engine.Current.Kind==Shape.Delay;}}
    void DelayStatus(){double remaining=Math.Max(0,(double)engine.Current.DelaySeconds-elapsed.Elapsed.TotalSeconds);status.Text=(elapsed.IsRunning?"Bekleniyor":"Bekleme")+" · "+Math.Ceiling(remaining*10)/10+" sn";}
    static Label LabelFor(int size,bool bold){return new Label{Font=Style.Font(size,bold),ForeColor=Style.Ink,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill};}
    static Button Btn(string label,Action action,int width){return Btn(label,action,width,Color.FromArgb(52,78,78),Color.White);}
    static Button Btn(string label,Action action,int width,Color bg,Color fg){
        var b=new Button{Text=label,Width=width,Height=33,BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Margin=new Padding(0,0,6,0),UseVisualStyleBackColor=false};
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.BorderColor=bg;
        b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(bg,0.25f);
        b.Click+=(s,e)=>action();return b;
    }
    public Runner(Chart chart,bool auto,bool demonstration,bool standalone=false){
        model=chart;automatic=auto;demo=demonstration;
        Text="flowchartmakerots  ·  Şemayı çalıştır";StartPosition=FormStartPosition.CenterParent;
        Icon=Program.WindowIcon;Font=Style.Font(14);BackColor=Color.White;MinimumSize=new Size(730,520);
        var screen=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(1010,screen.Width-35),Math.Min(670,screen.Height-60));
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=54,BackColor=Color.FromArgb(28,49,51),Padding=new Padding(12,10,0,0),WrapContents=false};
        play=Btn("Duraklat",Toggle,114,Color.FromArgb(177,238,207),Color.FromArgb(28,49,51));step=Btn("Sonraki adım",()=>{automatic=false;if(IsDelay){waiting=true;RefreshPanel();}else Advance(null);},124);
        bar.Controls.Add(play);bar.Controls.Add(step);bar.Controls.Add(Btn("Baştan başlat",()=>{demo=false;Start(true);},129));bar.Controls.Add(Btn(standalone?"Çıkış":"Düzenleyiciye dön",Close,153));bar.Controls.Add(new Label{Text="Adım (ms)",ForeColor=Color.White,Width=72,Height=32,TextAlign=ContentAlignment.MiddleRight});bar.Controls.Add(speed);speed.ValueChanged+=(s,e)=>{if(!failed&&engine!=null&&!IsDelay)clock.Interval=(int)speed.Value;};
        side=new TableLayoutPanel{Dock=DockStyle.Right,Width=278,ColumnCount=1,RowCount=9,Padding=new Padding(13,12,13,12),BackColor=Color.White};
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int h in new[]{23,60,40,22,57,22,52,22})side.RowStyles.Add(new RowStyle(SizeType.Absolute,h));side.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        heading=LabelFor(13,true);heading.Text="GÜNCEL ADIM";side.Controls.Add(heading,0,0);
        status=LabelFor(17,true);side.Controls.Add(status,0,1);
        inputs=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};side.Controls.Add(inputs,0,2);
        input=new TextBox{Width=104,Font=Style.Font(17),Margin=new Padding(0,4,7,0)};send=Btn("Onayla",Submit,95);
        inputs.Controls.Add(input);inputs.Controls.Add(send);
        input.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit();}};
        var ol=LabelFor(13,true);ol.Text="EKRAN ÇIKTISI";side.Controls.Add(ol,0,3);
        output=LabelFor(19,true);output.ForeColor=Style.Accent;side.Controls.Add(output,0,4);
        var vl=LabelFor(13,true);vl.Text="DEĞİŞKENLER";side.Controls.Add(vl,0,5);
        variables=LabelFor(14,false);side.Controls.Add(variables,0,6);
        var tl=LabelFor(13,true);tl.Text="ÇALIŞMA GÜNLÜĞÜ";side.Controls.Add(tl,0,7);
        trace=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(246,248,246),BorderStyle=BorderStyle.None,Font=Style.Font(13)};side.Controls.Add(trace,0,8);
        bool details=false;var toggle=Btn("Ayrıntıları göster",delegate{},150);side.RowStyles[5].Height=40;var detailBox=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false};side.Controls.Remove(vl);side.Controls.Remove(variables);vl.Dock=variables.Dock=DockStyle.None;vl.Size=new Size(235,21);variables.Size=new Size(235,24);detailBox.Controls.Add(vl);detailBox.Controls.Add(variables);side.Controls.Add(detailBox,0,6);side.Controls.Add(toggle,0,5);Action layout=()=>{detailBox.Visible=tl.Visible=trace.Visible=details;toggle.Text=details?"Ayrıntıları gizle":"Ayrıntıları göster";};toggle.Click+=(sender,args)=>{details=!details;layout();};layout();
        revealDetails=()=>{details=true;layout();};
        canvas.ReadOnly=true;canvas.Dock=DockStyle.Fill;Controls.Add(canvas);Controls.Add(side);Controls.Add(bar);
        Shown+=(s,e)=>Start(automatic);clock.Tick+=(s,e)=>{clock.Stop();if(IsDelay && elapsed.Elapsed.TotalSeconds<(double)engine.Current.DelaySeconds){DelayStatus();clock.Start();return;}if(demo && engine.Input)Advance(engine.ReadsBoolean?"true":"8");else Advance(null);};
        FormClosed+=(s,e)=>clock.Dispose();
    }
    int windowStep=-1,breakpointStep=-1;
    void Start(bool auto){
        windowStep=breakpointStep=-1;
        clock.Stop();elapsed.Reset();waiting=false;automatic=auto;failed=false;trace.Clear();input.Clear();engine=null;canvas.Active=null;canvas.Traversed=null;canvas.Fault=null;Fault=null;status.ForeColor=Style.Ink;canvas.Reset(model);
        try{engine=new Engine(model);if(demo)trace.AppendText("Örnek girdi: 8"+Environment.NewLine);RefreshPanel();}
        catch(Exception ex){Fail(ex);}
    }
    void Toggle(){if(failed || engine==null || engine.Finished)return;if(IsDelay){bool resume=!elapsed.IsRunning;elapsed.Stop();waiting=false;automatic=resume;}else automatic=!automatic;RefreshPanel();}
    void Submit(){double n;bool flag;if(engine.ReadsBoolean){if(!Engine.ReadBoolean(input.Text,out flag)){status.Text="true ya da false gir.";input.SelectAll();input.Focus();return;}Advance(input.Text);return;}if(!Engine.ReadsText(engine.Current) && (!Engine.ReadNumber(input.Text,out n) || (engine.Current.ActionId=="integer" && Math.Truncate(n)!=n))){status.Text=engine.Current.ActionId=="integer"?"Geçerli bir tam sayı gir.":"Geçerli bir sayı gir.";input.SelectAll();input.Focus();return;}Advance(input.Text);}
    void Advance(string value){
        if(failed || engine==null || engine.Finished)return;
        if(engine.Input && value==null){RefreshPanel();return;}
        try{string line=engine.Step(value);elapsed.Reset();waiting=false;trace.AppendText(engine.Steps+". "+line+Environment.NewLine);input.Clear();RefreshPanel();}
        catch(Exception ex){Fail(ex);}
    }
    Action revealDetails;
    void Fail(Exception ex){
        revealDetails();clock.Stop();failed=true;play.Enabled=step.Enabled=false;inputs.Visible=false;
        Fault=engine!=null?engine.Current:null;canvas.Fault=Fault;
        status.ForeColor=Color.FromArgb(198,52,52);
        status.Text="Hata · "+(Fault!=null?Engine.Name(Fault):"Şema");
        trace.AppendText("HATA: "+ex.Message+Environment.NewLine);
        canvas.Invalidate();
    }
    void RefreshPanel(){
        clock.Stop();bool running=!engine.Finished,ask=running && engine.Input;
        if(automatic && running && engine.Current.Breakpoint && breakpointStep!=engine.Steps){breakpointStep=engine.Steps;automatic=false;}
        canvas.Active=engine.Current;canvas.Traversed=engine.Last;canvas.KeepVisible(engine.Current);canvas.Invalidate();
        inputs.Visible=ask;input.Visible=send.Visible=ask;
        side.RowStyles[2].Height=(ask)?40:0;
        heading.Text=running?"GÜNCEL ADIM · "+(engine.Steps+1):"GÜNCEL ADIM";
        play.Text=automatic?"Duraklat":"Devam et";play.Enabled=running;step.Enabled=running && !ask;
        output.Text=engine.LatestOutput.Length==0?"—":engine.LatestOutput;
        variables.Text=engine.Variables.Count+engine.TextValues.Count==0?"—":String.Join("   ·   ",engine.Variables.Select(v=>v.Key+" = "+engine.Show(v.Key,v.Value)).Concat(engine.TextValues.Select(v=>v.Key+" = \""+v.Value+"\"")));
        // a run that stops at a shape with no arrow says so instead of looking like a normal finish
        status.Text=running?engine.Current.Label:"Tamamlandı · "+engine.Steps+" adım"+(engine.Current.Kind==Shape.End||engine.Current.Kind==Shape.Terminal?"":" · Bitiş'e ulaşmadı");
        if(ask && engine.Current.Kind==Shape.Window && windowStep!=engine.Steps && (automatic || breakpointStep!=engine.Steps)){windowStep=engine.Steps;string answer;try{answer=LessonExamples.WindowInput(this,engine.Current);}catch(Exception ex){Fail(ex);return;}if(answer==null){Close();return;}input.Text=answer;Submit();return;}
        if(ask){input.Focus();if(demo){input.Text=engine.ReadsBoolean?"true":"8";input.SelectAll();}}
        if(IsDelay){if(automatic || waiting){elapsed.Start();step.Enabled=false;clock.Interval=40;clock.Start();}play.Text=elapsed.IsRunning?"Duraklat":"Devam et";DelayStatus();return;}clock.Interval=(int)speed.Value;
        if(automatic && running && (!ask||demo))clock.Start();
    }
}
}
