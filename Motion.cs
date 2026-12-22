using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

// Match independent textured patches, then vote for a single translation.
// All frames stay in memory. No game handles or input events are used.
public sealed class Motion : IDisposable {
    readonly Bitmap frame;
    readonly Graphics graphics;
    readonly int w,h;
    readonly byte[] pixels;
    byte[] prev,now;
    bool ready;
    public Motion(int width,int height) {
        w=width; h=height;
        frame=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        graphics=Graphics.FromImage(frame);
        pixels=new byte[w*h*4]; prev=new byte[w*h]; now=new byte[w*h];
    }
    public void Dispose(){graphics.Dispose();frame.Dispose();}
    public Point? Capture(Point origin) {
        graphics.CopyFromScreen(origin,Point.Empty,frame.Size,CopyPixelOperation.SourceCopy);
        var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,frame.PixelFormat);
        try {Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}
        finally {frame.UnlockBits(bits);}
        for(int i=0,j=0;i<now.Length;i++,j+=4)
            now[i]=(byte)((pixels[j]+2*pixels[j+1]+pixels[j+2])>>2);
        Point? shift=ready?Estimate(prev,now,w,h):Point.Empty;
        byte[] tmp=prev; prev=now; now=tmp; ready=true;
        return shift;
    }
    static int Error(byte[] a,byte[] b,int p,int q,int stride,int limit) {
        int cost=0;
        for(int y=-15;y<=15;y+=5) {
            int d=y*stride;
            for(int x=-15;x<=15;x+=5)
                cost+=Math.Abs(a[p+d+x]-b[q+d+x]);
            if(cost>=limit) break;
        }
        return cost;
    }
    public static Point? Estimate(byte[] a,byte[] b,int width,int height) {
        var votes=new List<Point>();
        int rx=Math.Min(116,width/4),ry=Math.Min(100,height/4);
        // Keep patches away from the frame edge so even large drags stay searchable.
        int mx=rx+32,my=ry+32;
        for(int row=0;row<4;row++) for(int col=0;col<5;col++) {
            int cx=mx+(width-2*mx)*col/4;
            int cy=my+(height-2*my)*row/3;
            int pos=cy*width+cx, contrast=0;
            for(int y=-12;y<=12;y+=6) for(int x=-12;x<=12;x+=6) {
                int p=pos+y*width+x;
                int score=Error(a,a,p,p+4*width+3,width,int.MaxValue);
                if(score>contrast) {contrast=score;cx=p%width;cy=p/width;}
            }
            if(contrast<380) continue;
            pos=cy*width+cx;
            int best=Error(a,b,pos,pos,width,10000),dx=0,dy=0;
            if(best>35) {
                int x0=Math.Max(-rx,15-cx),x1=Math.Min(rx,width-16-cx);
                int y0=Math.Max(-ry,15-cy),y1=Math.Min(ry,height-16-cy);
                // Probe contrasting pixels first. A coarse stride misses thin lines.
                int hi=0,lo=0;
                for(int j=-15;j<=15;j+=5)for(int i=-15;i<=15;i+=5) {
                    int k=j*width+i;
                    if(a[pos+k]>a[pos+hi])hi=k;
                    if(a[pos+k]<a[pos+lo])lo=k;
                }
                for(int y=y0;y<=y1 && best>0;y++) {
                    for(int x=x0;x<=x1;x++) {
                        int q=pos+y*width+x;
                        if(Math.Abs(a[pos+hi]-b[q+hi])>36 || Math.Abs(a[pos+lo]-b[q+lo])>36 ||
                            Math.Abs(a[pos]-b[q])>36)continue;
                        int score=Error(a,b,pos,q,width,best);
                        if(score<best) {best=score;dx=x;dy=y;}
                    }
                }
            }
            if(best<480 && best<contrast*.66) votes.Add(new Point(dx,dy));
        }
        if(votes.Count<3) return null;
        var group=votes.Select(v=>votes.Where(p=>Math.Abs(v.X-p.X)<=2 && Math.Abs(v.Y-p.Y)<=2)
            .ToList()).OrderByDescending(g=>g.Count).First();
        if(group.Count<3 || group.Count*2<=votes.Count) return null;
        int mid=group.Count/2;
        return new Point(group.Select(p=>p.X).OrderBy(x=>x).ElementAt(mid),
                         group.Select(p=>p.Y).OrderBy(y=>y).ElementAt(mid));
    }
}
