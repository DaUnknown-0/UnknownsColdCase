// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterDeathCause - what killed a player who "killed himself" with the Burnt Cookie.
 *
 * The Burnt Cookie kills through TOR's own murder path with victim = killer, so TOR, the kill feeds and the round
 * export see a self kill. Two fixes (same idea as in the other mods of the collective, none of them knows this one):
 *   - AppDomain "Unknowns.DeathCause" (Func<byte, string>): the cause for a dead player id, null for a normal death.
 *     Another mod may own that entry already, so this one wraps what it finds and asks it second. Checked again
 *     every few seconds, because a mod that loads later overwrites the entry.
 *   - TOR's Medium: the soul tells what took it instead of "my killer is the <own role>".
 */

using System;
using HarmonyLib;
using TheOtherRoles;

namespace UnknownsColdCase {
    internal static class WinterDeathCause {
        private const string AppKey = "Unknowns.DeathCause";
        internal const string Burnt = "Burnt Cookie";

        private static Func<byte, string> mine, before;

        /// <summary>Makes sure the shared entry asks this mod first. Cheap, called from the cookie tick.</summary>
        internal static void Ensure() {
            try {
                var now = AppDomain.CurrentDomain.GetData(AppKey) as Func<byte, string>;
                if (mine != null && ReferenceEquals(now, mine)) return;
                before = now;
                mine = Chain;
                AppDomain.CurrentDomain.SetData(AppKey, mine);
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase] death cause not registered: {e.Message}"); }
        }

        private static string Chain(byte pid) {
            string own = Of(pid);
            if (own != null) return own;
            try { return before != null && !ReferenceEquals(before, mine) ? before(pid) : null; } catch { return null; }
        }

        internal static string Of(byte pid) {
            try { if (WinterCookies.poisoned.Contains(pid)) return Burnt; } catch { }
            return null;
        }

        private static readonly Random rnd = new();

        private static readonly (string en, string de)[] Lines = {
            ("Black as coal and still warm. I thought: how bad can a cookie be?",
             "Schwarz wie Kohle und noch warm. Ich dachte: Wie schlimm kann ein Plätzchen schon sein?"),
            ("Burnt Cookie. Tastes like charcoal, regret and a little bit of afterlife.",
             "Burnt Cookie. Schmeckt nach Holzkohle, Reue und ein bisschen Jenseits."),
            ("Somebody forgot the oven. I forgot to look before biting.",
             "Jemand hat den Ofen vergessen. Ich habe vergessen hinzusehen, bevor ich abbeiße."),
            ("No impostor needed. I managed this all by myself, with one single bite.",
             "Dafür brauchte es keinen Impostor. Das habe ich ganz allein geschafft, mit einem einzigen Bissen."),
        };

        // The soul's answer. TOR only takes its special lines for real self kills; the random rest reads the
        // "killer", who is the victim here. Keeps TOR's appendix ("When you asked, ...").
        [HarmonyPatch(typeof(Medium), nameof(Medium.getInfo))]
        static class MediumInfoPatch {
            public static void Postfix(PlayerControl target, PlayerControl killer, ref string __result) {
                try {
                    if (target == null || killer == null || target.PlayerId != killer.PlayerId || __result == null) return;
                    if (Of(target.PlayerId) == null) return;
                    var pick = Lines[rnd.Next(Lines.Length)];
                    string line = WinterCookies.De() ? pick.de : pick.en;
                    string header = (target.Data?.PlayerName ?? "?") + "'s Soul:\n";
                    int extra = __result.IndexOf("\nWhen you asked", StringComparison.Ordinal);
                    __result = header + line + (extra >= 0 ? __result.Substring(extra) : "");
                } catch { }
            }
        }
    }
}
