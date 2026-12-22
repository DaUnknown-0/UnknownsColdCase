// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * CookieWinter - the eight cookie effects that only the winter mod has (user picked all eight on 2026-12-04). They
 * reuse what the winter extras brought: the snowman, the snowballs, the Krampus.
 *
 *   helps
 *     Snowman Disguise   whole round: stand still for 2 s and everybody sees a snowman instead of you, until you move
 *     Snowball Pocket    whole round: three snowballs (right click); a hit leaves snow on the target and slows it for 3 s
 *     Hot Chocolate      whole round: the next bad cookie effect bounces off (host: WinterCookies.HostResolve)
 *     Frost Breath       20 s: the first player you touch freezes for 3 s
 *   hinders
 *     Naughty List       the Krampus comes at once and hunts only you for 20 s (host: WinterKrampus.HostHunt)
 *     Thin Ice           40 s: stand still for 3 s and the ice breaks, you freeze for 3 s and an open task closes
 *     Avalanche          30 s: three snowballs fall on you, each leaves a cap of snow on you and slows you for 2 s
 *     Frozen Pole        whole round: your next finished task (impostor: next kill) glues you to the spot for 4 s
 *
 * Who decides what:
 *   - Avalanche and Frozen Pole follow from things every client sees anyway (the effect's clock, the task and kill
 *     messages of the game), so every client works them out itself.
 *   - Frost Breath and Thin Ice are noticed on the eater's own screen, which tells the others: Sub 55 (SubBase + 15)
 *     [target][cause], sender = the eater. Receivers check that the sender has the effect.
 *   - A snowball hit counts where the victim's own client sees it: Sub 56 (SubBase + 16), no payload, sender = victim.
 *     The throw itself is WinterSnowballs' Sub 10; in a round a throw is only taken from somebody with a pocket.
 * "Frozen" is the cookies' own Brain Freeze, started on the victim on every client; here it also gets a block of ice
 * that everybody sees.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class CookieWinter {
        internal const byte SubFreeze = 15, SubSnowHit = 16;
        private const byte CauseBreath = 0, CauseIce = 1;
        private const float Touch = 0.65f, DisguiseAfter = 2f, IceAfter = 3f, SnowSlow = 3f, PoleTime = 4f;
        private static readonly float[] AvalancheAt = { 5f, 15f, 25f };      // seconds into the effect a ball lands
        private const float AvalancheFall = 0.7f, AvalancheSlowTime = 2f, AvalancheLength = 30f;

        private static readonly Dictionary<byte, float> slowUntil = new();
        private static readonly Dictionary<byte, GameObject> snowmen = new();
        private static readonly Dictionary<byte, GameObject> ice = new();
        private static readonly List<ActiveCookie> buf = new();
        private static readonly List<byte> keys = new();
        private static readonly HashSet<byte> wantSnowman = new(), wantIce = new();
        private static float nextPuff, iceWarned;
        private static Sprite iceSprite;
        private static bool iceDrawn;

        internal static bool AnySlow => slowUntil.Count > 0;
        internal static int DiagDisguised => snowmen.Count;
        internal static int DiagIce => ice.Count;

        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo(WinterCookies.LogPrefix + " " + s);

        // ---------------------------------------------------------------- hooks of the cookie core
        /// <summary>An effect starts or is eaten again (every client).</summary>
        internal static void OnStart(PlayerControl p, ActiveCookie a) {
            switch (a.Fx) {
                case CookieEffect.SnowballPocket:
                    a.Count = 3;
                    if (p == PlayerControl.LocalPlayer) CookieFx.ShowHint(WinterCookies.De() ? "Rechtsklick wirft einen Schneeball (3)" : "Right-click throws a snowball (3)");
                    break;
                case CookieEffect.SnowmanDisguise:
                    a.T = 0f;
                    try { a.Last = p.GetTruePosition(); } catch { }
                    break;
                case CookieEffect.ThinIce:
                    a.T = 0f;
                    break;
                case CookieEffect.Avalanche:
                    a.Count = 0;
                    break;
            }
        }

        internal static void OnEnd(PlayerControl p, ActiveCookie a) {
            if (a.Fx == CookieEffect.SnowmanDisguise) Undisguise(a.Owner);
        }

        /// <summary>The slow of a snowball hit (the avalanche's slow sits in WinterCookies.SpeedMult).</summary>
        internal static float SlowMult(byte pid) => slowUntil.Count > 0 && slowUntil.TryGetValue(pid, out float t) && Time.time < t ? 0.7f : 1f;

        internal static bool AvalancheSlow(ActiveCookie a) {
            float e = AvalancheLength - a.Left;
            foreach (float at in AvalancheAt) if (e >= at && e < at + AvalancheSlowTime) return true;
            return false;
        }

        // ---------------------------------------------------------------- Snowball Pocket
        internal static bool CanThrow(PlayerControl lp) {
            if (!WinterCookies.IsAlive(lp) || lp.inVent) return false;
            var a = WinterCookies.Get(lp.PlayerId, CookieEffect.SnowballPocket);
            return a != null && a.Count > 0;
        }

        /// <summary>One snowball less in this player's pocket (every client, for every throw it shows).</summary>
        internal static bool UseCharge(byte pid) {
            var a = WinterCookies.Get(pid, CookieEffect.SnowballPocket);
            if (a == null || a.Count <= 0) return false;
            a.Count--;
            if (a.Count <= 0) WinterCookies.End(a, "pocket empty");
            return true;
        }

        /// <summary>A snowball landed on this player on this screen. It counts where the victim itself sees it.</summary>
        internal static void OnBallHit(PlayerControl hit) {
            if (hit == null) return;
            bool mine = hit == PlayerControl.LocalPlayer;
            if (!mine && !WinterCookies.FreePlay()) return;
            ApplySnowHit(hit.PlayerId);
            if (mine) WinterCookies.Send(SubSnowHit, w => { });
        }

        private static void ApplySnowHit(byte pid) {
            slowUntil[pid] = Time.time + SnowSlow;
            WinterSnowballs.WhitenFor(pid, SnowSlow);
        }

        // ---------------------------------------------------------------- freezing
        private static void RequestFreeze(PlayerControl target, byte cause) {
            var lp = PlayerControl.LocalPlayer;
            byte tid = target.PlayerId;
            WinterCookies.Send(SubFreeze, w => { w.Write(tid); w.Write(cause); });
            ApplyFreeze(lp, target, cause);
        }

        private static void ApplyFreeze(PlayerControl from, PlayerControl target, byte cause) {
            if (from == null || target == null || !WinterCookies.IsAlive(target)) return;
            if (cause == CauseBreath) {
                var a = WinterCookies.Get(from.PlayerId, CookieEffect.FrostBreath);
                if (a == null || from.PlayerId == target.PlayerId) return;
                WinterCookies.End(a, "breath used");
            } else if (cause == CauseIce) {
                var a = WinterCookies.Get(from.PlayerId, CookieEffect.ThinIce);
                if (a == null || from.PlayerId != target.PlayerId) return;
                a.T = 0f;
            } else return;
            Freeze(target, 3f);
            Log($"{from.Data?.PlayerName} froze {target.Data?.PlayerName} ({(cause == CauseBreath ? "Frost Breath" : "Thin Ice")}).");
        }

        private static void Freeze(PlayerControl target, float seconds) {
            WinterCookies.Give(target, CookieEffect.BrainFreeze, seconds);
            if (target == PlayerControl.LocalPlayer) {
                // the ice takes the task out of your hands (sabotage fixes stay open)
                try { var m = Minigame.Instance; if (m != null && m.MyNormTask != null) m.ForceClose(); } catch { }
            }
        }

        internal static void HandleRpc(byte sub, MessageReader r) {
            var sender = UCRpc.Sender;
            if (sub == SubSnowHit) {
                if (sender == null || !WinterCookies.Running() || !WinterCookies.InRound() || WinterCookies.InMeeting() || !WinterCookies.IsAlive(sender)) return;
                ApplySnowHit(sender.PlayerId);
                return;
            }
            if (sub == SubFreeze) {
                byte tid = r.ReadByte(), cause = r.ReadByte();
                if (sender == null || !WinterCookies.InRound() || WinterCookies.InMeeting() || !WinterCookies.IsAlive(sender)) return;
                var target = TheOtherRoles.Helpers.playerById(tid);
                if (target == null) return;
                // a touch is a touch: nobody freezes a player across the map (latency slack included)
                if (cause == CauseBreath && Vector2.Distance(sender.GetTruePosition(), target.GetTruePosition()) > 3f) return;
                ApplyFreeze(sender, target, cause);
            }
        }

        // ---------------------------------------------------------------- per frame (every client, in a round)
        internal static void Tick(bool meeting) {
            if (meeting) { ClearViews(); return; }
            if (slowUntil.Count > 0) {
                keys.Clear(); keys.AddRange(slowUntil.Keys);
                foreach (byte id in keys) if (ColdCaseFrame.Now >= slowUntil[id]) slowUntil.Remove(id);
            }
            if (WinterCookies.active.Count == 0 && snowmen.Count == 0 && ice.Count == 0) return;
            float dt = ColdCaseFrame.Dt;
            buf.Clear();
            foreach (var kv in WinterCookies.active)
                foreach (var a in kv.Value) if (a.Fx >= CookieEffect.SnowmanDisguise || a.Fx == CookieEffect.BrainFreeze) buf.Add(a);
            wantSnowman.Clear(); wantIce.Clear();
            foreach (var a in buf) {
                var who = ColdCaseFrame.Find(a.Owner);
                if (!who.Alive) continue;
                var p = who.Pc;
                bool local = who.Me;
                switch (a.Fx) {
                    case CookieEffect.BrainFreeze:
                        wantIce.Add(a.Owner);
                        break;
                    case CookieEffect.SnowmanDisguise: {
                        Vector2 at = who.Pos;
                        if (who.InVent || Fast.Sq(at, a.Last) > 0.0009f) { a.Last = at; a.T = 0f; }
                        else a.T += dt;
                        if (a.T >= DisguiseAfter) wantSnowman.Add(a.Owner);
                        break;
                    }
                    case CookieEffect.FrostBreath: {
                        if (Time.time >= nextPuff) WinterSnowballs.Puff((Vector2)p.transform.position + Fast.V2(p.cosmetics != null && p.cosmetics.FlipX ? -0.42f : 0.42f, 0.12f), 3, Fast.Rgba(0.55f, 0.86f, 1f), 0.7f, 2.2f);
                        if (!local || who.InVent) break;
                        PlayerControl near = null;
                        float best = Touch;
                        var all = ColdCaseFrame.Players;
                        for (int i = 0; i < ColdCaseFrame.PlayerCount; i++) {
                            if (all[i].Me || !all[i].Alive || all[i].InVent) continue;
                            float d = Fast.Dist(all[i].Pos, who.Pos);
                            if (d <= best) { best = d; near = all[i].Pc; }
                        }
                        if (near != null) RequestFreeze(near, CauseBreath);
                        break;
                    }
                    case CookieEffect.ThinIce: {
                        if (!local) break;
                        bool still = false;
                        try { still = p.MyPhysics.body.velocity.sqrMagnitude < 0.01f && !p.inVent; } catch { }
                        if (!still || WinterCookies.Has(a.Owner, CookieEffect.BrainFreeze)) { a.T = 0f; break; }
                        a.T += dt;
                        if (a.T >= IceAfter - 1.1f && Time.time - iceWarned > 2.5f) {
                            iceWarned = Time.time;
                            CookieFx.ShowHint(WinterCookies.De() ? "Das Eis knackt ..." : "The ice is cracking ...");
                        }
                        if (a.T >= IceAfter) { a.T = 0f; RequestFreeze(p, CauseIce); }
                        break;
                    }
                    case CookieEffect.Avalanche: {
                        float e = AvalancheLength - a.Left;
                        if (a.Count < AvalancheAt.Length && e >= AvalancheAt[a.Count] - AvalancheFall) {
                            WinterSnowballs.DropOn(p, Mathf.Max(0.15f, AvalancheAt[a.Count] - e), AvalancheSlowTime);
                            a.Count++;
                        }
                        break;
                    }
                }
            }
            if (Time.time >= nextPuff) nextPuff = Time.time + 0.25f;
            SyncSnowmen();
            SyncIce();
        }

        // ---------------------------------------------------------------- Snowman Disguise
        private static readonly Color Scarf = new Color(0.42f, 0.5f, 0.56f);     // nobody's colour

        private static void SyncSnowmen() {
            if (snowmen.Count > 0) {
                keys.Clear(); keys.AddRange(snowmen.Keys);
                foreach (byte id in keys) if (!wantSnowman.Contains(id)) Undisguise(id);
            }
            foreach (byte id in wantSnowman) {
                var p = TheOtherRoles.Helpers.playerById(id);
                if (p == null) continue;
                if (!snowmen.TryGetValue(id, out var go) || go == null) {
                    go = new GameObject("ColdCase_DisguiseSnowman") { layer = 11 };
                    Layer(go.transform, WinterSnowmen.BaseSprite(), Fast.White, 0f);
                    Layer(go.transform, WinterSnowmen.ScarfSprite(), Scarf, -0.0001f);
                    go.transform.localScale = Fast.V3(0.82f, 0.82f, 1f);
                    snowmen[id] = go;
                }
                Vector2 feet = p.GetTruePosition();
                go.transform.position = Fast.V3(feet.x, feet.y - 0.1f, feet.y / 1000f);
                try { if (p.Visible) p.Visible = false; } catch { }
            }
        }

        private static void Layer(Transform parent, Sprite s, Color c, float z) {
            var go = new GameObject("s") { layer = 11 };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Fast.V3(0f, 0f, z);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.color = c;
        }

        private static void Undisguise(byte id) {
            if (!snowmen.TryGetValue(id, out var go)) return;
            snowmen.Remove(id);
            if (go != null) UnityEngine.Object.Destroy(go);
            try {
                var p = TheOtherRoles.Helpers.playerById(id);
                if (p != null && p.Data != null && !p.Data.IsDead && !p.inVent) p.Visible = true;
            } catch { }
        }

        // ---------------------------------------------------------------- the block of ice around a frozen player
        private static void SyncIce() {
            if (ice.Count > 0) {
                keys.Clear(); keys.AddRange(ice.Keys);
                foreach (byte id in keys) if (!wantIce.Contains(id)) { if (ice[id] != null) UnityEngine.Object.Destroy(ice[id]); ice.Remove(id); }
            }
            foreach (byte id in wantIce) {
                var p = TheOtherRoles.Helpers.playerById(id);
                if (p == null) continue;
                if (!ice.TryGetValue(id, out var go) || go == null) {
                    go = new GameObject("ColdCase_Ice") { layer = 11 };
                    go.AddComponent<SpriteRenderer>().sprite = IceSprite();
                    ice[id] = go;
                }
                Vector2 feet = p.GetTruePosition();
                go.transform.position = Fast.V3(feet.x, feet.y - 0.12f, p.transform.position.z - 0.0005f);
            }
        }

        // The drawn block (extras_art, 277 x 308 px, see-through faces so the frozen player stays visible), foot on the origin.
        private static Sprite IceSprite() => WinterArt.Or(ref iceSprite, ref iceDrawn, "ice_block.png", 1.04f, 0.5f, 0.03f, IcePainted);

        private static Sprite IcePainted() {
            if (iceSprite != null) return iceSprite;
            var c = new WinterCanvas(1.1f, 1.4f, 200f, 0.55f, 0.06f);
            float Block(float x, float y) => WinterCanvas.Box(x, y, 0f, 0.62f, 0.44f, 0.6f, 0.12f);
            c.Fill(Block, new Color(0.66f, 0.86f, 1f, 0.42f));
            c.Fill((x, y) => Mathf.Max(Block(x, y), -(Block(x, y) + 0.035f)), new Color(0.9f, 0.97f, 1f, 0.9f));
            // two cuts of light across the face of the block
            c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.24f, 0.95f, -0.08f, 1.08f, 0.022f), new Color(1f, 1f, 1f, 0.75f));
            c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.27f, 0.7f, -0.02f, 0.92f, 0.014f), new Color(1f, 1f, 1f, 0.55f));
            return iceSprite = c.ToSprite("cc_ice_block");
        }

        // ---------------------------------------------------------------- Frozen Pole
        // Every client sees the task and the kill, so every client glues the player itself.
        private static void Pole(PlayerControl p, bool wantImp) {
            if (p == null || WinterCookies.active.Count == 0) return;
            var a = WinterCookies.Get(p.PlayerId, CookieEffect.FrozenPole);
            if (a == null || a.Imp != wantImp || !WinterCookies.IsAlive(p)) return;
            WinterCookies.End(a, "stuck to the pole");
            Freeze(p, PoleTime);
            if (p == PlayerControl.LocalPlayer) CookieFx.ShowHint(WinterCookies.De() ? "Festgefroren!" : "Frozen to the spot!");
        }

        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CompleteTask))]
        static class TaskDonePatch {
            static void Postfix(PlayerControl __instance) { try { Pole(__instance, false); } catch { } }
        }

        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
        static class KillDonePatch {
            static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target) {
                try {
                    if (__instance == null || target == null || __instance.PlayerId == target.PlayerId || target.Data == null || !target.Data.IsDead) return;
                    Pole(__instance, true);
                } catch { }
            }
        }

        // ---------------------------------------------------------------- lifetime
        private static void ClearViews() {
            if (snowmen.Count > 0) { keys.Clear(); keys.AddRange(snowmen.Keys); foreach (byte id in keys) Undisguise(id); }
            foreach (var go in ice.Values) if (go != null) UnityEngine.Object.Destroy(go);
            ice.Clear();
            slowUntil.Clear();
        }

        internal static void Clear() => ClearViews();
    }
}
