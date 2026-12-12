using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Akis {
class Board:Control {
    public Chart Doc=Chart.Example();
    public List<Box> Sel=new List<Box>();
    public Edge Wire;
    public Box Source;
    public bool Linking, ReadOnly, Erasing;
    public Box Active;
    public Box Fault;
    public Edge Traversed;
    public bool ShowGrid=true, Snap=true;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Ortho {get{return Doc.OrthogonalArrows==true;}set{Doc.OrthogonalArrows=value;}}
    public float Zoom=1;
    float ox,oy;
    Point start, last;
    PointF panFrom;
    bool dragging,panning,moved,rubber,resizing;
    int handle=-1;
    Box resized; // the shape whose handle is held
    RectangleF startBounds,rubberRect;
    readonly Dictionary<string,PointF> dragFrom=new Dictionary<string,PointF>();
    float vGuide=float.NaN,hGuide=float.NaN;
    public event Action Changed, State;
    public event Action EditRequested;
    readonly List<Chart> undo=new List<Chart>(),redo=new List<Chart>();

    public Board(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Style.Canvas;TabStop=true;}
    public Box Selected {get{return Sel.Count>0?Sel[0]:null;}}
    public bool CanUndo {get{return undo.Count>0;}}
    public bool CanRedo {get{return redo.Count>0;}}

    public void UpdateState(){Invalidate();if(State!=null)State();}
    void Modified(){UpdateState();if(Changed!=null)Changed();}
    void Front(Box b){if(b!=null && Sel.Remove(b))Sel.Insert(0,b);}
    void Remember(){undo.Add(Doc.Copy());if(undo.Count>80)undo.RemoveAt(0);redo.Clear();}
    public void Modify(Action action){
        var keep=redo.ToList();Remember();action();
        if(undo[undo.Count-1].ToBytes().SequenceEqual(Doc.Copy().ToBytes())){undo.RemoveAt(undo.Count-1);redo.AddRange(keep);UpdateState();return;} // aligning shapes already in line is no change
        Modified();}
    public void Reset(Chart doc){Doc=doc;undo.Clear();redo.Clear();ClearSelection();Fit();}

    void ClearSelection(){Erasing=false;Sel.Clear();Source=null;Wire=null;Linking=false;Cursor=Cursors.Default;}
    public void ClearSel(){Sel.Clear();Wire=null;Source=null;UpdateState();}
    public void SelectAll(){Sel.Clear();Sel.AddRange(Doc.Boxes);Wire=null;UpdateState();}
    public void EraseMode(){bool on=!Erasing;ClearSelection();Erasing=on;Cursor=on?Cursors.Cross:Cursors.Default;UpdateState();}
    public void LinkMode(bool on){Erasing=false;Source=null;Linking=on;Cursor=on?Cursors.Cross:Cursors.Default;UpdateState();}

    public void History(bool back){var a=back?undo:redo;var b=back?redo:undo;if(a.Count==0)return;b.Add(Doc.Copy());Doc=a[a.Count-1];a.RemoveAt(a.Count-1);ClearSelection();Modified();}

    public void Remove(){
        if(Sel.Count>0){var pick=Sel.ToList();if(Source!=null && pick.Contains(Source))Source=null;Modify(delegate{foreach(var b in pick){Doc.Edges.RemoveAll(e=>e.From==b.Id || e.To==b.Id);Doc.Boxes.Remove(b);}Sel.Clear();});} // an arrow from a deleted shape would make the file unopenable
        else if(Wire!=null){var w=Wire;Modify(delegate{Doc.Edges.Remove(w);Wire=null;});}
    }

    // A file opens only with shape centres within ±1,000,000 (Chart.Validate); moving never goes past that.
    static float Lim(float v){return Math.Max(-1000000f,Math.Min(1000000f,v));}
    public void Nudge(float dx,float dy){
        if(Sel.Count==0)return;
        Modify(delegate{foreach(var b in Sel){b.X=Lim(b.X+dx);b.Y=Lim(b.Y+dy);}});
    }

    public Box Add(Shape k){
        PointF p=World(new Point(Width/2,Height/2));float x=p.X,y=p.Y;
        while(Doc.Boxes.Any(b=>Math.Abs(b.X-x)<44 && Math.Abs(b.Y-y)<32)){x+=25;y+=25;}
        Box made=null;
        Modify(delegate{Sel.Clear();Wire=null;made=Doc.Add(k,Lim(x),Lim(y));Sel.Add(made);});
        return made;
    }

    public void Duplicate(){
        if(Sel.Count==0)return;
        Chart part=Doc.Fragment(Sel,26,26);
        Modify(delegate{Sel.Clear();foreach(var b in part.Boxes){b.X=Lim(b.X);b.Y=Lim(b.Y);Doc.Boxes.Add(b);Sel.Add(b);}foreach(var e in part.Edges)Doc.Edges.Add(e);});
    }

    public void Paste(Chart part){
        if(part==null || part.Boxes.Count==0)return;
        Chart copy=part.Fragment(part.Boxes,26,26);
        Modify(delegate{Sel.Clear();foreach(var b in copy.Boxes){b.X=Lim(b.X);b.Y=Lim(b.Y);Doc.Boxes.Add(b);Sel.Add(b);}foreach(var e in copy.Edges)Doc.Edges.Add(e);});
    }

    PointF World(Point p){return new PointF((p.X-ox)/Zoom,(p.Y-oy)/Zoom);}

    public void Fit(){
        RectangleF r=Doc.Bounds();
        float w=Math.Max(1,Width-84),h=Math.Max(1,Height-70);
        Zoom=Math.Max(.02f,Math.Min(1.25f,Math.Min(w/r.Width,h/r.Height)));
        ox=Width/2f-(r.X+r.Width/2)*Zoom;oy=Height/2f-(r.Y+r.Height/2)*Zoom;UpdateState();
    }
    public void ZoomTo(float z){ScaleAt(z/Zoom,new Point(Width/2,Height/2));}
    // Centre the viewport on one shape and make it the selection. Used by the
    // run-time fault report so the broken shape is impossible to miss.
    public void Reveal(Box b){        if(b==null)return;
        Sel.Clear();Sel.Add(b);Wire=null;
        RectangleF r=b.Bounds();
        if(Zoom<.6f)Zoom=.85f;
        ox=Width/2f-(r.X+r.Width/2)*Zoom;oy=Height/2f-(r.Y+r.Height/2)*Zoom;
        UpdateState();
    }
    // Pan just enough to keep the running step on screen; never rescale, so the
    // canvas does not jump between steps.
    public void KeepVisible(Box b){
        if(b==null)return;
        RectangleF r=b.Bounds();r.Inflate(48,48);
        float left=r.X*Zoom+ox,top=r.Y*Zoom+oy,right=left+r.Width*Zoom,bottom=top+r.Height*Zoom;
        bool moved=false;
        if(left<0){ox-=left-16;moved=true;}
        if(top<0){oy-=top-16;moved=true;}
        if(right>Width){ox-=right-Width+16;moved=true;}
        if(bottom>Height){oy-=bottom-Height+16;moved=true;}
        if(moved)UpdateState();
    }
    public void ScaleAt(float factor,Point at){PointF p=World(at);Zoom=Math.Max(.02f,Math.Min(4,Zoom*factor));ox=at.X-p.X*Zoom;oy=at.Y-p.Y*Zoom;UpdateState();}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);ScaleAt((float)Math.Pow(1.15,e.Delta/120.0),e.Location);}

    public static PointF Boundary(Shape kind,RectangleF from,RectangleF to){
        float cx=from.X+from.Width/2,cy=from.Y+from.Height/2;
        float tx=to.X+to.Width/2,ty=to.Y+to.Height/2;
        float dx=tx-cx,dy=ty-cy;
        float dist=(float)Math.Sqrt(dx*dx+dy*dy);
        if(dist<.001f)return new PointF(cx,cy);
        dx/=dist;dy/=dist;float low=0,high=Math.Max(from.Width,from.Height)*1.4f;
        using(var p=Style.Path(kind,from)){
            for(int i=0;i<16;i++){float m=(low+high)/2;if(p.IsVisible(cx+dx*m,cy+dy*m))low=m;else high=m;}
        }
        return new PointF(cx+dx*low,cy+dy*low);
    }

    // Shape lookup for routing; rebuilt only when the chart's shapes change, so a 600-shape chart stays smooth.
    Dictionary<string,Box> routeMap;List<Box> routeList;int routeCount=-1;
    Dictionary<string,Box> RouteMap(){
        if(routeMap==null || routeList!=Doc.Boxes || routeCount!=Doc.Boxes.Count){routeMap=new Dictionary<string,Box>();foreach(var x in Doc.Boxes)routeMap[x.Id]=x;routeList=Doc.Boxes;routeCount=Doc.Boxes.Count;}
        return routeMap;
    }
    public PointF[] RouteFor(Edge e){
        var map=RouteMap();
        Box a,b;
        if(!map.TryGetValue(e.From,out a) || !map.TryGetValue(e.To,out b)){routeMap=null;map=RouteMap();if(!map.TryGetValue(e.From,out a) || !map.TryGetValue(e.To,out b))return null;}
        RectangleF ra=a.Bounds(),rb=b.Bounds();
        if(!(Doc.OrthogonalArrows??e.Ortho)){
            return new[]{Boundary(a.Kind,ra,rb),Boundary(b.Kind,rb,ra)};
        }
        float acx=ra.X+ra.Width/2,acy=ra.Y+ra.Height/2,bcx=rb.X+rb.Width/2,bcy=rb.Y+rb.Height/2;
        bool gapX=rb.Left>=ra.Right+8 || ra.Left>=rb.Right+8;
        bool gapY=rb.Top>=ra.Bottom+8 || ra.Top>=rb.Bottom+8;
        bool vertical;
        if(gapY && !gapX)vertical=true;
        else if(gapX && !gapY)vertical=false;
        else vertical=Math.Abs(bcy-acy)>=Math.Abs(bcx-acx);
        if(vertical){
            float sy=bcy>acy?ra.Bottom:ra.Top,ey=bcy>acy?rb.Top:rb.Bottom,my=(sy+ey)/2;
            return DistinctSegments(new PointF(acx,sy),new PointF(acx,my),new PointF(bcx,my),new PointF(bcx,ey));
        }else{
            float sx=bcx>acx?ra.Right:ra.Left,ex=bcx>acx?rb.Left:rb.Right,mx=(sx+ex)/2;
            return DistinctSegments(new PointF(sx,acy),new PointF(mx,acy),new PointF(mx,bcy),new PointF(ex,bcy));
        }
    }

    static PointF[] DistinctSegments(params PointF[] points){
        PointF[] route=points.Where((point,i)=>i==0 || point!=points[i-1]).ToArray();
        return route.Length>1?route:null;
    }

    internal static RectangleF EdgeLabelBounds(PointF[] points,SizeF size){
        PointF anchor=LabelAnchor(points);
        int segment=0;float nearest=float.MaxValue;
        for(int i=0;i<points.Length-1;i++){
            float distance=Distance(anchor,points[i],points[i+1]);
            if(distance<nearest){nearest=distance;segment=i;}
        }
        float dx=points[segment+1].X-points[segment].X,dy=points[segment+1].Y-points[segment].Y;
        float length=(float)Math.Sqrt(dx*dx+dy*dy);
        float nx=length<.001f?0:-dy/length,ny=length<.001f?-1:dx/length;
        if(ny>0 || (Math.Abs(ny)<.001f && nx<0)){nx=-nx;ny=-ny;}
        float offset=Math.Abs(nx)*size.Width/2+Math.Abs(ny)*size.Height/2+7;
        return new RectangleF(anchor.X+nx*offset-size.Width/2,anchor.Y+ny*offset-size.Height/2,size.Width,size.Height);
    }

    static float Distance(PointF p,PointF a,PointF b){
        float dx=b.X-a.X,dy=b.Y-a.Y,d=dx*dx+dy*dy;
        float t=d==0?0:Math.Max(0,Math.Min(1,((p.X-a.X)*dx+(p.Y-a.Y)*dy)/d));
        float x=p.X-a.X-t*dx,y=p.Y-a.Y-t*dy;return (float)Math.Sqrt(x*x+y*y);
    }
    static float Distance(PointF p,PointF[] pts){
        float best=float.MaxValue;
        for(int i=0;i+1<pts.Length;i++)best=Math.Min(best,Distance(p,pts[i],pts[i+1]));
        return best;
    }
    internal static PointF LabelAnchor(PointF[] pts){
        float total=0;for(int i=0;i+1<pts.Length;i++)total+=(float)Math.Sqrt(Math.Pow(pts[i+1].X-pts[i].X,2)+Math.Pow(pts[i+1].Y-pts[i].Y,2));
        float walk=0;
        for(int i=0;i+1<pts.Length;i++){
            float len=(float)Math.Sqrt(Math.Pow(pts[i+1].X-pts[i].X,2)+Math.Pow(pts[i+1].Y-pts[i].Y,2));
            if(walk+len>=total/2 && len>0){float t=(total/2-walk)/len;return new PointF(pts[i].X+(pts[i+1].X-pts[i].X)*t,pts[i].Y+(pts[i+1].Y-pts[i].Y)*t);}
            walk+=len;
        }
        return pts[pts.Length-1];
    }

    Box Hit(PointF p){for(int i=Doc.Boxes.Count-1;i>=0;i--){var b=Doc.Boxes[i];using(var path=Style.Path(b.Kind,b.Bounds()))if(path.IsVisible(p))return b;}return null;}
    bool InSel(PointF p){foreach(var b in Sel)using(var path=Style.Path(b.Kind,b.Bounds()))if(path.IsVisible(p))return true;return false;}
    Edge HitEdge(PointF p){
        foreach(var e in Doc.Edges.AsEnumerable().Reverse()){var pts=RouteFor(e);if(pts==null)continue;
            if(Distance(p,pts)<7/Zoom)return e;
            if(e.Label.Length>0){float w=Math.Max(34,e.Label.Length*9.4f);if(EdgeLabelBounds(pts,new SizeF(w,24)).Contains(p))return e;}}
        return null;
    }
    PointF[] HandlePoints(){
        if(Sel.Count!=1)return new PointF[0];
        RectangleF r=Sel[0].Bounds();
        return new[]{new PointF(r.Left,r.Top),new PointF(r.X+r.Width/2,r.Top),new PointF(r.Right,r.Top),new PointF(r.Right,r.Y+r.Height/2),
                     new PointF(r.Right,r.Bottom),new PointF(r.X+r.Width/2,r.Bottom),new PointF(r.Left,r.Bottom),new PointF(r.Left,r.Y+r.Height/2)};
    }
    int HitHandle(Point screen){
        var hs=HandlePoints();if(hs.Length==0)return -1;
        RectangleF shown=Sel[0].Bounds();if(shown.Width*Zoom<28||shown.Height*Zoom<28)return -1; // zoomed far out the handles would cover the shape: it moves instead
        for(int i=0;i<hs.Length;i++){float sx=hs[i].X*Zoom+ox,sy=hs[i].Y*Zoom+oy;
            if(Math.Abs(screen.X-sx)<=7 && Math.Abs(screen.Y-sy)<=7)return i;}
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);Focus();start=e.Location;moved=false;
        if(e.Button==MouseButtons.Middle){panning=true;Capture=true;panFrom=new PointF(ox,oy);Cursor=Cursors.SizeAll;return;}
        if(ReadOnly)return;
        var p=World(e.Location);
        if(e.Button==MouseButtons.Right){
            if(!InSel(p)){Sel.Clear();var hb=Hit(p);if(hb!=null)Sel.Add(hb);Wire=hb==null?HitEdge(p):null;}
            else Front(Hit(p)); // Düzenle and the breakpoint act on the shape clicked, not the first selected
            UpdateState();return;
        }
        if(e.Button!=MouseButtons.Left)return;
        if(Erasing){
            var b=Hit(p);
            if(b!=null){Sel.Clear();Sel.Add(b);Remove();Sel.Clear();}
            else{var target=HitEdge(p);if(target!=null)Modify(delegate{Doc.Edges.Remove(target);});}
            return;
        }
        if(Linking){
            var b=Hit(p);
            if(b!=null){
                if(Source!=null && !Doc.Boxes.Contains(Source))Source=null;
                if(Source==null){Source=b;Sel.Clear();Sel.Add(b);Wire=null;}
                else if(Source!=b){
                    var from=Source;var dest=b;var existing=Doc.Edges.FirstOrDefault(v=>v.From==from.Id && v.To==dest.Id);
                    if(existing==null)Modify(delegate{
                        string label="";
                        if(Engine.IsBranch(from.Kind)){var exits=Doc.Out(from).ToList();if(!exits.Any(v=>Engine.IsYes(v.Label)))label="Evet";else if(!exits.Any(v=>Engine.IsNo(v.Label)))label="Hayır";}
                        var made=Doc.Link(from,dest,label);Sel.Clear();Sel.Add(dest);Wire=made;});
                    else {Sel.Clear();Sel.Add(dest);Wire=existing;}
                    Source=null;LinkMode(false);
                }
            }
            UpdateState();return;
        }
        int h=HitHandle(e.Location);
        if(h>=0){resizing=true;handle=h;resized=Sel[0];startBounds=resized.Bounds();Capture=true;return;} // undo step is taken on the first real move
        Box hit=Hit(p);
        if(hit!=null){
            bool ctrl=(ModifierKeys & Keys.Control)==Keys.Control;
            if(ctrl && Sel.Contains(hit)){Sel.Remove(hit);UpdateState();return;}
            if(!Sel.Contains(hit)){if(!ctrl)Sel.Clear();Sel.Add(hit);}
            Wire=null;
            dragFrom.Clear();foreach(var s in Sel)dragFrom[s.Id]=new PointF(s.X,s.Y);
            dragging=true;Capture=true;UpdateState();return;
        }
        Edge edge=HitEdge(p);
        if(edge!=null){Sel.Clear();Wire=edge;UpdateState();return;}
        if((ModifierKeys & Keys.Control)==Keys.Control){
            rubber=true;rubberRect=new RectangleF(p.X,p.Y,0,0);
        }else{
            Sel.Clear();Wire=null;panning=true;panFrom=new PointF(ox,oy);Cursor=Cursors.SizeAll;
        }
        Capture=true;UpdateState();
    }

    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        last=e.Location;
        if(panning){ox=panFrom.X+e.X-start.X;oy=panFrom.Y+e.Y-start.Y;Invalidate();return;}
        if(dragging && Sel.Count>0){
            // Ctrl+A, Ctrl+D or Ctrl+V while the mouse is down changes the selection: that drag ends here
            if(Sel.Any(s=>!dragFrom.ContainsKey(s.Id))){bool pending=moved;dragging=moved=false;vGuide=hGuide=float.NaN;if(pending)Modified();else Invalidate();return;}
            int rawX=e.X-start.X,rawY=e.Y-start.Y;
            if(!moved && Math.Abs(rawX)+Math.Abs(rawY)<4)return;
            if(!moved){Remember();moved=true;}
            var lead=Sel[0];var from=dragFrom[lead.Id];
            float dx=rawX/Zoom,dy=rawY/Zoom;
            float nx=from.X+dx,ny=from.Y+dy;
            bool free=(ModifierKeys & Keys.Alt)==Keys.Alt;
            if(Snap && !free){nx=(float)Math.Round(nx/8f)*8f;ny=(float)Math.Round(ny/8f)*8f;}
            vGuide=float.NaN;hGuide=float.NaN;
            if(!free){
                float tol=7/Zoom,adjX=0,adjY=0,bx=tol,by=tol;
                SizeF size=lead.Bounds().Size;
                RectangleF pr=new RectangleF(nx-size.Width/2,ny-size.Height/2,size.Width,size.Height);
                foreach(var o in Doc.Boxes){
                    if(Sel.Contains(o))continue;
                    RectangleF or=o.Bounds();float ocx=or.X+or.Width/2,ocy=or.Y+or.Height/2;
                    float pcx=pr.X+pr.Width/2,pcy=pr.Y+pr.Height/2;
                    foreach(float a in new[]{pr.Left,pcx,pr.Right})foreach(float b in new[]{or.Left,ocx,or.Right}){
                        float d=b-a;if(Math.Abs(d)<bx){bx=Math.Abs(d);adjX=d;vGuide=b;}}
                    foreach(float a in new[]{pr.Top,pcy,pr.Bottom})foreach(float b in new[]{or.Top,ocy,or.Bottom}){
                        float d=b-a;if(Math.Abs(d)<by){by=Math.Abs(d);adjY=d;hGuide=b;}}
                }
                nx+=adjX;ny+=adjY;
            }
            float offX=nx-from.X,offY=ny-from.Y;
            foreach(var s in Sel){var o=dragFrom[s.Id];s.X=Lim(o.X+offX);s.Y=Lim(o.Y+offY);}
            Invalidate();return;
        }
        if(resizing && Sel.Count==1 && Sel[0]==resized){
            if(!moved && Math.Abs(e.X-start.X)+Math.Abs(e.Y-start.Y)<2)return;
            if(!moved){Remember();moved=true;}
            float dx=(e.X-start.X)/Zoom,dy=(e.Y-start.Y)/Zoom;
            RectangleF r=startBounds;
            float l=r.Left,t=r.Top,rt=r.Right,bt=r.Bottom;
            if(handle==0||handle==6||handle==7)l+=dx;
            if(handle==2||handle==3||handle==4)rt+=dx;
            if(handle==0||handle==1||handle==2)t+=dy;
            if(handle==4||handle==5||handle==6)bt+=dy;
            if(Snap && (ModifierKeys & Keys.Alt)!=Keys.Alt){
                l=(float)Math.Round(l/8f)*8f;rt=(float)Math.Round(rt/8f)*8f;
                t=(float)Math.Round(t/8f)*8f;bt=(float)Math.Round(bt/8f)*8f;
            }
            if(rt-l<56)rt=l+56;if(bt-t<36)bt=t+36;
            // a file only opens with shapes up to 4000 wide and high (Chart.Validate): stop growing there
            if(rt-l>4000){if(handle==0||handle==6||handle==7)l=rt-4000;else rt=l+4000;}
            if(bt-t>4000){if(handle==0||handle==1||handle==2)t=bt-4000;else bt=t+4000;}
            var b=Sel[0];b.X=Lim((l+rt)/2);b.Y=Lim((t+bt)/2);b.W=rt-l;b.H=bt-t;
            Invalidate();return;
        }
        if(rubber){
            PointF p0=World(new Point(Math.Min(start.X,last.X),Math.Min(start.Y,last.Y)));
            PointF p1=World(new Point(Math.Max(start.X,last.X),Math.Max(start.Y,last.Y)));
            rubberRect=new RectangleF(p0.X,p0.Y,Math.Max(1,p1.X-p0.X),Math.Max(1,p1.Y-p0.Y));
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if((dragging || resizing) && moved)Modified();
        if(rubber){
            if(rubberRect.Width*Zoom>3 && rubberRect.Height*Zoom>3){
                if((ModifierKeys & Keys.Control)!=Keys.Control)Sel.Clear();
                foreach(var b in Doc.Boxes)if(rubberRect.IntersectsWith(b.Bounds()) && !Sel.Contains(b))Sel.Add(b);
            }
            rubber=false;UpdateState();
        }
        dragging=panning=resizing=false;Capture=false;handle=-1;vGuide=hGuide=float.NaN;
        Cursor=(Linking||Erasing)?Cursors.Cross:Cursors.Default;
    }
    // Capture lost mid-drag (Alt+Tab, a popup): the shapes have already moved, so report the change;
    // otherwise the chart is not marked unsaved and closing would not ask to save.
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(Capture)return;
        bool pending=(dragging || resizing) && moved;
        dragging=panning=resizing=false;rubber=false;moved=false;handle=-1;vGuide=hGuide=float.NaN;
        if(pending)Modified();
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e){
        base.OnMouseDoubleClick(e);
        if(e.Button==MouseButtons.Left && !Linking && !Erasing && (Sel.Count>0 || Wire!=null)){Front(Hit(World(e.Location)));dragging=false;Capture=false;if(EditRequested!=null)EditRequested();}
    }

    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;
        if(ShowGrid){
            float gap=24*Zoom;while(gap<13)gap*=2;
            using(var brush=new SolidBrush(Color.FromArgb(212,219,217)))
                for(float x=ox%gap;x<Width;x+=gap)for(float y=oy%gap;y<Height;y+=gap)g.FillRectangle(brush,x,y,1.5f,1.5f);
        }
        g.TranslateTransform(ox,oy);g.ScaleTransform(Zoom,Zoom);
        DrawDoc(g,true);
        if(!float.IsNaN(vGuide))using(var pen=new Pen(Color.FromArgb(216,74,74),1.2f/Zoom))g.DrawLine(pen,vGuide,-100000,vGuide,100000);
        if(!float.IsNaN(hGuide))using(var pen=new Pen(Color.FromArgb(216,74,74),1.2f/Zoom))g.DrawLine(pen,-100000,hGuide,100000,hGuide);
        DrawHandles(g);
        g.ResetTransform();
        if(rubber){
            RectangleF rr=RectangleF.FromLTRB(Math.Min(start.X,last.X),Math.Min(start.Y,last.Y),Math.Max(start.X,last.X),Math.Max(start.Y,last.Y));
            if(rr.Width>0 && rr.Height>0){
                using(var pen=new Pen(Style.Accent,1){DashStyle=DashStyle.Dash})using(var fill=new SolidBrush(Color.FromArgb(30,18,107,99))){
                    g.FillRectangle(fill,rr);g.DrawRectangle(pen,rr.X,rr.Y,rr.Width,rr.Height);
                }
            }
        }
    }
    void DrawHandles(Graphics g){
        if(Sel.Count!=1 || Linking || Erasing)return;
        float s=9/Zoom;
        foreach(var p in HandlePoints())using(var fill=new SolidBrush(Color.White))using(var pen=new Pen(Style.Accent,1.4f/Zoom)){
            g.FillRectangle(fill,p.X-s/2,p.Y-s/2,s,s);g.DrawRectangle(pen,p.X-s/2,p.Y-s/2,s,s);
        }
    }

    public void DrawDoc(Graphics g,bool interactive){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
        using(var ink=new SolidBrush(Style.Ink))using(var fmt=Style.Center())using(var labelFont=Style.Font(13,true)){
            foreach(var e in Doc.Edges){
                var pts=RouteFor(e);if(pts==null)continue;
                bool hot=interactive && (Wire==e || Traversed==e);
                Color color=e.Stroke!=-1?Color.FromArgb(e.Stroke):(hot?Style.Accent:Color.FromArgb(83,99,110));
                float width=(e.Width>0?e.Width:2)*(hot?1.5f:1);
                RectangleF labelRect=RectangleF.Empty;
                if(e.Label.Length>0){var size=g.MeasureString(e.Label,labelFont);labelRect=EdgeLabelBounds(pts,new SizeF(size.Width+10,size.Height+4));}
                using(var pen=new Pen(color,width))using(var brush=new SolidBrush(color)){
                    if(e.Dashed)pen.DashStyle=DashStyle.Dash;
                    for(int i=0;i+1<pts.Length;i++){
                        if(i+2==pts.Length){
                            float dx=pts[i+1].X-pts[i].X,dy=pts[i+1].Y-pts[i].Y,len=(float)Math.Sqrt(dx*dx+dy*dy);
                            if(len<1)continue;dx/=len;dy/=len;
                            g.DrawLine(pen,pts[i],new PointF(pts[i+1].X-dx*7,pts[i+1].Y-dy*7));
                            float hw=5.2f,hl=11f;
                            g.FillPolygon(brush,new[]{pts[i+1],new PointF(pts[i+1].X-hl*dx+hw*dy,pts[i+1].Y-hl*dy-hw*dx),new PointF(pts[i+1].X-hl*dx-hw*dy,pts[i+1].Y-hl*dy+hw*dx)});
                        }else g.DrawLine(pen,pts[i],pts[i+1]);
                    }
                }
                if(!labelRect.IsEmpty)g.DrawString(e.Label,labelFont,ink,labelRect,fmt);
            }
            foreach(var b in Doc.Boxes){
                var r=b.Bounds();int k=(int)b.Kind;
                using(var path=Style.Path(b.Kind,r))using(var fill=new SolidBrush((b.Fill!=-1 || b.WhiteFill)?Color.FromArgb(b.Fill):Style.Fill[k]))
                using(var outline=new Pen(b.Stroke!=-1?Color.FromArgb(b.Stroke):Style.Line[k],1.6f)){
                    g.FillPath(fill,path);g.DrawPath(outline,path);Style.Detail(g,outline,b.Kind,r);
                    if(interactive && b.Breakpoint)using(var stop=new SolidBrush(Color.Firebrick))g.FillEllipse(stop,r.Left-5,r.Top-5,11,11);
                    if(interactive && Fault==b){var ring=r;ring.Inflate(7,7);using(var pen=new Pen(Color.FromArgb(198,52,52),3){DashStyle=DashStyle.Dash})using(var frame=Style.Path(b.Kind,ring))g.DrawPath(pen,frame);}
                    if(interactive && Active==b){var halo=r;halo.Inflate(5,5);using(var line=new Pen(Color.FromArgb(0,122,96),4))using(var frame=Style.Path(b.Kind,halo))g.DrawPath(line,frame);}
                    if(interactive && Sel.Contains(b)){
                        var sel=r;sel.Inflate(5,5);
                        if(Sel.Count==1)using(var selPath=Style.Path(b.Kind,sel))using(var pen=new Pen(Style.Accent,2){DashStyle=DashStyle.Dash})g.DrawPath(pen,selPath);
                    }
                }
                string caption=b.Kind==Shape.Delay?b.Label+"\n"+Engine.Number(b.DelaySeconds)+" sn":b.Label;
                RectangleF area=Style.TextRect(b.Kind,r);
                using(var f=Style.Fit(g,caption,b.Kind,area,b.FontSize))g.DrawString(caption,f,ink,area,fmt);
            }
            if(interactive && Sel.Count>1){
                RectangleF u=Sel[0].Bounds();for(int i=1;i<Sel.Count;i++)u=RectangleF.Union(u,Sel[i].Bounds());
                u.Inflate(6,6);using(var pen=new Pen(Style.Accent,1.6f){DashStyle=DashStyle.Dash})g.DrawRectangle(pen,u.X,u.Y,u.Width,u.Height);
            }
        }
    }

    public void Export(string file){
        RectangleF r=Doc.Bounds();r.Inflate(36,36);
        float scale=Math.Min(2,Math.Min(4096/r.Width,4096/r.Height));
        using(var bmp=new Bitmap(Math.Max(1,(int)Math.Ceiling(r.Width*scale)),Math.Max(1,(int)Math.Ceiling(r.Height*scale))))
        using(var g=Graphics.FromImage(bmp)){
            g.Clear(Color.White);g.ScaleTransform(scale,scale);g.TranslateTransform(-r.X,-r.Y);
            DrawDoc(g,false);Chart.Atomic(file,s=>bmp.Save(s,ImageFormat.Png));
        }
    }
}
}
