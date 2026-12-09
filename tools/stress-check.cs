using System;using System.IO;using System.Diagnostics;using System.Drawing;using System.Windows.Forms;
namespace Akis{class Stress{
[STAThread]static int Main(){try{
 var doc=new Chart();Box previous=doc.Add(Shape.Start,0,0,"Başla");
 for(int i=0;i<598;i++){var b=doc.Add(Shape.Process,(i%25)*200,(i/25)*100,"Adım "+i);b.Rule="sayac = "+i;doc.Link(previous,b,i%9==0?"Devam":"");previous=b;}
 var end=doc.Add(Shape.End,800,2500,"Bitir");doc.Link(previous,end,"");doc.OrthogonalArrows=true;
 doc.Save(@"work\stress600.akis");doc=Chart.Open(@"work\stress600.akis");
 var timer=Stopwatch.StartNew();var engine=new Engine(doc);while(!engine.Finished)engine.Step(null);
 if(engine.Steps!=600||engine.Variables["sayac"]!=597)throw new Exception("Wrong execution");
 Console.WriteLine("PASS 600 shapes / 599 edges / 600 steps, execution "+timer.ElapsedMilliseconds+" ms");
 using(var board=new Board()){board.Size=new Size(1200,760);board.CreateControl();board.Reset(doc);
 using(var bmp=new Bitmap(1200,760)){board.DrawToBitmap(bmp,board.ClientRectangle);timer.Restart();
 for(int i=0;i<20;i++){doc.Boxes[300].X+=2;doc.Boxes[300].Y+=1;board.DrawToBitmap(bmp,board.ClientRectangle);}
 Console.WriteLine("20 complete renders with moving shape: "+timer.ElapsedMilliseconds+" ms total; average "+timer.ElapsedMilliseconds/20.0+" ms/frame");bmp.Save(@"work\stress600.png");}
 board.Export(@"work\stress600-export.png");Svg.Save(doc,@"work\stress600.svg");}
 Console.WriteLine("PASS reopen, large render, moving shape, PNG and SVG");return 0;
}catch(Exception ex){Console.WriteLine(ex);return 1;}}
}}
