// Test benches only (build.ps1 -Test). A pretend store on this PC, and a look at the real pages that never presses a button.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using Playnite.SDK;

namespace Playknight
{
    public static class Tests
    {
        static string Out(string f) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "out", f); }
        static readonly Dictionary<string, bool> has = new Dictionary<string, bool>(); static readonly List<string> pressed = new List<string>(); const string Root = "http://localhost:38417";
        static string Html(string body, string title) { return "<!doctype html><html><head><meta charset=utf-8><title>" + title + "</title></head><body>" + body + "</body></html>"; }
        static string Page(string path)
        {
            var p = path.Trim('/').Split('/'); var kind = p.Length > 1 ? p[1] : ""; bool mine; lock (has) has.TryGetValue(kind, out mine);
            if (p[0] == "take") { lock (has) { pressed.Add(kind); if (kind != "ghost") has[kind] = true; } return "ok"; }
            if (p[0] == "pay")
            {
                var total = kind == "paid" ? "$59.99" : kind == "cents" ? "$0.99" : kind == "euro" ? "0,00 \u20ac" : "$0.00";
                var extra = kind == "eula" ? "<p>End User License Agreement</p><button>I Accept</button>" : kind == "agree" ? "<label><input type=checkbox id=agree>I have read the terms</label>" : kind == "hidden" ? "<div style='visibility:hidden;opacity:0;position:absolute;top:-10000px'><iframe src='/captcha/x' style='width:300px;height:200px'></iframe></div>" : kind == "captcha" ? "<iframe src='/captcha/x' style='width:300px;height:200px'></iframe>" : kind == "region" ? "<p>This product is unavailable in your region</p>" : "";
                if (kind == "slow") Thread.Sleep(2500);
                return Html("<h2>Order Summary</h2><p>Price $39.99</p><p>Sale Discount -$39.99</p><div>Total</div><div>" + total + "</div>" + extra + "<button onclick=\"fetch('/take/" + kind + "').then(function(){document.body.innerHTML='<h1>Thanks for your order!</h1>'})\">Place Order</button>", "Checkout");
            }
            if (p[0] == "p")
            {
                if (kind == "moment" && !mine) { lock (has) if (!has.ContainsKey("waited")) { has["waited"] = true; return Html("Checking your browser<script>setTimeout(function(){location.reload()},1500)</script>", "Just a moment..."); } }
                if (kind == "challenge") return Html("Verify you are human", "Just a moment..."); if (kind == "gone") return Html("", "404 Page Not Found");
                var label = mine || kind == "owned" ? "In Library" : kind == "addon" ? "Requires Base Game" : kind == "soon" ? "Coming Soon" : "Get"; var price = kind == "trial" ? "Free Trial" : kind == "full" ? "$39.99" : "-100% $39.99 Free";
                return Html("<egs-navigation isloggedin='" + (kind == "signedout" ? "false" : "true") + "'></egs-navigation><aside><div>" + price + "</div><button onclick=\"document.getElementById('webPurchaseContainer').innerHTML='<iframe width=600 height=500 src=/pay/" + kind + "></iframe>'\">" + label + "</button><button>Wishlist</button></aside><button>Add to Cart</button><div id='webPurchaseContainer'></div>", kind);
            }
            if (p[0] == "s")
            {
                if (kind == "age") return Html("<div id='global_header'>x</div><div id='app_agegate'>Enter your birth date</div>", "Steam");
                bool part = kind == "paid" || kind == "bundle"; int off = part ? 60 : 100;
                return Html("<div id='global_header'>x</div>" + (kind == "signedout" ? "" : "<div id='account_pulldown'>me</div>") + (mine || kind == "owned" ? "<div class='game_area_already_owned'>in your library</div>" : "")
                    + "<div class='game_area_purchase_game'><input type=hidden name=subid value=1><div class='game_purchase_discount' data-discount='" + off + "' data-price-final='" + (part ? "599" : "0") + "'>-" + off + "%</div><div class='btn_addtocart' style='" + (kind == "bundle" ? "display:none" : "") + "'><a class='btn_medium' href='#' onclick=\"fetch('/take/" + kind + "');return false\"><span>Add to Account</span></a></div></div>", "Steam");
            }
            if (p[0] == "a")
            {
                Func<string, string, string> card = (t, act) => "<div data-a-target='item-card'><a href='/a/x'><img src='/i'></a><div class='item-card-details__body__primary'>" + t + "</div>" + act + "</div>"; bool got; lock (has) has.TryGetValue("amz", out got);
                return Html((kind == "out" ? "<button data-a-target='sign-in-button'>Sign in</button>" : "") + (kind == "noprime" ? "<button data-a-target='try-prime-button'>Try Prime</button>" : "") + "<div data-a-target='offer-list-FGWP_FULL'>" + card("Inside", got ? "<p>Collected</p>" : "<button data-a-target='FGWPOffer' onclick=\"var c=this.parentElement;fetch('/take/amz').then(function(){c.innerHTML+='<p>Collected</p>'})\">Claim game</button>") + card("Elsewhere", "<a data-a-target='FGWPOffer' href='/a/x'>Claim game</a>") + card("Mine", "<p>Collected</p>") + card("Costs", "<button data-a-target='FGWPOffer' onclick=\"fetch('/take/bad')\">Claim game</button><p>$4.99</p>") + "</div>", "Luna");
            }
            return Html("", "");
        }
        static void Serve()
        {
            var l = new HttpListener(); l.Prefixes.Add(Root + "/"); l.Start();
            new Thread(() => { while (true) { var c = l.GetContext(); ThreadPool.QueueUserWorkItem(x => { try { var b = Encoding.UTF8.GetBytes(Page(c.Request.Url.AbsolutePath)); c.Response.ContentType = "text/html; charset=utf-8"; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch { } }); } }) { IsBackground = true }.Start();
        }
        static void Go(string file, Action<StringBuilder> a) { new Thread(() => { var b = new StringBuilder(); try { a(b); } catch (Exception e) { b.AppendLine("CRASHED " + e); } File.WriteAllText(Out(file), b.ToString()); }) { IsBackground = true }.Start(); }
        static IWebView View(IPlayniteAPI api) { return api.WebViews.CreateOffscreenView(new WebViewSettings { JavaScriptEnabled = true, WindowWidth = 1280, WindowHeight = 1000 }); }

        public static string Mock(IPlayniteAPI api)
        {
            Go("mock.txt", b =>
            {
                Serve(); Claimer.Hurry = 0.25; int bad = 0;
                var plan = new[] { "Epic free NeedsYou", "Epic euro NeedsYou", "Epic slow NeedsYou", "Epic owned Owned", "Epic full NotFree", "Epic trial NotFree", "Epic addon NotFree", "Epic soon NotFree", "Epic gone NotFree", "Epic eula NeedsYou", "Epic agree NeedsYou", "Epic hidden NeedsYou", "Epic moment NeedsYou", "Epic captcha NeedsYou", "Epic challenge NeedsYou", "Epic signedout SignIn", "Epic ghost NeedsYou",
                    "Steam sfree Claimed", "Steam owned Owned", "Steam paid NotFree", "Steam bundle NotFree", "Steam signedout SignIn", "Steam age NeedsYou" };
                using (var v = View(api))
                    foreach (var line in plan)
                    {
                        var w = line.Split(' '); int before, after; lock (has) before = pressed.Count; var o = new Offer { Store = w[0], Title = w[1], Url = Root + (w[0] == "Epic" ? "/p/" : "/s/") + w[1] }; var t = DateTime.Now; new Claimer(v, () => false).Try(o); lock (has) after = pressed.Count;
                        bool ok = o.Status.ToString() == w[2] && (after > before) == (w[2] == "Claimed"); if (!ok) bad++; b.AppendLine((ok ? "pass  " : "FAIL  ") + line + " -> " + o.Status + " " + o.Note + "  orders " + (after - before) + "  " + (DateTime.Now - t).TotalSeconds.ToString("0.0") + " s");
                    }
                using (var v = View(api)) foreach (var z in new[] { "out: Games with Amazon Prime SignIn", "noprime: Games with Amazon Prime NotFree", "ok: Inside Claimed, Elsewhere NeedsYou, Mine Owned, Costs NeedsYou" }) { Offers.AmazonPage = Root + "/a/" + z.Split(':')[0]; var got = z.Split(':')[0] + ": " + string.Join(", ", new Claimer(v, () => false).Amazon(n => false, true).Select(o => o.Title + " " + o.Status)); bool ok; lock (has) ok = got == z && !pressed.Contains("bad"); if (!ok) bad++; b.AppendLine((ok ? "pass  " : "FAIL  ") + "Amazon " + got); }
                using (var v = View(api)) { var o = new Offer { Store = "Epic", Title = "later", Url = Root + "/p/later" }; new Claimer(v, () => false).Try(o); var first = o.Status; lock (has) has["later"] = true; new Claimer(v, () => false).Try(o); bool ok = first == Status.NeedsYou && o.Status == Status.Claimed; if (!ok) bad++; b.AppendLine((ok ? "pass  " : "FAIL  ") + "Epic: the player presses Get, and it is seen: " + first + ", " + o.Status); }
                Action<bool, string> check = (ok, what) => { if (!ok) bad++; b.AppendLine((ok ? "pass  " : "FAIL  ") + what); };
                foreach (var z in new[] { "$0.00", "0,00 \u20ac", "\u00a50", "US$0.00" }) check(Offers.Zero(z), "zero " + z); foreach (var z in new[] { "$0.01", "", "Free", "10,00 \u20ac", null }) check(!Offers.Zero(z), "not zero " + z);
                var have = new List<Offer>(); var now = DateTime.Now; Func<string, Offer> mk = n => new Offer { Store = "Epic", Title = n, Url = "u", Ends = now.AddDays(3), Seen = now };
                Plugin.Merge(have, new List<Offer> { mk("Game One\u2122"), mk("Other") }, new HashSet<string> { "other" }); check(have[0].Status == Status.Found && have[1].Status == Status.Owned, "a game in the library is never claimed again");
                have[0].Status = Status.Claimed; have[0].Done = now; Plugin.Merge(have, new List<Offer> { mk("Game One") }, new HashSet<string> { "game one" }); check(have.Count == 2 && have[0].Status == Status.Claimed, "a claimed game stays claimed");
                have[1].Ends = now.AddDays(-1); Plugin.Merge(have, new List<Offer>(), new HashSet<string>()); check(have.Count == 1, "old offers are forgotten, claimed ones stay");
                check(!Plugin.Due(new Offer { Store = "Xbox", Status = Status.Found }, true) && !Plugin.Due(new Offer { Store = "Steam", Status = Status.NeedsYou }, false) && !Plugin.Due(new Offer { Store = "Epic", Status = Status.NeedsYou, Tried = now }, false) && Plugin.Due(new Offer { Store = "Epic", Status = Status.NeedsYou, Tried = now.AddHours(-6) }, false) && !Plugin.Due(new Offer { Store = "Epic", Status = Status.Failed, Tries = 6 }, false), "Xbox, waiting and hopeless ones are not tried on their own");
                b.Insert(0, bad == 0 ? "MOCK STORE: all passed\r\n" : "MOCK STORE: " + bad + " FAILED\r\n");
            }); return "started";
        }
        // Real pages, signed out, look only.
        public static string Live(IPlayniteAPI api)
        {
            Claimer.LookOnly = true;
            Go("live.txt", b =>
            {
                var all = Offers.All((w, e) => b.AppendLine("UNREADABLE " + w + ": " + e.GetBaseException().Message)); foreach (var o in all) b.AppendLine(o.Store + " | " + o.Title + " | " + o.Url + " | " + o.Worth + " | " + o.Ends);
                using (var v = View(api))
                {
                    foreach (var o in all.Where(o => o.Store != "Xbox").Take(9)) { new Claimer(v, () => false).Try(o); b.AppendLine("LOOK " + o.Title + " -> " + o.Status + " " + o.Note); File.WriteAllText(Out("page-" + o.Store + ".txt"), v.GetCurrentAddress() + "\r\n" + v.GetPageText()); }
                    foreach (var o in new Claimer(v, () => false).Amazon(n => false, false)) b.AppendLine("AMAZON " + o.Title + " -> " + o.Status + " " + o.Note); File.WriteAllText(Out("page-Amazon.txt"), v.GetCurrentAddress() + "\r\n" + v.GetPageText()); File.WriteAllText(Out("page-Amazon.html"), v.GetPageSource());
                }
            }); return "started";
        }
        // A list as it could look one day, to check the window and Home.
        public static string Sample(IPlayniteAPI api)
        {
            var l = Offers.All((w, e) => { }); foreach (var o in l) Plugin.Me.Picture(o, true); const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance; var s = (State)typeof(Plugin).GetField("s", F).GetValue(Plugin.Me); s.Checked = DateTime.Now; s.Offers = l;
            for (int i = 0; i < l.Count; i++) { var o = l[i]; if (i == 0) { o.Status = Status.Claimed; o.Done = DateTime.Now; } else if (i == 1) { o.Status = Status.SignIn; o.Note = "Sign in to " + o.Store + " once"; } else if (i == 2) o.Status = Status.Owned; else if (i == 3) { o.Status = Status.NeedsYou; o.Note = "Epic asks for your age first"; } else { o.Status = Status.NotFree; o.Note = "It isn't free any more"; } }
            typeof(Plugin).GetMethod("Tell", F).Invoke(Plugin.Me, null); return l.Count + " sample offers";
        }
        public static string About(IPlayniteAPI api) { System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() => { var m = System.Windows.Application.Current.MainWindow.DataContext; var c = (System.Windows.Input.ICommand)m.GetType().GetProperty("OpenAboutCommand").GetValue(m, null); c.Execute(null); })); return "about"; }
        public static string Titles(IPlayniteAPI api) { return string.Join(" | ", System.Windows.Application.Current.Windows.Cast<System.Windows.Window>().Select(w => w.GetType().Name + "=" + w.Title + (w.Icon == null ? " no icon" : ""))); }
        public static string Need(IPlayniteAPI api) { Sample(api); foreach (var o in Plugin.Me.List) { o.Status = Status.SignIn; o.Note = "Sign in to Epic once"; } var l = Plugin.Me.List; for (int i = 1; i < l.Count; i++) l[i].Status = Status.Owned; typeof(Plugin).GetMethod("Tell", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Plugin.Me, null); return "one needs a sign-in"; }
        // What the real Epic page looks like over time, signed out. Reads only.
        public static string Probe(IPlayniteAPI api)
        {
            Go("probe.txt", b => { using (var v = View(api)) { v.NavigateAndWait(Offers.EpicStore + "/en-US/p/alien-isolation"); for (int i = 0; i < 8; i++) { Thread.Sleep(2500); var t = v.EvaluateScriptAsync("(function(){var n=document.querySelector('egs-navigation');return JSON.stringify({url:location.href,title:document.title,ready:document.readyState,nav:n?n.getAttribute('isloggedin'):null,len:document.body.innerText.length,frames:[].map.call(document.querySelectorAll('iframe'),function(f){return f.src.slice(0,90)}),buttons:[].map.call(document.querySelectorAll('button,a[role=button]'),function(x){return (x.getAttribute('data-testid')||'-')+'='+x.innerText.trim().slice(0,30)+(x.disabled?' (off)':'')}).slice(0,60)})})()"); t.Wait(8000); b.AppendLine(i + " " + t.Result.Result); } File.WriteAllText(Out("probe-page.txt"), v.GetPageText()); } }); return "probing";
        }
        public static string NoAuto(IPlayniteAPI api) { ((System.Windows.Threading.DispatcherTimer)typeof(Plugin).GetField("clock", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Plugin.Me)).Stop(); return "timer off, words changed: " + Brand.Changed; }
    }
}
