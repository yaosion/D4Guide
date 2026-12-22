using System;
using System.Drawing;
using System.Windows.Forms;

sealed class Calibration : Form {
    public Rectangle CaptureArea;
    public int Pitch;
    readonly Rectangle area;
    Point? start;
    Point cursor;
    public Calibration(Rectangle screen, int panelRight) {
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        Bounds=screen;
        area=Rectangle.FromLTRB(Math.Max(0,panelRight-screen.Left+4),0,screen.Width,screen.Height);
        BackColor=Color.Black;
        Opacity=.48;
        DoubleBuffered=true;
        ShowInTaskbar=false;
        TopMost=true;
        Cursor=Cursors.Cross;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
        MouseDown+=(s,e)=>{
            if(e.Button!=MouseButtons.Left){Close();return;}
            start=cursor=e.Location; Invalidate();
        };
        MouseMove+=(s,e)=>{cursor=e.Location;Invalidate();};
        MouseUp+=(s,e)=>{
            if(!start.HasValue)return;
            cursor=e.Location;
            int pitch=Distance();
            Rectangle r=Box();
            if(pitch>=8 && pitch<=130 && r.Contains(start.Value) && r.Contains(cursor)
                && area.Contains(r)) {
                CaptureArea=RectangleToScreen(r);
                Pitch=pitch;
                DialogResult=DialogResult.OK;
            } else {start=null;Invalidate();}
        };
    }
    int Distance() {
        return (int)Math.Round(Math.Sqrt(Math.Pow(start.Value.X-cursor.X,2)+Math.Pow(start.Value.Y-cursor.Y,2)));
    }
    Rectangle Box() {
        Point p=start??cursor;
        return new Rectangle(p.X-260,p.Y-195,520,390);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var r=Box();
        e.Graphics.DrawRectangle(area.Contains(r)?Pens.Aqua:Pens.Red,r);
        using(var f=new Font("Microsoft YaHei UI",14,FontStyle.Bold))
            e.Graphics.DrawString("在游戏盘面中央，从一个节点中心拖到相邻一格的节点中心\n让青框只包含可移动的盘面，避开侧栏和提示框。Esc 取消。",f,Brushes.White,area.Left+12,20);
        if(start.HasValue) {
            e.Graphics.DrawLine(Pens.Yellow,start.Value,cursor);
            e.Graphics.DrawString(Distance()+" px",SystemFonts.CaptionFont,Brushes.Yellow,cursor.X+10,cursor.Y+10);
        }
    }
}
