// Aura Home: remembers when each session started and ended. Stays on this PC.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Playnite.SDK.Models;

namespace AuraHome
{
    // One line per session: game, start, end, seconds played, name. Times are UTC. A line without an end means Playnite or the PC stopped first.
    public static class Journal
    {
        public class Session { public Guid Game; public DateTime Start; public DateTime? End; public ulong Seconds; public string Name; }
        static readonly object gate = new object(); static Lines file; static readonly Dictionary<Guid, string> running = new Dictionary<Guid, string>();     // started since Playnite opened

        static string When(DateTime t) { return t.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); }
        static bool When(string s, out DateTime t) { return DateTime.TryParseExact(s, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t); }
        static Session Parse(string line)
        {
            var p = line.Split('\t'); Guid id; DateTime a, b; ulong n; if (p.Length < 5 || !Guid.TryParse(p[0], out id) || !When(p[1], out a)) return null;
            if (p[2] == "") return new Session { Game = id, Start = a, Name = p[4] }; if (!When(p[2], out b) || !ulong.TryParse(p[3], out n)) return null; return new Session { Game = id, Start = a, End = b, Seconds = n, Name = p[4] };
        }
        public static void Open(string folder) { lock (gate) { running.Clear(); file = new Lines(Path.Combine(folder, "journal.txt"), x => Parse(x) != null); } }
        public static List<Session> Read() { lock (gate) return file == null ? new List<Session>() : file.All.Select(Parse).Where(x => x != null).ToList(); }

        public static void Start(Game g)
        {
            if (g == null) return;
            lock (gate) { if (file == null) return; var line = g.Id + "\t" + When(DateTime.UtcNow) + "\t\t\t" + string.Join(" ", (g.Name ?? "").Split('\t', '\r', '\n')); running[g.Id] = line; file.All.Add(line); file.Save(); }
        }
        // A second stop for the same start finds nothing to close and is ignored.
        public static void Stop(Game g, ulong seconds)
        {
            if (g == null) return;
            lock (gate) { string line; if (file == null || !running.TryGetValue(g.Id, out line)) return; running.Remove(g.Id); int i = file.All.LastIndexOf(line); if (i < 0) return; var p = line.Split('\t'); p[2] = When(DateTime.UtcNow); p[3] = seconds.ToString(CultureInfo.InvariantCulture); file.All[i] = string.Join("\t", p); file.Save(); }
        }

        public static string SelfTest()
        {
            var o = new List<string>(); int bad = 0; Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); };
            lock (gate)
            {
                var f = file; var r = running.ToList();
                try
                {
                    var d = Verdicts.TestFolder("journal"); var p = Path.Combine(d, "journal.txt"); File.WriteAllText(p, ""); File.WriteAllText(p + ".bak", ""); var a = new Game("Game\tA"); var b = new Game("Game B");
                    Open(d); Start(a); check(File.ReadAllText(p).Contains("Game A"), "start is on disk at once"); Open(d); check(Read().Count == 1 && Read()[0].End == null, "a crash leaves an open entry");
                    Stop(a, 50); check(Read()[0].End == null, "a stop without a start changes nothing"); Start(a); Start(b); Stop(a, 3600); Stop(a, 3600); Stop(b, 60); var s = Read();
                    check(s.Count == 3 && s.Count(x => x.End != null) == 2 && s.Where(x => x.Game == a.Id).Sum(x => (long)x.Seconds) == 3600, "two stops count once, two games at a time work"); Open(d); check(Read().Count == 3 && Read()[1].Seconds == 3600, "survives a restart");
                    File.AppendAllText(p, "half a li"); Open(d); Start(b); Stop(b, 5); Open(d); check(Read().Count == 4 && File.ReadAllText(p).Contains("half a li"), "a damaged line never wipes the rest");
                    File.WriteAllBytes(p, new byte[200]); Open(d); check(Read().Count >= 3, "a ruined file falls back to the spare copy"); check(!File.Exists(p + ".tmp"), "no temporary file left behind");
                }
                finally { file = f; running.Clear(); foreach (var x in r) running[x.Key] = x.Value; }
            }
            return (bad == 0 ? "JOURNAL: all passed" : "JOURNAL: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
    }
}
