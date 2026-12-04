// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * Self test of the winter extras: UC_COLDCASE_DIAG=extras:<key>,<key> (snowmen, snowballs, footprints, boots,
 * krampus, effects = the eight winter-only cookie effects). WinterCostumes' diag enters the
 * freeplay (it knows the "extras" mode and then leaves the rest to this file); here the steps run, each with photos
 * into <game>\UCShots\coldcase\. Ends with "[ColdCase] diag: all done" and quits. Nothing runs without the variable.
 */

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterExtrasDiag {
        private static readonly string Mode = Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG") ?? "";
        internal static readonly bool On = Mode.StartsWith("extras", StringComparison.Ordinal);
        private static readonly HashSet<string> Keys = new((Mode.Contains(':') ? Mode.Substring(Mode.IndexOf(':') + 1) : "").Split(',', StringSplitOptions.RemoveEmptyEntries));

        private static List<(float wait, Action act)> steps;
        private static int step;
        private static float at = -1f;
        private static string dir;
        private static Vector2 walk;                        // units per second the test moves the local player

        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] diag " + s);

        private static void Shot(string name) {
            try { ScreenCapture.CaptureScreenshot(Path.Combine(dir, "extras_" + name + ".png")); }
            catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase/Extras] diag shot {name}: {e.Message}"); }
        }

        internal static void Tick() {
            if (!On) return;
            if (!WinterExtras.FreePlay()) return;
            var lp = PlayerControl.LocalPlayer;
            if (ShipStatus.Instance == null || lp == null) { at = -1f; return; }
            float now = Time.realtimeSinceStartup;
            if (at < 0f) { at = now + 8f; return; }
            if (walk != Vector2.zero) { try { lp.NetTransform.SnapTo((Vector2)lp.transform.position + walk * Time.deltaTime); } catch { } }
            if (now < at) return;
            if (steps == null) Build(lp);
            if (step >= steps.Count) return;
            var s = steps[step++];
            try { s.act(); } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase/Extras] diag step {step}: {e}"); }
            at = now + s.wait;
        }

        private static List<PlayerControl> Dummies(PlayerControl lp) {
            var list = new List<PlayerControl>();
            foreach (var p in PlayerControl.AllPlayerControls)
                if (p != null && p != lp && p.Data != null && !p.Data.IsDead) list.Add(p);
            return list;
        }

        private static void Build(PlayerControl lp) {
            dir = Path.Combine(BepInEx.Paths.GameRootPath, "UCShots", "coldcase");
            Directory.CreateDirectory(dir);
            steps = new List<(float, Action)>();
            void Add(float wait, Action act) => steps.Add((wait, act));
            bool all = Keys.Count == 0;
            Add(0.5f, () => Log($"start, keys '{string.Join(",", Keys)}'"));

            if (all || Keys.Contains("snowmen")) {
                float delay = WinterExtras.Num(WinterExtras.SnowmanDelay, 6f);
                PlayerControl a = null, b = null;
                Add(0.3f, () => {
                    var d = Dummies(lp);
                    Log($"snowmen: {d.Count} dummies, delay {delay}");
                    if (d.Count > 0) a = d[0];
                    if (d.Count > 1) b = d[1];
                    try { if (a != null) a.RpcSetHat("hat_pk05_Cheese"); } catch (Exception e) { Log("hat a: " + e.Message); }
                    try { if (b != null) b.RpcSetHat("hat_NoHat"); } catch { }
                });
                Add(1.5f, () => { if (a != null) Log($"snowmen: a hat '{a.Data.DefaultOutfit.HatId}' color {a.Data.DefaultOutfit.ColorId}"); });
                Add(0.6f, () => { if (a != null) { lp.NetTransform.SnapTo((Vector2)a.transform.position + new Vector2(1.2f, 0f)); Shot("snowmen_0_before"); } });
                Add(0.4f, () => { if (a != null) lp.MurderPlayer(a, MurderResultFlags.Succeeded); });
                Add(0.2f, () => { if (b != null) lp.MurderPlayer(b, MurderResultFlags.Succeeded); });
                Add(0.2f, () => { if (a != null) { var body = BodyOf(a.PlayerId); if (body != null) lp.NetTransform.SnapTo((Vector2)body.transform.position + new Vector2(1.1f, -0.2f)); } });
                Add(1.2f, () => Shot("snowmen_1_body"));
                Add(Mathf.Max(0.1f, delay - 1.4f), () => Log($"snowmen: tracked {WinterSnowmen.Count}"));
                Add(0.55f, () => Shot("snowmen_2_rising"));
                Add(0.45f, () => Shot("snowmen_3_rising"));
                Add(1.6f, () => { Shot("snowmen_4_done"); Log($"snowmen: built {WinterSnowmen.Built}"); });
                Add(0.6f, () => { if (b != null) { var body = BodyOf(b.PlayerId); if (body != null) lp.NetTransform.SnapTo((Vector2)body.transform.position + new Vector2(-1.1f, -0.2f)); } });
                Add(1.2f, () => Shot("snowmen_5_second"));
            }

            if (all || Keys.Contains("snowballs")) {
                PlayerControl t = null;
                Add(0.5f, () => {
                    WinterSnowballs.DiagForce = true;
                    var d = Dummies(lp);
                    if (d.Count > 0) t = d[d.Count - 1];
                    // both into the cafeteria, between the tables: lit floor, nothing in the way
                    lp.NetTransform.SnapTo(new Vector2(-1.2f, -0.9f));
                    if (t != null) t.NetTransform.SnapTo(new Vector2(1.5f, -0.6f));
                    Log($"snowballs: target {(t != null ? t.Data.PlayerName : "none")}");
                });
                Add(1.0f, () => { if (t != null) WinterSnowballs.ThrowLocal(lp, t.transform.position); });
                Add(0.22f, () => Shot("snowballs_0_flight"));
                Add(0.5f, () => Shot("snowballs_1_hit"));
                Add(0.5f, () => { Shot("snowballs_2_white"); Log($"snowballs: thrown {WinterSnowballs.Thrown} hits {WinterSnowballs.Hits}"); });
                Add(0.3f, () => WinterSnowballs.ThrowLocal(lp, (Vector2)lp.transform.position + new Vector2(2.5f, -1.2f)));
                Add(0.2f, () => Shot("snowballs_3_lob"));
                Add(0.6f, () => Shot("snowballs_4_splat"));
                Add(2.4f, () => Shot("snowballs_5_after"));
                Add(0.2f, () => { Log($"snowballs: thrown {WinterSnowballs.Thrown} hits {WinterSnowballs.Hits}"); WinterSnowballs.DiagForce = false; });
            }

            if (all || Keys.Contains("footprints")) {
                // the freeplay player walks a loop by being moved a little every frame (Walk), the prints follow
                Add(0.3f, () => {
                    WinterFootprints.DiagForce = true;
                    try { WinterExtras.Footprints.updateSelection(1); } catch (Exception e) { Log("footprints option: " + e.Message); }
                    lp.NetTransform.SnapTo(new Vector2(-3.5f, 0.5f));
                });
                Add(0.6f, () => { walk = new Vector2(2.2f, 0f); });
                Add(1.3f, () => { walk = new Vector2(1.4f, -1.4f); Shot("footprints_0_right"); });
                Add(1.0f, () => { walk = new Vector2(-2.2f, 0f); Shot("footprints_1_diagonal"); });
                Add(1.2f, () => { walk = Vector2.zero; Shot("footprints_2_back"); Log($"footprints: made {WinterFootprints.Made} live {WinterFootprints.Live}"); });
                Add(3.0f, () => Shot("footprints_3_fading"));
                Add(3.5f, () => { Shot("footprints_4_gone"); Log($"footprints: made {WinterFootprints.Made} live {WinterFootprints.Live}"); });
                Add(0.2f, () => { WinterFootprints.DiagForce = false; try { WinterExtras.Footprints.updateSelection(0); } catch { } });
            }

            if (all || Keys.Contains("boots")) {
                Vector2 spot = default;
                string Fx() => string.Join(",", WinterCookies.List(lp.PlayerId).ConvertAll(a => a.Fx.ToString()));
                Add(0.3f, () => {
                    lp.NetTransform.SnapTo(new Vector2(-0.8f, 2.6f));                 // back to the cafeteria
                    WinterBoots.DiagReset();
                    WinterBoots.DiagNext = CookieEffect.CinnamonStick;
                    try { WinterExtras.NicholasBoots.updateSelection(1); } catch (Exception e) { Log("boots option: " + e.Message); }
                });
                Add(1.6f, () => { Log($"boots: placed {WinterBoots.Count}"); Shot("boots_0_placed"); });
                Add(0.4f, () => {
                    if (!WinterBoots.DiagMine(out spot, out _)) { Log("boots: no boot of my own"); return; }
                    Log($"boots: mine at {spot.x:F2},{spot.y:F2}, {Vector2.Distance(lp.GetTruePosition(), spot):F2} away");
                    lp.NetTransform.SnapTo(spot + new Vector2(0f, 0.25f));
                });
                Add(0.35f, () => Shot("boots_1_opening"));
                Add(1.3f, () => { WinterBoots.DiagMine(out _, out bool open); Log($"boots: open {open} (want True), effects '{Fx()}' (want CinnamonStick)"); Shot("boots_2_gift_card"); });
                Add(0.5f, () => lp.NetTransform.SnapTo(spot + new Vector2(-1.1f, 0.1f)));
                Add(1.0f, () => Shot("boots_3_empty"));
                // a second time for the rod: a fresh round of boots
                Add(4.0f, () => {
                    foreach (var a in WinterCookies.List(lp.PlayerId).ToArray()) WinterCookies.End(a, "diag");
                    WinterBoots.DiagReset();
                    WinterBoots.DiagNext = CookieEffect.ExtraChore;
                });
                Add(1.2f, () => {
                    int tasks = lp.Data != null && lp.Data.Tasks != null ? lp.Data.Tasks.Count : -1;
                    Log($"boots: second round placed {WinterBoots.Count}, tasks before {tasks}");
                    if (WinterBoots.DiagMine(out spot, out _)) lp.NetTransform.SnapTo(spot + new Vector2(0f, 0.25f));
                });
                Add(1.8f, () => {
                    int tasks = lp.Data != null && lp.Data.Tasks != null ? lp.Data.Tasks.Count : -1;
                    WinterBoots.DiagMine(out _, out bool open);
                    Log($"boots: rod open {open} (want True), tasks after {tasks} (one more)");
                    Shot("boots_4_rod_card");
                });
                Add(0.5f, () => { try { WinterExtras.NicholasBoots.updateSelection(0); } catch { } });
                Add(0.5f, () => Log($"boots: option off, boots left {WinterBoots.Count} (want 0)"));
            }

            if (all || Keys.Contains("krampus")) {
                // part one: he catches the local player (stuck in the sack for a moment)
                Add(0.5f, () => {
                    WinterKrampus.DiagNoRoll = true;
                    WinterKrampus.DiagReset();
                    try { WinterExtras.KrampusEvent.updateSelection(1); } catch (Exception e) { Log("krampus option: " + e.Message); }
                    lp.NetTransform.SnapTo(new Vector2(-1.2f, -0.9f));
                    WinterKrampus.DiagTarget = lp.PlayerId;
                    WinterKrampus.DiagSpawn(new Vector2(3.4f, -0.4f));
                });
                Add(1.7f, () => { Shot("krampus_0_appears"); Log("krampus: " + WinterKrampus.DiagState()); });
                Add(1.5f, () => Shot("krampus_1_waiting"));
                Add(0.8f, () => { Shot("krampus_2_walking"); Log("krampus: " + WinterKrampus.DiagState()); });
                Add(0.7f, () => Shot("krampus_3_walking"));
                Add(1.2f, () => Shot("krampus_4_near"));
                Add(0.9f, () => { Shot("krampus_5_sack"); Log($"krampus: {WinterKrampus.DiagState()}, moveable {lp.moveable} (want False), sacked {WinterKrampus.Sacked} (want {lp.PlayerId})"); });
                Add(3.2f, () => Shot("krampus_6_sack"));
                Add(0.5f, () => Log($"krampus: {WinterKrampus.DiagState()}, moveable {lp.moveable} (want True)"));
                // the meeting after it: no vote for the local player
                Add(0.5f, () => { try { lp.CmdReportDeadBody(null); } catch (Exception e) { Log("krampus meeting: " + e.Message); } });
                Add(9.0f, () => Log($"krampus: meeting {(MeetingHud.Instance != null)}, sacked {WinterKrampus.Sacked}"));
                Add(0.3f, () => {
                    var mh = MeetingHud.Instance;
                    if (mh == null) return;
                    foreach (var pva in mh.playerStates) {
                        if (pva == null) continue;
                        if (pva.TargetPlayerId == lp.PlayerId) Log($"krampus: my area VotedFor {pva.VotedFor} (want 252), name '{pva.NameText.text}'");
                        else if (!pva.AmDead) { pva.Select(); Log($"krampus: select on {pva.TargetPlayerId} while sacked, buttons {pva.Buttons.activeSelf} (want False)"); break; }
                    }
                });
                Add(0.5f, () => Shot("krampus_7_meeting_me"));
                // the dummies have voted, the sacked player counts as "has voted": the host's check ends the meeting
                // (a dummy that picked the sacked player was refused by the host and has no vote yet: it skips)
                Add(1.0f, () => {
                    try {
                        var mh = MeetingHud.Instance;
                        int open = 0;
                        foreach (var pva in mh.playerStates) if (pva != null && !pva.AmDead && !pva.DidVote) { pva.VotedFor = 253; open++; }
                        Log($"krampus: {open} dummy vote(s) refused or missing, set to skip");
                        mh.CheckForEndVoting();
                    } catch (Exception e) { Log("krampus end voting: " + e.Message); }
                });
                Add(6.5f, () => Shot("krampus_7b_results"));
                // the results wait for the Proceed button
                Add(12.0f, () => {
                    try { var mh = MeetingHud.Instance; if (mh != null && mh.ProceedButton != null) mh.ProceedButton.OnClick.Invoke(); }
                    catch (Exception e) { Log("krampus proceed: " + e.Message); }
                });
                Add(0.5f, () => Log($"krampus: after the meeting, hud still open {(MeetingHud.Instance != null)} (want False), sacked {WinterKrampus.Sacked} (want 255)"));
                // part two: he catches a dummy, nobody can vote for it
                PlayerControl prey = null;
                Add(1.0f, () => {
                    WinterKrampus.DiagReset();
                    var d = Dummies(lp);
                    if (d.Count > 0) prey = d[d.Count - 1];
                    lp.NetTransform.SnapTo(new Vector2(-1.6f, -1.6f));
                    if (prey == null) { Log("krampus: no dummy"); return; }
                    prey.NetTransform.SnapTo(new Vector2(0.4f, -0.8f));
                    WinterKrampus.DiagTarget = prey.PlayerId;
                    WinterKrampus.DiagSpawn(new Vector2(3.0f, -0.4f));
                });
                Add(3.6f, () => Shot("krampus_8_to_dummy"));
                Add(1.6f, () => { Shot("krampus_9_dummy_sack"); Log($"krampus: {WinterKrampus.DiagState()}, sacked {WinterKrampus.Sacked} (want {(prey != null ? prey.PlayerId : 255)})"); });
                Add(4.0f, () => { try { lp.CmdReportDeadBody(null); } catch (Exception e) { Log("krampus meeting 2: " + e.Message); } });
                Add(9.0f, () => {
                    var mh = MeetingHud.Instance;
                    if (mh == null || prey == null) { Log("krampus: no second meeting"); return; }
                    foreach (var pva in mh.playerStates) {
                        if (pva == null || pva.TargetPlayerId != prey.PlayerId) continue;
                        pva.Select();
                        Log($"krampus: select on the sacked dummy, buttons {pva.Buttons.activeSelf} (want False), VotedFor {pva.VotedFor} (want 252)");
                    }
                    foreach (var pva in mh.playerStates) {
                        if (pva == null || pva.AmDead || pva.TargetPlayerId == prey.PlayerId || pva.TargetPlayerId == lp.PlayerId) continue;
                        pva.Select();
                        Log($"krampus: select on somebody else, buttons {pva.Buttons.activeSelf} (want True)");
                        break;
                    }
                });
                Add(0.6f, () => Shot("krampus_10_meeting_dummy"));
                Add(0.5f, () => { WinterKrampus.DiagNoRoll = false; WinterKrampus.DiagTarget = 255; });
            }

            if (all || Keys.Contains("effects")) {
                PlayerControl d = null;
                void ClearFx(PlayerControl p) { if (p == null) return; foreach (var a in WinterCookies.List(p.PlayerId).ToArray()) WinterCookies.End(a, "diag"); }
                bool Has(PlayerControl p, CookieEffect fx) => p != null && WinterCookies.Has(p.PlayerId, fx);
                string Mult(PlayerControl p) => p == null ? "?" : FormattableString.Invariant($"{WinterCookies.SpeedMult(p.PlayerId):F2}");
                Add(0.8f, () => {
                    WinterCookies.DiagForceRun = true;
                    WinterKrampus.DiagNoRoll = true;
                    WinterKrampus.DiagReset();
                    WinterKrampus.DiagTarget = 255;
                    var ds = Dummies(lp);
                    if (ds.Count > 0) d = ds[0];
                    lp.NetTransform.SnapTo(new Vector2(-1.2f, -0.9f));
                    if (d != null) d.NetTransform.SnapTo(new Vector2(0.9f, -0.9f));
                    Log($"effects: dummy {(d != null ? d.Data.PlayerName : "none")}");
                });

                // Snowman Disguise: both stand still, both turn into snowmen; a step ends it
                Add(2.7f, () => { WinterCookies.DiagEat(CookieEffect.SnowmanDisguise); if (d != null) WinterCookies.DiagEatAs(d, CookieEffect.SnowmanDisguise); });
                Add(0.4f, () => { Shot("effects_0_snowmen"); Log($"effects: disguised {CookieWinter.DiagDisguised} (want 2), me visible {lp.Visible} (want False)"); });
                Add(0.4f, () => lp.NetTransform.SnapTo(new Vector2(-1.7f, -1.2f)));
                Add(0.3f, () => { Shot("effects_1_snowman_moved"); Log($"effects: disguised {CookieWinter.DiagDisguised} (want 1), me visible {lp.Visible} (want True)"); ClearFx(lp); ClearFx(d); });
                Add(0.3f, () => Log($"effects: disguise over, disguised {CookieWinter.DiagDisguised} (want 0), dummy visible {(d != null && d.Visible)} (want True)"));

                // Snowball Pocket: three throws, the first hits the dummy
                Add(0.3f, () => WinterCookies.DiagEat(CookieEffect.SnowballPocket));
                Add(0.2f, () => {
                    bool ok = d != null && WinterSnowballs.ThrowInRound(lp, d.transform.position);
                    Log($"effects: pocket throw {ok} (want True), left {WinterCookies.Get(lp.PlayerId, CookieEffect.SnowballPocket)?.Count} (want 2)");
                });
                Add(0.5f, () => Shot("effects_2_pocket_flight"));
                Add(0.5f, () => { Shot("effects_3_pocket_hit"); Log($"effects: dummy speed {Mult(d)} (want 0.70)"); });
                Add(0.6f, () => WinterSnowballs.ThrowInRound(lp, (Vector2)lp.transform.position + new Vector2(2f, 1.5f)));
                Add(0.6f, () => WinterSnowballs.ThrowInRound(lp, (Vector2)lp.transform.position + new Vector2(-2f, 1.5f)));
                Add(2.2f, () => Log($"effects: pocket empty, has {Has(lp, CookieEffect.SnowballPocket)} (want False), fourth throw {(d != null && WinterSnowballs.ThrowInRound(lp, d.transform.position))} (want False)"));
                Add(0.3f, () => Log($"effects: dummy speed afterwards {Mult(d)} (want 1.00)"));

                // Hot Chocolate: the next bad effect bounces off, the one after it lands
                Add(0.3f, () => { ClearFx(lp); WinterCookies.DiagEat(CookieEffect.HotChocolate); });
                Add(0.7f, () => WinterCookies.DiagEat(CookieEffect.Fruitcake));
                Add(0.5f, () => {
                    Shot("effects_4_hot_chocolate_card");
                    Log($"effects: fruitcake {Has(lp, CookieEffect.Fruitcake)} (want False), hot chocolate left {Has(lp, CookieEffect.HotChocolate)} (want False)");
                });
                Add(0.3f, () => WinterCookies.DiagEat(CookieEffect.Fruitcake));
                Add(0.3f, () => { Log($"effects: second fruitcake {Has(lp, CookieEffect.Fruitcake)} (want True)"); ClearFx(lp); });

                // Frost Breath: walk into the dummy, it freezes
                Add(1.2f, () => WinterCookies.DiagEat(CookieEffect.FrostBreath));
                Add(0.2f, () => Shot("effects_5_frost_breath"));
                Add(0.5f, () => { if (d != null) lp.NetTransform.SnapTo((Vector2)d.transform.position + new Vector2(-0.45f, 0f)); });
                Add(0.3f, () => {
                    Shot("effects_6_frozen_dummy");
                    Log($"effects: dummy frozen {Has(d, CookieEffect.BrainFreeze)} (want True), breath left {Has(lp, CookieEffect.FrostBreath)} (want False), ice {CookieWinter.DiagIce} (want 1), dummy speed {Mult(d)} (want 0.00)");
                });
                Add(3.2f, () => lp.NetTransform.SnapTo(new Vector2(-1.2f, -0.9f)));
                Add(0.2f, () => Log($"effects: dummy thawed {!Has(d, CookieEffect.BrainFreeze)} (want True), ice {CookieWinter.DiagIce} (want 0)"));

                // Thin Ice: standing still breaks it
                Add(3.6f, () => WinterCookies.DiagEat(CookieEffect.ThinIce));
                Add(3.3f, () => { Shot("effects_7_thin_ice"); Log($"effects: ice broke, frozen {Has(lp, CookieEffect.BrainFreeze)} (want True), speed {Mult(lp)} (want 0.00)"); });
                Add(0.3f, () => { Log($"effects: thawed {!Has(lp, CookieEffect.BrainFreeze)} (want True), thin ice goes on {Has(lp, CookieEffect.ThinIce)} (want True)"); ClearFx(lp); });

                // Avalanche: jump to just before the first snowball
                Add(0.5f, () => {
                    WinterCookies.DiagEat(CookieEffect.Avalanche);
                    var a = WinterCookies.Get(lp.PlayerId, CookieEffect.Avalanche);
                    if (a != null) a.Left = 30f - 4.2f;
                });
                Add(0.55f, () => Shot("effects_8_avalanche_falling"));
                Add(0.5f, () => { Shot("effects_9_avalanche_hit"); Log($"effects: avalanche speed {Mult(lp)} (want 0.60)"); });
                Add(0.3f, () => ClearFx(lp));

                // Frozen Pole: the next finished task glues
                Add(0.3f, () => WinterCookies.DiagEat(CookieEffect.FrozenPole));
                Add(0.5f, () => {
                    var open = WinterCookies.OpenTasks(lp);
                    Log($"effects: pole, open tasks {open.Count}");
                    if (open.Count > 0) { try { lp.RpcCompleteTask(open[0].Id); } catch (Exception e) { Log("effects: complete task: " + e.Message); } }
                });
                Add(4.3f, () => Log($"effects: stuck {Has(lp, CookieEffect.BrainFreeze)} (want True), pole left {Has(lp, CookieEffect.FrozenPole)} (want False)"));
                Add(0.3f, () => Log($"effects: free again {!Has(lp, CookieEffect.BrainFreeze)} (want True)"));

                // Naughty List: the Krampus comes for the eater
                Add(0.6f, () => { ClearFx(lp); WinterCookies.DiagEat(CookieEffect.NaughtyList); });
                Add(4.5f, () => Log("effects: naughty list, krampus " + WinterKrampus.DiagState()));
                Add(7.5f, () => Shot("effects_10_naughty_hunt"));
                Add(0.5f, () => { Shot("effects_11_naughty_end"); Log($"effects: krampus {WinterKrampus.DiagState()}, sacked {WinterKrampus.Sacked} (want {lp.PlayerId})"); });
                Add(0.3f, () => { ClearFx(lp); ClearFx(d); WinterCookies.DiagForceRun = false; WinterKrampus.DiagNoRoll = false; });
            }

            Add(1.0f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag: all done"));
            Add(0f, () => Application.Quit());
        }

        private static DeadBody BodyOf(byte playerId) {
            foreach (var b in UnityEngine.Object.FindObjectsOfType<DeadBody>())
                if (b != null && b.ParentId == playerId) return b;
            return null;
        }
    }
}
