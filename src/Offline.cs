using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace QingJie {
internal sealed class Translation {
    internal string[] Lines;
    internal bool FromEnglish;
    internal string Plain{get{return string.Join(Environment.NewLine,Lines);}}
    internal string Title{get{return FromEnglish?"英语 → 中文":"中文 → 英语";}}
    internal static bool IsEnglish(string text) {
        int zh=Regex.Matches(text,@"[\u3400-\u9fff]").Count;
        int en=Regex.Matches(text,@"[a-zA-Z]").Count;
        return en>0&&en>zh*2;
    }
}
internal static class Offline {
    const string Host="translate.qingjie.invalid";
    const string Origin="https://"+Host+"/";
    internal static string CacheRoot=Images.DataDir;
    static string folder {get{return Path.Combine(CacheRoot,"Translator-1.1");}}
    static bool configured;
    static CoreWebView2Environment environment;
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    internal class Reply {
        public bool ready {get;set;}
        public string error {get;set;}
        public string[] result {get;set;}
    }
    static string Hash(Stream s){
        using(SHA256 h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(s));
    }
    // Cache only the bundled runtime and static model files, never the selected text.
    static void Unpack(){
        Directory.CreateDirectory(folder);
        Assembly assembly=Assembly.GetExecutingAssembly();
        foreach(string key in assembly.GetManifestResourceNames()){
            if(!key.StartsWith("offline.",StringComparison.Ordinal))continue;
            string path=Path.Combine(folder,key.Substring("offline.".Length));
            using(Stream input=assembly.GetManifestResourceStream(key)){
                if(File.Exists(path)){
                    using(FileStream old=File.OpenRead(path))if(old.Length==input.Length&&Hash(old)==Hash(input))continue;
                    input.Position=0;
                }
                string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(FileStream output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }
        }
    }
    static async Task<CoreWebView2Environment> Prepare() {
        if(!configured){
            await Task.Run((Action)Unpack);
            CoreWebView2Environment.SetLoaderDllFolderPath(folder);configured=true;
        }
        if(environment==null){
            var opt=new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-sync --disable-component-update --disable-features=msEdgeTranslate,Translate");
            environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(CacheRoot,"WebView2"),opt);
        }
        return environment;
    }
    internal static async Task<Translation> Run(Form owner,IList<string> lines,bool? fromEnglish=null) {
        bool english=fromEnglish??Translation.IsEnglish(string.Join(" ",lines));
        List<int> indices=new List<int>();List<string> input=new List<string>();
        string[] output=new string[lines.Count];
        for(int i=0;i<lines.Count;i++) {
            string line=lines[i].Trim();
            output[i]=line;
            if(!Regex.IsMatch(line,english?"[A-Za-z]":@"[\u3400-\u9fff]"))continue;
            input.Add(line);indices.Add(i);
        }
        if(input.Count==0)throw new InvalidOperationException("没有识别出中英文，请重新框选文字。");
        var env=await Prepare();
        if(owner.IsDisposed||owner.Disposing)throw new OperationCanceledException();
        var controller=await env.CreateCoreWebView2ControllerAsync(owner.Handle);
        var done=new TaskCompletionSource<Reply>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler stop=delegate {done.TrySetCanceled();};
        owner.Disposed+=stop;
        try {
            if(owner.IsDisposed)throw new OperationCanceledException();
            controller.IsVisible=false;
            var web=controller.CoreWebView2;
            web.Settings.AreDevToolsEnabled=false;web.Settings.AreDefaultContextMenusEnabled=false;
            web.Settings.AreHostObjectsAllowed=false;web.Settings.IsWebMessageEnabled=true;
            web.Settings.AreDefaultScriptDialogsEnabled=false;
            web.SetVirtualHostNameToFolderMapping(Host,folder,CoreWebView2HostResourceAccessKind.DenyCors);
            web.NavigationStarting+=delegate(object s,CoreWebView2NavigationStartingEventArgs e) {
                if(e.Uri!=Origin+"translation.html")e.Cancel=true;
            };
            web.NewWindowRequested+=delegate(object s,CoreWebView2NewWindowRequestedEventArgs e){e.Handled=true;};
            web.NavigationCompleted+=delegate(object s,CoreWebView2NavigationCompletedEventArgs e) {
                if(!e.IsSuccess)done.TrySetException(new InvalidOperationException("离线翻译页面无法加载。"));
            };
            web.ProcessFailed+=delegate {done.TrySetException(new InvalidOperationException("本地翻译引擎中断，请重试。"));};
            web.WebMessageReceived+=delegate(object s,CoreWebView2WebMessageReceivedEventArgs e){
                if(e.Source!=Origin+"translation.html")return;
                try {
                    Reply data=Json.Deserialize<Reply>(e.WebMessageAsJson);
                    if(data.ready)web.PostWebMessageAsJson(Json.Serialize(new{english=english,lines=input}));
                    else if(data.result!=null&&data.result.Length==input.Count)done.TrySetResult(data);
                    else done.TrySetException(new InvalidOperationException("本地翻译未完成，请重试。 "+data.error));
                }catch(Exception ex){done.TrySetException(ex);}
            };
            web.Navigate(Origin+"translation.html");
            if(await Task.WhenAny(done.Task,Task.Delay(90000))!=done.Task)throw new TimeoutException("翻译超时，请缩小选区重试。");
            Reply reply=await done.Task;
            for(int i=0;i<indices.Count;i++)if(!string.IsNullOrWhiteSpace(reply.result[i]))output[indices[i]]=reply.result[i];
            return new Translation{FromEnglish=english,Lines=output};
        }finally{
            owner.Disposed-=stop;controller.Close();
        }
    }
}
}
