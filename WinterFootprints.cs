// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterFootprints - footprints in the snow (user picked the idea on 2026-12-04).
 *
 * On the winter maps with snow on the ground (Glacier Lodge, Krampus Market, the grounds of Hollowmere Winter) everybody
 * who walks leaves boot prints that fade after the host's time (option 2233). All prints look the same: neutral grey,
 * no player colour, so a print says "somebody walked here", not who. Invisible roles leave them too.
 *
 * Nothing goes over the network: every client knows where the others stand and draws the prints itself. The prints sit
 * on the players' layer (like TOR's Detective prints), so they only show where your own light reaches. The option
 * counts as a gameplay feature (ColdCaseHandshake.GameplayFeatures): the host cannot start while somebody lacks the
 * mod, otherwise some would read tracks the others cannot see.
 */

using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterFootprints {
        private const float Step = 0.44f;                    // distance between two prints
        private const float Side = 0.075f;                   // left and right foot, off the walking line
        private const int MaxPrints = 900;
        private static readonly Color Tone = new Color(0.34f, 0.42f, 0.54f);

        private sealed class Walker { public Vector2 Last; public bool Left; }
        private sealed class Print { public GameObject Go; public SpriteRenderer Sr; public float Born, Shown; public Vector2 At; }

        private static readonly Dictionary<byte, Walker> walkers = new();
        private static readonly List<Print> prints = new();
        private static readonly Stack<Print> pool = new();
        private static Sprite printSprite;

        /// <summary>Self test: prints on any map.</summary>
        internal static bool DiagForce;
        internal static int Made { get; private set; }
        internal static int Live => prints.Count;

        // Separate method so the Atlas type is only resolved when Atlas is installed (soft dependency).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string AtlasKey() => UnknownsAtlas.AtlasMaps.ActiveKey;

        private static string cachedKey;
        private static float nextKeyCheck;

        private static string MapKey() {
            if (!ColdCasePlugin.HasAtlas) return null;
            if (ColdCaseFrame.Now >= nextKeyCheck || ColdCaseFrame.Now < nextKeyCheck - 1f) {
                nextKeyCheck = ColdCaseFrame.Now + 1f;
                try { cachedKey = AtlasKey(); } catch { cachedKey = null; }
            }
            return cachedKey;
        }

        internal static void Tick(float dt) {
            bool on = WinterExtras.On(WinterExtras.Footprints, false) && ColdCaseFrame.InRound && !ColdCaseFrame.Meeting;
            string key = on ? MapKey() : null;
            bool manor = key == WinterManor.Key;
            if (on && !DiagForce && key != "glacier" && key != KrampusMarketWorld.Key && !manor) on = false;
            if (on && !DiagForce && !ColdCaseFrame.HostHasMod) on = false;
            if (!on) {
                if (prints.Count > 0 || walkers.Count > 0) Clear();
                return;
            }
            float now = ColdCaseFrame.Now, life = WinterExtras.Num(WinterExtras.FootprintTime, 5f);

            var all = ColdCaseFrame.Players;
            for (int n = 0; n < ColdCaseFrame.PlayerCount; n++) {
                byte id = all[n].Id;
                if (!all[n].Alive || all[n].InVent) { walkers.Remove(id); continue; }
                Vector2 feet = all[n].Pos;
                if (!walkers.TryGetValue(id, out var w)) {
                    if (!Carried(all[n].Pc)) walkers[id] = new Walker { Last = feet };
                    continue;
                }
                float dx = feet.x - w.Last.x, dy = feet.y - w.Last.y, dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist < Step) continue;
                if (Carried(all[n].Pc)) { walkers.Remove(id); continue; }
                w.Last = feet;
                if (dist > 2f) continue;                                    // teleport, vent exit, spawn: no track across the map
                if (manor && WinterManorWorld.IsIndoor(feet)) continue;     // no snow inside the house
                w.Left = !w.Left;
                dx /= dist; dy /= dist;
                float side = w.Left ? Side : -Side;
                Make(Fast.V2(feet.x - dy * side, feet.y + dx * side), Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - 90f, now);
            }

            for (int i = prints.Count - 1; i >= 0; i--) {
                var pr = prints[i];
                float k = (now - pr.Born) / life;
                bool alive = Fast.Alive(pr.Go);
                if (k >= 1f || !alive) {
                    if (alive) { pr.Go.SetActive(false); pool.Push(pr); }
                    prints.RemoveAt(i);
                    continue;
                }
                // one step of the 8 bit alpha at a time; outside the picture (only a security camera sees it) coarser ones
                float a = 0.6f * (1f - k * k);
                if (pr.Shown - a < (ColdCaseFrame.InView(pr.At.x, pr.At.y, 0.5f) ? 1f / 255f : 0.04f)) continue;
                pr.Shown = a;
                pr.Sr.color = Fast.Fade(Tone, a);
            }
        }

        private static bool Carried(PlayerControl p) => p.inMovingPlat || p.onLadder;

        private static void Make(Vector2 at, float angle, float now) {
            if (prints.Count >= MaxPrints) return;
            Print pr = null;
            while (pool.Count > 0 && (pr == null || !Fast.Alive(pr.Go))) pr = pool.Pop();
            if (pr == null || !Fast.Alive(pr.Go)) {
                var go = new GameObject("ColdCase_Footprint") { layer = 8 };
                pr = new Print { Go = go, Sr = go.AddComponent<SpriteRenderer>() };
                pr.Sr.sprite = Art();
            }
            pr.Born = now;
            pr.At = at;
            pr.Shown = 0.6f;
            pr.Go.transform.SetPositionAndRotation(new Vector3(at.x, at.y, at.y / 1000f + 0.001f), Quaternion.Euler(0f, 0f, angle));
            var c = Tone; c.a = 0.6f;
            pr.Sr.color = c;
            pr.Go.SetActive(true);
            prints.Add(pr);
            Made++;
        }

        internal static void Clear() {
            foreach (var pr in prints) if (pr.Go != null) UnityEngine.Object.Destroy(pr.Go);
            prints.Clear();
            while (pool.Count > 0) { var pr = pool.Pop(); if (pr.Go != null) UnityEngine.Object.Destroy(pr.Go); }
            walkers.Clear();
        }

        // one boot print, toe up: sole and heel
        private static Sprite Art() {
            if (printSprite != null) return printSprite;
            var c = new WinterCanvas(0.16f, 0.26f, 400f, 0.08f, 0.13f);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0f, 0.04f, 0.048f, 0.07f), Color.white, 0.012f);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0f, -0.075f, 0.036f, 0.034f), Color.white, 0.012f);
            return printSprite = c.ToSprite("cc_footprint");
        }
    }
}
