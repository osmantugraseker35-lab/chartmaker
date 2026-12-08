using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Akis;
class Audit{
 static BindingFlags f=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Get(object x,string key){return x.GetType().GetField(key,f).GetValue(x);}
 static object Call(object x,string key,params object[] args){return x.GetType().GetMethod(key,f).Invoke(x,args);}
 static object Make(string k,params object[] a){return Activator.CreateInstance(typeof(Chart).Assembly.GetType("Akis."+k),a);}
 static void Check(bool b,string m){if(!b)throw new Exception(m);}
 static void Pump(int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(5);}}
 static Button[] Buttons(Control c){return c.Controls.Cast<Control>().SelectMany(x=>Buttons(x)).Concat(c is Button?new[]{(Button)c}:new Button[0]).ToArray();}
 [STAThread]static int Main(){try{Application.EnableVisualStyles();
 using(var form=(Form)Make("Editor",new object[]{null})){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-4000,-4000);form.Show();Pump(30);var board=Get(form,"board");
 var more=Buttons(form).Single(t=>t.Text.StartsWith("Diğer şekiller"));var delayCard=Buttons(form).Single(t=>t.Text.EndsWith("\nDelay"));Check(!delayCard.Visible,"extra collapsed");more.PerformClick();Check(delayCard.Visible,"extra expanded");foreach(Shape k in Enum.GetValues(typeof(Shape))){if(k==Shape.Terminal)continue;
 string english=k==Shape.OffPage?"Off-page Connector":k==Shape.ManualWork?"Manual Operation":k==Shape.ManualInput?"Manual Input":k==Shape.Data?"Input / Output":k.ToString();
 var button=Buttons(form).Single(t=>t.Text.EndsWith("\n"+english));button.PerformClick();
 var n=(Box)Get(board,"Selected");Check(n.Kind==k,"palette "+k);var rm=(Button)Get(form,"removeShape");Check(rm.Visible,"visible delete action");var doc=(Chart)Get(board,"Doc");int size=doc.Boxes.Count;doc.Link(doc.Boxes[0],n,"");int edges=doc.Edges.Count;rm.PerformClick();Check(doc.Boxes.Count==size-1 && doc.Edges.Count==edges-1,"delete shape and edge");Call(board,"History",true);Check(((Chart)Get(board,"Doc")).Boxes.Count==size && ((Chart)Get(board,"Doc")).Edges.Count==edges,"restore");
 var d=new Chart();var start=d.Add(Shape.Start,0,-150,"Start");var end=d.Add(Shape.End,0,150,"End");
 if(k==Shape.Start || k==Shape.End){d.Link(start,end,"");}else{
 var node=d.Add(k,0,0,n.Label);d.Link(start,node,"");
 if(k==Shape.Decision){var alt=d.Add(Shape.End,200,150,"Alternative");node.Rule="1 < 2";d.Link(node,alt,"No");d.Link(node,end,"Yes");}
 else d.Link(node,end,"");
 if(k==Shape.Process || k==Shape.Preparation)node.Rule="x = 2 * (3 + 1)";
 if(k==Shape.Display)node.Rule="test {2+2}";
 if(k==Shape.Delay)node.DelaySeconds=.3m;
 }d.Save(Path.GetFullPath(@"work\audit.akis"));d=Chart.Open(@"work\audit.akis");Call(board,"Reset",d);Call(board,"Export",Path.GetFullPath(@"work\audit.png"));
 var e=Make("Engine",d);while(!(bool)Get(e,"Finished"))Call(e,"Step","3,5",null);
 var vars=(System.Collections.Generic.Dictionary<string,decimal>)Get(e,"Variables");
 if(k==Shape.Data||k==Shape.ManualInput)Check(vars["sayi"]==3.5m,"number input");
 if(k==Shape.Preparation||k==Shape.Process)Check(vars["x"]==8,"assignment");
 if(k==Shape.Display)Check((string)Get(e,"LatestOutput")=="test 4","output");
 Check(((Box)Get(e,"Current")).Label=="End","end "+k);
 Console.WriteLine("PASS "+k);
 }}
 var delay=new Chart();var b=delay.Add(Shape.Delay,0,0,"Delay");b.DelaySeconds=.4m;var outp=delay.Add(Shape.Data,0,110,"Output");outp.Rule="result {2*3}";outp.DataOutput=true;delay.Link(b,outp,"");delay.Save(Path.GetFullPath(@"work\delay.akis"));delay=Chart.Open(@"work\delay.akis");
 foreach(bool auto in new[]{false,true})using(var runner=(Form)Make("Runner",delay,auto,false)){runner.StartPosition=FormStartPosition.Manual;runner.Location=new Point(-4000,-4000);runner.Show();Application.DoEvents();var eng=Get(runner,"engine");if(!auto)((Button)Get(runner,"step")).PerformClick();Pump(100);Check((int)Get(eng,"Steps")==0,"early exit");((Button)Get(runner,"play")).PerformClick();Pump(420);Check((int)Get(eng,"Steps")==0,"pause");if(auto)((Button)Get(runner,"play")).PerformClick();else ((Button)Get(runner,"step")).PerformClick();Pump(360);Check((int)Get(eng,"Steps")==1,"resume");((Button)Get(runner,"step")).PerformClick();Check((string)Get(eng,"LatestOutput")=="result 6","data output");}
 Console.WriteLine("PASS real delay, pause, resume, manual, auto, data output");return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}}}
