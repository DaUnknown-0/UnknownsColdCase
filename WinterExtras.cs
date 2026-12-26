// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterExtras - the small winter features for the December lobbies (user picked them on 2026-12-04): what they
 * share lives here.
 *
 *   - Host options (TOR settings, General tab, block "Cold Case: Winter Extras", ids 2230-2249, see ID-Registry.md).
 *     2236-2238 are the Krampus event (WinterKrampus.cs).
 *     Looks only (snowman bodies, lobby snowballs) default to on, everything with an effect on the round defaults to
 *     off and joins the start check (ColdCaseHandshake.AddFeature), so the host cannot start while somebody lacks the mod.
 *   - One HudManager.Update postfix that ticks every feature (each in its own try, one broken feature must not take
 *     the others down).
 *   - WinterCanvas: a small painter for runtime artwork in the game's look (flat fill, one shadow tone, dark outline),
 *     drawn from distance functions with soft edges. No image files, so nothing to ship in an asset release.
 */

using System;
using HarmonyLib;
using TheOtherRoles;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterExtras {
        public static CustomOption SnowmanBodies, SnowmanDelay, Footprints, FootprintTime, LobbySnowballs, SnowballSounds, NicholasBoots, KrampusEvent, KrampusEarliest, KrampusHunt;

        private static bool created;
        internal static void CreateOptions() {
            if (created) return;
            created = true;
            try {
                var g = CustomOption.CustomOptionType.General;
                SnowmanBodies = CustomOption.Create(2230, g, "Snowman Bodies", true, null, true, null, "Cold Case: Winter Extras");
                SnowmanDelay = CustomOption.Create(2231, g, "Seconds Until A Body Snows Over", 6f, 2f, 30f, 2f, SnowmanBodies);
                Footprints = CustomOption.Create(2232, g, "Footprints In The Snow", false);
                FootprintTime = CustomOption.Create(2233, g, "Seconds A Footprint Stays", 5f, 2f, 12f, 1f, Footprints);
                LobbySnowballs = CustomOption.Create(2234, g, "Lobby Snowball Fight", true);
                // Feedback 18.12. (Lobby-Clip): ein Wurfgeraeusch und ein "Aua" beim Treffer; gilt auch fuer die Schneebaelle der Plaetzchen
                SnowballSounds = CustomOption.Create(2239, g, "Snowball Sounds", true);
                WinterTree.CreateOptions();            // option 2245
                WinterNewYear.CreateOptions();         // option 2246
                NicholasBoots = CustomOption.Create(2235, g, "St. Nicholas Boots (First Round)", false);
                KrampusEvent = CustomOption.Create(2236, g, "Krampus Event", false);
                KrampusEarliest = CustomOption.Create(2237, g, "Earliest Seconds Into A Round", 40f, 20f, 120f, 10f, KrampusEvent);
                KrampusHunt = CustomOption.Create(2238, g, "Seconds The Krampus Hunts", 40f, 20f, 90f, 5f, KrampusEvent);
                WinterMistletoe.CreateOptions();       // options 2240-2241, subs 33-34
                WinterSnowVents.CreateOptions();       // options 2242-2244, subs 35-36
                // before the summoning circle: its option opens the block "Hollowmere Winter", and these two act on every map
                WinterBlackIce.CreateOptions();        // options 2253-2254, sub 39
                WinterBlizzard.CreateOptions();        // options 2250-2252, subs 37-38
                WinterSnowballs.Boot();
                WinterKrampus.Boot();
                WinterSummonSetup.CreateOptions();
                ColdCaseHandshake.AddFeature("Footprints In The Snow", () => Footprints);
                ColdCaseHandshake.AddFeature("St. Nicholas Boots", () => NicholasBoots);
                ColdCaseHandshake.AddFeature("Krampus Event", () => KrampusEvent);
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"[ColdCase/Extras] CreateOptions failed: {e}");
            }
        }

        internal static bool On(CustomOption o, bool fallback) {
            try { return o == null ? fallback : o.getBool(); } catch { return fallback; }
        }

        internal static float Num(CustomOption o, float fallback) {
            try { return o == null ? fallback : o.getFloat(); } catch { return fallback; }
        }

        internal static bool FreePlay() {
            try { var ac = AmongUsClient.Instance; return Fast.Alive(ac) && ac.NetworkMode == NetworkModes.FreePlay; } catch { return false; }
        }

        /// <summary>A round is running (ship exists, the game has started) and no meeting or exile scene covers it.</summary>
        internal static bool InRound() {
            try {
                var ac = AmongUsClient.Instance;
                return Fast.Alive(ShipStatus.Instance) && Fast.Alive(ac) && Fast.Alive(PlayerControl.LocalPlayer)
                    && (ac.GameState == InnerNet.InnerNetClient.GameStates.Started || ac.NetworkMode == NetworkModes.FreePlay);
            } catch { return false; }
        }

        internal static bool InLobby() {
            try { return Fast.Alive(LobbyBehaviour.Instance) && !Fast.Alive(ShipStatus.Instance) && Fast.Alive(PlayerControl.LocalPlayer); } catch { return false; }
        }

        [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
        static class TickPatch {
            static void Postfix() {
                float dt = ColdCaseFrame.Dt;
                try { WinterSnowmen.Tick(dt); } catch (Exception e) { LogOnce("snowmen", e); }
                try { WinterSnowballs.Tick(dt); } catch (Exception e) { LogOnce("snowballs", e); }
                try { WinterFootprints.Tick(dt); } catch (Exception e) { LogOnce("footprints", e); }
                try { WinterBoots.Tick(dt); } catch (Exception e) { LogOnce("boots", e); }
                try { WinterKrampus.Tick(dt); } catch (Exception e) { LogOnce("krampus", e); }
                try { WinterMistletoe.Tick(dt); } catch (Exception e) { LogOnce("mistletoe", e); }
                try { WinterTree.Tick(dt); } catch (Exception e) { LogOnce("tree", e); }
                try { WinterNewYear.Tick(dt); } catch (Exception e) { LogOnce("new year", e); }
                try { WinterTitles.Tick(dt); } catch (Exception e) { LogOnce("titles tick", e); }
                try { WinterSnowVents.Tick(dt); } catch (Exception e) { LogOnce("snow vents", e); }
                try { WinterBlackIce.Tick(dt); } catch (Exception e) { LogOnce("WinterBlackIce", e); }
                try { WinterBlizzard.Tick(dt); } catch (Exception e) { LogOnce("blizzard", e); }
                try { WinterExtrasDiag.Tick(); } catch (Exception e) { LogOnce("diag", e); }
                try { WinterExtrasDuo.Tick(); } catch (Exception e) { LogOnce("duo", e); }
            }
        }

        private static readonly System.Collections.Generic.HashSet<string> logged = new();
        internal static void LogOnce(string what, Exception e) {
            if (logged.Add(what)) ColdCasePlugin.Logger?.LogError($"[ColdCase/Extras] {what} failed: {e}");
        }
    }

    /// <summary>Painter for runtime artwork. Coordinates in world units, x to the right, y up, origin where the caller
    /// puts it (originX/originY = where the origin sits inside the picture, in units from the lower left corner).</summary>
    internal sealed class WinterCanvas {
        public readonly int W, H;
        public readonly float Ppu, Ox, Oy;
        private readonly float[] _r, _g, _b, _a;

        public WinterCanvas(float width, float height, float ppu, float originX, float originY) {
            W = Mathf.CeilToInt(width * ppu); H = Mathf.CeilToInt(height * ppu);
            Ppu = ppu; Ox = originX; Oy = originY;
            _r = new float[W * H]; _g = new float[W * H]; _b = new float[W * H]; _a = new float[W * H];
        }

        // ---- distance functions (negative inside)
        public static float Circle(float x, float y, float cx, float cy, float r) {
            float dx = x - cx, dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        public static float Ellipse(float x, float y, float cx, float cy, float rx, float ry) {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        /// <summary>Line with round ends (a stick).</summary>
        public static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r) {
            float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / Mathf.Max(1e-6f, bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        /// <summary>Box with round corners.</summary>
        public static float Box(float x, float y, float cx, float cy, float hw, float hh, float r) {
            float qx = Mathf.Abs(x - cx) - hw + r, qy = Mathf.Abs(y - cy) - hh + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + Mathf.Sqrt(ox * ox + oy * oy) - r;
        }

        /// <summary>Triangle (corners in any order).</summary>
        public static float Tri(float x, float y, float ax, float ay, float bx, float by, float cx, float cy) {
            float sign = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax) < 0f ? -1f : 1f;
            float d = Mathf.Max(Half(x, y, ax, ay, bx, by, sign), Mathf.Max(Half(x, y, bx, by, cx, cy, sign), Half(x, y, cx, cy, ax, ay, sign)));
            return d;
        }

        private static float Half(float x, float y, float ax, float ay, float bx, float by, float sign) {
            float ex = bx - ax, ey = by - ay, len = Mathf.Max(1e-6f, Mathf.Sqrt(ex * ex + ey * ey));
            return -sign * (ex * (y - ay) - ey * (x - ax)) / len;
        }

        // ---- drawing
        // Mathf.Clamp01 is a call into the game's own runtime, too dear for every pixel
        private static float C01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private void Blend(int i, Color c, float cover) {
            float sa = c.a * cover;
            if (sa <= 0f) return;
            float da = _a[i], oa = sa + da * (1f - sa);
            if (oa <= 0f) return;
            _r[i] = (c.r * sa + _r[i] * da * (1f - sa)) / oa;
            _g[i] = (c.g * sa + _g[i] * da * (1f - sa)) / oa;
            _b[i] = (c.b * sa + _b[i] * da * (1f - sa)) / oa;
            _a[i] = oa;
        }

        /// <summary>Fills where sdf is negative. soft = width of the edge fade in units (0 = one pixel).</summary>
        public void Fill(Func<float, float, float> sdf, Color c, float soft = 0f) {
            float px = 1f / Ppu, f = soft > 0f ? soft : px;
            for (int j = 0; j < H; j++) {
                float y = (j + 0.5f) * px - Oy;
                for (int i = 0; i < W; i++) {
                    float d = sdf((i + 0.5f) * px - Ox, y);
                    if (d > f) continue;
                    Blend(j * W + i, c, C01(0.5f - d / f));
                }
            }
        }

        /// <summary>A shape in the game's look: fill plus a dark line along the inside of the edge.</summary>
        public void Shape(Func<float, float, float> sdf, Color fill, Color line, float lineW) {
            float px = 1f / Ppu;
            for (int j = 0; j < H; j++) {
                float y = (j + 0.5f) * px - Oy;
                for (int i = 0; i < W; i++) {
                    float d = sdf((i + 0.5f) * px - Ox, y);
                    if (d > px) continue;
                    int k = j * W + i;
                    Blend(k, line, C01(0.5f - d / px));
                    Blend(k, fill, C01(0.5f - (d + lineW) / px));
                }
            }
        }

        /// <summary>Cuts the picture: alpha times k (one value per pixel, rows from the bottom).</summary>
        public void Mask(float[] k) {
            for (int i = 0; i < _a.Length && i < k.Length; i++) _a[i] *= k[i];
        }

        /// <summary>
        /// Lays a picture (rows from the bottom) over the whole canvas, stretched to fit, with bilinear sampling.
        /// alpha scales how strongly it covers what is already painted.
        /// </summary>
        public void Blit(Color32[] src, int sw, int sh, float alpha = 1f) {
            if (src == null || sw < 1 || sh < 1 || src.Length < sw * sh) return;
            for (int j = 0; j < H; j++) {
                float v = (j + 0.5f) / H * sh - 0.5f;
                int y0 = Math.Clamp((int)MathF.Floor(v), 0, sh - 1), y1 = Math.Min(y0 + 1, sh - 1);
                float fy = C01(v - y0);
                for (int i = 0; i < W; i++) {
                    float u = (i + 0.5f) / W * sw - 0.5f;
                    int x0 = Math.Clamp((int)MathF.Floor(u), 0, sw - 1), x1 = Math.Min(x0 + 1, sw - 1);
                    float fx = C01(u - x0);
                    Color32 a = src[y0 * sw + x0], b = src[y0 * sw + x1], c = src[y1 * sw + x0], d = src[y1 * sw + x1];
                    // weight the colours by their alpha, or the transparent surroundings bleed dark into the rim
                    float wa = (1f - fx) * (1f - fy) * a.a, wb = fx * (1f - fy) * b.a, wc = (1f - fx) * fy * c.a, wd = fx * fy * d.a;
                    float sum = wa + wb + wc + wd;
                    if (sum <= 0f) continue;
                    var col = Fast.Rgba((a.r * wa + b.r * wb + c.r * wc + d.r * wd) / sum / 255f, (a.g * wa + b.g * wb + c.g * wc + d.g * wd) / sum / 255f,
                                        (a.b * wa + b.b * wb + c.b * wc + d.b * wd) / sum / 255f, sum / 255f * alpha);
                    Blend(j * W + i, col, 1f);
                }
            }
        }

        public Sprite ToSprite(string name) {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = name };
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++)
                px[i] = Fast.C32((byte)(C01(_r[i]) * 255f), (byte)(C01(_g[i]) * 255f), (byte)(C01(_b[i]) * 255f), (byte)(C01(_a[i]) * 255f));
            Fast.Pixels(tex, px);
            tex.Apply(false, true);
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, W, H), Fast.V2(Ox * Ppu / W, Oy * Ppu / H), Ppu);
            s.name = name;
            s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return s;
        }
    }
}
