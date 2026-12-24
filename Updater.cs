using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Updater {
    const string Latest="https://api.github.com/repos/yaosion/D4Guide/releases/latest";
    const string Downloads="https://github.com/yaosion/D4Guide/releases/download/";
    const string RestartKey="D4GUIDE_RESTART_ID";
    public static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
    public class Asset {
        public string name {get;set;}
        public string digest {get;set;}
        public string browser_download_url {get;set;}
        public long size {get;set;}
    }
    public class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public Asset[] assets {get;set;}
        public Version Version;
        public Asset File;
    }
    public static Release Check() {
        // The standalone Framework compiler can otherwise default to legacy TLS.
        if((int)ServicePointManager.SecurityProtocol!=0)
            ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
        var json=System.Text.Encoding.UTF8.GetString(Fetch(new Uri(Latest),1024*1024,10000));
        var r=new JavaScriptSerializer().Deserialize<Release>(json);
        if(r==null || r.draft || r.prerelease || r.assets==null ||
           !Regex.IsMatch(r.tag_name??"",@"\Av[0-9]+\.[0-9]+(\.[0-9]+){0,2}\z"))return null;
        var v=new Version(r.tag_name.Substring(1));
        r.Version=new Version(v.Major,v.Minor,Math.Max(v.Build,0),Math.Max(v.Revision,0));
        string filename="D4Guide-"+r.tag_name+"-win-x64.exe";
        r.File=Array.Find(r.assets,a=>a!=null && a.name==filename &&
            a.browser_download_url==Downloads+r.tag_name+"/"+filename &&
            a.size>0 && a.size<=64*1024*1024 &&
            Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z"));
        return r.File==null?null:r;
    }
    static byte[] Fetch(Uri url,int limit,int timeout) {
        for(int i=0;i<4;i++) {
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.UserAgent="D4Guide/"+Current;
            request.Timeout=request.ReadWriteTimeout=timeout;
            request.AllowAutoRedirect=false;
            using(var response=(HttpWebResponse)request.GetResponse()) {
                if((int)response.StatusCode>=300 && (int)response.StatusCode<400) {
                    url=new Uri(url,response.Headers["Location"]);
                    if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo!="" ||
                        (url.Host!="release-assets.githubusercontent.com" &&
                         url.Host!="objects.githubusercontent.com" && url.Host!="github.com"))
                        throw new InvalidDataException("下载地址不受支持");
                    continue;
                }
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit)
                    throw new InvalidDataException("服务器返回异常");
                using(var input=response.GetResponseStream())
                using(var output=new MemoryStream()) {
                    byte[] buffer=new byte[65536];
                    int n;
                    while((n=input.Read(buffer,0,buffer.Length))>0) {
                        if(output.Length+n>limit)throw new InvalidDataException("文件过大");
                        output.Write(buffer,0,n);
                    }
                    return output.ToArray();
                }
            }
        }
        throw new IOException("下载重定向次数过多");
    }
    static string Helper(string target,Guid id) {
        return Path.Combine(Path.GetDirectoryName(target),"D4Guide-"+id.ToString("N")+".exe");
    }
    static void Cleanup(string path) {
        try {File.Delete(path);} catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    public static async void Started(Guide guide) {
        Guid id;
        if(Guid.TryParseExact(Environment.GetEnvironmentVariable(RestartKey),"N",out id)) {
            Environment.SetEnvironmentVariable(RestartKey,null);
            try {
                using(var ready=EventWaitHandle.OpenExisting("D4GuideReady"+id))ready.Set();
            } catch(WaitHandleCannotBeOpenedException) {return;}
            string path=Helper(Application.ExecutablePath,id);
            for(int i=0;i<30 && File.Exists(path);i++) {
                await Task.Delay(300);
                Cleanup(path);
            }
            return;
        }
        try {
            var r=await Task.Run(()=>Check());
            if(guide.IsDisposed || r==null || r.Version<=Current)return;
            await Install(r);
            if(!guide.IsDisposed)guide.Close();
        } catch(Exception) {
            // GitHub unavailable, invalid asset or read-only folder: keep running.
        }
    }
    public static Task Install(Release release) {
        return Task.Run(()=>{
            if(release.Version<=Current)throw new InvalidDataException("版本号无效");
            var asset=release.File;
            byte[] bytes=Fetch(new Uri(asset.browser_download_url),(int)asset.size,60000);
            using(var sha=SHA256.Create()) {
                var digest="sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
                if(bytes.Length!=asset.size || !digest.Equals(asset.digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("下载校验失败");
            }
            Guid id=Guid.NewGuid();
            string path=Helper(Application.ExecutablePath,id);
            try {
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    file.Write(bytes,0,bytes.Length);
                using(var guard=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if(AssemblyName.GetAssemblyName(path).Version!=release.Version ||
                       FileVersionInfo.GetVersionInfo(path).ProductName!=Program.Name)
                        throw new InvalidDataException("文件与发布版本不匹配");
                    using(var accepted=new EventWaitHandle(false,EventResetMode.AutoReset,"D4GuideApply"+id))
                    using(var child=Process.Start(new ProcessStartInfo(path,
                        "--apply-update "+Process.GetCurrentProcess().Id+" "+id.ToString("N")){UseShellExecute=false})) {
                        if(!accepted.WaitOne(12000))throw new IOException("更新程序启动超时");
                    }
                }
            } catch {Cleanup(path);throw;}
        });
    }
    // The verified new executable runs beside the original until its process exits.
    public static int Apply(int pid,Guid id) {
        string target;
        string self=Application.ExecutablePath;
        using(var parent=Process.GetProcessById(pid)) {
            target=parent.MainModule.FileName;
            if(!String.Equals(self,Helper(target,id),StringComparison.OrdinalIgnoreCase) ||
               FileVersionInfo.GetVersionInfo(target).ProductName!=Program.Name ||
               AssemblyName.GetAssemblyName(target).Version>=Current)return 1;
            using(var accepted=EventWaitHandle.OpenExisting("D4GuideApply"+id))accepted.Set();
            if(!parent.WaitForExit(20000))return 1;
        }
        string stage=self+".new",backup=self+".bak";
        bool replaced=false;
        try {
            File.Copy(self,stage);
            File.Replace(stage,target,backup);
            replaced=true;
            using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,"D4GuideReady"+id)) {
                var start=new ProcessStartInfo(target){UseShellExecute=false};
                start.EnvironmentVariables[RestartKey]=id.ToString("N");
                using(var child=Process.Start(start)) {
                    for(int i=0;i<100;i++) {
                        if(ready.WaitOne(200)){Cleanup(backup);return 0;}
                        if(child.HasExited)throw new IOException("新版未完成启动");
                    }
                    // Never terminate a slow process. Retain the recovery copy.
                    return 1;
                }
            }
        } catch(Exception ex) {
            try {
                if(replaced)File.Replace(backup,target,null);
                var rollback=new ProcessStartInfo(target){UseShellExecute=false};
                rollback.EnvironmentVariables[RestartKey]=id.ToString("N");
                using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,"D4GuideReady"+id))
                using(var old=Process.Start(rollback))ready.WaitOne(15000);
            } catch(Exception) {
                MessageBox.Show("无法自动恢复，请检查原程序和备份文件。\n"+backup+"\n"+ex.Message,Program.Name);
            }
            return 1;
        } finally {Cleanup(stage);}
    }
}
