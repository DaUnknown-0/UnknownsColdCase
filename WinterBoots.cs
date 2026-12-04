// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterBoots - St. Nicholas boots (user picked the idea on 2026-12-04, fits the 6th of December).
 *
 * In the first round a boot stands next to every player's starting place (host option 2235, off by default). It is
 * yours alone: step onto it and stay for a moment and it opens. What is inside is drawn by the host:
 *     a gift: Cinnamon Stick (a little faster until the meeting) or Snow Globe (a look at the admin map), or
 *     the rod: Lump of Coal (one more task; an impostor's kill cooldown grows once).
 * Only the owner sees the card with what was inside; everybody sees that the boot stands empty afterwards. With the
 * first meeting the boots are gone, opened or not. Nobody has to open one.
 *
 * The content is an effect of the Christmas Cookies (Cookies/WinterCookies.cs) and travels the same way: the owner
 * asks the host (module 246, sub 54 = SubBase + SubOpenReq, no payload, the sender is the owner), the host answers
 * with the cookies' "eaten" message, cookie index 252 and kind 200 (gift) or 201 (rod). The cookies themselves need
 * not be switched on for this.
 *
 * Every client places the boots itself (a free spot a step away from where each player stands when the round
 * begins), so two screens may show a boot a little apart. Only the owner's own screen decides when he stands on it,
 * the host only checks that it is the first round and that this player has not opened his boot yet.
 */

using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterBoots {
        internal const byte SubOpenReq = 14;                 // inside the cookies' subs
        internal const byte Idx = 252;                       // "cookie index" of a boot in the eaten message
        internal const byte KindGift = 200, KindRod = 201;   // its "kind": which picture the card shows
        private const float Reach = 0.5f, Hold = 0.6f, Away = 0.85f, PictureSize = 0.6f;

        private sealed class Boot { public byte Owner; public Vector2 Pos; public GameObject Go; public SpriteRenderer Pic; public Transform Mark; public bool Open; }

        private static readonly Dictionary<byte, Boot> boots = new();
        private static readonly HashSet<byte> hostOpened = new();
        private static readonly System.Random rnd = new();
        private static bool started, over;
        private static float canMoveSince = -1f, startedAt, hold, askedAt = -10f;
        private static Sprite full, empty, gift, rod, tag, mark;

        /// <summary>Self test: the next boot holds this.</summary>
        internal static CookieEffect? DiagNext;
        internal static int Count => boots.Count;
        internal static bool DiagMine(out Vector2 pos, out bool open) {
            pos = default; open = false;
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || !boots.TryGetValue(lp.PlayerId, out var b)) return false;
            pos = b.Pos; open = b.Open;
            return true;
        }
        internal static void DiagReset() { hostOpened.Clear(); Remove(); started = false; over = false; }

        /// <summary>The host's option is on and the host runs this mod (the cookies' effects have to run then, too).</summary>
        internal static bool Wanted() => WinterExtras.On(WinterExtras.NicholasBoots, false) && ColdCaseHandshake.HostHasColdCase();

        internal static string Title(bool isRod) {
            bool de = WinterCookies.De();
            if (isRod) return de ? "Nikolausstiefel: die Rute" : "St. Nicholas Boot: the rod";
            return de ? "Nikolausstiefel: ein Geschenk" : "St. Nicholas Boot: a gift";
        }

        internal static void Tick(float dt) {
            if (!WinterExtras.InRound()) {
                if (started || over || boots.Count > 0 || hostOpened.Count > 0) { hostOpened.Clear(); Remove(); started = false; over = false; }
                canMoveSince = -1f;
                return;
            }
            if (over) return;
            if (!Wanted()) { if (boots.Count > 0) Remove(); return; }
            if (MeetingHud.Instance != null || ExileController.Instance != null) { over = true; Remove(); return; }   // the first round is over
            var lp = PlayerControl.LocalPlayer;
            if (!started) {
                // the round begins for us once the intro lets go of the player
                if (!lp.CanMove) { canMoveSince = -1f; return; }
                if (canMoveSince < 0f) canMoveSince = Time.time;
                if (Time.time - canMoveSince < 0.4f) return;
                started = true;
                startedAt = Time.time;
            }
            if (Time.time - startedAt < 40f) {
                foreach (var p in PlayerControl.AllPlayerControls) {
                    if (p == null || p.Data == null || p.Data.IsDead || p.Data.Disconnected || boots.ContainsKey(p.PlayerId)) continue;
                    if (StillChoosing(p)) continue;
                    try { Place(p, p.PlayerId == lp.PlayerId); } catch (Exception e) { WinterExtras.LogOnce("boot place", e); }
                }
            }
            if (!boots.TryGetValue(lp.PlayerId, out var mine) || mine.Open || mine.Go == null) return;
            bool alive = lp.Data != null && !lp.Data.IsDead;
            bool on = alive && lp.CanMove && Vector2.Distance(lp.GetTruePosition(), mine.Pos) <= Reach;
            hold = on ? hold + dt : 0f;
            float k = Mathf.Clamp01(hold / Hold);
            mine.Go.transform.localScale = Vector3.one * (1f + 0.16f * k);
            if (mine.Mark != null) mine.Mark.localPosition = new Vector3(0f, 0.62f + 0.05f * Mathf.Sin(Time.time * 4f), -0.0002f);
            if (hold >= Hold && Time.time - askedAt > 3f) {
                askedAt = Time.time;
                if (WinterCookies.AmHost() || WinterCookies.FreePlay()) HostOpen(lp);
                else WinterCookies.Send(SubOpenReq, w => { });
            }
        }

        // Airship: until a player has picked his spawn he waits far outside the map.
        private static bool StillChoosing(PlayerControl p) {
            try {
                if (SpawnInMinigame.Instance != null && p.AmOwner) return true;
                return Vector2.Distance(p.transform.position, new Vector2(-25f, 40f)) < 3f;
            } catch { return false; }
        }

        private static void Place(PlayerControl p, bool own) {
            Vector2 feet = p.GetTruePosition();
            Vector2 dir = Vector2.down;
            try {
                Vector2 away = feet - (Vector2)ShipStatus.Instance.InitialSpawnCenter;
                if (away.sqrMagnitude > 0.01f) dir = away.normalized;
            } catch { }
            int mask = Constants.ShipAndObjectsMask;
            Vector2 at = feet + new Vector2(0.45f, -0.05f);          // nothing free around: right next to the player
            foreach (float turn in new[] { 0f, 50f, -50f, 100f, -100f, 150f, -150f, 180f }) {
                Vector2 cand = feet + (Vector2)(Quaternion.Euler(0f, 0f, turn) * dir) * Away;
                if (WinterCookies.Blocked(cand, 0.22f, mask) || !WinterCookies.Clear(feet, cand, mask)) continue;
                bool taken = false;
                foreach (var o in boots.Values) if (Vector2.Distance(o.Pos, cand) < 0.45f) { taken = true; break; }
                if (taken) continue;
                at = cand;
                break;
            }
            var go = new GameObject("ColdCase_Boot") { layer = 11 };
            go.transform.position = new Vector3(at.x, at.y, at.y / 1000f + 0.0001f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Picture(ref full, "boot_full.png", PictureSize);
            var b = new Boot { Owner = p.PlayerId, Pos = at, Go = go, Pic = sr };
            // whose boot: a button in the owner's colour on the shaft
            var t = new GameObject("tag") { layer = 11 };
            t.transform.SetParent(go.transform, false);
            t.transform.localPosition = new Vector3(-0.016f, 0.26f, -0.0001f);
            var tsr = t.AddComponent<SpriteRenderer>();
            tsr.sprite = Tag();
            try { tsr.color = Palette.PlayerColors[Mathf.Clamp(p.Data.DefaultOutfit.ColorId, 0, Palette.PlayerColors.Length - 1)]; } catch { }
            if (own) {
                var m = new GameObject("mark") { layer = 11 };
                m.transform.SetParent(go.transform, false);
                m.transform.localPosition = new Vector3(0f, 0.62f, -0.0002f);
                m.AddComponent<SpriteRenderer>().sprite = Mark();
                b.Mark = m.transform;
            }
            boots[p.PlayerId] = b;
        }

        // ---------------------------------------------------------------- host
        internal static void HostOpen(PlayerControl p) {
            try {
                if (!WinterCookies.AmHost() || p == null || !Wanted() || over || MeetingHud.Instance != null || !WinterCookies.IsAlive(p)) return;
                if (!hostOpened.Add(p.PlayerId)) return;
                double r = rnd.NextDouble();
                var fx = r < 0.35 ? CookieEffect.CinnamonStick : r < 0.65 ? CookieEffect.PeekAPop : CookieEffect.ExtraChore;
                if (DiagNext.HasValue) { fx = DiagNext.Value; DiagNext = null; }
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase/Extras] boot of {p.Data?.PlayerName}: {fx}");
                WinterCookies.HostResolve(p, WinterCookies.phase, Idx, fx, fx == CookieEffect.ExtraChore ? KindRod : KindGift);
            } catch (Exception e) { WinterExtras.LogOnce("boot open", e); }
        }

        // ---------------------------------------------------------------- every client
        /// <summary>The host said this player's boot is open (from the cookies' eaten message).</summary>
        internal static void OnOpened(byte pid) {
            if (!boots.TryGetValue(pid, out var b) || b.Open) return;
            b.Open = true;
            if (b.Pic != null) b.Pic.sprite = Picture(ref empty, "boot_empty.png", PictureSize);
            if (b.Go != null) b.Go.transform.localScale = Vector3.one;
            if (b.Mark != null) { UnityEngine.Object.Destroy(b.Mark.gameObject); b.Mark = null; }
        }

        private static void Remove() {
            foreach (var b in boots.Values) if (b.Go != null) UnityEngine.Object.Destroy(b.Go);
            boots.Clear();
            hold = 0f;
        }

        // ---------------------------------------------------------------- pictures
        internal static Sprite CardSprite(bool isRod) =>
            isRod ? Picture(ref rod, "boot_rod.png", CookieFx.CookiePictureSize) : Picture(ref gift, "boot_gift.png", CookieFx.CookiePictureSize);

        private static Sprite Picture(ref Sprite cache, string file, float size) {
            if (cache != null) return cache;
            var tex = CookieFx.LoadCookieTexture(file);
            if (tex == null) return null;
            cache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.09f), tex.width / size);
            cache.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return cache;
        }

        private static readonly Color Line = new Color(0.17f, 0.09f, 0.05f);

        private static Sprite Tag() {
            if (tag != null) return tag;
            var c = new WinterCanvas(0.16f, 0.16f, 400f, 0.08f, 0.08f);
            c.Shape((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.062f), Color.white, Line, 0.018f);
            return tag = c.ToSprite("cc_boot_tag");
        }

        private static Sprite Mark() {
            if (mark != null) return mark;
            var c = new WinterCanvas(0.3f, 0.26f, 300f, 0.15f, 0.13f);
            c.Shape((x, y) => WinterCanvas.Tri(x, y, -0.1f, 0.08f, 0.1f, 0.08f, 0f, -0.09f) - 0.02f, Color.white, Line, 0.024f);
            return mark = c.ToSprite("cc_boot_mark");
        }
    }
}
