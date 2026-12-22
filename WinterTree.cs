// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterTree - a Christmas tree in the lobby that the players decorate together.
 *
 * Host option 2245 (on by default, looks only, nothing changes in the round). At the back wall of the lobby, between
 * the places the players appear on, stands a bare tree. Whoever walks up to it and stays for a moment hangs a bauble in his own colour (one each, on a
 * branch picked by his player id, so every screen shows it in the same place). Once everybody in the lobby has hung
 * one (two players at least), the star on top lights up and the tree sparkles. A player who leaves takes his bauble
 * with him.
 *
 * No messages: every client sees where the players stand and decides by itself who reached the tree. Two screens may
 * differ by a moment, never by the result. The tree is a child of the lobby, so it goes away with it.
 */

using System;
using System.Collections.Generic;
using TheOtherRoles;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterTree {
        private const float Reach = 1.0f, Hold = 0.7f, TreeH = 2.3f;

        public static CustomOption Tree;

        private static GameObject root;
        private static Vector2 at;
        private static SpriteRenderer starSr, glowSr;
        private static readonly Dictionary<byte, (GameObject go, float born)> baubles = new();
        private static readonly Dictionary<byte, float> holds = new();
        private static readonly List<(Transform t, float born)> sparks = new();
        private static readonly HashSet<byte> present = new();
        private static float grownUpTo = -1f;
        private static bool dark;                    // star and glow show the unfinished tree
        private static bool complete;
        private static float completeAt, nextSpark;
        private static Sprite treeSprite, baubleSprite, shineSprite, starSprite, glowSprite, sparkSprite;
        private static bool treeDrawn, baubleDrawn, starDrawn;
        private static readonly System.Random rnd = new();

        // self test
        internal static bool DiagForce;
        internal static Vector2 DiagAt;
        internal static int Hung => baubles.Count;
        internal static bool Complete => complete;
        internal static Vector2 Where => at;

        internal static void CreateOptions() {
            Tree = CustomOption.Create(2245, CustomOption.CustomOptionType.General, "Lobby Christmas Tree", true);
        }

        private static bool Wanted() {
            if (!WinterExtras.On(Tree, true)) return false;
            if (DiagForce) return ColdCaseFrame.Me is not null;
            return ColdCaseFrame.InLobby && ColdCaseFrame.HostHasMod;
        }

        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] tree: " + s);

        internal static void Tick(float dt) {
            if (!Wanted()) { if (root is not null || baubles.Count > 0) Remove(); return; }
            if (!Fast.Alive(root)) Build();
            if (!Fast.Alive(root)) return;
            present.Clear();
            var players = ColdCaseFrame.Players;
            for (int n = 0; n < ColdCaseFrame.PlayerCount; n++) {
                byte id = players[n].Id;
                if (baubles.ContainsKey(id) && players[n].Alive) { present.Add(id); continue; }
                var p = players[n].Pc;
                var data = p.Data;
                if (!Fast.Alive(data) || data.Disconnected) continue;
                present.Add(id);
                if (baubles.ContainsKey(id)) continue;
                bool near = Fast.Dist(players[n].Pos, at) <= Reach;
                float h = near ? (holds.TryGetValue(id, out var o) ? o : 0f) + dt : 0f;
                holds[id] = h;
                if (h >= Hold) HangBauble(p);
            }
            // whoever left takes his bauble along
            List<byte> gone = null;
            foreach (var id in baubles.Keys) if (!present.Contains(id)) (gone ??= new List<byte>()).Add(id);
            if (gone != null) foreach (var id in gone) { if (baubles[id].go != null) UnityEngine.Object.Destroy(baubles[id].go); baubles.Remove(id); }

            bool all = present.Count >= 2;
            foreach (var id in present) if (!baubles.ContainsKey(id)) { all = false; break; }
            if (all && !complete) {
                complete = true;
                completeAt = Time.time;
                Log($"complete with {baubles.Count} baubles");
                try { HudManager.Instance.Notifier.AddDisconnectMessage("<color=#FFD966>The tree is done. Merry Christmas!</color>"); } catch { }
            } else if (!all && complete) {
                complete = false;                       // a newcomer has not hung his yet
            }
            Animate();
        }

        private static void Build() {
            at = DiagForce ? DiagAt : LobbySpot();
            root = new GameObject("ColdCase_LobbyTree") { layer = 11 };
            dark = false;
            if (!DiagForce && LobbyBehaviour.Instance != null) root.transform.SetParent(LobbyBehaviour.Instance.transform, false);
            // the trunk stands where "at" is; the tree is sorted like a player standing there
            root.transform.position = new Vector3(at.x, at.y + 0.05f, (at.y + 0.05f) / 1000f + 0.0004f);
            Child("tree", TreeSprite(), Vector3.zero);
            glowSr = Child("glow", GlowSprite(), new Vector3(0f, TreeH, 0.0003f));
            glowSr.color = new Color(1f, 0.9f, 0.5f, 0f);
            starSr = Child("star", StarSprite(), new Vector3(0f, TreeH, -0.0003f));
            starSr.color = new Color(0.55f, 0.55f, 0.5f);
            Log(FormattableString.Invariant($"stands at {at.x:F2},{at.y:F2}"));
        }

        private static SpriteRenderer Child(string name, Sprite s, Vector3 local) {
            var go = new GameObject(name) { layer = 11 };
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = local;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            return sr;
        }

        /// <summary>At the back wall of the lobby, in the gap between the two rows of places the players appear on:
        /// clear of the crates, the laptop, the wardrobe and the ramp, and out of reach of every one of those places
        /// (nobody hangs a bauble just by joining). The lobby is the same ship on every map.</summary>
        private static Vector2 LobbySpot() => new Vector2(0.05f, 2.25f);

        private static void HangBauble(PlayerControl p) {
            byte id = p.PlayerId;
            var slot = Slot(id);
            var go = new GameObject("bauble") { layer = 11 };
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = Fast.V3(slot.x, slot.y, -0.0001f - id * 0.000001f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = BaubleSprite();
            try { sr.color = Palette.PlayerColors[Mathf.Clamp(p.Data.DefaultOutfit.ColorId, 0, Palette.PlayerColors.Length - 1)]; } catch { }
            var sh = new GameObject("shine") { layer = 11 };
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = Fast.V3(0f, 0f, -0.00005f);
            sh.AddComponent<SpriteRenderer>().sprite = ShineSprite();
            baubles[id] = (go, Time.time);
            Log($"{p.Data?.PlayerName} ({id}) hangs a bauble");
        }

        // 24 places on the branches, spread so that the first players fill the tree from the bottom up
        private static readonly Vector2[] Slots = BuildSlots();
        private static Vector2[] BuildSlots() {
            var list = new List<Vector2>();
            // rows: (height above the trunk foot, half width of the branches there)
            var rows = new[] { (0.62f, 0.62f), (1.05f, 0.48f), (1.45f, 0.36f), (1.82f, 0.22f) };
            int[] per = { 7, 7, 6, 4 };
            for (int r = 0; r < rows.Length; r++) {
                var (h, w) = rows[r];
                for (int i = 0; i < per[r]; i++) {
                    float t = per[r] == 1 ? 0.5f : i / (float)(per[r] - 1);
                    list.Add(new Vector2(Mathf.Lerp(-w, w, t), h + ((i & 1) == 0 ? 0f : 0.07f)));
                }
            }
            // spread order: bottom row first, alternating sides
            var order = new List<Vector2>();
            int[] pick = { 3, 10, 0, 6, 7, 13, 2, 4, 16, 8, 12, 1, 5, 18, 9, 11, 14, 20, 15, 17, 19, 21, 22, 23 };
            foreach (int k in pick) order.Add(list[k]);
            return order.ToArray();
        }

        private static Vector2 Slot(byte id) => Slots[id % Slots.Length];

        private static void Animate() {
            float now = ColdCaseFrame.Now;
            foreach (var b in baubles.Values) {
                if (b.born <= grownUpTo || !Fast.Alive(b.go)) continue;
                float k = Mathf.Clamp01((now - b.born) / 0.35f);
                float pop = k < 1f ? Mathf.Sin(k * Mathf.PI) * 0.35f + k : 1f;
                b.go.transform.localScale = Fast.V3(pop, pop, pop);
            }
            grownUpTo = now - 0.35f;                     // these have been shown at full size
            if (complete) {
                dark = false;
                float k = Mathf.Clamp01((now - completeAt) / 0.8f);
                starSr.color = Color.Lerp(Fast.Rgba(0.55f, 0.55f, 0.5f), Fast.Rgba(1f, 0.86f, 0.25f), k);
                float pulse = 0.75f + 0.25f * Mathf.Sin(now * 3f);
                glowSr.color = Fast.Rgba(1f, 0.9f, 0.5f, k * 0.8f * pulse);
                glowSr.transform.localScale = Fast.One3 * (0.9f + 0.15f * Mathf.Sin(now * 3f));
                if (now >= nextSpark) {
                    nextSpark = now + 0.18f;
                    var s = new GameObject("spark") { layer = 11 };
                    s.transform.SetParent(root.transform, false);
                    float y = 0.3f + (float)rnd.NextDouble() * 1.8f, w = (TreeH - y) / TreeH * 0.75f;
                    s.transform.localPosition = Fast.V3(((float)rnd.NextDouble() * 2f - 1f) * w, y, -0.0002f);
                    s.AddComponent<SpriteRenderer>().sprite = SparkSprite();
                    sparks.Add((s.transform, now));
                }
            } else if (!dark) {
                dark = true;
                starSr.color = Fast.Rgba(0.55f, 0.55f, 0.5f);
                glowSr.color = Fast.Rgba(1f, 0.9f, 0.5f, 0f);
            }
            for (int i = sparks.Count - 1; i >= 0; i--) {
                var (t, born) = sparks[i];
                float k = (now - born) / 0.7f;
                if (t == null || k >= 1f) { if (t != null) UnityEngine.Object.Destroy(t.gameObject); sparks.RemoveAt(i); continue; }
                t.localScale = Fast.One3 * Mathf.Sin(k * Mathf.PI);
            }
        }

        private static void Remove() {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            baubles.Clear();
            holds.Clear();
            sparks.Clear();
            complete = false;
        }

        // ---------------------------------------------------------------- pictures
        private static readonly Color Line = new Color(0.07f, 0.16f, 0.10f);

        // Drawn pictures (extras_art, 410 x 560, 79 x 96 and 135 x 128 px): the tree stands with its trunk foot on the
        // origin and its tip a little below the star (TreeH), the bauble has the middle of its ball on the origin (the cap
        // sits above), the star its middle. Bauble and star stay white and yellow, the code tints them.
        private static Sprite TreeSprite() => WinterArt.Or(ref treeSprite, ref treeDrawn, "lobby_tree.png", 1.63f, 0.5f, 0.005f, TreePainted);
        private static Sprite BaubleSprite() => WinterArt.Or(ref baubleSprite, ref baubleDrawn, "tree_bauble.png", 0.2f, 0.5f, 0.42f, BaublePainted);
        private static Sprite StarSprite() => WinterArt.Or(ref starSprite, ref starDrawn, "tree_star.png", 0.44f, 0.5f, 0.44f, StarPainted);

        private static Sprite TreePainted() {
            if (treeSprite != null) return treeSprite;
            var c = new WinterCanvas(1.8f, 2.3f, 160f, 0.9f, 0.12f);
            var trunk = new Color(0.45f, 0.28f, 0.15f);
            c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.1f, 0.13f, 0.18f, 0.03f), trunk, new Color(0.18f, 0.1f, 0.05f), 0.02f);
            var green = new Color(0.20f, 0.52f, 0.30f);
            var greenDark = new Color(0.14f, 0.40f, 0.23f);
            // three tiers, bottom first so the upper ones lie on top
            var tiers = new[] { (0.25f, 1.25f, 0.8f), (0.78f, 1.70f, 0.62f), (1.25f, 2.12f, 0.45f) };
            foreach (var (b, top, w) in tiers) {
                float bb = b, tt = top, ww = w;
                Func<float, float, float> tri = (x, y) => Mathf.Min(WinterCanvas.Tri(x, y, -ww, bb + 0.05f, ww, bb + 0.05f, 0f, tt),
                    WinterCanvas.Ellipse(x, y, 0f, bb + 0.05f, ww * 0.98f, 0.09f));
                c.Shape(tri, green, Line, 0.022f);
                // the shadow side and a line of snow along the lower edge
                c.Fill((x, y) => Mathf.Max(tri(x, y) + 0.025f, -x), greenDark);
                c.Fill((x, y) => Mathf.Max(WinterCanvas.Ellipse(x, y, 0f, bb + 0.06f, ww * 0.9f, 0.075f), -tri(x, y) - 0.1f) , new Color(0.95f, 0.98f, 1f, 0.95f), 0.01f);
            }
            return treeSprite = c.ToSprite("cc_lobby_tree");
        }

        private static Sprite BaublePainted() {
            if (baubleSprite != null) return baubleSprite;
            var c = new WinterCanvas(0.24f, 0.26f, 300f, 0.12f, 0.11f);
            c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.105f, 0.03f, 0.022f, 0.008f), new Color(0.8f, 0.8f, 0.8f), new Color(0.15f, 0.15f, 0.15f), 0.008f);
            c.Shape((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.095f), Color.white, new Color(0.12f, 0.12f, 0.16f), 0.016f);
            return baubleSprite = c.ToSprite("cc_tree_bauble");
        }

        private static Sprite ShineSprite() {
            if (shineSprite != null) return shineSprite;
            var c = new WinterCanvas(0.24f, 0.26f, 300f, 0.12f, 0.11f);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, -0.03f, 0.035f, 0.028f, 0.02f), new Color(1f, 1f, 1f, 0.85f), 0.006f);
            return shineSprite = c.ToSprite("cc_tree_shine");
        }

        private static Sprite StarPainted() {
            if (starSprite != null) return starSprite;
            var c = new WinterCanvas(0.46f, 0.46f, 260f, 0.23f, 0.2f);
            Func<float, float, float> star = (x, y) => {
                float d = float.MaxValue;
                for (int i = 0; i < 5; i++) {
                    float a = Mathf.PI / 2f + i * Mathf.PI * 2f / 5f, a1 = a + Mathf.PI / 5f, a2 = a - Mathf.PI / 5f;
                    d = Mathf.Min(d, WinterCanvas.Tri(x, y, Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f, Mathf.Cos(a1) * 0.08f, Mathf.Sin(a1) * 0.08f, Mathf.Cos(a2) * 0.08f, Mathf.Sin(a2) * 0.08f));
                }
                return Mathf.Min(d, WinterCanvas.Circle(x, y, 0f, 0f, 0.085f));
            };
            c.Shape(star, Color.white, new Color(0.35f, 0.25f, 0.05f), 0.018f);
            return starSprite = c.ToSprite("cc_tree_star");
        }

        private static Sprite GlowSprite() {
            if (glowSprite != null) return glowSprite;
            var c = new WinterCanvas(1.2f, 1.2f, 100f, 0.6f, 0.6f);
            c.Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.12f), new Color(1f, 1f, 1f, 0.9f), 0.45f);
            return glowSprite = c.ToSprite("cc_tree_glow");
        }

        private static Sprite SparkSprite() {
            if (sparkSprite != null) return sparkSprite;
            var c = new WinterCanvas(0.16f, 0.16f, 300f, 0.08f, 0.08f);
            c.Fill((x, y) => Mathf.Min(WinterCanvas.Box(x, y, 0f, 0f, 0.07f, 0.012f, 0.01f), WinterCanvas.Box(x, y, 0f, 0f, 0.012f, 0.07f, 0.01f)), new Color(1f, 0.97f, 0.75f));
            return sparkSprite = c.ToSprite("cc_tree_spark");
        }
    }
}
