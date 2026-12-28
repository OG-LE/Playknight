// Aura Home: type to play, inside Playnite's own search window.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace AuraHome
{
    public class FinderContext : SearchContext
    {
        readonly IPlayniteAPI api;
        public FinderContext(IPlayniteAPI a) { api = a; Label = "Your games"; Description = "Type a game, press Enter"; Hint = "Enter plays an installed game and opens the page of any other"; Delay = 0; UseAutoSearch = false; }
        // Playnite calls this on a background thread for every change of the text.
        public override IEnumerable<SearchItem> GetSearchResults(GetSearchResultsArgs a)
        {
            try { return Finder.Items(api, a.SearchTerm); } catch (Exception e) { Plugin.Log.Error(e, "finder"); return new List<SearchItem>(); }
        }
    }

    public static class Finder
    {
        const int Most = 12;
        // Names people type that the title itself doesn't give away.
        static readonly Dictionary<string, string> Nick = "bf|battlefield;bf6|battlefield 6;r6|tom clancys rainbow six siege;r6s|tom clancys rainbow six siege;siege|tom clancys rainbow six siege;mcc|halo the master chief collection;mw2|call of duty modern warfare ii;mwii|call of duty modern warfare ii;civ|sid meiers civilization;civ6|sid meiers civilization vi;ff15|final fantasy xv;ffxv|final fantasy xv;dbx2|dragon ball xenoverse 2;dbxv2|dragon ball xenoverse 2;b4b|back 4 blood;tfd|the first descendant;supcom|supreme commander;mc|minecraft;botw|breath of the wild;gta5|grand theft auto v;tlou|the last of us;aoe|age of empires;gow|gears of war;ds|dead space"
            .Split(';').Select(x => x.Split('|')).ToDictionary(x => x[0], x => x[1]);
        internal static Action<IPlayniteAPI, Game> Play = (api, g) => api.StartGame(g.Id), Page = (api, g) => { api.MainView.SwitchToLibraryView(); api.MainView.SelectGame(g.Id); };        // replaced only by the self-test

        public static void Open(IPlayniteAPI api, string text)
        {
            // Playnite needs almost half a second to build its search window. Letters typed meanwhile join the first one.
            try { var b = Box(); if (b != null && !string.IsNullOrEmpty(text)) { b.Text += text; b.CaretIndex = b.Text.Length; return; } } catch (Exception e) { Plugin.Log.Error(e, "finder letter"); }
            try { api.MainView.OpenSearch(new FinderContext(api), text ?? ""); ToEnd(); } catch (Exception e) { Plugin.Log.Error(e, "finder did not open"); try { api.MainView.OpenSearch(text ?? ""); } catch (Exception x) { Plugin.Log.Error(x, "search did not open"); } }
        }

        // Playnite leaves the cursor in front of the text it was given, so the next letter typed would land before the first one.
        static void ToEnd()
        {
            foreach (var when in new[] { DispatcherPriority.Send, DispatcherPriority.Loaded, DispatcherPriority.ContextIdle }) Application.Current.Dispatcher.BeginInvoke(when == DispatcherPriority.Send ? DispatcherPriority.Normal : when, new Action(() => { try { var b = Box(); if (b != null && b.CaretIndex == 0 && b.SelectionLength == 0) b.CaretIndex = b.Text.Length; } catch (Exception e) { Plugin.Log.Error(e, "finder cursor"); } }));
        }
        static TextBox Box() { foreach (Window w in Application.Current.Windows) if (w.IsVisible && w.GetType().Name.Contains("Search")) { var b = First(w); if (b != null) return b; } return null; }
        static TextBox First(DependencyObject n) { var t = n as TextBox; if (t != null) return t; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(n); i++) { t = First(VisualTreeHelper.GetChild(n, i)); if (t != null) return t; } return null; }

        static readonly Dictionary<string, string> Roman = new Dictionary<string, string> { { "ii", "2" }, { "iii", "3" }, { "iv", "4" }, { "v", "5" }, { "vi", "6" }, { "vii", "7" }, { "viii", "8" }, { "ix", "9" }, { "xv", "15" }, { "xiv", "14" }, { "xvi", "16" } };
        static string[] Words(string s) { return Titles.Plain(s).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); }
        static string Digits(string w) { string d; return Roman.TryGetValue(w, out d) ? d : w; }
        static string Starts(IEnumerable<string> w) { return string.Concat(w.Select(x => char.IsDigit(x[0]) ? x : x.Substring(0, 1))); }

        // 0 no match, 1 loose, 2 clear, 3 exactly what was typed.
        static int Match(string name, string plain, string typed, string[] words)
        {
            var t = Words(name); if (t.Length == 0) return 0; var key = Titles.Key(name); var nums = t.Select(Digits).ToArray(); var joined = string.Concat(nums); var q = string.Concat(words.Select(Digits)); string nick;
            if (key == plain || key == string.Join(" ", words)) return 3; if (Nick.TryGetValue(typed, out nick)) { if (key == nick) return 3; if (key.StartsWith(nick)) return 2; }
            var ini = new[] { Starts(t), Starts(nums), Starts(Words(key)), Starts(Words(key).Select(Digits)) }; if (typed.Length > 1 && ini.Contains(typed)) return 3;
            if (joined.StartsWith(q) || string.Concat(t).StartsWith(typed)) return 2; if (words.All(w => t.Any(x => x.StartsWith(w)) || nums.Contains(Digits(w)))) return 2;
            if (typed.Length > 1 && ini.Any(x => x.StartsWith(typed))) return 1; if (typed.Length > 2 && (ini.Any(x => x.Contains(typed)) || words.All(w => string.Concat(t).Contains(w)))) return 1;
            return typed.Length > 4 && words.All(w => w.Length < 4 ? t.Any(x => x.StartsWith(w)) : t.Any(x => Near(w, x))) ? 1 : 0;
        }
        // One slip: a wrong, missing, extra or swapped letter, also while the word is still being typed.
        static bool Near(string a, string b)
        {
            if (b.Length < a.Length - 1) return false; int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++; if (i >= a.Length - 1) return true; if (i == 0 || i >= b.Length) return false;
            Func<int, int, bool> rest = (x, y) => a.Length - x <= b.Length - y && string.CompareOrdinal(a, x, b, y, a.Length - x) == 0; return rest(i + 1, i + 1) || rest(i + 1, i) || rest(i, i + 1) || i + 1 < b.Length && a[i] == b[i + 1] && a[i + 1] == b[i] && rest(i + 2, i + 2);
        }
        public static List<Game> Find(IEnumerable<Game> all, string text)
        {
            var words = Words(text); var typed = string.Concat(words); var plain = string.Join(" ", words); var games = all.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name));
            if (typed == "") return new List<Game>();                                                                       // nothing typed, nothing to start by accident
            return games.Select(g => new { g, m = Match(g.Name, plain, typed, words) }).Where(x => x.m > 0).OrderByDescending(x => x.m).ThenByDescending(x => x.g.IsInstalled).ThenByDescending(x => Titles.Plain(x.g.Name).StartsWith(plain)).ThenByDescending(x => x.g.Playtime).ThenBy(x => x.g.Name.Length).ThenBy(x => x.g.Name).Take(Most).Select(x => x.g).ToList();
        }
        // Asked only when nothing visible fits: games Aura Tidy put away, so an owned game is never denied. No copies, add-ons or tests, and nothing the player hid.
        static List<SearchItem> Away(IPlayniteAPI api, List<Game> all, string text)
        {
            var o = new List<SearchItem>(); var words = Words(text); var typed = string.Concat(words); var plain = string.Join(" ", words); if (typed == "") return o; var past = LifeStory.Past(api); var seen = new HashSet<string>(all.Where(g => !g.Hidden && !string.IsNullOrEmpty(g.Name)).Select(g => LifeStory.Same(g.Name)));
            foreach (var x in all.Where(g => past.ContainsKey(g.Id) && !seen.Contains(past[g.Id]) && !seen.Contains(LifeStory.Same(g.Name)) && !LifeStory.Test.IsMatch(Titles.Plain(g.Name))).Select(g => new { g, m = Match(g.Name, plain, typed, words) }).Where(x => x.m > 1).OrderByDescending(x => x.m).ThenByDescending(x => x.g.Playtime).ThenBy(x => x.g.Name.Length).GroupBy(x => past[x.g.Id]).Select(x => x.First().g))
            {
                var c = Aura.Closed.Find(x); bool console = (x.GameId ?? "").StartsWith("CONSOLE_", StringComparison.Ordinal); string say; SearchItemAction go;
                if (!console && c != null && c.Gone && c.Checked) { say = c.Words + ". Tucked away."; go = new SearchItemAction("Show closed games", () => ShowAway(api)); }
                else if (console) { say = "On your Xbox list, hidden here because it is a console game."; go = null; } else continue;
                o.Add(new SearchItem(x.Name, go, HomeView.PathOf(api, x.CoverImage)) { Description = say }); if (o.Count == 3) break;
            }
            return o;
        }
        // Aura Tidy's own window, opened once the search window is gone.
        internal static Action<IPlayniteAPI> ShowAway = api => Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => Ui.Try(() => { var tidy = api.Addons.Plugins.FirstOrDefault(p => p.Id == new Guid("4b1f7c52-8a0e-4c53-9a7e-2d1c5f7a90be")); var m = tidy == null ? null : tidy.GetType().GetMethod("ShowTucked", Type.EmptyTypes); if (m != null) m.Invoke(tidy, null); })));
        internal static List<SearchItem> Items(IPlayniteAPI api, string text)
        {
            var all = api.Database.Games.ToList(); var found = Find(all, text); var o = new List<SearchItem>();
            foreach (var x in found)
            {
                var g = x; var bits = new List<string> { g.IsInstalled ? Ready.Note(g) ?? "Installed" : "Not installed" }; var played = HomeView.Played(g.Playtime); if (played != "") bits.Add(played); bits.Add(g.LastActivity != null ? "Last played " + HomeView.Ago(g.LastActivity.Value) : Aura.PlayRecord.None(g));
                var i = new SearchItem(g.Name, new SearchItemAction(g.IsInstalled ? "Play" : "Open page", () => Ui.Try(() => { var now = api.Database.Games.Get(g.Id); if (now == null) return; if (now.IsInstalled) Play(api, now); else Page(api, now); })), HomeView.PathOf(api, g.CoverImage)) { Description = string.Join("   \u00B7   ", bits) };
                if (g.IsInstalled) i.SecondaryAction = new SearchItemAction("Open page", () => Ui.Try(() => Page(api, g))); o.Add(i);
            }
            if (o.Count == 0) o.AddRange(Away(api, all, text)); var t = (text ?? "").Trim(); if (o.Count == 0 && t != "") { o.Add(new SearchItem("No game called " + (t.Length > 40 ? t.Substring(0, 40) + "\u2026" : t), new SearchItemAction("Clear", () => Open(api, ""))) { Description = "Press Enter to clear and try again" }); }
            return o;
        }

        // ---- Self-test: prints what a few searches find and which action Enter runs. Starts nothing.
        public static string SelfTest(IPlayniteAPI api)
        {
            var o = new List<string>(); int bad = 0; Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); }; var all = api.Database.Games.ToList(); Func<string, List<string>> names = q => Find(all, q).Select(g => Titles.Key(g.Name)).ToList();
            foreach (var p in "bf6|battlefield 6;bf|battlefield 6;poe2|path of exile 2;mcc|halo the master chief collection;r6|tom clancys rainbow six siege;doom|doom eternal;valhiem|valheim;eldne|elden ring;civ|sid meiers civilization vi;re2|resident evil 2;halo inf|halo infinite;mw2|call of duty modern warfare ii;ark|ark survival ascended;A|apex legends".Split(';').Select(x => x.Split('|'))) { var n = names(p[0]); check(n.Count > 0 && n[0] == p[1], p[0] + " -> " + string.Join("; ", n.Take(4))); }
            var w = names("wars"); check(w.Contains("halo wars") && w.Contains("halo wars 2"), "wars -> " + string.Join("; ", w)); check(names("ds2").Count == 0 && Items(api, "ds2")[0].Name == "No game called ds2", "ds2 -> " + Items(api, "ds2")[0].Name);
            var hidden = all.Where(g => g.Hidden && !string.IsNullOrEmpty(g.Name)).ToList(); check(hidden.All(g => !Find(all, g.Name).Any(x => x.Hidden)), hidden.Count + " hidden games never show"); check(Items(api, "").Count == 0, "nothing typed: Enter has nothing to start"); check(new[] { null, "", "   ", "\u00E9\u00DF\u4E2D", new string('x', 5000), "\\[(*" }.All(q => Items(api, q) != null), "odd text is fine");
            var play = Play; var page = Page; try { string did = null; Play = (a, g) => did = "play " + g.Name; Page = (a, g) => did = "page " + g.Name; Items(api, "bf6")[0].PrimaryAction.Action(); check(did == "play Battlefield 6" || did != null && did.StartsWith("play Battlefield"), "Enter on bf6: " + did); Items(api, "poe2")[0].PrimaryAction.Action(); check(did == "page Path of Exile 2", "Enter on poe2: " + did); } finally { Play = play; Page = page; }
            Func<string, string> tell = q => string.Join("; ", Items(api, q).Select(i => i.Name + " / " + i.Description)); var show = ShowAway; try { int opened = 0; ShowAway = a => opened++; var hg = Items(api, "highguard"); if (hg.Count == 1 && !hg[0].Name.StartsWith("No game")) hg[0].PrimaryAction.Action(); check(opened == 1 && hg[0].Name == "Highguard" && hg[0].Description == "Servers closed on " + Aura.Closing.Day(new DateTime(2026, 3, 12)) + ". Tucked away.", "highguard -> " + tell("highguard")); var tf = Items(api, "titanfall 2"); check(tf[0].PrimaryAction == null && tf[0].Name == "Titanfall 2" && tf[0].Description == "On your Xbox list, hidden here because it is a console game.", "titanfall 2 -> " + tell("titanfall 2")); } finally { ShowAway = show; }
            foreach (var q in new[] { "destiny", "fifa", "playtest", "wallpaper engine", "public test realm", "zzzz" }) o.Add("look  " + q + " -> " + tell(q)); check(Items(api, "destiny").All(i => !i.Description.Contains("console")), "a visible match comes alone"); check(Items(api, "fifa").Count <= 3 && Items(api, "public test realm")[0].Name.StartsWith("No game") && Items(api, "zzzz").Count == 1, "at most 3, never tests");
            var c = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) Items(api, "titanfall"); o.Add("a search among the hidden ones takes about " + c.ElapsedMilliseconds / 20.0 + " ms"); c = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) Items(api, "halo"); o.Add("one search takes about " + c.ElapsedMilliseconds / 20.0 + " ms"); return (bad == 0 ? "FINDER: all passed" : "FINDER: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
        public static string Try(IPlayniteAPI api) { api.MainView.UIDispatcher.BeginInvoke(new Action(() => Open(api, "wars"))); return "opening"; }
        public static string Cursor() { var b = Box(); return b == null ? "no search window" : "cursor at " + b.CaretIndex + " of \"" + b.Text + "\""; }
        // Presses Enter in the open search window. Only used on the test benches, on a game that isn't installed.
        public static string PressEnter() { var b = Box(); if (b == null) return "no search window"; foreach (var ev in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent, Keyboard.PreviewKeyUpEvent, Keyboard.KeyUpEvent }) { var at = PresentationSource.FromVisual(b); if (at == null) break; b.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, at, 0, Key.Return) { RoutedEvent = ev }); } return "Enter pressed"; }
        public static string Letters(IPlayniteAPI api) { api.MainView.UIDispatcher.BeginInvoke(new Action(() => { Open(api, "b"); Open(api, "f"); Open(api, "6"); })); return "typed b, f, 6"; }
        public static string TypeMore() { var b = Box(); if (b == null) return "no search window"; b.Text = "poe"; b.Text = "bf6"; return "typed bf6"; }
        public static string TryAway(IPlayniteAPI api) { api.MainView.UIDispatcher.BeginInvoke(new Action(() => Open(api, "highguard"))); return "opening"; }
        public static string TryConsole(IPlayniteAPI api) { api.MainView.UIDispatcher.BeginInvoke(new Action(() => Open(api, "titanfall 2"))); return "opening"; }
        public static string TryNone(IPlayniteAPI api) { api.MainView.UIDispatcher.BeginInvoke(new Action(() => Open(api, "ds2"))); return "opening"; }
    }
}
