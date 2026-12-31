// Stook: reads scanned pages with the text reader that is part of Windows, and compares two PDFs. Neither needs the internet.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Stook
{
    public partial class Engine
    {
        volatile int scanDone, scanAll; public int[] Progress { get { return new[] { scanDone, scanAll }; } }

        static OcrEngine Reader()
        {
            foreach (string l in new[] { "en-US", "en-GB" }) { var e = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(l)); if (e != null) return e; }
            var any = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("en")); if (any != null) return OcrEngine.TryCreateFromLanguage(any);
            throw new UserError("Windows’ English text reader isn’t on this PC. In Windows’ settings, open Time and language, then Language, and add English.", "noreader");
        }

        // Puts words that can't be seen over the picture of each scanned page, so it can be searched and copied.
        public void Scan(Doc d, string target, bool over)
        {
            CheckAll(d); var todo = Enumerable.Range(0, d.Pages).Where(i => Pictured(d, i)).ToList(); if (todo.Count == 0) throw new UserError("The words in this PDF can already be selected, so there is nothing to read.", "hastext");
            var reader = Reader(); var found = new Dictionary<int, string>(); scanDone = 0; scanAll = todo.Count;
            try { foreach (int i in todo) { string s = Read(d, i, reader); if (s != "") found[i + 1] = s; scanDone++; } } finally { scanDone = scanAll = 0; }
            if (found.Count == 0) throw new UserError(todo.Count < d.Pages ? "Stook found no words on the pages that are still pictures." : "Stook found no words on these pages.", todo.Count < d.Pages ? "hastext" : "nowords"); var where = Corners(d, found.Keys);
            Alter(d, target, over, delegate(IntPtr q)
            {
                QObj.qpdf_push_inherited_attributes_to_page(q); uint font = QEdit.qpdf_oh_new_dictionary(q); Set(q, font, "/Type", Name8(q, "/Font")); Set(q, font, "/Subtype", Name8(q, "/Type1")); Set(q, font, "/BaseFont", Name8(q, "/Helvetica")); Set(q, font, "/Encoding", Name8(q, "/WinAnsiEncoding")); font = QEdit.qpdf_make_indirect_object(q, font);
                foreach (var f in found) { uint page = QObj.qpdf_get_page_n(q, new UIntPtr((uint)(f.Key - 1))); Set(q, Sub(q, Sub(q, page, "/Resources"), "/Font"), "/StkRead", font); Append(q, page, string.Join(" ", where[f.Key].Select(v => v.ToString("0.######", CultureInfo.InvariantCulture))) + " cm\n" + f.Value); }
            });
        }

        // Is this page a scan? A line stamped at its edge, by a fax or a signing service, doesn't make it readable.
        bool Pictured(Doc d, int page)
        {
            var w = Words(d.Id, page); if (w.Count < 3) return true; return w.All(x => (double)x[2] + (double)x[4] < .1 || (double)x[2] > .9) && Layout(d, page).OfType<Figure>().Any(f => f.W * f.H > .6 * d.Sizes[page * 2] * d.Sizes[page * 2 + 1]);
        }

        string Read(Doc d, int page, OcrEngine reader)
        {
            // 12 million dots is more than a sharp A4 page has. A photo saved as a giant page would fill the memory without this limit.
            double pw = d.Sizes[page * 2], ph = d.Sizes[page * 2 + 1]; int dpi = (int)Math.Max(18, Math.Min(Math.Min(300, 72 * Math.Sqrt(12e6 / (pw * ph))), (OcrEngine.MaxImageDimension - 10) * 72 / Math.Max(pw, ph))); var there = Words(d.Id, page); var o = new StringBuilder("BT\n3 Tr\n"); bool any = false; var latin = Encoding.GetEncoding(1252, new EncoderReplacementFallback(""), new DecoderReplacementFallback(""));
            using (var shot = Shot(d, page + 1, dpi)) using (var b = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(b)) g.DrawImage(shot, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); var l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var dots = new byte[l.Stride * b.Height]; Marshal.Copy(l.Scan0, dots, 0, dots.Length); b.UnlockBits(l);
                OcrResult r; using (var w = new DataWriter()) { w.WriteBytes(dots); using (var s = SoftwareBitmap.CreateCopyFromBuffer(w.DetachBuffer(), BitmapPixelFormat.Bgra8, b.Width, b.Height, BitmapAlphaMode.Ignore)) { var op = reader.RecognizeAsync(s); while (op.Status == AsyncStatus.Started) Thread.Sleep(5); if (op.Status != AsyncStatus.Completed) return ""; r = op.GetResults(); } } double k = pw / b.Width, turn = r.TextAngle.HasValue && Math.Abs(r.TextAngle.Value) < 20 ? r.TextAngle.Value * Math.PI / 180 : 0, cx = b.Width / 2.0, cy = b.Height / 2.0;
                using (var f = new Font("Arial", 100, GraphicsUnit.Pixel)) using (var m = Graphics.FromImage(shot))
                    foreach (var line in r.Lines) foreach (var word in line.Words)
                        {
                            var t = latin.GetBytes(word.Text); var q = word.BoundingRect; double mx = (q.X + q.Width / 2) / b.Width, my = (q.Y + q.Height / 2) / b.Height; if (t.Length == 0 || there.Any(e => mx > (double)e[1] - .005 && mx < (double)e[1] + (double)e[3] + .005 && my > (double)e[2] - .005 && my < (double)e[2] + (double)e[4] + .005)) continue; any = true; double size = Math.Max(2, q.Height * k * 1.05), wide = Math.Max(1, m.MeasureString(word.Text, f, 100000, StringFormat.GenericTypographic).Width * size / 100), x = q.X, y = q.Y + q.Height; // the reader straightens a crooked page first, so its places are turned back
                            if (turn != 0) { double dx = x - cx, dy = y - cy; x = cx + dx * Math.Cos(turn) - dy * Math.Sin(turn); y = cy + dx * Math.Sin(turn) + dy * Math.Cos(turn); }
                            o.Append("/StkRead " + F(size) + " Tf " + F(q.Width * k / wide * 100) + " Tz " + F(Math.Cos(turn)) + " " + F(Math.Sin(turn)) + " " + F(Math.Sin(turn)) + " " + F(-Math.Cos(turn)) + " " + F(x * k) + " " + F(y * k - size * .04) + " Tm <" + BitConverter.ToString(t).Replace("-", "") + "20> Tj\n");
                        }
            }
            return any ? o + "ET\n" : "";
        }

        // ---- compare

        public class Change_ { public string Kind, Old, New; public List<double[]> A = new List<double[]>(), B = new List<double[]>(); }
        class Said_ { public string T; public double[] At; }

        List<Said_> Spoken(Doc d) { var r = new List<Said_>(); for (int i = 0; i < d.Pages; i++) foreach (var w in Words(d.Id, i)) { string t = ((string)w[0]).Trim(); if (t != "") r.Add(new Said_ { T = t, At = new[] { i, (double)w[1], (double)w[2], (double)w[3], (double)w[4] } }); } return r; }

        public List<Change_> Compare(Doc a, Doc b)
        {
            var x = Spoken(a); var y = Spoken(b); if (x.Count == 0 || y.Count == 0) throw new UserError((x.Count == 0 ? a.Name : b.Name) + " has no words that can be compared. If it is a scan, use Read a scanned PDF first.", "notext");
            var keptA = new bool[x.Count]; var keptB = new bool[y.Count]; var ids = new Dictionary<string, int>(); Func<List<Said_>, int[]> number = l => l.Select(w => { int n; if (!ids.TryGetValue(w.T, out n)) ids[w.T] = n = ids.Count; return n; }).ToArray(); Match(number(x), number(y), keptA, keptB);
            var r = new List<Change_>(); int i = 0, j = 0; while (i < x.Count || j < y.Count)
            {
                if (i < x.Count && j < y.Count && keptA[i] && keptB[j]) { i++; j++; continue; } int i0 = i, j0 = j; while (i < x.Count && !keptA[i]) i++; while (j < y.Count && !keptB[j]) j++; if (i == i0 && j == j0) break;
                r.Add(new Change_ { Kind = i == i0 ? "added" : j == j0 ? "removed" : "changed", Old = string.Join(" ", x.GetRange(i0, i - i0).Select(w => w.T)), New = string.Join(" ", y.GetRange(j0, j - j0).Select(w => w.T)), A = x.GetRange(i0, i - i0).ConvertAll(w => w.At), B = y.GetRange(j0, j - j0).ConvertAll(w => w.At) });
            }
            return r;
        }

        // Finds what stayed the same. Words that occur once in both parts are fixed points; between them the longest shared run of words is found.
        static void Match(int[] a, int[] b, bool[] ka, bool[] kb)
        {
            var work = new Stack<int[]>(); work.Push(new[] { 0, a.Length, 0, b.Length });
            while (work.Count > 0)
            {
                var s = work.Pop(); int a0 = s[0], a1 = s[1], b0 = s[2], b1 = s[3]; while (a0 < a1 && b0 < b1 && a[a0] == b[b0]) { ka[a0++] = kb[b0++] = true; } while (a0 < a1 && b0 < b1 && a[a1 - 1] == b[b1 - 1]) { ka[--a1] = kb[--b1] = true; } if (a0 == a1 || b0 == b1) continue;
                if ((long)(a1 - a0) * (b1 - b0) <= 4000000) { Longest(a, b, a0, a1, b0, b1, ka, kb); continue; }
                var ca = new Dictionary<int, int>(); var cb = new Dictionary<int, int>(); for (int i = a0; i < a1; i++) ca[a[i]] = ca.ContainsKey(a[i]) ? -1 : i; for (int i = b0; i < b1; i++) cb[b[i]] = cb.ContainsKey(b[i]) ? -1 : i;
                var both = ca.Where(p => p.Value >= 0 && cb.ContainsKey(p.Key) && cb[p.Key] >= 0).Select(p => new[] { p.Value, cb[p.Key] }).OrderBy(p => p[0]).ToList(); var tail = new List<int>(); var prev = new int[both.Count]; // the longest list of fixed points that keeps its order
                for (int i = 0; i < both.Count; i++) { int lo = 0, hi = tail.Count; while (lo < hi) { int m = (lo + hi) / 2; if (both[tail[m]][1] < both[i][1]) lo = m + 1; else hi = m; } prev[i] = lo > 0 ? tail[lo - 1] : -1; if (lo == tail.Count) tail.Add(i); else tail[lo] = i; }
                if (tail.Count == 0) { int n = 1500; if (a1 - a0 > n || b1 - b0 > n) { int am = Math.Min(a1, a0 + n), bm = Math.Min(b1, b0 + n); Longest(a, b, a0, am, b0, bm, ka, kb); if (am < a1 && bm < b1) work.Push(new[] { am, a1, bm, b1 }); } continue; } // nothing to hold on to: go on piece by piece
                var points = new List<int[]>(); for (int i = tail[tail.Count - 1]; i >= 0; i = prev[i]) points.Add(both[i]); points.Reverse(); int pa = a0, pb = b0; foreach (var p in points) { ka[p[0]] = kb[p[1]] = true; work.Push(new[] { pa, p[0], pb, p[1] }); pa = p[0] + 1; pb = p[1] + 1; } work.Push(new[] { pa, a1, pb, b1 });
            }
        }
        static void Longest(int[] a, int[] b, int a0, int a1, int b0, int b1, bool[] ka, bool[] kb)
        {
            int n = a1 - a0, m = b1 - b0; var t = new int[n + 1, m + 1]; for (int i = n - 1; i >= 0; i--) for (int j = m - 1; j >= 0; j--) t[i, j] = a[a0 + i] == b[b0 + j] ? t[i + 1, j + 1] + 1 : Math.Max(t[i + 1, j], t[i, j + 1]);
            for (int i = 0, j = 0; i < n && j < m; ) if (a[a0 + i] == b[b0 + j] && t[i, j] == t[i + 1, j + 1] + 1) { ka[a0 + i] = kb[b0 + j] = true; i++; j++; } else if (t[i + 1, j] >= t[i, j + 1]) i++; else j++;
        }
    }
}
