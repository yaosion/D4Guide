using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

// Absolute position from red seams and the distribution of occupied cells.
// Only desktop pixels on the right of our panel are sampled.
public sealed class AutoFollow : IDisposable {
    public class Match {
        public Board Board;
        public float X,Y,Size,Score;
    }
    readonly Bitmap frame;
    readonly Graphics graphics;
    readonly byte[] rgb;
    readonly int[] redX,redY;
    readonly int w,h;
    readonly Dictionary<Board,bool[]> masks=new Dictionary<Board,bool[]>();
    public readonly Rectangle Area;
    float lastSize;
    public AutoFollow(Rectangle work,int right,Plan plan) {
        int space=work.Right-right;
        if(space<660)throw new Exception("请收窄参考窗，给游戏留出更多空间");
        Area=new Rectangle(right+space/8,work.Top+work.Height/10,space*13/16,work.Height*4/5);
        w=Area.Width; h=Area.Height;
        frame=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        graphics=Graphics.FromImage(frame);
        rgb=new byte[w*h*4];redX=new int[w];redY=new int[h];
        foreach(var board in plan.boards) {
            var mask=new bool[441];
            foreach(var n in board.nodes)mask[n.y*21+n.x]=true;
            masks.Add(board,mask);
        }
    }
    public void Dispose(){graphics.Dispose();frame.Dispose();}
    static int[] Peaks(int[] values,int min) {
        min=Math.Max(min,values.Max()/2);
        var result=new List<int>();
        foreach(int i in Enumerable.Range(0,values.Length).Where(i=>values[i]>=min).OrderByDescending(i=>values[i])) {
            if(result.All(x=>Math.Abs(i-x)>12))result.Add(i);
            if(result.Count==6)break;
        }
        return result.ToArray();
    }
    static IEnumerable<int> Spans(int[] peaks) {
        for(int i=0;i<peaks.Length;i++)for(int j=i+1;j<peaks.Length;j++) {
            int d=Math.Abs(peaks[i]-peaks[j]);
            if(d>=230 && d<=1200)yield return d;
        }
    }
    static IEnumerable<float> Centers(int[] peaks,float size,int limit) {
        var centers=new List<float>();
        foreach(int edge in peaks)foreach(int sign in new[]{1,-1}) {
            float c=edge+sign*size/2;
            if(c>=0 && c<limit && centers.All(x=>Math.Abs(x-c)>8))centers.Add(c);
        }
        return centers;
    }
    public Match Capture() {
        graphics.CopyFromScreen(Area.Location,Point.Empty,frame.Size,CopyPixelOperation.SourceCopy);
        var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,frame.PixelFormat);
        try {Marshal.Copy(bits.Scan0,rgb,0,rgb.Length);}
        finally {frame.UnlockBits(bits);}
        return Detect();
    }
    Match Detect() {
        Array.Clear(redX,0,w);Array.Clear(redY,0,h);
        for(int y=0,j=0;y<h;y++)for(int x=0;x<w;x++,j+=4) {
            int r=rgb[j+2];
            if(r>78 && r>rgb[j+1]*2 && r>rgb[j]*2) {redX[x]++;redY[y]++;}
        }
        var xs=Peaks(redX,h/7);var ys=Peaks(redY,w/9);
        if(xs.Length==0 || ys.Length==0)return null;
        var sizes=Spans(xs).Concat(Spans(ys)).Select(x=>(float)x).ToList();
        if(lastSize>0)sizes.Insert(0,lastSize);
        Match best=null;
        foreach(float size in sizes.Distinct().Take(6))
            foreach(float cx in Centers(xs,size,w))foreach(float cy in Centers(ys,size,h)) {
                var match=Identify(cx,cy,size);
                if(match!=null && (best==null || match.Score>best.Score))best=match;
            }
        if(best!=null)lastSize=best.Size;
        return best;
    }
    Match Identify(float cx,float cy,float size) {
        float pitch=size/21;
        int rad=(int)(pitch*.26f);
        var strength=new float[441];
        int count=0;float sum=0;
        for(int k=0;k<441;k++) {
            int x=(int)Math.Round(cx+(k%21-10)*pitch),y=(int)Math.Round(cy+(k/21-10)*pitch);
            if(x<rad || y<rad || x>=w-rad || y>=h-rad){strength[k]=-1;continue;}
            int peak=0;
            for(int i=y-rad;i<=y+rad;i+=2)for(int j=x-rad;j<=x+rad;j+=2) {
                int p=(i*w+j)*4;
                peak=Math.Max(peak,(rgb[p]+2*rgb[p+1]+rgb[p+2])/4);
            }
            strength[k]=Math.Min(1,Math.Max(0,(peak-34)/44f));
            count++;sum+=strength[k];
        }
        float first=0,second=0;Board winner=null;
        foreach(var pair in masks) {
            int n=0;float on=0;
            for(int i=0;i<441;i++)if(pair.Value[i] && strength[i]>=0){n++;on+=strength[i];}
            if(n<28 || count-n<55)continue;
            float contrast=on/n-(sum-on)/(count-n);
            if(contrast>first){second=first;first=contrast;winner=pair.Key;}
            else second=Math.Max(second,contrast);
        }
        if(first<.53f || first-second<.12f)return null;
        float dx=(cx-w*.5f)/pitch,dy=(cy-h*.5f)/pitch;
        return new Match{Board=winner,X=dx,Y=dy,Size=size,Score=first-.012f*(Math.Abs(dx)+Math.Abs(dy))};
    }
}
