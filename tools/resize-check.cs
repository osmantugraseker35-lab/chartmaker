using System;using System.Drawing;using System.Drawing.Drawing2D;using System.Windows.Forms;
namespace Akis{class ResizeCheck{
[STAThread]static void Main(){
 foreach(var kind in new[]{Shape.Start,Shape.End,Shape.Terminal,Shape.Process,Shape.Delay,Shape.Display})
 foreach(var size in new[]{new SizeF(56,240),new SizeF(240,36),new SizeF(56,56),new SizeF(300,200)}){
 var rect=new RectangleF(30,30,size.Width,size.Height);
 using(var p=Style.Path(kind,rect)){
 var b=p.GetBounds();if(b.Left<rect.Left-.01 || b.Top<rect.Top-.01||b.Right>rect.Right+.01||b.Bottom>rect.Bottom+.01)throw new Exception(kind+" escapes "+b);
 if(!p.IsVisible(rect.X+rect.Width/2,rect.Y+rect.Height/2))throw new Exception(kind+" empty middle");
 }
 Console.WriteLine("PASS "+kind+" "+size);
 }
 using(var board=new Board()){var d=new Chart();var b=d.Add(Shape.Start,100,175);b.W=56;b.H=240;board.Reset(d);board.Export(@"work\resized-fixed.png");Svg.Save(d,@"work\resized-fixed.svg");}
}}}
