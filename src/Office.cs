// Stook: Word, Excel and PowerPoint files, and saved web pages, to PDF. Only the first of these needs Office on the PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Stook
{
    static class Office
    {
        static readonly Dictionary<string, string[]> Kinds = new Dictionary<string, string[]> {
            { "Word", new[] { ".doc", ".docx", ".docm", ".rtf", ".odt" } }, { "Excel", new[] { ".xls", ".xlsx", ".xlsm", ".csv" } }, { "PowerPoint", new[] { ".ppt", ".pptx", ".pptm" } } };
        public static string[] Endings { get { return Kinds.Values.SelectMany(k => k).ToArray(); } }
        public static string For(string file) { string e = Path.GetExtension(file).ToLowerInvariant(); return Kinds.Where(k => k.Value.Contains(e)).Select(k => k.Key).FirstOrDefault(); }
        // The name of the file at the top or foot of a page: the real one, not the working copy's. The folder (&Z) is left out. Null when there is nothing to change.
        static string Named(string h, string name) { string r = Regex.Replace(h ?? "", "&(&|F|Z)", m => m.Value == "&F" ? (char.IsDigit(name[0]) ? " " : "") + name.Replace("&", "&&") : m.Value == "&Z" ? "" : m.Value); return r == (h ?? "") ? null : r; }
        public static bool Has(string app) { return Type.GetTypeFromProgID(app + ".Application") != null; }

        // Works on a copy, in a hidden Office program of its own. Documents the person has open are never touched.
        public static void Print(string app, string copy, string pdf, string name)
        {
            string exe = app == "Word" ? "WINWORD" : app == "Excel" ? "EXCEL" : "POWERPNT"; Exception bad = null; var before = new HashSet<int>(Process.GetProcessesByName(exe).Select(p => p.Id)); int mine = 0;
            var t = new Thread(delegate()
            {
                dynamic o = null;
                try
                {
                    o = Activator.CreateInstance(Type.GetTypeFromProgID(app + ".Application")); mine = Process.GetProcessesByName(exe).Where(p => !before.Contains(p.Id) && p.MainWindowHandle == IntPtr.Zero).Select(p => p.Id).FirstOrDefault(); // one with a window is theirs
                    try { o.AutomationSecurity = 3; } catch (Exception) { } // macros stay off
                    if (app == "Word") { o.DisplayAlerts = 0; dynamic f = o.Documents.Open(copy, false, true, false, "?"); f.ExportAsFixedFormat(pdf, 17); f.Close(0); }
                    else if (app == "Excel")
                    {
                        o.DisplayAlerts = false; dynamic f = o.Workbooks.Open(copy, 0, true, Type.Missing, "?", "?");
                        foreach (dynamic s in f.Worksheets) try { if (!(s.PageSetup.Zoom is bool)) { s.PageSetup.Zoom = false; s.PageSetup.FitToPagesWide = 1; s.PageSetup.FitToPagesTall = false; } } catch (COMException) { } // no column is cut off
                        foreach (dynamic s in f.Worksheets) try { dynamic g = s.PageSetup; string h; if ((h = Named(g.LeftHeader, name)) != null) g.LeftHeader = h; if ((h = Named(g.CenterHeader, name)) != null) g.CenterHeader = h; if ((h = Named(g.RightHeader, name)) != null) g.RightHeader = h; if ((h = Named(g.LeftFooter, name)) != null) g.LeftFooter = h; if ((h = Named(g.CenterFooter, name)) != null) g.CenterFooter = h; if ((h = Named(g.RightFooter, name)) != null) g.RightFooter = h; } catch (COMException) { }
                        f.ExportAsFixedFormat(0, pdf); f.Close(false);
                    }
                    else { o.DisplayAlerts = 1; dynamic f = o.Presentations.Open(copy, -1, 0, 0); f.SaveAs(pdf, 32); f.Close(); }
                }
                catch (Exception e) { bad = e; }
                // If the person opened something in this copy of the program meanwhile, it is theirs now, and it stays open.
                finally { if (o != null) { try { if (mine != 0) { dynamic all = app == "Word" ? o.Documents : app == "Excel" ? o.Workbooks : o.Presentations; foreach (dynamic f in all) if (string.Equals((string)f.FullName, copy, StringComparison.OrdinalIgnoreCase)) { if (app == "Word") f.Close(0); else if (app == "Excel") f.Close(false); else f.Close(); break; } if ((int)all.Count > 0) { mine = 0; o.Visible = app == "PowerPoint" ? (object)-1 : true; } else if (app == "Word") o.Quit(0); else o.Quit(); } } catch (Exception) { } try { Marshal.FinalReleaseComObject((object)o); } catch (Exception) { } } } // an error left over here would end Stook
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); bool done = t.Join(TimeSpan.FromMinutes(4));
            if (mine != 0) try { var p = Process.GetProcessById(mine); if (p.ProcessName == exe && !p.WaitForExit(done ? 5000 : 0) && p.MainWindowHandle == IntPtr.Zero) { p.Kill(); p.WaitForExit(5000); } } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            if (!done) throw new UserError(app + " took too long, so Stook stopped it. Open the file in " + app + " to see if it asks something.");
            if (bad != null || !File.Exists(pdf)) throw new UserError(app + " couldn’t turn this file into a PDF. It may be damaged, empty, or locked with a password.");
        }
    }

    public partial class Engine
    {
        public static readonly string[] OfficeKinds = Office.Endings, WebKinds = { ".html", ".htm", ".mhtml", ".mht" };
        public static string OfficeFor(string path) { return Office.For(path); }
        public static bool HasOffice(string app) { return app != null && Office.Has(app); }

        // print: makes the PDF (second path) from a file (first path).
        void Through(string path, string target, bool copy, Action<string, string> print)
        {
            var info = new FileInfo(path); if (!info.Exists) throw new UserError("This file isn’t there any more: " + info.Name, "missing"); if (info.Length == 0) throw new UserError(info.Name + " is empty.");
            string from = copy ? Path.ChangeExtension(Temp(), info.Extension) : info.FullName, pdf = Path.ChangeExtension(Temp(), ".pdf");
            try
            {
                if (copy) File.WriteAllBytes(from, File.ReadAllBytes(info.FullName)); print(from, pdf);
                Finish(delegate(string side) { File.Copy(pdf, side); Close(Open(side, null).Id); }, target, new[] { info.FullName }, false);
            }
            catch (IOException) { throw new UserError("Windows won’t let Stook read " + info.Name + ". Another program may be using it."); }
            finally { if (copy) { Wipe(from); Forget(Path.GetFileNameWithoutExtension(from)); } Wipe(pdf); }
        }
        // Office and Windows put the working copy in their lists of recent files. It is gone, so its entries go too.
        static void Forget(string name)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (string d in new[] { @"Microsoft\Office\Recent", @"Microsoft\Windows\Recent" }) try { foreach (string f in Directory.GetFiles(Path.Combine(home, d), name + "*.lnk")) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        public void FromOffice(string path, string target)
        {
            string app = Office.For(path); if (app == null) throw new UserError("Stook can’t turn this kind of file into a PDF."); if (!Office.Has(app)) throw new UserError("This tool needs Microsoft " + app + ", and it isn’t on this PC.", "nooffice");
            using (var f = File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete) : null) if (f != null && Path.GetExtension(path).Length == 5 && f.ReadByte() == 0xD0 && f.ReadByte() == 0xCF) throw new UserError("This file is locked with a password. Open it in " + app + ", take the password off, and try again.");
            Through(path, target, true, delegate(string a, string b) { Office.Print(app, a, b, Path.GetFileName(path)); });
        }
        public void FromWeb(string path, string target, Action<string, string> print) { Through(path, target, false, print); }
    }
}
