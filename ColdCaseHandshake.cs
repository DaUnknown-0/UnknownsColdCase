// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Based on The Other Roles (https://github.com/TheOtherRolesAU/TheOtherRoles), GPL-3.0.

/*
 * Who has Unknown's Cold Case (copy of Unknown's Halloween's handshake, 2026-11-06).
 *
 *  - Every client says hello to everyone: its Cold Case version (four parts) and whether its costume hats are
 *    registered (WinterCostumes.HatsRegistered). Sent once a local player exists, again whenever somebody joins.
 *  - EveryoneHasColdCase(): every other client in the lobby said hello with the same version.
 *  - Lobby: while a Cold Case feature with gameplay effect is on (GameplayFeatures, the maps add themselves there) and
 *    somebody is missing, the host sees a warning with the names and the game does not start. Costumes do not count:
 *    a guest without the mod just does not see them.
 *
 * RPC module byte 246 on UC's channel 230 (see ID-Registry.md): Sub 0 hello [major][minor][build][revision][packs],
 * Sub 1 reload the online costume list (only from the mod author, ColdCaseOwner). Subs from 10 belong to the winter
 * features (Subs table below): 10 snowball throw (WinterSnowballs), 20-23 Krampus event (WinterKrampus: appear, move,
 * gone, caught), 40-59 Christmas Cookies (WinterCookies.SubBase + the cookies' own sub numbers; 54 = St. Nicholas
 * boot open request, WinterBoots).
 */

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hazel;
using UnityEngine;
using TheOtherRoles;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class ColdCaseHandshake {
        private const string LogPrefix = "[ColdCase/Handshake]";
        internal const byte RpcId = 246;
        private const byte SubHello = 0;
        private const byte SubReloadCostumes = 1;

        private sealed class Peer { public Version Version; public bool Packs; }
        private static readonly Dictionary<int, Peer> peers = new();       // by ClientId
        private static bool sent;

        /// <summary>Features that need Cold Case on every client (a winter map is picked, ...). Any true blocks the start
        /// while somebody lacks the mod.</summary>
        internal static readonly List<Func<bool>> GameplayFeatures = new();

        /// <summary>Receivers of the winter features (WinterSnowballs, ...): sub byte -> handler(reader, sender). The sender is
        /// the owner of the object the message arrived on, never a field of the payload.</summary>
        internal static readonly Dictionary<byte, Action<MessageReader, PlayerControl>> Subs = new();

        // Always four parts like a received hello: Version.Parse("0.1.0") has Revision -1 and never equals 0.1.0.0.
        private static readonly Version Local = new(ColdCasePlugin.Version.Major, ColdCasePlugin.Version.Minor,
            Math.Max(0, ColdCasePlugin.Version.Build), Math.Max(0, ColdCasePlugin.Version.Revision));
        private static bool FreePlay() { try { return AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay; } catch { return false; } }

        private static bool booted;
        internal static void Boot() {
            if (booted) return;
            booted = true;
            try { UCRpc.Register(RpcId, Handle); } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} registration failed: {e}"); }
        }

        // ---------------------------------------------------------------- network
        private static void SendHello() {
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null || FreePlay()) return;
            var v = Local;
            bool packs = WinterCostumes.HatsRegistered;
            try {
                var w = UCRpc.Begin(RpcId);
                w.Write(SubHello);
                w.Write((byte)Math.Max(0, v.Major)); w.Write((byte)Math.Max(0, v.Minor));
                w.Write((byte)Math.Max(0, v.Build)); w.Write((byte)Math.Max(0, v.Revision));
                w.Write(packs);
                ac.FinishRpcImmediately(w);
                sent = true;
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} hello failed: {e.Message}"); }
        }

        // Sub 1: the mod author typed /loadwinter, everybody reloads the online costume list. The receiver checks the
        // sender (from the transport, not the payload) against the author's PUID itself.
        internal static bool SendReloadCostumes() {
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null || FreePlay()) return false;
            try {
                var w = UCRpc.Begin(RpcId);
                w.Write(SubReloadCostumes);
                ac.FinishRpcImmediately(w);
                return true;
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} reload request failed: {e.Message}"); return false; }
        }

        private static void Handle(MessageReader r) {
            try {
                byte sub = r.ReadByte();
                if (Subs.TryGetValue(sub, out var feature)) { feature(r, UCRpc.Sender); return; }
                if (sub == SubReloadCostumes) {
                    var from = UCRpc.Sender;
                    if (ColdCaseOwner.Is(from)) ColdCaseExtraCostumes.Refresh(true, "/loadwinter by " + (from.Data?.PlayerName ?? "?"));
                    else ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} costume reload request from {from?.Data?.PlayerName ?? "?"} ignored (not the mod author)");
                    return;
                }
                if (sub != SubHello) return;
                byte a = r.ReadByte(), b = r.ReadByte(), c = r.ReadByte(), d = r.ReadByte();
                bool packs = r.ReadBoolean();
                var sender = UCRpc.Sender;
                if (sender == null) return;
                var v = new Version(a, b, c, d);
                bool known = peers.TryGetValue(sender.OwnerId, out var old);
                peers[sender.OwnerId] = new Peer { Version = v, Packs = packs };
                if (!known || old.Version != v || old.Packs != packs)
                    ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {sender.Data?.PlayerName ?? "#" + sender.OwnerId}: Cold Case {v}{(packs ? "" : ", no costume hats")}");
            } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} hello read failed: {e}"); }
        }

        // ---------------------------------------------------------------- queries
        private static IEnumerable<InnerNet.ClientData> Others() {
            var ac = AmongUsClient.Instance;
            if (ac == null || ac.allClients == null) yield break;
            for (int i = 0; i < ac.allClients.Count; i++) {
                var c = ac.allClients[i];
                if (c == null || c.Character == null || c.Id == ac.ClientId || c.Character == PlayerControl.LocalPlayer) continue;
                yield return c;
            }
        }

        private static string Name(InnerNet.ClientData c) {
            try { return c.Character.Data?.PlayerName ?? c.PlayerName ?? $"#{c.Id}"; } catch { return $"#{c.Id}"; }
        }

        /// <summary>Every other player runs the same Cold Case version. True in freeplay and outside a game.</summary>
        internal static bool EveryoneHasColdCase() => Missing().Count == 0;

        /// <summary>UC's check plus this one.</summary>
        internal static bool Ready() {
            try { return TeslaVersionHandshake.EveryoneHasMod() && EveryoneHasColdCase(); } catch { return false; }
        }

        /// <summary>The host runs Cold Case (true for the host itself and in freeplay). Features with an effect on the
        /// round only run then: without the mod on the host their options are not the host's.</summary>
        internal static bool HostHasColdCase() {
            try {
                var ac = AmongUsClient.Instance;
                if (ac == null) return false;
                return ac.AmHost || FreePlay() || peers.ContainsKey(ac.HostId);
            } catch { return false; }
        }

        private static List<string> Missing() {
            var list = new List<string>();
            try {
                if (AmongUsClient.Instance == null || FreePlay()) return list;
                foreach (var c in Others()) {
                    if (!peers.TryGetValue(c.Id, out var p)) list.Add(Name(c));
                    else if (p.Version != Local) list.Add($"{Name(c)} (v{p.Version})");
                }
            } catch { }
            return list;
        }

        private static bool De() { try { return UCLocalization.ActiveCode == "german"; } catch { return false; } }

        internal static bool AnyFeatureOn() {
            foreach (var f in GameplayFeatures) {
                try { if (f()) return true; } catch { }
            }
            return false;
        }

        /// <summary>What keeps the game from starting, empty when nothing does.</summary>
        internal static List<string> Blockers() => AnyFeatureOn() ? Missing() : new List<string>();

        // ---------------------------------------------------------------- lifetime
        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
        static class JoinedPatch {
            static bool Prepare() { Boot(); return true; }
            public static void Postfix() { peers.Clear(); sent = false; }
        }

        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
        static class PlayerJoinedPatch {
            public static void Postfix() { try { SendHello(); } catch { } }      // the newcomer has to hear everybody again
        }

        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerLeft))]
        static class PlayerLeftPatch {
            public static void Postfix([HarmonyArgument(0)] InnerNet.ClientData data) {
                try { if (data != null) peers.Remove(data.Id); } catch { }
            }
        }

        // the lobby: first hello as soon as the local player exists, then the host's warning
        [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
        static class LobbyPatch {
            private static float nextCheck;
            private static List<string> blockers = new();
            private static bool lastPacks;

            [HarmonyPriority(Priority.Low - 2)]           // after UC's and Halloween's warnings in the same text
            public static void Postfix(GameStartManager __instance) {
                try {
                    if (PlayerControl.LocalPlayer != null && (!sent || lastPacks != WinterCostumes.HatsRegistered)) {
                        lastPacks = WinterCostumes.HatsRegistered;
                        SendHello();
                    }
                    var ac = AmongUsClient.Instance;
                    if (ac == null || !ac.AmHost || __instance.startState == GameStartManager.StartingStates.Countdown) return;
                    if (Time.unscaledTime >= nextCheck) { nextCheck = Time.unscaledTime + 0.5f; blockers = Blockers(); }
                    if (blockers.Count == 0) return;
                    var text = __instance.GameStartText;
                    if (text == null) return;
                    const string marker = "Unknown's Cold Case";
                    if (text.text != null && text.text.Contains(marker)) return;
                    string msg = De() ? $"<color=#8CD9FFFF>{marker} fehlt oder ist anders: {string.Join(", ", blockers)}</color>"
                                      : $"<color=#8CD9FFFF>{marker} missing or different: {string.Join(", ", blockers)}</color>";
                    text.text = string.IsNullOrEmpty(text.text) ? msg : text.text + "\n" + msg;
                    __instance.GameStartTextParent.SetActive(true);
                } catch { }
            }
        }

        // the host cannot start while a Cold Case feature is on and somebody lacks the plugin
        [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
        static class BeginGameGatePatch {
            public static bool Prefix() {
                try {
                    var ac = AmongUsClient.Instance;
                    if (ac == null || !ac.AmHost || FreePlay()) return true;
                    var b = Blockers();
                    if (b.Count == 0) return true;
                    string msg = De() ? $"Start gesperrt: Unknown's Cold Case fehlt bei {string.Join(", ", b)}. Winterkarte abwählen oder die Mod installieren lassen."
                                      : $"Start blocked: Unknown's Cold Case missing for {string.Join(", ", b)}. Pick another map or have them install the mod.";
                    try { HudManager.Instance?.Notifier?.AddDisconnectMessage(msg); } catch { }
                    ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} {msg}");
                    return false;
                } catch { return true; }
            }
        }
    }
}
