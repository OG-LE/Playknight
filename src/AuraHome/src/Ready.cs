// Aura Home: is an installed Steam game waiting for an update? Reads local files only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace AuraHome
{
    // Reads Steam's own notes about an installed game (appmanifest_*.acf). Only the asked-for values are ever kept:
    // everything else, such as the account the game belongs to, is skipped letter by letter.
    public static class Manifest
    {
        public static Dictionary<string, string> Read(string path, params string[] want)
        {
            try
            {
                var o = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var info = new FileInfo(path); if (!info.Exists || info.Length > 4 << 20) return null; int depth = 0, c; string key = null; bool top = false;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8))
                    while ((c = r.Read()) >= 0)
                    {
                        if (char.IsWhiteSpace((char)c)) continue;
                        if (c == '"') { if (key == null) { key = Word(r, true); if (key == null) return null; if (depth == 0 && !(top = key == "AppState")) return null; } else { bool mine = depth == 1 && want.Contains(key, StringComparer.OrdinalIgnoreCase); var v = Word(r, mine); if (v == null) return null; if (mine) o[key] = v; key = null; } }
                        else if (c == '{' && key != null) { depth++; key = null; } else if (c == '}' && key == null && depth > 0) depth--; else return null;
                    }
                return top && depth == 0 && key == null ? o : null;                                                                  // cut short or not a manifest: say nothing
            }
            catch { return null; }
        }
        static string Word(TextReader r, bool keep) { var s = new StringBuilder(); int c; while ((c = r.Read()) >= 0) { if (c == '"') return s.ToString(); if (c == '\\') { c = r.Read(); if (c < 0) return null; } if (keep) s.Append((char)c); } return null; }
    }

    // Note() is a quick cache read that is safe on the UI thread. Refresh() reads files in the background and calls done on the UI thread,
    // but only when a note changed, so a page may rebuild itself in done and call Refresh again.
    public static class Ready
    {
        static readonly Guid Steam = new Guid("cb91dfc9-b977-43bf-8e70-55f46e410fab"); static volatile Dictionary<Guid, string> notes = new Dictionary<Guid, string>(); static int busy;
        public static string Note(Game g) { string s; return g != null && g.IsInstalled && notes.TryGetValue(g.Id, out s) ? s : null; }

        // "Update first, 1.1 GB", or null when it is ready or we can't tell.
        public static string Check(string file, string app)
        {
            var m = Manifest.Read(file, "appid", "StateFlags", "BytesToDownload", "BytesDownloaded"); string a, s, t, d; int flags; long all, got; if (m == null || !m.TryGetValue("appid", out a) || a != app || !m.TryGetValue("StateFlags", out s) || !int.TryParse(s, out flags) || (flags & 2) == 0) return null;
            if (!m.TryGetValue("BytesToDownload", out t) || !long.TryParse(t, out all)) return "Update first"; if (!m.TryGetValue("BytesDownloaded", out d) || !long.TryParse(d, out got)) got = 0;
            return all > got && got >= 0 && all < 1L << 41 ? "Update first, " + Sizes.Text(all - got) : "Update first";
        }
        public static void Refresh(IPlayniteAPI api, Action done)
        {
            try
            {
                if (Interlocked.Exchange(ref busy, 1) == 1) return; List<Game> games; try { games = api.Database.Games.Where(g => g.IsInstalled && !g.Hidden && g.PluginId == Steam && !string.IsNullOrEmpty(g.InstallDirectory) && !string.IsNullOrEmpty(g.GameId) && g.GameId.All(char.IsDigit)).ToList(); } catch { busy = 0; throw; }
                var ui = api.MainView.UIDispatcher; ThreadPool.QueueUserWorkItem(x =>
                {
                    try
                    {
                        var now = new Dictionary<Guid, string>(); foreach (var g in games) { var n = Check(Beside(g), g.GameId); if (n != null) now[g.Id] = n; }
                        var old = notes; notes = now; bool changed = old.Count != now.Count || now.Any(n => { string s; return !old.TryGetValue(n.Key, out s) || s != n.Value; }); busy = 0;
                        if (changed && done != null) ui.BeginInvoke(new Action(() => { try { done(); } catch (Exception e) { Plugin.Log.Error(e, "after the update check"); } }));
                    }
                    catch (Exception e) { busy = 0; Plugin.Log.Error(e, "update check"); }
                });
            }
            catch (Exception e) { Plugin.Log.Error(e, "update check"); }
        }
        // steamapps\common\<game> has its manifest in steamapps.
        internal static string Beside(Game g) { try { var common = Path.GetDirectoryName(Path.GetFullPath(g.InstallDirectory).TrimEnd('\\')); return Path.Combine(Path.GetDirectoryName(common), "appmanifest_" + g.GameId + ".acf"); } catch { return ""; } }

        public static string SelfTest()
        {
            var o = new List<string>(); int bad = 0; Action<bool, string> check = (ok, what) => { if (!ok) bad++; o.Add((ok ? "pass  " : "FAIL  ") + what); }; var f = Path.Combine(Verdicts.TestFolder("manifest"), "appmanifest_7.acf");
            Func<string, string, string> make = (flags, more) => "\"AppState\"\n{\n\t\"appid\"\t\t\"7\"\n\t\"name\"\t\t\"A \\\"quoted\\\" name\"\n\t\"StateFlags\"\t\t\"" + flags + "\"\n\t\"LastOwner\"\t\t\"123SECRET\"\n" + more + "\t\"InstalledDepots\"\n\t{\n\t\t\"8\"\n\t\t{\n\t\t\t\"StateFlags\"\t\t\"6\"\n\t\t}\n\t}\n}\n"; const string Bytes = "\t\"BytesToDownload\"\t\t\"1288490188\"\n\t\"BytesDownloaded\"\t\t\"107374182\"\n";
            Func<string, string> run = text => { File.WriteAllText(f, text); return Check(f, "7"); };
            check(run(make("6", Bytes)) == "Update first, 1.1 GB", "flags 6 gives: " + run(make("6", Bytes))); check(run(make("4", Bytes)) == null, "flags 4 gives nothing"); check(run(make("6", "")) == "Update first", "no size known: just Update first");
            var whole = make("6", Bytes); int cut = 0; for (int i = 0; i < whole.Length - 2; i += 3) if (run(whole.Substring(0, i)) != null) cut++; check(cut == 0, "file cut short anywhere: nothing"); check(run("\u0000\u0000\u0000") == null && run("{}{}") == null && run(make("six", Bytes)) == null && Check(f + "x", "7") == null, "rubbish or missing file: nothing");
            run(whole); check(Check(f, "9") == null, "wrong game: nothing"); var m = Manifest.Read(f, "appid", "StateFlags"); check(m.Count == 2 && !m.Values.Any(v => v.Contains("SECRET")), "only the asked-for values are kept");
            return (bad == 0 ? "READY: all passed" : "READY: " + bad + " FAILED") + "\r\n  " + string.Join("\r\n  ", o);
        }
        // First call starts a check, a later call shows what it found.
        public static string Show(IPlayniteAPI api) { Refresh(api, null); return "\r\n" + string.Join("\r\n", api.Database.Games.Where(g => Note(g) != null).Select(g => "  " + g.Name + ": " + Note(g) + " | " + Picks.Why(g, 0, ""))); }
    }
}
