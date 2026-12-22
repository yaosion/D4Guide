using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.Web.WebView2.Core;

static class Portable {
    public const string Credit="作者：阿一";
    const string Loader="WebView2Loader.dll";

    static byte[] Resource(string name) {
        using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var buffer=new MemoryStream()) {
            if(src==null)throw new InvalidDataException("未包含资源 "+name);
            src.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
    public static string Text(string name) {
        return System.Text.Encoding.UTF8.GetString(Resource(name)).TrimStart('\uFEFF');
    }
    static Assembly Resolve(object sender,ResolveEventArgs args) {
        string name=new AssemblyName(args.Name).Name;
        if(name!="Microsoft.Web.WebView2.Core" && name!="Microsoft.Web.WebView2.WinForms")return null;
        return Assembly.Load(Resource(name+".dll"));
    }
    public static void Initialize() {
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
    }

    static string browserData;
    public static string PrepareBrowser() {
        if(browserData!=null)return browserData;
        // Delay all disk work until import. The temp path follows the current
        // machine and user, independently of the EXE name and working directory.
        byte[] bytes=Resource(Loader);
        string digest;
        using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent())
        using(var sha=SHA256.Create()) {
            var sid=System.Text.Encoding.UTF8.GetBytes(identity.User.Value);
            digest=BitConverter.ToString(sha.ComputeHash(sid.Concat(bytes).ToArray()),0,12).Replace("-","");
        }
        string root=Path.Combine(Path.GetTempPath(),"D4Guide-"+digest);
        Directory.CreateDirectory(root);
        string file=Path.Combine(root,Loader);
        if(!File.Exists(file)) {
            string temp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
            try {
                File.WriteAllBytes(temp,bytes);
                File.Move(temp,file);
            } catch(IOException) {
                if(!File.Exists(file))throw;
            } finally {
                if(File.Exists(temp))File.Delete(temp);
            }
        }
        if(!File.ReadAllBytes(file).SequenceEqual(bytes))
            throw new InvalidDataException("临时加载器校验失败，请重新启动并检查系统临时空间。");
        SetLoader(root);
        browserData=Path.Combine(root,"Browser");
        return browserData;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void SetLoader(string root) {
        CoreWebView2Environment.SetLoaderDllFolderPath(root);
    }
}
