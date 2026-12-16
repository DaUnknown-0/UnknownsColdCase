// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterSnowmen - a dead body snows over and becomes a snowman (user picked the idea on 2026-12-04).
 *
 * Looks only, nothing goes over the network: every client with the mod turns the bodies it sees into snowmen after the
 * host's delay (option 2231). The body itself stays what it is (report, Vulture, Cleaner, Undertaker and so on work as
 * before), only its pictures fade out and a snowman grows in its place, as a child of the body so it moves and
 * disappears with it. The snowman keeps what a body tells you: the scarf has the victim's colour and the victim's hat
 * sits on its head (whole-figure costume hats are left out, they would bury the snowman).
 */

using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterSnowmen {
        private const float Grow = 1.4f;                   // seconds the snowman takes to rise
        private const float Size = 0.82f;                  // a little shorter than a crewmate
        private const float Height = 1.06f;                // top of the head above the picture's origin

        private sealed class Snowed {
            public DeadBody Body;
            public float Seen;                             // Time.time of the first sight
            public Transform Root;
            public SpriteRenderer Base, Scarf, HatFront, HatBack;
            public readonly List<(SpriteRenderer sr, float a)> Old = new();
            public bool Finished;
            public Vector3 Scale = Vector3.one;         // undoes the body's own scale
        }

        private static readonly Dictionary<int, Snowed> bodies = new();
        private static readonly List<int> gone = new();
        private static float nextScan;
        private static Sprite baseSprite, scarfSprite;
        private static bool baseDrawn, scarfForDrawn;

        internal static int Count => bodies.Count;
        internal static int Built { get; private set; }

        internal static void Tick(float dt) {
            if (!WinterExtras.On(WinterExtras.SnowmanBodies, true) || !WinterExtras.InRound()
                || !ColdCaseHandshake.HostHasColdCase()) {
                if (bodies.Count > 0) Clear();
                return;
            }
            float now = Time.time;
            if (now >= nextScan) {
                nextScan = now + 0.4f;
                // a full scene scan, hence only every 0.4 s
                foreach (var b in UnityEngine.Object.FindObjectsOfType<DeadBody>()) {
                    if (b == null) continue;
                    int id = b.GetInstanceID();
                    if (!bodies.ContainsKey(id)) bodies[id] = new Snowed { Body = b, Seen = now };
                }
            }
            if (bodies.Count == 0) return;
            float delay = WinterExtras.Num(WinterExtras.SnowmanDelay, 6f);
            gone.Clear();
            foreach (var kv in bodies) {
                var s = kv.Value;
                if (s.Body == null) { gone.Add(kv.Key); continue; }
                if (s.Finished) continue;
                float t = now - s.Seen - delay;
                if (t < 0f) continue;
                if (s.Root == null) Build(s);
                if (s.Root == null) { s.Finished = true; continue; }
                float k = Mathf.Clamp01(t / Grow);
                // rises out of the ground with a small overshoot
                float e = 1f - Mathf.Pow(1f - k, 3f);
                float over = 1f + 0.12f * Mathf.Sin(k * Mathf.PI) * (1f - k);
                s.Root.localScale = new Vector3(s.Scale.x * (0.75f + 0.25f * e), s.Scale.y * e * over, 1f);
                float fade = Mathf.Clamp01(k * 2f);
                foreach (var (sr, a) in s.Old) {
                    if (sr == null) continue;
                    var c = sr.color; c.a = a * (1f - fade); sr.color = c;
                    if (k >= 1f) sr.enabled = false;
                }
                if (k >= 1f) s.Finished = true;
            }
            foreach (int id in gone) bodies.Remove(id);
        }

        private static void Build(Snowed s) {
            try {
                var body = s.Body;
                SpriteRenderer first = null;
                foreach (var sr in body.GetComponentsInChildren<SpriteRenderer>(true)) {
                    if (sr == null) continue;
                    if (first == null && sr.enabled) first = sr;
                    s.Old.Add((sr, sr.color.a));
                }
                var go = new GameObject("ColdCase_Snowman") { layer = body.gameObject.layer };
                go.transform.SetParent(body.transform, false);
                // the body's picture lies around its transform; the snowman stands with its foot a little below
                var ls = body.transform.lossyScale;
                var rootScale = s.Scale = new Vector3(Size / Mathf.Max(0.01f, Mathf.Abs(ls.x)), Size / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
                go.transform.localPosition = new Vector3(0f, -0.28f / Mathf.Max(0.01f, Mathf.Abs(ls.y)), -0.001f);
                go.transform.localScale = new Vector3(rootScale.x, 0f, 1f);
                s.Root = go.transform;

                s.Base = Layer(go.transform, "snow", Art.Base(), 0, first);
                s.Scarf = Layer(go.transform, "scarf", Art.Scarf(), 1, first);

                Color col = new Color(0.8f, 0.2f, 0.2f);
                PlayerControl victim = null;
                try {
                    var info = GameData.Instance != null ? GameData.Instance.GetPlayerById(body.ParentId) : null;
                    if (info != null) {
                        victim = info.Object;
                        int cid = info.DefaultOutfit.ColorId;
                        if (cid >= 0 && cid < Palette.PlayerColors.Length) col = Palette.PlayerColors[cid];
                    }
                } catch { }
                s.Scarf.color = col;
                if (victim != null) TryHat(s, victim, first);
                Built++;
            } catch (Exception e) {
                WinterExtras.LogOnce("snowman build", e);
                if (s.Root != null) UnityEngine.Object.Destroy(s.Root.gameObject);
                s.Root = null;
            }
        }

        private static SpriteRenderer Layer(Transform parent, string name, Sprite sprite, int step, SpriteRenderer like) {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.0001f * step);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (like != null) { sr.sortingLayerID = like.sortingLayerID; sr.sortingOrder = like.sortingOrder + 1 + step; }
            return sr;
        }

        // The victim's hat: the pictures the hat shows on the (now ghost) player, copied onto the snowman's head.
        private static void TryHat(Snowed s, PlayerControl victim, SpriteRenderer like) {
            try {
                var hat = victim.cosmetics != null ? victim.cosmetics.hat : null;
                if (hat == null || hat.Hat == null) return;
                if (WinterBody.BodylessHats.Contains(hat.Hat.name)) return;
                var front = hat.FrontLayer; var back = hat.BackLayer;
                Sprite f = front != null ? front.sprite : null, b = back != null ? back.sprite : null;
                if (f == null && b == null) return;
                // costume hats of other mods are whole figures too: anything taller than a head and a half stays off
                var big = f != null ? f : b;
                if (big.bounds.size.y > 2.4f || big.bounds.size.x > 2.4f) return;
                float hs = 0.6f;                                                    // hat size on the smaller snow head
                var at = new Vector3(0f, Height - 0.26f, 0f);
                if (b != null) s.HatBack = HatLayer(s.Root, "hatBack", b, back, at, hs, -1, like, victim);
                if (f != null) s.HatFront = HatLayer(s.Root, "hatFront", f, front, at, hs, 4, like, victim);
            } catch (Exception e) { WinterExtras.LogOnce("snowman hat", e); }
        }

        private static SpriteRenderer HatLayer(Transform root, string name, Sprite sprite, SpriteRenderer src, Vector3 at, float scale, int step,
            SpriteRenderer like, PlayerControl victim) {
            var go = new GameObject(name) { layer = root.gameObject.layer };
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(at.x, at.y, -0.0001f * step);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            try {
                // colour-adaptive hats draw with the player material; it needs the victim's colours
                if (src.sharedMaterial != null) sr.sharedMaterial = src.sharedMaterial;
                PlayerMaterial.SetColors(victim.Data.DefaultOutfit.ColorId, sr);
            } catch { }
            if (like != null) { sr.sortingLayerID = like.sortingLayerID; sr.sortingOrder = like.sortingOrder + 3 + step; }
            return sr;
        }

        /// <summary>The snowman's pictures (the cookies' Snowman Disguise stands one where a player hides).</summary>
        internal static Sprite BaseSprite() => Art.Base();
        internal static Sprite ScarfSprite() => Art.Scarf();

        internal static void Clear() {
            foreach (var s in bodies.Values) {
                try {
                    if (s.Root != null) UnityEngine.Object.Destroy(s.Root.gameObject);
                    foreach (var (sr, a) in s.Old) {
                        if (sr == null) continue;
                        var c = sr.color; c.a = a; sr.color = c; sr.enabled = true;
                    }
                } catch { }
            }
            bodies.Clear();
        }

        // ------------------------------------------------------------------ artwork
        private static class Art {
            static readonly Color Line = new Color(0.10f, 0.13f, 0.20f);
            static readonly Color Snow = new Color(0.96f, 0.98f, 1f);
            static readonly Color Shade = new Color(0.76f, 0.84f, 0.93f);
            static readonly Color Coal = new Color(0.13f, 0.14f, 0.18f);
            const float Lw = 0.032f;

            static WinterCanvas New() => new WinterCanvas(1.2f, 1.2f, 256f, 0.6f, 0.06f);

            // The drawn snowman (extras_art, 370 x 336 px with its ground shadow, tools/extras_art/masse.json): head top in
            // row 5, feet in row 320, so 297 px are one unit and the body is as tall as the painted one (1.06). The neck
            // lies in row 124, that is 0.66 above the feet; the painted scarf sits at 0.61 and is lifted by the difference.
            private const float DrawnNeckLift = 0.05f;

            internal static Sprite Base() => WinterArt.Or(ref baseSprite, ref baseDrawn, "snowman.png", 1.245f, 0.5f, 0.0476f, BasePainted);

            private static Sprite BasePainted() {
                if (baseSprite != null) return baseSprite;
                var c = New();
                // shadow on the ground
                c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0.02f, 0.03f, 0.40f, 0.075f), new Color(0f, 0f, 0f, 0.28f), 0.05f);
                // arms: sticks with a twig each
                var wood = new Color(0.45f, 0.30f, 0.18f);
                c.Shape((x, y) => Mathf.Min(WinterCanvas.Capsule(x, y, -0.24f, 0.44f, -0.50f, 0.62f, 0.028f), WinterCanvas.Capsule(x, y, -0.42f, 0.565f, -0.46f, 0.70f, 0.022f)), wood, Line, 0.018f);
                c.Shape((x, y) => Mathf.Min(WinterCanvas.Capsule(x, y, 0.24f, 0.44f, 0.50f, 0.58f, 0.028f), WinterCanvas.Capsule(x, y, 0.40f, 0.535f, 0.50f, 0.44f, 0.022f)), wood, Line, 0.018f);
                // body
                Ball(c, 0f, 0.34f, 0.335f);
                // head
                Ball(c, 0f, 0.82f, 0.24f);
                // buttons
                foreach (float by in new[] { 0.40f, 0.27f, 0.14f })
                    c.Fill((x, y) => WinterCanvas.Circle(x, y, 0.005f, by, 0.032f), Coal);
                // eyes
                c.Fill((x, y) => WinterCanvas.Circle(x, y, -0.085f, 0.875f, 0.03f), Coal);
                c.Fill((x, y) => WinterCanvas.Circle(x, y, 0.08f, 0.875f, 0.03f), Coal);
                c.Fill((x, y) => WinterCanvas.Circle(x, y, -0.094f, 0.885f, 0.009f), Color.white);
                c.Fill((x, y) => WinterCanvas.Circle(x, y, 0.071f, 0.885f, 0.009f), Color.white);
                // mouth: five pieces of coal on a curve
                for (int i = 0; i < 5; i++) {
                    float mx = -0.09f + 0.045f * i, my = 0.735f - 0.022f * (1f - Mathf.Abs(i - 2) / 2f) - 0.008f;
                    c.Fill((x, y) => WinterCanvas.Circle(x, y, mx, my + 0.03f * Mathf.Abs(i - 2) / 2f, 0.014f), Coal);
                }
                // carrot
                c.Shape((x, y) => WinterCanvas.Tri(x, y, -0.005f, 0.85f, -0.005f, 0.77f, 0.22f, 0.79f), new Color(0.96f, 0.55f, 0.14f), Line, 0.018f);
                baseSprite = c.ToSprite("cc_snowman");
                return baseSprite;
            }

            // white ball with a shadow crescent at the lower right
            static void Ball(WinterCanvas c, float cx, float cy, float r) {
                c.Shape((x, y) => WinterCanvas.Circle(x, y, cx, cy, r), Snow, Line, Lw);
                c.Fill((x, y) => Mathf.Max(WinterCanvas.Circle(x, y, cx, cy, r - Lw), -WinterCanvas.Circle(x, y, cx - r * 0.2f, cy + r * 0.2f, r * 1.02f)), Shade);
            }

            /// <summary>The scarf, white so the renderer can tint it with the victim's colour.</summary>
            internal static Sprite Scarf() {
                Base();                                             // decides whether the drawn snowman is there
                if (scarfSprite != null && scarfForDrawn == baseDrawn) return scarfSprite;
                scarfForDrawn = baseDrawn;
                float up = baseDrawn ? DrawnNeckLift : 0f;          // the scarf follows the neck of the picture in use
                var c = New();
                var dark = new Color(0.62f, 0.62f, 0.66f);
                // the end that hangs down
                c.Shape((x, y) => WinterCanvas.Box(x, y - up, 0.15f, 0.50f, 0.055f, 0.12f, 0.02f), Color.white, Line, 0.022f);
                c.Fill((x, y) => WinterCanvas.Box(x, y - up, 0.15f, 0.40f, 0.035f, 0.012f, 0.004f), dark);
                // the band around the neck
                c.Shape((x, y) => WinterCanvas.Box(x, y - up, 0f, 0.61f, 0.235f, 0.058f, 0.05f), Color.white, Line, 0.022f);
                c.Fill((x, y) => Mathf.Max(WinterCanvas.Box(x, y - up, 0f, 0.61f, 0.213f, 0.036f, 0.03f), y - up - 0.595f), new Color(0.80f, 0.80f, 0.84f));
                scarfSprite = c.ToSprite("cc_snowman_scarf");
                return scarfSprite;
            }
        }
    }
}
