// Stook: everything the screens can ask for. The screens live in the ui folder
// and talk to this file only. Nothing here opens a network connection.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Stook
{
    public interface IHost
    {
        string[] Pick(string kind, bool many);
        void WebToPdf(string page, string pdf);
        string PickSave(string folder, string name);
        string PickFolder(string folder, string title);
        void Reveal(string path);
        bool? IsDefault();        // is Stook what opens PDFs? null when it can't be told
        bool Listed();            // is Stook in Windows' list of PDF apps?
        void SetDefault(bool on); // adds or removes Stook from that list
    }

    public class Reply
    {
        public int Status = 200; public string Type = "application/json; charset=utf-8"; public byte[] Body;
    }

    public class Settings
    {
        readonly string file; readonly object gate = new object();
        Dictionary<string, object> v;
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public Settings(string dataFolder) { file = Path.Combine(dataFolder, "settings.json"); Load(); }

        static Dictionary<string, object> Fresh()
        {
            return new Dictionary<string, object> {
                { "theme", "blocks" }, { "saveMode", "ask" }, { "folder", "" }, { "lastFolder", "" }, { "protect", true }, { "tray", true }, { "naming", "words" },
                { "compression", "medium" }, { "textSize", 100 }, { "keys", new Dictionary<string, object>() }, { "recent", new ArrayList() } };
        }
        void Load()
        {
            v = Fresh();
            try
            {
                string from = File.Exists(file) ? file : file + ".new"; if (!File.Exists(from)) return; // the power went off between taking the old one away and putting the new one there
                var got = js.DeserializeObject(File.ReadAllText(from)) as Dictionary<string, object>;
                if (got != null) Merge(got);
                object r; if (got != null && got.TryGetValue("recent", out r) && r is IEnumerable && !(r is string)) v["recent"] = new ArrayList(((IEnumerable)r).OfType<string>().Where(Sound).Take(12).ToArray());
            }
            catch (Exception) { v = Fresh(); } // a broken settings file never stops Stook from opening
        }
        static bool Sound(string path) { try { return Path.GetFileName(path) != "" && Path.GetDirectoryName(path) != ""; } catch (Exception) { return false; } } // one bad name in the list must not keep Stook from starting
        static readonly string[] Themes = { "mix", "notes", "sun", "blocks", "toon", "glow", "clay", "console", "pins", "news", "chalk" };
        void Merge(Dictionary<string, object> n)
        {
            foreach (var k in n.Keys.ToArray())
            {
                object x = n[k]; string s = x as string; bool ok = false;
                switch (k)
                {
                    case "theme": ok = Themes.Contains(s); break;
                    case "saveMode": ok = s == "ask" || s == "folder"; break;
                    case "folder": case "lastFolder": ok = s != null; break;
                    case "protect": case "tray": ok = x is bool; break;
                    case "naming": ok = s == "words" || s == "date" || s == "number"; break;
                    case "compression": ok = s == "light" || s == "medium" || s == "strong"; break;
                    case "textSize": ok = x is int && (int)x >= 80 && (int)x <= 160; break;
                    case "keys": ok = x is Dictionary<string, object>; break;
                }
                if (ok) v[k] = x;
            }
        }
        public void Change(Dictionary<string, object> n) { lock (gate) { Merge(n); Save(); } }
        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string side = file + ".new"; File.WriteAllText(side, js.Serialize(v), new UTF8Encoding(false));
                if (File.Exists(file)) File.Delete(file);
                File.Move(side, file);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        public string Text(string k) { lock (gate) { return v[k] as string ?? ""; } }
        public bool Flag(string k) { lock (gate) { return v[k] is bool && (bool)v[k]; } }
        public void Recent(string path)
        {
            lock (gate)
            {
                var l = ((IEnumerable)v["recent"]).OfType<string>().Where(x => !string.Equals(x, path, StringComparison.OrdinalIgnoreCase)).ToList();
                l.Insert(0, path); v["recent"] = new ArrayList(l.Take(12).ToArray()); Save();
            }
        }
        public void ClearRecent() { lock (gate) { v["recent"] = new ArrayList(); Save(); } }
        public Dictionary<string, object> All()
        {
            lock (gate)
            {
                var o = new Dictionary<string, object>(v);
                o["recent"] = ((IEnumerable)v["recent"]).OfType<string>().Select(p => new { path = p, name = Path.GetFileName(p), folder = Path.GetDirectoryName(p) }).ToArray();
                return o;
            }
        }
    }

    public class Api
    {
        int saving; public bool Saving { get { return saving > 0; } }
        readonly Engine engine; readonly IHost host; readonly Settings settings; readonly string ui; string[] startFiles;
        readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public Api(Engine e, IHost h, Settings s, string uiFolder, string[] files) { engine = e; host = h; settings = s; ui = Path.GetFullPath(uiFolder); startFiles = files ?? new string[0]; }

        public Reply Handle(string method, string path, byte[] body)
        {
            try
            {
                int q = path.IndexOf('?'); if (q >= 0) path = path.Substring(0, q);
                path = Uri.UnescapeDataString(path);
                if (path.StartsWith("/page/"))
                {
                    var p = path.Substring(6).Split('/');
                    return new Reply { Type = "image/bmp", Body = engine.Render(p[0], int.Parse(p[1]), int.Parse(p[2])) };
                }
                if (path.StartsWith("/picture/"))
                {
                    var p = path.Substring(9).Split('/');
                    return new Reply { Type = "image/jpeg", Body = engine.Thumb(p[0], int.Parse(p[1])) };
                }
                if (path.StartsWith("/cutout/"))
                {
                    var p = path.Substring(8).Split('/');
                    return new Reply { Type = "image/png", Body = engine.Cutout(p[0], p[1] == "1") };
                }
                if (path.StartsWith("/api/"))
                {
                    if (method != "POST") return Fail(405, "", "");
                    var a = (body != null && body.Length > 0 ? js.DeserializeObject(Encoding.UTF8.GetString(body)) : null) as Dictionary<string, object> ?? new Dictionary<string, object>();
                    object o = Do(path.Substring(5), a);
                    return new Reply { Body = Encoding.UTF8.GetBytes(js.Serialize(o)) };
                }
                return FileReply(path);
            }
            catch (UserError e) { return Fail(400, e.Message, e.Code); }
            catch (PathTooLongException) { return Fail(400, "The folder and the file name together are too long for Windows. Use a shorter name, or a folder closer to the top of the drive.", "error"); }
            catch (Exception e) { return Fail(500, "Something went wrong inside Stook, and your files are untouched. Details: " + e.Message, "error"); }
        }
        Reply Fail(int status, string message, string code) { return new Reply { Status = status, Body = Encoding.UTF8.GetBytes(js.Serialize(new { error = message, code = code })) }; }

        Reply FileReply(string path)
        {
            if (path == "/") path = "/index.html";
            string f = Path.GetFullPath(Path.Combine(ui, path.TrimStart('/')));
            if (!f.StartsWith(ui + Path.DirectorySeparatorChar) || !File.Exists(f)) return new Reply { Status = 404, Type = "text/plain", Body = new byte[0] };
            string type = "application/octet-stream";
            switch (Path.GetExtension(f).ToLowerInvariant())
            {
                case ".html": type = "text/html; charset=utf-8"; break;
                case ".js": type = "text/javascript; charset=utf-8"; break;
                case ".css": type = "text/css; charset=utf-8"; break;
                case ".woff2": type = "font/woff2"; break;
                case ".svg": type = "image/svg+xml"; break;
            }
            return new Reply { Type = type, Body = File.ReadAllBytes(f) };
        }

        static string S(Dictionary<string, object> a, string k) { object o; return a.TryGetValue(k, out o) ? o as string : null; }
        static int N(Dictionary<string, object> a, string k, int d) { object o; return a.TryGetValue(k, out o) && o is int ? (int)o : d; }
        static int[] Ints(object o) { var e = o as IEnumerable; if (e == null || o is string) return null; return e.Cast<object>().Select(x => Convert.ToInt32(x)).ToArray(); }
        static double D(Dictionary<string, object> a, string k, double d) { object o; return a.TryGetValue(k, out o) && (o is int || o is decimal || o is double || o is long) ? Convert.ToDouble(o) : d; }
        static bool B(Dictionary<string, object> a, string k) { object o; return a.TryGetValue(k, out o) && o is bool && (bool)o; }
        static System.Drawing.Color Tint(string s) { int v; return s != null && s.Length == 7 && int.TryParse(s.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out v) ? System.Drawing.Color.FromArgb(v >> 16, v >> 8 & 255, v & 255) : System.Drawing.Color.Black; }
        static List<Item> Items(object o)
        {
            var r = new List<Item>(); foreach (var a in (o as IEnumerable ?? new object[0]).OfType<Dictionary<string, object>>())
            {
                var i = new Item { Page = N(a, "page", 1), Kind = S(a, "kind"), Text = S(a, "text") ?? "", Font = S(a, "font") ?? "Arial", Photo = S(a, "photo"), X = D(a, "x", 0), Y = D(a, "y", 0), W = D(a, "w", 0), H = D(a, "h", 0), Size = Math.Max(2, Math.Min(400, D(a, "size", 12))), Width = Math.Max(.1, Math.Min(60, D(a, "width", 1.5))), Bold = B(a, "bold"), Italic = B(a, "italic"), Fill = B(a, "fill"), Up = B(a, "up"), Clear = B(a, "clear"), Colour = Tint(S(a, "colour")) };
                var p = V(a, "points") as IEnumerable; if (p != null) i.Points = p.OfType<IEnumerable>().Select(l => l.Cast<object>().Select(x => Convert.ToDouble(x)).ToArray()).ToList(); r.Add(i);
            }
            return r;
        }
        static object V(Dictionary<string, object> a, string k) { object o; a.TryGetValue(k, out o); return o; }

        object Describe(Doc d) { return new { id = d.Id, name = d.Name, path = d.Path, pages = d.Pages, locked = d.Locked, word = d.Password != null, signed = engine.Signed(d), attached = engine.Attached(d), bytes = d.Bytes, sizes = d.Sizes.Select(x => Math.Round(x, 1)).ToArray() }; }

        object Do(string what, Dictionary<string, object> a)
        {
            switch (what)
            {
                case "start": { var f = startFiles; startFiles = new string[0]; engine.CloseAll(); return new { settings = settings.All(), files = f }; }
                case "settings": settings.Change(a); return settings.All();
                case "recent/clear": settings.ClearRecent(); return settings.All();
                case "pick": return new { paths = host.Pick(S(a, "kind") ?? "pdf", V(a, "many") is bool && (bool)V(a, "many")) ?? new string[0] };
                case "folder":
                    {
                        string f = host.PickFolder(settings.Text("folder"), "Where should Stook save finished files?");
                        if (!string.IsNullOrEmpty(f)) settings.Change(new Dictionary<string, object> { { "folder", f }, { "saveMode", "folder" } });
                        return settings.All();
                    }
                case "default": { object on = V(a, "on"); if (on is bool) host.SetDefault((bool)on); return new { isDefault = host.IsDefault(), listed = host.Listed() }; }
                case "open":
                    {
                        var d = engine.Open(S(a, "path"), S(a, "password")); settings.Recent(d.Path); return Describe(d);
                    }
                case "close": engine.Close(S(a, "id")); return new { };
                case "words": return new { words = engine.Words(S(a, "id"), N(a, "page", 0)) };
                case "find":
                    {
                        var d = engine.Get(S(a, "id")); string t = (S(a, "text") ?? "").Trim(); int p = N(a, "from", 0); var hits = new List<object>();
                        var until = DateTime.UtcNow.AddMilliseconds(250);
                        for (; t.Length > 0 && p < d.Pages; )
                        { foreach (var h in engine.Find(d.Id, p, t)) hits.Add(new { page = p, boxes = h }); p++; if (DateTime.UtcNow > until) break; }
                        return new { hits = hits, next = t.Length > 0 && p < d.Pages ? p : -1 };
                    }
                case "reveal": host.Reveal(S(a, "path")); return new { };
                case "source": { var f = new FileInfo(S(a, "path")); if (!f.Exists) throw new UserError("This file isn’t there any more: " + f.Name, "missing"); string app = Engine.OfficeFor(f.Name); return new { path = f.FullName, name = f.Name, bytes = f.Length, app = app, ready = app == null || Engine.HasOffice(app) }; }
                case "stamp":
                    {
                        var d = engine.Get(S(a, "id")); var ink = Tint(S(a, "colour")); var l = S(a, "kind") == "mark" ? engine.Mark(d, S(a, "text"), S(a, "photo"), D(a, "strength", 25), D(a, "size", 60), !(V(a, "slant") is bool) || (bool)V(a, "slant"), ink) : engine.Numbers(d, S(a, "style"), S(a, "text"), S(a, "place") ?? "bc", D(a, "size", 11), N(a, "first", 1), N(a, "start", 1), S(a, "font") ?? "Arial", ink);
                        return new { made = Describe(engine.Try(d, l)) };
                    }
                case "info": { var t = engine.About(engine.Get(S(a, "id"))); return new { title = t[0], author = t[1], subject = t[2], keywords = t[3] }; }
                case "form": return new { fields = engine.Form(engine.Get(S(a, "id"))).Select((f, i) => new { n = i, page = f.Page, x = f.At[0], y = f.At[1], w = f.At[2], h = f.At[3], kind = f.Kind, group = f.Group, mark = f.On, name = f.Name, value = f.Value, on = f.State, options = f.Options, many = f.Many, most = f.Most, locked = f.Locked }).ToArray() };
                case "certificate": { var c = engine.Certificate(S(a, "path"), S(a, "password")); return new { name = c[0], issuer = c[1], until = c[2], old = c[3] != "" }; }
                case "progress": return new { done = engine.Progress[0], total = engine.Progress[1] };
                case "compare": { var l = engine.Compare(engine.Get(S(a, "a")), engine.Get(S(a, "b"))); Func<List<double[]>, object> at = b => b.Select(v => new { page = (int)v[0], x = v[1], y = v[2], w = v[3], h = v[4] }).ToArray(); return new { same = l.Count == 0, changes = l.Select(c => new { kind = c.Kind, old = c.Old, @new = c.New, a = at(c.A), b = at(c.B) }).ToArray() }; }
                case "marks": { var m = engine.Marks(engine.Get(S(a, "id"))); return new { boxes = m[0], notes = m[1] }; }
                case "compress":
                    {
                        var d = engine.Get(S(a, "id")); int n; var m = engine.Compress(d, S(a, "level"), out n);
                        return new { made = Describe(m), was = d.Bytes, bytes = m.Bytes, pictures = n };
                    }
                case "repair":
                    {
                        string id = S(a, "id"), path = S(a, "path"), word = S(a, "password"); if (id != null) { var d = engine.Get(id); path = d.Path; word = d.Password; }
                        bool faults; var m = engine.Repair(path, word, out faults); return new { made = Describe(m), faults = faults };
                    }
                case "picture/add": { var p = engine.AddPhoto(S(a, "path")); return new { id = p.Id, name = p.Name, path = p.Path, w = p.W, h = p.H, bytes = p.Bytes, pages = p.Frames }; }
                case "picture/close": engine.ClosePhoto(S(a, "id")); return new { };
                case "run": Interlocked.Increment(ref saving); try { return Run(a); } finally { Interlocked.Decrement(ref saving); }
            }
            throw new UserError("Stook doesn’t know how to do that yet.");
        }

        // ---- names and places

        string Named(string source, string words)
        {
            string b = Path.GetFileNameWithoutExtension(source);
            switch (settings.Text("naming"))
            {
                case "date": return b + " " + DateTime.Now.ToString("yyyy-MM-dd") + ".pdf";
                case "number": { for (int i = 2; ; i++) { string n = b + " (" + i + ").pdf"; if (!File.Exists(Path.Combine(Home(source), n))) return n; } }
                default: return b + ", " + words + ".pdf";
            }
        }
        string Home(string source)
        {
            string f = settings.Text("saveMode") == "folder" ? settings.Text("folder") : settings.Text("lastFolder");
            if (f != "" && Directory.Exists(f)) return f;
            return Path.GetDirectoryName(source);
        }
        // A long name is cut so that the whole path fits: Windows takes 259 letters, and 247 for a folder.
        static string Fit(string folder, string name, string end, int most)
        {
            int room = Math.Max(1, most - folder.Length - end.Length - 1); if (name.Length <= room) return name + end; if (room > 1 && char.IsHighSurrogate(name[room - 1])) room--; return name.Substring(0, room).TrimEnd(' ', '.', ',') + end;
        }
        static string Free(string folder, string name)
        {
            string e = Path.GetExtension(name), b = Fit(folder, Path.GetFileNameWithoutExtension(name), "", 250 - e.Length), p = Path.Combine(folder, b + e);
            for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(folder, b + " (" + i + ")" + e);
            return p;
        }
        bool Straight() { return settings.Text("saveMode") == "folder" && Directory.Exists(settings.Text("folder")); }
        // Returns null when the person closes the save window.
        string Target(string source, string words, string fixedName)
        {
            string name = fixedName ?? Named(source, words);
            if (Straight()) return Free(settings.Text("folder"), name);
            string t = host.PickSave(Home(source), name);
            if (string.IsNullOrEmpty(t)) return null;
            settings.Change(new Dictionary<string, object> { { "lastFolder", Path.GetDirectoryName(t) } });
            return t;
        }

        object Run(Dictionary<string, object> a)
        {
            string op = S(a, "op"); bool over = !settings.Flag("protect");
            if (op == "merge")
            {
                var parts = new List<Engine.Part>();
                foreach (string id in ((IEnumerable)V(a, "ids")).Cast<string>()) { var x = engine.Get(id); parts.Add(new Engine.Part { Doc = x, Pages = Enumerable.Range(1, x.Pages).ToArray() }); }
                if (parts.Count < 2) throw new UserError("Add at least two files.");
                if (parts.Sum(x => x.Doc.Bytes) > Engine.Limit) throw new UserError("Together these files are over 1.9 GB, which is more than Stook can put in one PDF.");
                string t = Target(parts[0].Doc.Path, "", settings.Text("naming") == "date" ? "Merged " + DateTime.Now.ToString("yyyy-MM-dd") + ".pdf" : "Merged.pdf");
                if (t == null) return new { cancelled = true };
                engine.Assemble(parts, t, over); return Saved(t, 1, Unattached(parts.Select(x => x.Doc)));
            }
            if (op == "images")
            {
                var l = new List<Photo>(); foreach (string id in ((IEnumerable)V(a, "ids")).Cast<string>()) l.Add(engine.GetPhoto(id));
                if (l.Count == 0) throw new UserError("Add a picture first.");
                string b = l.Count == 1 ? Path.GetFileNameWithoutExtension(l[0].Path) : "Pictures";
                string t = Target(l[0].Path, "", b + (settings.Text("naming") == "date" ? " " + DateTime.Now.ToString("yyyy-MM-dd") : "") + ".pdf"); if (t == null) return new { cancelled = true };
                engine.FromPhotos(l, S(a, "page") != "fit", t); return Saved(t, 1);
            }
            if (op == "office" || op == "web")
            {
                string from = S(a, "path"), t = Target(from, "", Path.GetFileNameWithoutExtension(from) + ".pdf"); if (t == null) return new { cancelled = true };
                if (op == "office") engine.FromOffice(from, t); else engine.FromWeb(from, t, host.WebToPdf); return Saved(t, 1);
            }
            var d = engine.Get(S(a, "id")); var pages = Ints(V(a, "pages"));
            string end = op == "text" ? ".txt" : op == "word" ? ".docx" : op == "excel" ? ".xlsx" : op == "ppt" ? ".pptx" : null;
            if (end != null)
            {
                string t = Target(d.Path, "", Path.GetFileNameWithoutExtension(d.Path) + end), note = null; if (t == null) return new { cancelled = true };
                if (op == "text") engine.ToText(d, t, false); else if (op == "word") engine.ToWord(d, t, false); else if (op == "ppt") engine.ToSlides(d, t, false); else { int n = engine.ToSheets(d, t, false); note = n == 1 ? "1 table found." : n + " tables found, each on its own sheet."; }
                return Saved(t, 1, note);
            }
            if (op == "img") return ToPictures(d, pages, S(a, "kind") == "jpg", N(a, "dpi", 150) >= 300 ? 300 : 150);
            string word = op == "add" ? "edited" : op == "sign" ? "signed" : op == "crop" ? "cropped" : op == "info" ? "new details" : op == "form" ? "filled in" : op == "black" ? "blacked out" : op == "cert" ? "certified" : op == "scan" ? "searchable" : null;
            if (word != null)
            {
                if (op == "cert" && string.IsNullOrEmpty(S(a, "file"))) throw new UserError("Choose your certificate first.");
                string t = Target(d.Path, word, null); if (t == null) return new { cancelled = true };
                if (op == "scan") engine.Scan(d, t, over); else if (op == "add" || op == "sign") engine.Add(d, Items(V(a, "items")), t, over); else if (op == "black") engine.Black(d, Items(V(a, "boxes")), t); else if (op == "cert") engine.Certify(d, S(a, "file"), S(a, "password"), t);
                else if (op == "info") engine.About(d, new[] { S(a, "title"), S(a, "author"), S(a, "subject"), S(a, "keywords") }, t, over);
                else if (op == "crop") { var b = V(a, "box") as Dictionary<string, object>; if (b == null) throw new UserError("Drag a box over the part to keep first."); engine.Crop(d, D(b, "x", 0), D(b, "y", 0), D(b, "w", 1), D(b, "h", 1), pages, t, over); }
                else { var v = V(a, "values") as Dictionary<string, object> ?? new Dictionary<string, object>(); engine.Fill(d, v.ToDictionary(x => int.Parse(x.Key), x => x.Value), t, over); }
                return Saved(t, 1, op == "black" ? Unattached(new[] { d }) : null);
            }
            string did = op == "compress" ? "compressed" : op == "repair" ? "repaired" : op == "flatten" ? "flattened" : op == "lock" ? "locked" : op == "unlock" ? "unlocked" : op == "numbers" ? "numbered" : op == "mark" ? "watermarked" : null;
            if (did != null)
            {
                if (op == "lock" && string.IsNullOrEmpty(S(a, "password"))) throw new UserError("Type a password first.");
                if (op == "unlock" && d.Password == null) throw new UserError(d.Name + " opens without a password, so there is nothing to unlock.");
                string t = Target(d.Path, did, null); if (t == null) return new { cancelled = true }; int left = 0;
                if (op == "lock") engine.Lock(d, S(a, "password"), t, over); else if (op == "unlock") engine.Unlock(d, t, over); else if (op == "flatten") left = engine.Flatten(d, t, over); else engine.Keep(d, t, over);
                return Saved(t, 1, left == 0 ? null : left == 1 ? "One note couldn’t be made part of the page, so it is still a note." : left + " notes couldn’t be made part of the page, so they are still notes.");
            }
            if (op == "split")
            {
                var groups = new List<int[]>();
                foreach (object g in (IEnumerable)V(a, "groups")) groups.Add(Ints(g));
                foreach (var g in groups) Engine.Check(d, g);
                if (groups.Count < 2) throw new UserError("That would make only one file. Choose more places to split.");
                string home = Straight() ? settings.Text("folder") : host.PickFolder(Home(d.Path), "Where should the new files go? Stook makes one folder for them.");
                if (string.IsNullOrEmpty(home)) return new { cancelled = true };
                if (!Straight()) settings.Change(new Dictionary<string, object> { { "lastFolder", home } });
                string b = Path.GetFileNameWithoutExtension(d.Path), folder = Free(home, Fit(home, b, ", split", 225));
                try { Directory.CreateDirectory(folder); } catch (Exception) { throw new UserError("Windows doesn’t allow saving in that folder. Choose another one."); }
                int w = groups.Count.ToString().Length;
                try
                {
                    for (int i = 0; i < groups.Count; i++)
                        engine.Assemble(new List<Engine.Part> { new Engine.Part { Doc = d, Pages = groups[i] } }, Path.Combine(folder, Fit(folder, b, ", part " + (i + 1).ToString().PadLeft(w, '0') + ".pdf", 255)), false);
                }
                catch (Exception) { try { Directory.Delete(folder, true); } catch (Exception) { } throw; }
                return Saved(folder, groups.Count, Unattached(new[] { d }));
            }
            string words = op == "remove" ? "pages removed" : op == "extract" ? "chosen pages" : op == "order" ? "reordered" : op == "rotate" ? "rotated" : null;
            if (words == null) throw new UserError("This tool isn’t built yet.");
            Engine.Check(d, pages);
            string to = Target(d.Path, words, null); if (to == null) return new { cancelled = true };
            if (op == "extract") engine.Assemble(new List<Engine.Part> { new Engine.Part { Doc = d, Pages = pages } }, to, over);
            else engine.Rearrange(d, pages, Ints(V(a, "turns")), to, over);
            return Saved(to, 1, op == "extract" ? Unattached(new[] { d }) : null);
        }
        string Unattached(IEnumerable<Doc> from) { return from.Any(engine.Attached) ? "Files that were attached are not in the new PDF." : null; }
        // One page is saved as one picture. More go into a folder of their own.
        object ToPictures(Doc d, int[] pages, bool jpg, int dpi)
        {
            Engine.Check(d, pages); string b = Path.GetFileNameWithoutExtension(d.Path), e = jpg ? ".jpg" : ".png";
            if (pages.Length == 1)
            {
                string t = Target(d.Path, "", d.Pages == 1 ? b + e : b + ", page " + pages[0] + e); if (t == null) return new { cancelled = true };
                engine.SavePicture(d, pages[0], dpi, jpg, t); return Saved(t, 1);
            }
            string home = Straight() ? settings.Text("folder") : host.PickFolder(Home(d.Path), "Where should the pictures go? Stook makes one folder for them.");
            if (string.IsNullOrEmpty(home)) return new { cancelled = true };
            if (!Straight()) settings.Change(new Dictionary<string, object> { { "lastFolder", home } });
            string folder = Free(home, Fit(home, b, ", pictures", 225)); int w = pages.Max().ToString().Length;
            try { Directory.CreateDirectory(folder); } catch (Exception) { throw new UserError("Windows doesn’t allow saving in that folder. Choose another one."); }
            try { foreach (int p in pages) engine.SavePicture(d, p, dpi, jpg, Path.Combine(folder, Fit(folder, b, ", page " + p.ToString().PadLeft(w, '0') + e, 255))); }
            catch (Exception) { try { Directory.Delete(folder, true); } catch (Exception) { } throw; }
            return Saved(folder, pages.Length);
        }
        static object Saved(string path, int files, string note = null)
        {
            return new { path = path, name = Path.GetFileName(path), folder = Path.GetDirectoryName(path), files = files, bytes = files == 1 ? new FileInfo(path).Length : 0, note = note };
        }
    }
}
