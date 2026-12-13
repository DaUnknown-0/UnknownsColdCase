// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterBlizzard - a blizzard sweeps over the map once in a while, on every map.
 *
 * Host option 2250 (off by default, a gameplay feature: everybody needs the mod). In every stretch of a round (from
 * the start or the end of a meeting to the next meeting) the host rolls a moment 25 to 60 seconds in. A few seconds
 * before it, everybody reads "A blizzard is coming!"; then for some seconds (option 2251) snow streaks across the
 * screen, the view shrinks for crew and impostors alike (option 2252, percent of the normal light radius) and the wind
 * pushes everybody who walks: against the wind you are slower, with it faster, and standing still you drift a little.
 * A meeting ends the storm on every screen. Kills in a blizzard are easier to hide, but the impostor cannot see much
 * either, and the wind tells everybody where a fleeing player came from.
 *
 * The host decides when and from where (module 246):
 *     Sub 37 storm [seconds][wind angle in degrees]   a blizzard starts now (the warning counts as part of it)
 *     Sub 38 calm                                      the option was switched off: stop at once
 * Clients only take these from the host. The view and the wind are local: each client changes its own light radius
 * and pushes its own player, the others see the result through the normal position updates.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using TheOtherRoles;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterBlizzard {
        internal const byte SubStorm = 37, SubCalm = 38;
        internal const float Warning = 4f, RampUp = 2f, RampDown = 2.5f;
        internal const float WindSpeed = 0.55f;             // units per second at full strength (walking is about 2.5)
        private const float EarliestIn = 25f, LatestIn = 60f;

        public static CustomOption Storms, Duration, VisionPct;

        // every client
        private static float startAt = -1f, length;         // Time.time of the first warning, seconds of full storm
        private static Vector2 wind = Vector2.left;
        private static float strength;                      // 0..1, what the view, the vision and the wind use
        private static bool warned;

        // host
        private static float canMoveSince = -1f, plannedIn = -1f;
        private static bool doneThisStretch;
        private static readonly System.Random rnd = new();

        // self test
        internal static bool DiagNoHost;
        internal static float DiagPlanIn = -1f;             // test: the host's roll lands this many seconds in
        internal static float Strength => strength;
        internal static Vector2 Wind => wind;
        internal static bool Active => startAt >= 0f;
        internal static int Started;

        internal static void CreateOptions() {
            var g = CustomOption.CustomOptionType.General;
            Storms = CustomOption.Create(2250, g, "Blizzards", false);
            Duration = CustomOption.Create(2251, g, "Seconds A Blizzard Lasts", 20f, 10f, 40f, 5f, Storms);
            VisionPct = CustomOption.Create(2252, g, "Vision In A Blizzard (Percent)", 40f, 20f, 80f, 10f, Storms);
            ColdCaseHandshake.Subs[SubStorm] = OnStorm;
            ColdCaseHandshake.Subs[SubCalm] = OnCalm;
            ColdCaseHandshake.GameplayFeatures.Add(() => WinterExtras.On(Storms, false));
        }

        private static bool Wanted() => WinterExtras.On(Storms, false) && ColdCaseHandshake.HostHasColdCase();
        private static bool AmHost() { try { return WinterExtras.FreePlay() || (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost); } catch { return false; } }
        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] blizzard: " + s);

        /// <summary>Factor on the light radius right now (1 = no storm).</summary>
        internal static float VisionFactor() => strength <= 0f ? 1f : Mathf.Lerp(1f, Mathf.Clamp(WinterExtras.Num(VisionPct, 40f), 10f, 100f) / 100f, strength);

        // ---------------------------------------------------------------- tick
        internal static void Tick(float dt) {
            // the warning uses the cookie hint; with the cookies off nobody else places it on screen or hides it
            if (!WinterCookies.Running()) CookieFx.TickHintOnly();
            if (!WinterExtras.InRound()) {
                if (Active || canMoveSince >= 0f) { Calm(); canMoveSince = -1f; doneThisStretch = false; }
                View(dt);
                return;
            }
            bool meeting = MeetingHud.Instance != null || ExileController.Instance != null;
            if (meeting) {
                // a meeting ends the storm everywhere; the next stretch of the round gets a new roll
                if (Active) Calm();
                canMoveSince = -1f;
                doneThisStretch = false;
                View(dt);
                return;
            }
            if (AmHost() && !DiagNoHost) HostTick();
            Step();
            View(dt);
        }

        private static void HostTick() {
            if (!Wanted()) {
                if (Active) { Calm(); Send(SubCalm, w => { }); Log("calmed (option off)"); }
                canMoveSince = -1f;
                return;
            }
            var lp = PlayerControl.LocalPlayer;
            if (canMoveSince < 0f) {
                if (lp == null || !lp.CanMove) return;
                canMoveSince = Time.time;
                plannedIn = DiagPlanIn >= 0f ? DiagPlanIn : EarliestIn + (float)rnd.NextDouble() * (LatestIn - EarliestIn);
                doneThisStretch = false;
            }
            if (doneThisStretch || Active) return;
            if (Time.time - canMoveSince < plannedIn) return;
            HostStorm();
        }

        /// <summary>Host: a blizzard starts now (warning first), from a random direction.</summary>
        internal static void HostStorm() {
            float secs = Mathf.Clamp(WinterExtras.Num(Duration, 20f), 5f, 60f);
            float ang = (float)rnd.NextDouble() * 360f;
            doneThisStretch = true;
            Log(FormattableString.Invariant($"storm for {secs:F0} s, wind from {ang:F0} deg"));
            Storm(secs, ang);
            Send(SubStorm, w => { w.Write(secs); w.Write(ang); });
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
            } catch (Exception e) { WinterExtras.LogOnce("blizzard send", e); }
        }

        // ---------------------------------------------------------------- messages
        private static void OnStorm(MessageReader r, PlayerControl sender) {
            float secs = r.ReadSingle(), ang = r.ReadSingle();
            if (!UCRpc.RequireHost("blizzard storm") || float.IsNaN(secs) || float.IsNaN(ang) || float.IsInfinity(secs) || float.IsInfinity(ang)) return;
            if (!WinterExtras.InRound() || MeetingHud.Instance != null) return;
            Storm(Mathf.Clamp(secs, 5f, 60f), ang);
        }

        private static void OnCalm(MessageReader r, PlayerControl sender) {
            if (!UCRpc.RequireHost("blizzard calm")) return;
            Calm();
        }

        // ---------------------------------------------------------------- every client
        private static void Storm(float secs, float angleDeg) {
            startAt = Time.time;
            length = secs;
            float a = angleDeg * Mathf.Deg2Rad;
            wind = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            warned = false;
            Started++;
        }

        private static void Calm() {
            startAt = -1f;
            strength = 0f;
        }

        /// <summary>Strength from the timeline: warning (0), ramp up, full, ramp down, over.</summary>
        private static void Step() {
            if (!Active) { strength = 0f; return; }
            float t = Time.time - startAt;
            if (!warned) {
                warned = true;
                try { CookieFx.ShowHint(WinterCookies.De() ? "Ein Schneesturm zieht auf!" : "A blizzard is coming!"); } catch { }
            }
            if (t < Warning) strength = 0f;
            else if (t < Warning + RampUp) strength = (t - Warning) / RampUp;
            else if (t < Warning + RampUp + length) strength = 1f;
            else if (t < Warning + RampUp + length + RampDown) strength = 1f - (t - Warning - RampUp - length) / RampDown;
            else { Calm(); Log("over"); }
        }

        // ---------------------------------------------------------------- the wind (own player only)
        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.FixedUpdate))]
        static class WindPatch {
            [HarmonyPriority(Priority.Low)]
            public static void Postfix(PlayerPhysics __instance) {
                try {
                    if (strength <= 0f || __instance == null || !__instance.AmOwner || __instance.body == null) return;
                    var pc = __instance.myPlayer;
                    if (pc == null || pc.Data == null || pc.Data.IsDead || !pc.CanMove || pc.inVent) return;
                    __instance.body.velocity += wind * (WindSpeed * strength);
                } catch { }
            }
        }

        // ---------------------------------------------------------------- the view (everybody alive and dead)
        [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CalculateLightRadius))]
        static class VisionPatch {
            [HarmonyPriority(Priority.LowerThanNormal)]
            public static void Postfix(ref float __result, [HarmonyArgument(0)] NetworkedPlayerInfo p) {
                try {
                    if (strength <= 0f || p == null || p.IsDead) return;
                    __result *= VisionFactor();
                } catch { }
            }
        }

        private static GameObject root;
        private static SpriteRenderer hazeSr;
        private static readonly List<(Transform T, SpriteRenderer Sr, float Speed, float Phase)> Streaks = new();
        private const int StreakCount = 120;
        private static Sprite hazeSprite, streakSprite;

        private static void View(float dt) {
            if (strength <= 0.001f || MeetingHud.Instance != null) {
                if (root != null && root.activeSelf) root.SetActive(false);
                return;
            }
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            float z = TopZ() - 0.03f;
            if (root == null) Build(c, halfW, halfH, z);
            if (!root.activeSelf) root.SetActive(true);
            hazeSr.transform.position = new Vector3(c.x, c.y, z + 0.01f);
            hazeSr.transform.localScale = new Vector3(halfW * 2f / 3.2f * 1.08f, halfH * 2f / 1.8f * 1.08f, 1f);
            hazeSr.color = new Color(1f, 1f, 1f, 0.7f * strength);
            float now = Time.time;
            float rot = Mathf.Atan2(wind.y, wind.x) * Mathf.Rad2Deg;
            foreach (var (t, sr, speed, phase) in Streaks) {
                if (t == null) continue;
                var p = t.position;
                p += (Vector3)(wind * speed * dt);
                p.y += Mathf.Sin(now * 3f + phase) * 0.4f * dt;
                if (p.x < c.x - halfW - 0.5f) p.x += 2f * halfW + 1f;
                if (p.x > c.x + halfW + 0.5f) p.x -= 2f * halfW + 1f;
                if (p.y < c.y - halfH - 0.5f) p.y += 2f * halfH + 1f;
                if (p.y > c.y + halfH + 0.5f) p.y -= 2f * halfH + 1f;
                t.position = new Vector3(p.x, p.y, z);
                t.eulerAngles = new Vector3(0f, 0f, rot);
                sr.color = new Color(1f, 1f, 1f, 0.8f * strength);
            }
        }

        private static void Build(Vector3 c, float halfW, float halfH, float z) {
            root = new GameObject("ColdCase_Blizzard") { layer = 8 };
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.hideFlags |= HideFlags.HideAndDontSave;
            hazeSr = Make("haze", Haze());
            hazeSr.sortingOrder = 30;
            for (int i = 0; i < StreakCount; i++) {
                var sr = Make("streak", Streak());
                sr.sortingOrder = 31;
                float s = UnityEngine.Random.Range(0.7f, 1.5f);
                sr.transform.localScale = new Vector3(s, s, 1f);
                sr.transform.position = new Vector3(c.x + UnityEngine.Random.Range(-halfW, halfW), c.y + UnityEngine.Random.Range(-halfH, halfH), z);
                Streaks.Add((sr.transform, sr, UnityEngine.Random.Range(6f, 11f), UnityEngine.Random.Range(0f, 6.28f)));
            }
        }

        private static SpriteRenderer Make(string name, Sprite s) {
            var go = new GameObject(name) { layer = root.layer };
            go.transform.SetParent(root.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            return sr;
        }

        private static float topZ = float.NaN, topZAt = -100f;

        /// <summary>z just in front of the camera's shadow quad: there the view shadow covers nothing.</summary>
        private static float TopZ() {
            if (!float.IsNaN(topZ) && Time.time - topZAt < 5f) return topZ;
            topZAt = Time.time;
            try {
                foreach (var sc in UnityEngine.Object.FindObjectsOfType<ShadowCollab>())
                    if (sc != null && sc.ShadowQuad != null) return topZ = sc.ShadowQuad.transform.position.z - 0.05f;
            } catch { }
            return topZ = -1f;
        }

        // ---------------------------------------------------------------- pictures
        private static Sprite Streak() {
            if (streakSprite != null) return streakSprite;
            var c = new WinterCanvas(0.6f, 0.14f, 100f, 0.3f, 0.07f);
            c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.24f, 0f, 0.24f, 0f, 0.014f), Color.white, 0.03f);
            c.Fill((x, y) => WinterCanvas.Circle(x, y, 0.22f, 0f, 0.03f), Color.white, 0.02f);
            return streakSprite = c.ToSprite("cc_blizzard_streak");
        }

        private static Sprite Haze() {
            if (hazeSprite != null) return hazeSprite;
            var c = new WinterCanvas(3.2f, 1.8f, 40f, 1.6f, 0.9f);
            c.Fill((x, y) => {
                float u = x / 1.6f, v = y / 0.9f;
                return 0.5f - Mathf.Sqrt(u * u + v * v) * 0.62f;           // thin in the middle, thick at the edges
            }, new Color(0.92f, 0.95f, 1f, 1f), 0.6f);
            return hazeSprite = c.ToSprite("cc_blizzard_haze");
        }
    }
}
