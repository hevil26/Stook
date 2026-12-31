// Stook: the part that opens, draws, searches and saves PDFs.
// PDFium shows pages and reads their text. qpdf writes every new file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Stook
{
    public class UserError : Exception
    {
        public readonly string Code;
        public UserError(string message, string code = "error") : base(message) { Code = code; }
    }

    static class Pdfium
    {
        const string L = "pdfium";
        [DllImport(L)] public static extern void FPDF_InitLibrary();
        [DllImport(L)] public static extern IntPtr FPDF_LoadMemDocument64(IntPtr data, UIntPtr size, byte[] password);
        [DllImport(L)] public static extern uint FPDF_GetLastError();
        [DllImport(L)] public static extern void FPDF_CloseDocument(IntPtr doc);
        [DllImport(L)] public static extern int FPDF_GetPageCount(IntPtr doc);
        [DllImport(L)] public static extern int FPDF_GetSecurityHandlerRevision(IntPtr doc);
        [DllImport(L)] public static extern int FPDF_GetPageSizeByIndexF(IntPtr doc, int index, out SizeF size);
        [DllImport(L)] public static extern IntPtr FPDF_LoadPage(IntPtr doc, int index);
        [DllImport(L)] public static extern void FPDF_ClosePage(IntPtr page);
        [DllImport(L)] public static extern IntPtr FPDFBitmap_CreateEx(int w, int h, int format, IntPtr buffer, int stride);
        [DllImport(L)] public static extern int FPDFBitmap_FillRect(IntPtr bmp, int x, int y, int w, int h, uint color);
        [DllImport(L)] public static extern void FPDFBitmap_Destroy(IntPtr bmp);
        [DllImport(L)] public static extern void FPDF_RenderPageBitmap(IntPtr bmp, IntPtr page, int x, int y, int w, int h, int rotate, int flags);
        [DllImport(L)] public static extern IntPtr FPDFDOC_InitFormFillEnvironment(IntPtr doc, IntPtr info);
        [DllImport(L)] public static extern void FPDFDOC_ExitFormFillEnvironment(IntPtr form);
        [DllImport(L)] public static extern void FPDF_SetFormFieldHighlightAlpha(IntPtr form, byte alpha);
        [DllImport(L)] public static extern void FPDF_FFLDraw(IntPtr form, IntPtr bmp, IntPtr page, int x, int y, int w, int h, int rotate, int flags);
        [DllImport(L)] public static extern int FPDF_PageToDevice(IntPtr page, int x, int y, int w, int h, int rotate, double px, double py, out int dx, out int dy);
        [DllImport(L)] public static extern IntPtr FPDFText_LoadPage(IntPtr page);
        [DllImport(L)] public static extern void FPDFText_ClosePage(IntPtr text);
        [DllImport(L)] public static extern int FPDFText_CountChars(IntPtr text);
        [DllImport(L)] public static extern uint FPDFText_GetUnicode(IntPtr text, int index);
        [DllImport(L)] public static extern int FPDFText_GetLooseCharBox(IntPtr text, int index, out RectF rect);
        [DllImport(L)] public static extern IntPtr FPDFText_FindStart(IntPtr text, byte[] what, uint flags, int start);
        [DllImport(L)] public static extern int FPDFText_FindNext(IntPtr find);
        [DllImport(L)] public static extern int FPDFText_GetSchResultIndex(IntPtr find);
        [DllImport(L)] public static extern int FPDFText_GetSchCount(IntPtr find);
        [DllImport(L)] public static extern void FPDFText_FindClose(IntPtr find);
        [DllImport(L)] public static extern int FPDFText_CountRects(IntPtr text, int start, int count);
        [DllImport(L)] public static extern int FPDFText_GetRect(IntPtr text, int index, out double left, out double top, out double right, out double bottom);

        [StructLayout(LayoutKind.Sequential)] public struct SizeF { public float W, H; }
        [StructLayout(LayoutKind.Sequential)] public struct RectF { public float Left, Top, Right, Bottom; }
    }

    static class Qpdf
    {
        const string L = "qpdf30";
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int LogFn(IntPtr data, UIntPtr len, IntPtr user);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr qpdfjob_init();
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern void qpdfjob_cleanup(ref IntPtr job);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern void qpdfjob_set_logger(IntPtr job, IntPtr logger);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern int qpdfjob_initialize_from_argv(IntPtr job, IntPtr argv);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern int qpdfjob_run(IntPtr job);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr qpdflogger_create();
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern void qpdflogger_cleanup(ref IntPtr logger);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern void qpdflogger_set_error(IntPtr logger, int dest, LogFn fn, IntPtr user);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern void qpdflogger_set_warn(IntPtr logger, int dest, LogFn fn, IntPtr user);
        [DllImport(L, CallingConvention = CallingConvention.Cdecl)] static extern void qpdflogger_set_info(IntPtr logger, int dest, LogFn fn, IntPtr user);
        const int Custom = 4; // qpdf_log_dest_custom

        // Runs one qpdf job. Returns 0, or 3 when it worked but the source had small faults.
        public static int Run(List<string> args, out string log)
        {
            var text = new StringBuilder();
            LogFn fn = delegate(IntPtr data, UIntPtr len, IntPtr user)
            {
                var b = new byte[(int)len]; Marshal.Copy(data, b, 0, b.Length); text.Append(Encoding.UTF8.GetString(b)); return 0;
            };
            args = new List<string>(args); args.Insert(0, "qpdf");
            var strings = new IntPtr[args.Count];
            IntPtr argv = Marshal.AllocHGlobal(IntPtr.Size * (args.Count + 1));
            IntPtr job = qpdfjob_init(), logger = qpdflogger_create();
            try
            {
                for (int i = 0; i < args.Count; i++)
                {
                    var b = Encoding.UTF8.GetBytes(args[i]);
                    strings[i] = Marshal.AllocHGlobal(b.Length + 1);
                    Marshal.Copy(b, 0, strings[i], b.Length); Marshal.WriteByte(strings[i], b.Length, 0);
                    Marshal.WriteIntPtr(argv, i * IntPtr.Size, strings[i]);
                }
                Marshal.WriteIntPtr(argv, args.Count * IntPtr.Size, IntPtr.Zero);
                qpdflogger_set_error(logger, Custom, fn, IntPtr.Zero);
                qpdflogger_set_warn(logger, Custom, fn, IntPtr.Zero);
                qpdflogger_set_info(logger, Custom, fn, IntPtr.Zero);
                qpdfjob_set_logger(job, logger);
                int code = qpdfjob_initialize_from_argv(job, argv);
                if (code == 0) code = qpdfjob_run(job);
                log = text.ToString();
                return code;
            }
            finally
            {
                qpdfjob_cleanup(ref job); qpdflogger_cleanup(ref logger);
                foreach (var p in strings) if (p != IntPtr.Zero) Marshal.FreeHGlobal(p);
                Marshal.FreeHGlobal(argv);
                GC.KeepAlive(fn);
            }
        }
    }

    public class Doc
    {
        public string Id, Path, Password;
        public int Pages;
        public bool Locked, Made; // Made: a result held in memory, not saved yet
        public long Bytes; public DateTime When;
        internal IntPtr Handle, Data, Form, FormInfo;
        internal float[] Sizes; // width, height, width, height ...
        public string Name { get { return System.IO.Path.GetFileName(Path); } }
    }

    public partial class Engine
    {
        readonly object gate = new object();
        readonly Dictionary<string, Doc> docs = new Dictionary<string, Doc>();
        int next = 1;
        static bool started;
        readonly string work; // working copies go here, never in Windows' own temp folder
        public const long Limit = 1900L * 1024 * 1024;

        public Engine(string workFolder)
        {
            work = workFolder; Sweep();
            lock (gate) if (!started) { Pdfium.FPDF_InitLibrary(); started = true; }
        }
        public void CloseAll() { List<string> all; lock (gate) all = new List<string>(docs.Keys); foreach (string id in all) Close(id); lock (photos) photos.Clear(); }

        public Doc Get(string id)
        {
            lock (gate) { Doc d; if (id != null && docs.TryGetValue(id, out d)) return d; }
            throw new UserError("That PDF is no longer open. Open it again.", "closed");
        }

        // The whole file is read once and let go, so the original is never held or changed.
        public Doc Open(string path, string password)
        {
            path = System.IO.Path.GetFullPath(path);
            var info = new FileInfo(path);
            if (!info.Exists) throw new UserError("This file isn’t there any more: " + info.Name, "missing");
            if (info.Length == 0) throw new UserError(info.Name + " is empty.");
            if (info.Length > Limit) throw new UserError(info.Name + " is too big for Stook. The limit is 1.9 GB.");
            var d = new Doc { Path = path, Password = string.IsNullOrEmpty(password) ? null : password, Bytes = info.Length, When = info.LastWriteTimeUtc };
            d.Data = Marshal.AllocHGlobal(new IntPtr(info.Length));
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var buf = new byte[1 << 20]; long at = 0; int n;
                    while (at < info.Length && (n = f.Read(buf, 0, (int)Math.Min(buf.Length, info.Length - at))) > 0)
                    { Marshal.Copy(buf, 0, new IntPtr(d.Data.ToInt64() + at), n); at += n; }
                }
            }
            catch (IOException) { Marshal.FreeHGlobal(d.Data); throw new UserError("Windows won’t let Stook read " + info.Name + ". Another program may be using it."); }
            catch (UnauthorizedAccessException) { Marshal.FreeHGlobal(d.Data); throw new UserError("Windows won’t let Stook read " + info.Name + "."); }
            lock (gate)
            {
                d.Handle = Pdfium.FPDF_LoadMemDocument64(d.Data, new UIntPtr((ulong)info.Length), Bytes(d.Password));
                if (d.Handle == IntPtr.Zero)
                {
                    uint e = Pdfium.FPDF_GetLastError(); Marshal.FreeHGlobal(d.Data);
                    if (e == 4) throw new UserError(d.Password == null ? info.Name + " needs its password." : "That password didn’t open it.", d.Password == null ? "password" : "wrong");
                    if (e == 5) throw new UserError(info.Name + " uses a kind of lock Stook can’t open.");
                    throw new UserError(info.Name + " can’t be opened. It is damaged, or it isn’t a PDF.", "damaged");
                }
                d.Pages = Pdfium.FPDF_GetPageCount(d.Handle);
                d.Locked = Pdfium.FPDF_GetSecurityHandlerRevision(d.Handle) > 0;
                if (d.Pages < 1) { Pdfium.FPDF_CloseDocument(d.Handle); Marshal.FreeHGlobal(d.Data); throw new UserError(info.Name + " has no pages in it."); }
                d.Sizes = new float[d.Pages * 2];
                for (int i = 0; i < d.Pages; i++)
                {
                    Pdfium.SizeF s;
                    if (Pdfium.FPDF_GetPageSizeByIndexF(d.Handle, i, out s) == 0 || s.W < 1 || s.H < 1) { s.W = 595; s.H = 842; }
                    d.Sizes[i * 2] = s.W; d.Sizes[i * 2 + 1] = s.H;
                }
                d.FormInfo = Marshal.AllocHGlobal(1024);
                for (int i = 0; i < 1024; i++) Marshal.WriteByte(d.FormInfo, i, 0);
                Marshal.WriteInt32(d.FormInfo, 2);
                d.Form = Pdfium.FPDFDOC_InitFormFillEnvironment(d.Handle, d.FormInfo);
                if (d.Form != IntPtr.Zero) Pdfium.FPDF_SetFormFieldHighlightAlpha(d.Form, 0);
                d.Id = "d" + next++;
                docs[d.Id] = d;
            }
            return d;
        }

        public void Close(string id)
        {
            lock (gate)
            {
                Doc d; if (id == null || !docs.TryGetValue(id, out d)) return;
                docs.Remove(id);
                if (d.Form != IntPtr.Zero) Pdfium.FPDFDOC_ExitFormFillEnvironment(d.Form);
                Pdfium.FPDF_CloseDocument(d.Handle);
                Marshal.FreeHGlobal(d.FormInfo); Marshal.FreeHGlobal(d.Data);
            }
        }

        static byte[] Bytes(string s) { return s == null ? null : Encoding.UTF8.GetBytes(s + "\0"); }

        // Draws one page as a BMP picture, width pixels wide.
        const int Head = 56; // the picture must start on a multiple of 8, or PDFium stops
        public byte[] Render(string id, int page, int width)
        {
            var d = Get(id);
            if (page < 0 || page >= d.Pages) throw new UserError("There is no such page.");
            width = Math.Max(16, Math.Min(width, 4000));
            int height = (int)Math.Round(width * (double)d.Sizes[page * 2 + 1] / d.Sizes[page * 2]);
            if (height > 8000) { width = Math.Max(1, (int)(width * 8000.0 / height)); height = 8000; }
            height = Math.Max(1, height);
            int stride = width * 4, size = stride * height;
            var bmp = new byte[Head + size];
            bmp[0] = (byte)'B'; bmp[1] = (byte)'M'; Put(bmp, 2, bmp.Length); Put(bmp, 10, Head); Put(bmp, 14, 40);
            Put(bmp, 18, width); Put(bmp, 22, -height); bmp[26] = 1; bmp[28] = 32; Put(bmp, 34, size);
            var pin = GCHandle.Alloc(bmp, GCHandleType.Pinned);
            try
            {
                lock (gate)
                {
                    if (!docs.ContainsKey(id)) throw new UserError("That PDF is no longer open.", "closed");
                    Draw(d, page, width, height, new IntPtr(pin.AddrOfPinnedObject().ToInt64() + Head), stride, 3);
                }
            }
            finally { pin.Free(); }
            return bmp;
        }
        // Draws into memory that is already there. kind: 2 is three bytes a dot, 3 is four. Call it inside lock (gate).
        void Draw(Doc d, int page, int width, int height, IntPtr at, int stride, int kind)
        {
            IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, page), b = Pdfium.FPDFBitmap_CreateEx(width, height, kind, at, stride);
            Pdfium.FPDFBitmap_FillRect(b, 0, 0, width, height, 0xFFFFFFFF);
            if (p != IntPtr.Zero)
            {
                Pdfium.FPDF_RenderPageBitmap(b, p, 0, 0, width, height, 0, 1);
                if (d.Form != IntPtr.Zero) Pdfium.FPDF_FFLDraw(d.Form, b, p, 0, 0, width, height, 0, 1);
                Pdfium.FPDF_ClosePage(p);
            }
            Pdfium.FPDFBitmap_Destroy(b);
        }
        static void Put(byte[] b, int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24); }

        const int Grid = 20000; // positions are sent as parts of the page, 0 to 1
        static double[] Box(IntPtr page, double l, double t, double r, double b)
        {
            int x1, y1, x2, y2;
            Pdfium.FPDF_PageToDevice(page, 0, 0, Grid, Grid, 0, l, t, out x1, out y1);
            Pdfium.FPDF_PageToDevice(page, 0, 0, Grid, Grid, 0, r, b, out x2, out y2);
            return new[] { Math.Min(x1, x2) / (double)Grid, Math.Min(y1, y2) / (double)Grid, Math.Abs(x2 - x1) / (double)Grid, Math.Abs(y2 - y1) / (double)Grid };
        }

        // Every word on a page with its place: [text, x, y, width, height, 1 when it ends a line].
        public List<object[]> Words(string id, int page)
        {
            var d = Get(id); var list = new List<object[]>();
            if (page < 0 || page >= d.Pages) return list;
            lock (gate)
            {
                if (!docs.ContainsKey(id)) return list;
                IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, page); if (p == IntPtr.Zero) return list;
                IntPtr t = Pdfium.FPDFText_LoadPage(p);
                try
                {
                    if (t == IntPtr.Zero) return list;
                    int n = Pdfium.FPDFText_CountChars(t);
                    var word = new StringBuilder(); double l = 0, r = 0, top = 0, bot = 0; bool any = false;
                    Action<bool> end = delegate(bool line)
                    {
                        if (word.Length > 0 && any)
                        {
                            var b = Box(p, l, top, r, bot);
                            list.Add(new object[] { word.ToString(), Math.Round(b[0], 5), Math.Round(b[1], 5), Math.Round(b[2], 5), Math.Round(b[3], 5), line ? 1 : 0 });
                        }
                        else if (line && list.Count > 0) list[list.Count - 1][5] = 1;
                        word.Length = 0; any = false;
                    };
                    for (int i = 0; i < n; i++)
                    {
                        uint c = Pdfium.FPDFText_GetUnicode(t, i);
                        if (c == '\n') { end(true); continue; }
                        if (c == '\r' || c == 0) continue;
                        if (c == ' ' || c == '\t' || c == 0xA0) { if (word.Length > 0) { word.Append(' '); end(false); } continue; }
                        if (c == 2 || c == 0xFFFE) c = '-';
                        Pdfium.RectF q; bool has = Pdfium.FPDFText_GetLooseCharBox(t, i, out q) != 0 && (q.Right != q.Left || q.Top != q.Bottom);
                        if (has)
                        {
                            double ql = Math.Min(q.Left, q.Right), qr = Math.Max(q.Left, q.Right), qb = Math.Min(q.Top, q.Bottom), qt = Math.Max(q.Top, q.Bottom);
                            if (!any) { l = ql; r = qr; top = qt; bot = qb; any = true; }
                            else { l = Math.Min(l, ql); r = Math.Max(r, qr); top = Math.Max(top, qt); bot = Math.Min(bot, qb); }
                        }
                        if (c > 0xFFFF && c <= 0x10FFFF) word.Append(char.ConvertFromUtf32((int)c)); else word.Append((char)c);
                    }
                    end(true);
                }
                finally { if (t != IntPtr.Zero) Pdfium.FPDFText_ClosePage(t); Pdfium.FPDF_ClosePage(p); }
            }
            return list;
        }

        // Finds text on one page. Each hit is a list of boxes, because a hit can run over two lines.
        public List<List<double[]>> Find(string id, int page, string what)
        {
            var d = Get(id); var hits = new List<List<double[]>>();
            lock (gate)
            {
                if (!docs.ContainsKey(id)) return hits;
                IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, page); if (p == IntPtr.Zero) return hits;
                IntPtr t = Pdfium.FPDFText_LoadPage(p);
                try
                {
                    if (t == IntPtr.Zero) return hits;
                    IntPtr f = Pdfium.FPDFText_FindStart(t, Encoding.Unicode.GetBytes(what + "\0"), 0, 0);
                    if (f == IntPtr.Zero) return hits;
                    while (Pdfium.FPDFText_FindNext(f) != 0 && hits.Count < 2000)
                    {
                        int n = Pdfium.FPDFText_CountRects(t, Pdfium.FPDFText_GetSchResultIndex(f), Pdfium.FPDFText_GetSchCount(f));
                        var boxes = new List<double[]>();
                        for (int i = 0; i < n; i++)
                        {
                            double l, tp, r, b;
                            if (Pdfium.FPDFText_GetRect(t, i, out l, out tp, out r, out b) != 0) boxes.Add(Box(p, l, tp, r, b));
                        }
                        hits.Add(boxes);
                    }
                    Pdfium.FPDFText_FindClose(f);
                }
                finally { if (t != IntPtr.Zero) Pdfium.FPDFText_ClosePage(t); Pdfium.FPDF_ClosePage(p); }
            }
            return hits;
        }

        // ---- making new files

        public class Part { public Doc Doc; public int[] Pages; }

        static string Range(int[] pages)
        {
            var s = new StringBuilder();
            for (int i = 0; i < pages.Length; )
            {
                int j = i; while (j + 1 < pages.Length && pages[j + 1] == pages[j] + 1) j++;
                if (s.Length > 0) s.Append(',');
                s.Append(pages[i]); if (j > i) s.Append('-').Append(pages[j]);
                i = j + 1;
            }
            return s.ToString();
        }

        // Same PDF, with pages taken out, moved or turned. Keeps bookmarks, title and any password.
        public void Rearrange(Doc d, int[] pages, int[] turns, string target, bool mayOverwrite)
        {
            Check(d, pages);
            string own = Temp(); bool layers; // pages that go must not leave anything behind in the rest of the file
            try { Rearrange(d, Alone(d, pages, own, true, out layers) ? own : d.Path, pages, turns, target, mayOverwrite); } finally { Wipe(own); }
        }
        void Rearrange(Doc d, string from, int[] pages, int[] turns, string target, bool mayOverwrite)
        {
            var a = new List<string>();
            if (d.Password != null) a.Add("--password=" + d.Password);
            a.Add(from);
            bool same = pages.Length == d.Pages; for (int i = 0; same && i < pages.Length; i++) same = pages[i] == i + 1;
            if (!same) { a.Add("--pages"); a.Add("."); a.Add(Range(pages)); a.Add("--"); }
            if (turns != null)
                foreach (int deg in new[] { 90, 180, 270 })
                {
                    var at = new List<int>(); for (int i = 0; i < turns.Length; i++) if (((turns[i] % 360) + 360) % 360 == deg) at.Add(i + 1);
                    if (at.Count > 0) a.Add("--rotate=+" + deg + ":" + Range(at.ToArray()));
                }
            Write(a, target, pages.Length, d.Password, new[] { d }, mayOverwrite);
        }

        // A new PDF made of chosen pages from one or more PDFs, in order.
        public void Assemble(List<Part> parts, string target, bool mayOverwrite)
        {
            var a = new List<string> { "--empty", "--pages" }; int total = 0; var from = new List<Doc>(); var own = new List<string>(); bool layers = false, some;
            try
            {
                foreach (var p in parts)
                {
                    Check(p.Doc, p.Pages); string t = Temp(); own.Add(t);
                    a.Add(Alone(p.Doc, p.Pages, t, false, out some) ? t : p.Doc.Path); layers |= some; if (p.Doc.Password != null) a.Add("--password=" + p.Doc.Password);
                    a.Add(Range(p.Pages)); total += p.Pages.Length; from.Add(p.Doc);
                }
                a.Add("--"); a.Add("--remove-unreferenced-resources=yes");
                Finish(delegate(string side) { Build(a, side, layers); }, target, total, null, from.ConvertAll(delegate(Doc s) { return s.Path; }).ToArray(), mayOverwrite);
            }
            finally { own.ForEach(Wipe); }
        }

        public static void Check(Doc d, int[] pages)
        {
            if (pages == null || pages.Length == 0) throw new UserError("Keep at least one page.");
            foreach (int n in pages) if (n < 1 || n > d.Pages) throw new UserError("There is no page " + n + " in " + d.Name + ".");
            var now = new FileInfo(d.Path);
            if (!now.Exists) throw new UserError(d.Name + " has been moved or deleted since you opened it. Open it again.", "missing");
            if (now.Length != d.Bytes || now.LastWriteTimeUtc != d.When) throw new UserError(d.Name + " has changed since you opened it. Open it again first.", "changed");
            try { using (new FileStream(d.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { } }
            catch (IOException) { throw new UserError("Windows won’t let Stook read " + d.Name + ". Another program may be using it."); }
            catch (UnauthorizedAccessException) { throw new UserError("Windows won’t let Stook read " + d.Name + "."); }
        }

        public static bool SameFile(string a, string b) { return string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }

        void Write(List<string> args, string target, int expect, string password, Doc[] sources, bool mayOverwrite)
        {
            Finish(delegate(string side) { Run(args, side); }, target, expect, password, Array.ConvertAll(sources, delegate(Doc s) { return s.Path; }), mayOverwrite);
        }

        static void Run(List<string> args, string side)
        {
            var a = new List<string>(args); a.Add(side); string log; int code = Qpdf.Run(a, out log);
            if ((code != 0 && code != 3) || !File.Exists(side)) throw new UserError(Plain(log));
        }

        // Writes to a side file first, opens it to check it, and only then gives it its real name.
        void Finish(Action<string> make, string target, int expect, string password, string[] sources, bool mayOverwrite)
        {
            Finish(delegate(string side)
            {
                make(side); Doc check = null;
                try { check = Open(side, password); if (check.Pages != expect) throw new UserError("The new file didn’t come out right, so Stook threw it away. The original is untouched."); }
                finally { if (check != null) Close(check.Id); }
            }, target, sources, mayOverwrite);
        }
        void Finish(Action<string> make, string target, string[] sources, bool mayOverwrite)
        {
            target = System.IO.Path.GetFullPath(target);
            if (!mayOverwrite) foreach (string s in sources) if (SameFile(s, target)) throw new UserError("That is the original file. Choose another name, so the original stays as it is.", "original");
            string dir = System.IO.Path.GetDirectoryName(target);
            if (!Directory.Exists(dir)) throw new UserError("That folder isn’t there any more: " + dir);
            string side = System.IO.Path.Combine(dir, "~stook-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
            try
            {
                make(side);
                if (File.Exists(target)) Replace(side, target); else File.Move(side, target);
            }
            catch (PathTooLongException) { throw; }
            catch (IOException) { throw new UserError(NoRoom); }
            catch (UnauthorizedAccessException) { throw new UserError(File.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReadOnly) != 0 ? "That file is marked read-only, so it can’t be replaced. Choose another name." : NoFolder); }
            finally { try { if (File.Exists(side)) File.Delete(side); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        // The old file is kept under another name until the new one is in its place.
        static void Replace(string side, string target)
        {
            string old = side + ".old";
            try { File.Replace(side, target, old); }
            catch (IOException) { if (!File.Exists(target) && File.Exists(old)) File.Move(old, target); throw; }
            Wipe(old);
        }

        const string NoRoom = "Windows wouldn’t save it there. The file may be open in another program, or the disk may be full.", NoFolder = "Windows doesn’t allow saving in that folder. Choose another one.", Faulty = "This PDF has faults inside, so Stook couldn’t make the new file. The original is untouched. Try Repair first, then use the repaired copy.";
        static string Plain(string log)
        {
            string l = log.ToLowerInvariant();
            if (l.Contains("permission denied") || l.Contains("access is denied")) return NoFolder;
            if (l.Contains("no space")) return "The disk is full, so nothing was saved.";
            if (l.Contains("invalid password")) return "One of the files needs its password.";
            return Faulty;
        }
    }
}
