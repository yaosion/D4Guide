using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

public class Cell {
    public int x,y;
    public bool active;
    public string type;
}
public class Board {
    public int x,y,order,turn;
    public string name,glyph;
    public Cell[] nodes;
    public override string ToString() {
        return order+"  "+name+"  "+(turn*90)+"°  "+glyph;
    }
}
public class Catalog {
    public string wait,error,buildTitle;
    public int selected;
    public Plan[] variants;
    public void Validate() {
        if(error!=null)throw new Exception(error);
        if(variants==null || selected<0 || selected>=variants.Length)throw new Exception("构筑列表不可用");
        foreach(var p in variants) {
            try {p.Validate();} catch(Exception e) {p.error=e.Message;p.boards=new Board[0];}
        }
    }
}
public class Affix {
    public string text;
    public bool master,greater,tempered;
    public override string ToString() {
        return (master?"【精造】":"")+(greater?"★ ":"")+(tempered?"[回火] ":"")+text;
    }
}
public class Equipment {
    public string kind,name,sockets;
    public Affix[] affixes;
}
public class Plan {
    public Equipment[] gear=new Equipment[0];
    public string title,error;
    public Board[] boards;
    public void Validate() {
        if(error!=null) throw new Exception(error);
        if(boards==null || boards.Length==0) throw new Exception("该方案没有巅峰盘");
        if(boards.Length>20 || boards.Any(b=>b==null || b.nodes==null ||
            b.nodes.Length<1 || b.nodes.Length>441 || Math.Abs((long)b.x)>20 || Math.Abs((long)b.y)>20 ||
            b.nodes.Any(n=>n==null || n.x<0 || n.x>20 || n.y<0 || n.y>20)))
            throw new Exception("巅峰盘数据格式不兼容");
    }
}
public static class Planner {
    public const string Example="https://www.d2core.com/d4/planner?bd=25I3&var=8";
    public static string Address(string input) {
        Uri uri;
        if(!Uri.TryCreate(input.Trim(),UriKind.Absolute,out uri) || uri.Scheme!="https" ||
            uri.Host!="www.d2core.com" && uri.Host!="d2core.com" || uri.AbsolutePath.TrimEnd('/')!="/d4/planner")
            throw new FormatException("请粘贴暗黑核 D4 模拟器链接");
        var q=HttpUtility.ParseQueryString(uri.Query);
        string id=q["bd"]??"", variant=q["var"]??"1";
        if(!Regex.IsMatch(id,@"\A[a-zA-Z0-9_-]{1,64}\z") || !Regex.IsMatch(variant,@"\A[1-9][0-9]{0,3}\z"))
            throw new FormatException("链接的 bd 或 var 无效");
        return "https://www.d2core.com/d4/planner?bd="+id+"&var="+variant;
    }
    public static async Task<Catalog> Load(WebView2 view,string input) {
        string url=Address(input);
        view.CreationProperties=new CoreWebView2CreationProperties {
            UserDataFolder=Portable.PrepareBrowser()
        };
        await view.EnsureCoreWebView2Async();
        var core=view.CoreWebView2;
        core.Settings.AreDefaultScriptDialogsEnabled=false;
        core.Settings.IsWebMessageEnabled=false;
        core.NewWindowRequested+=(s,e)=>e.Handled=true;
        core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        core.DownloadStarting+=(s,e)=>e.Cancel=true;
        core.NavigationStarting+=(s,e)=>{ if(!e.Uri.StartsWith("https://www.d2core.com/d4/planner?",StringComparison.Ordinal)) e.Cancel=true; };
        string script;
        using(var sr=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ReadBoard.js")))
            script=sr.ReadToEnd();
        var loaded=new TaskCompletionSource<string>();
        core.DOMContentLoaded+=(s,e)=>loaded.TrySetResult("");
        core.NavigationCompleted+=(s,e)=>{if(!e.IsSuccess)loaded.TrySetResult(e.WebErrorStatus.ToString());};
        core.Navigate(url);
        if(await Task.WhenAny(loaded.Task,Task.Delay(45000))!=loaded.Task)
            throw new Exception("暗黑核加载超时");
        if(loaded.Task.Result!="") throw new Exception("暗黑核打开失败 · "+loaded.Task.Result);
        string msg="网页结构未识别";
        var json=new JavaScriptSerializer {MaxJsonLength=16000000};
        for(int i=0;i<60;i++) {
            await Task.Delay(500);
            var result=await core.ExecuteScriptAsync(script);
            if(result=="null") continue;
            Catalog p=json.Deserialize<Catalog>(result);
            if(p.wait!=null) {msg=p.wait;continue;}
            p.Validate();
            return p;
        }
        throw new Exception("导入超时 · "+msg);
    }
}
