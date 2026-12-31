// Stook: photos and other pictures made into a PDF. JPG photos go in as they are, so nothing is lost.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace Stook
{
    public class Photo
    {
        public string Id, Path; public int W, H, Turn, Frames; public long Bytes; public DateTime When; internal byte[] Small; internal int SmallWidth; // W and H are as it is shown, after turning
        public string Name { get { return System.IO.Path.GetFileName(Path); } }
    }

    public partial class Engine
    {
        readonly Dictionary<string, Photo> photos = new Dictionary<string, Photo>(); int nextPhoto = 1;
        public static readonly string[] PhotoKinds = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff" };

        public Photo GetPhoto(string id) { lock (photos) { Photo p; if (id != null && photos.TryGetValue(id, out p)) return p; } throw new UserError("That picture is no longer open. Add it again.", "closed"); }
        public void ClosePhoto(string id) { lock (photos) if (id != null) photos.Remove(id); }

        static T WithPhoto<T>(string path, Func<Image, T> use)
        {
            string name = System.IO.Path.GetFileName(path);
            try { using (var m = new MemoryStream(File.ReadAllBytes(path))) using (var i = Image.FromStream(m, false, true)) return use(i); }
            catch (ArgumentException) { throw new UserError(name + " can’t be read. It is damaged, or it isn’t a picture."); }
            catch (OutOfMemoryException) { throw new UserError(name + " can’t be read. It is damaged, or too big."); }
            catch (ExternalException) { throw new UserError(name + " can’t be read. It is damaged, or it isn’t a picture."); }
            catch (FileNotFoundException) { throw new UserError("This picture isn’t there any more: " + name, "missing"); }
            catch (DirectoryNotFoundException) { throw new UserError("This picture isn’t there any more: " + name, "missing"); }
            catch (IOException) { throw new UserError("Windows won’t let Stook read " + name + ". Another program may be using it."); }
            catch (UnauthorizedAccessException) { throw new UserError("Windows won’t let Stook read " + name + "."); }
        }

        // Phones save photos sideways with a note saying which way is up. This reads the note.
        static int TurnOf(Image i)
        {
            foreach (int id in i.PropertyIdList) if (id == 0x112) { var v = i.GetPropertyItem(0x112).Value; if (v != null && v.Length > 0 && v[0] >= 1 && v[0] <= 8) return v[0]; }
            return 1;
        }

        public Photo AddPhoto(string path)
        {
            path = System.IO.Path.GetFullPath(path); var info = new FileInfo(path);
            if (info.Exists && info.Length > 400L * 1024 * 1024) throw new UserError(info.Name + " is too big for Stook. The limit for a picture is 400 MB.");
            var p = WithPhoto(path, delegate(Image i)
            {
                int t = TurnOf(i); bool side = t >= 5;
                return new Photo { Path = path, Turn = t, W = side ? i.Height : i.Width, H = side ? i.Width : i.Height, Frames = i.RawFormat.Guid == ImageFormat.Tiff.Guid ? i.GetFrameCount(FrameDimension.Page) : 1 };
            });
            p.Bytes = info.Length; p.When = info.LastWriteTimeUtc; lock (photos) { p.Id = "p" + nextPhoto++; photos[p.Id] = p; } return p;
        }

        static readonly RotateFlipType[] Turns = { RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone, RotateFlipType.Rotate180FlipX, RotateFlipType.Rotate90FlipX, RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone };

        // A small picture for the list.
        public byte[] Thumb(string id, int width)
        {
            var p = GetPhoto(id); width = Math.Max(16, Math.Min(width, 1200)); if (p.SmallWidth == width) return p.Small;
            p.Small = WithPhoto(p.Path, delegate(Image i)
            {
                double k = Math.Min(1, width / (double)Math.Max(i.Width, i.Height));
                using (var s = Scale(i, Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)))) { s.RotateFlip(Turns[p.Turn]); return Jpeg(s, 85); }
            });
            p.SmallWidth = width; return p.Small;
        }

        // One page for each picture. a4: fitted on an A4 page, turned to suit. Otherwise the page is the size of the picture.
        public void FromPhotos(List<Photo> list, bool a4, string target)
        {
            if (list.Count == 0) throw new UserError("Add a picture first."); int pages = 0; long total = 0;
            foreach (var p in list)
            {
                var now = new FileInfo(p.Path); if (!now.Exists) throw new UserError("This picture isn’t there any more: " + p.Name, "missing");
                if (now.Length != p.Bytes || now.LastWriteTimeUtc != p.When) throw new UserError(p.Name + " has changed since you added it. Take it out and add it again.", "changed"); pages += p.Frames; total += p.Bytes;
            }
            if (total > Limit) throw new UserError("Together these pictures are over 1.9 GB, which is more than Stook can put in one PDF.");
            Finish(delegate(string side) { using (var w = new PhotoPdf(side)) { foreach (var p in list) AddPages(w, p, a4); w.End(); } }, target, pages, null, list.ConvertAll(delegate(Photo p) { return p.Path; }).ToArray(), false);
        }

        static void AddPages(PhotoPdf w, Photo p, bool a4)
        {
            byte[] file; try { file = File.ReadAllBytes(p.Path); } catch (IOException) { throw new UserError("Windows won’t let Stook read " + p.Name + "."); }
            int cols = JpegColours(file);
            WithPhoto(p.Path, delegate(Image i)
            {
                for (int f = 0; f < p.Frames; f++)
                {
                    if (p.Frames > 1) i.SelectActiveFrame(FrameDimension.Page, f); int pw = i.Width, ph = i.Height, obj;
                    if (cols > 0) obj = w.Picture(file, pw, ph, cols == 1 ? "/DeviceGray" : "/DeviceRGB", "/DCTDecode");
                    else using (var b = Flat(i)) obj = w.Picture(Pack(b), pw, ph, "/DeviceRGB", "/FlateDecode");
                    double sw = p.Turn >= 5 ? ph : pw, sh = p.Turn >= 5 ? pw : ph, bw, bh, x, y, dw, dh;
                    if (a4)
                    {
                        bool tall = sh >= sw; bw = tall ? 595.28 : 841.89; bh = tall ? 841.89 : 595.28; const double edge = 28; // 1 cm
                        double k = Math.Min(.75, Math.Min((bw - 2 * edge) / sw, (bh - 2 * edge) / sh)); dw = sw * k; dh = sh * k; x = (bw - dw) / 2; y = (bh - dh) / 2;
                    }
                    else { double k = Math.Min(.75, 14000 / Math.Max(sw, sh)); bw = dw = Math.Max(3, sw * k); bh = dh = Math.Max(3, sh * k); x = y = 0; }
                    w.Page(obj, bw, bh, Place(p.Turn, x, y, dw, dh));
                }
                return 0;
            });
        }

        static double[] Place(int turn, double x, double y, double w, double h)
        {
            switch (turn)
            {
                case 2: return new[] { -w, 0, 0, h, x + w, y };
                case 3: return new[] { -w, 0, 0, -h, x + w, y + h };
                case 4: return new[] { w, 0, 0, -h, x, y + h };
                case 5: return new[] { 0, -h, -w, 0, x + w, y + h };
                case 6: return new[] { 0, -h, w, 0, x, y + h };
                case 7: return new[] { 0, h, w, 0, x, y };
                case 8: return new[] { 0, h, -w, 0, x + w, y };
                default: return new[] { w, 0, 0, h, x, y };
            }
        }

        // The dots of a picture, packed without loss.
        internal static byte[] Deflate(byte[] d)
        {
            using (var m = new MemoryStream())
            {
                m.WriteByte(0x78); m.WriteByte(0x9C); using (var z = new DeflateStream(m, CompressionLevel.Optimal, true)) z.Write(d, 0, d.Length); uint s1 = 1, s2 = 0;
                for (int i = 0; i < d.Length; ) { int e = Math.Min(d.Length, i + 3800); for (; i < e; i++) { s1 += d[i]; s2 += s1; } s1 %= 65521; s2 %= 65521; }
                uint sum = s2 << 16 | s1; m.WriteByte((byte)(sum >> 24)); m.WriteByte((byte)(sum >> 16)); m.WriteByte((byte)(sum >> 8)); m.WriteByte((byte)sum); return m.ToArray();
            }
        }
        static byte[] Pack(Bitmap b)
        {
            var l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                using (var m = new MemoryStream())
                {
                    m.WriteByte(0x78); m.WriteByte(0x9C); uint s1 = 1, s2 = 0; var line = new byte[b.Width * 3];
                    using (var z = new DeflateStream(m, CompressionLevel.Optimal, true))
                        for (int y = 0; y < b.Height; y++)
                        {
                            Marshal.Copy(new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), line, 0, line.Length);
                            for (int x = 0; x < line.Length; x += 3) { byte t = line[x]; line[x] = line[x + 2]; line[x + 2] = t; }
                            for (int i = 0; i < line.Length; ) { int e = Math.Min(line.Length, i + 3800); for (; i < e; i++) { s1 += line[i]; s2 += s1; } s1 %= 65521; s2 %= 65521; }
                            z.Write(line, 0, line.Length);
                        }
                    uint sum = s2 << 16 | s1; m.WriteByte((byte)(sum >> 24)); m.WriteByte((byte)(sum >> 16)); m.WriteByte((byte)(sum >> 8)); m.WriteByte((byte)sum);
                    return m.ToArray();
                }
            }
            finally { b.UnlockBits(l); }
        }
    }

    // Writes a plain PDF that holds one picture on each page.
    class PhotoPdf : IDisposable
    {
        readonly FileStream f; readonly List<long> at = new List<long> { 0, 0 }; readonly List<int> pages = new List<int>(); // objects 1 and 2 are written last
        public PhotoPdf(string file) { f = new FileStream(file, FileMode.CreateNew, FileAccess.Write); Put("%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n"); }
        void Put(string s) { var b = Encoding.GetEncoding(28591).GetBytes(s); f.Write(b, 0, b.Length); }
        int Open() { at.Add(f.Position); Put(at.Count + " 0 obj\n"); return at.Count; }
        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        public int Picture(byte[] data, int w, int h, string space, string filter)
        {
            int n = Open(); Put("<< /Type /XObject /Subtype /Image /Width " + w + " /Height " + h + " /ColorSpace " + space + " /BitsPerComponent 8 /Filter " + filter + " /Length " + data.Length + " >>\nstream\n");
            f.Write(data, 0, data.Length); Put("\nendstream\nendobj\n"); return n;
        }
        public int Stream(string dict, byte[] data) { int n = Open(); Put("<< " + dict + " /Length " + data.Length + " >>\nstream\n"); f.Write(data, 0, data.Length); Put("\nendstream\nendobj\n"); return n; }
        public void Page(int picture, double w, double h, double[] m) { Sheet(w, h, "/XObject << /P " + picture + " 0 R >>", "q " + string.Join(" ", Array.ConvertAll(m, N)) + " cm /P Do Q"); }
        public void Sheet(double w, double h, string resources, string content)
        {
            int s = Stream("/Filter /FlateDecode", Engine.Deflate(Encoding.ASCII.GetBytes(content))); pages.Add(Open()); Put("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(w) + " " + N(h) + "] /Resources << " + resources + " >> /Contents " + s + " 0 R >>\nendobj\n");
        }
        public void End()
        {
            at[0] = f.Position; Put("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            at[1] = f.Position; Put("2 0 obj\n<< /Type /Pages /Count " + pages.Count + " /Kids [" + string.Join(" ", pages.ConvertAll(delegate(int p) { return p + " 0 R"; }).ToArray()) + "] >>\nendobj\n");
            long x = f.Position; Put("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n"); foreach (long a in at) Put(a.ToString("0000000000") + " 00000 n \n");
            Put("trailer\n<< /Size " + (at.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + x + "\n%%EOF\n");
        }
        public void Dispose() { f.Dispose(); }
    }
}
