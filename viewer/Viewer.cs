using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly:AssemblyTitle("Codex · 阅读")]
[assembly:AssemblyDescription("本地 Markdown 阅读窗口")]

internal sealed class Reader : Form {
    const string Home = "https://markdown.local/index.html";
    const string Headers =
        "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n" +
        "X-DNS-Prefetch-Control: off\r\n" +
        "Content-Security-Policy: default-src 'none'; base-uri 'none'; object-src 'none'; frame-ancestors 'none'; " +
        "form-action 'none'; connect-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "font-src 'self' data:; img-src 'none'; worker-src 'none'\r\n";
    static readonly string Root = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
    static readonly string TempRoot = Path.GetFullPath(Path.GetTempPath());
    static readonly string TempName = "CodexReader-" + Guid.NewGuid().ToString("N");
    static readonly string DataDir = Path.Combine(TempRoot,TempName);
    readonly WebView2 browser = new WebView2();
    readonly bool test;
    bool pendingPaste, finished, loaded;
    CoreWebView2Environment environment;
    readonly Timer watchdog = new Timer { Interval = 24000 };
    int blocked, served;
    internal int ExitCode = 1;
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    Reader(bool testing, bool paste) {
        test = testing;
        pendingPaste = paste && !test;
        Text = "阅读  ·  Codex";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(1380,work.Width*9/10),Math.Min(960,work.Height*9/10));
        MinimumSize = new Size(460,320);
        Location = new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);
        if (test) { ShowInTaskbar=false; Opacity=0; }
        BackColor = browser.DefaultBackgroundColor = Color.FromArgb(251,250,253);
        browser.Dock = DockStyle.Fill;
        Controls.Add(browser);
        KeyPreview = true;
        KeyDown += delegate(object sender, KeyEventArgs e) {
            if(e.KeyCode==Keys.Escape) { e.Handled=true; Close(); }
        };
        FormClosed += delegate { finished=true; watchdog.Dispose(); };
        watchdog.Tick += delegate { Fail("timeout"); };
        Shown += Start;
    }
    protected override bool ShowWithoutActivation { get { return test; } }

    // 直接回复本地静态资源。其余来源、方法和类型都以 403 结束，不回退到网络。
    static string Mime(string name) {
        if (name=="index.html") return "text/html; charset=utf-8";
        switch(Path.GetExtension(name).ToLowerInvariant()) {
            case ".css": return "text/css; charset=utf-8";
            case ".js": case ".mjs": return "text/javascript; charset=utf-8";
            case ".png": return "image/png";
            case ".jpg": case ".jpeg": return "image/jpeg";
            case ".webp": return "image/webp";
            case ".svg": return "image/svg+xml";
            case ".woff2": return "font/woff2";
            case ".woff": return "font/woff";
            case ".ttf": return "font/ttf";
            case ".otf": return "font/otf";
            default: return null;
        }
    }
    static bool IsHome(string uri) {
        return uri==Home || (uri!=null && uri.StartsWith(Home+"#",StringComparison.Ordinal));
    }
    static string LocalFile(string url,out string type) {
        Uri u;
        type=null;
        if (!Uri.TryCreate(url,UriKind.Absolute,out u) || u.Scheme!="https" || u.Host!="markdown.local" ||
            !u.IsDefaultPort || u.UserInfo.Length!=0) return null;
        string relative = Uri.UnescapeDataString(u.AbsolutePath.Substring(1));
        if (relative.IndexOfAny(new char[]{'\\',':','\0'})>=0) return null;
        type = Mime(relative);
        if (type==null) return null;
        string file=Root;
        foreach(string segment in relative.Split('/')) {
            if (segment.Length==0 || segment=="." || segment==".." || segment.EndsWith(".") || segment.EndsWith(" ")) return null;
            file=Path.Combine(file,segment);
            if ((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) return null;
        }
        if (!Path.GetFullPath(file).StartsWith(Root,StringComparison.OrdinalIgnoreCase)) return null;
        return file;
    }
    void Resource(object sender,CoreWebView2WebResourceRequestedEventArgs e) {
        try {
            string type;
            string file=LocalFile(e.Request.Uri,out type);
            if (file!=null && e.Request.Method=="GET" &&
                (e.ResourceContext!=CoreWebView2WebResourceContext.Document || IsHome(e.Request.Uri))) {
                var body = new MemoryStream(File.ReadAllBytes(file),false);
                e.Response=environment.CreateWebResourceResponse(body,200,"OK","Content-Type: "+type+"\r\n"+Headers);
                served++;
                return;
            }
        } catch (Exception) { }
        blocked++;
        e.Response=environment.CreateWebResourceResponse(null,403,"Forbidden","Cache-Control: no-store");
    }
    async void Start(object sender,EventArgs args) {
        try {
            if (test) watchdog.Start();
            if (!File.Exists(Path.Combine(Root,"index.html"))) { Fail("missing-index"); return; }
            var options=new CoreWebView2EnvironmentOptions();
            options.AdditionalBrowserArguments="--disable-background-networking --disable-sync --no-pings --dns-prefetch-disable --host-resolver-rules=\"MAP * ~NOTFOUND\"";
            environment=await CoreWebView2Environment.CreateAsync(null,DataDir,options);
            if (finished) return;
            var controller=environment.CreateCoreWebView2ControllerOptions();
            controller.IsInPrivateModeEnabled=true;
            await browser.EnsureCoreWebView2Async(environment,controller);
            if (finished) return;
            browser.AllowExternalDrop=false;
            CoreWebView2 core=browser.CoreWebView2;
            var settings=core.Settings;
            settings.AreHostObjectsAllowed=false;
            settings.AreDevToolsEnabled=false;
            settings.AreDefaultContextMenusEnabled=false;
            settings.AreDefaultScriptDialogsEnabled=false;
            settings.AreBrowserAcceleratorKeysEnabled=false;
            settings.IsStatusBarEnabled=false;
            settings.IsBuiltInErrorPageEnabled=false;
            settings.IsGeneralAutofillEnabled=false;
            settings.IsPasswordAutosaveEnabled=false;
            settings.IsWebMessageEnabled=true;
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All,CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested+=Resource;
            core.NavigationStarting+=delegate(object s,CoreWebView2NavigationStartingEventArgs e){ e.Cancel=!IsHome(e.Uri); };
            core.FrameNavigationStarting+=delegate(object s,CoreWebView2NavigationStartingEventArgs e){ e.Cancel=true; };
            core.NewWindowRequested+=delegate(object s,CoreWebView2NewWindowRequestedEventArgs e){ e.Handled=true; };
            core.DownloadStarting+=delegate(object s,CoreWebView2DownloadStartingEventArgs e){ e.Cancel=true; e.Handled=true; };
            core.LaunchingExternalUriScheme+=delegate(object s,CoreWebView2LaunchingExternalUriSchemeEventArgs e){ e.Cancel=true; };
            core.PermissionRequested+=delegate(object s,CoreWebView2PermissionRequestedEventArgs e) {
                e.SavesInProfile=false;
                e.State=CoreWebView2PermissionState.Deny;
                e.Handled=true;
            };
            core.WebMessageReceived+=delegate(object s,CoreWebView2WebMessageReceivedEventArgs e) {
                if (IsHome(e.Source) && e.WebMessageAsJson=="\"reader-close\"") BeginInvoke((Action)Close);
            };
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                "window.addEventListener('keydown',e=>{if(e.key==='Escape')chrome.webview.postMessage('reader-close')},true);");
            if (finished) return;
            core.NavigationCompleted+=Ready;
            core.Navigate(Home);
        } catch(Exception e) { Fail("init-"+e.GetType().Name+"-"+e.HResult.ToString("X8")); }
    }
    async void Ready(object sender,CoreWebView2NavigationCompletedEventArgs e) {
        if (finished || loaded) return;
        try {
            var core=browser.CoreWebView2;
            if (!e.IsSuccess || !IsHome(core.Source)) { Fail("navigation-"+e.WebErrorStatus); return; }
            loaded=true;
            if (!test) {
                ExitCode=0;
                if(pendingPaste) {
                    pendingPaste=false;
                    try {
                        string input=Clipboard.GetText(TextDataFormat.UnicodeText);
                        if(input.Length>0 && IsHome(core.Source)) core.PostWebMessageAsString(input);
                    } catch(ExternalException) {
                        MessageBox.Show(this,"剪贴板暂时不可用，请在阅读窗口中手动粘贴。","阅读");
                    }
                }
                return;
            }
            // 自测不读取剪贴板，也不写入网页或用户的正文。
            await Task.Delay(650);
            if (finished || !IsHome(core.Source)) return;
            string result=await core.ExecuteScriptAsync(@"(()=>{
                const a=document.getElementById('article');
                const count=s=>a?a.querySelectorAll(s).length:0;
                return {article:!!a, chars:a?a.innerText.trim().length:0, tables:count('table'),
                  math:count('.katex'), code:count('pre code'), fonts:document.fonts.status==='loaded',
                  ok:!!a&&a.innerText.trim().length>0&&count('table')>0&&count('.katex')>0&&count('pre code')>0}
            })()");
            if (finished) return;
            core.PostWebMessageAsString("## 测试\n\n|第 1 列|第 2 列|\n|--|--|\n|1|2|\n\n$$\\sqrt{a^2+b^2}$$\n\n```python\nprint(42)\n```\n\n<img src='https://example.org/x'>");
            await Task.Delay(200);
            string check=await core.ExecuteScriptAsync(@"(()=>{
                const a=document.getElementById('article'), q=s=>a.querySelector(s);
                const paste=!!q('table')&&!!q('.katex')&&!!q('pre code .hljs-number')&&!q('img')&&q('h2')?.textContent==='测试';
                document.getElementById('plain').click();
                const raw=a.hidden && !document.getElementById('source').hidden;
                document.getElementById('render').click();
                document.getElementById('more').click();
                const zoom=!a.hidden && document.getElementById('zoom').textContent==='110%';
                show('x'.repeat(600001));
                document.getElementById('render').click();
                const fallback=a.hidden && document.getElementById('source').textContent.length===600001;
                show('## Test');
                const recovery=!a.hidden && q('h2')?.textContent==='Test' && !document.getElementById('render').disabled;
                return {paste,raw,zoom,fallback,recovery,ok:paste && raw && zoom && fallback && recovery};
            })()");
            ExitCode=result.Contains("\"ok\":true") && check.Contains("\"ok\":true")?0:2;
            Report("{\"served\":"+served+",\"blocked\":"+blocked+",\"demo\":"+result+",\"switches\":"+check+"}");
            Close();
        } catch(Exception x) { Fail("render-"+x.GetType().Name+"-"+x.HResult.ToString("X8")); }
    }
    void Report(string json) {
        if (test) Console.WriteLine(json);
    }
    void Fail(string reason) {
        if(finished) return;
        watchdog.Stop();
        ExitCode=1;
        if(test) Report("{\"error\":\""+reason+"\"}");
        else MessageBox.Show(this,"阅读窗口未能载入。请确认阅读组件文件完整，并已安装 Microsoft Edge WebView2 运行时。\n"+reason,"阅读",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        Close();
    }
    [STAThread] static int Main(string[] args) {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        int code;
        using(var app=new Reader(Array.IndexOf(args,"--test")>=0,Array.IndexOf(args,"--paste")>=0)) {
            Application.Run(app);
            code=app.ExitCode;
        }
        // 严格限于本次生成的独立临时目录，等待运行时释放锁。
        for(int i=0;i<16 && Directory.Exists(DataDir);i++) {
            try {
                var dir=new DirectoryInfo(DataDir);
                if(dir.Name!=TempName || dir.Parent==null ||
                    !String.Equals(dir.Parent.FullName.TrimEnd('\\'),TempRoot.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase) ||
                    (dir.Attributes & FileAttributes.ReparsePoint)!=0) break;
                dir.Delete(true);
                break;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            System.Threading.Thread.Sleep(125);
        }
        return code;
    }
}
