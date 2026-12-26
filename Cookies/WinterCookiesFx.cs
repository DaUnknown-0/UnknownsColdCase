// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * Christmas Cookies: everything you see and hear (WinterCookies.cs holds the rules and the network).
 *
 *  - Cookies: thirteen pictures (Resources/cookies/cookie_<kind>.png, 256 px, floor shadow baked in), DXT5 at
 *    runtime, on the world layer 11. Without the resources the old runtime drawings (Draw) stand in.
 *  - The eater's card: cookie_card.png (640x200) with the cookie in the left field (x 26-194) and kind, effect name
 *    and one line in the right field (x 210-614), top of the screen, only on the eater's client.
 *    A small list of the eater's running effects on the left edge.
 *  - Effects with a picture: glow and crows (every client), Echo Drop silhouettes, blur, sway, fake sabotage,
 *    Guiding Mint arrow (eater only). Sounds (crunch, hiccup, alarm) are synthesised at runtime.
 *  - Screen overlays live on the UI layer (5) above the light system's shadow, positioned through the UI camera.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using TheOtherRoles;

namespace UnknownsColdCase {
    internal static class CookieFx {
        private const string LogPrefix = WinterCookies.LogPrefix;

        // ================================================================ texts
        internal static string Name(CookieEffect fx) {
            switch (fx) {
                case CookieEffect.IronTaffy: return "Iron Gingerbread";
                case CookieEffect.SugarRush: return "Sugar Rush";
                case CookieEffect.CinnamonStick: return "Cinnamon Stick";
                case CookieEffect.NightOwl: return "Snow Owl";
                case CookieEffect.ShortcutCaramel: return "Shortcut Shortbread";
                case CookieEffect.PrizeInside: return "Advent Surprise";
                case CookieEffect.GuidingMint: return "Guiding Star";
                case CookieEffect.LuckyLolly: return "Lucky Almond";
                case CookieEffect.EchoDrop: return "Sleigh Bells";
                case CookieEffect.Fruitcake: return "Fruitcake";
                case CookieEffect.FogFudge: return "Snow Flurry";
                case CookieEffect.ExtraChore: return "Lump of Coal";
                case CookieEffect.Hiccups: return "Hiccups";
                case CookieEffect.LightsOut: return "Blown Candle";
                case CookieEffect.Earmuffs: return "Earmuffs";
                case CookieEffect.Jinkies: return "Mulled Wine";
                case CookieEffect.Butterfingers: return "Frozen Fingers";
                case CookieEffect.Glowing: return "Fairy Lights";
                case CookieEffect.CrowCompany: return "Crow Company";
                case CookieEffect.Gobstopper: return "Hard Nut";
                case CookieEffect.StaleStollen: return "Stale Stollen";
                case CookieEffect.Brittle: return "Brittle";
                case CookieEffect.Nausea: return "Eggnog";
                case CookieEffect.Regurgitate: return "Sour Stomach";
                case CookieEffect.VolatileStarlight: return "Sparkler";
                case CookieEffect.NothingQ: return "Nothing?";
                case CookieEffect.SwapSweet: return "Swap Cookie";
                case CookieEffect.ShrinkSherbet: return "Elf Cookie";
                case CookieEffect.BigBite: return "Big Bite";
                case CookieEffect.DoubleDip: return "Double Decker";
                case CookieEffect.ReindeerCompass: return "Reindeer Compass";
                case CookieEffect.PeekAPop: return "Snow Globe";
                case CookieEffect.StickyToffee: return "Sticky Honey";
                case CookieEffect.VentMint: return "Chimney Mint";
                case CookieEffect.FizzPop: return "Fresh Snow";
                case CookieEffect.HomingHumbug: return "Homing Humbug";
                case CookieEffect.TattletaleTaffy: return "Tattletale Tinsel";
                case CookieEffect.BrainFreeze: return "Brain Freeze";
                case CookieEffect.ReverseGummy: return "Black Ice";
                case CookieEffect.WrapperTrail: return "Crumb Trail";
                case CookieEffect.SugarCrash: return "Sugar Crash";
                case CookieEffect.CopycatCaramel: return "Copycat Cookie";
                case CookieEffect.GhostlyGum: return "Frosted Glass";
                case CookieEffect.SnowmanDisguise: return "Snowman Disguise";
                case CookieEffect.SnowballPocket: return "Snowball Pocket";
                case CookieEffect.HotChocolate: return "Hot Chocolate";
                case CookieEffect.FrostBreath: return "Frost Breath";
                case CookieEffect.NaughtyList: return "Naughty List";
                case CookieEffect.ThinIce: return "Thin Ice";
                case CookieEffect.Avalanche: return "Avalanche";
                case CookieEffect.FrozenPole: return "Frozen Pole";
                default: return fx.ToString();
            }
        }

        private static string Rounds(bool de) {
            int n = WinterCookies.MeetingsFor();
            if (de) return n == 1 ? "bis zum nächsten Meeting" : $"für {n} Meetings";
            return n == 1 ? "until the next meeting" : $"for {n} meetings";
        }

        internal static string Line(CookieEffect fx, bool imp, byte param) {
            bool de = WinterCookies.De();
            string r = Rounds(de);
            switch (fx) {
                case CookieEffect.IronTaffy:
                    return imp ? (de ? $"Der nächste Sheriff-Schuss auf dich scheitert ({r})." : $"The next Sheriff shot at you fails ({r}).")
                               : (de ? $"Der nächste Kill gegen dich scheitert ({r})." : $"The next kill on you fails ({r}).");
                case CookieEffect.SugarRush: return de ? "5 s lang 40 % schneller." : "40% faster for 5 s.";
                case CookieEffect.CinnamonStick: return de ? $"8 % schneller, {r}." : $"8% faster, {r}.";
                case CookieEffect.NightOwl: return de ? $"20 % mehr Sicht, {r}." : $"20% more vision, {r}.";
                case CookieEffect.ShortcutCaramel:
                    return imp ? (de ? "Deine Kill-Abklingzeit sinkt einmal um 2,5 s." : "Your kill cooldown drops by 2.5 s, once.")
                               : (de ? "Eine deiner Aufgaben ist erledigt." : "One of your tasks is done.");
                case CookieEffect.PrizeInside:
                    return imp ? (de ? "Die Sabotage-Abklingzeit steht auf 0." : "The sabotage cooldown is back to 0.")
                               : (de ? "Ein offener Aufgabenschritt hat sich selbst erledigt." : "An open task step finished itself.");
                case CookieEffect.GuidingMint: return de ? "20 s lang zeigt ein Pfeil zur nächsten Leiche." : "For 20 s an arrow points to the nearest body.";
                case CookieEffect.LuckyLolly: return de ? "Du hast einen Notfallknopf mehr." : "You get one more emergency meeting.";
                case CookieEffect.EchoDrop: return de ? "10 s lang siehst du Spieler im Umkreis von 6 m durch Wände." : "For 10 s you see players within 6 m through walls.";
                case CookieEffect.Fruitcake: return de ? "30 s lang 30 % langsamer." : "30% slower for 30 s.";
                case CookieEffect.FogFudge: return de ? "60 s lang 25 % weniger Sicht." : "25% less vision for 60 s.";
                case CookieEffect.ExtraChore:
                    return imp ? (de ? "Deine Kill-Abklingzeit wächst einmal um 2,5 s." : "Your kill cooldown grows by 2.5 s, once.")
                               : (de ? "Du hast eine Aufgabe mehr." : "You got one more task.");
                case CookieEffect.Hiccups: return de ? "60 s Schluckauf. Wer in der Nähe ist, hört ihn." : "60 s of hiccups. Players nearby can hear them.";
                case CookieEffect.LightsOut: return de ? "10 s lang gehen deine Lichter aus. Nur deine." : "Your lights go out for 10 s. Only yours.";
                case CookieEffect.Earmuffs: return de ? "60 s lang hörst du keine Spielgeräusche." : "No game sounds for you for 60 s.";
                case CookieEffect.Jinkies: return de ? "20 s lang verschwimmt deine Sicht." : "Your sight blurs for 20 s.";
                case CookieEffect.Butterfingers:
                    return imp ? (de ? "30 s lang kein Venten und kein Kill." : "No venting and no kill for 30 s.")
                               : (de ? "30 s lang kannst du keine Aufgaben öffnen." : "You cannot open tasks for 30 s.");
                case CookieEffect.Glowing: return de ? "60 s lang leuchtest du, auch im Dunkeln." : "You glow for 60 s, even in the dark.";
                case CookieEffect.CrowCompany: return de ? "30 s lang kreisen Krähen über dir. Alle sehen sie." : "Crows circle above you for 30 s. Everyone sees them.";
                case CookieEffect.Gobstopper: return de ? $"Dein Notfallknopf ist weg, {r}." : $"Your emergency button is gone, {r}.";
                case CookieEffect.StaleStollen: return de ? $"10 % langsamer, dafür gegen einen Kill gepanzert ({r})." : $"10% slower, but armored against one kill ({r}).";
                case CookieEffect.Brittle: return de ? $"15 % schneller, 20 % weniger Sicht, {r}." : $"15% faster, 20% less vision, {r}.";
                case CookieEffect.Nausea: return de ? "20 s lang schwankt dein Bild, dafür 20 % schneller." : "Your view sways for 20 s, but you are 20% faster.";
                case CookieEffect.Regurgitate: return de ? "Die Wirkung deines letzten Plätzchens ist weg." : "The effect of your last cookie is gone.";
                case CookieEffect.NothingQ: return de ? "Nichts passiert. Oder doch?" : "Nothing happens. Or does it?";
                case CookieEffect.SwapSweet: {
                    var t = Helpers.playerById(param);
                    string n = t != null && t.Data != null ? t.Data.PlayerName : "?";
                    return de ? $"30 s lang siehst du für alle aus wie {n}." : $"For 30 s you look like {n} to everyone.";
                }
                case CookieEffect.ShrinkSherbet: return de ? $"Du bist kleiner und 5 % schneller, {r}." : $"You are smaller and 5% faster, {r}.";
                case CookieEffect.BigBite: return de ? $"Du bist größer und 5 % langsamer, {r}." : $"You are bigger and 5% slower, {r}.";
                case CookieEffect.DoubleDip: return de ? "Deine Stimme zählt im nächsten Meeting doppelt." : "Your vote counts twice in the next meeting.";
                case CookieEffect.ReindeerCompass: return de ? "15 s lang zeigt ein Pfeil zum nächsten lebenden Spieler." : "For 15 s an arrow points to the nearest living player.";
                case CookieEffect.PeekAPop: return de ? "5 s lang siehst du die Admin-Karte." : "You see the admin map for 5 s.";
                case CookieEffect.StickyToffee: return de ? $"Wer dich tötet, klebt danach 5 s lang fest ({r})." : $"Whoever kills you is stuck for 5 s afterwards ({r}).";
                case CookieEffect.VentMint:
                    return imp ? (de ? $"Zwei Vents sind für dich verbunden, {r}." : $"Two vents are linked for you, {r}.")
                               : (de ? $"Du darfst einmal venten ({r})." : $"You may use a vent once ({r}).");
                case CookieEffect.FizzPop: return de ? "15 s lang siehst du die Fußspuren aller Spieler." : "For 15 s you see everyone's footprints.";
                case CookieEffect.HomingHumbug: return de ? $"Ein Knopf bringt dich einmal zurück zum Treffpunkt ({r})." : $"A button takes you back to the meeting spot once ({r}).";
                case CookieEffect.TattletaleTaffy: return de ? "Die Impostoren sehen dich 10 s lang, im nächsten Meeting alle, wo du warst." : "The impostors see you for 10 s, the next meeting tells everyone where you were.";
                case CookieEffect.BrainFreeze: return de ? "3 s lang eingefroren." : "Frozen for 3 s.";
                case CookieEffect.ReverseGummy: return de ? "10 s lang ist deine Steuerung vertauscht." : "Your controls are reversed for 10 s.";
                case CookieEffect.WrapperTrail: return de ? "30 s lang hinterlässt du eine Krümelspur." : "For 30 s you leave a trail of crumbs.";
                case CookieEffect.SugarCrash: return de ? "20 s lang 30 % schneller, dann 20 s lang 30 % langsamer." : "30% faster for 20 s, then 30% slower for 20 s.";
                case CookieEffect.GhostlyGum: return de ? "20 s lang bist du für alle halb durchsichtig." : "You are half see-through for everyone for 20 s.";
                case CookieEffect.SnowmanDisguise: return de ? $"Stehst du 2 s still, sehen alle nur einen Schneemann, bis du dich bewegst ({r})." : $"Stand still for 2 s and everybody sees a snowman until you move ({r}).";
                case CookieEffect.SnowballPocket: return de ? $"Drei Schneebälle (Rechtsklick). Ein Treffer bremst 3 s lang um 30 % ({r})." : $"Three snowballs (right-click). A hit slows by 30% for 3 s ({r}).";
                case CookieEffect.HotChocolate: return de ? $"Der nächste schlechte Plätzchen-Effekt prallt an dir ab ({r})." : $"The next bad cookie effect bounces off you ({r}).";
                case CookieEffect.FrostBreath: return de ? "20 s lang: Der erste Spieler, den du berührst, friert 3 s ein." : "For 20 s: the first player you touch freezes for 3 s.";
                case CookieEffect.NaughtyList: return de ? "Der Krampus kommt und jagt 20 s lang nur dich." : "The Krampus comes and hunts only you for 20 s.";
                case CookieEffect.ThinIce: return de ? "40 s lang: Stehst du 3 s still, bricht das Eis. 3 s eingefroren, deine Aufgabe schließt sich." : "For 40 s: stand still for 3 s and the ice breaks. Frozen for 3 s, your task closes.";
                case CookieEffect.Avalanche: return de ? "In 30 s fallen drei Schneebälle auf dich. Jeder bremst dich 2 s lang." : "Three snowballs fall on you within 30 s. Each slows you for 2 s.";
                case CookieEffect.FrozenPole:
                    return imp ? (de ? $"Nach deinem nächsten Kill klebst du 4 s fest ({r})." : $"After your next kill you are stuck for 4 s ({r}).")
                               : (de ? $"Nach deiner nächsten erledigten Aufgabe klebst du 4 s fest ({r})." : $"After your next finished task you are stuck for 4 s ({r}).");
                default: return "";
            }
        }

        // Good, bad or odd: only the colour of the name on the card.
        internal static Color Tint(CookieEffect fx) {
            switch (fx) {
                case CookieEffect.IronTaffy: case CookieEffect.SugarRush: case CookieEffect.CinnamonStick: case CookieEffect.NightOwl: case CookieEffect.ShortcutCaramel:
                case CookieEffect.PrizeInside: case CookieEffect.GuidingMint: case CookieEffect.LuckyLolly: case CookieEffect.EchoDrop:
                case CookieEffect.DoubleDip: case CookieEffect.ReindeerCompass: case CookieEffect.PeekAPop: case CookieEffect.StickyToffee: case CookieEffect.VentMint:
                case CookieEffect.FizzPop: case CookieEffect.HomingHumbug:
                case CookieEffect.SnowmanDisguise: case CookieEffect.SnowballPocket: case CookieEffect.HotChocolate: case CookieEffect.FrostBreath:
                    return Fast.Rgba(0.55f, 1f, 0.45f);
                case CookieEffect.Fruitcake: case CookieEffect.FogFudge: case CookieEffect.ExtraChore: case CookieEffect.Hiccups: case CookieEffect.LightsOut:
                case CookieEffect.Earmuffs: case CookieEffect.Jinkies: case CookieEffect.Butterfingers: case CookieEffect.Glowing: case CookieEffect.CrowCompany: case CookieEffect.Gobstopper:
                case CookieEffect.TattletaleTaffy: case CookieEffect.BrainFreeze: case CookieEffect.ReverseGummy: case CookieEffect.WrapperTrail:
                case CookieEffect.NaughtyList: case CookieEffect.ThinIce: case CookieEffect.Avalanche: case CookieEffect.FrozenPole:
                    return Fast.Rgba(1f, 0.45f, 0.4f);
                default:
                    return Fast.Rgba(0.85f, 0.6f, 1f);
            }
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ================================================================ drawing
        internal sealed class Canvas {
            public readonly int W, H;
            public readonly Color[] Px;
            public Canvas(int w, int h) { W = w; H = h; Px = new Color[w * h]; }

            private void Put(int x, int y, Color c, float cov) {
                if (x < 0 || y < 0 || x >= W || y >= H || cov <= 0f) return;
                float a = c.a * Mathf.Clamp01(cov);
                var d = Px[y * W + x];
                float oa = a + d.a * (1f - a);
                if (oa <= 0f) return;
                Px[y * W + x] = Fast.Rgba((c.r * a + d.r * d.a * (1f - a)) / oa, (c.g * a + d.g * d.a * (1f - a)) / oa, (c.b * a + d.b * d.a * (1f - a)) / oa, oa);
            }

            public void Ellipse(float cx, float cy, float rx, float ry, Color c) {
                for (int y = (int)(cy - ry - 2); y <= cy + ry + 2; y++)
                    for (int x = (int)(cx - rx - 2); x <= cx + rx + 2; x++) {
                        float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                        float d = (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
                        Put(x, y, c, 0.5f - d);
                    }
            }
            public void Disc(float cx, float cy, float r, Color c) => Ellipse(cx, cy, r, r, c);

            public void Ring(float cx, float cy, float rx, float ry, float w, Color c) {
                for (int y = (int)(cy - ry - w - 2); y <= cy + ry + w + 2; y++)
                    for (int x = (int)(cx - rx - w - 2); x <= cx + rx + w + 2; x++) {
                        float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                        float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
                        Put(x, y, c, w * 0.5f + 0.5f - d);
                    }
            }

            public void Line(float x0, float y0, float x1, float y1, float w, Color c) {
                float minx = Mathf.Min(x0, x1) - w - 2, maxx = Mathf.Max(x0, x1) + w + 2, miny = Mathf.Min(y0, y1) - w - 2, maxy = Mathf.Max(y0, y1) + w + 2;
                var a = Fast.V2(x0, y0); var ab = Fast.V2(x1 - x0, y1 - y0);
                float len2 = Mathf.Max(ab.sqrMagnitude, 0.0001f);
                for (int y = (int)miny; y <= maxy; y++)
                    for (int x = (int)minx; x <= maxx; x++) {
                        var p = Fast.V2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        float d = Fast.Dist(p, a + ab * t);
                        Put(x, y, c, w * 0.5f + 0.5f - d);
                    }
            }

            public void Rect(float x0, float y0, float x1, float y1, Color c) {
                for (int y = (int)y0 - 1; y <= y1 + 1; y++)
                    for (int x = (int)x0 - 1; x <= x1 + 1; x++) {
                        float cx = Mathf.Min(x + 1f, x1) - Mathf.Max(x, x0), cy = Mathf.Min(y + 1f, y1) - Mathf.Max(y, y0);
                        Put(x, y, c, Mathf.Clamp01(cx) * Mathf.Clamp01(cy));
                    }
            }

            public void Tri(float ax, float ay, float bx, float by, float cx, float cy, Color c) {
                float minx = Mathf.Min(ax, Mathf.Min(bx, cx)), maxx = Mathf.Max(ax, Mathf.Max(bx, cx));
                float miny = Mathf.Min(ay, Mathf.Min(by, cy)), maxy = Mathf.Max(ay, Mathf.Max(by, cy));
                for (int y = (int)miny - 1; y <= maxy + 1; y++)
                    for (int x = (int)minx - 1; x <= maxx + 1; x++) {
                        int hit = 0;
                        for (int s = 0; s < 4; s++) {
                            float px = x + 0.25f + 0.5f * (s & 1), py = y + 0.25f + 0.5f * (s >> 1);
                            float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
                            float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
                            float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
                            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                            if (!(neg && pos)) hit++;
                        }
                        Put(x, y, c, hit / 4f);
                    }
            }

            public void Erase(float cx, float cy, float r) {
                for (int y = (int)(cy - r - 2); y <= cy + r + 2; y++)
                    for (int x = (int)(cx - r - 2); x <= cx + r + 2; x++) {
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        float d = Fast.Dist(Fast.V2(x + 0.5f, y + 0.5f), Fast.V2(cx, cy)) - r;
                        float keep = Mathf.Clamp01(d + 0.5f);
                        var p = Px[y * W + x]; p.a *= keep; Px[y * W + x] = p;
                    }
            }

            // a dark rim around everything drawn (reads on any floor)
            public void Outline(Color c, int w) {
                var src = (Color[])Px.Clone();
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++) {
                        float best = 0f;
                        for (int oy = -w; oy <= w; oy++)
                            for (int ox = -w; ox <= w; ox++) {
                                int sx = x + ox, sy = y + oy;
                                if (sx < 0 || sy < 0 || sx >= W || sy >= H || ox * ox + oy * oy > w * w + 1) continue;
                                best = Mathf.Max(best, src[sy * W + sx].a);
                            }
                        var d = src[y * W + x];
                        if (best <= d.a) continue;
                        float a = best - d.a;          // rim only where the drawing is not
                        float oa = d.a + a * c.a;
                        Px[y * W + x] = Fast.Rgba(Mathf.Lerp(c.r, d.r, d.a / Mathf.Max(oa, 0.001f)), Mathf.Lerp(c.g, d.g, d.a / Mathf.Max(oa, 0.001f)), Mathf.Lerp(c.b, d.b, d.a / Mathf.Max(oa, 0.001f)), oa);
                    }
            }

            public Texture2D ToTexture(string name) {
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                Fast.Pixels(tex, Px);
                tex.Apply(false, false);
                return tex;
            }
        }

        internal static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        private static Texture2D[] kindTex;
        private static Sprite[] kindSprites;
        internal const float CookieWorldSize = 0.42f;

        internal static Texture2D KindTexture(int k) {
            if (kindTex == null || kindTex[k] == null) BuildKinds();
            return kindTex[k];
        }

        internal static Sprite KindSprite(int k) {
            if (kindSprites == null || kindSprites[k] == null) BuildKinds();
            return kindSprites[k];
        }

        // ---- artwork from the resources (Grafik-Lieferung 2026-10-20) ----
        private const string CookieRes = "UnknownsColdCase.Resources.cookies.";
        // Picture size of a cookie in the world. The 256 px pictures carry margin and the floor shadow, so the
        // cookie itself ends up about as big as the old 64 px drawing at CookieWorldSize.
        internal const float CookiePictureSize = 0.5f;
        // Where the floor sits in the picture (from the bottom): the baked shadow's middle.
        private const float CookieFloorPivot = 0.09f;
        private static bool[] kindIsPicture;

        /// <summary>File name of a kind's picture, e.g. cookie_burnt_cookie.png.</summary>
        internal static string KindFile(int k) =>
            "cookie_" + new string(WinterCookies.KindNames[k].ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray()) + ".png";

        // The pictures come from the asset repository (package "cookies_art", ColdCaseAssets); only the menu icon is in the
        // DLL. Asked for before the package is there (first start, download still running), a cookie gets its plain
        // runtime drawing; ArtArrived throws those away once the package is there.
        internal static byte[] ReadCookieRes(string file) {
            try { return ColdCaseAssets.Read(CookieRes + file); } catch { return null; }
        }

        private static bool artWaiting;

        // Built something without the pictures: build it again when they arrive.
        private static void WaitForArt() {
            if (artWaiting || ColdCaseAssets.Ready("cookies_")) return;
            artWaiting = true;
            ColdCaseAssets.WhenReady("cookies_", () => {
                artWaiting = false;
                kindTex = null; kindSprites = null; kindIsPicture = null;
                cardTried = false; cardSprite = null;
            });
        }

        // PNG -> DXT5 with mipmaps and without a CPU copy (same diet as the costume hats).
        internal static Texture2D LoadCookieTexture(string file) {
            try {
                var data = ReadCookieRes(file);
                if (data == null) return null;
                var tex = new Texture2D(2, 2, TextureFormat.ARGB32, true) { name = "cookie_" + file };
                if (!ImageConversion.LoadImage(tex, data, false)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                try { tex.Compress(true); } catch { }
                tex.Apply(false, true);
                tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                return tex;
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} picture {file} failed: {e.Message}");
                return null;
            }
        }

        private static Sprite cardSprite, menuIconSprite;
        private static bool cardTried, menuIconTried;

        /// <summary>The empty card (640x200), 1 unit wide; null without the resource.</summary>
        internal static Sprite CardSprite() {
            if (cardTried) return cardSprite;
            cardTried = true;
            var tex = LoadCookieTexture("cookie_card.png");
            if (tex == null) { WaitForArt(); return null; }
            cardSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            cardSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return cardSprite;
        }

        /// <summary>Cookie tin (128 px) for the menu; falls back to the Burnt Cookie.</summary>
        internal static Sprite MenuIcon() {
            if (menuIconTried) return menuIconSprite ?? KindSprite(WinterCookies.PoisonKind);
            menuIconTried = true;
            var tex = LoadCookieTexture("cookie_menu_icon.png");
            if (tex != null) {
                menuIconSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
                menuIconSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            }
            return menuIconSprite ?? KindSprite(WinterCookies.PoisonKind);
        }

        /// <summary>True when kind k shows the delivered picture (shadow included), false for the runtime drawing.</summary>
        internal static bool KindIsPicture(int k) {
            if (kindIsPicture == null) BuildKinds();
            return kindIsPicture[k];
        }

        private static void BuildKinds() {
            kindTex = new Texture2D[WinterCookies.KindCount + 1];
            kindSprites = new Sprite[WinterCookies.KindCount + 1];
            var isPic = new bool[WinterCookies.KindCount + 1];
            for (int k = 0; k <= WinterCookies.KindCount; k++) {
                var tex = LoadCookieTexture(KindFile(k));
                Sprite s;
                if (tex != null) {
                    kindTex[k] = tex;
                    isPic[k] = true;
                    s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, CookieFloorPivot), tex.width / CookiePictureSize);
                } else {
                    var cv = new Canvas(64, 64);
                    Draw(cv, k);
                    cv.Outline(C(0.08f, 0.04f, 0.1f), 2);
                    kindTex[k] = cv.ToTexture("cookie_" + k);
                    s = Sprite.Create(kindTex[k], new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f / CookieWorldSize);
                }
                s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                kindSprites[k] = s;
            }
            kindIsPicture = isPic;
            if (isPic.Any(pic => !pic)) WaitForArt();
        }

        // Only when a picture is missing from the resources: a plain round cookie, tinted per kind.
        private static void Draw(Canvas c, int k) {
            float h = (k * 0.071f) % 1f;
            var dough = k == WinterCookies.PoisonKind ? C(0.13f, 0.11f, 0.11f) : Color.HSVToRGB(0.06f + 0.05f * h, 0.55f, 0.85f - 0.2f * h);
            var chip = k == WinterCookies.PoisonKind ? C(0.3f, 0.26f, 0.26f) : C(0.36f, 0.2f, 0.1f);
            c.Disc(32, 32, 22, dough);
            c.Ellipse(25, 39, 6, 4, C(1f, 1f, 1f, 0.25f));
            for (int i = 0; i < 6; i++) {
                float a = i * 1.05f + k * 0.7f, r = i % 2 == 0 ? 12f : 6f;
                c.Disc(32 + Mathf.Cos(a) * r, 32 + Mathf.Sin(a) * r, 2.6f, chip);
            }
        }

        private static Sprite[] crowSprites;
        private static Sprite Crow(int frame) {
            if (crowSprites == null || crowSprites[0] == null) {
                crowSprites = new Sprite[2];
                for (int f = 0; f < 2; f++) {
                    var c = new Canvas(40, 26);
                    var b = C(0.07f, 0.06f, 0.09f);
                    if (f == 0) { c.Tri(13, 12, 24, 12, 9, 25, b); c.Tri(17, 12, 26, 12, 20, 23, C(0.13f, 0.12f, 0.16f)); }
                    else { c.Tri(13, 11, 24, 11, 8, 2, b); c.Tri(17, 11, 26, 11, 21, 3, C(0.13f, 0.12f, 0.16f)); }
                    c.Ellipse(19, 12, 8.5f, 4f, b);
                    c.Tri(9, 12, 3, 15, 3, 9, b);
                    c.Disc(28, 14, 4f, b);
                    c.Tri(31, 15.5f, 37, 14, 31, 12.5f, C(0.85f, 0.65f, 0.15f));
                    c.Disc(29, 15, 0.9f, C(1f, 0.9f, 0.4f));
                    var tex = c.ToTexture("cookie_crow" + f);
                    crowSprites[f] = Sprite.Create(tex, new Rect(0, 0, 40, 26), Fast.V2(0.5f, 0.5f), 40f / 0.42f);
                    crowSprites[f].hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                }
            }
            return crowSprites[frame & 1];
        }

        private static Sprite glowSprite, pixelSprite;
        internal static Sprite Glow() {
            if (glowSprite != null) return glowSprite;
            const int n = 96;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    px[y * n + x] = Fast.Rgba(1f, 1f, 1f, a * a);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            Fast.Pixels(tex, px);
            tex.Apply(false, false);
            glowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), Fast.V2(0.5f, 0.5f), n);      // 1 unit across
            glowSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return glowSprite;
        }

        internal static Sprite Pixel() {
            if (pixelSprite != null) return pixelSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Fast.White;
            Fast.Pixels(tex, px);
            tex.Apply(false, false);
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            pixelSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), Fast.V2(0.5f, 0.5f), 4f);    // 1 unit
            pixelSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return pixelSprite;
        }

        // ================================================================ world cookies
        private static GameObject cookieRoot;
        private static readonly Dictionary<byte, (GameObject go, SpriteRenderer sr, SpriteRenderer shadow, float phase, Transform art)> cookieObjs = new();

        internal static void RebuildCookies() {
            foreach (var o in cookieObjs.Values) if (o.go != null) UnityEngine.Object.Destroy(o.go);
            cookieObjs.Clear();
            if (WinterCookies.cookies.Count == 0 || ShipStatus.Instance == null) return;
            if (cookieRoot == null) cookieRoot = new GameObject("WinterCookiesCookies") { layer = 11 };
            foreach (var c in WinterCookies.cookies) {
                if (c.Eaten || c.Cab != CookieCabinets.None) continue;      // hidden in a cabinet
                var go = new GameObject("cookie" + c.Index) { layer = 11 };
                go.transform.SetParent(cookieRoot.transform, false);
                go.transform.position = new Vector3(c.Pos.x, c.Pos.y, c.Pos.y / 1000f + 0.0005f);
                SpriteRenderer shSr = null;
                if (!KindIsPicture(c.Kind)) {               // the pictures bring their own floor shadow
                    var sh = new GameObject("shadow") { layer = 11 };
                    sh.transform.SetParent(go.transform, false);
                    sh.transform.localPosition = new Vector3(0f, -0.17f, 0.0002f);
                    sh.transform.localScale = new Vector3(0.36f, 0.1f, 1f);
                    shSr = sh.AddComponent<SpriteRenderer>();
                    shSr.sprite = Glow();
                    shSr.color = new Color(0f, 0f, 0f, 0.55f);
                }
                var art = new GameObject("art") { layer = 11 };
                art.transform.SetParent(go.transform, false);
                var sr = art.AddComponent<SpriteRenderer>();
                sr.sprite = KindSprite(c.Kind);
                cookieObjs[c.Index] = (go, sr, shSr, c.Index * 0.77f, art.transform);
            }
        }

        internal static void RemoveCookie(WinterCookies.Cookie c) {
            if (c == null || !cookieObjs.TryGetValue(c.Index, out var o)) return;
            if (o.go != null) {
                Puff(o.go.transform.position, c.Kind);
                UnityEngine.Object.Destroy(o.go);
            }
            cookieObjs.Remove(c.Index);
        }

        private static readonly List<(SpriteRenderer sr, Vector3 v, float until)> puffs = new();
        private static void Puff(Vector3 at, byte kind) {
            try {
                var col = new[] { C(1f, 0.6f, 0.15f), C(0.7f, 0.35f, 0.95f), C(0.5f, 0.25f, 0.7f), C(1f, 1f, 1f), C(0.65f, 0.67f, 0.7f), C(0.6f, 0.25f, 0.8f),
                                   C(1f, 1f, 1f), C(1f, 0.93f, 0.55f), C(0.94f, 0.88f, 0.72f), C(0.4f, 0.9f, 0.3f), C(0.9f, 0.15f, 0.15f), C(0.64f, 0.78f, 0.52f) }[kind % 12];
                for (int i = 0; i < 7; i++) {
                    var go = new GameObject("puff") { layer = 11 };
                    go.transform.position = at + Fast.V3(0f, 0f, -0.01f);
                    go.transform.localScale = Fast.One3 * 0.09f;
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = Glow();
                    sr.color = col;
                    float ang = i / 7f * Mathf.PI * 2f;
                    puffs.Add((sr, Fast.V3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * 0.9f, Time.time + 0.45f));
                }
            } catch { }
        }

        // ================================================================ per frame
        internal static void Tick(bool meeting) {
            float t = ColdCaseFrame.Now;
            // cookies bob a little; the pictures (baked shadow, pivot on the floor) only breathe, so the shadow stays put
            foreach (var o in cookieObjs.Values) {
                if (!Fast.Alive(o.sr) || !o.sr.isVisible) continue;        // nobody sees the ones outside the picture
                if (!Fast.Alive(o.shadow)) {
                    float b = 0.035f * Mathf.Sin(t * 2.6f + o.phase);
                    o.art.localScale = Fast.V3(1f - b * 0.6f, 1f + b, 1f);
                    continue;
                }
                o.art.localPosition = Fast.V3(0f, 0.05f + 0.035f * Mathf.Sin(t * 2.6f + o.phase), 0f);
                o.art.localRotation = Fast.RotZ(6f * Mathf.Sin(t * 1.7f + o.phase));
            }
            for (int i = puffs.Count - 1; i >= 0; i--) {
                var p = puffs[i];
                bool alive = Fast.Alive(p.sr);
                if (!alive || t >= p.until) { if (alive) UnityEngine.Object.Destroy(p.sr.gameObject); puffs.RemoveAt(i); continue; }
                float dt = ColdCaseFrame.Dt;
                var tr = p.sr.transform; var at = tr.position;
                tr.position = Fast.V3(at.x + p.v.x * dt, at.y + p.v.y * dt, at.z);
                p.sr.color = Fast.Fade(p.sr.color, Mathf.Clamp01((p.until - t) / 0.45f));
            }
            TickPopup();
            TickHint();
            var lp = ColdCaseFrame.Me;
            if (meeting || lp is null) {
                HideScreenFx();
                TickCrows(true);
                TickGlow(true);
                return;
            }
            var mine = WinterCookies.active.TryGetValue(lp.PlayerId, out var l) ? l : null;
            TickStatus(mine);
            TickArrow(HasFx(mine, CookieEffect.GuidingMint) ? lp : null);
            TickEcho(HasFx(mine, CookieEffect.EchoDrop) ? lp : null);
            TickBlur(HasFx(mine, CookieEffect.Jinkies));
            TickSway(HasFx(mine, CookieEffect.Nausea));
            TickMute(HasFx(mine, CookieEffect.Earmuffs));
            TickFake(FirstFx(mine, CookieEffect.NothingQ));
            TickFlash();
            TickCrows(false);
            TickGlow(false);
            TickHiccups(lp);
        }

        internal static void OnEnd(ActiveCookie a) {
            // the per-frame drawers notice on their own; only camera and audio need an immediate hand back
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || a.Owner != lp.PlayerId) return;
            if (a.Fx == CookieEffect.Nausea) TickSway(false);
            if (a.Fx == CookieEffect.Earmuffs) TickMute(false);
            if (a.Fx == CookieEffect.Jinkies) TickBlur(false);
        }

        private static void HideScreenFx() {
            TickArrow(null);
            TickEcho(null);
            TickBlur(false);
            TickSway(false);
            TickMute(false);
            TickFake(null);
            TickStatus(null);
            FlashOff();
        }

        internal static void Clear() {
            HideScreenFx();
            foreach (var o in cookieObjs.Values) if (o.go != null) UnityEngine.Object.Destroy(o.go);
            cookieObjs.Clear();
            TickCrows(true, true);
            TickGlow(true, true);
            if (popupRoot != null) UnityEngine.Object.Destroy(popupRoot);
            popupRoot = null;
            if (hintText != null) hintText.gameObject.SetActive(false);
        }

        // ---- UI helpers (world -> UI camera mapping) ----
        internal static Camera UiCam() => ColdCaseFrame.UiCam;

        internal static bool ToUi(Vector3 world, out Vector3 ui) {
            ui = default;
            var main = ColdCaseFrame.Cam;
            var uiCam = UiCam();
            if (main is null || uiCam is null) return false;
            var vp = main.WorldToViewportPoint(world);
            ui = uiCam.ViewportToWorldPoint(Fast.V3(vp.x, vp.y, 10f));
            ui.z = -50f;
            return vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f;
        }

        internal static float UiPerWorld() {
            var main = ColdCaseFrame.Cam; var uiCam = UiCam();
            if (main is null || uiCam is null) return 1f;
            float size = main.orthographicSize;
            return size <= 0f ? 1f : uiCam.orthographicSize / size;
        }

        internal static SpriteRenderer UiSr(string name, Sprite s, int order) {
            var go = new GameObject(name) { layer = 5 };
            UnityEngine.Object.DontDestroyOnLoad(go);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        internal static void Cover(SpriteRenderer sr, float z) {
            var uiCam = UiCam();
            if (uiCam is null || !Fast.Alive(sr)) return;
            var c = uiCam.transform.position;
            var tr = sr.transform;
            tr.position = Fast.V3(c.x, c.y, z);
            float h = uiCam.orthographicSize * 2.2f;
            tr.localScale = Fast.V3(h * uiCam.aspect * 1.05f, h, 1f);
        }

        internal static TextMeshPro NewText(string name) {
            var hud = HudManager.InstanceExists ? HudManager.Instance : null;
            if (hud == null || hud.KillButton == null || hud.KillButton.cooldownTimerText == null) return null;
            var t = UnityEngine.Object.Instantiate(hud.KillButton.cooldownTimerText, hud.transform);
            t.name = name;
            t.enableWordWrapping = false;
            t.richText = true;
            t.gameObject.SetActive(true);
            return t;
        }

        // ================================================================ the eater's card
        private static GameObject popupRoot;
        private static TextMeshPro popupText, popupBody;      // popupBody only with the card picture
        private static SpriteRenderer popupIcon, popupBack;
        private static bool popupPicture;
        private static float popupAt;
        private const float PopupLife = 8f;      // 6.5 s until 2026-12-16, longer since the card explains the effect

        internal static void ShowPopup(byte kind, string kindName, CookieEffect shown, CookieEffect real, bool imp, byte param, string extra) {
            try {
                var hud = HudManager.InstanceExists ? HudManager.Instance : null;
                if (hud == null) return;
                if (popupRoot == null) {
                    popupRoot = new GameObject("CookieCard") { layer = 5 };
                    popupRoot.transform.SetParent(hud.transform, false);
                    var card = CardSprite();
                    popupPicture = card != null;
                    popupBack = UiSr("back", card ?? Pixel(), 300);
                    popupBack.transform.SetParent(popupRoot.transform, false);
                    popupIcon = UiSr("icon", KindSprite(0), 302);
                    popupIcon.transform.SetParent(popupRoot.transform, false);
                    popupText = NewText("CookieCardText");
                    if (popupText != null) {
                        popupText.transform.SetParent(popupRoot.transform, false);
                        popupText.alignment = TextAlignmentOptions.Left;
                        popupText.rectTransform.pivot = Fast.V2(0f, 0.5f);
                    }
                    if (popupPicture) {
                        popupBody = NewText("CookieCardBody");
                        if (popupBody != null) {
                            popupBody.transform.SetParent(popupRoot.transform, false);
                            popupBody.alignment = TextAlignmentOptions.TopLeft;
                            popupBody.rectTransform.pivot = Fast.V2(0f, 1f);
                        }
                        if (popupText != null) popupText.alignment = TextAlignmentOptions.BottomLeft;
                        // the card picture is opaque (order 300): both texts have to sort above it
                        if (popupText != null) popupText.sortingOrder = 305;
                        if (popupBody != null) popupBody.sortingOrder = 305;
                    }
                }
                popupIcon.sprite = KindSprite(kind);
                popupIcon.enabled = true;
                string name = CookieFx.Name(shown);
                var tint = Tint(real);
                string body;
                if (WinterCookies.IsStandIn(shown)) {
                    body = (WinterCookies.De() ? "wirkt wie " : "acts as ") + $"<color=#{Hex(Tint(real))}>{CookieFx.Name(real)}</color>: " + Line(real, imp, param);
                    tint = Tint(shown);
                } else body = Line(real, imp, param);
                if (!string.IsNullOrEmpty(extra)) body = real == CookieEffect.Regurgitate || real == CookieEffect.GuidingMint || real == CookieEffect.SwapSweet ? extra : body + " " + extra;
                // User 2026-10-21: the card names the cookie and the effect, without the line that explains it.
                // User 2026-12-16: a short description of what the snack did belongs on the card again (CardExplains).
                if (EffectsHidden && !CardExplains) {
                    string real2 = WinterCookies.IsStandIn(shown) ? $" <color=#{Hex(Tint(real))}>({CookieFx.Name(real)})</color>" : "";
                    SetCardText(kindName, $"<color=#{Hex(tint)}>{name}</color>{real2}", "");
                }
                else SetCardText(kindName, $"<color=#{Hex(tint)}>{name}</color>", body);
                popupAt = Time.time;
                popupShown = -1f;
                layoutNext = 0f;
                popupRoot.SetActive(true);
                LayoutPopup();
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} card failed: {e.Message}"); }
        }

        // User 2026-10-20: the card does not explain the effect. Since 2026-10-21 it names cookie and effect (no line
        // text). Kept as a switch so the explaining texts stay available.
        /// <summary>The card of a St. Nicholas boot (WinterBoots.cs): gift or rod, with the line that says what it does.</summary>
        internal static void ShowBootCard(bool isRod, string title, CookieEffect real, bool imp, byte param) {
            ShowPopup(0, title, real, real, imp, param, null);
            try {
                var pic = WinterBoots.CardSprite(isRod);
                if (popupIcon != null && pic != null) popupIcon.sprite = pic;
                SetCardText(title, $"<color=#{Hex(Tint(real))}>{Name(real)}</color>", Line(real, imp, param));
                LayoutPopup();
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} boot card failed: {e.Message}"); }
        }

        /// <summary>A Hot Chocolate took a bad effect: the card strikes the effect out.</summary>
        internal static void ShowBlockedCard(byte kind, string title, CookieEffect blocked, bool boot, bool rod) {
            ShowPopup(kind, title, CookieEffect.HotChocolate, CookieEffect.HotChocolate, false, byte.MaxValue, null);
            try {
                if (boot) { var pic = WinterBoots.CardSprite(rod); if (popupIcon != null && pic != null) popupIcon.sprite = pic; }
                SetCardText(title, $"<color=#{Hex(Tint(blocked))}><s>{Name(blocked)}</s></color>  <color=#{Hex(Tint(CookieEffect.HotChocolate))}>{Name(CookieEffect.HotChocolate)}</color>", "");
                LayoutPopup();
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} blocked card failed: {e.Message}"); }
        }

        internal static bool EffectsHidden => true;
        /// <summary>The eater's card carries the line that says what the snack did (since 2026-12-16). The "Saved" card
        /// still does not say which snack stopped the kill.</summary>
        internal static bool CardExplains => true;

        internal static string PoisonLine(bool de) => de
            ? "Dieses Plätzchen war tödlich. Deine Leiche liegt dort, wo du gegessen hast."
            : "This one was deadly. Your body lies where you ate it.";

        internal static void ShowPoisonCard() {
            ShowPopup(WinterCookies.PoisonKind, WinterCookies.KindNames[WinterCookies.PoisonKind], CookieEffect.NothingQ, CookieEffect.NothingQ, false, byte.MaxValue, null);
            if (popupText == null) return;
            bool de = WinterCookies.De();
            SetCardText(WinterCookies.KindNames[WinterCookies.PoisonKind], $"<color=#B98CFF>{(de ? "Tödlich" : "Deadly")}</color>", EffectsHidden && !CardExplains ? "" : PoisonLine(de));
        }

        // ---- a short line in the middle of the screen (an empty cabinet), only on the searcher's client ----
        private static TextMeshPro hintText;
        private static float hintAt = -100f;
        private const float HintLife = 2.2f;
        internal static string HintShown => hintText != null && hintText.gameObject.activeSelf ? hintText.text : "";

        private static bool hintSecret;
        /// <summary>secret: the line gives the player's role away. Unknown's Smokescreen shows "CookieHint" to the audience
        /// as a line everybody can get, so a secret one is a text of its own that is kept out of the stream.</summary>
        internal static void ShowHint(string text, bool secret = false) {
            try {
                if (hintText != null && hintSecret != secret) { UnityEngine.Object.Destroy(hintText.gameObject); hintText = null; }
                if (hintText == null) {
                    hintText = NewText(secret ? "CookieHintOwn" : "CookieHint");
                    if (hintText == null) return;
                    hintSecret = secret;
                    if (secret) StreamPrivate.Hide(hintText.gameObject);
                    hintText.alignment = TextAlignmentOptions.Center;
                    hintText.rectTransform.pivot = Fast.V2(0.5f, 0.5f);
                    hintText.rectTransform.sizeDelta = Fast.V2(10f, 2f);
                    hintText.sortingOrder = 305;
                }
                hintText.text = $"<color=#FFB060>{text}</color>";
                hintText.gameObject.SetActive(true);
                hintAt = Time.time;
                TickHint();
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} hint failed: {e.Message}"); }
        }

        /// <summary>Hint only, for callers that show a hint while the cookies are off (CookieFx.Tick does not run
        /// then, and without it the hint is never placed on screen nor hidden again).</summary>
        internal static void TickHintOnly() { try { TickHint(); } catch { } }

        private static void TickHint() {
            if (!Fast.Alive(hintText) || !hintText.gameObject.activeSelf) return;
            float t = Time.time - hintAt;
            var uiCam = UiCam();
            if (t > HintLife || uiCam == null || WinterCookies.InMeeting()) { hintText.gameObject.SetActive(false); return; }
            // with a minigame open the hint moves to the top edge instead of lying across the minigame
            bool minigame = false;
            try { minigame = Minigame.Instance != null; } catch { }
            var at = uiCam.ViewportToWorldPoint(Fast.V3(0.5f, minigame ? 0.945f : 0.64f, 10f));
            hintText.transform.position = Fast.V3(at.x, at.y + 0.08f * Mathf.Clamp01(t / 0.3f), -62f);
            hintText.transform.localScale = Fast.One3 * 0.62f;
            hintText.alpha = Mathf.Clamp01(t / 0.15f) * (1f - Mathf.Clamp01((t - (HintLife - 0.6f)) / 0.6f));
        }

        // Kind (small, orange) and effect name above the card's divider, the line below it. Without the card picture
        // all three go into one text as before.
        private static void SetCardText(string kindName, string nameRich, string body) {
            if (popupText == null) return;
            if (nameRich == null) {
                // name only (effects hidden): the cookie name as the title, the line below only when given
                popupText.text = $"<color=#FFB060>{kindName}</color>";
                if (popupBody != null) popupBody.text = body ?? "";
                else if (!string.IsNullOrEmpty(body)) popupText.text += $"\n<size=48%>{body}</size>";
                return;
            }
            if (popupPicture && popupBody != null) {
                popupText.text = $"<size=62%><color=#FFB060>{kindName}</color></size>\n{nameRich}";
                popupBody.text = body;
            } else popupText.text = $"<size=55%><color=#FFB060>{kindName}</color></size>\n{nameRich}\n<size=48%>{body}</size>";
        }

        // card picture layout in its own pixels (640x200, from the top left), see the Grafik-Lieferung
        private const float CardPxW = 640f, CardPxH = 200f;
        private const float CardIconX = 110f, CardIconY = 100f, CardIconPx = 150f;    // field x 26-194
        private const float CardTextX = 228f, CardTextR = 600f;                       // field x 210-614
        private const float CardTitleTop = 22f, CardTitleBottom = 70f, CardBodyTop = 84f, CardBodyBottom = 172f;

        private static float textBase = -1f;
        private static float iconScale = 1f, iconPop = 1f, layoutNext;      // the icon's size without the opening pop

        private static void LayoutPopup() {
            var uiCam = UiCam();
            if (uiCam == null || popupRoot == null) return;
            var top = uiCam.ViewportToWorldPoint(Fast.V3(0.5f, 0.8f, 10f));
            float w = uiCam.orthographicSize * uiCam.aspect;
            if (popupPicture) {
                float cw = Mathf.Min(3.9f, w * 1.0f), u = cw / CardPxW;     // 28.10. abends (ein Mitspieler): kleiner, vorher 5,8 / 1,5
                float l = top.x - cw / 2f, tp = top.y + CardPxH * u / 2f;
                Vector3 At(float px, float py, float z) => Fast.V3(l + px * u, tp - py * u, z);
                popupBack.transform.position = Fast.V3(top.x, top.y, -60f);
                popupBack.transform.localScale = Fast.V3(cw, cw, 1f);                  // sprite is 1 unit wide
                var isp = popupIcon.sprite;
                float pivotUp = isp != null && isp.rect.height > 0f ? 0.5f - isp.pivot.y / isp.rect.height : 0f;   // picture pivot sits on the floor
                popupIcon.transform.position = At(CardIconX, CardIconY + pivotUp * CardIconPx, -61f);
                float iconUnits = popupIcon.sprite != null ? popupIcon.sprite.bounds.size.x : 1f;
                iconScale = CardIconPx * u / Mathf.Max(iconUnits, 0.01f);
                popupIcon.transform.localScale = Fast.V3(iconScale, iconScale, iconScale);
                const float ts = 0.42f;
                if (popupText != null) {
                    if (textBase < 0f) textBase = popupText.fontSize;
                    popupText.transform.position = At(CardTextX, CardTitleBottom, -61f);
                    popupText.transform.localScale = Fast.One3 * ts;
                    popupText.rectTransform.pivot = Fast.V2(0f, 0f);
                    popupText.rectTransform.sizeDelta = Fast.V2((CardTextR - CardTextX) * u / ts, (CardTitleBottom - CardTitleTop) * u / ts);
                    popupText.enableWordWrapping = false;
                    popupText.enableAutoSizing = true;
                    popupText.fontSizeMax = textBase * 1.15f;
                    popupText.fontSizeMin = textBase * 0.3f;
                }
                if (popupBody != null) {
                    popupBody.transform.position = At(CardTextX, CardBodyTop, -61f);
                    popupBody.transform.localScale = Fast.One3 * ts;
                    popupBody.rectTransform.sizeDelta = Fast.V2((CardTextR - CardTextX) * u / ts, (CardBodyBottom - CardBodyTop) * u / ts);
                    popupBody.enableWordWrapping = true;
                    popupBody.enableAutoSizing = true;
                    popupBody.fontSizeMax = (textBase > 0f ? textBase : popupBody.fontSize) * 0.72f;
                    popupBody.fontSizeMin = (textBase > 0f ? textBase : popupBody.fontSize) * 0.22f;
                }
                return;
            }
            float cardW = Mathf.Min(7.2f, w * 1.7f), cardH = 1.25f;
            float left = top.x - cardW / 2f;
            popupBack.transform.position = Fast.V3(top.x, top.y, -60f);
            popupBack.transform.localScale = Fast.V3(cardW, cardH, 1f);
            popupIcon.transform.position = Fast.V3(left + 0.62f, top.y, -61f);
            iconScale = 0.95f / CookieWorldSize;
            popupIcon.transform.localScale = Fast.V3(iconScale, iconScale, iconScale);
            if (popupText != null) {
                popupText.transform.position = Fast.V3(left + 1.25f, top.y, -61f);
                popupText.transform.localScale = Fast.One3 * 0.42f;
                popupText.rectTransform.sizeDelta = Fast.V2((cardW - 1.4f) / 0.42f, 3f);
                popupText.enableWordWrapping = true;
            }
        }

        private static float popupShown = -1f;
        private static void TickPopup() {
            if (!Fast.Alive(popupRoot) || !popupRoot.activeSelf) return;
            float t = ColdCaseFrame.Now - popupAt;
            if (t > PopupLife || ColdCaseFrame.Meeting) { popupRoot.SetActive(false); return; }
            float a = Mathf.Clamp01(t / 0.25f) * (1f - Mathf.Clamp01((t - (PopupLife - 0.8f)) / 0.8f));
            // the card hangs on the HUD and is laid out when its text changes; the timer only catches a new window size
            bool laid = ColdCaseFrame.Now >= layoutNext;
            if (laid) { layoutNext = ColdCaseFrame.Now + 0.2f; LayoutPopup(); }
            float pop = 1f + 0.12f * Mathf.Max(0f, 1f - t / 0.25f);
            if (laid || pop != iconPop) {
                iconPop = pop;
                popupIcon.transform.localScale = Fast.V3(iconScale * pop, iconScale * pop, iconScale * pop);
            }
            if (a == popupShown) return;
            popupShown = a;
            popupBack.color = popupPicture ? Fast.Rgba(1f, 1f, 1f, a) : Fast.Rgba(0.07f, 0.04f, 0.1f, 0.82f * a);
            popupIcon.color = Fast.Rgba(1f, 1f, 1f, a);
            if (popupText != null) popupText.alpha = a;
            if (popupBody != null) popupBody.alpha = a;
        }

        // ---- running effects of the local player, left edge ----
        private static TextMeshPro statusText;
        // Per-frame helpers without LINQ or closures (audit 21.10.: a closure and a delegate every frame).
        private static bool HasFx(List<ActiveCookie> mine, CookieEffect fx) {
            if (mine == null) return false;
            foreach (var a in mine) if (a.Fx == fx) return true;
            return false;
        }
        private static bool AnyoneHas(CookieEffect fx) {
            foreach (var kv in WinterCookies.active) if (HasFx(kv.Value, fx)) return true;
            return false;
        }
        internal static ActiveCookie FirstFx(List<ActiveCookie> mine, CookieEffect fx) {
            if (mine == null) return null;
            foreach (var a in mine) if (a.Fx == fx) return a;
            return null;
        }
        // reused instead of a new set and a key copy per frame
        private static readonly HashSet<byte> wantBuf = new HashSet<byte>();
        private static readonly List<byte> keyBuf = new List<byte>();
        private static List<byte> KeysOf<T>(Dictionary<byte, T> d) { keyBuf.Clear(); keyBuf.AddRange(d.Keys); return keyBuf; }
        private static readonly System.Text.StringBuilder statusSb = new System.Text.StringBuilder();
        private static float statusNext;

        private static bool statusOn;
        private static void TickStatus(List<ActiveCookie> mine) {
            if (mine == null || mine.Count == 0) {
                if (!statusOn) return;
                statusOn = false;
                statusNext = 0f;
                if (Fast.Alive(statusText)) statusText.gameObject.SetActive(false);
                return;
            }
            if (statusOn && ColdCaseFrame.Now < statusNext && Fast.Alive(statusText)) return;   // the seconds shown change four times a second at most
            if (!Fast.Alive(statusText)) {
                statusText = NewText("CookieStatus");
                if (statusText == null) return;
                statusText.alignment = TextAlignmentOptions.TopLeft;
                statusText.rectTransform.pivot = Fast.V2(0f, 1f);
                statusText.rectTransform.sizeDelta = Fast.V2(12f, 6f);
            }
            var uiCam = UiCam();
            if (uiCam is null) return;
            statusOn = true;
            var p = uiCam.ViewportToWorldPoint(Fast.V3(0.012f, 0.6f, 10f));
            statusText.transform.position = Fast.V3(p.x, p.y, -55f);
            statusText.transform.localScale = Fast.One3 * 0.3f;
            statusText.gameObject.SetActive(true);
            statusNext = ColdCaseFrame.Now + 0.25f;
            var sb = statusSb;
            sb.Clear();
            bool de = WinterCookies.De();
            foreach (var a in mine) {
                string left = a.Fx == CookieEffect.SnowballPocket ? $"x{a.Count}" : a.Round ? (de ? $"{a.Meetings} M." : $"{a.Meetings} mtg")
                    : WinterCookies.IsMeetingBound(a.Fx) ? (de ? "Meeting" : "meeting") : $"{Mathf.CeilToInt(Mathf.Max(0f, a.Left))}s";
                sb.Append($"<color=#{Hex(Tint(a.Fx))}>{Name(a.Fx)}</color> <color=#FFFFFFAA>{left}</color>\n");
            }
            string s = sb.ToString();
            if (statusText.text != s) statusText.text = s;
        }

        // ---- Guiding Mint: TOR's edge arrow to the nearest body ----
        private static TheOtherRoles.Objects.Arrow mintArrow;
        internal static bool AnyBody() {
            try { return UnityEngine.Object.FindObjectsOfType<DeadBody>().Any(b => b != null && !b.Reported); } catch { return false; }
        }
        private static float mintSearch;
        private static Vector3 mintTarget;
        private static void TickArrow(PlayerControl lp) {
            if (lp == null) {
                if (mintArrow != null) { try { if (mintArrow.arrow != null) UnityEngine.Object.Destroy(mintArrow.arrow); } catch { } mintArrow = null; }
                return;
            }
            if (Time.time >= mintSearch) {
                mintSearch = Time.time + 0.5f;
                DeadBody best = null; float bd = float.MaxValue;
                foreach (var b in UnityEngine.Object.FindObjectsOfType<DeadBody>()) {
                    if (b == null || b.Reported) continue;
                    float d = Fast.Dist(lp.GetTruePosition(), b.transform.position);
                    if (d < bd) { bd = d; best = b; }
                }
                if (best == null) { TickArrow(null); return; }
                mintTarget = best.transform.position;
            }
            if (mintArrow == null) mintArrow = new TheOtherRoles.Objects.Arrow(Fast.Rgba(0.55f, 1f, 0.75f));
            mintArrow.Update(mintTarget);
            mintArrow.arrow.SetActive(true);
        }

        // ---- Echo Drop: white silhouettes of everyone within 6 m, above the shadow ----
        private static readonly Dictionary<byte, SpriteRenderer> echoes = new();
        private static Material silhouetteMat;
        private static void TickEcho(PlayerControl lp) {
            if (lp is null && echoes.Count == 0) return;
            var want = wantBuf; want.Clear();
            if (lp != null) {
                try {
                    if (silhouetteMat == null) {
                        var sh = Shader.Find("GUI/Text Shader");
                        if (sh != null) { silhouetteMat = new Material(sh); silhouetteMat.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset; }
                    }
                    float k = UiPerWorld();
                    float pulse = 0.5f + 0.15f * Mathf.Sin(Time.time * 6f);
                    var all = ColdCaseFrame.Players;
                    for (int i = 0; i < ColdCaseFrame.PlayerCount; i++) {
                        if (all[i].Me || !all[i].Alive || Fast.Dist(all[i].Pos, ColdCaseFrame.MePos) > 6f) continue;
                        var p = all[i].Pc;
                        var body = p.cosmetics?.currentBodySprite?.BodySprite;
                        if (body == null || body.sprite == null) continue;
                        if (!ToUi(body.transform.position, out var ui)) continue;
                        want.Add(p.PlayerId);
                        if (!echoes.TryGetValue(p.PlayerId, out var sr) || sr == null) {
                            sr = UiSr("echo" + p.PlayerId, body.sprite, 190);
                            StreamPrivate.Hide(sr);                 // players seen through walls
                            if (silhouetteMat != null) sr.material = silhouetteMat;
                            echoes[p.PlayerId] = sr;
                        }
                        sr.sprite = body.sprite;
                        sr.flipX = body.flipX;
                        sr.transform.position = ui;
                        sr.transform.localScale = body.transform.lossyScale * k;
                        sr.color = silhouetteMat != null ? Fast.Rgba(0.75f, 0.95f, 1f, pulse) : Fast.Rgba(0.3f, 0.4f, 0.5f, pulse);
                        sr.enabled = true;
                    }
                } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} echo: {e.Message}"); }
            }
            foreach (var id in KeysOf(echoes)) {
                if (want.Contains(id)) continue;
                if (echoes[id] != null) UnityEngine.Object.Destroy(echoes[id].gameObject);
                echoes.Remove(id);
            }
        }

        // ---- Jinkies: a second camera renders the view at a tenth of the resolution, drawn blurred over it ----
        private static Camera blurCam;
        private static RenderTexture blurRt;
        private static Texture2D blurTex;
        private static Sprite blurSpr;
        private static SpriteRenderer blurSr, blurSr2;
        // texture and sprite went with nothing before (a leak per Jinkies, audit 21.10.)
        private static void DropBlurTex() {
            if (blurSpr != null) { UnityEngine.Object.Destroy(blurSpr); blurSpr = null; }
            if (blurTex != null) { UnityEngine.Object.Destroy(blurTex); blurTex = null; }
        }
        private static bool blurFailed;
        private static void TickBlur(bool want) {
            if (!want || blurFailed) {
                if (blurSr != null) { UnityEngine.Object.Destroy(blurSr.gameObject); blurSr = null; }
                if (blurSr2 != null) { UnityEngine.Object.Destroy(blurSr2.gameObject); blurSr2 = null; }
                if (blurCam != null) { UnityEngine.Object.Destroy(blurCam.gameObject); blurCam = null; }
                if (blurRt != null) { blurRt.Release(); UnityEngine.Object.Destroy(blurRt); blurRt = null; }
                DropBlurTex();
                if (!want) blurFailed = false;
                return;
            }
            try {
                var main = Camera.main; var uiCam = UiCam();
                if (main == null || uiCam == null) return;
                int w = Mathf.Max(32, Screen.width / 12), h = Mathf.Max(18, Screen.height / 12);
                bool fresh = false;
                if (blurRt == null || blurRt.width != w || blurRt.height != h) {
                    if (blurRt != null) { blurRt.Release(); UnityEngine.Object.Destroy(blurRt); }
                    DropBlurTex();
                    fresh = true;
                    blurRt = new RenderTexture(w, h, 16) { filterMode = FilterMode.Bilinear };
                    blurTex = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    blurTex.hideFlags |= HideFlags.HideAndDontSave;
                    var spr = Sprite.Create(blurTex, new Rect(0, 0, w, h), Fast.V2(0.5f, 0.5f), h / (uiCam.orthographicSize * 2f));
                    spr.hideFlags |= HideFlags.HideAndDontSave;
                    blurSpr = spr;
                    if (blurSr == null) blurSr = UiSr("CookieBlur", spr, -1000); else blurSr.sprite = spr;
                    if (blurSr2 == null) blurSr2 = UiSr("CookieBlur2", spr, -999); else blurSr2.sprite = spr;
                }
                if (blurCam == null) {
                    var go = new GameObject("CookieBlurCam");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    blurCam = go.AddComponent<Camera>();
                    blurCam.enabled = false;
                }
                // the read-back stalls the GPU, so the blurred picture is renewed every second frame only:
                // a blur needs no full frame rate
                if (fresh || (Time.frameCount & 1) == 0) {
                    blurCam.CopyFrom(main);
                    blurCam.targetTexture = blurRt;
                    blurCam.Render();
                    var prev = RenderTexture.active;
                    RenderTexture.active = blurRt;
                    blurTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                    blurTex.Apply(false);
                    RenderTexture.active = prev;
                }
                var c = uiCam.transform.position;
                float t = Time.time;
                blurSr.transform.position = Fast.V3(c.x, c.y, -40f);
                blurSr.color = Fast.Rgba(1f, 1f, 1f, 0.93f);
                blurSr2.transform.position = Fast.V3(c.x + 0.12f * Mathf.Sin(t * 1.9f), c.y + 0.07f * Mathf.Cos(t * 1.3f), -40.5f);
                blurSr2.color = Fast.Rgba(1f, 1f, 1f, 0.4f);
            } catch (Exception e) {
                blurFailed = true;
                ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} blur failed: {e.Message}");
            }
        }

        // ---- Nausea: the main camera rolls slowly ----
        private static bool swaying;
        private static void TickSway(bool want) {
            if (!want && !swaying) return;
            var main = Camera.main;
            if (main == null) return;
            if (!want) {
                if (swaying) { main.transform.localRotation = Quaternion.identity; swaying = false; }
                return;
            }
            swaying = true;
            float t = Time.time;
            main.transform.localRotation = Fast.RotZ(6f * Mathf.Sin(t * 1.3f) + 2f * Mathf.Sin(t * 3.1f));
        }

        // ---- Earmuffs ----
        private static bool muted;
        private static float mutedFrom = 1f;
        private static void TickMute(bool want) {
            if (want && !muted) { mutedFrom = AudioListener.volume; AudioListener.volume = 0f; muted = true; }
            else if (!want && muted) { AudioListener.volume = mutedFrom <= 0.001f ? 1f : mutedFrom; muted = false; }
        }

        // The end screen and the main menu have no HUD, so no Tick turns the sound back on: a round that
        // ended under Earmuffs had a silent jingle and a silent menu until the next lobby (audit 21.10.).
        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
        static class UnmuteAtGameEndPatch {
            [HarmonyPrefix]
            public static void Prefix() { try { TickMute(false); } catch { } }
        }

        [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
        static class UnmuteInMenuPatch {
            public static void Postfix() { try { TickMute(false); } catch { } }
        }

        // ---- Nothing?: a fake sabotage only the eater sees ----
        private static SpriteRenderer fakeSr;
        private static ActiveCookie fake;
        private static float fakeBeep;
        private static bool fakeOn;
        internal static string FakeTaskLine() {
            if (fake == null || WinterCookies.InMeeting()) return null;
            float since = Time.time - fake.Started;
            if (since < 2f) return null;
            int left = Mathf.Max(1, Mathf.CeilToInt(30f - since));
            bool de = WinterCookies.De();
            switch (fake.P1) {
                case 0: return $"<color=#FF0000FF>{(de ? "Reaktorschmelze in" : "Reactor Meltdown in")} {left} (0/2)</color>";
                case 1: return $"<color=#FF0000FF>{(de ? "Licht reparieren" : "Fix Lights")} (0%)</color>";
                case 2: return $"<color=#FF0000FF>{(de ? "Sauerstoff erschöpft in" : "Oxygen depleted in")} {left} (0/2)</color>";
                default: return $"<color=#FF0000FF>{(de ? "Kommunikation sabotiert" : "Comms Sabotaged")}</color>";
            }
        }

        private static void TickFake(ActiveCookie a) {
            fake = a;
            if (a == null && !fakeOn) return;
            bool red = a != null && (a.P1 == 0 || a.P1 == 2) && Time.time - a.Started >= 2f;
            fakeOn = red;
            if (!red) { if (Fast.Alive(fakeSr)) fakeSr.enabled = false; return; }
            if (fakeSr == null) fakeSr = UiSr("CookieFakeAlarm", Pixel(), 150);
            Cover(fakeSr, -48f);
            float s = Mathf.Sin((Time.time - a.Started) * Mathf.PI);
            fakeSr.color = Fast.Rgba(1f, 0f, 0f, (ColdCasePlugin.Calm ? 0.1f : 0.28f) * s * s);
            fakeSr.enabled = true;
            if (Time.time >= fakeBeep) { fakeBeep = Time.time + 1f; Play(Alarm(), 0.55f, 0f); }
        }

        // ---- shield flash for the saved player ----
        private static SpriteRenderer flashSr;
        private static float flashAt = -10f;
        private static Color flashColor;
        internal static void ShieldFlash(CookieEffect fx) {
            flashAt = Time.time;
            flashColor = fx == CookieEffect.StaleStollen ? Fast.Rgba(1f, 0.85f, 0.4f) : Fast.Rgba(0.7f, 0.85f, 1f);
            try {
                ShowPopup(0, WinterCookies.De() ? "Gerettet" : "Saved", fx, fx, false, byte.MaxValue,
                    WinterCookies.De() ? "Ein Kill gegen dich ist gescheitert." : "A kill on you just failed.");
                // effects hidden: say that a kill failed, not which cookie stopped it (and no cookie picture)
                if (EffectsHidden && popupIcon != null) popupIcon.enabled = false;
                if (EffectsHidden) SetCardText(WinterCookies.De() ? "Gerettet" : "Saved", null,
                    WinterCookies.De() ? "Ein Kill gegen dich ist gescheitert." : "A kill on you just failed.");
            } catch { }
        }
        private static bool flashOn;
        private static void FlashOff() {
            if (!flashOn) return;
            flashOn = false;
            if (Fast.Alive(flashSr)) flashSr.enabled = false;
        }
        private static void TickFlash() {
            float t = ColdCaseFrame.Now - flashAt;
            if (t > 0.9f) { FlashOff(); return; }
            flashOn = true;
            if (flashSr == null) { flashSr = UiSr("CookieFlash", Pixel(), 160); StreamPrivate.Hide(flashSr); }   // only the saved player knows
            Cover(flashSr, -49f);
            flashSr.color = Fast.Rgba(flashColor.r, flashColor.g, flashColor.b, (ColdCasePlugin.Calm ? 0.12f : 0.45f) * (1f - t / 0.9f));
            flashSr.enabled = true;
        }

        // ---- Glowing (every client): a soft halo above the shadow, within normal sight of the viewer ----
        private static readonly Dictionary<byte, SpriteRenderer> glows = new();
        private static void TickGlow(bool hide, bool destroy = false) {
            if (glows.Count == 0 && (hide || !AnyoneHas(CookieEffect.Glowing))) return;
            var want = wantBuf; want.Clear();
            if (!hide && ColdCaseFrame.Me is not null) {
                float reach = 6f;
                try { reach = Mathf.Max(4f, ShipStatus.Instance.MaxLightRadius * GameOptionsManager.Instance.currentNormalGameOptions.CrewLightMod * 1.2f); } catch { }
                float k = UiPerWorld();
                foreach (var kv in WinterCookies.active) {
                    if (!HasFx(kv.Value, CookieEffect.Glowing)) continue;
                    ref readonly var p = ref ColdCaseFrame.Find(kv.Key);
                    if (!p.Alive || p.InVent) continue;
                    if (!p.Me && Fast.Dist(p.Pos, ColdCaseFrame.MePos) > reach) continue;
                    if (!ToUi(Fast.V3(p.Pos.x, p.Pos.y + 0.3f, 0f), out var ui)) continue;
                    want.Add(kv.Key);
                    if (!glows.TryGetValue(kv.Key, out var sr) || !Fast.Alive(sr)) {
                        sr = UiSr("glow" + kv.Key, Glow(), 185);
                        sr.color = Fast.Rgba(0.75f, 1f, 0.45f, 0.32f);
                        glows[kv.Key] = sr;
                    }
                    float s = 1.9f * k * (1f + 0.08f * Mathf.Sin(ColdCaseFrame.Now * 3f + kv.Key));
                    var tr = sr.transform;
                    tr.position = Fast.V3(ui.x, ui.y, ui.z + 0.5f);
                    tr.localScale = Fast.V3(s, s, s);
                    sr.enabled = true;
                }
            }
            foreach (var id in KeysOf(glows)) {
                if (want.Contains(id)) continue;
                if (glows[id] != null) { if (destroy || !WinterCookies.Has(id, CookieEffect.Glowing)) UnityEngine.Object.Destroy(glows[id].gameObject); else { glows[id].enabled = false; continue; } }
                glows.Remove(id);
            }
        }

        // ---- Crow Company (every client): three crows circling over the eater, world layer ----
        private static readonly Dictionary<byte, SpriteRenderer[]> crows = new();
        private static void TickCrows(bool hide, bool destroy = false) {
            if (crows.Count == 0 && (hide || !AnyoneHas(CookieEffect.CrowCompany))) return;
            var want = wantBuf; want.Clear();
            if (!hide) {
                foreach (var kv in WinterCookies.active) {
                    if (!HasFx(kv.Value, CookieEffect.CrowCompany)) continue;
                    ref readonly var p = ref ColdCaseFrame.Find(kv.Key);
                    if (!p.Alive) continue;
                    want.Add(kv.Key);
                    if (!crows.TryGetValue(kv.Key, out var srs) || srs == null || !Fast.Alive(srs[0])) {
                        srs = new SpriteRenderer[3];
                        for (int i = 0; i < 3; i++) {
                            var go = new GameObject("crow") { layer = 11 };
                            srs[i] = go.AddComponent<SpriteRenderer>();
                        }
                        crows[kv.Key] = srs;
                    }
                    var c = p.Pos;
                    float t = ColdCaseFrame.Now, z = p.Pc.transform.position.z - 0.5f;
                    for (int i = 0; i < 3; i++) {
                        float ang = t * 1.8f + i * (Mathf.PI * 2f / 3f);
                        float r = 0.62f + 0.08f * Mathf.Sin(t * 2.3f + i);
                        var sr = srs[i];
                        sr.transform.position = Fast.V3(c.x + Mathf.Cos(ang) * r, c.y + 1.05f + Mathf.Sin(ang) * r * 0.35f + 0.06f * Mathf.Sin(t * 5f + i), z);
                        sr.sprite = Crow(((int)(t * 7f) + i) & 1);
                        sr.flipX = Mathf.Sin(ang) > 0f;       // nose along the flight direction
                        sr.enabled = !p.InVent;
                    }
                }
            }
            foreach (var id in KeysOf(crows)) {
                if (want.Contains(id)) continue;
                bool keep = !destroy && WinterCookies.Has(id, CookieEffect.CrowCompany);
                foreach (var sr in crows[id]) if (sr != null) { if (keep) sr.enabled = false; else UnityEngine.Object.Destroy(sr.gameObject); }
                if (!keep) crows.Remove(id);
            }
        }

        // ---- Hiccups (every client): a hic every 8 s, loud for the eater, by distance and side for the others ----
        private static void TickHiccups(PlayerControl lp) {
            foreach (var kv in WinterCookies.active) {
                var a = FirstFx(kv.Value, CookieEffect.Hiccups);
                if (a == null || ColdCaseFrame.Now < a.Next) continue;
                a.Next = Time.time + 8f;
                var p = Helpers.playerById(kv.Key);
                if (!WinterCookies.IsAlive(p)) continue;
                float vol, pan = 0f;
                if (p == lp) vol = 0.9f;
                else {
                    var d = p.GetTruePosition() - lp.GetTruePosition();
                    vol = 0.9f * Mathf.Clamp01(1f - d.magnitude / 7f);
                    pan = Mathf.Clamp(d.x / 5f, -1f, 1f);
                }
                if (vol < 0.04f) continue;
                Play(Hic(), vol, pan);
                ColdCasePlugin.Logger?.LogInfo(FormattableString.Invariant($"{LogPrefix} hic of player {kv.Key} (volume {vol:F2})."));
            }
        }

        // ================================================================ sounds (synthesised once)
        private static AudioClip hicClip, munchClip, alarmClip;

        internal static void Play(AudioClip clip, float vol, float pan) {
            try {
                if (clip == null || !Constants.ShouldPlaySfx() || SoundManager.Instance == null) return;
                var src = SoundManager.Instance.PlaySound(clip, false, vol);
                if (src != null) src.panStereo = pan;
            } catch { }
        }

        internal static AudioClip MakeClip(string name, float len, Func<float, float, float> f) {
            const int rate = 44100;
            int n = (int)(rate * len);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f((float)i / rate, len), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            Fast.Samples(clip, data);
            clip.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return clip;
        }

        private static AudioClip Hic() {
            if (hicClip != null) return hicClip;
            hicClip = CcSfx.Clip("hiccup");
            if (hicClip != null) return hicClip;
            var noise = new System.Random(11);
            double ph = 0;
            hicClip = MakeClip("cookie_hic", 0.22f, (t, len) => {
                // a glottal click, then a quick rising "ic"
                float click = t < 0.012f ? ((float)noise.NextDouble() * 2f - 1f) * (1f - t / 0.012f) : 0f;
                float f = Mathf.Lerp(330f, 720f, Mathf.Clamp01((t - 0.01f) / 0.09f));
                ph += 2 * Math.PI * f / 44100;
                float env = Mathf.Clamp01((t - 0.008f) / 0.01f) * Mathf.Clamp01((len - t) / 0.12f) * Mathf.Exp(-t * 9f);
                float voice = (float)(Math.Sin(ph) + 0.35 * Math.Sin(ph * 2) + 0.15 * Math.Sin(ph * 3));
                return 0.8f * click + 0.55f * env * voice;
            });
            return hicClip;
        }

        internal static void Munch() {
            if (munchClip == null) munchClip = CcSfx.Clip("munch_treat");
            if (munchClip == null) {
                var noise = new System.Random(3);
                float lp = 0f;
                munchClip = MakeClip("cookie_munch", 0.45f, (t, len) => {
                    // three crunches
                    float e = 0f;
                    foreach (float s in new[] { 0f, 0.13f, 0.27f }) { float u = t - s; if (u >= 0f) e += Mathf.Exp(-u * 38f); }
                    lp += (((float)noise.NextDouble() * 2f - 1f) - lp) * 0.45f;
                    return 0.7f * e * lp;
                });
            }
            Play(munchClip, 0.8f, 0f);
        }

        // the game's own sabotage siren: loaded by the game, nothing of it ships with this mod
        private static AudioClip Alarm() {
            try {
                var ship = ShipStatus.Instance;
                if (ship != null && ship.SabotageSound != null) return ship.SabotageSound;
            } catch { }
            if (alarmClip != null) return alarmClip;
            double ph = 0;
            alarmClip = MakeClip("cookie_alarm", 0.5f, (t, len) => {
                float f = t < 0.25f ? 880f : 660f;
                ph += 2 * Math.PI * f / 44100;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((len - t) / 0.05f);
                return 0.35f * env * (Math.Sin(ph) > 0 ? 1f : -1f);
            });
            return alarmClip;
        }
    }

    /// <summary>The Use button next to a cookie or a cabinet (AtlasUse's pattern: re-applied every frame, click through
    /// a listener on the PassiveButton plus the E key; vanilla targets such as consoles win).</summary>
    internal static class CookieUse {
        private static bool owned;
        private static IntPtr hooked;
        private static WinterCookies.Cookie current;
        private static CookieCabinets.Cabinet currentCab;
        private static readonly Dictionary<int, Sprite> icons = new();
        private static float iconWidth = -1f;
        internal static bool Owned => owned;
        internal static string Label => owned && HudManager.InstanceExists && HudManager.Instance.UseButton?.buttonLabelText != null ? HudManager.Instance.UseButton.buttonLabelText.text : "";
        internal static float IconWidth => iconWidth > 0f ? iconWidth : 1f;

        internal static void Tick() {
            if (WinterCookies.cookies.Count == 0 && !CookieCabinets.Any) { Release(); return; }
            var hud = ColdCaseFrame.Hud;
            var ub = hud is null ? null : hud.UseButton;
            var lp = ColdCaseFrame.Me;
            WinterCookies.Cookie c = null;
            CookieCabinets.Cabinet cab = null;
            // the distances first: they cost nothing, the questions to the game do
            if (!ColdCaseFrame.MeDead) {
                c = WinterCookies.NearestCookie(ColdCaseFrame.MePos, out float d);
                if (c != null && d > WinterCookies.Range()) c = null;
                if (c == null) cab = CookieCabinets.Target(ColdCaseFrame.MePos);
            }
            if ((c != null || cab != null) && !(Fast.Alive(ub) && WinterCookies.IsAlive(lp) && lp.CanMove && !lp.inVent && !Fast.Alive(Minigame.Instance)
                && ub.currentTarget is null && !CookieCabinets.AtlasOwnsUse())) { c = null; cab = null; }
            CookieCabinets.TickSearch(lp, ub, cab);
            if (c == null && cab == null) { Release(); return; }
            try {
                if (hooked != ub.Pointer) {
                    var pb = ub.GetComponent<PassiveButton>();
                    if (pb != null) pb.OnClick.AddListener((Action)OnClick);
                    hooked = ub.Pointer;
                }
                PetYield.Take(hud);
                if (iconWidth < 0f && ub.graphic != null && ub.graphic.sprite != null) iconWidth = ub.graphic.sprite.bounds.size.x;
                ub.SetEnabled();
                owned = true;
                current = c;
                currentCab = cab;
                // LatePaint puts sprite and label on the button at the end of this same HudManager.Update
                if (c != null && Input.GetKeyDown(KeyCode.E) && KeyboardFree()) OnClick();
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{WinterCookies.LogPrefix} use button: {e.Message}"); }
        }

        // Sprite and label again at the very end of HudManager.Update: other postfixes in the same frame (and the
        // vanilla target refresh) set the button back to USE, which left the cookie offering "USE" now and then.
        // Setting a label turns the word into a fresh Il2Cpp string: only when somebody else changed it.
        private static void Look(ActionButton ub, Sprite s, string word) {
            var g = ub.graphic;
            if (Fast.Alive(g)) g.sprite = s;
            var l = ub.buttonLabelText;
            if (Fast.Alive(l) && l.text != word) l.text = word;
        }

        private static void Paint(ActionButton ub) {
            if (currentCab != null) {
                Look(ub, CookieCabinets.SearchIcon(), WinterCookies.De() ? "DURCHSUCHEN" : "SEARCH");
                try { ub.SetCooldownFill(CookieCabinets.Searching ? 1f - CookieCabinets.Progress : 0f); } catch { }
                return;
            }
            if (current == null) return;
            var lp = CookiePlus.BagOn() ? PlayerControl.LocalPlayer : null;
            bool take = Fast.Alive(lp) && CookiePlus.BagCount(lp.PlayerId) < CookiePlus.BagSize;
            Look(ub, Icon(current.Kind), take ? (WinterCookies.De() ? "NEHMEN" : "TAKE") : (WinterCookies.De() ? "ESSEN" : "EAT"));
        }

        [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
        private static class LatePaint {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(HudManager __instance) {
                try {
                    if (!owned || (current == null && currentCab == null) || __instance.UseButton == null) return;
                    if (__instance.UseButton.currentTarget != null) { owned = false; current = null; currentCab = null; return; }
                    Paint(__instance.UseButton);
                    // Use und Pet liegen auf demselben Platz; schaltet das Spiel den Pet-Knopf spaeter im Frame wieder ein,
                    // lagen SEARCH und Pet uebereinander (Feedback eines Mitspielers 28.10., n7)
                    PetYield.Take(__instance);
                } catch { }
            }
        }

        internal static void Release() {
            current = null;
            bool hadCab = currentCab != null;
            currentCab = null;
            if (!owned) return;
            owned = false;
            try {
                if (!HudManager.InstanceExists) return;
                if (hadCab) HudManager.Instance.UseButton.SetCooldownFill(0f);
                HudManager.Instance.UseButton.SetTarget(null);
            } catch { }
        }

        internal static bool KeyboardFree() {
            try {
                var chat = HudManager.InstanceExists ? HudManager.Instance.Chat : null;
                if (chat != null && chat.IsOpenOrOpening) return false;
                if (MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen) return false;
                if (Minigame.Instance != null) return false;
            } catch { }
            return true;
        }

        private static Sprite Icon(int kind) {
            if (icons.TryGetValue(kind, out var s) && s != null) return s;
            float w = iconWidth > 0f ? iconWidth : 1f;
            var tex = CookieFx.KindTexture(kind);
            // the pictures carry margin and shadow: let them fill a little more of the button
            float fill = CookieFx.KindIsPicture(kind) ? 1.05f : 0.85f;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Fast.V2(0.5f, 0.5f), tex.width / (w * fill));
            s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            icons[kind] = s;
            return s;
        }

        internal static void OnClick() {
            if (!owned) return;
            if (currentCab != null) { CookieCabinets.OnClick(currentCab); return; }
            if (current == null) return;
            var c = current;
            current = null;
            if (CookiePlus.BagOn() && PlayerControl.LocalPlayer != null && CookiePlus.BagCount(PlayerControl.LocalPlayer.PlayerId) < CookiePlus.BagSize) CookiePlus.RequestTake(c);
            else WinterCookies.RequestEat(c);
        }
    }

    /// <summary>Our Use actions come before petting (User 06.11.: E at a cookie petted the pet instead). The game turns
    /// the pet button back on after every physics step when it sees nothing to use itself (PlayerControl.FixedUpdate ->
    /// HudManager.ToggleUseAndPetButton), i.e. before the frame's keys and clicks are handled. Petting only runs through
    /// PetButton.DoClick -> PlayerControl.TryPet, and DoClick stops while the pet button is inactive (read in
    /// GameAssembly). So while cookie, cabinet or BOO! own the Use button, the pet button goes away right after each
    /// physics step as well; the game shows it again by itself one physics step after the offer ends.</summary>
    internal static class PetYield {
        internal static void Take(HudManager hud) {
            if (hud == null) return;
            var ub = hud.UseButton;
            var pet = hud.PetButton;
            if (ub != null && !ub.gameObject.activeSelf) ub.gameObject.SetActive(true);
            if (pet != null && pet.gameObject.activeSelf) pet.gameObject.SetActive(false);
        }

        // TOR patches PlayerControl.FixedUpdate itself, so no Il2Cpp dedup risk here
        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixedUpdate))]
        private static class AfterPhysics {
            private static UseButton useButton;
            private static void Postfix(PlayerControl __instance) {
                try {
                    if (!ColdCaseFrame.IsMe(__instance)) return;
                    var hud = ColdCaseFrame.Hud;
                    if (hud is null) return;
                    // 06.11. (User: "man muss erst den Pet-Knopf druecken, um Suessigkeiten aufzuheben"): while the pet
                    // button shows, the game never calls UseButton.SetTarget, so the Use button kept its last target (a
                    // console from before, the lobby laptop) and every offer here saw "the game has a target" until a pet
                    // flipped the swap once. Clear it the way the game does every step for players without a pet.
                    if (!Fast.Alive(useButton)) useButton = hud.UseButton;
                    var ub = useButton;
                    if (Fast.Alive(ub) && ub.currentTarget is not null && __instance.CanMove && __instance.closest is null) ub.SetTarget(null);
                    if (CookieUse.Owned) Take(hud);
                } catch { }
            }
        }
    }
}
