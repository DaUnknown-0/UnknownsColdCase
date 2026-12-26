// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Copy of a file shared by several mods: change the original (Shared/KillGate.cs), not this one.

/*
 * KillGate - what The Other Roles decides around a kill, for add-ons with a shield of their own.
 *
 *   KillGate.ClickCounts(button)            this click on the kill button reaches TOR's kill check (same conditions as TOR's
 *                                           own prefix: not dead, may move, no handcuffs)
 *   KillGate.TorStopsKill(killer, target)   TOR stops this kill itself (first kill shield, blank, Medic, Mini, Time Master,
 *                                           hunted): the add-on's shield must stay whole, TOR has its own message for it
 *   KillGate.MayKill(player)                for received messages: false only when it is certain that this role never kills
 *                                           (a plain crew role of TOR). Unknown roles of other mods count as killers.
 *   KillGate.Near(player, at, reach)        for received messages: the sender stands there, with slack for the network
 */

using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using TheOtherRoles;
using TheOtherRoles.Patches;
using Roles = TheOtherRoles.TheOtherRoles;

namespace UnknownsColdCase
{
    internal static class KillGate
    {
        /// <summary>A sender runs on while his message travels and is drawn a little behind on the other screens.</summary>
        public const float NetSlack = 2.5f;

        private static System.Reflection.FieldInfo firstKillOn, firstKillPlayer;
        private static bool fieldsLooked;

        public static bool ClickCounts(KillButton button)
        {
            try
            {
                var lp = PlayerControl.LocalPlayer;
                if (button == null || lp == null || lp.Data == null || lp.Data.IsDead || !lp.CanMove) return false;
                if (!button.isActiveAndEnabled || button.isCoolingDown || button.currentTarget == null) return false;
                return !Roles.Deputy.handcuffedPlayers.Contains(lp.PlayerId);
            }
            catch { return false; }
        }

        public static bool TorStopsKill(PlayerControl killer, PlayerControl target)
        {
            if (killer == null || target == null) return true;
            try
            {
                if (!fieldsLooked)
                {
                    fieldsLooked = true;
                    var options = typeof(RPCProcedure).Assembly.GetType("TheOtherRoles.TORMapOptions");      // internal in TOR
                    firstKillOn = options == null ? null : AccessTools.Field(options, "shieldFirstKill");
                    firstKillPlayer = options == null ? null : AccessTools.Field(options, "firstKillPlayer");
                }
                if (firstKillOn?.GetValue(null) is true && firstKillPlayer?.GetValue(null) is PlayerControl first
                    && first != null && first.PlayerId == target.PlayerId) return true;
                byte killerId = killer.PlayerId;
                if (Pursuer.blankedList.Any(x => x != null && x.PlayerId == killerId)) return true;
                if (Same(Medic.shielded, target)) return true;
                if (Same(Mini.mini, target) && !Mini.isGrownUp()) return true;
                if (TimeMaster.shieldActive && Same(TimeMaster.timeMaster, target)) return true;
                if (global::TheOtherRoles.CustomGameModes.Hunted.timeshieldActive.Contains(target.PlayerId)) return true;
                return TransportationToolPatches.isUsingTransportation(target);
            }
            catch { return false; }
        }

        private static bool Same(PlayerControl a, PlayerControl b) => a != null && a.PlayerId == b.PlayerId;

        public static bool MayKill(PlayerControl p)
        {
            if (p == null || p.Data == null) return false;
            try
            {
                if (p.Data.Role != null && p.Data.Role.IsImpostor) return true;
                foreach (var role in RoleInfo.getRoleInfoForPlayer(p, false))
                {
                    if (role == null) continue;
                    if (role.isNeutral || role.roleId == RoleId.Sheriff) return true;
                    if (role.roleId == RoleId.Crewmate && !ReferenceEquals(role, RoleInfo.crewmate)) return true;   // role of an add-on
                }
                return false;
            }
            catch { return true; }
        }

        public static bool Near(PlayerControl p, Vector2 at, float reach) =>
            p != null && Vector2.Distance(p.GetTruePosition(), at) <= reach + NetSlack;
    }
}
