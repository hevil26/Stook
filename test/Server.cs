// Test only: the same engine and screens, served to an ordinary browser on this machine. Never part of the app.
using System; using System.IO; using System.Net; using System.Threading; using System.Collections.Generic; using Stook;
class FakeHost : IHost {
  public Queue<string> Next = new Queue<string>(); public List<string> Log = new List<string>(); public bool Def, In;
  string Pop() { lock (Next) return Next.Count > 0 ? Next.Dequeue() : null; }
  public void WebToPdf(string page, string pdf) { throw new UserError("Only the real window can do this."); }
  public string[] Pick(string kind, bool many) { var p = Pop(); return p == null ? null : p.Split('|'); }
  public string PickSave(string f, string n) { lock (Log) Log.Add("save " + f + " :: " + n); var p = Pop(); return p == "@" ? Path.Combine(f, n) : p; }
  public string PickFolder(string f, string t) { return Pop(); }
  public void Reveal(string p) { lock (Log) Log.Add("reveal " + p); }
  public bool? IsDefault() { return Def; } public bool Listed() { return In; } public void SetDefault(bool on) { In = on; Def = false; } // as in Windows, being in the list doesn't make it the default
}
class T {
  static void Main(string[] a) {
    var h = new FakeHost(); var api = new Api(new Engine(a[1]), h, new Settings(a[1]), a[0], null);
    var l = new HttpListener(); l.Prefixes.Add("http://127.0.0.1:" + a[2] + "/"); l.Start(); Console.WriteLine("ready"); Console.Out.Flush();
    for (;;) { var c = l.GetContext(); ThreadPool.QueueUserWorkItem(_ => { try {
      var m = new MemoryStream(); c.Request.InputStream.CopyTo(m); var u = c.Request.RawUrl; Reply r;
      if (u == "/test/next") { lock (h.Next) { h.Next.Clear(); foreach (var s in System.Text.Encoding.UTF8.GetString(m.ToArray()).Split('\n')) h.Next.Enqueue(s); } r = new Reply { Body = new byte[0] }; }
      else if (u == "/test/log") { lock (h.Log) { r = new Reply { Body = System.Text.Encoding.UTF8.GetBytes(string.Join("\n", h.Log.ToArray())) }; h.Log.Clear(); } }
      else r = api.Handle(c.Request.HttpMethod, u, m.ToArray());
      c.Response.StatusCode = r.Status; c.Response.ContentType = r.Type; c.Response.OutputStream.Write(r.Body, 0, r.Body.Length); c.Response.Close(); } catch (Exception e) { Console.Error.WriteLine(e); } }); }
  }
}
