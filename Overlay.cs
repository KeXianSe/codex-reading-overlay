using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.ComponentModel;
using System.Collections.Generic;
[assembly: AssemblyTitle("Codex 阅读背景")]
[assembly: AssemblyDescription("跟随本机 ChatGPT / Codex 窗口的透明背景，重复运行可退出")]

internal static class Win {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    internal struct Blend { public byte op, flags, alpha, format; }
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetClassName(IntPtr h,StringBuilder name,int len);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint opts);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] internal static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr h,int key,out int value,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] internal static extern int GetBounds(IntPtr h,int key,out Rect rect,int size);
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dc,ref Point dst,ref Size size,IntPtr src,ref Point zero,uint color,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr h);
}

internal sealed class PictureLayer : NativeWindow, IDisposable {
    public Action OnRead;
    readonly Bitmap art;
    static Bitmap LoadArtwork() {
        using(Stream data=Assembly.GetExecutingAssembly().GetManifestResourceStream("wallpaper.png")) {
            if(data!=null) {
                using(Image original=Image.FromStream(data)) {
                    var copy=new Bitmap(original.Width,original.Height);
                    using(Graphics g=Graphics.FromImage(copy)) {
                        g.Clear(Color.White);
                        g.DrawImageUnscaled(original,0,0);
                    }
                    return copy;
                }
            }
        }
        // 源码版默认使用几何纹理。无需下载或分发插画。
        var art=new Bitmap(1600,1000);
        using(Graphics g=Graphics.FromImage(art))
        using(var fill=new LinearGradientBrush(new Rectangle(0,0,1600,1000),
                  Color.White, Color.FromArgb(216,206,250), 10f))
        using(var stroke=new Pen(Color.FromArgb(112,123,100,206),2f)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillRectangle(fill,0,0,1600,1000);
            for(int i=0;i<32;i++) {
                g.DrawBezier(stroke,450,1000+12*i,1450-9*i,840-17*i,
                             1010+10*i,200+8*i,1630,-24+16*i);
            }
        }
        return art;
    }
    public PictureLayer() {
        art=LoadArtwork();
        CreateHandle(new CreateParams {
            Caption="Codex 阅读背景",
            Style=unchecked((int)0x80000000), // WS_POPUP
            ExStyle=0x08000000|0x80000|0x80|0x20 // NOACTIVATE, LAYERED, TOOLWINDOW, TRANSPARENT
        });
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg==0x312 && m.WParam.ToInt32()==1264) {if(OnRead!=null)OnRead();return;}
        if (m.Msg==0x84) {m.Result=new IntPtr(-1); return;} // HTTRANSPARENT
        if (m.Msg==0x21) {m.Result=new IntPtr(3); return;}  // MA_NOACTIVATE
        base.WndProc(ref m);
    }
    public void Dispose() { DestroyHandle(); art.Dispose(); }
    static double Smooth(double t) {
        t=Math.Max(0,Math.Min(1,t));
        return t*t*(3-2*t);
    }
    // 淡化正文和底部编辑框内的图案，靠近外侧时平滑恢复。只按窗口大小和 DPI 计算。
    public Bitmap Paint(int windowWidth,int height,bool dark,int dpi,int reading) {
        int width=Math.Min(windowWidth,(int)Math.Round(height*1.32));
        Bitmap image=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
        int drawWidth=(int)Math.Round(height*art.Width/(double)art.Height);
        using (Graphics g=Graphics.FromImage(image)) {
            g.CompositingMode=CompositingMode.SourceCopy;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using (ImageAttributes edges=new ImageAttributes()) {
                edges.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(art,new Rectangle(width-drawWidth,0,drawWidth,height),0,0,art.Width,art.Height,GraphicsUnit.Pixel,edges);
            }
        }
        BitmapData pixels=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try {
            int len=pixels.Stride*height;
            byte[] data=new byte[len];
            Marshal.Copy(pixels.Scan0,data,0,len);
            int[] ramp=new int[width], protection=new int[width];
            double scale=Math.Max(1,dpi/96.0);
            // 对话正文宽约 48rem，左栏约 296 个逻辑像素。小窗口优先保证正文易读。
            double gutter=Math.Max(0,(windowWidth-(768+296)*scale)*0.5);
            double edge=Math.Max(0,gutter-50*scale);
            double feather=Math.Max(68*scale,Math.Min(0.11*height,112*scale));
            double body=reading==2?0.105:0.25, input=reading==2?0.035:0.10;
            double inputHeight=Math.Min(142*scale,height*0.24);
            double transition=Math.Min(78*scale,height*0.125);
            for(int x=0;x<width;x++) {
                ramp[x]=(int)(256*Smooth(x/(width*0.25)));
                if(reading!=0) protection[x]=(int)Math.Round(ramp[x]*Smooth((width-x-edge)/feather));
            }
            for(int y=0;y<height;y++) {
                int p=y*pixels.Stride;
                double bottom=Smooth((y-height+inputHeight+transition)/transition);
                int fade=(int)Math.Round(256*(1-body+(body-input)*bottom));
                for(int x=0;x<width;x++,p+=4) {
                    int b=data[p],g=data[p+1],r=data[p+2];
                    int low=Math.Min(b,Math.Min(g,r)),f=ramp[x]-((protection[x]*fade+128)>>8);
                    int a=(255-low)*f/256;
                    if(!dark) {
                        data[p]=(byte)((b-low)*f/256);
                        data[p+1]=(byte)((g-low)*f/256);
                        data[p+2]=(byte)((r-low)*f/256);
                        data[p+3]=(byte)a;
                    } else {
                        int glow=Math.Min(126,(a*3)/5);
                        data[p]=(byte)glow;
                        data[p+1]=(byte)(glow*7/10);
                        data[p+2]=(byte)(glow*8/10);
                        data[p+3]=(byte)glow;
                    }
                }
            }
            Marshal.Copy(data,0,pixels.Scan0,len);
        } finally {image.UnlockBits(pixels);}
        return image;
    }
    public void Update(Bitmap frame,Point dst,byte opacity) {
        IntPtr dc=Win.CreateCompatibleDC(IntPtr.Zero);
        IntPtr hBmp=frame.GetHbitmap(Color.FromArgb(0)),before=Win.SelectObject(dc,hBmp);
        try {
            var blend=new Win.Blend {alpha=opacity,format=1};
            Size s=frame.Size;
            Point zero=Point.Empty;
            if(!Win.UpdateLayeredWindow(Handle,IntPtr.Zero,ref dst,ref s,dc,ref zero,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        } finally {
            Win.SelectObject(dc,before); Win.DeleteObject(hBmp); Win.DeleteDC(dc);
        }
    }
}

internal sealed class Wallpaper : ApplicationContext {
    readonly PictureLayer layer=new PictureLayer();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly EventWaitHandle stop;
    readonly Icon icon;
    readonly ToolStripMenuItem pause;
    readonly List<ToolStripMenuItem> levels=new List<ToolStripMenuItem>();
    readonly List<ToolStripMenuItem> modes=new List<ToolStripMenuItem>();
    IntPtr target;
    int targetPid;
    bool paused, shown, dirty=true, previousDark, shortcut;
    int strength=1, mode=0, reading=1, previousReading=-1, previousDpi;
    readonly byte[] alphas={123,207,247};
    Size lastSize, pending;
    Point lastPoint;
    DateTime changed, nextFind;
    Bitmap frame;
    static Icon MakeIcon() {
        using (var surface=new Bitmap(48,48))
        using (var g=Graphics.FromImage(surface))
        using (var brush=new LinearGradientBrush(new Rectangle(0,0,48,48),Color.FromArgb(190,159,247),Color.FromArgb(98,63,158),70f)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillEllipse(brush,1,1,46,46);
            g.FillPolygon(Brushes.White,new Point[]{new Point(22,6),new Point(27,20),new Point(40,25),new Point(27,29),new Point(22,42),new Point(18,29),new Point(6,25),new Point(18,20)});
            g.FillEllipse(Brushes.White,31,9,6,6);
            IntPtr handle=surface.GetHicon();
            try {using(Icon borrowed=Icon.FromHandle(handle))return (Icon)borrowed.Clone();}
            finally{Win.DestroyIcon(handle);}
        }
    }
    void Notify(string message) {
        tray.ShowBalloonTip(3300,"Codex · 阅读助手",message,ToolTipIcon.Info);
    }
    void Read(bool paste) {
        try {
            string dir=Path.Combine(Application.StartupPath,"reader");
            string file=Path.Combine(dir,"Reader.exe");
            if(!File.Exists(file)) throw new FileNotFoundException("找不到阅读组件，请将整个文件夹放回主程序旁。");
            Process.Start(new ProcessStartInfo(file,paste?"--paste":""){WorkingDirectory=dir,UseShellExecute=false}).Dispose();
        } catch(Exception e) {Notify(e.Message);}
    }
    void SetShortcut(bool on) {
        if(shortcut==on) return;
        if(on) shortcut=Win.RegisterHotKey(layer.Handle,1264,0x4003,0x4D);
        else {Win.UnregisterHotKey(layer.Handle,1264);shortcut=false;}
    }
    void Restore() {
        try {
            ReadingTheme.Set(false);
            if(LaunchPreference.Enabled) LaunchPreference.Set(false);
            ExitThread();
        } catch(Exception e) { Notify("恢复未完成。"+e.Message); }
    }
    public Wallpaper(EventWaitHandle signal) {
        stop=signal;
        icon=MakeIcon();
        tray.Icon=icon;
        tray.Text="Codex 阅读助手 · 双击切换背景，右键切换主题或恢复";
        pause=new ToolStripMenuItem("显示窗口背景",null,delegate { Toggle(); });
        pause.Checked=true;
        menu.Items.Add(pause);
        var themeSwitch=new ToolStripMenuItem("Markdown 高对比主题");
        themeSwitch.Click+=delegate {
            try {
                ReadingTheme.Set(!ReadingTheme.Enabled);
                Notify((ReadingTheme.Enabled?"已写入高对比主题。":"已恢复原来的外观设置。")+"若颜色或字号未刷新，重开 Codex 即可。");
            } catch(Exception e) {Notify(e.Message);}
            themeSwitch.Checked=ReadingTheme.Enabled;
        };
        menu.Items.Add(themeSwitch);
        var open=new ToolStripMenuItem("阅读已复制的回答",null,delegate {Read(true);});
        open.ShortcutKeyDisplayString="Ctrl+Alt+M";
        menu.Items.Add(open);
        menu.Items.Add("查看排版示例",null,delegate {Read(false);});
        layer.OnRead=delegate {if(target!=IntPtr.Zero && Win.GetForegroundWindow()==target)Read(true);};
        menu.Items.Add(new ToolStripSeparator());
        AddChoices(new string[]{"淡雅","标准","清晰"},levels,true);
        var readingMenu=new ToolStripMenuItem("对话区背景");
        string[] readingNames={"原浓度","调淡（默认）","更淡"};
        for(int i=0;i<readingNames.Length;i++) {
            int choice=i;
            var item=new ToolStripMenuItem(readingNames[i]);
            item.Checked=i==reading;
            item.Click+=delegate {
                reading=choice;
                for(int j=0;j<readingMenu.DropDownItems.Count;j++)
                    ((ToolStripMenuItem)readingMenu.DropDownItems[j]).Checked=j==reading;
            };
            readingMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(readingMenu);
        menu.Items.Add(new ToolStripSeparator());
        AddChoices(new string[]{"跟随应用","浅色背景","深色背景"},modes,false);
        menu.Items.Add(new ToolStripSeparator());
        var startup=new ToolStripMenuItem("登录 Windows 后启动");
        startup.Click+=delegate {
            try {LaunchPreference.Set(!LaunchPreference.Enabled);} catch(Exception e) {Notify(e.Message);}
            startup.Checked=LaunchPreference.Enabled;
        };
        menu.Items.Add(startup);
        menu.Opening+=delegate {startup.Checked=LaunchPreference.Enabled;themeSwitch.Checked=ReadingTheme.Enabled;};
        menu.Items.Add("全部恢复并退出",null,delegate {Restore();});
        tray.ContextMenuStrip=menu;
        tray.MouseDoubleClick+=delegate(object o,MouseEventArgs e) {if (e.Button==MouseButtons.Left) Toggle();};
        tray.Visible=true;
        timer.Interval=70;
        timer.Tick+=delegate {
            try {Tick();}
            catch(Exception e) {
                HideLayer(); timer.Stop();
                MessageBox.Show("背景显示已停止。"+e.Message,"Codex 背景",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                ExitThread();
            }
        };
        timer.Start();
    }
    void AddChoices(string[] names,List<ToolStripMenuItem> group,bool intensity) {
        for(int i=0;i<names.Length;i++) {
            int n=i;
            var item=new ToolStripMenuItem(names[i]);
            item.Checked=n==(intensity?strength:mode);
            item.Click+=delegate {
                if(intensity) strength=n; else mode=n;
                for(int j=0;j<group.Count;j++) group[j].Checked=n==j;
                dirty=true;
            };
            menu.Items.Add(item); group.Add(item);
        }
    }
    void Toggle() {paused=!paused; pause.Checked=!paused; if(paused)HideLayer();}
    void HideLayer() { if(shown) { Win.ShowWindow(layer.Handle,0); shown=false; } }
    // 仅匹配 Windows 商店版 OpenAI.Codex 包中的桌面主窗口。
    void FindApp() {
        foreach(string name in new string[]{"ChatGPT","Codex"}) {
            Process[] all=Process.GetProcessesByName(name);
            try {
                foreach(Process process in all) {
                    try {
                        IntPtr h=process.MainWindowHandle;
                        if(h==IntPtr.Zero) continue;
                        var cls=new StringBuilder(128);
                        Win.GetClassName(h,cls,128);
                        if(cls.ToString()!="Chrome_WidgetWin_1") continue;
                        string path=process.MainModule.FileName;
                        if(path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)<0 ||
                           !path.EndsWith(@"\app\"+name+".exe",StringComparison.OrdinalIgnoreCase)) continue;
                        target=h; targetPid=process.Id; return;
                    } catch(InvalidOperationException) {} catch(Win32Exception) {}
                }
            } finally {foreach(Process p in all) p.Dispose();}
        }
    }
    void Tick() {
        if(stop.WaitOne(0)) {Restore();return;}
        int pid;
        if(target==IntPtr.Zero || !Win.IsWindow(target) || Win.GetWindowThreadProcessId(target,out pid)==0 || pid!=targetPid) {
            HideLayer(); SetShortcut(false);target=IntPtr.Zero;
            if(DateTime.UtcNow<nextFind) return;
            nextFind=DateTime.UtcNow.AddSeconds(2);
            FindApp();
            if(target==IntPtr.Zero) {timer.Interval=350;return;}
            timer.Interval=70;
        }
        bool active=Win.IsWindowVisible(target) && !Win.IsIconic(target) && Win.GetForegroundWindow()==target;
        SetShortcut(active);
        if(paused || !active) {
            HideLayer(); return;
        }
        Win.Rect r;
        int cloaked, theme;
        if(Win.GetBounds(target,9,out r,16)!=0 ||
            (Win.DwmGetWindowAttribute(target,14,out cloaked,4)==0 && cloaked!=0)) {HideLayer();return;}
        Size size=new Size(r.right-r.left,r.bottom-r.top);
        if(size.Width<400 || size.Height<260 || (long)size.Width*size.Height>50000000L) {HideLayer(); return;}
        bool dark=mode==2 || (mode==0 && Win.DwmGetWindowAttribute(target,20,out theme,4)==0 && theme!=0);
        int dpi=(int)Win.GetDpiForWindow(target);
        if(size!=pending) {pending=size;changed=DateTime.UtcNow;}
        if(size!=lastSize && frame!=null && (DateTime.UtcNow-changed).TotalMilliseconds<130) {HideLayer();return;}
        if(frame==null || size!=lastSize || previousDark!=dark || previousReading!=reading || previousDpi!=dpi) {
            if(frame!=null)frame.Dispose();
            frame=layer.Paint(size.Width,size.Height,dark,dpi,reading);
            previousReading=reading; previousDpi=dpi;
            lastSize=size; previousDark=dark;dirty=true;
        }
        Point pt=new Point(r.right-frame.Width,r.top);
        if(dirty) { layer.Update(frame,pt,alphas[strength]); lastPoint=pt;dirty=false; }
        if(Win.GetForegroundWindow()!=target) {HideLayer();return;}
        IntPtr above=Win.GetWindow(target,3); // GW_HWNDPREV
        if(!shown || above!=layer.Handle || pt!=lastPoint) {
            uint options=0x10|0x01|0x40|0x200; // NOACTIVATE, NOSIZE, SHOWWINDOW, NOOWNERZORDER
            if(above==layer.Handle) options|=4;
            else if(above!=IntPtr.Zero && (Win.GetWindowLong(above,-20)&8)!=0) above=IntPtr.Zero;
            shown=Win.SetWindowPos(layer.Handle,above,pt.X,pt.Y,0,0,options);
            lastPoint=pt;
        }
    }
    protected override void Dispose(bool disposing) {
        if(disposing) {
            timer.Stop(); timer.Dispose(); tray.Visible=false;
            tray.Dispose(); menu.Dispose(); icon.Dispose();
            if(frame!=null)frame.Dispose();
            SetShortcut(false);layer.Dispose();
        }
        base.Dispose(disposing);
    }
    [STAThread]
    static void Main(string[] args) {
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        bool first;
        using (var stop=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CodexReadingOverlay_v1",out first)) {
            if(!first) {if(args.Length==0 || args[0]=="--restore")stop.Set();return;}
            if(args.Length>0 && args[0]=="--restore") {ReadingTheme.Set(false);if(LaunchPreference.Enabled)LaunchPreference.Set(false);return;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Wallpaper app=new Wallpaper(stop)) Application.Run(app);
        }
    }
}



internal static class LaunchPreference {
    const string Name = "Codex 阅读背景.lnk";
    const string Note = "Codex 阅读背景 · 登录 Windows 后启动";
    const string Args = "--startup";

    static string ShortcutPath(bool create) {
        string dir = Environment.GetFolderPath(Environment.SpecialFolder.Startup,
            create ? Environment.SpecialFolderOption.Create : Environment.SpecialFolderOption.None);
        if (String.IsNullOrEmpty(dir)) {
            if (!create) return null;
            throw new IOException("找不到当前用户的启动文件夹。");
        }
        return Path.Combine(Path.GetFullPath(dir), Name);
    }

    // WScript.Shell 的 CreateShortcut 只打开对象，执行 Save 才写入磁盘。
    static object Call(object obj, string name, BindingFlags flags, params object[] args) {
        return obj.GetType().InvokeMember(name, flags, null, obj, args);
    }
    static bool InspectOrWrite(string file, bool write) {
        string exe = Path.GetFullPath(Application.ExecutablePath);
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        object link = null;
        try {
            link = Call(shell, "CreateShortcut", BindingFlags.InvokeMethod, file);
            if (write) {
                Call(link, "TargetPath", BindingFlags.SetProperty, exe);
                Call(link, "WorkingDirectory", BindingFlags.SetProperty, Path.GetDirectoryName(exe));
                Call(link, "Arguments", BindingFlags.SetProperty, Args);
                Call(link, "Description", BindingFlags.SetProperty, Note);
                Call(link, "Save", BindingFlags.InvokeMethod);
                return true;
            }
            string target = (string)Call(link, "TargetPath", BindingFlags.GetProperty);
            return !String.IsNullOrEmpty(target) && Path.IsPathRooted(target)
                && String.Equals(Path.GetFullPath(target), exe, StringComparison.OrdinalIgnoreCase)
                && (string)Call(link, "Arguments", BindingFlags.GetProperty) == Args
                && (string)Call(link, "Description", BindingFlags.GetProperty) == Note;
        } finally {
            if (link != null) Marshal.ReleaseComObject(link);
            Marshal.ReleaseComObject(shell);
        }
    }
    static bool Ours(string path) {
        return path != null && File.Exists(path)
            && (File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0
            && InspectOrWrite(path, false);
    }

    public static bool Enabled {
        get {
            try { return Ours(ShortcutPath(false)); }
            catch (Exception) { return false; }
        }
    }
    public static void Set(bool enable) {
        string path = ShortcutPath(enable);
        if (path == null) return;
        if (File.Exists(path) || Directory.Exists(path)) {
            if (!Ours(path)) throw new IOException("启动文件夹中的同名项目不属于此程序，已保留原样。");
            if (!enable) File.Delete(path);
            return;
        }
        if (!enable) return;

        // 先在临时目录写入并回读。File.Move 不会覆盖同时出现的同名文件。
        string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lnk");
        try {
            InspectOrWrite(temp, true);
            if (!Ours(temp)) throw new IOException("未能验证启动快捷方式。");
            File.Move(temp, path);
            temp = null;
        } finally {
            if (temp != null && File.Exists(temp)) File.Delete(temp);
        }
    }
}


// 只管理当前用户 [desktop] 下的六个外观字段。已有自定义值时不覆盖。
internal static class ReadingTheme {
    const string Begin="# BEGIN Codex Reading Overlay v1";
    const string End="# END Codex Reading Overlay v1";
    static readonly string[] Settings={
        "sansFontSize = 15",
        "codeFontSize = 14",
        "appearanceLightCodeThemeId = \"github\"",
        "appearanceDarkCodeThemeId = \"github\"",
        "appearanceLightChromeTheme = { accent = \"#5743BB\", accentSource = \"custom\", contrast = 78, ink = \"#141827\", surface = \"#FFFFFF\", opaqueWindows = true, fonts = { code = \"Consolas\", ui = \"Segoe UI\" }, semanticColors = { diffAdded = \"#096749\", diffRemoved = \"#B52D49\", skill = \"#5743BB\" } }",
        "appearanceDarkChromeTheme = { accent = \"#BCA8FF\", accentSource = \"custom\", contrast = 82, ink = \"#F1F4FC\", surface = \"#141723\", opaqueWindows = true, fonts = { code = \"Consolas\", ui = \"Segoe UI\" }, semanticColors = { diffAdded = \"#75E1B8\", diffRemoved = \"#FFA3AF\", skill = \"#BCA8FF\" } }"
    };
    static readonly Regex Header = new Regex(@"(?m)^[ \t]*\[desktop\][ \t]*(?:#[^\r\n]*)?\r?\n");
    static string Config {
        get {
            string dir=Environment.GetEnvironmentVariable("CODEX_HOME");
            if(String.IsNullOrEmpty(dir)) dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
            return Path.Combine(dir,"config.toml");
        }
    }
    static bool Owned(string text) {
        return text.Contains(Begin) && text.Contains(End);
    }
    public static bool Enabled {
        get {try {return Owned(File.ReadAllText(Config,Encoding.UTF8));} catch {return false;}}
    }
    public static string Transform(string input,bool enabled) {
        if(!enabled && !Owned(input)) return input;
        var match=Header.Match(input);
        if(!match.Success || Header.Matches(input).Count!=1)
            throw new InvalidDataException("未找到唯一的 [desktop] 外观设置段，已保留原文件。");
        int start=match.Index+match.Length;
        Match following=Regex.Match(input.Substring(start),@"(?m)^[ \t]*\[");
        int len=following.Success ? following.Index : input.Length-start;
        string body=input.Substring(start,len);
        string nl=match.Value.EndsWith("\r\n")?"\r\n":"\n";
        if(enabled) {
            if(Owned(body)) return input;
            if(input.Contains(Begin)||input.Contains(End)) throw new InvalidDataException("原配置中有未完成的主题标记，已保留。");
            foreach(string s in Settings) {
                string k=s.Split('=')[0].Trim();
                if(Regex.IsMatch(body,@"(?m)^[ \t]*['\""]?"+k+@"['\""]?\s*[.=]") ||
                   Regex.IsMatch(input,@"(?m)^[ \t]*\[desktop\."+k+@"[.\]]"))
                    throw new InvalidDataException("检测到已有的 "+k+" 自定义设置。为了保留你的配色，本次没有覆盖。");
            }
            return input.Insert(start,Begin+nl+String.Join(nl,Settings)+nl+End+nl);
        }
        if(!Owned(body)) throw new InvalidDataException("外观设置段已被移动，未改动原配置。");
        // 仅在标记内删除本工具写入且用户未改动的行。不要抹去字符串值中的空格差异。
        var begin=Regex.Matches(body,@"(?m)^"+Regex.Escape(Begin)+@"\r?\n");
        var end=Regex.Matches(body,@"(?m)^"+Regex.Escape(End)+@"(?:\r?\n|\z)");
        if(begin.Count!=1 || end.Count!=1 || begin[0].Index>=end[0].Index)
            throw new InvalidDataException("主题标记有误，已保留原文件。");
        int from=begin[0].Index, to=end[0].Index+end[0].Length;
        var expected=new HashSet<string>(Settings);
        string updated=Regex.Replace(body.Substring(from,to-from),@"[^\n]+(?:\n|$)",delegate(Match line) {
            string t=line.Value.Trim();
            return t==Begin || t==End || expected.Contains(t) ? "" : line.Value;
        });
        return input.Substring(0,start+from)+updated+input.Substring(start+to);
    }
    public static void Set(bool enable) {
        string file=Config;
        if(!File.Exists(file) && !enable) return;
        if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("配置文件是链接，已保留原样。");
        byte[] before=File.ReadAllBytes(file);
        var utf=new UTF8Encoding(false,true);
        string input=utf.GetString(before);
        string output=Transform(input,enable);
        if(input==output) return;
        string name=Path.Combine(Path.GetDirectoryName(file),".codex-reading-"+Guid.NewGuid().ToString("N")+".tmp");
        try {
            File.WriteAllText(name,output,utf);
            if(!File.ReadAllBytes(file).SequenceEqual(before)) throw new IOException("Codex 刚刚更改了设置，请再试一次。");
            File.Replace(name,file,null);
        } finally {if(File.Exists(name)) File.Delete(name);}
    }
}
