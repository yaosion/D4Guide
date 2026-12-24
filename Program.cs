using System;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Reflection;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle(Program.Name)]
[assembly: AssemblyProduct(Program.Name)]
[assembly: AssemblyCompany("阿一")]
[assembly: AssemblyDescription(Portable.Credit)]
[assembly: AssemblyCopyright(Portable.Credit)]
[assembly: AssemblyVersion("2.6.0.0")]
[assembly: AssemblyFileVersion("2.6.0.0")]

static class Program {
    public const string Name="暗黑四 桌面BD小助手";
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] args) {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(args.Length==1 && args[0]=="--check-update") {
                Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput()){AutoFlush=true});
                var release=Updater.Check();
                if(release==null)return 2;
                Console.WriteLine("Current {0}, latest {1}, upgrade {2}",Updater.Current,release.tag_name,
                    release.Version>Updater.Current);
                return 0;
            }
            if(args.Length==3 && args[0]=="--apply-update")
                return Updater.Apply(int.Parse(args[1]),Guid.ParseExact(args[2],"N"));
            Portable.Initialize();
            return Run(args);
        } catch(Exception ex) {
            if(args.Length==0)MessageBox.Show("程序启动失败。\n"+ex.Message,
                Name,MessageBoxButtons.OK,MessageBoxIcon.Error);
            else Console.Error.WriteLine(ex);
            return 1;
        }
    }
    // Register the embedded assemblies before the JIT resolves WebView2 types.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(string[] args) {
        if(args.Length==0) {
            var guide=new Guide();
            guide.Shown+=delegate {Updater.Started(guide);};
            Application.Run(guide);
            return 0;
        }
        if(args[0]=="--check") {
            Console.SetOut(new System.IO.StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true});
            int code=1;
            using(var host=new Guide {Opacity=0,ShowInTaskbar=false})
            using(var view=new WebView2 {Visible=false}) {
                host.Controls.Add(view);
                host.Shown+=async delegate {
                    try {
                        var catalog=await Planner.Load(view,args.Length>1?args[1]:Planner.Example);
                        foreach(var entry in catalog.variants)
                            Console.WriteLine("{0} / {1} {2}",entry.title,entry.boards.Length,entry.error);
                        var p=catalog.variants[catalog.selected];
                        Console.WriteLine(catalog.buildTitle+" / "+p.title);
                        foreach(var b in p.boards)
                            Console.WriteLine("{0} ({1},{2}) {3}/{4} {5}",b,b.x,b.y,b.nodes.Count(n=>n.active),
                                b.nodes.Length,string.Join(",",b.nodes.Select(n=>n.type).Distinct()));
                        host.DisplayPlan(catalog,args.Length>1?args[1]:Planner.Example);
                        host.CheckVariants();
                        if(args.Contains("--gear") || args.Contains("--masterworked")) {
                            host.ShowGear(true,args.Contains("--masterworked"));
                            foreach(var item in p.gear)
                                Console.WriteLine("{0} {1}  {2}  {3}",item.kind,item.name,item.sockets,string.Join(" / ",item.affixes.AsEnumerable()));
                        }
                        if(args.Contains("--vision") && p.boards.Length>0) {
                            using(var scan=new AutoFollow(Screen.FromControl(host).WorkingArea,host.Right,p)) {
                                var hit=scan.Capture();
                                Console.WriteLine(hit==null?"no match":String.Format("Match {0} ({1:0.0},{2:0.0}) width={3} score={4:0.00}",hit.Board,hit.X,hit.Y,hit.Size,hit.Score));
                            }
                        }
                        using(var preview=new System.Drawing.Bitmap(host.Width,host.Height)) {
                            host.DrawToBitmap(preview,new System.Drawing.Rectangle(0,0,host.Width,host.Height));
                            if(args.Length>2 && !args[2].StartsWith("--"))
                                using(var file=new System.IO.FileStream(args[2],System.IO.FileMode.CreateNew))
                                    preview.Save(file,System.Drawing.Imaging.ImageFormat.Png);
                        }
                        code=0;
                    } catch(Exception ex) {Console.WriteLine(ex);}
                    host.Close();
                };
                Application.Run(host);
            }
            return code;
        }
        return 2;
    }
}
