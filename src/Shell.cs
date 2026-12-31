// Stook: the Windows window. It shows the screens with the web view that is already part of Windows,
// and answers every request itself. Anything aimed at the internet is refused.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Stook")]
[assembly: AssemblyProduct("Stook")]
[assembly: AssemblyDescription("PDF tools that stay on this laptop")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Stook
{
    static class Program
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);
        [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32")] static extern bool AllowSetForegroundWindow(int process);
        internal static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            SetDllDirectory(Path.Combine(Home, "bin"));
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e)
            {
                string f = Path.Combine(Home, "bin", new AssemblyName(e.Name).Name + ".dll");
                return File.Exists(f) ? Assembly.LoadFrom(f) : null;
            };
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Say("Something went wrong inside Stook. Your files are untouched.\n\n" + e.Exception.Message); };
            var files = args.Where(a => a.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)).Select(a => { try { return Path.GetFullPath(a); } catch (Exception) { return null; } }).Where(a => a != null).ToArray();
            string name = "Stook-" + Math.Abs((Environment.UserName + "|" + Home.ToLowerInvariant()).Aggregate(17, (h, c) => unchecked(h * 31 + c)));
            bool first;
            using (var only = new Mutex(true, name, out first))
            {
                if (!first) { Hand(name, files); return; }
                Start(name, files);
                GC.KeepAlive(only);
            }
        }
        static void Start(string name, string[] files)
        {
            string data = Path.Combine(Home, "Data");
            try { Directory.CreateDirectory(data); string t = Path.Combine(data, "check.tmp"); File.WriteAllText(t, ""); File.Delete(t); }
            catch (Exception) { data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Stook"); Directory.CreateDirectory(data); }
            var w = new Window(data, files); Listen(name, w); Application.Run(w);
        }
        internal static void Say(string text) { MessageBox.Show(text, "Stook", MessageBoxButtons.OK, MessageBoxIcon.None); }

        // Opening Stook again brings the open one forward, and hands it any files. This pipe is inside Windows, not a network.
        static void Hand(string name, string[] files)
        {
            try
            {
                using (var p = new NamedPipeClientStream(".", name, PipeDirection.Out))
                {
                    p.Connect(4000); AllowSetForegroundWindow(-1);
                    var b = Encoding.UTF8.GetBytes(string.Join("\n", files) + "\n"); p.Write(b, 0, b.Length);
                }
            }
            catch (Exception) { Say("Stook is already open, but it isn’t answering. Close it from the tray, or restart the laptop, and try again."); }
        }
        static void Listen(string name, Window w)
        {
            var t = new Thread(delegate()
            {
                for (;;)
                {
                    try
                    {
                        using (var p = new NamedPipeServerStream(name, PipeDirection.In, 1))
                        {
                            p.WaitForConnection(); string all; using (var r = new StreamReader(p, Encoding.UTF8)) all = r.ReadToEnd();
                            var files = all.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                            w.BeginInvoke((Action)delegate { w.Front(); w.Give(files); });
                        }
                    }
                    catch (InvalidOperationException) { return; }
                    catch (IOException) { Thread.Sleep(200); }
                }
            });
            t.IsBackground = true; t.Start();
        }
    }

    class Window : Form, IHost
    {
        const string Root = "https://stook.example/";
        readonly string data; readonly Settings settings; readonly Api api; WebView2 web; CoreWebView2Environment env; DateTime began;
        NotifyIcon tray; bool quitting, ready, asking, sure; readonly List<string> waiting = new List<string>();
        static readonly Dictionary<string, string> Back = new Dictionary<string, string> { { "mix", "#F4EDE0" }, { "notes", "#E9EBEE" }, { "sun", "#FBE9DC" }, { "blocks", "#F6EFE2" }, { "toon", "#FFC629" }, { "glow", "#15161D" }, { "clay", "#F8F8F4" }, { "console", "#9FB2DE" }, { "pins", "#D8B07C" }, { "news", "#F3EFE4" }, { "chalk", "#FFFFFF" } };

        public Window(string dataFolder, string[] files)
        {
            data = dataFolder; settings = new Settings(data);
            api = new Api(new Engine(data), this, settings, Path.Combine(Program.Home, "ui"), files);
            Text = "Stook"; Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            string b; BackColor = ColorTranslator.FromHtml(Back.TryGetValue(settings.Text("theme"), out b) ? b : "#F4EDE0");
            CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(Program.Home, "bin")); Place(); Fresh();
        }
        void Fresh() { web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor }; Controls.Add(web); }

        // ---- size and place are remembered
        string PlaceFile { get { return Path.Combine(data, "window.txt"); } }
        [DllImport("user32")] static extern int GetDpiForWindow(IntPtr h);
        void Place()
        {
            var s = Screen.PrimaryScreen.WorkingArea; float k = 1; try { k = GetDpiForWindow(Handle) / 96f; } catch (EntryPointNotFoundException) { }
            Least(k, s);
            int w = Math.Min((int)(1320 * k), s.Width), h = Math.Min((int)(900 * k), s.Height); Bounds = new Rectangle(s.X + (s.Width - w) / 2, s.Y + (s.Height - h) / 2, w, h);
            try
            {
                var n = File.ReadAllText(PlaceFile).Split(' ').Select(int.Parse).ToArray(); var r = new Rectangle(n[0], n[1], n[2], n[3]);
                if (Screen.AllScreens.Any(x => { var i = Rectangle.Intersect(x.WorkingArea, r); return i.Width > 200 && i.Height > 150; })) Bounds = r;
                if (n[4] == 1) WindowState = FormWindowState.Maximized;
            }
            catch (Exception) { }
        }
        void Least(float k, Rectangle s) { MinimumSize = new Size(Math.Min((int)(1000 * k), s.Width), Math.Min((int)(700 * k), s.Height)); }
        void KeepPlace()
        {
            var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            try { File.WriteAllText(PlaceFile, r.X + " " + r.Y + " " + r.Width + " " + r.Height + " " + (WindowState == FormWindowState.Maximized ? 1 : 0)); } catch (Exception) { }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x2E0 && m.LParam != IntPtr.Zero) // moved to a screen with another scale
            {
                int l = Marshal.ReadInt32(m.LParam, 0), t = Marshal.ReadInt32(m.LParam, 4), r = Marshal.ReadInt32(m.LParam, 8), b = Marshal.ReadInt32(m.LParam, 12);
                var to = Rectangle.FromLTRB(l, t, r, b); Least((m.WParam.ToInt64() & 0xFFFF) / 96f, Screen.FromRectangle(to).WorkingArea); Bounds = to;
            }
            base.WndProc(ref m);
        }

        // ---- the screens
        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e); await Launch();
        }
        async Task Launch()
        {
            began = DateTime.UtcNow;
            try { await Begin(); }
            catch (WebView2RuntimeNotFoundException) { Program.Say("Stook needs a part of Windows called WebView2, and it’s missing on this laptop. It comes with Microsoft Edge."); quitting = true; Close(); }
            catch (Exception x) { Program.Say("Stook couldn’t start.\n\n" + x.Message); quitting = true; Close(); }
        }
        async Task Begin()
        {
            // The view may not look anything up, send reports, or fetch updates.
            var o = new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update --disable-domain-reliability --disable-sync --no-pings --no-first-run --host-resolver-rules=\"MAP * ~NOTFOUND\" --disable-features=msSmartScreenProtection,OptimizationHints,Translate,SpareRendererForSitePerProcess" +
                ",msOneAuthWAM,msLazyLoadOneAuthInWebView,msLoadOneAuthInBackground,msForceOneAuthWAM"); // Edge's own Microsoft sign-in part, which goes online by itself. After a WebView2 update, check again with test/netwatch.ps1
            o.IsCustomCrashReportingEnabled = true; // keeps crash reports on this laptop
            env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(data, "View"), o);
            await web.EnsureCoreWebView2Async(env);
            var c = web.CoreWebView2; var s = c.Settings;
            s.AreDevToolsEnabled = false; s.IsStatusBarEnabled = false; s.IsZoomControlEnabled = false; s.IsPinchZoomEnabled = false; s.AreBrowserAcceleratorKeysEnabled = false; s.AreHostObjectsAllowed = false;
            s.IsGeneralAutofillEnabled = false; s.IsPasswordAutosaveEnabled = false; s.IsReputationCheckingRequired = false; s.IsSwipeNavigationEnabled = false;
            c.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            c.WebResourceRequested += Answer;
            c.NavigationStarting += delegate(object q, CoreWebView2NavigationStartingEventArgs a) { if (!a.Uri.StartsWith(Root)) a.Cancel = true; };
            c.NewWindowRequested += delegate(object q, CoreWebView2NewWindowRequestedEventArgs a) { a.Handled = true; };
            c.DownloadStarting += delegate(object q, CoreWebView2DownloadStartingEventArgs a) { a.Cancel = true; };
            c.PermissionRequested += delegate(object q, CoreWebView2PermissionRequestedEventArgs a) { a.State = CoreWebView2PermissionState.Deny; };
            c.ContextMenuRequested += delegate(object q, CoreWebView2ContextMenuRequestedEventArgs a)
            {
                var keep = new[] { "copy", "cut", "paste", "selectAll", "undo", "redo" };
                for (int i = a.MenuItems.Count - 1; i >= 0; i--) if (!keep.Contains(a.MenuItems[i].Name)) a.MenuItems.RemoveAt(i);
                if (a.MenuItems.Count == 0) a.Handled = true;
            };
            c.WebMessageReceived += delegate(object q, CoreWebView2WebMessageReceivedEventArgs a)
            {
                if (!a.Source.StartsWith(Root)) return;
                var l = new List<string>(); foreach (object f in a.AdditionalObjects) { var x = f as CoreWebView2File; if (x != null && (File.Exists(x.Path) || Directory.Exists(x.Path))) l.Add(x.Path); }
                if (l.Count > 0) Give(l.ToArray());
            };
            c.NavigationCompleted += delegate { ready = true; if (waiting.Count > 0) { var w = waiting.ToArray(); waiting.Clear(); Give(w); } };
            c.ProcessFailed += delegate(object q, CoreWebView2ProcessFailedEventArgs a) { if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload(); else if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke((Action)Again); };
            c.Navigate(Root); web.Focus();
        }
        // The web view's main process is gone, so a new one is made. Twice in a row means something is really wrong.
        async void Again()
        {
            if (DateTime.UtcNow - began < TimeSpan.FromSeconds(10)) { quitting = true; Program.Say("The part of Windows that shows Stook’s screens keeps stopping. Restart the laptop and try again."); Close(); return; }
            ready = false; Controls.Remove(web); web.Dispose(); Fresh(); await Launch();
        }
        void Answer(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            string uri = e.Request.Uri;
            if (!uri.StartsWith(Root)) { if (!uri.StartsWith("data:") && !uri.StartsWith("blob:")) e.Response = env.CreateWebResourceResponse(null, 403, "Stook stays offline", ""); return; }
            byte[] body = null; if (e.Request.Content != null) { var m = new MemoryStream(); e.Request.Content.CopyTo(m); body = m.ToArray(); }
            string method = e.Request.Method; var wait = e.GetDeferral();
            Task.Run(delegate { return api.Handle(method, uri.Substring(Root.Length - 1), body); }).ContinueWith(delegate(Task<Reply> t)
            {
                try
                {
                    var r = t.Status == TaskStatus.RanToCompletion ? t.Result : new Reply { Status = 500, Body = new byte[0] };
                    // no-store: pictures of your pages are never written to disk
                    e.Response = env.CreateWebResourceResponse(new MemoryStream(r.Body), r.Status, r.Status == 200 ? "OK" : "Problem", "Content-Type: " + r.Type + "\r\nCache-Control: no-store");
                }
                finally { wait.Complete(); }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        public void Give(string[] files)
        {
            if (files.Length == 0) return; if (!ready) { waiting.AddRange(files); return; }
            web.CoreWebView2.PostWebMessageAsJson(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new { files = files }));
        }

        // ---- the cross and the tray
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            KeepPlace();
            if (e.CloseReason == CloseReason.UserClosing && api.Saving && (quitting || !settings.Flag("tray"))) { e.Cancel = true; quitting = false; Program.Say("Stook is still saving a file. Quit again when it has finished."); }
            else if (e.CloseReason == CloseReason.UserClosing && !quitting && ready && settings.Flag("tray")) { e.Cancel = true; ToTray(); }
            else if (e.CloseReason == CloseReason.UserClosing && ready && !sure) { e.Cancel = true; AskFirst(); }
            base.OnFormClosing(e);
        }
        // Work that isn't saved is only thrown away when the person says so. Screens that don't answer within 2 seconds can't hold Stook open.
        async void AskFirst()
        {
            if (asking) return; asking = true; bool dirty = false; var v = web.CoreWebView2;
            try { if (v.IsSuspended) v.Resume(); var said = v.ExecuteScriptAsync("dirty()"); dirty = await Task.WhenAny(said, Task.Delay(2000)) == said && await said == "true"; } catch (Exception) { }
            if (dirty) { Front(); dirty = MessageBox.Show(this, "Quit without saving? Your changes to this PDF haven’t been saved.", "Stook", MessageBoxButtons.YesNo, MessageBoxIcon.None, MessageBoxDefaultButton.Button2) != DialogResult.Yes; }
            asking = false; if (dirty) { quitting = false; return; } sure = true; Close(); sure = false;
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; } base.OnFormClosed(e); }
        async void ToTray()
        {
            bool first = tray == null; // said once each time Stook runs, because Windows hides new icons behind the ^ arrow
            if (first)
            {
                var m = new ContextMenuStrip(); m.Items.Add("Show Stook", null, delegate { Front(); }); m.Items.Add("Quit Stook", null, delegate { quitting = true; Close(); });
                tray = new NotifyIcon { Icon = Icon, Text = "Stook", ContextMenuStrip = m };
                tray.MouseClick += delegate(object s, MouseEventArgs a) { if (a.Button == MouseButtons.Left) Front(); };
                tray.BalloonTipClicked += delegate { Front(); };
            }
            tray.Visible = true; if (first) tray.ShowBalloonTip(8000, "Stook is still open", "To get it back, click here. Or click the ^ arrow by the clock, then the Stook icon.", ToolTipIcon.None); Hide(); web.CoreWebView2.PostWebMessageAsJson("{\"rest\":true}");
            try { await Task.Delay(1500); if (!Visible) await web.CoreWebView2.TrySuspendAsync(); } catch (Exception) { } // rests while hidden
        }
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
        public void Front()
        {
            if (!Visible) Show(); if (tray != null) tray.Visible = false;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            if (web.CoreWebView2 != null && web.CoreWebView2.IsSuspended) web.CoreWebView2.Resume();
            Activate(); SetForegroundWindow(Handle); web.Focus();
        }

        // ---- what the screens may ask Windows to do
        T On<T>(Func<T> f) { return InvokeRequired ? (T)Invoke(f) : f(); }
        public string[] Pick(string kind, bool many)
        {
            return On(delegate { using (var d = new OpenFileDialog { Filter = kind == "pictures" ? "Pictures|*" + string.Join(";*", Engine.PhotoKinds) : kind == "office" ? "Word, Excel and PowerPoint|*" + string.Join(";*", Engine.OfficeKinds) : kind == "web" ? "Saved web pages|*" + string.Join(";*", Engine.WebKinds) : kind == "cert" ? "Certificates|*.pfx;*.p12" : "PDF files|*.pdf", Multiselect = many, Title = kind == "pictures" ? "Choose pictures" : kind != "pdf" ? "Choose a file" : many ? "Choose PDFs" : "Choose a PDF" }) return d.ShowDialog(this) == DialogResult.OK ? d.FileNames : null; });
        }
        public string PickSave(string folder, string name)
        {
            string e = Path.GetExtension(name).TrimStart('.').ToLowerInvariant(); bool pdf = e == "pdf"; string what = pdf ? "PDF files" : e == "docx" ? "Word files" : e == "xlsx" ? "Excel files" : e == "pptx" ? "PowerPoint files" : e == "txt" ? "Text files" : e.ToUpperInvariant() + " pictures";
            return On(delegate { using (var d = new SaveFileDialog { Filter = what + "|*." + e, DefaultExt = e, AddExtension = true, OverwritePrompt = true, FileName = name, InitialDirectory = folder, Title = pdf ? "Save the new PDF" : "Save the new file" }) return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null; });
        }
        public string PickFolder(string folder, string title) { return On(delegate { return FolderPicker.Show(Handle, folder, title); }); }
        public void Reveal(string path)
        {
            if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\""); else if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
            else throw new UserError("It isn’t there any more.");
        }

        // ---- saved web pages, printed by a hidden view that can't reach the internet and runs no scripts
        public void WebToPdf(string page, string pdf)
        {
            var done = new TaskCompletionSource<bool>(); BeginInvoke((Action)async delegate { try { done.SetResult(await Print(page, pdf)); } catch (Exception e) { done.SetException(e); } });
            bool good; try { good = done.Task.Wait(120000) && done.Task.Result; } catch (AggregateException) { good = false; } if (!good) throw new UserError("Stook couldn’t turn this page into a PDF. It may be damaged.");
        }
        async Task<bool> Print(string page, string pdf)
        {
            var c = await env.CreateCoreWebView2ControllerAsync(Handle);
            try
            {
                c.IsVisible = false; c.Bounds = new Rectangle(0, 0, 1000, 1400); var v = c.CoreWebView2; bool mht = Path.GetExtension(page).StartsWith(".mh", StringComparison.OrdinalIgnoreCase); const string Site = "https://page.example/";
                // Shown as if it came from a site, so it can't open files elsewhere: an address like file://server/picture would go out over the network. A page saved as one file has to be opened as a file.
                if (!mht) v.SetVirtualHostNameToFolderMapping("page.example", Path.GetDirectoryName(page), CoreWebView2HostResourceAccessKind.Deny); string first = mht ? new Uri(page).AbsoluteUri : Site + Uri.EscapeDataString(Path.GetFileName(page)); v.Settings.IsScriptEnabled = false; v.Settings.IsReputationCheckingRequired = false; var loaded = new TaskCompletionSource<bool>();
                v.AddWebResourceRequestedFilter("http*", CoreWebView2WebResourceContext.All); v.WebResourceRequested += delegate(object s, CoreWebView2WebResourceRequestedEventArgs e) { if (mht || !e.Request.Uri.StartsWith(Site, StringComparison.OrdinalIgnoreCase)) e.Response = env.CreateWebResourceResponse(null, 403, "Stook stays offline", ""); };
                v.PermissionRequested += delegate(object s, CoreWebView2PermissionRequestedEventArgs e) { e.State = CoreWebView2PermissionState.Deny; }; v.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; }; v.DownloadStarting += delegate(object s, CoreWebView2DownloadStartingEventArgs e) { e.Cancel = true; };
                v.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e) { if (!string.Equals(e.Uri, first, StringComparison.OrdinalIgnoreCase)) e.Cancel = true; }; v.NavigationCompleted += delegate(object s, CoreWebView2NavigationCompletedEventArgs e) { loaded.TrySetResult(e.IsSuccess); };
                v.Navigate(first); if (!await loaded.Task) return false;
                var o = env.CreatePrintSettings(); o.PageWidth = 8.27; o.PageHeight = 11.69; o.MarginTop = o.MarginBottom = o.MarginLeft = o.MarginRight = .4; o.ShouldPrintBackgrounds = true; o.ShouldPrintHeaderAndFooter = false; return await v.PrintToPdfAsync(pdf, o);
            }
            finally { c.Close(); }
        }

        // ---- opening PDFs with Stook. Only this part touches Windows' own settings, and only when asked.
        const string Kind = "Stook.Pdf", Caps = @"Software\Stook\Capabilities";
        public bool? IsDefault()
        {
            foreach (string k in new[] { "UserChoiceLatest", "UserChoice" })
                foreach (string sub in new[] { @"\ProgId", "" })
                    using (var r = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf\" + k + sub)) { string v = r == null ? null : r.GetValue("ProgId") as string; if (v != null) return v == Kind && string.Equals(Entry(), Opens, StringComparison.OrdinalIgnoreCase); }
            return null;
        }
        // Windows keeps its choice after Stook's own entry is gone, or when Stook has moved, so the entry is looked at too.
        static readonly string Opens = "\"" + Assembly.GetExecutingAssembly().Location + "\" \"%1\"";
        static string Entry() { using (var r = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + Kind + @"\shell\open\command")) return r == null ? null : r.GetValue("") as string; }
        public bool Listed() { return Entry() != null; }
        public void SetDefault(bool on)
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            if (on)
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + Kind)) { k.SetValue("", "PDF"); using (var i = k.CreateSubKey("DefaultIcon")) i.SetValue("", "\"" + exe + "\",0"); using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", Opens); }
                using (var k = Registry.CurrentUser.CreateSubKey(Caps)) { k.SetValue("ApplicationName", "Stook"); k.SetValue("ApplicationDescription", "PDF tools that stay on this laptop"); using (var f = k.CreateSubKey("FileAssociations")) f.SetValue(".pdf", Kind); }
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications")) k.SetValue("Stook", Caps);
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.pdf\OpenWithProgids")) k.SetValue(Kind, new byte[0], RegistryValueKind.None);
            }
            else
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + Kind, false); Registry.CurrentUser.DeleteSubKeyTree(@"Software\Stook", false);
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true)) if (k != null) k.DeleteValue("Stook", false);
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\.pdf\OpenWithProgids", true)) if (k != null) k.DeleteValue(Kind, false);
            }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            Process.Start(new ProcessStartInfo("ms-settings:defaultapps" + (on ? "?registeredAppUser=Stook" : "")) { UseShellExecute = true });
        }
        [DllImport("shell32")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);
    }

    // Windows' modern folder window.
    static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class Dialog { }
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint n, IntPtr types); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i); void Advise(IntPtr e, out uint c); void Unadvise(uint c);
            void SetOptions(uint o); void GetOptions(out uint o); void SetDefaultFolder(IShellItem i); void SetFolder(IShellItem i); void GetFolder(out IShellItem i); void GetCurrentSelection(out IShellItem i);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string n); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string n); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string t);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string t); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string t); void GetResult(out IShellItem i);
        }
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem { void BindToHandler(IntPtr b, ref Guid h, ref Guid r, out IntPtr v); void GetParent(out IShellItem i); void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name); }
        [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr b, ref Guid id, out IShellItem item);
        public static string Show(IntPtr owner, string start, string title)
        {
            var d = (IFileDialog)new Dialog(); uint o; d.GetOptions(out o); d.SetOptions(o | 0x20 | 0x40 | 0x800); // folders only, on this computer, must exist
            d.SetTitle(title); d.SetOkButtonLabel("Use this folder");
            if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) { var id = typeof(IShellItem).GUID; IShellItem i; SHCreateItemFromParsingName(start, IntPtr.Zero, ref id, out i); d.SetFolder(i); }
            if (d.Show(owner) != 0) return null;
            IShellItem r; d.GetResult(out r); string p; r.GetDisplayName(0x80058000, out p); return p;
        }
    }
}
