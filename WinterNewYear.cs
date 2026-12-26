// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterNewYear - fireworks for New Year's Eve (D34, 2026-12-26). Looks only: no message, no light, no effect on a round.
 *
 * Host option 2246 "New Year Fireworks" (on by default). From December 31 until the end of January 1, by the clock of this
 * computer, a rocket goes up now and then: in the lobby, and under the open sky of the four winter maps (never over a
 * house). The evening gets livelier, at midnight there are a countdown, a greeting and a minute of big fireworks.
 *
 * The rockets themselves are drawn by Unknown's Atlas (AtlasFireworkShow, from the version of December 2026). With an older
 * Atlas or without it only the countdown is left.
 *
 * In the lobby everybody sees the same rockets: place, colour and moment come from the time slot (UTC seconds), not from a
 * message. On a map every screen has its own ones around the camera, so they never show where another player stands.
 *
 * "Reduce Flashes and Shaking": fewer and smaller rockets at midnight, the numbers do not bounce.
 * Test switch: the environment variable UC_COLDCASE_NEWYEAR=<seconds> starts the clock that many seconds before midnight.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using TheOtherRoles;
using TMPro;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterNewYear {
        public static CustomOption Fireworks;

        private const double Day = 86400.0, Greeting = 12.0;

        // roofed parts of the maps (world units): no rocket bursts above them. Glacier Lodge and Krampus Market from the
        // rooms of their map.json, the other two maps know their own.
        private static readonly WinterBox[] GlacierRoofs = {
            new(4.7f, 7.7f, 21.3f, 14.3f), new(-14.3f, -0.8f, -7.7f, 4.8f), new(-7.3f, -4.8f, 5.3f, 4.8f), new(5.7f, -5.3f, 13.3f, 4.8f),
            new(14.2f, -4.8f, 21.3f, 4.8f), new(-21.3f, -14.3f, -11.7f, -6.2f), new(-11.3f, -9.7f, -4.7f, -6.2f), new(-11.3f, -14.9f, -4.7f, -11.6f),
        };
        private static readonly WinterBox[] MarketRoofs = {
            new(-21.7f, 7.1f, -11.7f, 14.7f), new(-8.3f, 10.1f, 6.3f, 14.7f), new(7.2f, 8.5f, 13.3f, 14.7f), new(13.9f, 7.1f, 21.7f, 14.7f),
            new(10.7f, -3.8f, 21.7f, 4.8f), new(10.3f, -8.8f, 21.7f, -4.2f), new(8.7f, -14.7f, 21.7f, -8.9f), new(-5.3f, -14.8f, 5.3f, -10.2f),
            new(-14.9f, -14.8f, -7.3f, -9.2f), new(-21.7f, -1.9f, -11.7f, 6.7f),
        };

        private static readonly Color[] Colors = {
            Fast.Rgba(1f, 0.35f, 0.4f), Fast.Rgba(0.45f, 0.8f, 1f), Fast.Rgba(1f, 0.85f, 0.35f),
            Fast.Rgba(0.6f, 1f, 0.5f), Fast.Rgba(0.9f, 0.5f, 1f), Fast.Rgba(1f, 0.6f, 0.25f),
        };

        private struct Shot { public long At; public float X, Y, Size, Vol, Rise; public Color Tint; }
        private static readonly List<Shot> waiting = new();       // the rest of a volley

        private static long nextLook;                             // Environment.TickCount64: far away outside the two days
        private static long lastSlot = -1;
        private static double secs = double.MinValue;             // seconds since midnight of New Year (negative before it)
        private static int year;
        private static bool noShow, announced;
        private static TextMeshPro text;
        private static int shown;                                 // number on the screen, 0 = the greeting, -1 = nothing
        private static readonly System.Random own = new();

        // test
        private static TimeSpan shift = ReadShift();
        internal static bool DiagLobby;                           // the freeplay counts as a lobby around DiagAt
        internal static Vector2 DiagAt;
        internal static int Launched, Refused;
        internal static double Seconds => secs;
        internal static string Shown => shown == -1 || !Fast.Alive(text) ? "" : text.text;
        internal static void DiagClock(double secondsToMidnight) { shift = ShiftTo(secondsToMidnight); nextLook = 0; lastSlot = -1; }
        internal static void DiagClockOff() { shift = TimeSpan.Zero; nextLook = 0; }

        internal static void CreateOptions() {
            Fireworks = CustomOption.Create(2246, CustomOption.CustomOptionType.General, "New Year Fireworks", true);
        }

        private static TimeSpan ShiftTo(double secondsToMidnight) {
            var now = DateTime.Now;
            return new DateTime(now.Year + 1, 1, 1).AddSeconds(-secondsToMidnight) - now;
        }

        private static TimeSpan ReadShift() {
            try {
                var s = Environment.GetEnvironmentVariable("UC_COLDCASE_NEWYEAR");
                if (!string.IsNullOrEmpty(s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d >= -Day && d <= Day) return ShiftTo(d);
            } catch { }
            return TimeSpan.Zero;
        }

        private static bool De() { try { return UCLocalization.ActiveCode == "german"; } catch { return false; } }
        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] new year: " + s);

        // ---------------------------------------------------------------- tick
        internal static void Tick(float dt) {
            long tick = Environment.TickCount64;
            if (tick < nextLook) return;
            var now = DateTime.Now + shift;
            year = now.Month >= 7 ? now.Year + 1 : now.Year;
            secs = (now - new DateTime(year, 1, 1)).TotalSeconds;
            if (secs < -Day || secs >= Day) {
                nextLook = tick + 20000;                          // any other day of the year: one look every 20 seconds
                if (waiting.Count > 0) waiting.Clear();
                HideText();
                return;
            }
            bool words = secs >= -10.5 && secs < Greeting + 0.5;  // countdown and greeting move, the rest has time
            if (!words) nextLook = tick + 100;

            bool lobby = DiagLobby ? ColdCaseFrame.Me is not null : ColdCaseFrame.InLobby;
            string map = lobby ? null : ColdCaseFrame.InRound ? WinterMap() : null;
            if ((!lobby && map == null) || !WinterExtras.On(Fireworks, true) || !ColdCaseFrame.HostHasMod) {
                if (waiting.Count > 0) waiting.Clear();
                HideText();
                return;
            }
            if (!announced) { announced = true; Log(FormattableString.Invariant($"{secs:F0} s from midnight, {(lobby ? "lobby" : map)}")); }
            if (words) Words(lobby); else HideText();
            if (ColdCaseFrame.Meeting) { waiting.Clear(); return; }

            for (int i = waiting.Count - 1; i >= 0; i--) {
                var s = waiting[i];
                if (tick < s.At) continue;
                waiting.RemoveAt(i);
                Fire(s);
            }
            double gap = Gap(lobby);
            if (gap <= 0.0) return;
            long slot = (long)((DateTime.UtcNow + shift - DateTime.UnixEpoch).TotalSeconds / gap);
            if (slot == lastSlot) return;
            bool first = lastSlot < 0;
            lastSlot = slot;
            if (!first) Volley(lobby, map, slot, tick);
        }

        private static string WinterMap() {
            var k = CookieCabinets.MapKey();
            return k == GlacierRoof || k == MarketRoof || k == PolarRoof || k == ManorRoof ? k : null;
        }
        private const string GlacierRoof = "glacier", MarketRoof = "krampusmarket", PolarRoof = "polarwinter", ManorRoof = "wintermanor";

        /// <summary>Seconds between two volleys, 0 = silence before midnight.</summary>
        private static double Gap(bool lobby) {
            bool calm = CalmEffects.On;
            if (secs >= -11.0 && secs < 0.0) return 0.0;
            if (secs >= 0.0 && secs < 75.0) return calm ? 1.6 : lobby ? 0.45 : 0.9;
            double g = secs < -6 * 3600 ? 40.0 : secs < -600.0 ? 14.0 : secs < 0.0 ? 7.0
                     : secs < 600.0 ? 3.0 : secs < 3600.0 ? 8.0 : secs < 6 * 3600 ? 20.0 : 40.0;
            return lobby ? g : g * 1.7;                           // a round has something else to look at
        }

        private static void Volley(bool lobby, string map, long slot, long tick) {
            bool big = secs >= 0.0 && secs < 75.0, calm = CalmEffects.On;
            // the lobby: the same numbers on every screen
            var rng = lobby ? new System.Random(unchecked((int)(slot * 7919L) ^ year)) : own;
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int n = big || rng.Next(10) < 6 ? 1 : 2 + rng.Next(2);
            for (int i = 0; i < n; i++) {
                float x, y, size, rise;
                if (lobby) {
                    x = F(-4.4f, 4.4f); y = F(2.5f, 4.5f); rise = F(2.6f, 4.2f);
                    size = big && !calm ? F(1.4f, 2.6f) : F(0.9f, 1.5f);
                    if (DiagLobby) { x += DiagAt.x; y += DiagAt.y - 1f; }
                } else {
                    size = big && !calm ? F(1.4f, 2.2f) : F(0.9f, 1.4f);
                    rise = F(1.8f, 3f);
                    if (!Sky(map, size, F, out x, out y)) return;
                }
                float vol = lobby ? (big ? 0.09f : 0.12f) : 0.06f;
                waiting.Add(new Shot { At = tick + i * 420L, X = x, Y = y, Size = size, Rise = rise, Vol = vol, Tint = Colors[rng.Next(Colors.Length)] });
            }
        }

        /// <summary>A place under the open sky in the picture, clear of the own crewmate. None while standing under a roof
        /// (the train is the exception: the winter night lies on both sides of it).</summary>
        private static bool Sky(string map, float size, Func<float, float, float> rnd, out float x, out float y) {
            x = y = 0f;
            var cam = ColdCaseFrame.Cam;
            if (cam is null || ColdCaseFrame.Me is null) return false;
            var me = ColdCaseFrame.MePos;
            if (map != PolarRoof && Roof(map, me.x, me.y)) return false;
            var c = cam.transform.position;
            float h = Mathf.Min(cam.orthographicSize, 6f), w = h * cam.aspect;
            for (int i = 0; i < 12; i++) {
                x = c.x + rnd(-w * 0.92f, w * 0.92f);
                y = c.y + rnd(-h * 0.3f, h * 0.92f);
                float dx = x - me.x, dy = y - me.y, away = size + 0.7f;
                if (dx * dx + dy * dy < away * away || Roof(map, x, y)) continue;
                return true;
            }
            return false;
        }

        private static bool Roof(string map, float x, float y) {
            switch (map) {
                case GlacierRoof: return WinterBox.Any(GlacierRoofs, x, y);
                case MarketRoof: return WinterBox.Any(MarketRoofs, x, y);
                case PolarRoof: return PolarWinterWorldRoof(x, y);
                default: return ManorWorldRoof(x, y);
            }
        }

        // The world classes carry Atlas types: only touched while one of their maps stands.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PolarWinterWorldRoof(float x, float y) => PolarWinterWorld.IsIndoor(Fast.V2(x, y));
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ManorWorldRoof(float x, float y) => WinterManorWorld.IsIndoor(Fast.V2(x, y));

        // ---------------------------------------------------------------- rockets (Unknown's Atlas)
        private static void Fire(Shot s) {
            if (noShow || !ColdCasePlugin.HasAtlas) return;
            try { if (Rocket(s)) Launched++; else Refused++; }
            catch (Exception e) {
                noShow = true;                                    // an Atlas from before the firework show: stop asking
                Log($"no fireworks ({e.GetType().Name}: this Unknown's Atlas has none yet)");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Rocket(Shot s) =>
            UnknownsAtlas.AtlasFireworkShow.Rocket(Fast.V2(s.X, s.Y), s.Size, s.Tint, s.Vol, s.Rise, true);

        // ---------------------------------------------------------------- countdown and greeting
        private static void Words(bool lobby) {
            int want = secs < 0.0 ? (int)Math.Ceiling(-secs) : secs < Greeting ? 0 : -1;
            var cam = ColdCaseFrame.UiCam;
            if (want > 10 || want < 0 || cam is null || ColdCaseFrame.Meeting) { HideText(); return; }
            if (!Fast.Alive(text)) {
                shown = -1;
                text = CookieFx.NewText("ColdCaseNewYear");
                if (text == null) return;
                text.alignment = TextAlignmentOptions.Center;
                text.rectTransform.pivot = Fast.V2(0.5f, 0.5f);
                text.rectTransform.sizeDelta = Fast.V2(12f, 3f);
                text.sortingOrder = 300;
            }
            if (want != shown) {
                if (shown == -1) text.gameObject.SetActive(true);
                shown = want;
                text.text = want > 0 ? $"<color=#FFE08A>{want}</color>"
                    : De() ? $"<color=#FFE08A>Frohes neues Jahr {year}!</color>" : $"<color=#FFE08A>Happy New Year {year}!</color>";
                if (want == 0) Log($"happy new year {year}");
            }
            float age = want > 0 ? (float)(1.0 - (-secs - (want - 1))) : (float)secs;       // seconds this text has been up
            float pop = CalmEffects.On ? 1f : 1f + 0.45f * Mathf.Exp(-6f * age);
            bool task = false;                                    // an open task: small at the top edge, not across it
            try { task = Fast.Alive(Minigame.Instance); } catch { }
            float size = (task ? 0.5f : (want > 0 ? 1.9f : 0.9f) * (lobby ? 1f : 0.75f)) * pop;
            // in a round below the own crewmate: the task list and the buttons take the upper half
            var at = cam.ViewportToWorldPoint(Fast.V3(0.5f, task ? 0.955f : lobby ? 0.74f : 0.24f, 10f));
            var tr = text.transform;
            tr.position = Fast.V3(at.x, at.y, -60f);
            tr.localScale = Fast.V3(size, size, 1f);
            text.alpha = want > 0 ? Mathf.Clamp01(1.6f - age) : Mathf.Clamp01(((float)Greeting - age) / 1.5f);
        }

        private static void HideText() {
            if (shown == -1) return;
            shown = -1;
            if (Fast.Alive(text)) text.gameObject.SetActive(false);
        }
    }
}
