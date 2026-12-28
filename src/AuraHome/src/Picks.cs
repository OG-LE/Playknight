// Aura Home: chooses games for "What should I play?".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace AuraHome
{
    public class Mood { public string Name; public char Mark; public string[] Strong, Weak, Never; }

    // One spelling per game: "Halo Wars: Definitive Edition" and "HALO WARS" are both "halo wars".
    public static class Titles
    {
        static readonly Regex Tail = new Regex(@"( (definitive|complete|enhanced|anniversary|game of the year|goty|voidheart|full bloom|juggernaut|windows|windows 10|standard|deluxe|ultimate|gold|remastered)( edition)?| edition| 20 year celebration| for windows( 10)?)+$");
        public static string Plain(string s) { return Regex.Replace(Regex.Replace((s ?? "").ToLowerInvariant(), "[\u2122\u00AE\u00A9'\u2019]", ""), "[^\\p{L}\\p{Nd}]+", " ").Trim(); }
        public static string Key(string s) { var p = Plain(s); var k = Tail.Replace(p, ""); return k == "" ? p : k; }
    }

    // Known games use the table below; anything else is judged from its genres, features and description. No outside lookups.
    public static class Picks
    {
        const string Friends = "To play with friends";
        public static readonly string[] Times = { "Under an hour", "An hour or two", "All evening" };
        static string[] L(string s) { return s.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); }
        public static readonly Mood[] Moods =
        {
            new Mood { Name = "Surprise me", Mark = '*', Strong = L(""), Weak = L(""), Never = L("") },
            new Mood { Name = "Action", Mark = 'A', Strong = L("shooter|fighting|hack and slash|beat 'em up|racing|arcade|battle royale|fps"), Weak = L("action|combat|sport"), Never = L("") },
            new Mood { Name = "To relax", Mark = 'R', Strong = L("casual|puzzle|simulator|simulation|farming|family friendly|card & board|music|cozy|city builder|city-builder|relaxing"), Weak = L("sandbox|building|explor"), Never = L("shooter|fighting|horror|battle royale|zombie|surviv|rpg|role-playing|massively multiplayer|combat|war |souls") },
            new Mood { Name = "A big story", Mark = 'S', Strong = L("role-playing|rpg|visual novel|point-and-click|story|narrative"), Weak = L("adventure|journey|explore"), Never = L("battle royale|racing|sport|massively multiplayer|mmo|survival") },
            new Mood { Name = "To think", Mark = 'T', Strong = L("strategy|puzzle|turn-based|real time strategy|city builder|city-builder|quiz"), Weak = L("simulat|management|build|craft"), Never = L("racing|battle royale|shooter") },
            new Mood { Name = Friends, Mark = 'F', Strong = L("co-op|cooperative|co-operative|massively multiplayer|split screen"), Weak = L("multiplayer|pvp|party|squad"), Never = L("") }
        };

        // title = how long a good sitting is (1 under an hour, 2 an hour or two, 3 all evening) = moods.
        // A action, R relax, S story, T think, F friends. Capital: made for it. Small: works for it.
        const string Known = @"
age of empires=23=Tf|age of empires iii=23=Tf|age of empires iv=23=Tf|apex legends=12=AF|ark survival ascended=23=Fa|ark survival evolved=23=Fa|ark survival of the fittest=2=Af
armored core vi fires of rubicon=12=As|avowed=23=Sa|back 4 blood=12=AF|batman telltale series season 2 enemy within=12=S|battlefield 6=12=AF|black myth wukong=23=As|borderlands 4=23=AFs
call of duty=12=Af|call of duty modern warfare ii=12=AF|century age of ashes=12=Af|cities skylines=23=RT|code vein=23=Sa|dead space=23=SA|delta force=12=AF|destiny 2=123=AF|dirt 5=12=ARf|disney speedstorm=12=Raf
doom 64=12=A|doom eternal=12=As|doomblade=12=A|dragon ball xenoverse 2=12=Afs|elden ring=23=SA|enshrouded=23=Far|fall guys=12=RFa|fallout 4=23=Sa|farlight 84=12=Af|final fantasy xv=23=Sa|fortnite=12=AF
forza horizon 3=12=RAf|forza horizon 4=12=RAf|forza horizon 5=12=RAf|forza motorsport=12=Ra|gears of war 4=12=AFs|grounded=23=Frs|halo infinite=12=AFs|halo wars=12=Tf|halo wars 2=12=Tf|halo campaign evolved=12=ASf
halo the master chief collection=12=AFS|hell is us=23=Sat|hell let loose=2=Aft|helldivers 2=12=AF|hi fi rush=12=Asr|high on life=12=As|hollow knight=23=As|injustice 2=12=Asf|jurassic world evolution 2=23=RT|killer instinct=12=Af
lies of p=23=SA|lords of the fallen=23=As|lost ark=23=Fa|marvel rivals=12=AF|marvel vs capcom infinite=12=Af|mechwarrior 5 mercenaries=23=Aft|metro last light=12=SA|minecraft dungeons=12=RFa|mortal kombat 11=12=Asf|naraka bladepoint=12=Af
new world aeternum=23=Fa|no mans sky=23=Rf|opus echo of starsong=12=SR|ori and the blind forest=12=Sra|ori and the will of the wisps=12=Sra|palworld=23=Fr|paradise killer=23=STr|party animals=12=RFa|path of exile 2=23=Af
pathfinder wrath of the righteous=23=ST|phasmophobia=12=Ft|project playtime=12=Fa|remnant from the ashes=23=AF|resident evil 2=23=SA|resident evil 3=23=SA|resident evil 7 biohazard=23=SA|rise of the tomb raider=23=SAt
risk global domination=12=TRf|shadow of the tomb raider=23=SAt|sid meiers civilization vi=23=Tr|splitgate=12=Af|splitgate arena reloaded=12=Af|starfield=23=Sa|state of decay 2=23=Fa|strange brigade=12=AF|supreme commander 2=23=T
the elder scrolls online=23=F|the finals=12=AF|the first descendant=12=Af|the walking dead=12=S|throne and liberty=23=Fa|tom clancys rainbow six siege=12=AF|tomb raider=23=SAt|valheim=23=Fr|warframe=12=Af|we happy few=23=S
where winds meet=23=ASf|wreckfest=12=ARf|you suck at parking=12=Rt";
        static readonly Dictionary<string, string[]> table = Known.Split(new[] { '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=')).ToDictionary(x => x[0], x => x);
        static string[] Row(Game g) { string[] r; return table.TryGetValue(Titles.Key(g.Name), out r) ? r : null; }

        static readonly string[] Short = L("shooter|fighting|racing|arcade|sport|battle royale|puzzle|casual|platform|card & board|pinball|music|roguelike|roguelite"), Long = L("role-playing|rpg|strategy|simulation|simulator|massively multiplayer|open world|open-world|survival|adventure|turn-based");
        static readonly Regex Trial = new Regex(@"\b(beta|playtest|final test|demo|test server|dedicated server|aimlabs|aim lab|wallpaper engine)\b", RegexOptions.IgnoreCase);
        static string Clean(string s) { return s.ToLowerInvariant().Replace("multi-player", "multiplayer"); }
        // Store features ("Family Sharing", "Cross-Platform Multiplayer") only say something about playing with friends.
        static List<string> Labels(Game g, bool features) { var o = new List<string>(); if (g.Genres != null) o.AddRange(g.Genres.Select(x => x.Name)); if (g.Tags != null) o.AddRange(g.Tags.Select(x => x.Name)); if (features && g.Features != null) o.AddRange(g.Features.Select(x => x.Name)); return o.Where(x => x != null).ToList(); }
        static string About(Game g) { var s = Regex.Replace(g.Description ?? "", "<[^>]+>", " "); return " " + Clean(s.Length > 700 ? s.Substring(0, 700) : s); }
        static int Hits(List<string> labels, string[] words) { return labels.Count(l => words.Any(w => Clean(l).Contains(w))); }
        static int Said(string about, string[] words) { return words.Count(w => about.Contains(" " + w)); }

        // 0 means it doesn't suit the mood; 3 or more means it was made for it.
        public static double Fit(Game g, Mood m)
        {
            if (m.Strong.Length == 0) return 1;
            var r = Row(g); if (r != null) return r[2].IndexOf(m.Mark) >= 0 ? 3 : r[2].IndexOf(char.ToLowerInvariant(m.Mark)) >= 0 ? 1.5 : 0;
            var l = Labels(g, true); if (Hits(l, m.Never) > 0) return 0; if (m.Name != Friends) l = Labels(g, false);
            var a = About(g); return 2 * Math.Min(2, Hits(l, m.Strong)) + Math.Min(1, Hits(l, m.Weak)) + Math.Min(1.5, 0.75 * Said(a, m.Strong)) - 3 * Math.Min(1, Said(a, m.Never));
        }
        // Null means it doesn't fit in the time at all.
        static double? TimeFit(Game g, int time)
        {
            var r = Row(g); if (r != null) return r[1].IndexOf((char)('1' + time)) >= 0 ? 1.5 : time == 0 ? (double?)null : -1.5;
            var l = Labels(g, false); double s = Math.Min(2, Hits(l, Short)), b = Math.Min(2, Hits(l, Long)); if (time == 0 && b > 0 && s < 2) return null;
            return time == 0 ? s - b : time == 2 ? b - 0.5 * s : 0;
        }
        static bool New(Game g) { return g.Playtime == 0 && g.LastActivity == null; }
        static double Idle(Game g) { return g.LastActivity == null ? 9999 : (DateTime.Now - g.LastActivity.Value).TotalDays; }
        internal static Func<Game, bool> Gone = g => { var c = Aura.Closed.Find(g); return c != null && c.Gone; };          // replaced only by the self-test

        static readonly Dictionary<Guid, long> shown = new Dictionary<Guid, long>(); static long turn;                                  // which roll each game last came up in
        public static List<Guid> Choose(List<Game> all, int time, string mood, HashSet<Guid> seen, Random dice)
        {
            var m = Moods.FirstOrDefault(x => x.Name == mood) ?? Moods[0]; bool any = m.Strong.Length == 0;
            // The game played last is already the big one at the top of Home.
            var top = all.Where(g => g.IsInstalled && g.LastActivity != null).OrderByDescending(g => g.LastActivity).FirstOrDefault();
            // How much of this player's time went into each genre. One huge game counts for 200 hours at most.
            var hours = new Dictionary<string, double>(); foreach (var g in all) foreach (var n in Labels(g, false).Distinct()) { double v; hours.TryGetValue(n, out v); hours[n] = v + Math.Min(200, g.Playtime / 3600.0); }
            double most = Math.Max(1, hours.Values.DefaultIfEmpty(1).Max());
            Func<Game, double> taste = g => { var l = Labels(g, false).Distinct().ToList(); return l.Count == 0 ? 0.3 : l.Average(n => hours[n]) / most; };
            var fits = all.Where(g => !string.IsNullOrEmpty(g.Name) && g != top && !g.Hidden && !Trial.IsMatch(g.Name) && !Verdicts.NotForMe(g.Id) && !Gone(g))
                .Select(g => new { g, fit = Fit(g, m), when = TimeFit(g, time) }).Where(x => x.fit >= 1 && x.when != null)
                .Select(x => new { x.g, score = x.fit + x.when.Value + taste(x.g) + 0.35 * Math.Log10(1 + x.g.Playtime / 3600.0) + (New(x.g) ? 0.7 : 0) + Handy(x.g, time) - (Idle(x.g) < 7 ? 3 : Idle(x.g) < 21 ? 1.5 : 0) + dice.NextDouble() * (any ? 5 : 3) })
                // Under an hour, a long download is most of the hour: everything installed comes first, then the smallest downloads, then those of unknown size.
                .OrderBy(x => time == 0 ? Wait(x.g) : 0).ThenByDescending(x => x.score).ToList();
            var got = fits.Where(x => !seen.Contains(x.g.Id)).Take(3).ToList();
            if (got.Count < 3)                                                                                                        // been through them all: fill up with the ones shown longest ago and start again
            {
                var have = new HashSet<Guid>(got.Select(x => x.g.Id)); Func<Guid, long> when = id => { long n; return shown.TryGetValue(id, out n) ? n : 0; };
                seen.Clear(); got.AddRange(fits.Where(x => !have.Contains(x.g.Id)).OrderBy(x => when(x.g.Id)).Take(3 - got.Count).ToList());
            }
            turn++; foreach (var x in got) shown[x.g.Id] = turn;
            return got.OrderByDescending(x => x.g.IsInstalled).ThenBy(x => time == 0 ? Wait(x.g) : 0).ThenByDescending(x => x.score).Select(x => x.g.Id).ToList();
        }
        static double Wait(Game g) { return g.IsInstalled ? 0 : g.InstallSize > 0 ? g.InstallSize.Value : double.MaxValue; }
        // Ready to go counts for more when there is little time, and so does a big download.
        static double Handy(Game g, int time)
        {
            if (g.IsInstalled) return (time == 0 ? 2.5 : 1) - (Ready.Note(g) == null ? 0 : time == 0 ? 2 : 0.5);
            return time == 2 ? 0 : -(time == 0 ? 1.0 : 0.4) * (g.InstallSize > 0 ? Math.Min(1.5, g.InstallSize.Value / 80e9) : 0.6);
        }

        static string A(string size) { return (size[0] == '8' || size.StartsWith("11 ") || size.StartsWith("18 ") ? "an " : "a ") + size; }
        // The whole line under a pick, ready to show: "Never started, takes 155 GB."
        public static string Why(Game g, int time, string mood)
        {
            var played = HomeView.Hours(g.Playtime); var size = g.InstallSize > 0 ? Sizes.Text((long)g.InstallSize.Value) : null; var note = Ready.Note(g);
            var ago = g.LastActivity == null ? null : "last played " + HomeView.Ago(g.LastActivity.Value);
            string s = New(g) ? (Aura.PlayRecord.Known(g) ? "Never started" : "No play record") : played != "" ? played + " in" : g.Playtime > 0 ? "Barely started" : "No hours recorded";
            if (ago != null) s += ", " + ago;
            if (!g.IsInstalled) s += size != null ? ", takes " + size : ", not installed";
            else if (note != null) s += ", needs " + (note.IndexOf(',') > 0 ? A(note.Substring(note.IndexOf(',') + 1).Trim()) + " update" : "an update") + " first";
            else s += size != null ? ", ready to play (" + size + ")" : ", ready to play";
            var c = Aura.Closed.Find(g); if (c != null && !c.Gone) s += ", closes on " + HomeView.Day(c.Date);
            return s + ".";
        }

        // ---- Self-test: reads the library, changes nothing.
        public static string SelfTest(IPlayniteAPI api)
        {
            var all = api.Database.Games.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name)).ToList(); var o = new List<string>(); int bad = 0; var dice = new Random(7); var keep = Gone;
            Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); };
            var dead = new HashSet<string>(L("crucible|paragon the overprime final test|highguard|kartrider drift|super people|ironsight|gigantic closed beta|bleeding edge beta"));
            try
            {
                Gone = g => keep(g) || dead.Contains(Titles.Plain(g.Name)); var names = all.ToDictionary(g => g.Id, g => Titles.Key(g.Name)); var hits = new Dictionary<string, HashSet<string>>(); int rolls = 0, few = 0;
                for (int t = 0; t < 3; t++) foreach (var m in Moods)
                {
                    var set = new HashSet<string>(); var seen = new HashSet<Guid>();
                    for (int i = 0; i < 200; i++)
                    {
                        if (i % 2 == 0) seen.Clear();                                                                               // half first rolls, half "Three more"
                        var p = Choose(all, t, m.Name, seen, dice); rolls++; if (p.Count < 3 || p.Distinct().Count() != p.Count) few++; foreach (var id in p) { seen.Add(id); set.Add(names[id]); }
                    }
                    hits[t + m.Name] = set;
                }
                Func<string, int, string, bool> came = (n, t, m) => hits[t + m].Contains(n); Func<string, string, bool> anyTime = (n, m) => came(n, 0, m) || came(n, 1, m) || came(n, 2, m);
                check(few == 0, rolls + " rolls, each with three different games");
                foreach (var n in L("sid meiers civilization vi|supreme commander 2|path of exile 2")) check(Moods.All(m => !came(n, 0, m.Name)), "under an hour, never " + n);
                foreach (var n in L("destiny 2|warframe")) check(!anyTime(n, "A big story"), "a big story, never " + n);
                check(!anyTime("doomblade", "To relax"), "to relax, never doomblade");
                check(!hits.Values.Any(s => s.Overlaps(dead)), "closed games never" + (all.Any(g => dead.Contains(Titles.Plain(g.Name)) && keep(g)) ? "" : " (closed list is still empty, names came from the test)"));
                foreach (var n in L("halo infinite|helldivers 2|valheim")) check(anyTime(n, Friends), "friends, offers " + n + " (" + string.Join(", ", Times.Where((x, t) => came(n, t, Friends))) + ")");
                int longest = 0, less = 0, early = 0; for (int t = 0; t < 3; t++) foreach (var m in Moods)
                {
                    var seen = new HashSet<Guid>(); var last = new Dictionary<Guid, int>(); for (int i = 1; i <= 200; i++)
                    {
                        var p = Choose(all, t, m.Name, seen, dice); longest++; if (p.Distinct().Count() < 3) less++;
                        if (i > 100) { var again = p.Where(x => last[x] == i - 1).ToList(); if (again.Count > Math.Max(0, 6 - last.Count)) early++; }    // one shown a moment ago only when there is nothing else
                        foreach (var id in p) { seen.Add(id); last[id] = i; }
                    }
                }
                check(less == 0, longest + " rolls of Three more in unbroken series: always three games"); check(early <= longest / 50, "a game from the roll before comes back only when little else fits (" + early + " of " + longest / 2 + ")");
                foreach (var m in Moods) Rerolls(all, m, dice, check);
                var here = System.Threading.Thread.CurrentThread.CurrentCulture; var day = new DateTime(2027, 1, 31); string us, uk; try { System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US"); us = HomeView.Day(day); System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-GB"); uk = HomeView.Day(day); } finally { System.Threading.Thread.CurrentThread.CurrentCulture = here; }
                check(us == "January 31" && uk == "31 January", "dates: US " + us + ", UK " + uk + ", this PC " + HomeView.Day(day) + " (" + here.Name + ")"); foreach (var g in all.Where(g => { var c = Aura.Closed.Find(g); return c != null && !c.Gone; })) check(Why(g, 1, "Action").Contains("closes on " + HomeView.Day(Aura.Closed.Find(g).Date)), g.Name + ": " + Why(g, 1, "Action"));
                var off = all.Where(g => g.Playtime >= 3600 && !Why(g, 1, "Action").StartsWith(Math.Round(g.Playtime / 3600.0).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " hour")).ToList(); check(off.Count == 0, "hours are the same as on Home, " + all.Where(g => Titles.Key(g.Name) == "fortnite").Select(g => "Fortnite " + HomeView.Hours(g.Playtime)).FirstOrDefault());
                var poor = all.Where(g => !Regex.IsMatch(Why(g, 1, "Action"), "hour|minutes in|Never started|No play record|Barely started|No hours recorded")).ToList(); check(poor.Count == 0, "every reason has hours or Never started");
                var shy = all.Where(g => g.InstallSize > 0 && Ready.Note(g) == null && !Why(g, 1, "Action").Contains(Sizes.Text((long)g.InstallSize.Value))).ToList(); check(shy.Count == 0, "size is shown when known (" + all.Count(g => g.InstallSize > 0) + " games)");
                var not = all.First(g => Titles.Key(g.Name) == "halo infinite"); Verdicts.Trying(() =>
                {
                    Verdicts.SetNotForMe(not.Id, true); bool seenIt = false; for (int i = 0; i < 200; i++) seenIt |= Choose(all, 1, Friends, new HashSet<Guid>(), dice).Contains(not.Id); check(!seenIt, "Not for me: gone for 200 rolls");
                    Verdicts.SetNotForMe(not.Id, false); for (int i = 0; i < 200; i++) seenIt |= Choose(all, 1, Friends, new HashSet<Guid>(), dice).Contains(not.Id); check(seenIt, "Not for me: Undo brings it back");
                });
                o.Add("not in the table, judged by genre: " + string.Join("; ", all.Where(g => Row(g) == null).Select(g => g.Name)));
                var have = new HashSet<string>(all.Select(g => Titles.Key(g.Name))); o.Add("in the table, not in the library: " + string.Join("; ", table.Keys.Where(k => !have.Contains(k))));
            }
            finally { Gone = keep; }
            return (bad == 0 ? "PICKS: all passed" : "PICKS: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
        // Rolls under an hour again and again, twice through everything that fits, and checks the order from the outside.
        static void Rerolls(List<Game> all, Mood m, Random dice, Action<bool, string> check)
        {
            var seen = new HashSet<Guid>(); var shown = new HashSet<Guid>(); var log = new List<string>(); int wrong = 0, rolls = 0; var byId = all.ToDictionary(g => g.Id); HashSet<Guid> fits = null; const double Long = 20.0 * (1L << 30);
            // What fits, found without the order being tested: roll until nothing new turns up.
            fits = new HashSet<Guid>(); for (int i = 0, calm = 0; calm < 80; i++, calm++) foreach (var id in Choose(all, 0, m.Name, seen, dice)) { seen.Add(id); if (fits.Add(id)) calm = 0; }
            int home = fits.Count(i => byId[i].IsInstalled); seen.Clear();
            for (int round = 0; round < 50; round++)
            {
                shown.Clear(); seen.Clear(); log.Clear(); rolls = 0;
                while (shown.Count < fits.Count && rolls++ < 60)
                {
                    var p = Choose(all, 0, m.Name, seen, dice); var fresh = p.Where(i => !shown.Contains(i)).ToList(); var left = fits.Where(i => !shown.Contains(i) && !p.Contains(i)).Select(i => byId[i]).ToList();
                    if (fresh.Count < 3 && left.Count > 0) wrong++;
                    foreach (var g in fresh.Select(i => byId[i]).Where(g => !g.IsInstalled))
                    {
                        double n = g.InstallSize > 0 ? g.InstallSize.Value : 0; if (left.Any(x => x.IsInstalled)) wrong++;
                        if (n > 0 ? left.Any(x => x.InstallSize > 0 && x.InstallSize.Value < n) : left.Any(x => x.InstallSize > 0)) wrong++;
                        if (n > Long && left.Any(x => x.IsInstalled || x.InstallSize > 0 && x.InstallSize.Value < n)) wrong++;
                    }
                    foreach (var i in p) { seen.Add(i); shown.Add(i); } log.Add(string.Join(", ", p.Select(i => { var g = byId[i]; return g.Name + " [" + (g.IsInstalled ? "here" : g.InstallSize > 0 ? Sizes.Text((long)g.InstallSize.Value) : "?") + "]"; })));
                }
            }
            check(wrong == 0 && shown.Count == fits.Count, "under an hour, " + m.Name + ": 50 series of " + rolls + " rolls, " + home + " installed first, then " + (fits.Count - home) + " downloads, smallest first\r\n          " + string.Join("\r\n          ", log.Take(5)));
        }
        // Three picks with their reasons for every mood and time, to read through by eye.
        public static string Examples(IPlayniteAPI api)
        {
            var all = api.Database.Games.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name)).ToList(); var dice = new Random(3); var o = new List<string>();
            for (int t = 0; t < 3; t++) foreach (var m in Moods) { o.Add("[" + Times[t] + " / " + m.Name + "]"); foreach (var id in Choose(all, t, m.Name, new HashSet<Guid>(), dice)) { var g = all.First(x => x.Id == id); o.Add("    " + g.Name + ": " + Why(g, t, m.Name)); } }
            return "\r\n" + string.Join("\r\n", o);
        }
    }
}
