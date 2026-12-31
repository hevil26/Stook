// Stook: the everyday tools. Lock, unlock, repair, flatten, compress, and pages to pictures.
// Compress and Repair keep their result in memory, so it can be looked at before anything is saved.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Stook
{
    // qpdf's object functions: used to swap the pictures inside a PDF for smaller ones.
    static class QObj
    {
        const string L = "qpdf30"; const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(L, CallingConvention = C)] public static extern IntPtr qpdf_init();
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_cleanup(ref IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_silence_errors(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_set_suppress_warnings(IntPtr q, int on);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_read(IntPtr q, byte[] file, byte[] password);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_init_write(IntPtr q, byte[] file);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_write(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr qpdf_get_error(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_get_error_code(IntPtr q, IntPtr e);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_page_content_data(IntPtr q, uint page, out IntPtr data, out UIntPtr len);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_push_inherited_attributes_to_page(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_get_num_pages(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_get_root(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_get_page_n(IntPtr q, UIntPtr n);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_get_key(IntPtr q, uint o, byte[] key);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_object_id(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_type_code(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr qpdf_oh_get_name(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_int_value_as_int(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_bool_value(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern double qpdf_oh_get_numeric_value(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_array_n_items(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_get_array_item(IntPtr q, uint o, int n);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_oh_begin_dict_key_iter(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_dict_more_keys(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr qpdf_oh_dict_next_key(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_get_dict(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_stream_data(IntPtr q, uint o, int level, out int filtered, out IntPtr data, out UIntPtr len);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_oh_free_buffer(ref IntPtr data);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_oh_replace_stream_data(IntPtr q, uint o, byte[] data, UIntPtr len, uint filter, uint parms);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_oh_replace_key(IntPtr q, uint o, byte[] key, uint item);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_oh_remove_key(IntPtr q, uint o, byte[] key);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_name(IntPtr q, byte[] name);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_integer(IntPtr q, long v);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_null(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr qpdf_oh_get_binary_string_value(IntPtr q, uint o, out UIntPtr len);
        public const int Int = 4, Text = 6, Name = 7, Array = 8, Dict = 9, Stream = 10;
        public static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
    }

    static class PdfiumMore
    {
        const string L = "pdfium";
        [StructLayout(LayoutKind.Sequential)] public struct Meta { public uint W, H; public float DpiX, DpiY; public uint Bits; public int Space, Mark; }
        [DllImport(L)] public static extern int FPDFPage_CountObjects(IntPtr page);
        [DllImport(L)] public static extern IntPtr FPDFPage_GetObject(IntPtr page, int i);
        [DllImport(L)] public static extern int FPDFPageObj_GetType(IntPtr o);
        [DllImport(L)] public static extern int FPDFImageObj_GetImageMetadata(IntPtr o, IntPtr page, out Meta m);
        [DllImport(L)] public static extern int FPDFPage_GetAnnotCount(IntPtr page);
        [DllImport(L)] public static extern IntPtr FPDFPage_GetAnnot(IntPtr page, int i);
        [DllImport(L)] public static extern int FPDFAnnot_GetSubtype(IntPtr a);
        [DllImport(L)] public static extern void FPDFPage_CloseAnnot(IntPtr a);
        [DllImport(L)] public static extern int FPDF_GetSignatureCount(IntPtr doc);
        [DllImport(L)] public static extern int FPDFDoc_GetAttachmentCount(IntPtr doc);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int WriteFn(IntPtr self, IntPtr data, uint size); // Windows sizes
        [StructLayout(LayoutKind.Sequential)] public struct Writer { public int Version; public IntPtr Write; }
        [DllImport(L)] public static extern int FPDF_SaveAsCopy(IntPtr doc, ref Writer w, uint flags);
    }

    public partial class Engine
    {
        // ---- password on, password off, flatten

        public void Lock(Doc d, string password, string target, bool mayOverwrite)
        {
            if (string.IsNullOrEmpty(password)) throw new UserError("Type a password first.");
            if (Encoding.UTF8.GetByteCount(password) > 127) throw new UserError("That password is too long. Use a shorter one.");
            CheckAll(d); var a = new List<string>();
            if (d.Password != null) a.Add("--password=" + d.Password);
            a.Add("--encrypt"); a.Add("--user-password=" + password); a.Add("--owner-password=" + password); a.Add("--bits=256"); a.Add("--"); a.Add(d.Path);
            Write(a, target, d.Pages, password, new[] { d }, mayOverwrite);
        }

        public void Unlock(Doc d, string target, bool mayOverwrite)
        {
            if (d.Password == null) throw new UserError(d.Name + " opens without a password, so there is nothing to unlock.");
            CheckAll(d);
            Write(new List<string> { "--password=" + d.Password, "--decrypt", d.Path }, target, d.Pages, null, new[] { d }, mayOverwrite);
        }

        // Says how many notes could not be made part of the page.
        public int Flatten(Doc d, string target, bool mayOverwrite)
        {
            CheckAll(d); string one = Temp(), two = Temp(), three = Temp(); Doc m = null; int left = 0; var word = d.Password == null ? new string[0] : new[] { "--password=" + d.Password };
            try
            {
                int bare = Undrawn(d); if (bare == 0) Run(new List<string>(word) { "--flatten-annotations=all", d.Path }, two);
                else
                {
                    // Some boxes and notes come without a drawing, and the program that opens the file makes one. PDFium does that when it shows a page, and qpdf can only flatten what is drawn.
                    var was = Form(d); m = Open(d.Path, d.Password); for (int i = 0; i < m.Pages; i++) Render(m.Id, i, 64); Copy(m, one); Close(m.Id); m = Open(one, d.Password);
                    Change(m, three, Settle); Run(new List<string>(word) { "--flatten-annotations=all", three }, two);
                    Doc flat = Open(two, d.Password); var lost = new List<Field>(); var said = new Dictionary<int, string>(); var now = Form(m);
                    try
                    {
                        for (int i = 0; i < now.Count; i++)
                        {
                            var f = now[i]; if (f.Kind != "text" && f.Kind != "choice" || f.Value == "" || bare == 1 && i < was.Count && was[i].Drawn) continue; string s;
                            if (!said.TryGetValue(f.Page, out s)) said[f.Page] = s = Bare(string.Concat(Words(flat.Id, f.Page).ConvertAll(delegate(object[] w) { return (string)w[0]; }).ToArray())); if (s.IndexOf(Bare(f.Value), StringComparison.Ordinal) < 0) lost.Add(f); // PDFium has no letters for Hindi here, and Stook has
                        }
                        left = Marks(flat)[1];
                    }
                    finally { Close(flat.Id); }
                    if (lost.Count > 0) { Wipe(three); Change(m, three, delegate(IntPtr q) { foreach (var f in lost) Draw(q, QEdit.qpdf_get_object_by_id(q, f.Id, f.Gen), f.Value, f.Many); Settle(q); }); Wipe(two); Run(new List<string>(word) { "--flatten-annotations=all", three }, two); }
                }
                Finish(delegate(string side) { File.Copy(two, side); }, target, d.Pages, d.Password, new[] { d.Path }, mayOverwrite); return left;
            }
            finally { if (m != null) Close(m.Id); Wipe(one); Wipe(two); Wipe(three); }
        }

        static string Bare(string s) { return new string(Array.FindAll(s.ToCharArray(), delegate(char c) { return !char.IsWhiteSpace(c); })); }
        // The drawings are made now. A box that still has none shows nothing, and an empty drawing lets it go with the others.
        static void Settle(IntPtr q)
        {
            uint form = Key(q, QObj.qpdf_get_root(q), "/AcroForm"); if (Type(q, form) == QObj.Dict) QObj.qpdf_oh_remove_key(q, form, QObj.Z("/NeedAppearances"));
            for (int i = 0, n = QObj.qpdf_get_num_pages(q); i < n; i++) foreach (uint w in Notes(q, QObj.qpdf_get_page_n(q, new UIntPtr((uint)i)))) if (NameOf(q, Key(q, w, "/Subtype")) == "/Widget" && !Drawn(q, w)) { uint ap = QEdit.qpdf_oh_new_dictionary(q); Set(q, ap, "/N", Face(q, w, new[] { 1.0, 1.0 }, "")); Set(q, w, "/AP", ap); }
        }
        static bool Drawn(IntPtr q, uint note) { int t = Type(q, Key(q, Key(q, note, "/AP"), "/N")); return t == QObj.Stream || t == QObj.Dict; }
        static List<uint> Notes(IntPtr q, uint page) { var r = new List<uint>(); uint l = Key(q, page, "/Annots"); if (Type(q, l) == QObj.Array) for (int i = 0, n = QObj.qpdf_oh_get_array_n_items(q, l); i < n; i++) { uint a = QObj.qpdf_oh_get_array_item(q, l, i); if (Type(q, a) == QObj.Dict) r.Add(a); } return r; }
        // Does this PDF leave drawing to the program that opens it? 2: all boxes of its form. 1: some box or note. 0: nothing.
        static int Undrawn(Doc d)
        {
            IntPtr q = Load(d);
            try
            {
                uint need = Key(q, Key(q, QObj.qpdf_get_root(q), "/AcroForm"), "/NeedAppearances"); if (Type(q, need) == 3 && QObj.qpdf_oh_get_bool_value(q, need) != 0) return 2;
                for (int i = 0, n = QObj.qpdf_get_num_pages(q); i < n; i++) foreach (uint a in Notes(q, QObj.qpdf_get_page_n(q, new UIntPtr((uint)i)))) { string s = NameOf(q, Key(q, a, "/Subtype")); if (s != "/Link" && s != "/Popup" && (Math.Max(0, IntOf(q, Key(q, a, "/F"))) & 2) == 0 && !Drawn(q, a)) return 1; }
                return 0;
            }
            finally { QObj.qpdf_cleanup(ref q); }
        }

        // Opens a file with qpdf. Older locks keep the password in Windows' letters instead of UTF-8, so an accent is tried both ways.
        static IntPtr Load(Doc d)
        {
            foreach (var word in d.Password == null ? new byte[][] { null } : new[] { QObj.Z(d.Password), Encoding.GetEncoding(1252).GetBytes(d.Password + "\0") })
            {
                IntPtr q = QObj.qpdf_init(); QObj.qpdf_silence_errors(q); QObj.qpdf_set_suppress_warnings(q, 1); if ((QObj.qpdf_read(q, QObj.Z(d.Path), word) & 2) == 0) return q; QObj.qpdf_cleanup(ref q);
            }
            throw new UserError(Faulty, "damaged");
        }
        static void Store(IntPtr q, string file, bool loose = false)
        {
            Sure(q, QObj.qpdf_init_write(q, QObj.Z(file)), NoFolder); if (loose) QEdit.qpdf_set_object_stream_mode(q, 0); Sure(q, QObj.qpdf_write(q), NoRoom);
        }
        static void Sure(IntPtr q, int code, string refused)
        {
            if ((code & 2) == 0) return; IntPtr e = QObj.qpdf_get_error(q); if (e != IntPtr.Zero && QObj.qpdf_get_error_code(q, e) == 2) throw new UserError(refused); throw new UserError(Faulty, "damaged"); // 2: Windows refused, so the PDF is not to blame
        }

        public bool Signed(Doc d) { lock (gate) return docs.ContainsKey(d.Id) && PdfiumMore.FPDF_GetSignatureCount(d.Handle) > 0; }
        public bool Attached(Doc d) { lock (gate) return docs.ContainsKey(d.Id) && PdfiumMore.FPDFDoc_GetAttachmentCount(d.Handle) > 0; }

        // How many form boxes and notes there are to flatten: [form boxes, notes]. Links don't count, they stay as they are.
        public int[] Marks(Doc d)
        {
            int boxes = 0, notes = 0;
            for (int i = 0; i < d.Pages; i++)
                lock (gate)
                {
                    if (!docs.ContainsKey(d.Id)) break;
                    IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, i); if (p == IntPtr.Zero) continue;
                    int n = PdfiumMore.FPDFPage_GetAnnotCount(p);
                    for (int k = 0; k < n; k++)
                    {
                        IntPtr a = PdfiumMore.FPDFPage_GetAnnot(p, k); if (a == IntPtr.Zero) continue;
                        int t = PdfiumMore.FPDFAnnot_GetSubtype(a); if (t == 20) boxes++; else if (t != 2 && t != 16) notes++; // 20 form box, 2 link, 16 popup
                        PdfiumMore.FPDFPage_CloseAnnot(a);
                    }
                    Pdfium.FPDF_ClosePage(p);
                }
            return new[] { boxes, notes };
        }

        static void CheckAll(Doc d) { var l = new int[d.Pages]; for (int i = 0; i < l.Length; i++) l[i] = i + 1; Check(d, l); }

        // ---- results that are shown before they are saved

        string Temp() { return System.IO.Path.Combine(work, "stook-" + Guid.NewGuid().ToString("N") + ".tmp"); }
        static void Wipe(string f) { try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        // Left behind only if the laptop went off in the middle of something.
        void Sweep()
        {
            try { foreach (string f in Directory.GetFiles(work, "stook-*")) Wipe(f); foreach (string f in Directory.GetFiles(work, "~$*")) Wipe(f); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        // Reads a finished file into memory. The file itself can go straight after.
        Doc Hold(string file, string password, string source) { var m = Open(file, password); m.Path = source; m.Made = true; return m; }

        // Saves a held result under its real name.
        public void Keep(Doc made, string target, bool mayOverwrite)
        {
            if (!made.Made) throw new UserError("There is nothing to save yet.");
            Finish(delegate(string side)
            {
                using (var f = new FileStream(side, FileMode.CreateNew, FileAccess.Write))
                {
                    var buf = new byte[1 << 20]; long at = 0;
                    while (at < made.Bytes) { int n = (int)Math.Min(buf.Length, made.Bytes - at); lock (gate) { if (!docs.ContainsKey(made.Id)) throw new UserError("That result is gone. Make it again.", "closed"); Marshal.Copy(new IntPtr(made.Data.ToInt64() + at), buf, 0, n); } f.Write(buf, 0, n); at += n; }
                }
            }, target, made.Pages, made.Password, new[] { made.Path }, mayOverwrite);
        }

        // ---- repair

        // Rebuilds a PDF from what can still be read. faults is true when something was wrong with it.
        public Doc Repair(string path, string password, out bool faults)
        {
            path = System.IO.Path.GetFullPath(path); var info = new FileInfo(path); string name = info.Name; faults = false;
            if (!info.Exists) throw new UserError("This file isn’t there any more: " + name, "missing");
            if (info.Length == 0) throw new UserError(name + " is empty, so there is nothing to repair.");
            password = string.IsNullOrEmpty(password) ? null : password; string side = Temp();
            try
            {
                var a = new List<string>(); if (password != null) a.Add("--password=" + password); a.Add(path); a.Add(side);
                string log; int code = Qpdf.Run(a, out log);
                if ((code == 0 || code == 3) && File.Exists(side))
                {
                    faults = code == 3;
                    try { return Hold(side, password, path); } catch (UserError) { faults = true; }
                }
                if (log.IndexOf("invalid password", StringComparison.OrdinalIgnoreCase) >= 0) throw new UserError(password == null ? name + " needs its password." : "That password didn’t open it.", password == null ? "password" : "wrong");
                // The second way: PDFium may still open what qpdf could not.
                Wipe(side); Doc d = null;
                try { d = Open(path, password); Copy(d, side); faults = true; return Hold(side, password, path); }
                catch (UserError e) { if (e.Code == "password" || e.Code == "wrong") throw; throw new UserError("Stook couldn’t rebuild " + name + ". Too much of it is missing, or it isn’t a PDF."); }
                finally { if (d != null) Close(d.Id); }
            }
            finally { Wipe(side); }
        }
        void Copy(Doc d, string file)
        {
            using (var f = new FileStream(file, FileMode.Create, FileAccess.Write))
            {
                PdfiumMore.WriteFn fn = delegate(IntPtr self, IntPtr data, uint n) { try { var b = new byte[n]; Marshal.Copy(data, b, 0, b.Length); f.Write(b, 0, b.Length); return 1; } catch (Exception) { return 0; } };
                var w = new PdfiumMore.Writer { Version = 1, Write = Marshal.GetFunctionPointerForDelegate(fn) }; int ok;
                lock (gate) ok = PdfiumMore.FPDF_SaveAsCopy(d.Handle, ref w, 0);
                GC.KeepAlive(fn); if (ok == 0) throw new UserError("It couldn’t be rebuilt.");
            }
        }

        // ---- compress

        class Level { public int Dpi, Quality; }
        static Level LevelOf(string l) { return l == "light" ? new Level { Dpi = 220, Quality = 85 } : l == "strong" ? new Level { Dpi = 100, Quality = 55 } : new Level { Dpi = 150, Quality = 75 }; }

        // Makes a smaller copy and holds it. Text and drawings are never touched, only the pictures inside.
        public Doc Compress(Doc d, string level, out int changed)
        {
            CheckAll(d); string one = Temp(), two = Temp();
            try
            {
                changed = Shrink(d, LevelOf(level), one);
                var a = new List<string>(); if (d.Password != null) a.Add("--password=" + d.Password);
                a.Add("--object-streams=generate"); a.Add("--recompress-flate"); a.Add("--compression-level=9"); a.Add("--remove-unreferenced-resources=yes"); a.Add(one); Run(a, two);
                var m = Hold(two, d.Password, d.Path);
                if (m.Pages != d.Pages) { Close(m.Id); throw new UserError("The smaller copy didn’t come out right, so Stook threw it away. The original is untouched."); }
                return m;
            }
            catch (IOException) { throw new UserError("There isn’t enough free space to work on this file."); }
            finally { Wipe(one); Wipe(two); }
        }

        // How finely each picture is shown on a page: "width x height" to dots per inch.
        Dictionary<string, float> Shown(Doc d, int page)
        {
            var r = new Dictionary<string, float>();
            lock (gate)
            {
                if (!docs.ContainsKey(d.Id)) throw new UserError("That PDF is no longer open.", "closed");
                IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, page); if (p == IntPtr.Zero) return r;
                int n = PdfiumMore.FPDFPage_CountObjects(p); var one = new PdfiumLayout.Matrix { A = 1, D = 1 };
                for (int i = 0; i < n; i++) Measure(p, PdfiumMore.FPDFPage_GetObject(p, i), one, r, 0);
                Pdfium.FPDF_ClosePage(p);
            }
            return r;
        }
        static void Measure(IntPtr page, IntPtr o, PdfiumLayout.Matrix outer, Dictionary<string, float> r, int depth)
        {
            int type = o == IntPtr.Zero ? 0 : PdfiumMore.FPDFPageObj_GetType(o); PdfiumLayout.Matrix own; PdfiumMore.Meta p; if (type != 3 && type != 5 || depth > 6 || PdfiumLayout.FPDFPageObj_GetMatrix(o, out own) == 0) return; var m = Times(own, outer);
            if (type == 5) { for (int i = 0, n = PdfiumLayout.FPDFFormObj_CountObjects(o); i < n; i++) Measure(page, PdfiumLayout.FPDFFormObj_GetObject(o, (uint)i), m, r, depth + 1); return; }
            if (PdfiumMore.FPDFImageObj_GetImageMetadata(o, page, out p) == 0) return; double wide = Math.Sqrt(m.A * m.A + m.B * m.B), high = Math.Sqrt(m.C * m.C + m.D * m.D);
            float dpi = (float)(72 * Math.Min(p.W / wide, p.H / high)), was; string k = p.W + "x" + p.H; if (dpi > 0 && (!r.TryGetValue(k, out was) || dpi < was)) r[k] = dpi;
        }

        class Pic { public uint Stream, Dict; public int W, H; public float Dpi; }

        int Shrink(Doc d, Level lv, string file)
        {
            IntPtr q = Load(d); int changed = 0;
            try
            {
                QObj.qpdf_push_inherited_attributes_to_page(q);
                var pics = new Dictionary<int, Pic>(); int pages = QObj.qpdf_get_num_pages(q);
                for (int i = 0; i < pages && i < d.Pages; i++)
                {
                    var seen = new HashSet<int>(); var shown = Shown(d, i);
                    Collect(q, QObj.qpdf_oh_get_key(q, QObj.qpdf_get_page_n(q, new UIntPtr((uint)i)), QObj.Z("/Resources")), pics, seen, shown, 0);
                }
                foreach (var p in pics.Values) if (Swap(q, p, lv)) changed++;
                Store(q, file); return changed;
            }
            finally { QObj.qpdf_cleanup(ref q); }
        }

        static uint Key(IntPtr q, uint o, string k) { return QObj.qpdf_oh_get_key(q, o, QObj.Z(k)); }
        static int Type(IntPtr q, uint o) { return QObj.qpdf_oh_get_type_code(q, o); }
        static string NameOf(IntPtr q, uint o) { return Type(q, o) == QObj.Name ? Bytewise(QObj.qpdf_oh_get_name(q, o)) : null; }
        static int IntOf(IntPtr q, uint o) { return Type(q, o) == QObj.Int ? QObj.qpdf_oh_get_int_value_as_int(q, o) : -1; }

        static void Collect(IntPtr q, uint res, Dictionary<int, Pic> pics, HashSet<int> seen, Dictionary<string, float> shown, int depth)
        {
            if (depth > 6 || Type(q, res) != QObj.Dict) return;
            uint xo = Key(q, res, "/XObject"); if (Type(q, xo) != QObj.Dict) return;
            foreach (string k in Keys(q, xo))
            {
                uint s = QObj.qpdf_oh_get_key(q, xo, Raw(k)); if (Type(q, s) != QObj.Stream) continue;
                int id = QObj.qpdf_oh_get_object_id(q, s); if (!seen.Add(id)) continue;
                uint dict = QObj.qpdf_oh_get_dict(q, s); string sub = NameOf(q, Key(q, dict, "/Subtype"));
                if (sub == "/Form") Collect(q, Key(q, dict, "/Resources"), pics, seen, shown, depth + 1);
                else if (sub == "/Image")
                {
                    int w = IntOf(q, Key(q, dict, "/Width")), h = IntOf(q, Key(q, dict, "/Height")); if (w < 1 || h < 1) continue;
                    float dpi; if (!shown.TryGetValue(w + "x" + h, out dpi)) dpi = float.MaxValue; // not seen on this page
                    Pic p; if (pics.TryGetValue(id, out p)) p.Dpi = Math.Min(p.Dpi, dpi); else pics[id] = new Pic { Stream = s, Dict = dict, W = w, H = h, Dpi = dpi };
                }
            }
        }
        static List<string> Keys(IntPtr q, uint dict) { var r = new List<string>(); if (Type(q, dict) != QObj.Dict) return r; QObj.qpdf_oh_begin_dict_key_iter(q, dict); while (QObj.qpdf_oh_dict_more_keys(q) != 0) r.Add(Bytewise(QObj.qpdf_oh_dict_next_key(q))); return r; }
        static string Bytewise(IntPtr p) { var s = new StringBuilder(); for (int i = 0; ; i++) { byte b = Marshal.ReadByte(p, i); if (b == 0) return s.ToString(); s.Append((char)b); } }
        static byte[] Raw(string s) { var b = new byte[s.Length + 1]; for (int i = 0; i < s.Length; i++) b[i] = (byte)s[i]; return b; }

        // Colours in a plain picture: 1 grey, 3 full colour, 0 when it is a kind Stook leaves alone.
        static int Colours(IntPtr q, uint cs)
        {
            string n = NameOf(q, cs); if (n == "/DeviceRGB") return 3; if (n == "/DeviceGray") return 1; if (n != null || Type(q, cs) != QObj.Array) return 0;
            string kind = NameOf(q, QObj.qpdf_oh_get_array_item(q, cs, 0)); if (kind == "/CalRGB") return 3; if (kind == "/CalGray") return 1;
            if (kind == "/ICCBased") { uint s = QObj.qpdf_oh_get_array_item(q, cs, 1); if (Type(q, s) != QObj.Stream) return 0; int c = IntOf(q, Key(q, QObj.qpdf_oh_get_dict(q, s), "/N")); return c == 1 || c == 3 ? c : 0; }
            return 0;
        }

        static bool Swap(IntPtr q, Pic p, Level lv)
        {
            uint di = p.Dict;
            if (p.W < 48 || p.H < 48 || (long)p.W * p.H > 200000000L) return false;
            uint im = Key(q, di, "/ImageMask"); if (Type(q, im) == 3 && QObj.qpdf_oh_get_bool_value(q, im) != 0) return false;
            if (Type(q, Key(q, di, "/Mask")) == QObj.Array) return false; // one colour is see-through: JPEG would spoil it
            uint sm = Key(q, di, "/SMask"); if (Type(q, sm) == QObj.Stream && Type(q, Key(q, QObj.qpdf_oh_get_dict(q, sm), "/Matte")) == QObj.Array) return false;
            uint de = Key(q, di, "/Decode"); if (Type(q, de) == QObj.Array) for (int i = 0, n = QObj.qpdf_oh_get_array_n_items(q, de); i < n; i++) if (QObj.qpdf_oh_get_numeric_value(q, QObj.qpdf_oh_get_array_item(q, de, i)) != i % 2) return false;
            uint fi = Key(q, di, "/Filter"); int ft = Type(q, fi); string last = ft == QObj.Name ? NameOf(q, fi) : ft == QObj.Array && QObj.qpdf_oh_get_array_n_items(q, fi) > 0 ? NameOf(q, QObj.qpdf_oh_get_array_item(q, fi, QObj.qpdf_oh_get_array_n_items(q, fi) - 1)) : "";
            if (last == "/JPXDecode" || last == "/JBIG2Decode" || last == "/CCITTFaxDecode") return false;
            uint dp = Key(q, di, "/DecodeParms"); for (int i = 0, n = Type(q, dp) == QObj.Array ? QObj.qpdf_oh_get_array_n_items(q, dp) : 1; i < n; i++) if (Keys(q, Type(q, dp) == QObj.Array ? QObj.qpdf_oh_get_array_item(q, dp, i) : dp).Contains("/ColorTransform")) return false; // Windows would read its colours the usual way
            bool jpeg = last == "/DCTDecode"; if (!jpeg && IntOf(q, Key(q, di, "/BitsPerComponent")) != 8) return false;
            uint cs = Key(q, di, "/ColorSpace"); int cols = Colours(q, cs); byte[] palette = null;
            if (cols == 0 && !jpeg && Type(q, cs) == QObj.Array && NameOf(q, QObj.qpdf_oh_get_array_item(q, cs, 0)) == "/Indexed")
            {
                int b = Colours(q, QObj.qpdf_oh_get_array_item(q, cs, 1)); if (b == 0) return false; palette = Palette(q, QObj.qpdf_oh_get_array_item(q, cs, 3), b); if (palette == null) return false;
            }
            else if (cols == 0) return false;
            int was = IntOf(q, Key(q, di, "/Length")); if (was > 0 && was < 6000) return false;

            int filtered; IntPtr buf = IntPtr.Zero; UIntPtr len; byte[] data;
            if ((QObj.qpdf_oh_get_stream_data(q, p.Stream, 1, out filtered, out buf, out len) & 2) != 0 || buf == IntPtr.Zero) return false;
            try { if (len.ToUInt64() > 1500000000UL) return false; data = new byte[(int)len]; Marshal.Copy(buf, data, 0, data.Length); } finally { QObj.qpdf_oh_free_buffer(ref buf); }
            if (!jpeg && filtered == 0) return false; // packed in a way qpdf leaves alone, so these are not dots
            if (jpeg) was = data.Length;

            byte[] made; int nw, nh;
            try
            {
                using (var src = jpeg ? FromJpeg(data, cols) : FromRaw(data, p.W, p.H, cols, palette))
                {
                    if (src == null) return false; data = null;
                    double k = p.Dpi < float.MaxValue && p.Dpi > lv.Dpi * 1.15 ? lv.Dpi / p.Dpi : 1; nw = Math.Max(1, (int)Math.Round(src.Width * k)); nh = Math.Max(1, (int)Math.Round(src.Height * k));
                    if (k < 1) using (var small = Scale(src, nw, nh)) made = Jpeg(small, lv.Quality); else made = Jpeg(src, lv.Quality);
                }
            }
            catch (ArgumentException) { return false; } catch (OutOfMemoryException) { return false; } catch (ExternalException) { return false; }
            if (was <= 0 || made.Length > was * 0.92) return false; // not worth touching

            QObj.qpdf_oh_replace_stream_data(q, p.Stream, made, new UIntPtr((uint)made.Length), QObj.qpdf_oh_new_name(q, QObj.Z("/DCTDecode")), QObj.qpdf_oh_new_null(q));
            di = QObj.qpdf_oh_get_dict(q, p.Stream);
            QObj.qpdf_oh_replace_key(q, di, QObj.Z("/Width"), QObj.qpdf_oh_new_integer(q, nw)); QObj.qpdf_oh_replace_key(q, di, QObj.Z("/Height"), QObj.qpdf_oh_new_integer(q, nh));
            QObj.qpdf_oh_replace_key(q, di, QObj.Z("/BitsPerComponent"), QObj.qpdf_oh_new_integer(q, 8)); QObj.qpdf_oh_remove_key(q, di, QObj.Z("/Decode"));
            if (cols != 3) QObj.qpdf_oh_replace_key(q, di, QObj.Z("/ColorSpace"), QObj.qpdf_oh_new_name(q, QObj.Z("/DeviceRGB")));
            return true;
        }

        static byte[] Palette(IntPtr q, uint o, int cols)
        {
            byte[] b = null; UIntPtr n;
            if (Type(q, o) == QObj.Text) { IntPtr s = QObj.qpdf_oh_get_binary_string_value(q, o, out n); b = new byte[(int)n]; Marshal.Copy(s, b, 0, b.Length); }
            else if (Type(q, o) == QObj.Stream) { int f; IntPtr s; if ((QObj.qpdf_oh_get_stream_data(q, o, 1, out f, out s, out n) & 2) != 0 || s == IntPtr.Zero || f == 0) return null; b = new byte[(int)n]; Marshal.Copy(s, b, 0, b.Length); QObj.qpdf_oh_free_buffer(ref s); }
            if (b == null) return null; var r = new byte[768]; // blue, green, red for each entry
            for (int i = 0; i < 256; i++) for (int c = 0; c < 3; c++) { int at = cols == 1 ? i : i * 3 + 2 - c; if (at < b.Length) r[i * 3 + c] = b[at]; }
            return r;
        }

        // How many colours a JPEG has: 1 or 3. 0 for print colours or a kind Windows can't be trusted with.
        internal static int JpegColours(byte[] b)
        {
            if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return 0;
            for (int i = 2; i + 9 < b.Length; )
            {
                if (b[i] != 0xFF) { i++; continue; } int m = b[i + 1]; if (m == 0xFF) { i++; continue; } if (m == 1 || m >= 0xD0 && m <= 0xD8) { i += 2; continue; }
                if (m == 0xC0 || m == 0xC1 || m == 0xC2) return b[i + 4] == 8 && (b[i + 9] == 1 || b[i + 9] == 3) ? b[i + 9] : 0;
                if (m >= 0xC3 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC || m == 0xD9 || m == 0xDA) return 0;
                i += 2 + (b[i + 2] << 8 | b[i + 3]);
            }
            return 0;
        }
        static Bitmap FromJpeg(byte[] b, int cols) { if (JpegColours(b) != cols) return null; using (var m = new MemoryStream(b)) using (var i = Image.FromStream(m, false, false)) return Flat(i); }
        static Bitmap Flat(Image i)
        {
            var o = new Bitmap(i.Width, i.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(o)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(i, new Rectangle(0, 0, i.Width, i.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel); }
            return o;
        }
        static Bitmap FromRaw(byte[] b, int w, int h, int cols, byte[] pal)
        {
            int row = pal != null ? w : w * cols; if (b.Length < (long)row * h) return null;
            var o = new Bitmap(w, h, PixelFormat.Format24bppRgb); var l = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                var line = new byte[w * 3];
                for (int y = 0; y < h; y++)
                {
                    int s = y * row;
                    if (pal != null) for (int x = 0; x < w; x++) { int e = b[s + x] * 3; line[x * 3] = pal[e]; line[x * 3 + 1] = pal[e + 1]; line[x * 3 + 2] = pal[e + 2]; }
                    else if (cols == 1) for (int x = 0; x < w; x++) line[x * 3] = line[x * 3 + 1] = line[x * 3 + 2] = b[s + x];
                    else for (int x = 0; x < w; x++) { line[x * 3] = b[s + x * 3 + 2]; line[x * 3 + 1] = b[s + x * 3 + 1]; line[x * 3 + 2] = b[s + x * 3]; }
                    Marshal.Copy(line, 0, new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), line.Length);
                }
            }
            finally { o.UnlockBits(l); }
            return o;
        }
        internal static Bitmap Scale(Image src, int w, int h)
        {
            var o = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(o)) using (var at = new ImageAttributes())
            {
                g.Clear(Color.White); at.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, at);
            }
            return o;
        }
        internal static byte[] Jpeg(Image i, int quality)
        {
            foreach (var c in ImageCodecInfo.GetImageEncoders())
                if (c.FormatID == ImageFormat.Jpeg.Guid)
                    using (var m = new MemoryStream()) using (var p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality); i.Save(m, c, p); return m.ToArray(); }
            throw new UserError("Windows’ picture part is missing.");
        }

        // ---- pages to pictures

        // Never lands on the PDF it came from, whatever the settings say: a picture can't stand in for a PDF.
        public void SavePicture(Doc d, int page, int dpi, bool jpg, string target)
        {
            Finish(delegate(string side) { File.WriteAllBytes(side, Picture(d, page, dpi, jpg)); }, target, new[] { d.Path }, false);
        }

        // One page as a PNG or JPG file, at so many dots per inch.
        public byte[] Picture(Doc d, int page, int dpi, bool jpg)
        {
            using (var b = Shot(d, page, dpi)) { if (jpg) return Jpeg(b, 90); using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); } }
        }
        internal Bitmap Shot(Doc d, int page, int dpi)
        {
            if (page < 1 || page > d.Pages) throw new UserError("There is no page " + page + " in " + d.Name + ".");
            double w = d.Sizes[page * 2 - 2] / 72.0 * dpi, h = d.Sizes[page * 2 - 1] / 72.0 * dpi, k = Math.Min(1, 12000 / Math.Max(w, h)); // a poster stays within what Windows can hold
            int pw = Math.Max(1, (int)Math.Round(w * k)), ph = Math.Max(1, (int)Math.Round(h * k));
            var b = new Bitmap(pw, ph, PixelFormat.Format24bppRgb);
            try
            {
                b.SetResolution((float)(dpi * k), (float)(dpi * k));
                var l = b.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
                try { lock (gate) { if (!docs.ContainsKey(d.Id)) throw new UserError("That PDF is no longer open.", "closed"); Draw(d, page - 1, pw, ph, l.Scan0, l.Stride, 2); } }
                finally { b.UnlockBits(l); }
                return b;
            }
            catch (Exception) { b.Dispose(); throw; }
        }
    }
}
