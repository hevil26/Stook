// The one-file setup: puts Stook in a folder, adds a desktop icon if wanted, and opens it. Nothing goes in Windows itself, and nothing is downloaded.
using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Stook setup")]
[assembly: AssemblyProduct("Stook")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace Stook
{
    static class Setup
    {
        [DllImport("user32")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Ask());
        }

        // A second drive if there is one, else the usual place for programs of one person. Neither needs an administrator.
        internal static string Usual()
        {
            string windows = Path.GetPathRoot(Environment.SystemDirectory);
            var d = DriveInfo.GetDrives().FirstOrDefault(x => x.DriveType == DriveType.Fixed && x.IsReady && x.Name != windows && x.AvailableFreeSpace > 1L << 30);
            return d != null ? Path.Combine(d.Name, "Stook") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Stook");
        }

        // Writes over an older Stook and keeps its Data folder. A folder with other things in it is left alone.
        internal static string Put(string folder)
        {
            string exe = Path.Combine(folder, "Stook.exe");
            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any() && !File.Exists(exe)) throw new InvalidOperationException("That folder already has other things in it. Choose another one.");
            Directory.CreateDirectory(folder);
            if (File.Exists(exe)) try { using (File.Open(exe, FileMode.Open, FileAccess.Write, FileShare.None)) { } } catch (IOException) { throw new InvalidOperationException("Stook is open. Quit it first: right-click its icon near the clock and choose Quit."); }
            using (var zip = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("stook.zip")))
                foreach (var e in zip.Entries.OrderByDescending(x => x.FullName == "Stook.exe")) // first, so that a setup that stops halfway can be run again
                {
                    string to = Path.Combine(folder, e.FullName.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true);
                }
            return exe;
        }

        internal static void Icon(string link, string exe)
        {
            File.WriteAllBytes(link, new byte[0]); // an empty one, then filled in this way because WScript.Shell loses Hindi and other letters
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic s = shell.NameSpace(Path.GetDirectoryName(link)).ParseName(Path.GetFileName(link)).GetLink;
            s.Path = exe; s.WorkingDirectory = Path.GetDirectoryName(exe); s.Save();
        }
    }

    class Ask : Form
    {
        public Ask()
        {
            Text = "Set up Stook"; Font = new Font("Segoe UI", 10); AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(500, 196);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; base.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            var say = new Label { Text = "&Where should Stook go?", Bounds = new Rectangle(20, 18, 460, 22) };
            var where = new TextBox { Text = Setup.Usual(), Bounds = new Rectangle(20, 44, 350, 26), AccessibleName = "Folder" };
            var pick = new Button { Text = "&Choose…", Bounds = new Rectangle(380, 42, 100, 30) };
            var icon = new CheckBox { Text = "&Put an icon on the desktop", Checked = true, Bounds = new Rectangle(20, 82, 460, 26) };
            var note = new Label { Text = "To remove Stook later, delete that folder and the icon.", ForeColor = SystemColors.GrayText, Bounds = new Rectangle(20, 112, 460, 22) };
            var go = new Button { Text = "&Set up", Bounds = new Rectangle(270, 148, 100, 32) };
            var no = new Button { Text = "Cancel", Bounds = new Rectangle(380, 148, 100, 32) };
            pick.Click += delegate
            {
                using (var d = new FolderBrowserDialog { Description = "Stook gets its own folder inside the one you choose." })
                    if (d.ShowDialog(this) == DialogResult.OK) where.Text = Path.GetFileName(d.SelectedPath) == "Stook" ? d.SelectedPath : Path.Combine(d.SelectedPath, "Stook");
            };
            no.Click += delegate { Close(); };
            go.Click += delegate
            {
                UseWaitCursor = true; go.Enabled = false; Update();
                try
                {
                    string f = where.Text.Trim().Trim('"'); if (!Path.IsPathRooted(f) || f.Length < 4) throw new InvalidOperationException("Type a whole folder, such as D:\\Stook.");
                    string exe = Setup.Put(f);
                    if (icon.Checked) Setup.Icon(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Stook.lnk"), exe);
                    System.Diagnostics.Process.Start(exe); Close();
                }
                catch (Exception x) { MessageBox.Show(this, x is UnauthorizedAccessException ? "Windows does not let you save there. Choose another folder." : x.Message, "Stook"); }
                UseWaitCursor = false; go.Enabled = true;
            };
            Controls.AddRange(new Control[] { say, where, pick, icon, note, go, no }); AcceptButton = go; CancelButton = no;
        }
    }
}
