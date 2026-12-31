// Test only: opens the real window and asks its hidden web view to print saved pages. Built next to a copy of the app by window.ps1.
using System; using System.IO; using System.Runtime.InteropServices; using System.Reflection; using System.Threading; using System.Windows.Forms;
namespace Stook {
  static class WindowTest {
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);
    [STAThread] static int Main(string[] a) {
      SetDllDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin"));
      AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e) { string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(f) ? Assembly.LoadFrom(f) : null; };
      return Go(a);
    }
    static int Go(string[] a) { // page, pdf, page, pdf ...
      int bad = 0; string data = Path.Combine(Program.Home, "Data"); Directory.CreateDirectory(data); var w = new Window(data, new string[0]);
      w.Shown += delegate { var t = new Thread(delegate() {
        Thread.Sleep(4000);
        for (int i = 0; i + 1 < a.Length; i += 2) try { w.WebToPdf(a[i], a[i + 1]); Console.WriteLine("ok   " + Path.GetFileName(a[i])); } catch (Exception e) { bad++; Console.WriteLine("FAIL " + Path.GetFileName(a[i]) + " " + e.Message); }
        w.BeginInvoke((Action)delegate { Application.Exit(); }); }); t.IsBackground = true; t.Start(); };
      Application.Run(w); return bad;
    }
  }
}
