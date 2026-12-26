// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterTitles - three winter titles in the evening statistics of TOR - Forgotten Fixes (D32, 2026-12-26), through its
 * open contract, like the Halloween titles of Unknown's Halloween (HwTitles.cs):
 *   AppDomain "UTS.SessionStats.AddTitle"  Action<string id, int order, Func<string> name, Func<int, string> value>
 *   AppDomain "UTS.SessionStats.Count"     Action<string id, byte playerId, int amount>
 *
 *   Cookie Monster      most Christmas Cookies eaten
 *   Snowball Champion   most snowball hits (the lobby fight counts for the round after it)
 *   Naughty List        most often in the sack of the Krampus
 *
 * Every client counts what it sees and the numbers of the host are shown. No message, no option: without the winter
 * extras nothing is counted, and a title nobody earned is not shown. Without Forgotten Fixes nothing happens.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterTitles {
        internal const string CookieId = "cc.cookies", SnowballId = "cc.snowballs", KrampusId = "cc.krampus";
        private const string AddTitleKey = "UTS.SessionStats.AddTitle", CountKey = "UTS.SessionStats.Count";
        private const float SettleTime = 5f;                      // Forgotten Fixes clears its counters when the map starts

        private static bool registered;
        private static Action<string, byte, int> count;
        private static float roundFor;
        // hits of the lobby fight: Forgotten Fixes only counts inside a round
        private static readonly List<(PlayerControl Pc, int Hits)> lobbyHits = new();
        internal static int Counted;                              // diagnostics: handed over in this session
        internal static bool Ready => registered && count != null;

        private static bool De() { try { return UCLocalization.ActiveCode == "german"; } catch { return false; } }

        internal static void TryRegister() {
            if (registered) return;
            try {
                if (AppDomain.CurrentDomain.GetData(AddTitleKey) is not Action<string, int, Func<string>, Func<int, string>> add) return;
                registered = true;
                count = AppDomain.CurrentDomain.GetData(CountKey) as Action<string, byte, int>;
                // behind the titles of Forgotten Fixes (0 to 51) and of Unknown's Halloween (100 to 104)
                add(CookieId, 110, () => De() ? "Krümelmonster" : "Cookie Monster",
                    n => De() ? $"{n} Plätzchen gegessen" : $"{n} {(n == 1 ? "cookie" : "cookies")} eaten");
                add(SnowballId, 111, () => De() ? "Schneeball-Champion" : "Snowball Champion",
                    n => De() ? $"{n} Schneebälle getroffen" : $"{n} snowball {(n == 1 ? "hit" : "hits")}");
                add(KrampusId, 112, () => "Naughty List",
                    n => De() ? $"{n}x beim Krampus im Sack" : $"sacked by the Krampus {n}x");
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase/Titles] three titles added to the evening statistics (counting {(count != null ? "ready" : "MISSING")}).");
            } catch (Exception e) {
                registered = true;
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase/Titles] registration failed: {e.Message}");
            }
        }

        private static void Count(string id, byte pid, int n = 1) {
            if (count == null) return;
            try { count(id, pid, n); Counted += n; }
            catch (Exception e) { WinterExtras.LogOnce("titles", e); }
        }

        internal static void CookieEaten(byte pid) => Count(CookieId, pid);
        internal static void Sacked(byte pid) => Count(KrampusId, pid);

        internal static void SnowballHit(byte thrower, bool lobby) {
            if (!lobby) { Count(SnowballId, thrower); return; }
            if (count == null) return;
            for (int i = 0; i < lobbyHits.Count; i++)
                if (Fast.Alive(lobbyHits[i].Pc) && lobbyHits[i].Pc.PlayerId == thrower) { lobbyHits[i] = (lobbyHits[i].Pc, lobbyHits[i].Hits + 1); return; }
            foreach (var p in PlayerControl.AllPlayerControls.ToArray())
                if (Fast.Alive(p) && p.PlayerId == thrower) { lobbyHits.Add((p, 1)); return; }
        }

        internal static void Tick(float dt) {
            if (lobbyHits.Count == 0) return;
            if (!ColdCaseFrame.InRound) { roundFor = 0f; return; }
            roundFor += dt;
            if (roundFor < SettleTime) return;
            foreach (var h in lobbyHits) if (Fast.Alive(h.Pc)) Count(SnowballId, h.Pc.PlayerId, h.Hits);
            lobbyHits.Clear();
        }

        [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
        static class MenuPatch { static void Postfix() => TryRegister(); }

        // another lobby: nobody there threw the old snowballs
        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
        static class JoinPatch { static void Postfix() { lobbyHits.Clear(); TryRegister(); } }
    }
}
