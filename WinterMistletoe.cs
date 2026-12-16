// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterMistletoe - a sprig of mistletoe hangs somewhere on the map, and under it nobody may kill.
 *
 * Host option 2240 (off by default, a gameplay feature: everybody needs the mod). Some seconds into every round the
 * host hangs the mistletoe above a task console; every so many seconds (option 2241) it moves on to another one. A
 * pale ring on the floor shows the spot. While the killer OR the target stands inside the ring, TOR's kill check
 * (Helpers.checkMuderAttempt) answers SuppressKill: the kill does not happen and the killer keeps the cooldown, so
 * crewmates may use the spot as a shelter and impostors have to lure them out. The rule covers every kill that goes
 * through that check (Sheriff shots included): "no fighting under the mistletoe".
 *
 * The host decides where it hangs (module 246):
 *     Sub 33 hang  [x][y]       the mistletoe hangs here now (also when it moves on)
 *     Sub 34 gone               taken down (option switched off)
 * Clients only take this from the host. With every meeting it comes down on every screen by itself; after the meeting
 * the host hangs it up again somewhere else. The kill check runs on the killer's own client (TOR kills locally), so
 * every client has to know the spot, which is what the messages are for.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using TheOtherRoles;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterMistletoe {
        internal const byte SubHang = 33, SubGone = 34;
        internal const float Radius = 1.35f;
        private const float FirstDelay = 8f, MinHop = 5f;

        public static CustomOption Truce, MoveEvery;

        private static bool has;
        private static Vector2 spot;
        private static GameObject root;
        private static Transform sprig;
        private static SpriteRenderer ringSr;
        private static Sprite sprigSprite, ringSprite;
        private static bool sprigDrawn;
        private static float shownAt;

        // host
        private static float canMoveSince = -1f, nextMove;
        private static bool inMeeting;
        private static readonly System.Random rnd = new();

        // self test
        internal static int Blocked;
        internal static bool DiagNoHost;
        internal static bool Has => has;
        internal static Vector2 Spot => spot;

        internal static void CreateOptions() {
            var g = CustomOption.CustomOptionType.General;
            Truce = CustomOption.Create(2240, g, "Mistletoe Truce", false);
            MoveEvery = CustomOption.Create(2241, g, "Seconds Before The Mistletoe Moves", 45f, 20f, 120f, 5f, Truce);
            ColdCaseHandshake.Subs[SubHang] = OnHang;
            ColdCaseHandshake.Subs[SubGone] = OnGone;
            ColdCaseHandshake.GameplayFeatures.Add(() => WinterExtras.On(Truce, false));
        }

        private static bool Wanted() => WinterExtras.On(Truce, false) && ColdCaseHandshake.HostHasColdCase();
        private static bool AmHost() { try { return WinterExtras.FreePlay() || (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost); } catch { return false; } }
        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] mistletoe: " + s);

        /// <summary>This player stands under the mistletoe (inside the ring).</summary>
        internal static bool Covers(PlayerControl p) {
            if (!has || p == null) return false;
            try { return Vector2.Distance(p.GetTruePosition(), spot) <= Radius; } catch { return false; }
        }

        // ---------------------------------------------------------------- tick
        internal static void Tick(float dt) {
            if (!WinterExtras.InRound()) {
                if (has || canMoveSince >= 0f || inMeeting) { Take(); canMoveSince = -1f; inMeeting = false; }
                return;
            }
            bool meeting = MeetingHud.Instance != null || ExileController.Instance != null;
            if (meeting) {
                // it comes down with every meeting on every screen; the host hangs it again afterwards
                if (has) Take();
                inMeeting = true;
                canMoveSince = -1f;
                return;
            }
            inMeeting = false;
            if (AmHost() && !DiagNoHost) HostTick();
            // Tiered compilation may drop the detour on TOR's kill check; while the mistletoe hangs, the shared guard
            // looks every 10 s and sets it again if needed (TorKillCheckGuard.cs)
            if (has) TorKillCheckGuard.Watch("the mistletoe");
            Animate();
        }

        private static void HostTick() {
            if (!Wanted()) {
                if (has) { Take(); Send(SubGone, w => { }); Log("taken down (option off)"); }
                canMoveSince = -1f;
                return;
            }
            var lp = PlayerControl.LocalPlayer;
            if (canMoveSince < 0f) {
                if (lp == null || !lp.CanMove) return;
                canMoveSince = Time.time;
            }
            if (!has) {
                if (Time.time - canMoveSince < FirstDelay) return;
                HostHang();
                return;
            }
            if (Time.time >= nextMove) HostHang();
        }

        /// <summary>Host: hang it above a task console some way from where it hangs now.</summary>
        internal static void HostHang() {
            var at = PickSpot();
            HostHangAt(at);
        }

        internal static void HostHangAt(Vector2 at) {
            nextMove = Time.time + WinterExtras.Num(MoveEvery, 45f);
            Log(FormattableString.Invariant($"hangs at {at.x:F1},{at.y:F1}"));
            Hang(at);
            Send(SubHang, w => { w.Write(at.x); w.Write(at.y); });
        }

        private static Vector2 PickSpot() {
            var cands = new List<Vector2>();
            try {
                foreach (var c in ShipStatus.Instance.AllConsoles) {
                    if (c == null) continue;
                    Vector2 p = c.transform.position;
                    if (Mathf.Abs(p.x) > 200f || Mathf.Abs(p.y) > 200f) continue;      // parked far outside (unused consoles)
                    if (has && Vector2.Distance(p, spot) < MinHop) continue;
                    var q = OntoFloor(p);
                    if (!Enclosed(q)) continue;                                         // stepped off the map (outer wall)
                    cands.Add(q);
                }
            } catch { }
            if (cands.Count == 0) {
                try { foreach (var v in ShipStatus.Instance.AllVents) if (v != null) cands.Add(v.transform.position); } catch { }
            }
            if (cands.Count == 0) return PlayerControl.LocalPlayer != null ? PlayerControl.LocalPlayer.GetTruePosition() : Vector2.zero;
            return cands[rnd.Next(cands.Count)];
        }

        // Consoles sit on walls: move the spot a step out onto free floor the console can be seen from, so the ring
        // lies where people stand.
        private static Vector2 OntoFloor(Vector2 p) {
            int mask = Constants.ShipAndObjectsMask;
            foreach (float d in new[] { 0.9f, 0.6f }) {
                for (int i = 0; i < 8; i++) {
                    float a = (270f + i * 45f) * Mathf.Deg2Rad;               // straight down first: most consoles hang on a top wall
                    var cand = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    try { if (!WinterCookies.Blocked(cand, 0.3f, mask) && !Crosses(p, cand, mask)) return cand; } catch { return p; }
                }
            }
            return p;
        }

        // A console on an outer wall can be stepped "onto floor" that lies outside the map (a ring over the hull): from
        // there at least one way leads into the void without ever meeting a wall. Same test as the black ice.
        private static bool Enclosed(Vector2 p) {
            int mask = Constants.ShipAndObjectsMask;
            try {
                return Crosses(p, p + new Vector2(80f, 0f), mask) && Crosses(p, p + new Vector2(-80f, 0f), mask)
                    && Crosses(p, p + new Vector2(0f, 80f), mask) && Crosses(p, p + new Vector2(0f, -80f), mask);
            } catch { return true; }
        }

        // a thin line test: walls are edge colliders, a circle cast from a console on the wall would always touch it
        private static bool Crosses(Vector2 a, Vector2 b, int mask) {
            foreach (var h in Physics2D.LinecastAll(a, b, mask)) if (h.collider != null && !h.collider.isTrigger) return true;
            return false;
        }

        private static void Send(byte sub, Action<MessageWriter> write) {
            if (WinterExtras.FreePlay()) return;
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null) return;
            try {
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write(sub);
                write(w);
                ac.FinishRpcImmediately(w);
            } catch (Exception e) { WinterExtras.LogOnce("mistletoe send", e); }
        }

        // ---------------------------------------------------------------- messages
        private static void OnHang(MessageReader r, PlayerControl sender) {
            float x = r.ReadSingle(), y = r.ReadSingle();
            if (!UCRpc.RequireHost("mistletoe hang") || float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) return;
            if (!WinterExtras.InRound() || MeetingHud.Instance != null) return;
            Hang(new Vector2(x, y));
        }

        private static void OnGone(MessageReader r, PlayerControl sender) {
            if (!UCRpc.RequireHost("mistletoe gone")) return;
            Take();
        }

        // ---------------------------------------------------------------- every client
        private static void Hang(Vector2 at) {
            spot = at;
            has = true;
            TorKillCheckGuard.Ensure("the mistletoe (hung)", false);
            shownAt = Time.time;
            if (root == null) Build();
            root.transform.position = new Vector3(at.x, at.y, 0f);
            // the ring lies on the floor behind everybody standing in it, the sprig hangs in front of them
            ringSr.transform.position = new Vector3(at.x, at.y, at.y / 1000f + 0.003f);
            sprig.position = new Vector3(at.x, at.y + 1.15f, -0.5f);
            root.SetActive(true);
        }

        private static void Take() {
            has = false;
            if (root != null) root.SetActive(false);
        }

        private static void Animate() {
            if (!has || root == null) return;
            float t = Time.time - shownAt;
            float k = Mathf.Clamp01(t / 0.6f);
            // drops in from above, then sways a little
            sprig.position = new Vector3(spot.x, spot.y + 1.15f + (1f - k) * (1f - k) * 1.2f, -0.5f);
            sprig.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f) * 5f);
            var c = ringSr.color;
            c.a = k * (0.75f + 0.25f * Mathf.Sin(t * 2.4f));
            ringSr.color = c;
        }

        private static void Build() {
            root = new GameObject("ColdCase_Mistletoe") { layer = 8 };
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.hideFlags |= HideFlags.HideAndDontSave;
            var ring = new GameObject("ring") { layer = 8 };
            ring.transform.SetParent(root.transform, false);
            ringSr = ring.AddComponent<SpriteRenderer>();
            ringSr.sprite = Ring();
            var s = new GameObject("sprig") { layer = 8 };
            s.transform.SetParent(root.transform, false);
            s.AddComponent<SpriteRenderer>().sprite = Sprig();
            s.transform.localScale = Vector3.one * 1.4f;
            sprig = s.transform;
        }

        // ---------------------------------------------------------------- the kill rule
        [HarmonyPatch(typeof(Helpers), nameof(Helpers.checkMuderAttempt))]
        static class KillCheckPatch {
            static void Postfix(PlayerControl killer, PlayerControl target, ref MurderAttemptResult __result) {
                try {
                    if (__result != MurderAttemptResult.PerformKill || !has) return;
                    if (!Covers(target) && !Covers(killer)) return;
                    __result = MurderAttemptResult.SuppressKill;
                    Blocked++;
                    Log($"kill of {target?.Data?.PlayerName} by {killer?.Data?.PlayerName} refused");
                    if (killer != null && killer.AmOwner) {
                        try { HudManager.Instance.Notifier.AddDisconnectMessage("<color=#9CE6A0>No kills under the mistletoe!</color>"); } catch { }
                    }
                } catch (Exception e) { WinterExtras.LogOnce("mistletoe kill check", e); }
            }
        }

        // ---------------------------------------------------------------- pictures
        private static readonly Color Line = new Color(0.10f, 0.16f, 0.08f);

        private static Sprite Ring() {
            if (ringSprite != null) return ringSprite;
            float r = Radius;
            var c = new WinterCanvas(r * 2f + 0.2f, r * 2f + 0.2f, 70f, r + 0.1f, r + 0.1f);
            c.Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, r), new Color(0.75f, 1f, 0.78f, 0.13f), 0.25f);
            c.Fill((x, y) => Mathf.Abs(WinterCanvas.Circle(x, y, 0f, 0f, r - 0.05f)) - 0.035f, new Color(0.86f, 1f, 0.86f, 0.55f), 0.03f);
            // a few small leaves around the edge, like a wreath
            for (int i = 0; i < 12; i++) {
                float a = i * Mathf.PI * 2f / 12f, cx = Mathf.Cos(a) * (r - 0.05f), cy = Mathf.Sin(a) * (r - 0.05f);
                float ca = Mathf.Cos(a + 0.9f), sa = Mathf.Sin(a + 0.9f);
                c.Fill((x, y) => {
                    float dx = x - cx, dy = y - cy, u = dx * ca + dy * sa, v = -dx * sa + dy * ca;
                    return WinterCanvas.Ellipse(u, v, 0f, 0f, 0.11f, 0.05f);
                }, new Color(0.42f, 0.72f, 0.38f, 0.7f));
            }
            return ringSprite = c.ToSprite("cc_mistletoe_ring");
        }

        // The drawn sprig (extras_art): bow at the top, the berries about a third up, where the painted one has its origin.
        private static Sprite Sprig() => WinterArt.Or(ref sprigSprite, ref sprigDrawn, "mistletoe.png", 0.86f, 0.5f, 0.36f, SprigPainted);

        private static Sprite SprigPainted() {
            if (sprigSprite != null) return sprigSprite;
            // origin = the berries; the string goes up out of the picture
            var c = new WinterCanvas(0.9f, 1.0f, 220f, 0.45f, 0.32f);
            var leaf = new Color(0.36f, 0.66f, 0.30f);
            var leafDark = new Color(0.25f, 0.50f, 0.22f);
            // string
            c.Fill((x, y) => WinterCanvas.Capsule(x, y, 0f, 0.25f, 0f, 0.68f, 0.012f), new Color(0.85f, 0.75f, 0.55f));
            // leaves: four ellipses fanned out below the bow
            void Leaf(float ang, float len, Color col) {
                float a = ang * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float cx = ca * len * 0.55f, cy = 0.05f + sa * len * 0.55f;
                c.Shape((x, y) => {
                    float dx = x - cx, dy = y - cy, u = dx * ca + dy * sa, v = -dx * sa + dy * ca;
                    return WinterCanvas.Ellipse(u, v, 0f, 0f, len * 0.5f, len * 0.2f);
                }, col, Line, 0.014f);
            }
            Leaf(-150f, 0.42f, leafDark);
            Leaf(-30f, 0.42f, leafDark);
            Leaf(-120f, 0.38f, leaf);
            Leaf(-60f, 0.38f, leaf);
            // berries
            var berry = new Color(0.96f, 0.97f, 0.92f);
            foreach (var (bx, by) in new[] { (-0.06f, 0.01f), (0.06f, 0.02f), (0f, -0.06f), (0.0f, 0.07f) })
                c.Shape((x, y) => WinterCanvas.Circle(x, y, bx, by, 0.05f), berry, Line, 0.012f);
            // red bow on top
            var red = new Color(0.82f, 0.13f, 0.15f);
            c.Shape((x, y) => Mathf.Min(WinterCanvas.Ellipse(x, y, -0.09f, 0.2f, 0.09f, 0.055f), WinterCanvas.Ellipse(x, y, 0.09f, 0.2f, 0.09f, 0.055f)), red, Line, 0.014f);
            c.Shape((x, y) => Mathf.Min(WinterCanvas.Capsule(x, y, -0.02f, 0.18f, -0.08f, 0.06f, 0.022f), WinterCanvas.Capsule(x, y, 0.02f, 0.18f, 0.08f, 0.06f, 0.022f)), red, Line, 0.012f);
            c.Shape((x, y) => WinterCanvas.Circle(x, y, 0f, 0.2f, 0.035f), new Color(0.65f, 0.08f, 0.1f), Line, 0.012f);
            return sprigSprite = c.ToSprite("cc_mistletoe_sprig");
        }
    }
}
