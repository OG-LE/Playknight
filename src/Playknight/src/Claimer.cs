// Adds free games to the player's store accounts, using the sign-ins that already live in Playnite's own browser.
// The rules: nothing is accepted unless the store itself shows a total of zero. No trials, no subscriptions, no installs.
// Passwords, CAPTCHAs, age checks and license agreements are never touched: those open in a window for the player.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Playnite.SDK;

namespace Playknight
{
    public class Claimer
    {
        public static double Hurry = 1; public static bool LookOnly;                            // tests run the waits faster
        readonly IWebView view; readonly Func<bool> stop; public Claimer(IWebView v, Func<bool> stopped) { view = v; stop = stopped; }
        class Answer { public Status S; public string Note; public Answer(Status s, string n) { S = s; Note = n; } }

        Dictionary<string, object> Ask(string script)
        {
            try { var t = view.EvaluateScriptAsync("(function(){try{" + script + "}catch(e){return JSON.stringify({error:''+e})}})()"); if (!t.Wait(8000) || t.Result == null || !t.Result.Success) return new Dictionary<string, object>(); return new JavaScriptSerializer().DeserializeObject(t.Result.Result as string ?? "{}") as Dictionary<string, object> ?? new Dictionary<string, object>(); }
            catch { return new Dictionary<string, object>(); }
        }
        static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }
        static bool B(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
        // The browser can answer for the old page for a moment after moving on. The old page gets a mark, and nothing is read until the mark is gone.
        void Go(string url)
        {
            Ask("window.__knight=1;return '{}';"); view.NavigateAndWait(url); var end = DateTime.Now.AddSeconds(25);
            while (DateTime.Now < end) { var d = Ask("return JSON.stringify({fresh:!window.__knight&&location.href!='about:blank'&&document.readyState!='loading'});"); if (B(d, "fresh")) return; Thread.Sleep(120); } throw new TimeoutException("the page didn't open");
        }
        Dictionary<string, object> Until(string script, Func<Dictionary<string, object>, bool> good, double seconds) { var end = DateTime.Now.AddSeconds(seconds * Hurry); while (true) { var d = Ask(script); if (good(d) || DateTime.Now > end || stop()) return d; Thread.Sleep(350); } }

        const string Helpers = "var q=function(s){return document.querySelector(s)};var seen=function(e){if(!e)return false;var r=e.getBoundingClientRect();var c=getComputedStyle(e);return r.width>1&&r.height>1&&c.display!='none'&&c.visibility!='hidden'};var text=document.body?document.body.innerText:'';var shown=function(e){var r=e.getBoundingClientRect(),w=e.ownerDocument.defaultView;if(r.height<=60||r.width<=60||r.bottom<=0||r.right<=0||r.top>=w.innerHeight+3000)return false;for(var x=e;x&&x.nodeType==1;x=x.parentElement){var c=w.getComputedStyle(x);if(c.display=='none'||c.visibility=='hidden'||+c.opacity==0)return false}return true};var checks=function(d){return [].filter.call(d.querySelectorAll('iframe[src*=captcha],iframe[src*=challenge]'),shown)};var words=(document.title+' '+text.slice(0,600)).match(/just a moment|verify you are human|security check|one more step|attention required/i),human=!!words||checks(document).length>0;";

        public void Try(Offer o)
        {
            o.Tried = DateTime.Now; o.Tries++; Answer a; try { a = o.Store == "Epic" ? Epic(o) : o.Store == "Steam" ? Steam(o) : new Answer(Status.NeedsYou, "Open the page and press Get"); } catch (Exception e) { Plugin.Log.Error(e, "claim " + o.Store); a = new Answer(Status.Failed, "Something went wrong. It will try again later."); }
            if (stop() && a.S == Status.Failed) { o.Tries--; a = new Answer(Status.Found, null); }
            o.Status = a.S; o.Note = a.Note; if (a.S == Status.Claimed) { o.Done = DateTime.Now; o.Dismissed = false; }
            Plugin.Log.Info("free game: " + o.Store + ", " + o.Title + ": " + a.S + (a.Note == null ? "" : " (" + a.Note + ")"));
        }

        // When a store has changed its page, the log says what was there instead: button words and frame addresses, nothing about the player.
        void Describe(string what)
        {
            var d = Ask(Helpers + "var w=function(e){return [].map.call(e.querySelectorAll('button'),function(x){return x.innerText.trim().slice(0,24)}).filter(function(x){return x}).slice(0,25).join(' / ')};var f=[].map.call(document.querySelectorAll('iframe'),function(x){var t='';try{t=x.contentDocument&&x.contentDocument.body?' ['+w(x.contentDocument)+']':' [closed]'}catch(e){t=' [closed]'}var r=x.getBoundingClientRect();return x.src.split('?')[0]+' '+Math.round(r.width)+'x'+Math.round(r.height)+(shown(x)?' shown':' hidden')+t}).join(' ; ');return JSON.stringify({s:location.host+location.pathname+' | '+document.readyState+' | words: '+(words?words[0]:'none')+' | buttons: '+w(document)+' | frames: '+f});"); Plugin.Log.Warn("free game: " + what + " looks different: " + S(d, "s"));
        }

        // Some pages say "just a moment" and then go on by themselves. Nothing is pressed here: it only waits to see.
        Dictionary<string, object> Settle(string look, Dictionary<string, object> now) { var d = Until(look, x => !B(x, "human") && S(x, "button") != "" && S(x, "button") != "loading" && S(x, "signed") != "", 15); return d.Count == 0 ? now : d; }

        // ---- Epic. Its checkout runs a hidden human check and turns programs away. That is Epic's choice and it is respected:
        // this only reads the page (free? already yours?) and never presses anything. The player presses Get.
        // Epic gives the main button no fixed name, so it is known by its words. The first one on the page belongs to the game itself; editions and add-ons come after it.
        const string EpicButton = "var b=q('button[data-testid=\"purchase-cta-button\"]')||[].filter.call(document.querySelectorAll('button,a[role=button]'),function(x){return seen(x)&&/^(get|buy now|pre-purchase|in library|owned|coming soon|unavailable|not available|requires base game)\\b.{0,12}$/i.test(x.innerText.trim())})[0];";
        const string EpicLook = Helpers + EpicButton + "var nav=q('egs-navigation'),box=b;for(var i=0;i<6&&box&&box.parentElement;i++){box=box.parentElement;if(box.tagName=='ASIDE'||/%|free|[$\u20ac\u00a3]/i.test(box.innerText))break}return JSON.stringify({signed:nav?nav.getAttribute('isloggedin'):'',button:b?b.innerText.trim().toLowerCase():'',price:box?box.innerText:'',human:human,mature:!b&&/mature content|date of birth/i.test(text),gone:/page not found|404/i.test(document.title)});";
        Answer Epic(Offer o)
        {
            Go(o.Url); var p = Until(EpicLook, d => B(d, "human") || B(d, "mature") || B(d, "gone") || S(d, "signed") == "false" && !LookOnly || S(d, "button") != "" && S(d, "button") != "loading" && S(d, "signed") != "", 30);
            if (B(p, "human")) p = Settle(EpicLook, p); if (B(p, "human")) { Describe("human check on the store page"); return new Answer(Status.NeedsYou, "Epic wants to check that you're human"); } if (S(p, "signed") == "false" && !LookOnly) return new Answer(Status.SignIn, "Sign in to Epic once"); if (B(p, "mature")) return new Answer(Status.NeedsYou, "Epic asks for your age first"); if (B(p, "gone")) return new Answer(Status.NotFree, "The page is gone");
            var b = S(p, "button"); if (b.Contains("library") || b.Contains("owned")) return new Answer(o.Status == Status.NeedsYou || o.Tries > 1 && o.Status == Status.Failed ? Status.Claimed : Status.Owned, null); if (b.Contains("requires")) return new Answer(Status.NotFree, "Add-on for a game you don't have");
            if (b == "") Describe("store page");
            if (b != "get" && b != "buy now") return new Answer(b == "" ? Status.Failed : Status.NotFree, b == "" ? "The page didn't load" : "Epic doesn't offer it right now");
            if (Regex.IsMatch(S(p, "price"), @"\btrial\b|subscri", RegexOptions.IgnoreCase)) return new Answer(Status.NotFree, "It's a trial or subscription, so it was left alone");
            // "Free" or 100% off next to the button. The total at the checkout is checked again before anything is accepted.
            if (!Regex.IsMatch(S(p, "price"), @"-100\s?%|\bfree\b|(^|\s)[$€£]0([.,]00)?(\s|$)", RegexOptions.IgnoreCase)) return new Answer(Status.NotFree, "It isn't free any more");
            if (LookOnly) return new Answer(Status.Found, "Looks right: free, the button says '" + b + "'");
            return new Answer(Status.NeedsYou, "Free to keep. Press Get on Epic's page");
        }

        // ---- Amazon. Its games come with Prime, on one page of cards. A button means Amazon itself hands the game over; a link leads to another store and is left to the player.
        const string AmazonLook = Helpers + "var list=q('[data-a-target=\"offer-list-FGWP_FULL\"]'),cards=list?[].slice.call(list.querySelectorAll('[data-a-target=\"item-card\"]')):[];var read=function(c){var b=c.querySelector('button[data-a-target=\"FGWPOffer\"]'),l=c.querySelector('a[data-a-target=\"FGWPOffer\"]'),t=c.innerText.split('\\n').map(function(x){return x.trim()}).filter(function(x){return x}),i=c.querySelector('img'),h=c.querySelector('a[href]'),n=c.querySelector('.item-card-details__body__primary');return {title:n?n.innerText.trim():t[0]||'',mine:/collected|claimed/i.test(c.innerText),own:!!b&&!l&&/^claim( game)?$/i.test(b.innerText.trim())&&!/[$\\u20ac\\u00a3]/.test(c.innerText),url:l?l.href:h?h.href:'',pic:i?i.src:'',card:c,b:b}};";
        const string AmazonTell = "return JSON.stringify({human:human,signin:seen(q('[data-a-target=\"sign-in-button\"]')),prime:!seen(q('[data-a-target=\"try-prime-button\"]')),count:cards.length,cards:cards.map(function(c){var r=read(c);return {title:r.title,mine:r.mine,own:r.own,url:r.url,pic:r.pic}})});";
        public const string AmazonRow = "Games with Amazon Prime";
        // Gives back what the page offers. With press on, games Amazon itself hands over are claimed.
        public List<Offer> Amazon(Func<string, bool> have, bool press)
        {
            Go(Offers.AmazonPage); var p = Until(AmazonLook + AmazonTell, d => B(d, "human") || Convert.ToInt32(d.ContainsKey("count") ? d["count"] : 0) > 0, 30); Thread.Sleep((int)(2500 * Hurry)); p = Ask(AmazonLook + AmazonTell); var l = new List<Offer>(); int n = Convert.ToInt32(p.ContainsKey("count") ? p["count"] : 0);
            Func<Status, string, List<Offer>> one = (s, t) => { l.Clear(); l.Add(new Offer { Store = "Amazon", Title = AmazonRow, Url = Offers.AmazonPage, Status = s, Note = t, Seen = DateTime.Now }); return l; };
            if (B(p, "human")) return one(Status.NeedsYou, "Amazon wants to check that you're human"); if (n == 0) return l; if (B(p, "signin")) return one(Status.SignIn, n + " games right now. Sign in to Amazon once"); if (!B(p, "prime")) return one(Status.NotFree, "These need a Prime membership, so they were left alone");
            foreach (Dictionary<string, object> c in (object[])p["cards"])
            {
                var o = new Offer { Store = "Amazon", Title = S(c, "title"), Url = S(c, "url") == "" ? Offers.AmazonPage : S(c, "url"), Image = S(c, "pic"), Seen = DateTime.Now }; if (o.Title == "") continue; l.Add(o);
                if (B(c, "mine") || have(o.Title)) { o.Status = Status.Owned; continue; } if (!B(c, "own")) { o.Status = Status.NeedsYou; o.Note = "Amazon gives this one out through another store"; continue; } if (!press || LookOnly || stop()) continue;
                var name = new JavaScriptSerializer().Serialize(o.Title); var find = AmazonLook + "var r=cards.map(read).filter(function(x){return x.title==" + name + "})[0];"; o.Tried = DateTime.Now; o.Tries = 1;
                var go = Ask(find + "if(!r||!r.own||r.mine)return JSON.stringify({pressed:false});r.b.click();return JSON.stringify({pressed:true});"); if (!B(go, "pressed")) { o.Status = Status.Failed; o.Note = "The page changed. It will try again later."; continue; }
                var done = Until(find + "return JSON.stringify({mine:!!r&&r.mine});", d => B(d, "mine"), 20); if (B(done, "mine")) { o.Status = Status.Claimed; o.Done = DateTime.Now; } else { o.Status = Status.Failed; o.Note = "Amazon didn't confirm it. It will try again later."; Go(Offers.AmazonPage); Until(AmazonLook + AmazonTell, d => Convert.ToInt32(d.ContainsKey("count") ? d["count"] : 0) > 0, 30); }
                Plugin.Log.Info("free game: Amazon, " + o.Title + ": " + o.Status);
            }
            return l;
        }

        // ---- Steam. Its lists also contain paid games with a hidden "Add to Account" button for a bundle, so only a visible button inside a block marked 100% off counts.
        const string SteamLook = Helpers + "var hit=null,left='';[].forEach.call(document.querySelectorAll('.game_area_purchase_game'),function(g){var d=g.querySelector('.game_purchase_discount'),b=[].filter.call(g.querySelectorAll('.btn_addtocart a,.btn_addtocart span[role=button],.btn_addtocart .btn_medium'),function(x){return /^add to account$/i.test(x.innerText.trim())&&seen(x)})[0],n=g.querySelector('input[name=subid]');if(!hit&&d&&b&&n&&d.getAttribute('data-discount')=='100'&&d.getAttribute('data-price-final')=='0'){hit=b;var e=g.querySelector('.game_purchase_discount_countdown,.game_purchase_discount_quantity');left=e?e.innerText:''}});";
        Answer Steam(Offer o)
        {
            const string tell = "return JSON.stringify({human:human,signed:!!q('#account_pulldown'),loaded:!!q('#global_header'),age:!!q('#app_agegate,.agegate_birthday_selector,.age_gate')||/\\/agecheck\\//.test(location.pathname),owned:!!q('.game_area_already_owned,.already_in_library'),free:!!hit,ok:/success|has been added|added to your (account|library)/i.test(text)});";
            Go(o.Url); var p = Until(SteamLook + tell, d => B(d, "loaded") || B(d, "human"), 25);
            if (B(p, "human")) return new Answer(Status.NeedsYou, "Steam wants to check that you're human"); if (!B(p, "loaded")) return new Answer(Status.Failed, "The page didn't load"); if (B(p, "age")) return new Answer(Status.NeedsYou, "Steam asks for your age first"); if (B(p, "owned")) return new Answer(o.Status == Status.NeedsYou ? Status.Claimed : Status.Owned, null);
            if (!B(p, "free")) return new Answer(Status.NotFree, "It isn't free to keep"); if (!B(p, "signed")) return new Answer(Status.SignIn, "Sign in to Steam once"); if (stop()) return new Answer(Status.Failed, null);
            if (LookOnly) return new Answer(Status.Found, "Looks right: free to keep");
            var go = Ask(SteamLook + "if(!hit)return JSON.stringify({pressed:false});hit.click();return JSON.stringify({pressed:true});"); if (!B(go, "pressed")) return new Answer(Status.NotFree, "It isn't free to keep"); Thread.Sleep((int)(3000 * Hurry));
            Go(o.Url); p = Until(SteamLook + tell, d => B(d, "loaded"), 25); return B(p, "owned") ? new Answer(Status.Claimed, null) : new Answer(Status.Failed, "Steam didn't confirm it. It will try again later.");
        }
    }
}
