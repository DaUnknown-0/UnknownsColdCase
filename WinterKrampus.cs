// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterKrampus - the Krampus as an event of a round (user picked the idea on 2026-12-04, with the note that the
 * caught player "cannot be voted either").
 *
 * Host option 2236 (off by default, a gameplay feature: everybody needs the mod). At most once per game. At the
 * start of every round the host rolls (50 % in the first round, 70 % later); if it hits, the Krampus appears some
 * time into the round (option 2237 plus up to 30 s) at a vent away from the players, stands for a moment, then
 * walks straight through the walls towards the nearest living player, slower than a crewmate. Whoever he reaches
 * goes into the sack: stuck for a moment, and in the NEXT meeting muted, without a vote and not votable. Then he
 * is gone. He also leaves when his time is up (option 2238) or a meeting begins.
 *
 * Everything is decided by the host (module 246):
 *     Sub 20 appear  [x][y]
 *     Sub 21 move    [x][y]        about five times a second while he hunts
 *     Sub 22 gone    [reason]      0 time is up, 1 a meeting
 *     Sub 23 caught  [player id][x][y]
 * Clients only show what the host says and drop these messages from anybody else. A client that hears nothing for
 * a few seconds lets him fade (host gone).
 *
 * The meeting rules follow UC's Silencer: the sacked player's vote area gets VotedFor = 252 (counts as "has voted",
 * is not tallied; not 254, TOR may turn that into a self vote), PlayerVoteArea.Select is refused for him and for
 * everybody on him, the host's MeetingHud.CastVote refuses votes from him and on him, and his chat is swallowed.
 *
 * The cookies' Naughty List (Cookies/WinterCookiesWinter.cs) calls him as well: HostHunt, only for the eater, 20 s,
 * independent of the option and of "once per game".
 *
 * The figure reuses the frames of the Krampus costume (Resources/hats/hw_krampus_*), without the accent layer.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterKrampus {
        internal const byte SubAppear = 20, SubMove = 21, SubGone = 22, SubCaught = 23;
        private const float Wait = 2.5f, CatchRadius = 0.55f, SpeedFactor = 0.75f, Tall = 1.75f, SackTime = 2.6f, FadeTime = 0.5f;
        private const byte NoVote = 252;                    // PlayerVoteArea.DeadVote
        private const string MarkTag = "<color=#D9B26A>";

        private enum Phase { None, Waiting, Hunting, Catching, Leaving }

        // what every client shows
        private static Phase phase;
        private static Vector2 pos, netPos;
        private static float phaseAt, lastHeard, nextBell, alpha;
        private static bool faceLeft;
        private static byte caughtId = 255;
        private static GameObject root, sackGo;
        private static SpriteRenderer pic, shadowSr, sackSr;
        private static Sprite idle, shadowSprite, sackSprite, sackIcon;
        private static readonly Sprite[] walk = new Sprite[12];
        private static int loadNext;
        private static bool frozen;

        // the host's plan
        private static readonly System.Random rnd = new();
        private static bool armed, happened;
        private static int round;
        private static float canMoveSince = -1f, planned = -1f, huntEnd, nextSend;
        private static byte targetId = 255;
        private static byte forced = 255;                   // Naughty List: he hunts only this player

        // the meeting after a catch
        private static byte sacked = 255;
        private static bool inMeeting, sackSeen;
        private static GameObject markGo;

        /// <summary>Self test: no roll of its own, hunt this player.</summary>
        internal static bool DiagNoRoll;
        internal static byte DiagTarget = 255;
        internal static byte Sacked => sacked;
        internal static string DiagState() => FormattableString.Invariant($"phase {phase} at {pos.x:F2},{pos.y:F2} sacked {sacked} frozen {frozen} frames {loadNext}");
        internal static void DiagReset() => ResetAll();
        internal static void DiagSpawn(Vector2 at) { happened = true; HostSpawnAt(at, -1f); }

        /// <summary>Host, the cookies' Naughty List: he comes at once and hunts only this player for 20 s. Does not
        /// use up the round event. False while he is out already.</summary>
        internal static bool HostHunt(PlayerControl prey) {
            try {
                if (!AmHost() || prey == null || phase != Phase.None || MeetingHud.Instance != null || ExileController.Instance != null) return false;
                HostSpawnAt(SpawnPoint(prey), 20f);
                forced = prey.PlayerId;
                return true;
            } catch (Exception e) { WinterExtras.LogOnce("krampus hunt", e); return false; }
        }

        internal static void Boot() {
            ColdCaseHandshake.Subs[SubAppear] = OnAppear;
            ColdCaseHandshake.Subs[SubMove] = OnMove;
            ColdCaseHandshake.Subs[SubGone] = OnGone;
            ColdCaseHandshake.Subs[SubCaught] = OnCaught;
        }

        private static bool Wanted() => WinterExtras.On(WinterExtras.KrampusEvent, false);
        private static bool AmHost() { try { return WinterExtras.FreePlay() || (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost); } catch { return false; } }
        private static bool De() => WinterCookies.De();
        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] krampus: " + s);
        // from messages too: HudManager.Instance would build an empty phantom while no HUD exists
        private static void Notice(string s) { try { if (HudManager.InstanceExists) HudManager.Instance.Notifier.AddDisconnectMessage(s); } catch { } }

        private static PlayerControl Player(byte id) {
            try { var info = GameData.Instance != null ? GameData.Instance.GetPlayerById(id) : null; return info != null ? info.Object : null; } catch { return null; }
        }

        // ---------------------------------------------------------------- tick
        internal static void Tick(float dt) {
            if (!ColdCaseFrame.InRound) {
                if (phase != Phase.None || armed || happened || round != 0 || sacked != 255 || frozen || inMeeting) ResetAll();
                return;
            }
            bool meetingHud = ColdCaseFrame.MeetingHudOpen;
            if (meetingHud && !inMeeting) { inMeeting = true; OnMeetingStart(); }
            else if (!meetingHud && inMeeting) {
                inMeeting = false;
                if (sackSeen) { sacked = 255; sackSeen = false; }
                if (markGo != null) UnityEngine.Object.Destroy(markGo);
            }
            bool meeting = ColdCaseFrame.Meeting;
            if (ColdCaseFrame.AmHost || ColdCaseFrame.FreePlay) HostTick(dt, meeting);
            View(dt, meeting);
        }

        private static void ResetAll() {
            RemoveView();
            Unfreeze();
            armed = false; happened = false; round = 0; canMoveSince = -1f; planned = -1f; targetId = 255; forced = 255;
            sacked = 255; inMeeting = false; sackSeen = false;
            if (markGo != null) UnityEngine.Object.Destroy(markGo);
        }

        // ---------------------------------------------------------------- host
        private static void HostTick(float dt, bool meeting) {
            if (meeting) {
                armed = false; canMoveSince = -1f;
                if (phase == Phase.Waiting || phase == Phase.Hunting) HostGone(1);
                return;
            }
            var lp = ColdCaseFrame.Me;
            if (!armed) {
                // a round begins once the intro or the exile scene lets go of the player
                if (!lp.CanMove) { canMoveSince = -1f; return; }
                if (canMoveSince < 0f) canMoveSince = Time.time;
                if (Time.time - canMoveSince < 0.4f) return;
                armed = true; round++; planned = -1f;
                if (!happened && !DiagNoRoll && Wanted()) {
                    bool hit = rnd.NextDouble() < (round == 1 ? 0.5 : 0.7);
                    if (hit) planned = Time.time + WinterExtras.Num(WinterExtras.KrampusEarliest, 40f) + (float)rnd.NextDouble() * 30f;
                    Log(FormattableString.Invariant($"round {round}: {(hit ? $"comes in {planned - Time.time:F0} s" : "stays away")}"));
                }
            }
            if (planned > 0f && Time.time >= planned && phase == Phase.None) {
                planned = -1f;
                if (Wanted() && !happened) { happened = true; HostSpawnAt(SpawnPoint(null), -1f); }
            }
            if (phase == Phase.Waiting && Time.time - phaseAt >= Wait) { phase = Phase.Hunting; nextSend = 0f; }
            if (phase != Phase.Hunting) return;
            if (Time.time >= huntEnd) { HostGone(0); return; }
            if (forced != 255) {
                var f = Player(forced);
                bool there = false;
                try { there = f != null && f.Data != null && !f.Data.IsDead && !f.Data.Disconnected; } catch { }
                if (!there) { HostGone(0); return; }
            }
            var t = PickTarget();
            if (t != null) {
                Vector2 to = t.GetTruePosition();
                float speed = SpeedFactor * PlayerSpeed(lp);
                pos = Vector2.MoveTowards(pos, to, speed * dt);
                netPos = pos;
                if (Fast.Dist(pos, to) <= CatchRadius) { HostCatch(t); return; }
            }
            if (Time.time >= nextSend) {
                nextSend = Time.time + 0.2f;
                Vector2 p = pos;
                Send(SubMove, w => { w.Write(p.x); w.Write(p.y); });
            }
        }

        private static float PlayerSpeed(PlayerControl lp) {
            try { float s = lp.MyPhysics.TrueSpeed; if (s > 0.5f && s < 12f) return s; } catch { }
            return 2.5f;
        }

        private static bool Valid(PlayerControl p) {
            try {
                return p != null && p.Data != null && !p.Data.IsDead && !p.Data.Disconnected && !p.inVent && !p.onLadder && !p.inMovingPlat;
            } catch { return false; }
        }

        // The nearest player he can reach; he keeps his prey unless somebody else is clearly nearer (no dithering
        // between two players at the same distance).
        private static PlayerControl PickTarget() {
            if (DiagTarget != 255) { var d = Player(DiagTarget); return Valid(d) ? d : null; }
            if (forced != 255) { var f = Player(forced); return Valid(f) ? f : null; }
            PlayerControl best = null, cur = null;
            float bestD = float.MaxValue, curD = float.MaxValue;
            var all = ColdCaseFrame.Players;
            for (int i = 0; i < ColdCaseFrame.PlayerCount; i++) {
                if (!all[i].Alive || all[i].InVent || !Valid(all[i].Pc)) continue;
                float d = Fast.Dist(all[i].Pos, pos);
                if (d < bestD) { bestD = d; best = all[i].Pc; }
                if (all[i].Id == targetId) { cur = all[i].Pc; curD = d; }
            }
            if (cur != null && curD <= bestD + 1.5f) return cur;
            targetId = best != null ? best.PlayerId : (byte)255;
            return best;
        }

        // A vent some way from everybody (about 8 units from the nearest player): far enough to hear him coming, near
        // enough that he gets somewhere in his time. Maps without vents: a point that far from the players' middle.
        // only: the distance to this one player counts (Naughty List).
        private static Vector2 SpawnPoint(PlayerControl only) {
            var players = new List<Vector2>();
            if (only != null) players.Add(only.GetTruePosition());
            else foreach (var p in PlayerControl.AllPlayerControls)
                if (p != null && p.Data != null && !p.Data.IsDead && !p.Data.Disconnected) players.Add(p.GetTruePosition());
            if (players.Count == 0) players.Add(PlayerControl.LocalPlayer.GetTruePosition());
            Vector2 best = default;
            float bestScore = float.MaxValue;
            try {
                var vents = ShipStatus.Instance.AllVents;
                if (vents != null)
                    foreach (var v in vents) {
                        if (v == null) continue;
                        Vector2 at = v.transform.position;
                        float near = float.MaxValue;
                        foreach (var p in players) near = Mathf.Min(near, Vector2.Distance(p, at));
                        float score = Mathf.Abs(near - 8f) + (near < 4.5f ? 20f : 0f);
                        if (score < bestScore) { bestScore = score; best = at; }
                    }
            } catch { }
            if (bestScore < float.MaxValue) return best;
            Vector2 mid = Vector2.zero;
            foreach (var p in players) mid += p;
            mid /= players.Count;
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            return mid + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 8f;
        }

        private static void HostSpawnAt(Vector2 at, float hunt) {
            huntEnd = Time.time + Wait + (hunt > 0f ? hunt : WinterExtras.Num(WinterExtras.KrampusHunt, 40f));
            targetId = 255;
            forced = 255;
            Log(FormattableString.Invariant($"appears at {at.x:F1},{at.y:F1}"));
            Appear(at);
            Send(SubAppear, w => { w.Write(at.x); w.Write(at.y); });
        }

        private static void HostGone(byte reason) {
            forced = 255;
            Log("gone, reason " + reason);
            Gone(reason);
            Send(SubGone, w => w.Write(reason));
        }

        private static void HostCatch(PlayerControl p) {
            byte id = p.PlayerId;
            Vector2 at = pos;
            forced = 255;
            Log($"caught {p.Data?.PlayerName} ({id})");
            Caught(id);
            Send(SubCaught, w => { w.Write(id); w.Write(at.x); w.Write(at.y); });
        }

        private static void Send(byte sub, Action<MessageWriter> write) {
            if (WinterExtras.FreePlay()) return;
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null) return;
            try {
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write(sub);
                write(w);
                ac.FinishRpcImmediately(w);
            } catch (Exception e) { WinterExtras.LogOnce("krampus send", e); }
        }

        // ---------------------------------------------------------------- messages
        private static bool Finite(float x, float y) => !(float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y));

        private static void OnAppear(MessageReader r, PlayerControl sender) {
            float x = r.ReadSingle(), y = r.ReadSingle();
            if (!UCRpc.RequireHost("krampus appear") || !Finite(x, y)) return;
            if (!WinterExtras.InRound() || MeetingHud.Instance != null) return;
            Appear(new Vector2(x, y));
        }

        private static void OnMove(MessageReader r, PlayerControl sender) {
            float x = r.ReadSingle(), y = r.ReadSingle();
            if (!UCRpc.RequireHost("krampus move") || !Finite(x, y)) return;
            if (phase != Phase.Waiting && phase != Phase.Hunting) return;
            netPos = Fast.V2(x, y);
            lastHeard = Time.time;
            phase = Phase.Hunting;
        }

        private static void OnGone(MessageReader r, PlayerControl sender) {
            byte reason = r.ReadByte();
            if (!UCRpc.RequireHost("krampus gone")) return;
            Gone(reason);
        }

        private static void OnCaught(MessageReader r, PlayerControl sender) {
            byte id = r.ReadByte();
            float x = r.ReadSingle(), y = r.ReadSingle();
            if (!UCRpc.RequireHost("krampus caught") || !Finite(x, y)) return;
            if (!WinterExtras.InRound()) return;
            if (phase == Phase.Waiting || phase == Phase.Hunting) netPos = new Vector2(x, y);
            Caught(id);
        }

        // ---------------------------------------------------------------- every client
        private static void Appear(Vector2 at) {
            RemoveView();
            pos = netPos = at;
            phase = Phase.Waiting;
            phaseAt = lastHeard = Time.time;
            alpha = 0f;
            caughtId = 255;
            root = new GameObject("ColdCase_Krampus") { layer = 11 };
            var sh = new GameObject("shadow") { layer = 11 };
            sh.transform.SetParent(root.transform, false);
            sh.transform.localPosition = Fast.V3(0f, 0.02f, 0.0002f);
            shadowSr = sh.AddComponent<SpriteRenderer>();
            shadowSr.sprite = Shadow();
            var body = new GameObject("body") { layer = 11 };
            body.transform.SetParent(root.transform, false);
            pic = body.AddComponent<SpriteRenderer>();
            pic.sprite = Idle();
            // frames that were not on disk yet at his last visit: ask again
            if (loadNext > walk.Length) for (int i = 0; i < walk.Length; i++) if (!Fast.Alive(walk[i])) { loadNext = 0; break; }
            Place();
            Notice(De() ? "Der Krampus geht um. Lauf!" : "The Krampus is on the prowl. Run!");
            nextBell = 0f;
        }

        private static void Gone(byte reason) {
            if (phase != Phase.Waiting && phase != Phase.Hunting) return;
            phase = Phase.Leaving;
            phaseAt = Time.time;
            if (reason == 0) Notice(De() ? "Der Krampus zieht weiter." : "The Krampus moves on.");
        }

        private static void Caught(byte id) {
            sacked = id;
            sackSeen = false;
            var p = Player(id);
            string name = "?";
            try { if (p != null && p.Data != null) name = p.Data.PlayerName; } catch { }
            WinterTitles.Sacked(id);
            Notice(De() ? $"Der Krampus hat {name} im Sack." : $"The Krampus sacked {name}.");
            Notice(De() ? "Nächstes Meeting: stumm, nicht wählbar." : "Next meeting: muted, not votable.");
            if (phase == Phase.Waiting || phase == Phase.Hunting) {
                phase = Phase.Catching;
                phaseAt = Time.time;
                caughtId = id;
                if (p != null) {
                    sackGo = new GameObject("ColdCase_KrampusSack") { layer = 11 };
                    sackSr = sackGo.AddComponent<SpriteRenderer>();
                    sackSr.sprite = Sack();
                    faceLeft = p.GetTruePosition().x < pos.x;
                }
                Sound(Thud(), 1f);
            }
            if (p != null && p == PlayerControl.LocalPlayer) Freeze(p);
        }

        private static void Freeze(PlayerControl lp) {
            try {
                if (Minigame.Instance != null) Minigame.Instance.ForceClose();
            } catch { }
            try {
                lp.moveable = false;
                lp.MyPhysics.body.velocity = Fast.Zero2;
                frozen = true;
            } catch (Exception e) { WinterExtras.LogOnce("krampus freeze", e); }
        }

        private static void Unfreeze() {
            if (!frozen) return;
            frozen = false;
            try { if (PlayerControl.LocalPlayer != null) PlayerControl.LocalPlayer.moveable = true; } catch { }
        }

        private static void OnMeetingStart() {
            Unfreeze();
            RemoveView();
            if (sacked == 255) return;
            var p = Player(sacked);
            bool alive = false;
            try { alive = p != null && p.Data != null && !p.Data.IsDead && !p.Data.Disconnected; } catch { }
            if (!alive) { sacked = 255; return; }                 // the dead have no vote anyway
            sackSeen = true;
            if (p == PlayerControl.LocalPlayer) {
                // the notifier is hidden behind the meeting, the chat is not
                try {
                    HudManager.Instance.Chat.AddChat(p, De() ? "Du steckst im Sack des Krampus: kein Chat, keine Stimme, und niemand kann dich wählen."
                                                             : "You are in the Krampus' sack: no chat, no vote, and nobody can vote for you.", false);
                } catch (Exception e) { WinterExtras.LogOnce("krampus chat note", e); }
            }
        }

        private static void RemoveView() {
            if (root != null) UnityEngine.Object.Destroy(root);
            if (sackGo != null) UnityEngine.Object.Destroy(sackGo);
            root = null; sackGo = null; pic = null; shadowSr = null; sackSr = null;
            phase = Phase.None;
            caughtId = 255;
        }

        private static void Place() {
            if (!Fast.Alive(root)) return;
            root.transform.position = Fast.V3(pos.x, pos.y, (pos.y + 0.3f) / 1000f);
            if (Fast.Alive(pic)) { pic.flipX = faceLeft; pic.color = Fast.Rgba(1f, 1f, 1f, alpha); }
            if (Fast.Alive(shadowSr)) shadowSr.color = Fast.Rgba(0f, 0f, 0f, 0.32f * alpha);
        }

        private static void View(float dt, bool meeting) {
            if (phase == Phase.None) return;
            if (!Fast.Alive(root) || !Fast.Alive(pic)) { RemoveView(); Unfreeze(); return; }
            if (loadNext <= walk.Length) LoadOne();
            var lp = ColdCaseFrame.Me;
            bool moving = false;
            switch (phase) {
                case Phase.Waiting:
                case Phase.Hunting: {
                    if (!(ColdCaseFrame.AmHost || ColdCaseFrame.FreePlay)) {
                        if (Time.time - lastHeard > 4f) { Gone(1); break; }               // the host fell silent
                        Vector2 before = pos;
                        float gap = Fast.Dist(pos, netPos);
                        pos = Vector2.MoveTowards(pos, netPos, Mathf.Max(SpeedFactor * PlayerSpeed(lp) * 1.4f, gap * 4f) * dt);
                        moving = Fast.Sq(pos, before) > 1e-7f;
                        if (Mathf.Abs(pos.x - before.x) > 0.0005f) faceLeft = pos.x < before.x;
                    } else {
                        moving = phase == Phase.Hunting && Fast.Sq(pos, lastShown) > 1e-7f;
                        if (Mathf.Abs(pos.x - lastShown.x) > 0.0005f) faceLeft = pos.x < lastShown.x;
                    }
                    lastShown = pos;
                    alpha = Mathf.Clamp01(alpha + dt / 0.7f);
                    if (Time.time >= nextBell) { nextBell = Time.time + (moving ? 0.85f : 1.6f); Sound(Bells(), moving ? 0.8f : 0.55f); }
                    break;
                }
                case Phase.Catching: {
                    float t = Time.time - phaseAt;
                    pos = Vector2.MoveTowards(pos, netPos, 4f * dt);
                    alpha = 1f;
                    var p = Player(caughtId);
                    if (sackGo != null && p != null) {
                        float k = Mathf.Clamp01(t / 0.28f);
                        float squash = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01((t - 0.28f) / 0.3f) * Mathf.PI);
                        Vector2 feet = p.GetTruePosition();
                        sackGo.transform.position = Fast.V3(feet.x, feet.y - 0.08f + (1f - k) * 1.1f, p.transform.position.z - 0.0005f);
                        sackGo.transform.localScale = Fast.V3(squash, 2f - squash, 1f);
                        sackSr.color = Fast.Rgba(1f, 1f, 1f, k);
                    }
                    if (t >= SackTime || meeting) { phase = Phase.Leaving; phaseAt = Time.time; Unfreeze(); }
                    break;
                }
                case Phase.Leaving: {
                    float k = 1f - Mathf.Clamp01((Time.time - phaseAt) / FadeTime);
                    alpha = Mathf.Min(alpha, k);
                    if (sackSr != null) sackSr.color = Fast.Rgba(1f, 1f, 1f, k);
                    if (k <= 0f) { RemoveView(); Unfreeze(); return; }
                    break;
                }
            }
            if (phase == Phase.None || pic == null) return;
            var frame = moving ? walk[(int)(ColdCaseFrame.Now * 10f) % walk.Length] : null;
            pic.sprite = Fast.Alive(frame) ? frame : Idle();
            Place();
        }

        private static Vector2 lastShown;

        // ---------------------------------------------------------------- the meeting
        private static bool SackActive() => sacked != 255 && sackSeen && MeetingHud.Instance != null;
        private static bool LocalSacked() { try { return PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.PlayerId == sacked; } catch { return false; } }

        // After TOR has rebuilt the vote areas' names for this frame: tag and sack on the caught player's area.
        [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
        static class MarkPatch {
            [HarmonyPriority(Priority.Last)]
            static void Postfix() {
                try {
                    if (!SackActive()) return;
                    var mh = MeetingHud.Instance;
                    if (mh.playerStates == null) return;
                    foreach (var pva in mh.playerStates) {
                        if (pva == null || pva.TargetPlayerId != sacked) continue;
                        if (pva.NameText != null && !pva.NameText.text.Contains(MarkTag))
                            pva.NameText.text += " <size=70%>" + MarkTag + (De() ? "[im Sack]" : "[sacked]") + "</color></size>";
                        if (markGo == null) {
                            markGo = new GameObject("ColdCase_SackMark") { layer = pva.gameObject.layer };
                            markGo.transform.SetParent(pva.transform, false);
                            Vector3 at = pva.PlayerIcon != null ? pva.PlayerIcon.transform.position : pva.transform.position + Fast.V3(-0.9f, 0f, 0f);
                            markGo.transform.position = Fast.V3(at.x, at.y, pva.transform.position.z - 0.6f);
                            markGo.AddComponent<SpriteRenderer>().sprite = SackIcon();
                        }
                    }
                } catch (Exception e) { WinterExtras.LogOnce("krampus mark", e); }
            }
        }

        // counts as "has voted", so the meeting can end without him
        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
        static class MeetingUpdatePatch {
            static void Postfix(MeetingHud __instance) {
                try {
                    if (sacked == 255 || !sackSeen || __instance == null || __instance.playerStates == null) return;
                    foreach (var pva in __instance.playerStates)
                        if (pva != null && pva.TargetPlayerId == sacked && pva.VotedFor == byte.MaxValue) pva.VotedFor = NoVote;
                } catch (Exception e) { WinterExtras.LogOnce("krampus meeting", e); }
            }
        }

        // he cannot pick anybody (not even skip), and nobody can pick him
        [HarmonyPatch(typeof(PlayerVoteArea), nameof(PlayerVoteArea.Select))]
        static class SelectPatch {
            [HarmonyPriority(Priority.High)]
            static bool Prefix(PlayerVoteArea __instance) {
                try {
                    if (!SackActive()) return true;
                    if (LocalSacked()) return false;
                    return __instance.TargetPlayerId != sacked;
                } catch { return true; }
            }
        }

        // the host counts the votes: nothing from him, nothing on him, whatever a client sends
        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CastVote))]
        static class CastVotePatch {
            [HarmonyPriority(Priority.High)]
            static bool Prefix([HarmonyArgument(0)] byte srcPlayerId, [HarmonyArgument(1)] byte suspectIdx) {
                if (sacked == 255 || !sackSeen) return true;
                return srcPlayerId != sacked && suspectIdx != sacked;
            }
        }

        [HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat))]
        static class ChatPatch {
            [HarmonyPriority(Priority.High)]
            static bool Prefix(ChatController __instance) {
                if (!SackActive() || !LocalSacked()) return true;
                try { __instance.freeChatField?.Clear(); __instance.quickChatMenu?.Clear(); } catch { }
                return false;
            }
        }

        // ---------------------------------------------------------------- pictures
        // The costume's frames are 600 x 562 with the figure about 316 pixels tall, its feet at about 14 % from the
        // bottom and its middle a little right of the centre.
        private static Sprite LoadFrame(string file) {
            try {
                byte[] data = ColdCaseAssets.Read("UnknownsColdCase.Resources.hats." + file);
                if (data == null) return null;
                var tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (!ImageConversion.LoadImage(tex, data, false)) { UnityEngine.Object.Destroy(tex); return null; }
                try { tex.Compress(true); } catch { }
                tex.Apply(false, true);
                tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.53f, 0.14f), 316f / Tall);
                s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                return s;
            } catch (Exception e) { WinterExtras.LogOnce("krampus frame " + file, e); return null; }
        }

        private static Sprite Idle() => Fast.Alive(idle) ? idle : idle = LoadFrame("hw_krampus_1.png");

        // one walk frame per tick while he stands and waits, so his arrival does not stall the game
        private static void LoadOne() {
            if (loadNext >= walk.Length) { loadNext = walk.Length + 1; return; }
            if (!Fast.Alive(walk[loadNext])) walk[loadNext] = LoadFrame($"hw_krampus_walk_{loadNext + 1}.png");
            loadNext++;
        }

        private static Sprite Shadow() {
            if (shadowSprite != null) return shadowSprite;
            var c = new WinterCanvas(1.4f, 0.5f, 96f, 0.7f, 0.25f);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0f, 0f, 0.5f, 0.13f), Fast.White, 0.1f);
            return shadowSprite = c.ToSprite("cc_krampus_shadow");
        }

        private static Sprite Picture(ref Sprite cache, string file, float size, float pivotY) {
            if (cache != null) return cache;
            var tex = CookieFx.LoadCookieTexture(file);
            if (tex == null) return null;
            cache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Fast.V2(0.5f, pivotY), tex.width / size);
            cache.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return cache;
        }

        private static Sprite Sack() => Picture(ref sackSprite, "krampus_sack.png", 1.25f, 0.09f);
        private static Sprite SackIcon() => Picture(ref sackIcon, "krampus_sack_icon.png", 0.62f, 0.5f);

        // ---------------------------------------------------------------- sounds
        private static AudioClip bellClip, thudClip;

        // louder the nearer he is, from the side he comes from
        private static void Sound(AudioClip clip, float vol) {
            try {
                var lp = PlayerControl.LocalPlayer;
                if (lp == null || clip == null) return;
                Vector2 me = lp.GetTruePosition();
                float near = Mathf.Clamp01(1f - Fast.Dist(me, pos) / 11f);
                float v = vol * near * near;
                if (v < 0.02f) return;
                CookieFx.Play(clip, v, Mathf.Clamp((pos.x - me.x) / 6f, -0.8f, 0.8f));
            } catch { }
        }

        // the bells on his chain: two shakes, a few bright partials each, a little rattle underneath
        private static AudioClip Bells() {
            if (bellClip != null) return bellClip;
            var noise = new System.Random(7);
            float low = 0f;
            float[] hz = { 2093f, 2637f, 3136f, 4186f, 5274f };
            return bellClip = CookieFx.MakeClip("cc_krampus_bells", 0.55f, (t, len) => {
                float s = 0f;
                foreach (float t0 in new[] { 0f, 0.17f, 0.3f }) {
                    float u = t - t0;
                    if (u < 0f) continue;
                    float env = Mathf.Exp(-u * 16f);
                    for (int i = 0; i < hz.Length; i++) s += env * Mathf.Sin(2f * Mathf.PI * hz[i] * (1f + 0.013f * t0 * i) * u) / (1f + i);
                }
                low += (((float)noise.NextDouble() * 2f - 1f) - low) * 0.25f;
                float rattle = low * Mathf.Exp(-t * 7f) * 0.5f;
                return 0.22f * s + rattle;
            });
        }

        // the sack comes down
        private static AudioClip Thud() {
            if (thudClip != null) return thudClip;
            var noise = new System.Random(5);
            double ph = 0;
            float low = 0f;
            return thudClip = CookieFx.MakeClip("cc_krampus_thud", 0.4f, (t, len) => {
                ph += 2 * Math.PI * Mathf.Lerp(150f, 55f, Mathf.Clamp01(t / 0.2f)) / 44100;
                low += (((float)noise.NextDouble() * 2f - 1f) - low) * 0.12f;
                return 0.8f * (float)Math.Sin(ph) * Mathf.Exp(-t * 11f) + 0.6f * low * Mathf.Exp(-t * 18f);
            });
        }
    }
}
