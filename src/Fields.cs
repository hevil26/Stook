// Stook: changes to what a PDF says about itself. Crop, title and author, form boxes, and certificates.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Stook
{
    static class QEdit
    {
        const string L = "qpdf30"; const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_get_trailer(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_unicode_string(IntPtr q, byte[] utf8);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_binary_string(IntPtr q, byte[] s, UIntPtr len);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_dictionary(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_array(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_oh_append_item(IntPtr q, uint a, uint item);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_real_from_double(IntPtr q, double v, int places);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_oh_new_stream(IntPtr q);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_make_indirect_object(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern uint qpdf_get_object_by_id(IntPtr q, int id, int gen);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_replace_object(IntPtr q, int id, int gen, uint o);
        [DllImport(L, CallingConvention = C)] public static extern int qpdf_oh_get_generation(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr qpdf_oh_get_utf8_value(IntPtr q, uint o);
        [DllImport(L, CallingConvention = C)] public static extern void qpdf_set_object_stream_mode(IntPtr q, int mode);
        [DllImport("pdfium")] public static extern int FPDF_DeviceToPage(IntPtr page, int x, int y, int w, int h, int turn, int dx, int dy, out double px, out double py);
        [DllImport("pdfium")] public static extern uint FPDF_GetMetaText(IntPtr doc, [MarshalAs(UnmanagedType.LPStr)] string tag, byte[] text, uint size);
    }

    public class Field { public int Id, Gen, Page, Group; public double[] At; public string Kind, Name, Value, On; public bool Many, Locked, State, Drawn; public int Most; public List<string> Options = new List<string>(), Codes = new List<string>(); } // Group: the same for all boxes of one field. Codes: what the file keeps for each option

    public partial class Engine
    {
        // Opens the file with qpdf, lets act change it, and writes it again with the same password.
        void Change(Doc d, string file, Action<IntPtr> act, bool loose = false) { Change(d, file, delegate(IntPtr q) { act(q); return true; }, loose); }
        bool Change(Doc d, string file, Func<IntPtr, bool> act, bool loose) // act says whether there is anything to write
        {
            IntPtr q = Load(d); try { if (!act(q)) return false; Store(q, file, loose); return true; } finally { QObj.qpdf_cleanup(ref q); }
        }

        // Writes a copy where the kept pages stand on their own, and says whether one was needed. What hangs together across pages would carry the answers, pictures and words of the pages left behind.
        // stay: the pages are taken out of this same PDF, so its bookmarks and lists come along too. layers: the copy brings its list of layers for Join.
        bool Alone(Doc d, int[] pages, string file, bool stay, out bool layers)
        {
            var only = pages.Distinct().ToArray(); bool some = false; layers = false; if (stay && only.Length == d.Pages) return false;
            bool made = Change(d, file, delegate(IntPtr q)
            {
                if (QObj.qpdf_get_num_pages(q) < only.Max()) throw new UserError(Faulty, "damaged"); QObj.qpdf_push_inherited_attributes_to_page(q); var c = new Loose(q, only, only.Length < d.Pages, stay); uint all = Key(q, QObj.qpdf_get_root(q), "/OCProperties"); if (only.Length < d.Pages && Type(q, all) == QObj.Dict) c.Sift(all);
                if (!stay && Type(q, all) == QObj.Dict) { some = c.Any = true; Set(q, QObj.qpdf_get_page_n(q, new UIntPtr((uint)(only[0] - 1))), Layers, QObj.qpdf_oh_get_object_id(q, all) == 0 ? QEdit.qpdf_make_indirect_object(q, all) : all); }
                return c.Any;
            }, false);
            layers = made && some; return made;
        }
        const string Layers = "/StkLayers"; // only pages are copied into a new PDF, so the list of layers rides on one
        void Build(List<string> a, string side, bool layers) { if (!layers) { Run(a, side); return; } string t = Temp(); try { Run(a, t); Join(t, side); } finally { Wipe(t); } }
        // Puts the lists of layers where a PDF keeps them, so what was hidden stays hidden.
        void Join(string from, string to)
        {
            Change(new Doc { Path = from }, to, delegate(IntPtr q)
            {
                var lists = new List<uint>(); var seen = new HashSet<int>();
                for (int i = 0, n = QObj.qpdf_get_num_pages(q); i < n; i++) { uint page = QObj.qpdf_get_page_n(q, new UIntPtr((uint)i)), l = Key(q, page, Layers); if (Type(q, l) != QObj.Dict) continue; QObj.qpdf_oh_remove_key(q, page, QObj.Z(Layers)); if (seen.Add(QObj.qpdf_oh_get_object_id(q, l))) lists.Add(l); }
                if (lists.Count == 1) { Set(q, QObj.qpdf_get_root(q), "/OCProperties", lists[0]); return; }
                uint all = QEdit.qpdf_oh_new_dictionary(q), view = QEdit.qpdf_oh_new_dictionary(q), every = QEdit.qpdf_oh_new_array(q), off = QEdit.qpdf_oh_new_array(q); var rest = new[] { "/Order", "/AS", "/Locked", "/RBGroups" }; var into = rest.Select(k => QEdit.qpdf_oh_new_array(q)).ToArray();
                foreach (uint l in lists)
                {
                    uint v = Key(q, l, "/D"); bool dark = NameOf(q, Key(q, v, "/BaseState")) == "/OFF"; var on = new HashSet<int>(Items(q, Key(q, v, "/ON")).Select(o => QObj.qpdf_oh_get_object_id(q, o)));
                    foreach (uint o in Items(q, Key(q, l, "/OCGs"))) { QEdit.qpdf_oh_append_item(q, every, o); if (dark && !on.Contains(QObj.qpdf_oh_get_object_id(q, o))) QEdit.qpdf_oh_append_item(q, off, o); }
                    if (!dark) foreach (uint o in Items(q, Key(q, v, "/OFF"))) QEdit.qpdf_oh_append_item(q, off, o); for (int k = 0; k < rest.Length; k++) foreach (uint o in Items(q, Key(q, v, rest[k]))) QEdit.qpdf_oh_append_item(q, into[k], o);
                }
                Set(q, view, "/OFF", off); for (int k = 0; k < rest.Length; k++) if (QObj.qpdf_oh_get_array_n_items(q, into[k]) > 0) Set(q, view, rest[k], into[k]); Set(q, all, "/OCGs", every); Set(q, all, "/D", view); Set(q, QObj.qpdf_get_root(q), "/OCProperties", all);
            });
        }
        static List<uint> Items(IntPtr q, uint list) { var r = new List<uint>(); if (Type(q, list) == QObj.Array) for (int i = 0, n = QObj.qpdf_oh_get_array_n_items(q, list); i < n; i++) r.Add(QObj.qpdf_oh_get_array_item(q, list, i)); return r; }

        // Cuts the kept pages loose, and empties the pages that go: whatever still points at them then finds nothing.
        class Loose
        {
            readonly IntPtr q; readonly bool drop; public bool Any; readonly List<uint> sheets, gone; // drop: some pages are left behind
            readonly HashSet<int> pages = new HashSet<int>(), kept = new HashSet<int>(), done = new HashSet<int>(); readonly Dictionary<int, List<uint>> under = new Dictionary<int, List<uint>>(); Dictionary<string, uint[]> places; // kept: the boxes and notes that stay. under: the kept fields below a branch of the form. places: the name as it is written, and where it leads
            readonly List<uint> dead = new List<uint>();

            public Loose(IntPtr q, int[] only, bool drop, bool stay)
            {
                this.q = q; this.drop = drop; uint root = QObj.qpdf_get_root(q); sheets = only.Select(n => Sheet(n - 1)).ToList(); foreach (uint p in sheets) pages.Add(Id(p)); gone = drop ? Enumerable.Range(0, QObj.qpdf_get_num_pages(q)).Except(only.Select(n => n - 1)).Select(Sheet).Where(p => !pages.Contains(Id(p))).ToList() : new List<uint>();
                if (drop) foreach (uint o in Fields(root, stay)) { Acts(o); Unsign(o); }
                foreach (uint page in sheets)
                {
                    Acts(page); foreach (string k in new[] { "/B", "/DPart", "/PresSteps" }) if (drop) Drop(page, k); var bare = new List<uint>(); // drawings on notes that use the page's own lists
                    foreach (uint a in Notes(q, page)) { Link(a); Act(Key(q, a, "/PA"), 0); Acts(a); if (drop) Unsign(a); foreach (uint x in Looks(a)) if (Type(q, Key(q, QObj.qpdf_oh_get_dict(q, x), "/Resources")) != QObj.Dict) bare.Add(x); else if (drop) Inner(x, 0); }
                    if (drop) Trim(page, () => bare.Select(Data).Concat(new[] { Content(q, page) }), 0); uint res = Key(q, page, "/Resources"); if (Type(q, res) == QObj.Dict) foreach (uint x in bare) { Set(q, QObj.qpdf_oh_get_dict(q, x), "/Resources", res); Any = true; }
                }
                if (stay)
                {
                    Any = true; foreach (string k in new[] { "/StructTreeRoot", "/MarkInfo", "/Threads", "/DPartRoot" }) Drop(root, k); Acts(root); Act(Key(q, root, "/OpenAction"), 0);
                    uint lines = Key(q, root, "/Outlines"); if (Type(q, lines) == QObj.Dict && Shelf(lines, new HashSet<int>(), 0) == 0) Drop(root, "/Outlines"); Signposts(root); uint names = Key(q, root, "/Names"); foreach (string k in Keys(q, names)) if (k != "/Dests" && k != "/EmbeddedFiles" && k != "/JavaScript") Drop(names, k);
                }
                foreach (uint p in gone) { foreach (uint a in Notes(q, p)) if (!kept.Contains(Id(a))) dead.Add(a); foreach (string k in Keys(q, p)) if (k != "/Type" && k != "/Parent" && k != "/MediaBox") Drop(p, k); }
                foreach (uint o in dead) if (Id(o) != 0) { QEdit.qpdf_replace_object(q, Id(o), QEdit.qpdf_oh_get_generation(q, o), QObj.qpdf_oh_new_null(q)); Any = true; }
            }
            uint Sheet(int n) { return QObj.qpdf_get_page_n(q, new UIntPtr((uint)n)); }
            int Id(uint o) { return QObj.qpdf_oh_get_object_id(q, o); }
            void Drop(uint o, string key) { if (Type(q, Key(q, o, key)) == 2) return; QObj.qpdf_oh_remove_key(q, o, QObj.Z(key)); Any = true; }
            void Unsign(uint o) { foreach (uint x in Items(q, Key(q, Key(q, o, "/V"), "/Reference"))) Drop(x, "/Data"); } // a signature can point at the whole PDF
            uint List(IEnumerable<uint> all) { uint a = QEdit.qpdf_oh_new_array(q); foreach (uint o in all) QEdit.qpdf_oh_append_item(q, a, o); return a; }
            // Everything a note or box can look like.
            List<uint> Looks(uint a)
            {
                var r = new List<uint> { Key(q, a, "/RO") }; foreach (string k in new[] { "/I", "/RI", "/IX" }) r.Add(Key(q, Key(q, a, "/MK"), k)); foreach (string k in new[] { "/N", "/R", "/D" }) { uint look = Key(q, Key(q, a, "/AP"), k); if (Type(q, look) == QObj.Stream) r.Add(look); else foreach (string s in Keys(q, look)) r.Add(QObj.qpdf_oh_get_key(q, look, Raw(s))); } return r.Where(x => Type(q, x) == QObj.Stream).ToList();
            }

            // Form: when boxes go, only the kept ones stay in it, and none hangs under a branch that also holds others.
            List<uint> Fields(uint root, bool stay)
            {
                var owners = new Dictionary<int, uint>(); var boxes = new Dictionary<int, List<uint>>(); uint form = Key(q, root, "/AcroForm"), dr = Key(q, form, "/DR"); foreach (uint page in sheets) foreach (uint w in Notes(q, page))
                    {
                        kept.Add(Id(w)); if (NameOf(q, Key(q, w, "/Subtype")) != "/Widget") continue; uint own = Owner(q, w); int id = Id(own); if (id == 0) id = -1 - owners.Count; if (!owners.ContainsKey(id)) { owners[id] = own; boxes[id] = new List<uint>(); } boxes[id].Add(w); kept.Add(id);
                    }
                if (stay) Drop(form, "/XFA"); if (Keys(q, dr).Any(k => k != "/Font" && k != "/Encoding")) { uint few = QEdit.qpdf_oh_new_dictionary(q); foreach (string k in new[] { "/Font", "/Encoding" }) if (Type(q, Key(q, dr, k)) != 2) Set(q, few, k, Key(q, dr, k)); Set(q, form, "/DR", few); Any = true; }
                if (!gone.Any(p => Notes(q, p).Any(w => NameOf(q, Key(q, w, "/Subtype")) == "/Widget"))) return owners.Values.ToList();
                Any = true; var todo = new Stack<uint>(Items(q, Key(q, form, "/Fields"))); var seen = new HashSet<int>(); while (todo.Count > 0) { uint f = todo.Pop(); if (Type(q, f) != QObj.Dict || Id(f) != 0 && !seen.Add(Id(f))) continue; if (!kept.Contains(Id(f))) dead.Add(f); foreach (uint k in Items(q, Key(q, f, "/Kids"))) todo.Push(k); }
                if (Type(q, form) == QObj.Dict) { Set(q, form, "/Fields", List(owners.Values)); var sums = Items(q, Key(q, form, "/CO")).Where(f => kept.Contains(Id(f))).ToList(); Drop(form, "/CO"); if (sums.Count > 0) Set(q, form, "/CO", List(sums)); Drop(form, "/XFA"); }
                foreach (var o in owners)
                {
                    uint own = o.Value; string name = ""; uint up = own; for (int i = 0; i < 20 && Type(q, up) == QObj.Dict; i++) { string t = Said(q, Key(q, up, "/T")); if (t != "") name = name == "" ? t : t + "_" + name; up = Key(q, up, "/Parent"); int id = Id(up); if (id != 0) { if (!under.ContainsKey(id)) under[id] = new List<uint>(); under[id].Add(own); if (!kept.Contains(id)) dead.Add(up); } }
                    foreach (string k in new[] { "/FT", "/Ff", "/V", "/DV", "/DA", "/Q", "/MaxLen", "/Opt" }) { uint v = Up(q, own, k); if (Type(q, v) != 2) Set(q, own, k, v); }
                    Set(q, own, "/T", Text8(q, name));
                }
                foreach (var o in owners) { uint own = o.Value; Drop(own, "/Parent"); var kids = boxes[o.Key].Where(w => w != own && (Id(w) == 0 || Id(w) != Id(own))).ToList(); if (kids.Count == 0) { Drop(own, "/Kids"); continue; } Set(q, own, "/Kids", List(kids)); foreach (uint w in kids) Set(q, w, "/Parent", own); }
                return owners.Values.ToList();
            }

            // Bookmarks that lead to a page that goes are taken out, because their words come from it. One with other bookmarks under it stays as a title. Says how many lines are left to see.
            int Shelf(uint up, HashSet<int> seen, int deep)
            {
                var stay = new List<uint>(); int lines = 0; for (uint b = Key(q, up, "/First"); Type(q, b) == QObj.Dict && deep < 200 && seen.Add(Id(b)); )
                {
                    uint next = Key(q, b, "/Next"), a = Key(q, b, "/A"); bool full = Type(q, Key(q, b, "/First")) == QObj.Dict; int below = Shelf(b, seen, deep + 1), to = Type(q, Key(q, b, "/Dest")) != 2 ? Leads(Key(q, b, "/Dest")) : NameOf(q, Key(q, a, "/S")) == "/GoTo" ? Leads(Key(q, a, "/D")) : Type(q, a) == QObj.Dict ? 1 : 0;
                    Drop(b, "/SE"); if (to < 0) { Drop(b, "/Dest"); Drop(b, "/A"); } else Link(b); if (below > 0 || to > 0 || to == 0 && !full) { stay.Add(b); lines += 1 + Math.Max(0, IntOf(q, Key(q, b, "/Count"))); } b = next;
                }
                foreach (string k in new[] { "/First", "/Last" }) Drop(up, k); bool shut = Type(q, Key(q, up, "/Count")) == QObj.Int && QObj.qpdf_oh_get_int_value_as_int(q, Key(q, up, "/Count")) < 0; Drop(up, "/Count"); if (stay.Count == 0) return 0;
                Set(q, up, "/First", stay[0]); Set(q, up, "/Last", stay[stay.Count - 1]); Set(q, up, "/Count", QObj.qpdf_oh_new_integer(q, shut ? -lines : lines)); for (int i = 0; i < stay.Count; i++) { Drop(stay[i], "/Prev"); Drop(stay[i], "/Next"); if (i > 0) { Set(q, stay[i], "/Prev", stay[i - 1]); Set(q, stay[i - 1], "/Next", stay[i]); } } return stay.Count;
            }
            // 1: to a kept page, -1: to one that goes, 0: can't be told.
            int Leads(uint to) { if (Type(q, to) == QObj.Name || Type(q, to) == QObj.Text) { if (places == null) Places(); uint[] at; if (!places.TryGetValue(Called(to), out at)) return 0; to = at[1]; } if (Type(q, to) == QObj.Dict) to = Key(q, to, "/D"); var part = Items(q, to); if (part.Count == 0) return 0; int n = IntOf(q, part[0]); return pages.Contains(Id(n >= 0 && n < QObj.qpdf_get_num_pages(q) ? Sheet(n) : part[0])) ? 1 : -1; }
            void Signposts(uint root)
            {
                if (places == null) Places(); foreach (var p in places.Values) if (Type(q, p[1]) == QObj.Dict) Drop(p[1], "/SD"); var lost = places.Where(p => Leads(p.Value[1]) < 0).Select(p => p.Key).ToList(); if (lost.Count == 0) return; uint old = Key(q, root, "/Dests"), names = Key(q, root, "/Names"); foreach (string k in lost) { if (k[0] == '/') QObj.qpdf_oh_remove_key(q, old, Raw(k)); places.Remove(k); }
                if (Type(q, Key(q, names, "/Dests")) != QObj.Dict) return; uint all = QEdit.qpdf_oh_new_dictionary(q); Set(q, all, "/Names", List(places.Where(p => p.Key[0] == '(').OrderBy(p => p.Key, StringComparer.Ordinal).SelectMany(p => p.Value))); Set(q, names, "/Dests", all);
            }

            // ---- layers: the list names every layer in the PDF, so only those that a kept page can show stay in it
            public void Sift(uint all)
            {
                var use = new HashSet<int>(); var seen = new HashSet<int>(); var todo = new Stack<uint>(sheets); while (todo.Count > 0)
                {
                    uint o = todo.Pop(); int id = Id(o), t = Type(q, o); if (t != QObj.Array && t != QObj.Dict && t != QObj.Stream || id != 0 && !seen.Add(id)) continue; if (t == QObj.Array) { foreach (uint x in Items(q, o)) todo.Push(x); continue; } if (t == QObj.Stream) o = QObj.qpdf_oh_get_dict(q, o);
                    string kind = NameOf(q, Key(q, o, "/Type")); if (kind == "/OCG") use.Add(id); if (kind != "/Page" && kind != "/Pages" || pages.Contains(id)) foreach (string k in Keys(q, o)) todo.Push(QObj.qpdf_oh_get_key(q, o, Raw(k)));
                }
                Drop(all, "/Configs"); Set(q, all, "/OCGs", Sift(Key(q, all, "/OCGs"), use)); uint view = Key(q, all, "/D"); foreach (string k in new[] { "/ON", "/OFF", "/Order", "/AS", "/Locked", "/RBGroups" }) if (Type(q, Key(q, view, k)) == QObj.Array) Set(q, view, k, Sift(Key(q, view, k), use)); Any = true;
            }
            uint Sift(uint list, HashSet<int> use)
            {
                var r = new List<uint>(); bool any = false; foreach (uint o in Items(q, list))
                {
                    if (Type(q, o) == QObj.Array) { uint x = Sift(o, use); if (QObj.qpdf_oh_get_array_n_items(q, x) > 0) { r.Add(x); any = true; } continue; } if (Type(q, o) != QObj.Dict) { r.Add(o); continue; }
                    if (Type(q, Key(q, o, "/OCGs")) == QObj.Array) Set(q, o, "/OCGs", Sift(Key(q, o, "/OCGs"), use)); else if (!use.Contains(Id(o))) continue; r.Add(o); any = true;
                }
                return List(any ? r : new List<uint>()); // a heading without layers goes too
            }

            // ---- links and actions
            void Link(uint o) { Go(o, "/Dest"); Act(Key(q, o, "/A"), 0); uint a = Key(q, o, "/A"); if (NameOf(q, Key(q, a, "/S")) == "/GoTo" && Type(q, Key(q, a, "/D")) == 2 && Type(q, Key(q, a, "/Next")) == 2) Drop(o, "/A"); }
            void Acts(uint o) { uint all = Key(q, o, "/AA"); foreach (string k in Keys(q, all)) Act(QObj.qpdf_oh_get_key(q, all, Raw(k)), 0); }
            void Act(uint a, int deep)
            {
                foreach (uint one in Items(q, a)) Act(one, deep + 1); int id = Id(a); if (Type(q, a) != QObj.Dict || id != 0 && !done.Add(id)) return; string s = NameOf(q, Key(q, a, "/S")); if (s == "/GoTo") Go(a, "/D");
                if (drop)
                {
                    Drop(a, "/SD"); if (s == "/Thread") { Drop(a, "/D"); Drop(a, "/B"); } if (s == "/GoToE") Drop(a, "/T"); if (deep > 500) Drop(a, "/Next"); // these lead into the text of other pages
                    if (s == "/ResetForm" || s == "/SubmitForm" || s == "/Hide")
                    {
                        string k = s == "/Hide" ? "/T" : "/Fields"; uint was = Key(q, a, k), now = QEdit.qpdf_oh_new_array(q); bool lost = false; var each = Items(q, was); if (each.Count == 0 && Type(q, was) == QObj.Dict) each.Add(was);
                        foreach (uint f in each) { List<uint> below; if (Type(q, f) != QObj.Dict || kept.Contains(Id(f))) { QEdit.qpdf_oh_append_item(q, now, f); continue; } lost = true; if (under.TryGetValue(Id(f), out below)) foreach (uint b in below) QEdit.qpdf_oh_append_item(q, now, b); } if (lost) { Set(q, a, k, now); Any = true; }
                    }
                }
                Act(Key(q, a, "/Next"), deep + 1);
            }
            // A place with a name is written out in full, because the list of names stays behind. A place on a page that isn't kept goes.
            void Go(uint o, string key)
            {
                uint was = Key(q, o, key), to = was; int t = Type(q, was); if (t == QObj.Name || t == QObj.Text) { if (places == null) Places(); uint[] at; if (!places.TryGetValue(Called(was), out at)) return; to = at[1]; } if (Type(q, to) == QObj.Dict) to = Key(q, to, "/D");
                var part = Items(q, to); if (part.Count == 0) return; int n = IntOf(q, part[0]); if (n >= 0 && n < QObj.qpdf_get_num_pages(q)) part[0] = Sheet(n); else if (t == QObj.Array && pages.Contains(Id(part[0]))) return;
                if (!pages.Contains(Id(part[0]))) { if (drop) Drop(o, key); return; } Set(q, o, key, List(part)); Any = true;
            }
            string Called(uint o) { if (Type(q, o) == QObj.Name) return NameOf(q, o); UIntPtr n; IntPtr p = QObj.qpdf_oh_get_binary_string_value(q, o, out n); var b = new byte[(int)n]; Marshal.Copy(p, b, 0, b.Length); return "(" + BitConverter.ToString(b); }
            void Places()
            {
                places = new Dictionary<string, uint[]>(); uint root = QObj.qpdf_get_root(q), old = Key(q, root, "/Dests"); foreach (string k in Keys(q, old)) places[k] = new[] { 0u, QObj.qpdf_oh_get_key(q, old, Raw(k)) };
                var todo = new Stack<uint>(); var seen = new HashSet<int>(); todo.Push(Key(q, Key(q, root, "/Names"), "/Dests"));
                while (todo.Count > 0) { uint n = todo.Pop(); if (Type(q, n) != QObj.Dict || Id(n) != 0 && !seen.Add(Id(n))) continue; foreach (uint k in Items(q, Key(q, n, "/Kids"))) todo.Push(k); var l = Items(q, Key(q, n, "/Names")); for (int i = 0; i + 1 < l.Count; i += 2) if (Type(q, l[i]) == QObj.Text) places[Called(l[i])] = new[] { l[i], l[i + 1] }; }
            }

            // ---- lists of pictures and patterns that pages share
            // qpdf takes unused pictures out of a page, but not out of patterns and drawings inside it. When in doubt, everything stays.
            static readonly string[] Kinds = { "/Font", "/XObject", "/Pattern", "/Shading", "/Properties", "/ExtGState", "/ColorSpace" };
            void Trim(uint o, Func<IEnumerable<byte[]>> text, int deep)
            {
                uint res = Key(q, o, "/Resources"); if (Type(q, res) != QObj.Dict || deep > 8 || Kinds.All(k => Keys(q, Key(q, res, k)).Count == 0)) return; var used = Used(res, text()); if (used == null) return; uint mine = 0;
                foreach (string kind in Kinds)
                {
                    uint list = Key(q, res, kind); var has = Keys(q, list); var stay = has.Where(k => Uses(used, kind, k)).ToList();
                    if (stay.Count < has.Count)
                    {
                        Any = true; if (mine == 0) { mine = QEdit.qpdf_oh_new_dictionary(q); foreach (string k in Keys(q, res)) QObj.qpdf_oh_replace_key(q, mine, Raw(k), QObj.qpdf_oh_get_key(q, res, Raw(k))); Set(q, o, "/Resources", mine); } // other pages may still use the shared list
                        uint few = QEdit.qpdf_oh_new_dictionary(q); foreach (string k in stay) QObj.qpdf_oh_replace_key(q, few, Raw(k), QObj.qpdf_oh_get_key(q, list, Raw(k))); Set(q, mine, kind, few);
                    }
                    foreach (string k in stay) { uint x = QObj.qpdf_oh_get_key(q, list, Raw(k)); Inner(kind == "/ExtGState" ? Key(q, Key(q, x, "/SMask"), "/G") : x, deep + 1); }
                }
            }
            static bool Uses(HashSet<string> used, string kind, string k) { return used.Contains(kind + k) || used.Contains("?" + k) || k.StartsWith("/Default"); }
            // Drawings and letters without a list of their own borrow from whoever shows them, so their names count here. Null: can't be read.
            HashSet<string> Used(uint res, IEnumerable<byte[]> text)
            {
                var used = new HashSet<string>(); var seen = new HashSet<string>(); var lent = new HashSet<int>(); var todo = new Queue<byte[]>(text); int open, extra; do
                {
                    while (todo.Count > 0) { var b = todo.Dequeue(); if (b == null) return null; used.UnionWith(Tokens(b, out open, out extra)); }
                    foreach (string kind in new[] { "/Font", "/XObject" }) { uint list = Key(q, res, kind); foreach (string k in Keys(q, list)) if (Uses(used, kind, k) && seen.Add(kind + k)) foreach (var b in Lent(QObj.qpdf_oh_get_key(q, list, Raw(k)), lent)) todo.Enqueue(b); }
                } while (todo.Count > 0); return used;
            }
            List<byte[]> Lent(uint x, HashSet<int> seen)
            {
                var r = new List<byte[]>(); if (Id(x) != 0 && !seen.Add(Id(x))) return r; var text = Text(x); if (text.Count == 0) return r; uint own = Key(q, Type(q, x) == QObj.Stream ? QObj.qpdf_oh_get_dict(q, x) : x, "/Resources"); if (Type(q, own) != QObj.Dict) return text; if (text.Contains(null)) return r;
                int open, extra; var used = new HashSet<string>(); foreach (var b in text) used.UnionWith(Tokens(b, out open, out extra)); uint pics = Key(q, own, "/XObject"); foreach (string k in Keys(q, pics)) if (Uses(used, "/XObject", k)) r.AddRange(Lent(QObj.qpdf_oh_get_key(q, pics, Raw(k)), seen)); return r;
            }
            // The drawing commands of a drawing, a pattern or a drawn letter.
            List<byte[]> Text(uint x)
            {
                var r = new List<byte[]>(); if (Type(q, x) == QObj.Stream) { uint o = QObj.qpdf_oh_get_dict(q, x); if (NameOf(q, Key(q, o, "/Subtype")) == "/Form" || Type(q, Key(q, o, "/PatternType")) == QObj.Int) r.Add(Data(x)); } else if (NameOf(q, Key(q, x, "/Subtype")) == "/Type3") { uint l = Key(q, x, "/CharProcs"); foreach (string k in Keys(q, l)) r.Add(Data(QObj.qpdf_oh_get_key(q, l, Raw(k)))); } return r;
            }
            void Inner(uint x, int deep) { int t = Type(q, x); if (t != QObj.Stream && t != QObj.Dict || Id(x) != 0 && !done.Add(Id(x))) return; Trim(t == QObj.Stream ? QObj.qpdf_oh_get_dict(q, x) : x, () => Text(x), deep); }
            byte[] Data(uint s) { int f; IntPtr p = IntPtr.Zero; UIntPtr n; return (QObj.qpdf_oh_get_stream_data(q, s, 1, out f, out p, out n) & 2) != 0 || f == 0 ? null : Taken(p, n); }
        }
        static byte[] Taken(IntPtr p, UIntPtr n) { if (p == IntPtr.Zero) return null; try { var b = new byte[(int)n]; Marshal.Copy(p, b, 0, b.Length); return b; } finally { QObj.qpdf_oh_free_buffer(ref p); } }
        static byte[] Content(IntPtr q, uint page) { IntPtr p; UIntPtr n; return (QObj.qpdf_oh_get_page_content_data(q, page, out p, out n) & 2) != 0 ? null : Taken(p, n); }

        // The names used in drawing commands, with their kind in front, or ? when it can't be told. open: states kept with q and never given back with Q. extra: the other way round.
        static HashSet<string> Tokens(byte[] b, out int open, out int extra)
        {
            var names = new HashSet<string>(); open = extra = 0; const string Gap = "\0\t\n\f\r ", Edge = Gap + "()<>[]{}/%"; Func<int, bool> edge = x => x >= b.Length || Edge.IndexOf((char)b[x]) >= 0;
            var wait = new List<string>(); Action<string> give = kind => { foreach (string w in wait) names.Add(kind + w); wait.Clear(); };
            for (int i = 0; i < b.Length; )
            {
                int c = b[i]; if (c == '%') { while (i < b.Length && b[i] != 10 && b[i] != 13) i++; continue; }
                if (c == '(') { int deep = 0; do { if (b[i] == '\\') i++; else if (b[i] == '(') deep++; else if (b[i] == ')') deep--; i++; } while (i < b.Length && deep > 0); continue; }
                if (c == '<' && i + 1 < b.Length && b[i + 1] != '<') { while (i < b.Length && b[i] != '>') i++; continue; } if (c != '/' && edge(i)) { i++; if (c == '<') i++; continue; }
                int at = i++; while (!edge(i)) i++; string w = Encoding.GetEncoding(28591).GetString(b, at, i - at);
                if (c == '/') { wait.Add(w); if (w.IndexOf('#') > 0) wait.Add(System.Text.RegularExpressions.Regex.Replace(w, "#([0-9A-Fa-f]{2})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString())); }
                else if (char.IsLetter(w[0]) && w != "true" && w != "false" && w != "null") give(w == "Do" ? "/XObject" : w == "Tf" ? "/Font" : w == "gs" ? "/ExtGState" : w == "scn" || w == "SCN" ? "/Pattern" : w == "sh" ? "/Shading" : w == "BDC" || w == "DP" ? "/Properties" : w == "cs" || w == "CS" || w == "ID" ? "/ColorSpace" : w == "BMC" || w == "MP" || w == "ri" ? "!" : "?"); if (w == "q") open++; else if (w == "Q") { if (open > 0) open--; else extra++; }
                else if (w == "ID") for (i++; i < b.Length; i++) if (b[i] == 'E' && i + 1 < b.Length && b[i + 1] == 'I' && Gap.IndexOf((char)b[i - 1]) >= 0 && edge(i + 2) && b.Skip(i + 2).Take(10).All(x => x < 127 && (x >= 32 || Gap.IndexOf((char)x) >= 0))) { i += 2; break; } // the dots of a small picture can look like anything
            }
            give("?"); return names;
        }
        void Alter(Doc d, string target, bool over, Action<IntPtr> act) { CheckAll(d); Finish(delegate(string side) { Change(d, side, act); }, target, d.Pages, d.Password, new[] { d.Path }, over); }
        static void Set(IntPtr q, uint o, string key, uint v) { QObj.qpdf_oh_replace_key(q, o, QObj.Z(key), v); }
        static uint Nums(IntPtr q, params double[] v) { uint a = QEdit.qpdf_oh_new_array(q); foreach (double x in v) QEdit.qpdf_oh_append_item(q, a, QEdit.qpdf_oh_new_real_from_double(q, x, 3)); return a; }
        static uint Text8(IntPtr q, string s) { return QEdit.qpdf_oh_new_unicode_string(q, QObj.Z(s)); }
        static uint Name8(IntPtr q, string s) { return QObj.qpdf_oh_new_name(q, QObj.Z(s)); }
        static uint NameB(IntPtr q, string s) { return QObj.qpdf_oh_new_name(q, Raw(s)); } // for a name that came from the file
        static string Said(IntPtr q, uint o)
        {
            int t = Type(q, o); if (t == QObj.Name) return NameOf(q, o).Substring(1); if (t != QObj.Text) return ""; IntPtr p = QEdit.qpdf_oh_get_utf8_value(q, o); int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; var b = new byte[n]; Marshal.Copy(p, b, 0, n); return Encoding.UTF8.GetString(b);
        }

        // ---- crop: box is in parts of the page as it is seen, 0 to 1

        public void Crop(Doc d, double x, double y, double w, double h, int[] pages, string target, bool over)
        {
            Check(d, pages); if (w < .02 || h < .02) throw new UserError("That part is too small. Drag a bigger box."); x = Math.Max(0, x); y = Math.Max(0, y); w = Math.Min(1 - x, w); h = Math.Min(1 - y, h); var to = new Dictionary<int, double[]>();
            foreach (int n in pages) lock (gate)
                {
                    if (!docs.ContainsKey(d.Id)) throw new UserError("That PDF is no longer open.", "closed"); IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, n - 1); if (p == IntPtr.Zero) continue; double a, b, c, e;
                    QEdit.FPDF_DeviceToPage(p, 0, 0, Grid, Grid, 0, (int)(x * Grid), (int)(y * Grid), out a, out b); QEdit.FPDF_DeviceToPage(p, 0, 0, Grid, Grid, 0, (int)((x + w) * Grid), (int)((y + h) * Grid), out c, out e); Pdfium.FPDF_ClosePage(p); to[n] = new[] { Math.Min(a, c), Math.Min(b, e), Math.Max(a, c), Math.Max(b, e) };
                }
            Alter(d, target, over, delegate(IntPtr q) { foreach (var t in to) { uint g = QObj.qpdf_get_page_n(q, new UIntPtr((uint)(t.Key - 1))); Set(q, g, "/CropBox", Nums(q, t.Value)); foreach (string k in new[] { "/TrimBox", "/BleedBox", "/ArtBox" }) QObj.qpdf_oh_remove_key(q, g, QObj.Z(k)); } });
        }

        // ---- title and author

        static readonly string[] Details = { "Title", "Author", "Subject", "Keywords" };
        public string[] About(Doc d) { return Array.ConvertAll(Details, delegate(string t) { lock (gate) { if (!docs.ContainsKey(d.Id)) return ""; uint n = QEdit.FPDF_GetMetaText(d.Handle, t, null, 0); if (n <= 2) return ""; var b = new byte[n]; QEdit.FPDF_GetMetaText(d.Handle, t, b, n); return Encoding.Unicode.GetString(b, 0, (int)n - 2); } }); }
        public void About(Doc d, string[] say, string target, bool over)
        {
            Alter(d, target, over, delegate(IntPtr q)
            {
                uint all = QEdit.qpdf_get_trailer(q), info = Key(q, all, "/Info"); if (Type(q, info) != QObj.Dict) { info = QEdit.qpdf_make_indirect_object(q, QEdit.qpdf_oh_new_dictionary(q)); Set(q, all, "/Info", info); }
                for (int i = 0; i < 4; i++) if (string.IsNullOrEmpty(say[i])) QObj.qpdf_oh_remove_key(q, info, QObj.Z("/" + Details[i])); else Set(q, info, "/" + Details[i], Text8(q, say[i]));
                QObj.qpdf_oh_remove_key(q, QObj.qpdf_get_root(q), QObj.Z("/Metadata")); // a second copy of the same details, which would now be out of date
            });
        }

        // ---- forms

        static uint Up(IntPtr q, uint o, string key) { for (int i = 0; i < 20 && Type(q, o) == QObj.Dict; i++) { uint v = Key(q, o, key); if (Type(q, v) != 2) return v; o = Key(q, o, "/Parent"); } return QObj.qpdf_oh_new_null(q); }
        static uint Owner(IntPtr q, uint o) { for (int i = 0; i < 20; i++) { uint up = Key(q, o, "/Parent"); if (Type(q, Key(q, o, "/T")) != 2 || Type(q, up) != QObj.Dict) return o; o = up; } return o; } // the box that carries the name and the value
        static string OnName(IntPtr q, uint w) { uint n = Key(q, Key(q, w, "/AP"), "/N"); if (Type(q, n) != QObj.Dict) return null; QObj.qpdf_oh_begin_dict_key_iter(q, n); while (QObj.qpdf_oh_dict_more_keys(q) != 0) { string k = Bytewise(QObj.qpdf_oh_dict_next_key(q)); if (k != "/Off") return k; } return null; }

        public List<Field> Form(Doc d)
        {
            CheckAll(d); var r = new List<Field>(); IntPtr q = Load(d);
            try
            {
                int pages = Math.Min(d.Pages, QObj.qpdf_get_num_pages(q));
                for (int i = 0; i < pages; i++)
                {
                    uint list = Key(q, QObj.qpdf_get_page_n(q, new UIntPtr((uint)i)), "/Annots"); if (Type(q, list) != QObj.Array) continue;
                    for (int k = 0, n = QObj.qpdf_oh_get_array_n_items(q, list); k < n; k++)
                    {
                        uint w = QObj.qpdf_oh_get_array_item(q, list, k); if (Type(q, w) != QObj.Dict || NameOf(q, Key(q, w, "/Subtype")) != "/Widget" || QObj.qpdf_oh_get_object_id(q, w) == 0) continue; string type = NameOf(q, Up(q, w, "/FT")); int bits = Math.Max(0, IntOf(q, Up(q, w, "/Ff"))), look = Math.Max(0, IntOf(q, Key(q, w, "/F")));
                        uint rect = Key(q, w, "/Rect"); if (Type(q, rect) != QObj.Array || QObj.qpdf_oh_get_array_n_items(q, rect) != 4 || (look & 2) != 0 || type == "/Btn" && (bits & 65536) != 0 || type == "/Sig" || type == null) continue; var v = Enumerable.Range(0, 4).Select(x => QObj.qpdf_oh_get_numeric_value(q, QObj.qpdf_oh_get_array_item(q, rect, x))).ToArray();
                        var f = new Field { Id = QObj.qpdf_oh_get_object_id(q, w), Gen = QEdit.qpdf_oh_get_generation(q, w), Page = i, Drawn = Drawn(q, w), Locked = (bits & 1) != 0, Many = type == "/Tx" && (bits & 4096) != 0, Most = Math.Max(0, IntOf(q, Up(q, w, "/MaxLen"))), Group = QObj.qpdf_oh_get_object_id(q, Owner(q, w)), Name = Said(q, Key(q, Owner(q, w), "/T")), Kind = type == "/Btn" ? (bits & 32768) != 0 ? "radio" : "check" : type == "/Ch" ? "choice" : "text" };
                        if (type == "/Btn") { f.On = (OnName(q, w) ?? "/Yes").Substring(1); string s = NameOf(q, Key(q, w, "/AS")) ?? NameOf(q, Up(q, w, "/V")); f.State = s == "/" + f.On; f.Value = f.State ? f.On : ""; } else f.Value = Said(q, Up(q, w, "/V"));
                        uint o = Up(q, w, "/Opt"); if (type == "/Ch" && Type(q, o) == QObj.Array) for (int x = 0, m = QObj.qpdf_oh_get_array_n_items(q, o); x < m && x < 2000; x++) { uint one = QObj.qpdf_oh_get_array_item(q, o, x); bool two = Type(q, one) == QObj.Array; f.Codes.Add(Said(q, two ? QObj.qpdf_oh_get_array_item(q, one, 0) : one)); f.Options.Add(Said(q, two ? QObj.qpdf_oh_get_array_item(q, one, 1) : one)); }
                        int at = f.Codes.IndexOf(f.Value); if (at >= 0 && type == "/Ch") f.Value = f.Options[at];
                        lock (gate) { if (!docs.ContainsKey(d.Id)) return r; IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, i); if (p == IntPtr.Zero) continue; f.At = Box(p, v[0], Math.Max(v[1], v[3]), v[2], Math.Min(v[1], v[3])); Pdfium.FPDF_ClosePage(p); } r.Add(f);
                    }
                }
                return r;
            }
            finally { QObj.qpdf_cleanup(ref q); }
        }

        public void Fill(Doc d, Dictionary<int, object> values, string target, bool over)
        {
            var fields = Form(d); Alter(d, target, over, delegate(IntPtr q)
            {
                uint root = QObj.qpdf_get_root(q), form = Key(q, root, "/AcroForm"), need = Key(q, form, "/NeedAppearances"); bool redraw = Type(q, need) == 3 && QObj.qpdf_oh_get_bool_value(q, need) != 0;
                foreach (var v in values.OrderBy(v => v.Value is bool && (bool)v.Value)) // boxes that go off come first, or No going off would take Yes with it
                {
                    if (v.Key < 0 || v.Key >= fields.Count || fields[v.Key].Locked) continue; var f = fields[v.Key]; uint w = QEdit.qpdf_get_object_by_id(q, f.Id, f.Gen), own = Owner(q, w);
                    if (f.Kind == "text" || f.Kind == "choice") { string s = v.Value as string ?? ""; if (f.Most > 0 && s.Length > f.Most) s = s.Substring(0, f.Most); int at = f.Options.IndexOf(s); Set(q, own, "/V", Text8(q, at >= 0 ? f.Codes[at] : s)); QObj.qpdf_oh_remove_key(q, own, QObj.Z("/RV")); QObj.qpdf_oh_remove_key(q, own, QObj.Z("/I")); foreach (var o in fields.Where(o => o.Name == f.Name && o.Kind == f.Kind)) { uint x = QEdit.qpdf_get_object_by_id(q, o.Id, o.Gen); if (Owner(q, x) == own || QObj.qpdf_oh_get_object_id(q, Owner(q, x)) == QObj.qpdf_oh_get_object_id(q, own)) Draw(q, x, s, o.Many); } continue; }
                    bool on = v.Value is bool && (bool)v.Value; if (f.Kind == "radio" && !on) continue; string state = on ? "/" + f.On : "/Off"; Set(q, own, "/V", NameB(q, state));
                    foreach (var o in fields.Where(o => o.Kind == f.Kind)) { uint x = QEdit.qpdf_get_object_by_id(q, o.Id, o.Gen); if (QObj.qpdf_oh_get_object_id(q, Owner(q, x)) != QObj.qpdf_oh_get_object_id(q, own)) continue; bool lit = on && o.On == f.On; if (OnName(q, x) == null) Tick(q, x, o); Set(q, x, "/AS", NameB(q, lit ? "/" + o.On : "/Off")); }
                }
                if (redraw) for (int i = 0; i < fields.Count; i++) if (fields[i].Kind == "text" || fields[i].Kind == "choice") if (!values.ContainsKey(i) && fields[i].Value != "") { uint w = QEdit.qpdf_get_object_by_id(q, fields[i].Id, fields[i].Gen); if (Type(q, Key(q, Key(q, w, "/AP"), "/N")) != QObj.Stream) Draw(q, w, fields[i].Value, fields[i].Many); }
                if (Type(q, form) == QObj.Dict) { QObj.qpdf_oh_remove_key(q, form, QObj.Z("/NeedAppearances")); QObj.qpdf_oh_remove_key(q, form, QObj.Z("/XFA")); }
            });
        }

        static double[] Size(IntPtr q, uint w) { uint r = Key(q, w, "/Rect"); var v = Enumerable.Range(0, 4).Select(i => QObj.qpdf_oh_get_numeric_value(q, QObj.qpdf_oh_get_array_item(q, r, i))).ToArray(); return new[] { Math.Abs(v[2] - v[0]), Math.Abs(v[3] - v[1]) }; }
        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static string Shade(IntPtr q, uint a, bool line) { if (Type(q, a) != QObj.Array) return ""; var v = Enumerable.Range(0, QObj.qpdf_oh_get_array_n_items(q, a)).Select(i => F(QObj.qpdf_oh_get_numeric_value(q, QObj.qpdf_oh_get_array_item(q, a, i)))).ToArray(); string op = v.Length == 1 ? "g" : v.Length == 3 ? "rg" : v.Length == 4 ? "k" : null; return op == null ? "" : string.Join(" ", v) + " " + (line ? op.ToUpperInvariant() : op) + "\n"; }

        // How a box looks when it is shown: its own colours, and the words as outlines, so Hindi works too.
        static uint Face(IntPtr q, uint w, double[] size, string inside)
        {
            uint mk = Key(q, w, "/MK"); int turn = Math.Max(0, IntOf(q, Key(q, mk, "/R"))) % 360; double W = size[0], H = size[1]; string back = Shade(q, Key(q, mk, "/BG"), false), edge = Shade(q, Key(q, mk, "/BC"), true); uint bw = Key(q, Key(q, w, "/BS"), "/W"); double wide = Type(q, bw) == QObj.Int || Type(q, bw) == 5 ? QObj.qpdf_oh_get_numeric_value(q, bw) : 1;
            string all = "q\n" + (back == "" ? "" : back + "0 0 " + F(W) + " " + F(H) + " re f\n") + (edge == "" || wide <= 0 ? "" : edge + F(wide) + " w " + F(wide / 2) + " " + F(wide / 2) + " " + F(W - wide) + " " + F(H - wide) + " re S\n") + "Q\n/Tx BMC\nq\n1 1 " + F(Math.Max(0, W - 2)) + " " + F(Math.Max(0, H - 2)) + " re W n\n" + inside + "Q\nEMC\n";
            uint s = Stream(q, Encoding.ASCII.GetBytes(all)), d = QObj.qpdf_oh_get_dict(q, s); Set(q, d, "/Type", Name8(q, "/XObject")); Set(q, d, "/Subtype", Name8(q, "/Form")); Set(q, d, "/BBox", Nums(q, 0, 0, W, H));
            if (turn == 90) Set(q, d, "/Matrix", Nums(q, 0, 1, -1, 0, H, 0)); else if (turn == 180) Set(q, d, "/Matrix", Nums(q, -1, 0, 0, -1, W, H)); else if (turn == 270) Set(q, d, "/Matrix", Nums(q, 0, -1, 1, 0, 0, W)); return s;
        }
        static double[] Seen(IntPtr q, uint w) { var s = Size(q, w); int turn = Math.Max(0, IntOf(q, Key(q, Key(q, w, "/MK"), "/R"))) % 180; return turn == 90 ? new[] { s[1], s[0] } : s; }

        static void Draw(IntPtr q, uint w, string text, bool many)
        {
            var box = Seen(q, w); double W = box[0], H = box[1]; string da = Said(q, Up(q, w, "/DA")); if (da == "") da = Said(q, Key(q, Key(q, QObj.qpdf_get_root(q), "/AcroForm"), "/DA")); var word = da.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries); double size = 0; string ink = "0 g\n", font = "Arial";
            for (int i = 0; i < word.Length; i++) { if (word[i] == "Tf" && i >= 2) { double.TryParse(word[i - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out size); string f = word[i - 2].ToLowerInvariant(); font = f.Contains("cou") ? "Courier New" : f.Contains("ti") && !f.Contains("hel") ? "Times New Roman" : "Arial"; } int need = word[i] == "g" ? 1 : word[i] == "rg" ? 3 : word[i] == "k" ? 4 : 0; if (need > 0 && i >= need) ink = string.Join(" ", word.Skip(i - need).Take(need + 1)) + "\n"; }
            bool auto = size <= 0; if (auto) size = many ? 11 : Math.Max(4, Math.Min(14, H * .62)); int side = Math.Max(0, IntOf(q, Up(q, w, "/Q"))), bits = Math.Max(0, IntOf(q, Up(q, w, "/Ff"))), most = Math.Max(0, IntOf(q, Up(q, w, "/MaxLen"))); bool comb = !many && most > 0 && (bits & 0x1000000) != 0; var o = new StringBuilder(ink);
            Func<string, double, double> wide = (s, z) => { if (s.Trim() == "") return s.Length * z * .28; using (var p = Sheets.Outline(new Item { Text = s, Size = z, Font = font })) return p.GetBounds().Right; };
            if (!many && (bits & 8192) != 0) text = new string('*', text.Length); // a password box never shows what is in it
            var lines = new List<string>(); for (; ; )
            {
                lines.Clear(); foreach (string para in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')) { if (!many) { lines.Add(para); continue; } string line = ""; foreach (string t in para.Split(' ')) { string more = line == "" ? t : line + " " + t; if (line != "" && wide(more, size) > W - 6) { lines.Add(line); line = t; } else line = more; } lines.Add(line); }
                if (!many && lines.Count > 1) { string one = string.Join(" ", lines); lines.Clear(); lines.Add(one); } bool fits = many ? lines.Count * size * 1.2 <= H - 4 : comb || wide(lines[0], size) <= W - 4; if (fits || !auto || size <= 5) break; size = Math.Max(5, size * .92);
            }
            double y = many ? 3 : (H - size * 1.2) / 2; foreach (string l in lines)
            {
                if (comb) { for (int i = 0; i < l.Length && i < most; i++) Letters(o, l[i].ToString(), W / most * (i + .5) - wide(l[i].ToString(), size) / 2, y, size, font, H); }
                else Letters(o, l, side == 1 ? (W - wide(l, size)) / 2 : side == 2 ? W - 3 - wide(l, size) : 3, y, size, font, H); y += size * 1.2;
            }
            uint ap = QEdit.qpdf_oh_new_dictionary(q); Set(q, ap, "/N", Face(q, w, box, o.ToString())); Set(q, w, "/AP", ap);
        }
        static void Letters(StringBuilder o, string text, double x, double y, double size, string font, double high)
        {
            if (text.Trim() == "") return; using (var p = Sheets.Outline(new Item { Text = text, Size = size, Font = font, X = x, Y = y })) { o.Append("q 1 0 0 -1 0 " + F(high) + " cm\n"); Sheets.Trace(p, o); o.Append("Q\n"); }
        }
        // A tick for a box that came without a picture of one.
        static void Tick(IntPtr q, uint w, Field f)
        {
            var b = Seen(q, w); double s = Math.Min(b[0], b[1]), x = (b[0] - s) / 2, y = (b[1] - s) / 2; string mark = f.Kind == "radio" ? "0 G " + F(s * .45) + " w 1 J " + F(b[0] / 2) + " " + F(b[1] / 2) + " m " + F(b[0] / 2 + .01) + " " + F(b[1] / 2) + " l S\n" : "0 G " + F(s * .12) + " w 1 J 1 j " + F(x + s * .22) + " " + F(y + s * .5) + " m " + F(x + s * .42) + " " + F(y + s * .27) + " l " + F(x + s * .8) + " " + F(y + s * .76) + " l S\n";
            uint n = QEdit.qpdf_oh_new_dictionary(q); Set(q, n, "/" + f.On, Face(q, w, b, mark)); Set(q, n, "/Off", Face(q, w, b, "")); uint ap = QEdit.qpdf_oh_new_dictionary(q); Set(q, ap, "/N", n); Set(q, w, "/AP", ap);
        }

        // ---- a certificate: proves who signed, and that nothing changed since

        static X509Certificate2 Card(string file, string password, List<X509Certificate2> others)
        {
            byte[] raw; try { raw = File.ReadAllBytes(file); } catch (IOException) { throw new UserError("Stook can’t read that certificate file."); } catch (UnauthorizedAccessException) { throw new UserError("Stook can’t read that certificate file."); }
            try
            {
                var all = new X509Certificate2Collection(); all.Import(raw, password ?? "", X509KeyStorageFlags.UserKeySet); X509Certificate2 mine = null; foreach (X509Certificate2 c in all) if (mine == null && c.HasPrivateKey) mine = c; else others.Add(c);
                if (mine == null) throw new UserError("That file holds a certificate without its private key, so it can’t sign."); return mine;
            }
            catch (CryptographicException) { throw new UserError("That password doesn’t fit the certificate, or the file isn’t a certificate.", "wrong"); }
        }
        public string[] Certificate(string file, string password) { var o = new List<X509Certificate2>(); using (var c = Card(file, password, o)) return new[] { c.GetNameInfo(X509NameType.SimpleName, false), c.GetNameInfo(X509NameType.SimpleName, true), c.NotAfter.ToString("d MMMM yyyy"), DateTime.Now > c.NotAfter || DateTime.Now < c.NotBefore ? "1" : "" }; }

        public void Certify(Doc d, string file, string password, string target)
        {
            CheckAll(d); var others = new List<X509Certificate2>(); const int Room = 15000; using (var card = Card(file, password, others))
                Finish(delegate(string side)
                {
                    Change(d, side, delegate(IntPtr q)
                    {
                        uint sig = QEdit.qpdf_oh_new_dictionary(q), range = QEdit.qpdf_oh_new_array(q); QEdit.qpdf_oh_append_item(q, range, QObj.qpdf_oh_new_integer(q, 0)); foreach (long v in new[] { 9999999991, 9999999992, 9999999993 }) QEdit.qpdf_oh_append_item(q, range, QObj.qpdf_oh_new_integer(q, v));
                        Set(q, sig, "/Type", Name8(q, "/Sig")); Set(q, sig, "/Filter", Name8(q, "/Adobe.PPKLite")); Set(q, sig, "/SubFilter", Name8(q, "/adbe.pkcs7.detached")); Set(q, sig, "/ByteRange", range); Set(q, sig, "/Contents", QEdit.qpdf_oh_new_binary_string(q, new byte[Room], new UIntPtr(Room))); var now = DateTimeOffset.Now; Set(q, sig, "/M", Text8(q, "D:" + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + now.ToString("zzz", CultureInfo.InvariantCulture).Replace(":", "'") + "'")); Set(q, sig, "/Name", Text8(q, card.GetNameInfo(X509NameType.SimpleName, false))); sig = QEdit.qpdf_make_indirect_object(q, sig);
                        uint page = QObj.qpdf_get_page_n(q, UIntPtr.Zero), box = QEdit.qpdf_oh_new_dictionary(q); Set(q, box, "/Type", Name8(q, "/Annot")); Set(q, box, "/Subtype", Name8(q, "/Widget")); Set(q, box, "/FT", Name8(q, "/Sig")); Set(q, box, "/T", Text8(q, "Signature " + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture))); Set(q, box, "/V", sig); Set(q, box, "/Rect", Nums(q, 0, 0, 0, 0)); Set(q, box, "/F", QObj.qpdf_oh_new_integer(q, 132)); Set(q, box, "/P", page); box = QEdit.qpdf_make_indirect_object(q, box);
                        uint list = Key(q, page, "/Annots"); if (Type(q, list) != QObj.Array) { list = QEdit.qpdf_oh_new_array(q); Set(q, page, "/Annots", list); } QEdit.qpdf_oh_append_item(q, list, box); uint root = QObj.qpdf_get_root(q), form = Key(q, root, "/AcroForm"); if (Type(q, form) != QObj.Dict) { form = QEdit.qpdf_make_indirect_object(q, QEdit.qpdf_oh_new_dictionary(q)); Set(q, root, "/AcroForm", form); }
                        uint fields = Key(q, form, "/Fields"); if (Type(q, fields) != QObj.Array) { fields = QEdit.qpdf_oh_new_array(q); Set(q, form, "/Fields", fields); } QEdit.qpdf_oh_append_item(q, fields, box); Set(q, form, "/SigFlags", QObj.qpdf_oh_new_integer(q, 3));
                    }, true);
                    // Now the places in the file are known: fill in what is covered, then sign exactly that.
                    var b = File.ReadAllBytes(side); int at = Seek(b, "9999999991", 0), open = Seek(b, "<" + new string('0', 200), 0); if (at < 0 || open < 0) throw new UserError("Stook couldn’t add the signature. The original is untouched."); int end = open + 2 + Room * 2; if (b[end - 1] != '>') throw new UserError("Stook couldn’t add the signature. The original is untouched.");
                    int stop = Seek(b, "9999999993", at) + 10; var text = Encoding.ASCII.GetBytes((open + " " + end + " " + (b.Length - end)).PadRight(stop - at)); Buffer.BlockCopy(text, 0, b, at, text.Length); var seen = new byte[b.Length - (end - open)]; Buffer.BlockCopy(b, 0, seen, 0, open); Buffer.BlockCopy(b, end, seen, open, b.Length - end);
                    var cms = new SignedCms(new ContentInfo(seen), true); var who = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, card) { IncludeOption = X509IncludeOption.EndCertOnly, DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1") }; who.SignedAttributes.Add(new Pkcs9SigningTime()); foreach (var c in others) who.Certificates.Add(c); // nothing is looked up online
                    try { cms.ComputeSignature(who, true); } catch (CryptographicException) { throw new UserError("Windows couldn’t sign with this certificate."); } var made = cms.Encode(); if (made.Length > Room) throw new UserError("This certificate is too big for Stook."); var hex = Encoding.ASCII.GetBytes(BitConverter.ToString(made).Replace("-", "")); Buffer.BlockCopy(hex, 0, b, open + 1, hex.Length); File.WriteAllBytes(side, b);
                }, target, d.Pages, d.Password, new[] { d.Path }, false);
        }
        static int Seek(byte[] b, string what, int from) { var w = Encoding.ASCII.GetBytes(what); for (int i = from; i <= b.Length - w.Length; i++) { int k = 0; while (k < w.Length && b[i + k] == w[k]) k++; if (k == w.Length) return i; } return -1; }
    }
}
