// Aura Home: the few choices the player makes on Home, kept in our own file. The library is never changed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace AuraHome
{
    // A small text file, one entry per line. Written to a temporary file first, so a crash or power cut leaves the old one whole.
    // The version before is kept as .bak and used if the file itself is unreadable.
    public class Lines
    {
        readonly string path; readonly Func<string, bool> good; public List<string> All = new List<string>(); public bool Loaded;
        public Lines(string file, Func<string, bool> isGood) { path = file; good = isGood; Loaded = Load(); }
        static List<string> Read(string p)
        {
            for (int i = 0; ; i++)
                try { if (!File.Exists(p)) return new List<string>(); using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8)) return r.ReadToEnd().Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x.Trim('\0', ' ') != "").ToList(); }
                catch (IOException) { if (i == 2) throw; Thread.Sleep(40); }
        }
        public bool Load()
        {
            try
            {
                var now = Read(path); if (!now.Any(good)) { List<string> old; try { old = Read(path + ".bak"); } catch { old = new List<string>(); } if (old.Any(good) && (now.Count > 0 || !File.Exists(path) || new FileInfo(path).Length > 0)) now = old.Concat(now).ToList(); }
                All = now.Concat(All).ToList(); return Loaded = true;                                                                       // lines we can't read are kept as they are
            }
            catch (Exception e) { Plugin.Log.Error(e, "could not read " + Path.GetFileName(path)); return false; }
        }
        // Never writes over a file that could not be read.
        public void Save()
        {
            try
            {
                if (!Loaded && !Load()) return; Directory.CreateDirectory(Path.GetDirectoryName(path)); var tmp = path + ".tmp";
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { var b = new UTF8Encoding(false).GetBytes(string.Concat(All.Select(x => x + "\r\n"))); f.Write(b, 0, b.Length); f.Flush(true); }
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true); else File.Move(tmp, path);
            }
            catch (Exception e) { Plugin.Log.Error(e, "could not save " + Path.GetFileName(path)); }
        }
    }

    public static class Verdicts
    {
        const int Days = 30; const string Never = "not-for-me", Later = "snooze", Keep = "keep", Shut = "dismissed";
        static readonly object gate = new object(); static Lines file;
        static readonly HashSet<Guid> never = new HashSet<Guid>(); static readonly Dictionary<Guid, DateTime> later = new Dictionary<Guid, DateTime>(); static readonly HashSet<string> shut = new HashSet<string>(); static Guid kept;

        // Each line: what, tab, game or message, tab, until when (snooze only).
        static bool Take(string line, bool use)
        {
            var p = line.Split('\t'); Guid id = Guid.Empty; DateTime t = DateTime.MinValue; if (p.Length < 2 || p[1] == "") return false;
            if (p[0] == Shut) { if (use) shut.Add(p[1]); return true; }
            if (p[0] != Never && p[0] != Later && p[0] != Keep || !Guid.TryParse(p[1], out id)) return false;
            if (p[0] == Later && (p.Length < 3 || !DateTime.TryParse(p[2], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t))) return false;
            if (use) { if (p[0] == Never) never.Add(id); else if (p[0] == Later) later[id] = t; else kept = id; } return true;
        }
        public static void Open(string folder) { lock (gate) { never.Clear(); later.Clear(); shut.Clear(); kept = Guid.Empty; file = new Lines(Path.Combine(folder, "choices.txt"), x => Take(x, false)); foreach (var x in file.All) Take(x, true); } }
        static void Save()
        {
            if (file == null) return;
            if (!file.Loaded) { var k = kept; if (!file.Load()) return; foreach (var x in file.All) Take(x, true); if (k != Guid.Empty) kept = k; }      // it was locked before: take in what it holds first
            var o = file.All.Where(x => !Take(x, false)).ToList(); var now = DateTime.UtcNow;
            o.AddRange(never.Select(x => Never + "\t" + x)); o.AddRange(later.Where(x => x.Value > now).Select(x => Later + "\t" + x.Key + "\t" + x.Value.ToString("o", CultureInfo.InvariantCulture))); if (kept != Guid.Empty) o.Add(Keep + "\t" + kept); o.AddRange(shut.Select(x => Shut + "\t" + x)); file.All = o; file.Save();
        }

        public static bool NotForMe(Guid id) { lock (gate) return never.Contains(id); }                                             // never offer in picks
        public static void SetNotForMe(Guid id, bool on) { lock (gate) if (on ? never.Add(id) : never.Remove(id)) Save(); }
        public static List<Guid> AllNotForMe() { lock (gate) return never.ToList(); }
        public static bool Snoozed(Guid id) { lock (gate) { DateTime t; return later.TryGetValue(id, out t) && t > DateTime.UtcNow; } }   // "Not this one": out of Pick back up for 30 days
        public static void Snooze(Guid id) { lock (gate) { later[id] = DateTime.UtcNow.AddDays(Days); if (kept == id) kept = Guid.Empty; Save(); } }
        public static void Unsnooze(Guid id) { lock (gate) if (later.Remove(id)) Save(); }
        public static Guid Kept { get { lock (gate) return kept; } set { lock (gate) { if (kept == value) return; kept = value; later.Remove(value); Save(); } } }   // "Keep this here"; empty when none
        static string One(string s) { return string.Join(" ", (s ?? "").Split(new[] { '\t', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries)); }
        public static bool Dismissed(string message) { lock (gate) return shut.Contains(One(message)); }                           // message line on Home
        public static void Dismiss(string message) { var m = One(message); lock (gate) if (m != "" && shut.Add(m)) Save(); }

        // ---- Self-test. Uses its own folder; the player's choices are put back afterwards.
        internal static void Trying(Action a)
        {
            lock (gate)
            {
                var f = file; var n = never.ToList(); var l = later.ToList(); var s = shut.ToList(); var k = kept;
                try { file = null; a(); } finally { file = f; never.Clear(); never.UnionWith(n); later.Clear(); foreach (var x in l) later[x.Key] = x.Value; shut.Clear(); shut.UnionWith(s); kept = k; }
            }
        }
        internal static string TestFolder(string name) { var d = Path.Combine(Path.GetTempPath(), "AuraSelfTest", name); Directory.CreateDirectory(d); return d; }
        public static string SelfTest()
        {
            var o = new List<string>(); int bad = 0; Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); };
            Trying(() =>
            {
                var d = TestFolder("choices"); var p = Path.Combine(d, "choices.txt"); File.WriteAllText(p, ""); File.WriteAllText(p + ".bak", ""); Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
                Open(d); SetNotForMe(a, true); Snooze(b); Kept = c; Dismiss("New World closes\t31 January"); Open(d);
                check(NotForMe(a) && Snoozed(b) && Kept == c && Dismissed("New World closes 31 January") && !NotForMe(b), "all four choices survive a restart");
                SetNotForMe(a, false); Open(d); check(!NotForMe(a) && Snoozed(b), "Undo survives a restart, the rest stays"); SetNotForMe(a, true);
                Snooze(c); check(Kept == Guid.Empty, "Not this one also ends Keep"); Kept = c; check(!Snoozed(c), "Keep also ends Not this one");
                File.AppendAllText(p, "rubbish\u0001\r\nsnooze\tnot-a-game\r\nnot-for-me\r\n"); Open(d); check(NotForMe(a) && Snoozed(b), "damaged lines: the rest still loads"); Dismiss("x"); check(File.ReadAllText(p).Contains("rubbish"), "damaged lines are kept, not wiped");
                File.WriteAllBytes(p, new byte[300]); Open(d); check(NotForMe(a) && Snoozed(b), "file full of zeros: the spare copy is used"); Dismiss("y"); Open(d); check(NotForMe(a) && Dismissed("y"), "and saving after that works");
                using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.None)) { Open(d); Dismiss("z"); } Dismiss("w"); Dismiss("v"); Open(d); check(NotForMe(a) && Dismissed("z") && Dismissed("w"), "locked file: nothing lost, saved once it is free");
                File.AppendAllText(p, Later + "\t" + a + "\t2020-01-01T00:00:00Z\r\n"); Open(d); check(!Snoozed(a), "a snooze ends"); check(!File.Exists(p + ".tmp"), "no temporary file left behind");
            });
            return (bad == 0 ? "CHOICES: all passed" : "CHOICES: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
    }
}
