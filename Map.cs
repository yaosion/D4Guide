using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public class Map : Panel {
    public Plan Plan;
    public float Step=21;
    float offsetX,offsetY;
    Point drag;
    public Map() {
        DoubleBuffered=true;
        BackColor=Color.FromArgb(14,21,29);
        Cursor=Cursors.SizeAll;
        ResizeRedraw=true;
        MouseDown+=(s,e)=>{drag=e.Location; Focus();};
        MouseMove+=(s,e)=>{
            if(Capture && e.Button==MouseButtons.Left) {Shift((e.X-drag.X)/Step,(e.Y-drag.Y)/Step);drag=e.Location;}
        };
        MouseWheel+=(s,e)=>Zoom(e.Delta>0?1.1f:1/1.1f);
        Resize+=(s,e)=>Constrain();
    }
    static float Clamp(float v,float radius){return Math.Max(-radius,Math.Min(radius,v));}
    void Constrain() {
        if(Plan==null || Width<=0 || Height<=0)return;
        // Clamp to the union of the board rectangles, not the empty corners of a bounding box.
        float rx=10.5f+Width*.5f/Step-Math.Min(8,Width*.42f/Step);
        float ry=10.5f+Height*.5f/Step-Math.Min(8,Height*.42f/Step);
        float best=float.MaxValue,xx=0,yy=0;
        foreach(var b in Plan.boards) {
            float x=b.x*21+offsetX,y=b.y*21+offsetY;
            float dx=Clamp(x,rx)-x,dy=Clamp(y,ry)-y;
            float d=dx*dx+dy*dy;
            if(d<best){best=d;xx=dx;yy=dy;}
        }
        offsetX+=xx;offsetY+=yy;
        // Also bound the viewport by the closest planned node at high zoom
        // or at empty corners of a sparse starter board.
        best=float.MaxValue;
        foreach(var b in Plan.boards)foreach(var n in b.nodes) {
            if(!n.active)continue;
            float x=b.x*21+n.x-10+offsetX,y=b.y*21+n.y-10+offsetY;
            float dx=Clamp(x,Width*.38f/Step)-x,dy=Clamp(y,Height*.38f/Step)-y;
            float d=dx*dx+dy*dy;
            if(d<best){best=d;xx=dx;yy=dy;}
        }
        if(best<float.MaxValue){offsetX+=xx;offsetY+=yy;}
        Invalidate();
    }
    public void CheckBounds() {
        foreach(float scale in new[]{3f,21f,48f}) {
            Step=scale;
            foreach(int x in new[]{-1,0,1})foreach(int y in new[]{-1,0,1}) {
                Shift(x*10000,y*10000);
                if(!Plan.boards.Any(b=>b.nodes.Any(n=>n.active &&
                    Math.Abs((b.x*21+n.x-10+offsetX)*Step)<Width*.4f &&
                    Math.Abs((b.y*21+n.y-10+offsetY)*Step)<Height*.4f)))
                    throw new Exception("参考盘移出视野");
            }
        }
        Fit();
    }
    public void Shift(float x,float y) {offsetX+=x;offsetY+=y;Constrain();}
    public void Zoom(float factor) {Step=Math.Min(48,Math.Max(3,Step*factor));Constrain();}
    public void Locate(Board b,float dx,float dy) {
        offsetX=-b.x*21+dx;offsetY=-b.y*21+dy;Constrain();
    }
    public void Center(Board b) {
        if(b==null)return;
        Step=Math.Max(8,Math.Min(Width,Height)/22f);
        Locate(b,0,0);
    }
    public void Fit() {
        if(Plan==null)return;
        int left=Plan.boards.Min(b=>b.x),right=Plan.boards.Max(b=>b.x);
        int top=Plan.boards.Min(b=>b.y),bottom=Plan.boards.Max(b=>b.y);
        offsetX=-(left+right)*10.5f;offsetY=-(top+bottom)*10.5f;
        Step=Math.Min(Width/(float)((right-left+1)*21+1),Height/(float)((bottom-top+1)*21+1));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g=e.Graphics;
        if(Plan==null) {
            TextRenderer.DrawText(g,"导入后可切换同一链接的方案\n\n拖动平移   ·   滚轮缩放\n\n游戏打开巅峰盘后按 F8 自动跟随\n无法识别时可按 F7 手动校准",Font,ClientRectangle,
                Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            return;
        }
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float k=Step;
        var origin=new PointF(Width*.5f+(offsetX-10)*k,Height*.5f+(offsetY-10)*k);
        var lit=Plan.boards.SelectMany(b=>b.nodes.Where(n=>n.active).Select(n=>new Point(b.x*21+n.x,b.y*21+n.y)));
        var active=new System.Collections.Generic.HashSet<Point>(lit);
        using(var line=new Pen(Color.FromArgb(250,190,88),Math.Max(1,k*.15f)))
        using(var border=new Pen(Color.FromArgb(54,76,93)))
        using(var inactive=new SolidBrush(Color.FromArgb(63,83,100)))
        using(var route=new SolidBrush(Color.FromArgb(255,204,107))) {
            foreach(var p in active) {
                float x=origin.X+p.X*k,y=origin.Y+p.Y*k;
                if(active.Contains(new Point(p.X+1,p.Y)))g.DrawLine(line,x,y,x+k,y);
                if(active.Contains(new Point(p.X,p.Y+1)))g.DrawLine(line,x,y,x,y+k);
            }
            foreach(Board b in Plan.boards) {
                float bx=origin.X+b.x*21*k,by=origin.Y+b.y*21*k;
                g.DrawRectangle(border,bx-.5f*k,by-.5f*k,21*k,21*k);
                foreach(Cell n in b.nodes) {
                    float x=bx+n.x*k,y=by+n.y*k;
                    if(x< -k || y< -k || x>Width+k || y>Height+k)continue;
                    bool special=n.type=="socket" || n.type=="gate" || n.type=="start";
                    float r=(special || n.type=="4" ? .41f : n.active ? .31f : .18f)*k;
                    Brush fill=n.type=="socket"?Brushes.Orchid:n.type=="start"?Brushes.Turquoise:
                        n.active && n.type=="4"?Brushes.Coral:n.active?route:inactive;
                    if(special || n.type=="4")
                        g.FillPolygon(fill,new[]{new PointF(x,y-r),new PointF(x+r,y),new PointF(x,y+r),new PointF(x-r,y)});
                    else g.FillEllipse(fill,x-r,y-r,r*2,r*2);
                }
                string label=k>=12?b.ToString():b.order.ToString();
                TextRenderer.DrawText(g,label,Font,new Point((int)bx,(int)by),Color.LightCyan,BackColor);
            }
        }
    }
}
