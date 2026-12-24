using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

public sealed class EquipmentPanel : Panel {
    Plan current;
    public Plan Current {get {return current;}}
    bool filtered;
    const TextFormatFlags Flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;

    public EquipmentPanel() {
        AutoScroll=true;
        DoubleBuffered=true;
        ResizeRedraw=true;
        BackColor=Color.FromArgb(16,24,34);
        MouseDown+=(s,e)=>Focus();
    }
    public string Display(Plan plan,bool onlyMaster) {
        current=plan;
        filtered=onlyMaster;
        AutoScrollPosition=Point.Empty;
        MeasureRows();
        Invalidate();
        if(plan==null)return "";
        int total=plan.gear.Sum(item=>item.affixes.Count(a=>a.master));
        return plan.gear.Length+" 件装备   ·   "+total+" 条精造";
    }
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e);
        MeasureRows();
    }
    void MeasureRows() {
        int height=Rows(null);
        if(height!=AutoScrollMinSize.Height)AutoScrollMinSize=new Size(0,height);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        Rows(e.Graphics);
    }
    int Line(Graphics g,int y,string text,Color color,bool header=false) {
        int inset=header?12:18;
        int width=Math.Max(60,ClientSize.Width-inset-10);
        int h=TextRenderer.MeasureText(text,Font,new Size(width,int.MaxValue),Flags).Height;
        int pad=header?7:3;
        int top=y+AutoScrollPosition.Y;
        if(g!=null && top+h+2*pad>0 && top<ClientSize.Height) {
            if(header)using(var bg=new SolidBrush(Color.FromArgb(37,55,72)))
                g.FillRectangle(bg,0,top,ClientSize.Width,h+2*pad);
            TextRenderer.DrawText(g,text,Font,new Rectangle(inset,top+pad,width,h),color,Flags);
        }
        return y+h+2*pad;
    }
    int Rows(Graphics g) {
        if(current==null || current.gear.Length==0)
            return Line(g,12,current==null?"请先导入暗黑核链接":"该方案没有装备数据",Color.Wheat);
        int y=0;
        foreach(var item in current.gear) {
            if(filtered && !item.affixes.Any(a=>a.master))continue;
            y=Line(g,y,item.kind+(item.name==""?"":"   ·   "+item.name),Color.PaleTurquoise,true)+4;
            if(!filtered && !String.IsNullOrEmpty(item.sockets))
                y=Line(g,y,item.sockets,Color.FromArgb(208,177,255));
            if(item.affixes.Length==0)y=Line(g,y,"未设置词条",Color.LightSteelBlue);
            foreach(var a in item.affixes)
                if(!filtered || a.master)
                    y=Line(g,y,a.ToString(),a.master?Color.Orange:Color.WhiteSmoke);
            y+=9;
        }
        return y==0?Line(g,12,"该方案没有精造词条",Color.Wheat):y;
    }
}
