// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * Self test of the winter extras: UC_COLDCASE_DIAG=extras:<key>,<key> (snowmen, snowballs, footprints, boots,
 * krampus, effects = the eight winter-only cookie effects, newyear = the fireworks of WinterNewYear.cs, best with
 * Diagnostics.ForceMap = glacier). WinterCostumes' diag enters the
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
        private static Func<bool> until;                    // wait until this holds (or untilEnd passes)
        private static float untilEnd;
        private static float worst;                         // longest frame since a step set it to 0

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
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            if (at < 0f) { at = now + 8f; return; }
            if (walk != Vector2.zero) { try { lp.NetTransform.SnapTo((Vector2)lp.transform.position + walk * Time.deltaTime); } catch { } }
            if (now < at) return;
            if (until != null) {
                bool done = false;
                try { done = until(); } catch { done = true; }
                if (!done && now < untilEnd) return;
                if (!done) Log("wait timed out");
                until = null;
            }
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

            if (Keys.Contains("mistletoe")) {
                // no kills under the mistletoe (WinterMistletoe.cs)
                PlayerControl d = null, d2 = null;
                string Dead(PlayerControl p) => p == null ? "?" : (p.Data != null && p.Data.IsDead).ToString();
                Add(0.5f, () => {
                    try { WinterExtras.KrampusEvent.updateSelection(0); } catch { }
                    try { WinterMistletoe.Truce.updateSelection(1); } catch (Exception e) { Log("mistletoe option: " + e.Message); }
                    WinterMistletoe.DiagNoHost = true;
                    var ds = Dummies(lp);
                    if (ds.Count > 0) d = ds[0];
                    if (ds.Count > 1) d2 = ds[1];
                    lp.NetTransform.SnapTo(new Vector2(-1.2f, -0.9f));
                    if (d != null) d.NetTransform.SnapTo(new Vector2(0.9f, -0.9f));
                    WinterMistletoe.HostHangAt(new Vector2(0.9f, -0.9f));
                    Log($"mistletoe: dummies {ds.Count}, hangs {WinterMistletoe.Has}");
                });
                Add(0.25f, () => Shot("mistletoe_0_dropping"));
                Add(1.2f, () => Shot("mistletoe_1_hanging"));
                Add(0.3f, () => {
                    if (d == null) { Log("mistletoe: FAIL no dummy"); return; }
                    var r = TheOtherRoles.Helpers.checkMuderAttempt(lp, d);
                    Log($"mistletoe: check, target under it: {r} (want SuppressKill)");
                    var r2 = TheOtherRoles.Helpers.checkMurderAttemptAndKill(lp, d);
                    Log($"mistletoe: kill attempt, target under it: {r2} (want SuppressKill)");
                });
                Add(0.5f, () => { Shot("mistletoe_2_refused"); Log($"mistletoe: dummy dead {Dead(d)} (want False), refused {WinterMistletoe.Blocked} (want 2)"); });
                Add(0.3f, () => {
                    // the killer stands under it, the target outside
                    lp.NetTransform.SnapTo(new Vector2(0.9f, -0.6f));
                    if (d != null) d.NetTransform.SnapTo(new Vector2(3.2f, -0.6f));
                });
                Add(0.3f, () => { if (d != null) Log($"mistletoe: check, killer under it: {TheOtherRoles.Helpers.checkMuderAttempt(lp, d)} (want SuppressKill)"); });
                Add(0.3f, () => {
                    // both outside
                    lp.NetTransform.SnapTo(new Vector2(-3.0f, -0.6f));
                    if (d2 != null) d2.NetTransform.SnapTo(new Vector2(-2.2f, -0.6f));
                });
                Add(0.3f, () => {
                    if (d2 == null) { Log("mistletoe: FAIL no second dummy"); return; }
                    Log($"mistletoe: check, both outside: {TheOtherRoles.Helpers.checkMuderAttempt(lp, d2)} (want PerformKill)");
                    var r = TheOtherRoles.Helpers.checkMurderAttemptAndKill(lp, d2);
                    Log($"mistletoe: kill attempt, both outside: {r} (want PerformKill)");
                });
                Add(2.5f, () => { Shot("mistletoe_3_outside_kill"); Log($"mistletoe: second dummy dead {Dead(d2)} (TOR kill, not part of the mistletoe), guard heals {TorKillCheckGuard.Heals}"); });
                Vector2 old = default;
                Add(0.3f, () => { old = WinterMistletoe.Spot; WinterMistletoe.DiagNoHost = false; WinterMistletoe.HostHang(); });
                Add(0.2f, () => {
                    var s = WinterMistletoe.Spot;
                    Log(FormattableString.Invariant($"mistletoe: moved to {s.x:F1},{s.y:F1}, {Vector2.Distance(old, s):F1} away (want >= 5)"));
                    lp.NetTransform.SnapTo(s + new Vector2(-0.4f, -0.9f));
                });
                Add(2.6f, () => Shot("mistletoe_4_moved"));
                Add(0.3f, () => { try { WinterMistletoe.Truce.updateSelection(0); } catch { } });
                Add(0.5f, () => Log($"mistletoe: option off, hangs {WinterMistletoe.Has} (want False)"));
                float onAt = 0f;
                Add(0.3f, () => { onAt = Time.time; try { WinterMistletoe.Truce.updateSelection(1); } catch { } });
                // it hangs after 8 s of game time, and the hidden test game runs slower than real time: wait for it
                Add(0f, () => { until = () => WinterMistletoe.Has; untilEnd = Time.realtimeSinceStartup + 40f; });
                Add(0.2f, () => Log(FormattableString.Invariant($"mistletoe: option on again, hangs {WinterMistletoe.Has} (want True) after {Time.time - onAt:F1} game s")));
                Add(0.3f, () => { try { lp.CmdReportDeadBody(null); } catch (Exception e) { Log("mistletoe meeting: " + e.Message); } });
                Add(4.0f, () => { Log($"mistletoe: meeting {(MeetingHud.Instance != null)}, hangs {WinterMistletoe.Has} (want False)"); Shot("mistletoe_5_meeting"); });
            }

            if (Keys.Contains("tree")) {
                // the lobby Christmas tree (WinterTree.cs), here forced into the freeplay
                var at = new Vector2(0.2f, -1.4f);
                List<PlayerControl> ds = null;
                void Near(int from, int to) {
                    for (int i = from; i < to && i < ds.Count; i++) {
                        float a = i * 0.9f;
                        ds[i].NetTransform.SnapTo(at + new Vector2(Mathf.Cos(a) * 0.65f, Mathf.Sin(a) * 0.35f - 0.1f));
                    }
                }
                Add(0.5f, () => {
                    try { WinterExtras.KrampusEvent.updateSelection(0); } catch { }
                    ds = Dummies(lp);
                    for (int i = 0; i < ds.Count; i++) ds[i].NetTransform.SnapTo(new Vector2(-4.2f + i * 0.9f, 3.2f));
                    lp.NetTransform.SnapTo(at + new Vector2(-2.2f, 0.4f));
                    try { WinterTree.Tree.updateSelection(1); } catch (Exception e) { Log("tree option: " + e.Message); }
                    WinterTree.DiagAt = at;
                    WinterTree.DiagForce = true;
                    Log($"tree: dummies {ds.Count}");
                });
                Add(1.2f, () => { Shot("tree_0_bare"); Log($"tree: at {WinterTree.Where}, baubles {WinterTree.Hung} (want 0)"); });
                Add(0.2f, () => lp.NetTransform.SnapTo(at + new Vector2(-0.5f, 0.1f)));
                Add(2.0f, () => { Shot("tree_1_first"); Log($"tree: baubles {WinterTree.Hung} (want 1), complete {WinterTree.Complete} (want False)"); });
                Add(0.2f, () => Near(0, 3));
                Add(2.0f, () => { Shot("tree_2_some"); Log($"tree: baubles {WinterTree.Hung} (want {1 + Mathf.Min(3, ds.Count)}), complete {WinterTree.Complete} (want False)"); });
                Add(0.2f, () => { for (int i = 0; i < Mathf.Min(3, ds.Count); i++) ds[i].NetTransform.SnapTo(new Vector2(-4.2f + i * 0.9f, 3.2f)); Near(3, ds.Count); });
                Add(2.0f, () => { Log($"tree: baubles {WinterTree.Hung} (want {1 + ds.Count}), complete {WinterTree.Complete} (want True)"); });
                Add(0.2f, () => { for (int i = 3; i < ds.Count; i++) ds[i].NetTransform.SnapTo(new Vector2(-4.2f + i * 0.9f, 3.2f)); lp.NetTransform.SnapTo(at + new Vector2(-1.4f, 0.2f)); });
                Add(0.9f, () => Shot("tree_3_complete"));
                Add(0.5f, () => Shot("tree_4_sparkle"));
                Add(0.3f, () => { try { WinterTree.Tree.updateSelection(0); } catch { } });
                Add(0.5f, () => Log($"tree: option off, baubles {WinterTree.Hung} (want 0)"));
                Add(0.2f, () => WinterTree.DiagForce = false);
            }

            if (Keys.Contains("vents")) {
                // snowed-in vents (WinterSnowVents.cs)
                Vent u = null, v = null;
                string Use(Vent x) {
                    if (x == null) return "?";
                    try { x.CanUse(lp.Data, out bool can, out bool could); return $"{can}/{could}"; } catch (Exception e) { return "err " + e.Message; }
                }
                Add(0.5f, () => {
                    try { WinterExtras.KrampusEvent.updateSelection(0); } catch { }
                    try { WinterSnowVents.SnowedVents.updateSelection(1); } catch (Exception e) { Log("vents option: " + e.Message); }
                    WinterSnowVents.DiagNoHost = true;
                    try { RoleManager.Instance.SetRole(lp, AmongUs.GameOptions.RoleTypes.Impostor); } catch (Exception e) { Log("vents role: " + e.Message); }
                    float best = float.MaxValue;
                    foreach (var x in ShipStatus.Instance.AllVents) {
                        if (x == null || x.NearbyVents == null) continue;
                        bool hasNear = false;
                        foreach (var n in x.NearbyVents) if (n != null) hasNear = true;
                        if (!hasNear) continue;
                        float dd = Vector2.Distance(x.transform.position, lp.transform.position);
                        if (dd < best) { best = dd; u = x; }
                    }
                    if (u == null) { Log("vents: FAIL no vent"); return; }
                    foreach (var n in u.NearbyVents) if (n != null) { v = n; break; }
                    var ids = new List<int>();
                    foreach (var x in ShipStatus.Instance.AllVents) if (x != null && x.Id != u.Id) ids.Add(x.Id);
                    WinterSnowVents.HostSnow(ids);
                    Log($"vents: can vent {TheOtherRoles.Helpers.roleCanUseVents(lp)} (want True), open vent {u.Id}, snowed neighbour {v?.Id}, heaps {WinterSnowVents.Count}");
                });
                Add(0.4f, () => { if (v != null) lp.NetTransform.SnapTo((Vector2)v.transform.position + new Vector2(0.55f, 0.45f)); });
                Add(0.3f, () => { Log($"vents: use snowed vent {Use(v)} (want False/False), snowed {WinterSnowVents.IsSnowed(v)}"); Shot("vents_0_snowed"); });
                Add(1.6f, () => { Shot("vents_1_digging"); Log(FormattableString.Invariant($"vents: digging {WinterSnowVents.DigProgress:F1} s")); });
                // digging takes game time, which runs slower than real time in a hidden window: wait for the result
                Add(0f, () => { until = () => v == null || !WinterSnowVents.IsSnowed(v); untilEnd = Time.realtimeSinceStartup + 30f; });
                Add(2.4f, () => { Shot("vents_2_dug"); Log($"vents: snowed after digging {WinterSnowVents.IsSnowed(v)} (want False), dug {WinterSnowVents.Dug} (want 1), use {Use(v)} (want True/True)"); });
                Add(0.6f, () => { if (u != null) lp.NetTransform.SnapTo((Vector2)u.transform.position + new Vector2(0.25f, 0.3f)); });
                Add(0.3f, () => {
                    Log($"vents: use open vent {Use(u)} (want True/True)");
                    try { lp.MyPhysics.RpcEnterVent(u.Id); } catch (Exception e) { Log("vents enter: " + e.Message); }
                });
                Add(1.2f, () => {
                    try { u.SetButtons(true); } catch (Exception e) { Log("vents buttons: " + e.Message); }
                    int near = 0, snowed = 0;
                    foreach (var n in u.NearbyVents) if (n != null) { near++; if (WinterSnowVents.IsSnowed(n)) snowed++; }
                    Log($"vents: in vent {lp.inVent}, neighbours {near}, snowed {snowed}, arrows showing {WinterSnowVents.ArrowsShowing(u)} (want {near - snowed})");
                    Vent sn = null;
                    foreach (var n in u.NearbyVents) if (n != null && WinterSnowVents.IsSnowed(n)) { sn = n; break; }
                    if (sn != null) { bool moved = u.TryMoveToVent(sn, out string err); Log($"vents: move into snowed vent {moved} (want False)"); }
                    Log($"vents: use own vent from inside {Use(u)} (want True/True)");
                });
                Add(0.4f, () => Shot("vents_3_arrows"));
                Add(0.3f, () => { try { u.SetButtons(false); lp.MyPhysics.RpcExitVent(u.Id); } catch (Exception e) { Log("vents exit: " + e.Message); } });
                Add(1.5f, () => { try { WinterSnowVents.SnowedVents.updateSelection(0); } catch { } });
                Add(0.5f, () => Log($"vents: option off, heaps {WinterSnowVents.Count} (want 0)"));
                Add(0.3f, () => { try { WinterSnowVents.SnowedVents.updateSelection(1); } catch { } WinterSnowVents.HostSnow(null); });
                Add(0.3f, () => Log($"vents: share snowfall, heaps {WinterSnowVents.Count} of {ShipStatus.Instance.AllVents.Length} (want half)"));
                Add(0.2f, () => {
                    // look at a snowed vent other than the dug one
                    foreach (var x in ShipStatus.Instance.AllVents) if (x != null && WinterSnowVents.IsSnowed(x)) { lp.NetTransform.SnapTo((Vector2)x.transform.position + new Vector2(1.2f, -0.6f)); break; }
                });
                Add(1.8f, () => Shot("vents_4_share"));
            }

            // the view test of Unknown's Atlas (Diagnostics.MapShot) leaves the cameras open: nobody could walk, and they cover the picture
            Add(0.4f, () => { try { if (Minigame.Instance != null) { Minigame.Instance.ForceClose(); Log("closed an open minigame"); } } catch { } });

            if (Keys.Contains("newyear")) {
                Add(0.2f, () => {
                    // the three titles of WinterTitles.cs, through the real hook (Forgotten Fixes itself drops counts in freeplay)
                    int had = WinterTitles.Counted;
                    WinterTitles.SnowballHit(lp.PlayerId, true); WinterTitles.SnowballHit(lp.PlayerId, true); WinterTitles.CookieEaten(lp.PlayerId); WinterTitles.Sacked(lp.PlayerId);
                    Log($"titles: ready {WinterTitles.Ready}, counted {WinterTitles.Counted - had} at once (want 2, the two lobby hits follow)");
                });
                // the freeplay counts as a lobby first, then as a round on the map that stands (Glacier Lodge has open sky)
                void Until(Func<bool> cond, float max) => Add(0f, () => { until = cond; untilEnd = Time.realtimeSinceStartup + max; });
                int before = 0;
                bool glacier = CookieCabinets.MapKey() == "glacier";
                Add(0.5f, () => {
                    lp.NetTransform.SnapTo(new Vector2(-0.8f, 1.4f));
                    Log($"newyear: outside the two days: launched {WinterNewYear.Launched}, text '{WinterNewYear.Shown}' (want 0 and nothing unless it is New Year)");
                    WinterNewYear.DiagAt = lp.transform.position;
                    WinterNewYear.DiagLobby = true;
                    WinterNewYear.DiagClock(590);
                });
                Until(() => WinterNewYear.Launched > 0, 25f);
                Add(1.7f, () => Log(WinterNewYear.Launched > 0 ? "diag: OK newyear rocket now and then" : "diag: FAIL newyear rocket now and then"));
                Add(0.5f, () => Shot("newyear_0_lobby"));
                Add(0.2f, () => { before = WinterNewYear.Launched; WinterNewYear.DiagClock(9.4); });
                Add(2.0f, () => Shot("newyear_1_countdown"));
                Until(() => WinterNewYear.Seconds > -2.5 , 20f);
                Add(0.3f, () => { Shot("newyear_2_countdown"); Log($"newyear: text '{WinterNewYear.Shown}'"); });
                Until(() => WinterNewYear.Seconds > 0.3, 20f);
                Add(3.0f, () => { Log($"newyear: text '{WinterNewYear.Shown}'"); Shot("newyear_3_midnight"); worst = 0f; });
                Add(3.0f, () => Shot("newyear_4_midnight"));
                Add(0.7f, () => Shot("newyear_4b_midnight"));
                Add(0.2f, () => {
                    int n = WinterNewYear.Launched - before;
                    Log(FormattableString.Invariant($"newyear: {n} rockets since the countdown, refused {WinterNewYear.Refused}, longest frame {worst * 1000f:F0} ms"));
                    Log(n >= 5 ? "diag: OK newyear midnight" : "diag: FAIL newyear midnight");
                });
                Add(8f, () => { });
                Add(0.2f, () => Log(WinterNewYear.Shown == "" ? "diag: OK newyear greeting gone" : $"diag: FAIL newyear greeting gone ('{WinterNewYear.Shown}')"));
                if (glacier) {
                    Add(4f, () => { WinterNewYear.DiagLobby = false; lp.NetTransform.SnapTo(new Vector2(3.4f, -10.6f)); WinterNewYear.DiagClock(20); });
                    Add(0.2f, () => { before = WinterNewYear.Launched; WinterNewYear.DiagClock(-1); });
                    Add(5f, () => { });
                    Add(1.1f, () => Shot("newyear_5_map"));
                    Add(1.5f, () => { Shot("newyear_6_map"); int n = WinterNewYear.Launched - before; Log($"newyear: outside {n} rockets"); Log(n >= 3 ? "diag: OK newyear open sky" : "diag: FAIL newyear open sky"); });
                    Add(1.5f, () => { lp.NetTransform.SnapTo(new Vector2(-0.8f, 1.4f)); });
                    Add(0.1f, () => before = WinterNewYear.Launched);
                    Add(5f, () => Shot("newyear_7_indoors"));
                    Add(0.2f, () => Log(WinterNewYear.Launched == before ? "diag: OK newyear none under a roof" : $"diag: FAIL newyear none under a roof ({WinterNewYear.Launched - before})"));
                }
                Add(1f, () => { WinterNewYear.DiagLobby = true; WinterNewYear.DiagClock(5 * 86400); before = WinterNewYear.Launched; });
                Add(6f, () => { });
                Add(0.2f, () => {
                    Log(WinterNewYear.Launched == before ? "diag: OK newyear quiet on other days" : "diag: FAIL newyear quiet on other days");
                    WinterNewYear.DiagLobby = false;
                    WinterNewYear.DiagClockOff();
                });
            }

            if (Keys.Contains("blackice")) {
                // patches of black ice on any map (WinterBlackIce.cs)
                void Until(Func<bool> cond, float max) => Add(0f, () => { until = cond; untilEnd = Time.realtimeSinceStartup + max; });
                Vector2 a = default, b = default;
                float offGlide = 0f;
                Add(0.5f, () => {
                    try { WinterExtras.KrampusEvent.updateSelection(0); } catch { }
                    try { WinterBlackIce.Patches.updateSelection(1); } catch (Exception e) { Log("black ice option: " + e.Message); }
                    WinterBlackIce.DiagNoHost = true;
                    worst = 0f;
                    WinterBlackIce.HostPlace(new List<WinterBlackIce.Patch> { new WinterBlackIce.Patch { C = new Vector2(0.6f, -0.9f), Rx = 2.2f, Ry = 1.3f } });
                    lp.NetTransform.SnapTo(new Vector2(-4.2f, 1.6f));
                    Log($"blackice: placed {WinterBlackIce.Placed} (want 1), lies at z {(WinterBlackIce.All.Count > 0 ? WinterBlackIce.LieZ(WinterBlackIce.All[0]) : 0f):F4}");
                    Log("blackice: pictures at the patch:" + WinterBlackIce.DiagDump(new Vector2(0.6f, -0.9f)));
                    var fp = WinterBlackIce.All.Count > 0 ? WinterBlackIce.All[0] : default;
                    Log(FormattableString.Invariant($"blackice: fitted to {fp.Rx:F2}x{fp.Ry:F2} (asked 2.20x1.30), shrunk {WinterBlackIce.Shrunk}"));
                });
                // reference on the normal floor: push, let go, how far does one go on
                Add(1.0f, () => { a = lp.GetTruePosition(); WinterBlackIce.DiagPush = 1f; });
                Add(0.8f, () => { WinterBlackIce.DiagPush = 0f; b = lp.GetTruePosition(); });
                Add(1.0f, () => { offGlide = lp.GetTruePosition().x - b.x; Log(FormattableString.Invariant($"blackice: floor pushed {b.x - a.x:F2}, glided {offGlide:F2} after letting go (want about 0)")); });
                // the same on the ice
                Add(0.3f, () => {
                    // the left end of the (fitted) patch; the feet sit 0.3 below the transform
                    var q = WinterBlackIce.All.Count > 0 ? WinterBlackIce.All[0] : new WinterBlackIce.Patch { C = new Vector2(0.6f, -0.9f), Rx = 2.2f };
                    lp.NetTransform.SnapTo(q.C + new Vector2(-q.Rx * 0.8f, 0.3f));
                });
                Add(0.8f, () => { Shot("blackice_0_patch"); a = lp.GetTruePosition(); Log($"blackice: on ice {WinterBlackIce.OnIce(a)} (want True)"); WinterBlackIce.DiagPush = 1f; });
                Add(0.8f, () => { WinterBlackIce.DiagPush = 0f; b = lp.GetTruePosition(); Log(FormattableString.Invariant($"blackice: ice pushed {b.x - a.x:F2}, sliding {WinterBlackIce.OnNow}, v {WinterBlackIce.Speed.x:F2}")); });
                Add(0.5f, () => Shot("blackice_1_gliding"));
                Add(0.7f, () => {
                    float glide = lp.GetTruePosition().x - b.x;
                    Log(FormattableString.Invariant($"blackice: ice glided {glide:F2} after letting go (want > 0.3, floor {offGlide:F2}), now on ice {WinterBlackIce.OnIce(lp.GetTruePosition())}"));
                    Log(glide > 0.3f && Mathf.Abs(offGlide) < 0.1f ? "diag: OK black ice glide" : "diag: FAIL black ice glide");
                    Shot("blackice_2_after");
                });
                // option off: the host thaws them
                Add(0.3f, () => { WinterBlackIce.DiagNoHost = false; try { WinterBlackIce.Patches.updateSelection(0); } catch { } });
                Add(0.8f, () => { Log($"blackice: option off, patches {WinterBlackIce.Placed} (want 0)"); Log(WinterBlackIce.Placed == 0 ? "diag: OK black ice off" : "diag: FAIL black ice off"); });
                // option on: the host spreads them over the map by itself
                Add(0.3f, () => { try { WinterBlackIce.Patches.updateSelection(1); } catch { } });
                Until(() => WinterBlackIce.Placed > 0, 20f);
                Add(0.1f, () => worst = 0f);
                Add(0.3f, () => {
                    var all = WinterBlackIce.All;
                    float min = 999f;
                    for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) min = Mathf.Min(min, Vector2.Distance(all[i].C, all[j].C));
                    var sb = new System.Text.StringBuilder();
                    foreach (var q in all) sb.Append(FormattableString.Invariant($" ({q.C.x:F1},{q.C.y:F1} r {q.Rx:F1}x{q.Ry:F1})"));
                    Log(FormattableString.Invariant($"blackice: host placed {all.Count} (want 4), shrunk {WinterBlackIce.Shrunk}, dropped {WinterBlackIce.Dropped}, closest two {min:F1} apart (want >= 5):{sb}"));
                    Log(all.Count == 4 && min >= 5f ? "diag: OK black ice spread" : "diag: FAIL black ice spread");
                    if (all.Count > 0) lp.NetTransform.SnapTo(all[0].C + new Vector2(-0.4f, 0.3f));
                });
                Add(1.2f, () => { Shot("blackice_3_map_1"); Log(FormattableString.Invariant($"blackice: longest frame while the pictures were drawn {worst * 1000f:F0} ms")); });
                Add(0.3f, () => { var all = WinterBlackIce.All; if (all.Count > 1) lp.NetTransform.SnapTo(all[1].C + new Vector2(-0.4f, 0.3f)); });
                Add(1.2f, () => Shot("blackice_4_map_2"));
                Add(0.3f, () => { try { lp.CmdReportDeadBody(null); } catch (Exception e) { Log("blackice meeting: " + e.Message); } });
                Add(4.0f, () => {
                    Log($"blackice: meeting {(MeetingHud.Instance != null)}, patches {WinterBlackIce.Placed} (want 0)");
                    Log(MeetingHud.Instance != null && WinterBlackIce.Placed == 0 ? "diag: OK black ice meeting" : "diag: FAIL black ice meeting");
                    Shot("blackice_5_meeting");
                });
            }

            if (Keys.Contains("icefloor")) {
                // how the black ice looks: patches laid over furniture on purpose, then the host's own placement
                string map = (Environment.GetEnvironmentVariable("UC_COLDCASE_MAP") ?? "skeld").ToLowerInvariant();
                var forced = new List<WinterBlackIce.Patch>();
                void Photo(Func<int, bool> has, Func<int, WinterBlackIce.Patch> get, int i, string tag) {
                    Add(0.2f, () => { if (has(i)) { var q = get(i); lp.NetTransform.SnapTo(q.C + new Vector2(-q.Rx - 0.2f, 0.35f)); } });
                    Add(4.5f, () => { if (has(i)) Shot($"floor_{map}_{tag}_{i}"); });   // the camera needs a while to get there
                }
                Add(0.5f, () => {
                    try { WinterExtras.KrampusEvent.updateSelection(0); } catch { }
                    try { WinterBlackIce.Patches.updateSelection(1); } catch (Exception e) { Log("black ice option: " + e.Message); }
                    WinterBlackIce.DiagNoHost = true;
                    if (map == "skeld") {
                        forced.Add(new WinterBlackIce.Patch { C = new Vector2(0.6f, -0.9f), Rx = 2.2f, Ry = 1.3f });    // cafeteria benches
                        forced.Add(new WinterBlackIce.Patch { C = new Vector2(-2.9f, 1.6f), Rx = 2.0f, Ry = 1.3f });    // cafeteria table
                        forced.Add(new WinterBlackIce.Patch { C = new Vector2(-19.0f, -5.4f), Rx = 1.8f, Ry = 1.1f });  // left side
                    } else {
                        Vector2 me = lp.GetTruePosition();
                        var near = new List<Vector2>();
                        foreach (var c in ShipStatus.Instance.AllConsoles) if (c != null && Mathf.Abs(c.transform.position.x) < 200f) near.Add(c.transform.position);
                        near.Sort((a, b) => Vector2.Distance(a, me).CompareTo(Vector2.Distance(b, me)));
                        for (int i = 0; i < near.Count && forced.Count < 3; i++) {
                            bool apart = true;
                            foreach (var f in forced) if (Vector2.Distance(f.C, near[i]) < 4f) apart = false;
                            if (apart) forced.Add(new WinterBlackIce.Patch { C = near[i] + new Vector2(0f, -0.7f), Rx = 2.0f, Ry = 1.3f });
                        }
                    }
                    WinterBlackIce.DiagPlace(forced);
                    var sb = new System.Text.StringBuilder();
                    foreach (var q in forced) sb.Append(FormattableString.Invariant($" ({q.C.x:F1},{q.C.y:F1})"));
                    Log($"icefloor: {map}, forced patches{sb}");
                });
                for (int i = 0; i < 3; i++) Photo(k => k < forced.Count, k => forced[k], i, "forced");
                Add(0.3f, () => { WinterBlackIce.HostPlace(); Log($"icefloor: host placed {WinterBlackIce.Placed}"); Log($"icefloor: {WinterBlackIce.DiagOutside(map)}"); });
                for (int i = 0; i < 4; i++) Photo(k => k < WinterBlackIce.All.Count, k => WinterBlackIce.All[k], i, "host");
            }

            if (Keys.Contains("blizzard")) {
                // a blizzard on any map (WinterBlizzard.cs)
                void Until(Func<bool> cond, float max) => Add(0f, () => { until = cond; untilEnd = Time.realtimeSinceStartup + max; });
                float Radius() { try { return ShipStatus.Instance.CalculateLightRadius(lp.Data); } catch { return -1f; } }
                float r0 = 0f;
                Vector2 p0 = default;
                Add(0.5f, () => {
                    try { WinterExtras.KrampusEvent.updateSelection(0); } catch { }
                    try { WinterBlizzard.Storms.updateSelection(1); WinterBlizzard.Duration.updateSelection(0); } catch (Exception e) { Log("blizzard option: " + e.Message); }
                    WinterBlizzard.DiagNoHost = true;
                    lp.NetTransform.SnapTo(new Vector2(-1.2f, -0.9f));
                });
                Add(1.0f, () => { r0 = Radius(); Log(FormattableString.Invariant($"blizzard: calm radius {r0:F2}, duration {WinterExtras.Num(WinterBlizzard.Duration, -1f):F0}")); Shot("blizzard_0_calm"); });
                Add(0.4f, () => { WinterBlizzard.HostStorm(); Log($"blizzard: started {WinterBlizzard.Started} (want 1), active {WinterBlizzard.Active}"); });
                Add(0.6f, () => { Shot("blizzard_1_warning"); Log($"blizzard: hint '{CookieFx.HintShown}', strength {WinterBlizzard.Strength:F2} (want 0.00 in the warning)"); });
                Until(() => WinterBlizzard.Strength >= 0.999f, 25f);
                float g0 = 0f;
                Add(0.3f, () => {
                    float r1 = Radius();
                    Log(FormattableString.Invariant($"blizzard: full, strength {WinterBlizzard.Strength:F2}, radius {r1:F2} of {r0:F2} = {(r0 > 0f ? r1 / r0 : -1f):F2} (want 0.40)"));
                    if (r0 > 0f && Mathf.Abs(r1 / r0 - 0.4f) < 0.02f) Log("diag: OK blizzard vision"); else Log("diag: FAIL blizzard vision");
                    Shot("blizzard_2_full");
                    p0 = lp.GetTruePosition();
                    g0 = Time.time;
                });
                Add(1.0f, () => Shot("blizzard_3_drifting"));
                Add(1.0f, () => {
                    var d = lp.GetTruePosition() - p0;
                    float along = Vector2.Dot(d, WinterBlizzard.Wind), gs = Mathf.Max(0.01f, Time.time - g0);
                    // the hidden test game runs slower than real time: judge by game seconds
                    Log(FormattableString.Invariant($"blizzard: standing still drifted {d.magnitude:F2} in {gs:F2} game s = {along / gs:F2} per s along the wind {WinterBlizzard.Wind.x:F2},{WinterBlizzard.Wind.y:F2} (want about {WinterBlizzard.WindSpeed:F2})"));
                    Log(along / gs > 0.6f * WinterBlizzard.WindSpeed ? "diag: OK blizzard wind" : "diag: FAIL blizzard wind (check the photo for a wall)");
                });
                Until(() => !WinterBlizzard.Active, 60f);
                Add(1.0f, () => {
                    float r2 = Radius();
                    Log(FormattableString.Invariant($"blizzard: over, active {WinterBlizzard.Active} (want False), radius {r2:F2} (want {r0:F2})"));
                    Log(!WinterBlizzard.Active && Mathf.Abs(r2 - r0) < 0.01f ? "diag: OK blizzard over" : "diag: FAIL blizzard over");
                    Shot("blizzard_4_over");
                });
                // the host rolls by itself (the roll forced to 3 s instead of 25 to 60 s)
                Add(0.3f, () => { WinterBlizzard.DiagPlanIn = 3f; WinterBlizzard.DiagNoHost = false; });
                Until(() => WinterBlizzard.Started >= 2, 40f);
                Add(0.3f, () => Log(WinterBlizzard.Started >= 2 ? "diag: OK blizzard host roll" : "diag: FAIL blizzard host roll"));
                // a meeting ends it on the spot
                Until(() => WinterBlizzard.Strength >= 0.5f, 25f);
                Add(0.3f, () => { Log($"blizzard: second storm, strength {WinterBlizzard.Strength:F2}"); try { lp.CmdReportDeadBody(null); } catch (Exception e) { Log("blizzard meeting: " + e.Message); } });
                Add(5.0f, () => {
                    Log($"blizzard: meeting {(MeetingHud.Instance != null)}, active {WinterBlizzard.Active} (want False), strength {WinterBlizzard.Strength:F2} (want 0.00)");
                    Log(MeetingHud.Instance != null && !WinterBlizzard.Active ? "diag: OK blizzard meeting" : "diag: FAIL blizzard meeting");
                    Shot("blizzard_5_meeting");
                });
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
