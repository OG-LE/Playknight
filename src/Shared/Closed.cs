// Online games whose servers have closed or have a closing date. Hand-checked; sources in team/retired.md.
// Compiled into both Aura Home and Aura Tidy. Matches the store's own id or the exact title, never part of a title.
using System;
using System.Collections.Generic;
using System.Globalization;
using Playnite.SDK.Models;

namespace Aura
{
    public class Closing
    {
        public string Title; public DateTime Date;
        public bool Checked;                                                    // someone confirmed that the servers really closed
        public bool Gone { get { return Date.Date < DateTime.Today; } }
        // The PC's own long date without the weekday: "January 31, 2027" in the US, "31 January 2027" in the UK.
        public static string Day(DateTime d)
        {
            var c = CultureInfo.CurrentCulture; var p = c.DateTimeFormat.LongDatePattern; p = System.Text.RegularExpressions.Regex.Replace(p, @"^\s*dddd[\s,.]*|[\s,.]*dddd\s*$", ""); return d.ToString(p.Contains("dddd") ? "D" : p, c);
        }
        // A day that has passed without a check stays worded as a plan.
        public bool MonthOnly;                                                  // a beta whose exact last day is not certain
        public string Words { get { if (MonthOnly) return "The beta ended in " + Date.ToString("Y", CultureInfo.CurrentCulture); var d = Day(Date); return Checked ? "Servers closed on " + d : Gone ? "Servers were due to close on " + d : "Servers close on " + d; } }
    }

    public static class Closed
    {
        static readonly Guid Steam = new Guid("cb91dfc9-b977-43bf-8e70-55f46e410fab");
        static readonly Dictionary<string, Closing> byId = new Dictionary<string, Closing>(StringComparer.Ordinal), byTitle = new Dictionary<string, Closing>(StringComparer.OrdinalIgnoreCase);
        static Closed()
        {
            Add("Crucible", 2020, 11, 9, true, "1057240");
            Add("Paragon: The Overprime", 2024, 4, 22, true, "1531430"); Add("Paragon: The Overprime Final Test", 2024, 4, 22, true);
            Add("Highguard", 2026, 3, 12, true, "4128260");
            Add("KartRider: Drift", 2025, 2, 26, true, "1184140");
            Add("SUPER PEOPLE", 2026, 2, 23, true, "1190340");
            Add("Ironsight", 2025, 8, 6, true, "783770"); Add("Ironsight", 2025, 8, 6, true, "715220");
            Add("XDefiant", 2025, 6, 3, true);
            Add("Dauntless", 2025, 5, 29, true); Add("Spellbreak", 2023, 1, 10, true);
            Add("Gigantic Closed Beta", 2018, 7, 31, true, "327690");           // not Gigantic: Rampage Edition, which is alive
            Add("Bleeding Edge Beta", 2020, 3, 16, true); byTitle["Bleeding Edge Beta"].MonthOnly = true;      // the beta only; the full game is unclear
            Add("New World: Aeternum", 2027, 1, 31, false);                     // set to true only after a fresh check in February 2027
        }
        static void Add(string title, int y, int m, int d, bool done, string steamId = null)
        {
            var c = new Closing { Title = title, Date = new DateTime(y, m, d), Checked = done }; byTitle[title] = c; if (steamId != null) byId[steamId] = c;
        }
        // Null when the game is fine or we are not sure.
        public static Closing Find(Game g)
        {
            if (g == null) return null; Closing c;
            if (g.PluginId == Steam && g.GameId != null && byId.TryGetValue(g.GameId, out c)) return c;
            return g.Name != null && byTitle.TryGetValue(g.Name.Replace("\u2122", "").Replace("\u00ae", "").Trim(), out c) ? c : null;
        }
    }
}
