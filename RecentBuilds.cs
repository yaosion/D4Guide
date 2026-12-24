using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

public sealed class RecentBuilds {
    public sealed class Entry {
        public string Url,Title;
    }
    readonly string path;
    public RecentBuilds(string folder) {
        path=Path.Combine(folder,"recent.json");
    }
    public List<Entry> Read() {
        var result=new List<Entry>();
        if(!File.Exists(path))return result;
        Entry[] entries;
        try {
            entries=new JavaScriptSerializer().Deserialize<Entry[]>(File.ReadAllText(path));
        } catch(ArgumentException) {return result;}
          catch(InvalidOperationException) {return result;}
        foreach(var entry in entries??new Entry[0]) {
            if(entry==null || String.IsNullOrWhiteSpace(entry.Url))continue;
            try {entry.Url=Planner.Address(entry.Url);} catch(FormatException) {continue;}
            if(String.IsNullOrWhiteSpace(entry.Title))entry.Title=entry.Url;
            result.Add(entry);
            if(result.Count==5)break;
        }
        return result;
    }
    public void Remember(string url,string title) {
        string address=Planner.Address(url);
        var entries=Read();
        entries.RemoveAll(e=>e.Url.Split('&')[0]==address.Split('&')[0]);
        entries.Insert(0,new Entry{Url=address,Title=title});
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(entries.Take(5).ToArray()));
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    public void Clear() {File.Delete(path);}
}
