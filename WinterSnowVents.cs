// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterSnowVents - snowed-in vents.
 *
 * Host option 2242 (off by default, a gameplay feature: everybody needs the mod). At the start of every round and after
 * every meeting the host covers a share of the vents (option 2243) with a heap of snow. A snowed-in vent cannot be
 * entered, and inside the vent network its arrow is gone. Whoever may vent can dig one free: stand next to it for a
 * few seconds (option 2244) while a ring fills up. Digging is not hidden: everybody sees the snow fly off, so a player
 * caught next to a freshly dug vent has some explaining to do. A player who is inside a vent can always climb out.
 *
 * Messages (module 246):
 *     Sub 35 snow  [count][vent id, int]...  host -> all: exactly these vents are snowed in now
 *     Sub 36 dug   [vent id, int]             digger -> all: this vent is free again
 * The host's list replaces the old one. A dug message is taken from anybody alive who stands near that vent.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using TheOtherRoles;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterSnowVents {
        internal const byte SubSnow = 35, SubDug = 36;
        private const float Reach = 0.8f, FirstDelay = 2f, PuffTime = 0.7f;

        public static CustomOption SnowedVents, Share, DigTime;

        private sealed class Heap { public GameObject Go; public SpriteRenderer Sr; public Vector2 Pos; }
        private static readonly Dictionary<int, Heap> heaps = new();
        private static readonly List<(GameObject go, float born)> puffs = new();
        private static Sprite heapSprite, ringSprite, puffSprite;
        private static bool heapDrawn;
        private static GameObject ring;
        private static SpriteRenderer ringSr;
        private static float dig;
        private static bool ringOn;
        private static int digVent = -1;

        // host
        private static float canMoveSince = -1f;
        private static bool hostDone, wasMeeting;
        private static readonly System.Random rnd = new();

        // self test
        internal static bool DiagNoHost;
        internal static int Dug;
        internal static int Count => heaps.Count;
        internal static bool IsSnowed(Vent v) => v != null && heaps.ContainsKey(v.Id);
        internal static float DigProgress => dig;

        internal static void CreateOptions() {
            var g = CustomOption.CustomOptionType.General;
            SnowedVents = CustomOption.Create(2242, g, "Snowed-In Vents", false);
            Share = CustomOption.Create(2243, g, "Percent Of Vents Snowed In", 50f, 20f, 80f, 10f, SnowedVents);
            DigTime = CustomOption.Create(2244, g, "Seconds To Dig A Vent Free", 3f, 1f, 8f, 1f, SnowedVents);
            ColdCaseHandshake.Subs[SubSnow] = OnSnow;
            ColdCaseHandshake.Subs[SubDug] = OnDug;
            ColdCaseHandshake.GameplayFeatures.Add(() => WinterExtras.On(SnowedVents, false));
        }

        private static bool Wanted() => WinterExtras.On(SnowedVents, false) && ColdCaseHandshake.HostHasColdCase();
        private static bool AmHost() { try { return WinterExtras.FreePlay() || (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost); } catch { return false; } }
        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] snow vents: " + s);

        private static Vent VentById(int id) {
            try { foreach (var v in ShipStatus.Instance.AllVents) if (v != null && v.Id == id) return v; } catch { }
            return null;
        }

        // ---------------------------------------------------------------- tick
        internal static void Tick(float dt) {
            if (!ColdCaseFrame.InRound) {
                if (heaps.Count > 0 || canMoveSince >= 0f || hostDone) { Clear(); canMoveSince = -1f; hostDone = false; }
                return;
            }
            bool meeting = ColdCaseFrame.Meeting;
            if (meeting) { wasMeeting = true; canMoveSince = -1f; dig = 0f; ShowRing(null, 0f); return; }
            if (wasMeeting) { wasMeeting = false; hostDone = false; }   // a fresh snowfall after every meeting
            if (!WinterExtras.On(SnowedVents, false)) { if (heaps.Count > 0) Clear(); }
            if ((ColdCaseFrame.AmHost || ColdCaseFrame.FreePlay) && !DiagNoHost) HostTick();
            DigTick(dt);
            PuffTick();
        }

        private static void HostTick() {
            if (hostDone || !Wanted()) return;
            if (canMoveSince < 0f) {
                var lp = ColdCaseFrame.Me;
                if (lp is null || !lp.CanMove) return;
                canMoveSince = Time.time;
            }
            if (Time.time - canMoveSince < FirstDelay) return;
            hostDone = true;
            HostSnow(null);
        }

        /// <summary>Host: snow in the option's share of the vents (or exactly these ids) and tell everybody.</summary>
        internal static void HostSnow(List<int> exactly) {
            var ids = exactly;
            if (ids == null) {
                var all = new List<int>();
                try { foreach (var v in ShipStatus.Instance.AllVents) if (v != null) all.Add(v.Id); } catch { }
                int n = Mathf.RoundToInt(all.Count * WinterExtras.Num(Share, 50f) / 100f);
                for (int i = all.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (all[i], all[j]) = (all[j], all[i]); }
                ids = all.GetRange(0, Mathf.Clamp(n, 0, all.Count));
            }
            Log($"host snows in {ids.Count} vent(s): {string.Join(",", ids)}");
            Apply(ids);
            Send(SubSnow, w => { w.Write((byte)Mathf.Min(ids.Count, 255)); for (int i = 0; i < ids.Count && i < 255; i++) w.WritePacked(ids[i]); });
        }

        // ---------------------------------------------------------------- digging (own client)
        private static void DigTick(float dt) {
            var lp = ColdCaseFrame.Me;
            Heap near = null; int nearId = -1;
            if (heaps.Count > 0 && !ColdCaseFrame.MeDead) {
                Vector2 me = ColdCaseFrame.MePos;
                float best = Reach;
                foreach (var kv in heaps) {
                    float d = Fast.Dist(me, kv.Value.Pos);
                    if (d <= best) { best = d; near = kv.Value; nearId = kv.Key; }
                }
                if (near != null && !(lp.CanMove && !lp.inVent && CanVent(lp))) near = null;
            }
            if (near == null) { dig = 0f; digVent = -1; ShowRing(null, 0f); return; }
            if (nearId != digVent) { dig = 0f; digVent = nearId; }
            dig += dt;
            float need = Mathf.Max(0.5f, WinterExtras.Num(DigTime, 3f));
            ShowRing(near, dig / need);
            if (near.Go != null) near.Go.transform.localPosition = (Vector3)near.Pos + Fast.V3(Mathf.Sin(Time.time * 40f) * 0.02f, 0f, near.Go.transform.localPosition.z);
            if (dig < need) return;
            int id = nearId;
            dig = 0f; digVent = -1;
            Log($"{lp.Data?.PlayerName} dug vent {id} free");
            Free(id);
            Send(SubDug, w => w.WritePacked(id));
        }

        private static bool CanVent(PlayerControl p) {
            try { return p.roleCanUseVents(); } catch { return false; }
        }

        // ---------------------------------------------------------------- network
        private static void Send(byte sub, Action<MessageWriter> write) {
            if (WinterExtras.FreePlay()) return;
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null) return;
            try {
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write(sub);
                write(w);
                ac.FinishRpcImmediately(w);
            } catch (Exception e) { WinterExtras.LogOnce("snow vents send", e); }
        }

        private static void OnSnow(MessageReader r, PlayerControl sender) {
            int n = r.ReadByte();
            var ids = new List<int>(n);
            for (int i = 0; i < n; i++) ids.Add(r.ReadPackedInt32());
            if (!UCRpc.RequireHost("snow vents")) return;
            if (!WinterExtras.InRound()) return;
            Apply(ids);
        }

        private static void OnDug(MessageReader r, PlayerControl sender) {
            int id = r.ReadPackedInt32();
            if (sender == null || sender.Data == null || sender.Data.IsDead || !heaps.TryGetValue(id, out var h)) return;
            if (Vector2.Distance(sender.GetTruePosition(), h.Pos) > Reach + 1.2f) { Log($"dig of vent {id} by {sender.Data.PlayerName} ignored (too far)"); return; }
            Free(id);
        }

        // ---------------------------------------------------------------- every client
        private static void Apply(List<int> ids) {
            Clear();
            foreach (int id in ids) {
                var v = VentById(id);
                if (v == null) continue;
                Vector2 at = v.transform.position;
                // on the vent's own layer: a buried vent shows like the vent itself, also outside the light
                var go = new GameObject("ColdCase_SnowVent") { layer = v.gameObject.layer };
                // in front of the vent (vents sit a little behind the floor plane), behind players standing next to it
                go.transform.position = Fast.V3(at.x, at.y, v.transform.position.z - 0.001f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = HeapSprite();
                heaps[id] = new Heap { Go = go, Sr = sr, Pos = at };
            }
            // somebody standing in a vent that got buried keeps the arrows he has; the next SetButtons sorts them out
        }

        private static void Free(int id) {
            if (!heaps.TryGetValue(id, out var h)) return;
            heaps.Remove(id);
            Dug++;
            if (h.Go != null) {
                var p = new GameObject("ColdCase_SnowPuff") { layer = h.Go.layer };
                p.transform.position = h.Go.transform.position + Fast.V3(0f, 0f, -0.002f);
                p.AddComponent<SpriteRenderer>().sprite = PuffSprite();
                puffs.Add((p, Time.time));
                UnityEngine.Object.Destroy(h.Go);
            }
        }

        private static void PuffTick() {
            for (int i = puffs.Count - 1; i >= 0; i--) {
                var (go, born) = puffs[i];
                float k = (Time.time - born) / PuffTime;
                if (go == null || k >= 1f) { if (go != null) UnityEngine.Object.Destroy(go); puffs.RemoveAt(i); continue; }
                go.transform.localScale = Fast.One3 * (0.8f + 0.9f * k);
                var sr = go.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = Fast.Rgba(1f, 1f, 1f, 1f - k);
            }
        }

        private static void Clear() {
            foreach (var h in heaps.Values) if (h.Go != null) UnityEngine.Object.Destroy(h.Go);
            heaps.Clear();
            dig = 0f; digVent = -1;
            ShowRing(null, 0f);
        }

        private static void ShowRing(Heap at, float k) {
            if (at == null) {
                if (ringOn && Fast.Alive(ring)) ring.SetActive(false);
                ringOn = false;
                return;
            }
            ringOn = true;
            if (ring == null) {
                ring = new GameObject("ColdCase_DigRing") { layer = 5 };
                UnityEngine.Object.DontDestroyOnLoad(ring);
                ring.hideFlags |= HideFlags.HideAndDontSave;
                ringSr = ring.AddComponent<SpriteRenderer>();
                ringSr.sprite = RingSprite();
                ringSr.material = new Material(Shader.Find("Sprites/Default"));
            }
            ring.SetActive(true);
            ring.transform.position = Fast.V3(at.Pos.x, at.Pos.y + 0.55f, -1f);
            // the ring fills clockwise: drawn as a full ring, the missing part hidden by a rotating cut is not worth
            // it, so it grows instead
            ring.transform.localScale = Fast.One3 * (0.35f + 0.65f * Mathf.Clamp01(k));
            ringSr.color = Color.Lerp(Fast.Rgba(0.7f, 0.9f, 1f, 0.9f), Fast.Rgba(1f, 1f, 1f, 1f), k);
        }

        // ---------------------------------------------------------------- vent rules
        [HarmonyPatch(typeof(Vent), nameof(Vent.CanUse))]
        static class CanUsePatch {
            static void Postfix(Vent __instance, [HarmonyArgument(0)] NetworkedPlayerInfo pc, [HarmonyArgument(1)] ref bool canUse, [HarmonyArgument(2)] ref bool couldUse, ref float __result) {
                try {
                    if (heaps.Count == 0 || __instance == null || !heaps.ContainsKey(__instance.Id)) return;
                    if (pc != null && pc.Object != null && pc.Object.inVent) return;          // climbing out is always fine
                    canUse = couldUse = false;
                    __result = float.MaxValue;
                } catch { }
            }
        }

        [HarmonyPatch(typeof(Vent), nameof(Vent.TryMoveToVent))]
        static class MovePatch {
            static bool Prefix(Vent otherVent, ref bool __result) {
                try {
                    if (otherVent != null && heaps.ContainsKey(otherVent.Id)) { __result = false; return false; }
                } catch { }
                return true;
            }
        }

        [HarmonyPatch(typeof(Vent), nameof(Vent.SetButtons))]
        static class ArrowsPatch {
            static void Postfix(Vent __instance, bool enabled) {
                try {
                    if (!enabled || heaps.Count == 0 || __instance == null) return;
                    var near = __instance.NearbyVents;
                    var buttons = __instance.Buttons;
                    if (near == null || buttons == null) return;
                    for (int i = 0; i < near.Length && i < buttons.Length; i++)
                        if (near[i] != null && buttons[i] != null && heaps.ContainsKey(near[i].Id)) buttons[i].gameObject.SetActive(false);
                } catch { }
            }
        }

        /// <summary>Self test: how many move arrows of this vent are showing.</summary>
        internal static int ArrowsShowing(Vent v) {
            int n = 0;
            try { foreach (var b in v.Buttons) if (b != null && b.gameObject.activeSelf) n++; } catch { }
            return n;
        }

        // ---------------------------------------------------------------- pictures
        private static readonly Color Line = new Color(0.22f, 0.30f, 0.42f);

        // The drawn heap (extras_art, 368 x 220 px), its middle a little below the middle of the picture like the painted one.
        private static Sprite HeapSprite() => WinterArt.Or(ref heapSprite, ref heapDrawn, "snow_heap.png", 1.12f, 0.5f, 0.42f, HeapPainted);

        private static Sprite HeapPainted() {
            if (heapSprite != null) return heapSprite;
            var c = new WinterCanvas(1.2f, 0.8f, 180f, 0.6f, 0.32f);
            var snow = new Color(0.96f, 0.98f, 1f);
            var shade = new Color(0.78f, 0.86f, 0.95f);
            Func<float, float, float> heap = (x, y) => Mathf.Min(
                Mathf.Min(WinterCanvas.Ellipse(x, y, 0f, 0f, 0.5f, 0.26f), WinterCanvas.Ellipse(x, y, -0.16f, 0.12f, 0.26f, 0.2f)),
                Mathf.Min(WinterCanvas.Ellipse(x, y, 0.18f, 0.1f, 0.25f, 0.18f), WinterCanvas.Ellipse(x, y, 0.02f, 0.2f, 0.18f, 0.15f)));
            c.Shape(heap, snow, Line, 0.018f);
            // a shadow tone along the lower edge and a few lumps
            c.Fill((x, y) => Mathf.Max(heap(x, y) + 0.02f, -(y + 0.08f)), shade);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, -0.22f, -0.02f, 0.07f, 0.04f), shade);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0.25f, 0.05f, 0.06f, 0.035f), shade);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, -0.05f, 0.27f, 0.07f, 0.035f), Color.white);
            return heapSprite = c.ToSprite("cc_snow_vent");
        }

        private static Sprite RingSprite() {
            if (ringSprite != null) return ringSprite;
            var c = new WinterCanvas(0.5f, 0.5f, 200f, 0.25f, 0.25f);
            c.Fill((x, y) => Mathf.Abs(WinterCanvas.Circle(x, y, 0f, 0f, 0.19f)) - 0.035f, new Color(0.2f, 0.35f, 0.55f, 0.8f));
            c.Fill((x, y) => Mathf.Abs(WinterCanvas.Circle(x, y, 0f, 0f, 0.19f)) - 0.022f, Color.white);
            // a small shovel in the middle
            c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.06f, 0.07f, 0.03f, -0.03f, 0.012f), new Color(0.55f, 0.36f, 0.2f));
            c.Fill((x, y) => WinterCanvas.Box(x, y, 0.06f, -0.06f, 0.04f, 0.05f, 0.015f), new Color(0.7f, 0.76f, 0.82f));
            return ringSprite = c.ToSprite("cc_dig_ring");
        }

        private static Sprite PuffSprite() {
            if (puffSprite != null) return puffSprite;
            var c = new WinterCanvas(1.2f, 1.0f, 120f, 0.6f, 0.4f);
            var rr = new System.Random(7);
            for (int i = 0; i < 14; i++) {
                float a = (float)rr.NextDouble() * Mathf.PI * 2f, d = 0.15f + (float)rr.NextDouble() * 0.3f, s = 0.04f + (float)rr.NextDouble() * 0.06f;
                float cx = Mathf.Cos(a) * d, cy = Mathf.Sin(a) * d * 0.7f + 0.05f;
                c.Fill((x, y) => WinterCanvas.Circle(x, y, cx, cy, s), new Color(1f, 1f, 1f, 0.9f), 0.02f);
            }
            return puffSprite = c.ToSprite("cc_snow_puff");
        }
    }
}
