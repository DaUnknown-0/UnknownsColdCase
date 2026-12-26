// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummonSetup - was der Winter-Beschwoerungskreis (WinterSummon*.cs) ausserhalb der Karte braucht. Diese Datei kennt
// keine Atlas-Typen: sie laeuft auch ohne Unknown's Atlas (dann bleibt alles still).
//   - Host-Einstellung 2220 "Winter Summoning Circle" (General, Kopf "Cold Case: Hollowmere Winter", Standard an).
//   - Netz: Cold Cases Modul 246, Sub 24-32 (Tabelle in WinterSummon.cs). Ohne Atlas werden die Nachrichten verworfen.
//   - Patches: Frau Perchtas Gruppenschild am Mordversuch (checkMuderAttempt plus KillButton.DoClick als Netz, weil
//     Tiering den managed Detour verlieren kann), und die Selbst-Tode der Wesen (keine Mord-Szene, kein Erstkill-Schild,
//     kein Bait-Bericht, eigene Todeszeile statt "killed by <sich selbst>").

using System;
using System.Linq;
using HarmonyLib;
using Hazel;
using TheOtherRoles;
using UnityEngine;

namespace UnknownsColdCase;

internal static class WinterSummonSetup
{
    public static CustomOption Circle;
    private static bool _created;

    internal static void CreateOptions()
    {
        if (_created) return;
        _created = true;
        try
        {
            Circle = CustomOption.Create(2220, CustomOption.CustomOptionType.General, "Winter Summoning Circle", true, null, true, null, "Cold Case: Hollowmere Winter");
            for (byte sub = WinterSummon.SubFirst; sub <= WinterSummon.SubLast; sub++)
            {
                byte s = sub;
                ColdCaseHandshake.Subs[s] = (r, sender) => Route(s, r, sender);
            }
        }
        catch (Exception e) { ColdCasePlugin.Logger?.LogError($"[ColdCase/Summon] options failed: {e}"); }
    }

    internal static bool On()
    {
        try { return Circle == null || Circle.getBool(); } catch { return true; }
    }

    private static void Route(byte sub, MessageReader r, PlayerControl sender)
    {
        if (!ColdCasePlugin.HasAtlas) return;
        try { WinterSummon.OnRpc(sub, r, sender); }
        catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase/Summon] message {sub} failed: {e.Message}"); }
    }

    // ------------------------------------------------------------------ Frau Perchta: ein Schild fuer die Gruppe

    /// <summary>Der Mordversuch auf einen Nicht-Impostor scheitert, solange Perchtas Schild steht (laeuft beim Moerder).</summary>
    [HarmonyPatch(typeof(Helpers), nameof(Helpers.checkMuderAttempt))]
    private static class ShieldCheckPatch
    {
        internal static int Calls;

        public static void Postfix([HarmonyArgument(0)] PlayerControl killer, [HarmonyArgument(1)] PlayerControl target, ref MurderAttemptResult __result)
        {
            Calls++;
            try
            {
                if (!WinterSummon.GroupShield || __result != MurderAttemptResult.PerformKill) return;
                if (killer == null || target == null || killer.PlayerId == target.PlayerId) return;   // Bomber-Probe, Selbstmord
                if (!WinterSummon.Shielded(target)) return;
                WinterSummon.UseShield(target);
                __result = MurderAttemptResult.BlankKill;
            }
            catch { }
        }
    }

    internal static int ShieldCalls => ShieldCheckPatch.Calls;

    /// <summary>Den Schild-Postfix pruefen, sobald der Schild steht: Tiering kann den Detour auf checkMuderAttempt still
    /// verlieren. Neu gesetzt wird nur, wenn die Probe den Ausfall zeigt (TorKillCheckGuard); die Methode ist kalt, das haelt
    /// bis zum naechsten Mordversuch.</summary>
    internal static void HealShieldPatch() => TorKillCheckGuard.Ensure("Perchta's shield", false);

    // Netz auf der Il2Cpp-Methode (Tiering kann den Postfix oben abhaengen): der Impostor-Kill-Knopf.
    [HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
    private static class ShieldButtonPatch
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(KillButton __instance)
        {
            try
            {
                if (!WinterSummon.GroupShield || __instance == null) return;
                // Dieselben Bedingungen wie TORs eigener Prefix: sonst ginge der Schild bei einem Klick verloren, den TOR ohnehin verwirft.
                if (!KillGate.ClickCounts(__instance)) return;
                var lp = PlayerControl.LocalPlayer;
                var target = __instance.currentTarget;
                if (target.PlayerId == lp.PlayerId || !WinterSummon.Shielded(target)) return;
                // Lebt der Postfix oben, entscheidet zuerst TOR (Medic, Erstkill-Schild, Blank) und dann er; hier nur der Notweg (D03, 26.12.)
                TorKillCheckGuard.Ensure("Perchta's shield (kill button)", false);
                if (TorKillCheckGuard.Alive() != false || KillGate.TorStopsKill(lp, target)) return;
                WinterSummon.UseShield(target);
                __instance.currentTarget = null;
                lp.SetKillTimer(GameOptionsManager.Instance.currentNormalGameOptions.KillCooldown);
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Tode durch die Wesen (Opfer = Taeter)

    [HarmonyPatch(typeof(KillOverlay), nameof(KillOverlay.ShowKillAnimation), typeof(NetworkedPlayerInfo), typeof(NetworkedPlayerInfo))]
    private static class OverlayPatch
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix([HarmonyArgument(0)] NetworkedPlayerInfo killer, [HarmonyArgument(1)] NetworkedPlayerInfo victim)
        {
            try
            {
                if (killer != null && victim != null && killer.PlayerId == victim.PlayerId && WinterSummon.VictimBy.ContainsKey(victim.PlayerId)) return false;
            }
            catch { }
            return true;
        }
    }

    private static System.Reflection.FieldInfo _firstKillField;
    private static string _firstKillBefore;

    [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
    private static class MurderPatch
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix([HarmonyArgument(0)] PlayerControl target)
        {
            try
            {
                if (target == null || !WinterSummon.VictimBy.ContainsKey(target.PlayerId)) return;
                _firstKillField ??= AccessTools.Field(AccessTools.TypeByName("TheOtherRoles.TORMapOptions"), "firstKillName");
                _firstKillBefore = _firstKillField?.GetValue(null) as string;
            }
            catch { }
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
        {
            try
            {
                if (target == null || __instance == null || __instance.PlayerId != target.PlayerId || !WinterSummon.VictimBy.ContainsKey(target.PlayerId)) return;
                // der Erstkill-Schild der naechsten Partie gehoert einem Opfer der Impostor, nicht einem Opfer der Wesen
                if (string.IsNullOrEmpty(_firstKillBefore) && _firstKillField != null) _firstKillField.SetValue(null, "");
                // ein Bait wuerde sich selbst aus dem Grab "melden"
                foreach (var k in Bait.active.Keys.ToList()) if (k.player != null && k.player.PlayerId == target.PlayerId) Bait.active.Remove(k);
            }
            catch { }
        }
    }

    // Rollenzeile der Geister und des Endbildschirms: "killed by <sich selbst>" wird das Wesen.
    [HarmonyPatch(typeof(RoleInfo), nameof(RoleInfo.GetRolesString))]
    private static class RoleStringPatch
    {
        public static void Postfix(PlayerControl p, ref string __result)
        {
            try
            {
                if (WinterSummon.VictimBy.Count == 0 || p == null || __result == null || p.Data == null || !p.Data.IsDead) return;
                if (!WinterSummon.VictimBy.TryGetValue(p.PlayerId, out var being)) return;
                int i = __result.IndexOf(" - killed by ", StringComparison.Ordinal);
                if (i >= 0) __result = __result.Substring(0, i) + " - <color=#9FD8FF>" + WinterSummon.DeathLine(being) + "</color>";
            }
            catch { }
        }
    }

    // Partie zu Ende oder neue Lobby: Opferliste leeren (die Rollenzeilen oben brauchen sie bis zum Endbildschirm).
    [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
    private static class JoinedPatch
    {
        public static void Postfix() { try { WinterSummon.VictimBy.Clear(); WinterSummon.GroupShield = false; } catch { } }
    }
}
