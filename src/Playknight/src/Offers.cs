// Finds games that are free to keep right now. Only public pages are read here: no account, nothing about the player is sent.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Playknight
{
    public enum Status { Found, Claimed, Owned, SignIn, NeedsYou, NotFree, Failed }
    public class Offer
    {
        public string Store { get; set; } public string Title { get; set; } public string Url { get; set; } public string Image { get; set; } public string Worth { get; set; } public DateTime? Ends { get; set; }
        public Status Status { get; set; } public string Note { get; set; } public DateTime Seen { get; set; } public DateTime? Done { get; set; } public DateTime? Tried { get; set; } public int Tries { get; set; } public bool Dismissed { get; set; }
        public string Key { get { return Store + "|" + Offers.Norm(Title); } }
        public bool Live { get { return Ends == null ? (DateTime.Now - Seen).TotalDays < 2 : Ends > DateTime.Now; } }
    }

    public static class Offers
    {
        public static string EpicFeed = "https://store-site-backend-static-ipv4.ak.epicgames.com/freeGamesPromotions?locale=en-US&country=US&allowCountries=US", EpicStore = "https://store.epicgames.com",
            SteamFeed = "https://store.steampowered.com/search/results/?query&maxprice=free&specials=1&category1=998&infinite=1&l=english", SteamStore = "https://store.steampowered.com", MoreFeed = "https://www.gamerpower.com/api/giveaways?type=game", AmazonPage = "https://luna.amazon.com/claims/home";
        public static string Norm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant().Replace("\u2122", "").Replace("\u00ae", "").Replace("'", "").Replace("\u2019", ""), @"[^\p{L}\p{N}]+", " ").Trim(); }

        static readonly HttpClient web = Client(true), still = Client(false);
        static HttpClient Client(bool follow) { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = follow, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(25) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Playknight/1.0)"); return c; }
        static object Json(string url) { var j = new JavaScriptSerializer { MaxJsonLength = 40000000 }; return j.DeserializeObject(web.GetStringAsync(url).Result); }
        public static object Get(object o, params string[] path) { foreach (var p in path) { var d = o as Dictionary<string, object>; object v; if (d == null || !d.TryGetValue(p, out v)) return null; o = v; } return o; }
        static IEnumerable<object> Each(object o) { var a = o as object[]; return a ?? new object[0]; }
        static DateTime? Date(object o) { DateTime d; return DateTime.TryParse(o as string, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d) ? d : (DateTime?)null; }
        static string Slug(params object[] c) { foreach (var x in c) { var s = x as string; if (!string.IsNullOrEmpty(s) && s != "[]") return s.Replace("/home", "").Trim('/'); } return null; }

        public static List<Offer> Epic(object root)
        {
            var l = new List<Offer>(); var now = DateTime.Now;
            foreach (var e in Each(Get(root, "data", "Catalog", "searchStore", "elements")))
            {
                // Free means the running promotion takes the price to nothing. "0" in the feed is what is left to pay, in percent.
                var live = Each(Get(e, "promotions", "promotionalOffers")).SelectMany(g => Each(Get(g, "promotionalOffers"))).FirstOrDefault(o => { var a = Date(Get(o, "startDate")); var b = Date(Get(o, "endDate")); var pct = Get(o, "discountSetting", "discountPercentage"); return a <= now && b > now && pct != null && Convert.ToInt32(pct) == 0; });
                var price = Get(e, "price", "totalPrice", "discountPrice"); if (live == null || price == null || Convert.ToInt64(price) != 0 || (Get(e, "offerType") as string) == "ADD_ON") continue;
                var slug = Slug(Each(Get(e, "offerMappings")).Select(m => Get(m, "pageSlug")).FirstOrDefault(), Each(Get(e, "catalogNs", "mappings")).Select(m => Get(m, "pageSlug")).FirstOrDefault(), Get(e, "productSlug"), Get(e, "urlSlug")); if (slug == null) continue;
                var pics = Each(Get(e, "keyImages")).ToList(); var pic = pics.FirstOrDefault(i => (Get(i, "type") as string ?? "").IndexOf("Wide", StringComparison.OrdinalIgnoreCase) >= 0) ?? pics.FirstOrDefault(); var full = Get(e, "price", "totalPrice", "originalPrice"); var worth = full != null && Convert.ToInt64(full) > 0 ? Get(e, "price", "totalPrice", "fmtPrice", "originalPrice") as string : null;
                l.Add(new Offer { Store = "Epic", Title = Get(e, "title") as string, Url = EpicStore + "/en-US/p/" + slug, Image = Get(pic, "url") as string, Worth = worth, Ends = Date(Get(live, "endDate")), Seen = now });
            }
            return l;
        }
        public static List<Offer> Steam(string html)
        {
            var l = new List<Offer>(); foreach (Match m in Regex.Matches(html ?? "", @"data-ds-appid=""(\d+)"".*?<span class=""title"">(.*?)</span>", RegexOptions.Singleline)) l.Add(new Offer { Store = "Steam", Title = WebUtility.HtmlDecode(m.Groups[2].Value), Url = SteamStore + "/app/" + m.Groups[1].Value + "/?l=english", Image = "https://cdn.cloudflare.steamstatic.com/steam/apps/" + m.Groups[1].Value + "/header.jpg", Seen = DateTime.Now }); return l;
        }
        // GamerPower lists giveaways that Epic and Xbox do not put in one place. Its word is only a hint: the store page decides.
        public static List<Offer> More(object root, Func<string, string> follow)
        {
            var l = new List<Offer>();
            foreach (var g in Each(root))
            {
                var where = Get(g, "platforms") as string ?? ""; var name = Get(g, "title") as string ?? ""; if ((Get(g, "status") as string) != "Active" || Regex.IsMatch(name, @"\bkey\b|\bdlc\b|\bbeta\b|playtest", RegexOptions.IgnoreCase)) continue;
                string store = where.Contains("Epic") ? "Epic" : where.Contains("Xbox") ? "Xbox" : Regex.IsMatch(where, @"\bSteam\b") ? "Steam" : null; if (store == null) continue;
                var url = follow(Get(g, "open_giveaway_url") as string); Uri u; if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" && !u.IsLoopback) continue; bool own = u.IsLoopback || store == "Epic" && u.Host == "store.epicgames.com" && u.AbsolutePath.Contains("/p/") || store == "Steam" && u.Host == "store.steampowered.com" && u.AbsolutePath.StartsWith("/app/") || store == "Xbox" && (u.Host.EndsWith(".xbox.com") || u.Host.EndsWith(".microsoft.com")); if (!own) continue;
                DateTime d; bool dated = DateTime.TryParse(Get(g, "end_date") as string, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d); var worth = Get(g, "worth") as string;
                l.Add(new Offer { Store = store, Title = Regex.Replace(name, @"\s*(\([^)]*\)\s*)?(Giveaway|Free Game)?\s*$", "", RegexOptions.IgnoreCase).Trim(), Url = u.GetLeftPart(UriPartial.Path), Image = Get(g, "thumbnail") as string, Worth = worth == "N/A" ? null : worth, Ends = dated ? d : (DateTime?)null, Seen = DateTime.Now });
            }
            return l;
        }
        static readonly Dictionary<string, string> led = new Dictionary<string, string>();
        static string Follow(string url)
        {
            if (string.IsNullOrEmpty(url)) return null; string to; if (led.TryGetValue(url, out to)) return to;
            try { using (var r = still.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).Result) to = r.Headers.Location == null ? null : r.Headers.Location.ToString(); } catch { return null; } return led[url] = to;
        }
        public static List<Offer> All(Action<string, Exception> failed)
        {
            var all = new List<Offer>(); Action<string, Action> part = (n, a) => { try { a(); } catch (Exception e) { failed(n, e); } };
            part("Epic", () => all.AddRange(Epic(Json(EpicFeed)))); part("Steam", () => all.AddRange(Steam(Get(Json(SteamFeed), "results_html") as string))); part("GamerPower", () => all.AddRange(More(Json(MoreFeed), Follow)));
            return all.Where(o => !string.IsNullOrEmpty(o.Title)).GroupBy(o => o.Key).Select(g => { var f = g.First(); foreach (var o in g.Skip(1)) { f.Worth = f.Worth ?? o.Worth; f.Image = f.Image ?? o.Image; f.Ends = f.Ends ?? o.Ends; } return f; }).ToList();
        }
        // "$0.00", "0,00 €", "¥0": some digits, all of them zero.
        public static bool Zero(string total) { var d = Regex.Replace(total ?? "", @"\D", ""); return d.Length > 0 && d.Trim('0').Length == 0; }
    }
}
