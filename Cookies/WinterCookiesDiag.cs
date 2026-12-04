// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * Self test of Christmas Cookies (only with the environment variable UC_COLDCASE_DIAG=cookie).
 *
 * Needs a freeplay round that starts on its own (Unknown's Atlas ForceMap = vanilla:Skeld). Then: cookies are
 * scattered, the player walks up to one and eats it with the Use button, all twelve kinds are laid out for a
 * picture, and every effect is forced once with log lines (speed measured by walking, vision radius, shield
 * results, task counts, emergencies) and screenshots of the visible ones into <game>\UCShots\cookie\.
 * Ends with "[ColdCase/Cookies] diag: all done" and quits. Nothing here runs without the variable.
 *
 * UC_COLDCASE_DIAG=cabinets: the cabinets on the own maps (Atlas ForceMap = museum, villa ...; on Skeld the
 * cookies have to stay on the floor). Placement log, an overview, SEARCH on the button, progress, an empty and a
 * full cabinet, break-offs (moving, letting go), host refusals, the redistribution after a meeting and the Midnight
 * Bonbon from a cabinet. Screenshots into <game>\UCShots\cabinets\.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using UnityEngine;
using TheOtherRoles;

namespace UnknownsColdCase {
    internal static class WinterCookiesDiag {
        private static readonly string Mode = Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG") ?? "";
        internal static readonly bool Cabinets = Mode == "cabinets";
        internal static readonly bool On = Mode == "cookie" || Cabinets;
        private const string P = WinterCookies.LogPrefix + " diag:";

        private static List<(float wait, Action act)> steps;
        private static int step;
        private static float at = -1f, roundSeen = -1f;
        private static string dir;
        private static float walk;

        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo($"{P} {s}");

        // The cookie test enters freeplay on its own (Atlas only does that together with its TaskTest setting).
        // The cabinet test needs an Atlas map and keeps using Atlas' ForceMap + TaskTest.
        [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
        static class EnterFreeplayPatch {
            static bool fired;
            static void Postfix(MainMenuManager __instance) {
                if (Mode != "cookie" || fired) return;
                fired = true;
                __instance.StartCoroutine(EnterFreeplay().WrapToIl2Cpp());
            }
        }

        private static System.Collections.IEnumerator EnterFreeplay() {
            Log("waiting for the login ...");
            float t0 = Time.time;
            while (true) {
                bool ok = false;
                try { ok = EOSManager.Instance != null && EOSManager.Instance.HasFinishedLoginFlow(); } catch { }
                if (ok) break;
                if (Time.time - t0 > 90f) { Log("login timeout"); yield break; }
                yield return null;
            }
            try {
                var popover = UnityEngine.Object.FindObjectOfType<FreeplayPopover>(true);
                for (var t = popover.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                popover.Show();
                popover.PlayMap(MapNames.Skeld);
                Log("freeplay on the Skeld started");
            } catch (Exception e) { Log($"freeplay failed: {e.Message}"); }
        }

        internal static void DriveWalk(PlayerPhysics ph) {
            if (!On || walk == 0f || ph.body == null) return;
            ph.body.velocity = new Vector2(walk * ph.TrueSpeed, 0f);
        }

        internal static void Tick() {
            if (!On) return;
            try {
                var lp = PlayerControl.LocalPlayer;
                bool round = ShipStatus.Instance != null && lp != null && AmongUsClient.Instance != null
                    && AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay;
                if (!round) return;
                if (steps == null) {
                    if (roundSeen < 0f) roundSeen = Time.time;
                    if (Time.time - roundSeen < 4f) return;
                    Build(lp);
                    step = 0;
                    at = Time.time + steps[0].wait;
                }
                while (step < steps.Count && Time.time >= at) {
                    try { steps[step].act(); } catch (Exception e) { Log($"step {step} failed: {e}"); }
                    step++;
                    if (step < steps.Count) at = Time.time + steps[step].wait;
                }
            } catch (Exception e) { Log($"tick failed: {e.Message}"); }
        }

        private static void Shot(string name) {
            try { ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png")); } catch (Exception e) { Log($"shot {name}: {e.Message}"); }
        }

        private static void ClearLocal() {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null) return;
            foreach (var a in WinterCookies.List(lp.PlayerId).ToList()) WinterCookies.End(a, "diag");
        }

        private static float Radius(PlayerControl lp) {
            try { return ShipStatus.Instance.CalculateLightRadius(lp.Data); } catch { return -1f; }
        }

        private static PlayerControl Dummy(PlayerControl lp) =>
            PlayerControl.AllPlayerControls.ToArray().FirstOrDefault(p => p != null && p != lp && WinterCookies.IsAlive(p));

        private static int PoisonCount() => WinterCookies.cookies.Count(c => c.Kind == WinterCookies.PoisonKind);

        private static string Snake(string n) => new string(n.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        private static string J(string s) {
            if (s == null) return "null";
            var sb = new System.Text.StringBuilder("\"");
            foreach (char ch in s) {
                if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch);
                else if (ch == '\n') sb.Append("\\n");
                else if (ch < 32) sb.Append(' ');
                else sb.Append(ch);
            }
            return sb.Append('"').ToString();
        }

        private static string Category(CookieEffect fx) {
            var c = CookieFx.Tint(fx);
            if (c.g > 0.9f && c.r < 0.7f) return "good";
            if (c.r > 0.9f && c.g < 0.6f) return "bad";
            return "odd";
        }

        private static void ExportKinds() {
            try {
                var kd = Path.Combine(dir, "kinds");
                Directory.CreateDirectory(kd);
                for (int k = 0; k <= WinterCookies.KindCount; k++) {
                    // the delivered picture as it is embedded; the DXT texture has no CPU copy to encode
                    var png = CookieFx.ReadCookieRes(CookieFx.KindFile(k)) ?? ImageConversion.EncodeToPNG(CookieFx.KindTexture(k)).ToArray();
                    File.WriteAllBytes(Path.Combine(kd, Snake(WinterCookies.KindNames[k]) + ".png"), png);
                }
                var sb = new System.Text.StringBuilder();
                sb.Append("{\n  \"note\": \"texts as shown on the eater's card; 'until the next meeting' follows the menu setting (here 1 meeting)\",\n  \"effects\": [\n");
                for (int i = 0; i < (int)CookieEffect.Count; i++) {
                    var fx = (CookieEffect)i;
                    string Txt(bool imp, bool de) { WinterCookies.LangOverride = de; try { return CookieFx.Line(fx, imp, byte.MaxValue); } finally { WinterCookies.LangOverride = null; } }
                    string ce = Txt(false, false), cd = Txt(false, true), ie = Txt(true, false), idd = Txt(true, true);
                    sb.Append($"    {{ \"id\": {i}, \"key\": {J(fx.ToString())}, \"name\": {J(CookieFx.Name(fx))}, \"category\": {J(Category(fx))}, "
                        + $"\"crew\": {{ \"en\": {J(ce)}, \"de\": {J(cd)} }}, \"impostor\": {(ie == ce && idd == cd ? "null" : $"{{ \"en\": {J(ie)}, \"de\": {J(idd)} }}")} }},\n");
                }
                sb.Append($"    {{ \"id\": {WinterCookies.FxPoison}, \"key\": \"MidnightBonbon\", \"name\": \"Burnt Cookie\", \"category\": \"deadly\", "
                    + $"\"crew\": {{ \"en\": {J(CookieFx.PoisonLine(false))}, \"de\": {J(CookieFx.PoisonLine(true))} }}, \"impostor\": null }}\n  ],\n  \"kinds\": [\n");
                for (int k = 0; k <= WinterCookies.KindCount; k++)
                    sb.Append($"    {{ \"id\": {k}, \"name\": {J(WinterCookies.KindNames[k])}, \"file\": {J(Snake(WinterCookies.KindNames[k]) + ".png")}, \"fixed\": {(k == WinterCookies.PoisonKind ? "true" : "false")}, \"effect\": {(k == WinterCookies.PoisonKind ? "\"deadly\"" : "\"drawn each round\"")} }}{(k < WinterCookies.KindCount ? "," : "")}\n");
                sb.Append("  ]\n}\n");
                File.WriteAllText(Path.Combine(kd, "effects.json"), sb.ToString(), new System.Text.UTF8Encoding(false));
                Log($"exported {WinterCookies.KindCount + 1} kind drawings and effects.json to {kd}");
            } catch (Exception e) { Log($"export failed: {e}"); }
        }

        private static void Build(PlayerControl lp) {
            if (Cabinets) { BuildCabinets(lp); return; }
            dir = Path.Combine(BepInEx.Paths.GameRootPath, "UCShots", "cookie");
            Directory.CreateDirectory(dir);
            var s = new List<(float, Action)>();
            void Add(float w, Action a) => s.Add((w, a));
            Vector2 home = lp.GetTruePosition();
            float x0 = 0f;

            // the drawings of all 13 kinds as PNG plus every card text as JSON (for the docs)
            Add(0f, () => ExportKinds());
            // the menu: open, flip a few switches, check that a round only uses what is on
            Add(0.2f, () => { Log($"menu: rules {CookieSettings.Current}, can edit {CookieSettings.CanEdit()}"); CookieMenu.Open(); });
            Add(0.8f, () => { Log($"menu open {CookieMenu.IsOpen}"); Shot("menu_open"); });
            Add(0.2f, () => {
                var r = CookieSettings.Current;
                r.Enabled = true;
                r.Count = 9;
                r.Kinds = (1u << 0) | (1u << 4) | (1u << 10);
                r.Effects = (1UL << (int)CookieEffect.SugarRush) | (1UL << (int)CookieEffect.NightOwl);
                r.Bag = r.Trick = r.Shock = false;          // the first part checks the 20.10. behaviour; Batch2 below turns them on
                CookieSettings.Changed();
                CookieMenu.RefreshIfOpen();
                Log($"menu changed: {CookieSettings.Current}");
            });
            Add(0.6f, () => Shot("menu_changed"));
            Add(0.2f, () => {
                CookieMenu.Close();
                WinterCookies.HostSpawn();
                var r = CookieSettings.Current;
                var normal = WinterCookies.cookies.Where(c => c.Kind != WinterCookies.PoisonKind).ToList();
                bool kindsOk = normal.All(c => (r.Kinds & (1u << c.Kind)) != 0);
                bool fxOk = normal.All(c => (r.Effects & (1UL << (int)WinterCookies.EffectOf(c.Kind))) != 0);
                Log($"rules check: {normal.Count} cookies (want 9) + {PoisonCount()} deadly (want 1), kinds only active {kindsOk}, effects only active {fxOk}: "
                    + string.Join(" ", normal.Select(c => WinterCookies.KindNames[c.Kind] + "=" + WinterCookies.EffectOf(c.Kind))));
                r.Kinds = CookieSettings.AllKinds;
                r.Effects = CookieSettings.AllEffects;
                r.Count = 6;
                CookieSettings.Changed();
                WinterCookies.cookies.Clear();
                CookieFx.RebuildCookies();
            });
            Add(0.3f, () => {
                Log($"start, host {WinterCookies.AmHost()}, players {PlayerControl.AllPlayerControls.Count}, map {ShipStatus.Instance.name}");
                WinterCookies.HostSpawn();
                Log($"spawned {WinterCookies.cookies.Count} cookies, part {WinterCookies.phase}, deadly {PoisonCount()}");
            });
            // walk up to the first cookie, the Use button should offer EAT
            Add(1.0f, () => {
                var c = WinterCookies.cookies.FirstOrDefault(k => k.Kind != WinterCookies.PoisonKind);
                if (c != null) lp.NetTransform.SnapTo(c.Pos + new Vector2(0.45f, 0.05f));
            });
            Add(1.2f, () => { Log($"near cookie: use button owned {CookieUse.Owned}, label '{CookieUse.Label}'"); Shot("cookie_near"); });
            Add(0.1f, () => { CookieUse.OnClick(); Log($"after click: eaten {WinterCookies.cookies.Count(c => c.Eaten)}, state {WinterCookies.DiagState()}"); });
            Add(0.5f, () => Shot("cookie_card"));
            // all twelve kinds in a row, for the picture
            Add(0.3f, () => {
                lp.NetTransform.SnapTo(home);
                ClearLocal();
            });
            Add(0.6f, () => {
                var pos = lp.GetTruePosition();
                WinterCookies.cookies.Clear();
                for (int k = 0; k <= WinterCookies.KindCount; k++)
                    WinterCookies.cookies.Add(new WinterCookies.Cookie { Index = (byte)(100 + k), Kind = (byte)k,
                        Pos = k == WinterCookies.PoisonKind ? pos + new Vector2(3.2f, 0.1f) : pos + new Vector2(-2.2f + (k % 6) * 0.88f, (k < 6 ? 1.1f : -0.9f)) });
                CookieFx.RebuildCookies();
            });
            Add(0.8f, () => Shot("cookie_kinds"));
            Add(0.1f, () => { WinterCookies.cookies.Clear(); CookieFx.RebuildCookies(); });

            // speed: one second of walking without and with Sugar Rush
            Add(0.3f, () => { x0 = lp.transform.position.x; walk = 1f; });
            Add(1.0f, () => { walk = 0f; Log(FormattableString.Invariant($"walk plain: {lp.transform.position.x - x0:F2}")); });
            Add(0.4f, () => { WinterCookies.DiagEat(CookieEffect.SugarRush); x0 = lp.transform.position.x; walk = -1f; });
            Add(1.0f, () => { walk = 0f; Log(FormattableString.Invariant($"walk sugar rush: {x0 - lp.transform.position.x:F2}, mult {WinterCookies.SpeedMult(lp.PlayerId):F2}")); ClearLocal(); });
            Add(0.2f, () => { foreach (var fx in new[] { CookieEffect.CinnamonStick, CookieEffect.Fruitcake, CookieEffect.StaleStollen, CookieEffect.Brittle, CookieEffect.Nausea, CookieEffect.ShrinkSherbet, CookieEffect.BigBite }) { WinterCookies.DiagEat(fx); Log(FormattableString.Invariant($"speed {fx}: {WinterCookies.SpeedMult(lp.PlayerId):F3}")); ClearLocal(); } });

            // vision
            Add(0.3f, () => {
                float b = Radius(lp);
                foreach (var fx in new[] { CookieEffect.NightOwl, CookieEffect.FogFudge, CookieEffect.Brittle, CookieEffect.LightsOut }) {
                    WinterCookies.DiagEat(fx);
                    Log(FormattableString.Invariant($"vision {fx}: {Radius(lp):F2} (base {b:F2})"));
                    ClearLocal();
                }
            });

            // shields
            Add(0.3f, () => {
                var d = Dummy(lp);
                if (d == null) { Log("no dummy for the shield test"); return; }
                WinterCookies.DiagEat(CookieEffect.IronTaffy);
                var r1 = Helpers.checkMuderAttempt(d, lp);
                var r2 = Helpers.checkMuderAttempt(d, lp);
                Log($"iron taffy (crew): first {r1}, second {r2}");
                WinterCookies.DiagEat(CookieEffect.StaleStollen);
                var r3 = Helpers.checkMuderAttempt(d, lp);
                var r4 = Helpers.checkMuderAttempt(d, lp);
                Log($"hard cookie: first {r3}, second {r4}, state {WinterCookies.DiagState()}");
                ClearLocal();
            });
            Add(0.6f, () => Shot("cookie_shield_card"));

            // Butterfingers: a console of one of my tasks
            Add(0.3f, () => {
                try {
                    Console con = null;
                    foreach (var c in UnityEngine.Object.FindObjectsOfType<Console>()) {
                        var t = c.FindTask(lp);
                        if (t != null && t.TryCast<NormalPlayerTask>() != null) { con = c; break; }
                    }
                    if (con == null) { Log("butterfingers: no task console found"); return; }
                    var pos = lp.transform.position;
                    lp.NetTransform.SnapTo(con.transform.position);
                    con.CanUse(lp.Data, out bool u1, out bool c1);
                    WinterCookies.DiagEat(CookieEffect.Butterfingers);
                    con.CanUse(lp.Data, out bool u2, out bool c2);
                    Log($"butterfingers: console {con.name} before canUse {u1}/couldUse {c1}, after {u2}/{c2}");
                    ClearLocal();
                    lp.NetTransform.SnapTo(home);
                } catch (Exception e) { Log($"butterfingers failed: {e.Message}"); }
            });

            // tasks and emergencies
            int open0 = 0;
            Add(0.5f, () => { open0 = WinterCookies.OpenTasks(lp).Count; Log($"tasks open {open0} of {lp.myTasks.Count}"); WinterCookies.DiagEat(CookieEffect.ShortcutCaramel); });
            Add(0.6f, () => { Log($"after shortcut caramel: open {WinterCookies.OpenTasks(lp).Count}"); WinterCookies.DiagEat(CookieEffect.PrizeInside); });
            Add(0.6f, () => { Log($"after prize inside: open {WinterCookies.OpenTasks(lp).Count}, steps {string.Join(",", WinterCookies.OpenTasks(lp).Select(t => t.TaskStep + "/" + t.MaxStep))}"); WinterCookies.DiagEat(CookieEffect.ExtraChore); });
            Add(2.0f, () => { Log($"after extra chore: tasks {lp.myTasks.Count}, data {lp.Data.Tasks.Count}, open {WinterCookies.OpenTasks(lp).Count}"); });
            Add(0.3f, () => {
                int e0 = lp.RemainingEmergencies;
                WinterCookies.DiagEat(CookieEffect.LuckyLolly);
                int e1 = lp.RemainingEmergencies;
                WinterCookies.DiagEat(CookieEffect.Gobstopper);
                int e2 = lp.RemainingEmergencies;
                Log($"emergencies: start {e0}, lucky lolly {e1}, gobstopper {e2}");
            });
            Add(0.2f, () => { WinterCookies.DiagMeeting(); Log($"after a meeting: emergencies {lp.RemainingEmergencies}, state '{WinterCookies.DiagState()}'"); });
            Add(1.0f, () => Log($"respawned after the meeting: part {WinterCookies.phase}, {WinterCookies.cookies.Count} cookies, deadly {PoisonCount()}"));
            // a dummy eats the Burnt Cookie: dead, body on the spot
            PlayerControl victim = null;
            Vector2 victimAt = default;
            Add(0.3f, () => {
                var c = WinterCookies.cookies.FirstOrDefault(k => k.Kind == WinterCookies.PoisonKind && !k.Eaten);
                victim = PlayerControl.AllPlayerControls.ToArray().LastOrDefault(p => p != null && p != lp && WinterCookies.IsAlive(p));
                if (c == null || victim == null) { Log($"poison test: cookie {c != null}, dummy {victim != null}"); return; }
                victimAt = c.Pos;
                victim.NetTransform.SnapTo(c.Pos);
                lp.NetTransform.SnapTo(c.Pos + new Vector2(1.4f, 0.2f));
            });
            Add(0.6f, () => {
                var c = WinterCookies.cookies.FirstOrDefault(k => k.Kind == WinterCookies.PoisonKind && !k.Eaten);
                if (c == null || victim == null) return;
                Shot("poison_before");
                WinterCookies.HostPoison(victim, WinterCookies.phase, c.Index);
            });
            Add(1.2f, () => {
                if (victim == null) return;
                var body = UnityEngine.Object.FindObjectsOfType<DeadBody>().FirstOrDefault(b => b != null && b.ParentId == victim.PlayerId);
                Log(FormattableString.Invariant($"poison test: dummy dead {victim.Data.IsDead}, body {(body != null ? $"at {body.transform.position.x:F1},{body.transform.position.y:F1} (ate at {victimAt.x:F1},{victimAt.y:F1})" : "missing")}, cookie eaten {WinterCookies.cookies.Count(k => k.Kind == WinterCookies.PoisonKind && k.Eaten)}"));
                Shot("poison_body");
            });
            // who names the cause (2026-10-26): Medium, the ghost kill feed (UTS) and the round export (TrackerExport)
            Add(0.3f, () => {
                if (victim == null) return;
                Log($"death cause: '{WinterDeathCause.Of(victim.PlayerId)}'");
                var dp = ((AccessTools.Field(AccessTools.TypeByName("TheOtherRoles.GameHistory"), "deadPlayers")?.GetValue(null) as System.Collections.Generic.List<DeadPlayer>) ?? new List<DeadPlayer>()).LastOrDefault(d => d?.player != null && d.player.PlayerId == victim.PlayerId);
                if (dp == null) { Log("death cause: no TOR death entry"); return; }
                var keep = global::TheOtherRoles.Medium.target;
                try {
                    global::TheOtherRoles.Medium.target = dp;
                    for (int i = 0; i < 3; i++)
                        Log("medium: " + global::TheOtherRoles.Medium.getInfo(dp.player, dp.killerIfExisting, dp.deathReason).Replace("\n", " | "));
                } catch (Exception e) { Log($"medium failed: {e.Message}"); }
                finally { global::TheOtherRoles.Medium.target = keep; }
                try {
                    var describe = AccessTools.Method(AccessTools.TypeByName("UsefulTORStuff.GhostKillFeed"), "Describe");
                    Log("kill feed: " + (describe?.Invoke(null, new object[] { dp, true }) ?? "(UTS missing)"));
                } catch (Exception e) { Log($"kill feed failed: {e.InnerException?.Message ?? e.Message}"); }
                try {
                    var list = AccessTools.Field(AccessTools.TypeByName("TrackerExportPlugin.TrackerExportPluginMain"), "DeadPlayers")?.GetValue(null) as System.Collections.IEnumerable
                               ?? AccessTools.Property(AccessTools.TypeByName("TrackerExportPlugin.TrackerExportPluginMain"), "DeadPlayers")?.GetValue(null) as System.Collections.IEnumerable;
                    if (list == null) { Log("tracker export: (missing)"); return; }
                    foreach (var d in list) {
                        var t = d.GetType();
                        if ((t.GetProperty("Player")?.GetValue(d) as string) != victim.Data.PlayerName) continue;
                        Log($"tracker export: killer '{t.GetProperty("Killer")?.GetValue(d)}', reason '{t.GetProperty("DeathReason")?.GetValue(d)}'");
                    }
                } catch (Exception e) { Log($"tracker export failed: {e.Message}"); }
            });

            // the effects with a picture
            void Visual(CookieEffect fx, float wait, string shot, float shot2 = -1f) {
                Add(0.4f, () => { ClearLocal(); WinterCookies.DiagEat(fx); Log($"{fx}: state {WinterCookies.DiagState()}"); });
                Add(wait, () => Shot(shot));
                if (shot2 > 0f) Add(shot2, () => Shot(shot + "_b"));
            }
            Add(0.2f, () => { lp.NetTransform.SnapTo(home); var d = Dummy(lp); if (d != null) d.NetTransform.SnapTo(home + new Vector2(1.3f, 0f)); });
            Visual(CookieEffect.Glowing, 0.8f, "fx_glowing");
            Visual(CookieEffect.CrowCompany, 0.8f, "fx_crows", 0.35f);
            Visual(CookieEffect.EchoDrop, 0.6f, "fx_echo");
            Visual(CookieEffect.Jinkies, 0.8f, "fx_jinkies");
            Visual(CookieEffect.Nausea, 1.3f, "fx_nausea");
            Visual(CookieEffect.LightsOut, 1.2f, "fx_lightsout");
            Visual(CookieEffect.FogFudge, 1.2f, "fx_fog");
            Visual(CookieEffect.NothingQ, 2.6f, "fx_nothing", 0.5f);
            Add(0.1f, () => Log($"nothing? task line: {CookieFx.FakeTaskLine()}"));
            Visual(CookieEffect.SwapSweet, 0.8f, "fx_swap");
            Visual(CookieEffect.ShrinkSherbet, 0.6f, "fx_shrink");
            Add(0.1f, () => Log(FormattableString.Invariant($"shrink scale {lp.transform.localScale.x:F3}")));
            Visual(CookieEffect.BigBite, 0.6f, "fx_bigbite");
            Add(0.1f, () => Log(FormattableString.Invariant($"big bite scale {lp.transform.localScale.x:F3}")));
            Add(0.3f, () => { ClearLocal(); Log(FormattableString.Invariant($"size back {lp.transform.localScale.x:F3}")); WinterCookies.DiagEat(CookieEffect.Earmuffs); Log(FormattableString.Invariant($"earmuffs: listener volume {AudioListener.volume:F2}")); });
            Add(0.3f, () => { ClearLocal(); Log(FormattableString.Invariant($"earmuffs over: listener volume {AudioListener.volume:F2}")); WinterCookies.DiagEat(CookieEffect.Hiccups); });
            Add(1.6f, () => { ClearLocal(); });
            // Guiding Mint: nothing to find, then a body
            Visual(CookieEffect.GuidingMint, 0.6f, "fx_mint_none");
            Add(0.3f, () => {
                var d = Dummy(lp);
                if (d == null) return;
                d.NetTransform.SnapTo(home + new Vector2(-7f, -1f));
            });
            Add(0.4f, () => { var d = Dummy(lp); if (d != null) d.MurderPlayer(d, MurderResultFlags.Succeeded); });
            Visual(CookieEffect.GuidingMint, 0.8f, "fx_mint_body");
            // Regurgitate, Volatile Starlight
            Add(0.4f, () => {
                ClearLocal();
                WinterCookies.DiagEat(CookieEffect.NightOwl);
                string before = WinterCookies.DiagState();
                WinterCookies.DiagEat(CookieEffect.Regurgitate);
                Log($"regurgitate: before '{before}', after '{WinterCookies.DiagState()}'");
            });
            Add(0.6f, () => Shot("fx_regurgitate"));
            Add(0.3f, () => { ClearLocal(); WinterCookies.DiagEat(CookieEffect.VolatileStarlight); Log($"volatile: state '{WinterCookies.DiagState()}'"); });
            Add(0.6f, () => Shot("fx_volatile"));
            // a whole-round effect ends with the meeting, a dead eater loses his effects
            Add(0.3f, () => {
                ClearLocal();
                WinterCookies.DiagEat(CookieEffect.CinnamonStick);
                WinterCookies.DiagEat(CookieEffect.FogFudge);
                Log($"before meeting: '{WinterCookies.DiagState()}'");
                WinterCookies.DiagMeeting();
                Log($"after meeting: '{WinterCookies.DiagState()}'");
                var d = Dummy(lp);
                if (d != null) {
                    WinterCookies.DiagEatAs(d, CookieEffect.CrowCompany);
                    Log($"dummy ate: '{WinterCookies.DiagState()}'");
                    d.MurderPlayer(d, MurderResultFlags.Succeeded);
                }
            });
            Add(0.5f, () => Log($"after the dummy died: '{WinterCookies.DiagState()}'"));
            Batch2(lp, Add);
            // the real path once more: walk to a fresh cookie and press E-equivalent
            Add(0.3f, () => {
                var c = WinterCookies.cookies.FirstOrDefault(k => !k.Eaten);
                if (c != null) lp.NetTransform.SnapTo(c.Pos + new Vector2(-0.4f, 0f));
            });
            Add(1.0f, () => { CookieUse.OnClick(); Log($"second cookie: state '{WinterCookies.DiagState()}'"); });
            Add(0.6f, () => Shot("cookie_card2"));
            // last: the local player eats the Burnt Cookie and reads the card as a ghost
            Add(0.5f, () => {
                WinterCookies.DiagMeeting();
            });
            Add(1.0f, () => {
                var c = WinterCookies.cookies.FirstOrDefault(k => k.Kind == WinterCookies.PoisonKind && !k.Eaten);
                Log($"last spawn: deadly {PoisonCount()}");
                if (c == null) return;
                lp.NetTransform.SnapTo(c.Pos + new Vector2(0.4f, 0f));
            });
            Add(0.8f, () => { Log($"near the bonbon: use button owned {CookieUse.Owned}"); CookieUse.OnClick(); });
            Add(0.8f, () => { Log($"local ate the bonbon: dead {lp.Data.IsDead}"); Shot("poison_self_card"); });
            Add(1.0f, () => Log("all done"));
            Add(0.5f, () => Application.Quit());
            steps = s;
        }

        // ================================================================ 2026-10-21: bag, Trick Cookie, Sugar Shock, new effects
        private static void Batch2(PlayerControl lp, Action<float, Action> Add) {
            Vector2 home = Vector2.zero;
            WinterCookies.Cookie A = null, B = null, C = null;
            float x0 = 0f;
            int bag0 = 0;
            WinterCookies.Cookie Fresh(params WinterCookies.Cookie[] not) =>
                WinterCookies.cookies.Where(k => !k.Eaten && k.Kind != WinterCookies.PoisonKind && k.Cab == CookieCabinets.None && !not.Contains(k))
                    .OrderBy(k => Vector2.Distance(k.Pos, lp.GetTruePosition())).FirstOrDefault();
            byte me = lp.PlayerId;

            Add(0.3f, () => {
                ClearLocal();
                var r = CookieSettings.Current;
                r.Bag = r.Trick = r.Shock = true;
                CookieSettings.Changed();
                WinterCookies.DiagMeeting();        // fresh cookies, the eat counter starts at 0
                home = lp.GetTruePosition();
                Log($"batch2: rules {CookieSettings.Current}");
            });
            // ---- the bag ----
            Add(1.0f, () => { A = Fresh(); if (A != null) lp.NetTransform.SnapTo(A.Pos + new Vector2(0.45f, 0.05f)); });
            Add(1.0f, () => {
                string why = "";
                try {
                    var ub = HudManager.Instance.UseButton;
                    why = FormattableString.Invariant($"canMove {lp.CanMove}, inVent {lp.inVent}, minigame {Minigame.Instance != null}, useTarget {(ub.currentTarget != null ? ub.currentTarget.ToString() : "none")}, dist {(A != null ? Vector2.Distance(lp.GetTruePosition(), A.Pos) : -1f):F2}, atlasUse {CookieCabinets.AtlasOwnsUse()}, alive {WinterCookies.IsAlive(lp)}");
                } catch (Exception e) { why = e.Message; }
                Log($"bag: near A use '{CookieUse.Label}' (want TAKE/NEHMEN) | {why}"); Shot("bag_take"); CookieUse.OnClick();
            });
            Add(0.5f, () => { Log($"bag: after A bag {CookiePlus.BagCount(me)}, A eaten {A?.Eaten}, state '{WinterCookies.DiagState()}'"); B = Fresh(A); if (B != null) lp.NetTransform.SnapTo(B.Pos + new Vector2(0.45f, 0.05f)); });
            Add(1.0f, () => { CookieUse.OnClick(); });
            Add(0.5f, () => { Log($"bag: after B bag {CookiePlus.BagCount(me)}"); C = Fresh(A, B); if (C != null) lp.NetTransform.SnapTo(C.Pos + new Vector2(0.45f, 0.05f)); });
            Add(1.0f, () => { Log($"bag: full, near C use '{CookieUse.Label}' (want EAT/ESSEN)"); lp.NetTransform.SnapTo(home); });
            Add(1.0f, () => { Log($"bag: nothing around, use owned {CookieUse.Owned} (want False), bag button {CookiePlus.DiagBagButton}"); CookieBagMenu.Toggle(); });
            Add(0.8f, () => { Log($"bag: menu open {CookieBagMenu.IsOpen}"); Shot("bag_menu"); bag0 = CookiePlus.BagCount(me); CookiePlus.RequestBagEat(1); });
            Add(1.0f, () => { Log($"bag: ate slot 1, bag {bag0} -> {CookiePlus.BagCount(me)}, menu open {CookieBagMenu.IsOpen}, eats {CookiePlus.DiagEats(me)}, state '{WinterCookies.DiagState()}'"); CookiePlus.RequestBagEat(0); });
            Add(1.0f, () => { Log($"bag: ate slot 0, bag {CookiePlus.BagCount(me)}, eats {CookiePlus.DiagEats(me)}, menu open {CookieBagMenu.IsOpen} (want False), state '{WinterCookies.DiagState()}'"); ClearLocal(); CookieSettings.Current.Bag = false; CookieSettings.Changed(); if (C != null) lp.NetTransform.SnapTo(C.Pos + new Vector2(0.45f, 0.05f)); });
            // ---- third cookie since the meeting: Sugar Shock ----
            Add(1.0f, () => { CookieUse.OnClick(); });
            Add(0.6f, () => { Log($"shock: eats {CookiePlus.DiagEats(me)} (want 3), Sugar Crash {WinterCookies.Has(me, CookieEffect.SugarCrash)}, state '{WinterCookies.DiagState()}'"); Shot("sugar_shock"); ClearLocal(); });
            // ---- Trick Cookie: laid at a dummy's feet, always hinders ----
            Add(0.6f, () => {
                var d = Dummy(lp);
                Log($"trick: local impostor {WinterCookies.IsImp(lp)}, button {CookiePlus.DiagButton}, dummy {(d != null ? d.Data.PlayerName : "none")}");
                CookiePlus.DiagTrickAs(d);
                var t = WinterCookies.cookies.LastOrDefault();
                // only the Trick Cookie within reach: the others of the round move away for this step
                foreach (var o in WinterCookies.cookies) if (o != t && !o.Eaten && Vector2.Distance(o.Pos, t.Pos) < 3f) o.Pos += new Vector2(40f, 40f);
                if (t != null) lp.NetTransform.SnapTo(t.Pos + new Vector2(0.15f, 0.05f));
            });
            Add(1.0f, () => { Shot("trick_cookie"); CookieUse.OnClick(); });
            Add(0.6f, () => {
                var bad = WinterCookies.List(me).Select(a => a.Fx).ToList();
                Log($"trick: state '{WinterCookies.DiagState()}', all bad {bad.Count > 0 && bad.All(CookiePlus.IsBad)}");
                ClearLocal();
                lp.NetTransform.SnapTo(home);
            });
            // ---- the new effects one by one ----
            Add(0.6f, () => { WinterCookies.DiagEat(CookieEffect.DoubleDip); Log($"double dip: state '{WinterCookies.DiagState()}'"); });
            Add(0.2f, () => { WinterCookies.DiagMeeting(); Log($"double dip through the meeting start: has {WinterCookies.Has(me, CookieEffect.DoubleDip)} (want True)"); });
            Add(1.2f, () => { Log($"double dip after the meeting: has {WinterCookies.Has(me, CookieEffect.DoubleDip)} (want False)"); ClearLocal(); WinterCookies.DiagEat(CookieEffect.ReindeerCompass); });
            Add(0.8f, () => { Log($"compass: arrow {CookiePlus.DiagCompass}"); Shot("fx_compass"); ClearLocal(); });
            Add(0.3f, () => { Log($"compass over: arrow {CookiePlus.DiagCompass}"); WinterCookies.DiagEat(CookieEffect.PeekAPop); });
            Add(0.8f, () => { Log($"peek: admin map open {CookiePlus.DiagPeek}"); Shot("fx_peek"); });
            Add(5.0f, () => { Log($"peek after 5 s: open {MapBehaviour.Instance != null && MapBehaviour.Instance.IsOpen}, state '{WinterCookies.DiagState()}'"); });
            Add(0.3f, () => { WinterCookies.DiagEat(CookieEffect.BrainFreeze); x0 = lp.transform.position.x; walk = 1f; });
            Add(1.0f, () => { Log(FormattableString.Invariant($"brain freeze: walked {lp.transform.position.x - x0:F2} (want ~0), frost {CookiePlus.DiagFrost}")); Shot("fx_freeze"); });
            Add(2.5f, () => { walk = 0f; Log($"brain freeze over: state '{WinterCookies.DiagState()}', frost {CookiePlus.DiagFrost}"); WinterCookies.DiagEat(CookieEffect.ReverseGummy); x0 = lp.transform.position.x; walk = -1f; });
            Add(0.6f, () => { walk = 0f; Log(FormattableString.Invariant($"reverse gummy: pushed left, moved {lp.transform.position.x - x0:F2} (want > 0)")); ClearLocal(); lp.NetTransform.SnapTo(home); });
            Add(0.3f, () => { WinterCookies.DiagEat(CookieEffect.SugarCrash); Log(FormattableString.Invariant($"sugar crash: mult {WinterCookies.SpeedMult(me):F2} (want 1.30)")); var a = WinterCookies.Get(me, CookieEffect.SugarCrash); if (a != null) a.Left = 12f; });
            Add(0.2f, () => { Log(FormattableString.Invariant($"sugar crash later: mult {WinterCookies.SpeedMult(me):F2} (want 0.70)")); ClearLocal(); WinterCookies.DiagEat(CookieEffect.WrapperTrail); x0 = lp.transform.position.x; walk = 1f; });
            Add(1.5f, () => { walk = 0f; Log($"wrapper trail: {CookiePlus.DiagWrappers} wrappers"); Shot("fx_wrappers"); ClearLocal(); lp.NetTransform.SnapTo(home); });
            Add(0.4f, () => { WinterCookies.DiagEat(CookieEffect.FizzPop); });
            Add(1.6f, () => { Shot("fx_fizz"); ClearLocal(); WinterCookies.DiagEat(CookieEffect.GhostlyGum); });
            Add(0.5f, () => { float a = -1f; try { a = lp.cosmetics.GetPhantomRoleAlpha(); } catch { } Log(FormattableString.Invariant($"ghostly gum: alpha {a:F2} (want 0.40)")); Shot("fx_ghostly"); ClearLocal(); });
            Add(0.3f, () => { float a = -1f; try { a = lp.cosmetics.GetPhantomRoleAlpha(); } catch { } Log(FormattableString.Invariant($"ghostly gum over: alpha {a:F2} (want 1.00)")); WinterCookies.DiagEat(CookieEffect.CopycatCaramel); Log($"copycat: state '{WinterCookies.DiagState()}'"); ClearLocal(); });
            Add(0.3f, () => {
                WinterCookies.DiagEat(CookieEffect.HomingHumbug);
                Log($"homing: button {CookiePlus.DiagButton}");
                lp.NetTransform.SnapTo(home + new Vector2(6f, 0f));
            });
            Add(0.8f, () => { CookiePlus.DiagHome(); });
            Add(0.8f, () => { Log(FormattableString.Invariant($"homing: {Vector2.Distance(lp.GetTruePosition(), ShipStatus.Instance.MeetingSpawnCenter):F2} from the meeting spot, has {WinterCookies.Has(me, CookieEffect.HomingHumbug)} (want False)")); lp.NetTransform.SnapTo(home); });
            Add(0.5f, () => {
                var d = Dummy(lp);
                if (d == null) { Log("sticky: no dummy"); return; }
                WinterCookies.DiagEatAs(d, CookieEffect.StickyToffee);
                lp.MurderPlayer(d, MurderResultFlags.Succeeded);
                Log(FormattableString.Invariant($"sticky: dummy dead {d.Data.IsDead}, my speed {WinterCookies.SpeedMult(me):F2} (want 0.50)"));
            });
            Add(5.5f, () => Log(FormattableString.Invariant($"sticky after 5 s: my speed {WinterCookies.SpeedMult(me):F2} (want 1.00)")));
            Add(0.3f, () => {
                var d = Dummy(lp);
                if (d != null) WinterCookies.DiagEatAs(d, CookieEffect.TattletaleTaffy);
                WinterCookies.DiagMeeting();
                Log($"tattletale notes at the meeting: '{CookiePlus.DiagTattle}'");
            });
            Add(1.2f, () => {
                ClearLocal();
                WinterCookies.DiagEat(CookieEffect.VentMint);
                Log($"vent mint: impostor {WinterCookies.IsImp(lp)}, linked vents {CookiePlus.DiagLinks}, state '{WinterCookies.DiagState()}'");
                if (WinterCookies.IsImp(lp)) return;
                var v = ShipStatus.Instance.AllVents.ToArray().Where(x => x != null).OrderBy(x => Vector2.Distance(x.transform.position, lp.GetTruePosition())).FirstOrDefault();
                if (v != null) { ventMint = v; lp.NetTransform.SnapTo((Vector2)v.transform.position + new Vector2(0f, 0.15f)); }
            });
            Add(1.0f, () => {
                if (ventMint == null) return;
                ventMint.CanUse(lp.Data, out bool can, out bool could);
                Log($"vent mint: at vent {ventMint.Id}, can use {can}, could {could}");
                if (can) ventMint.Use();
            });
            Add(1.5f, () => { Log($"vent mint: in vent {lp.inVent}"); if (ventMint != null && lp.inVent) ventMint.Use(); });
            Add(1.5f, () => {
                Log($"vent mint: out again {!lp.inVent}, still has it {WinterCookies.Has(me, CookieEffect.VentMint)} (want False)");
                if (ventMint != null) { ventMint.CanUse(lp.Data, out bool can, out _); Log($"vent mint: second try can use {can} (want False)"); }
                ClearLocal();
                lp.NetTransform.SnapTo(home);
            });
            Add(0.8f, () => {
                var r = CookieSettings.Current;
                r.Bag = false; r.Trick = false; r.Shock = false;
                CookieSettings.Changed();
                Log("batch2 done");
            });
        }
        private static Vent ventMint;

        // ================================================================ cabinets
        private static string Cab(CookieCabinets.Cabinet c) {
            if (c == null) return "none";
            var k = WinterCookies.cookies.FirstOrDefault(x => x.Cab == c.Index && !x.Eaten);
            return FormattableString.Invariant($"#{c.Index} ({c.Pos.x:F2},{c.Pos.y:F2}) {c.Room} open {c.Open} holds {(k != null ? WinterCookies.KindNames[k.Kind] : "nothing")}");
        }

        private static CookieCabinets.Cabinet Holding(Func<WinterCookies.Cookie, bool> which) {
            foreach (var c in CookieCabinets.cabinets) {
                if (c.Open) continue;
                var k = WinterCookies.cookies.FirstOrDefault(x => x.Cab == c.Index && !x.Eaten);
                if (which(k)) return c;
            }
            return null;
        }

        private static Action overviewRestore;
        // SnapTo moves the transform; the feet (true position) sit a bit lower
        private static void SnapFeet(PlayerControl lp, Vector2 feet) =>
            lp.NetTransform.SnapTo(feet + ((Vector2)lp.transform.position - lp.GetTruePosition()));
        private static void Overview(string name) {
            var cam = Camera.main;
            if (cam == null) return;
            float size = cam.orthographicSize;
            GameObject shadow = null;
            try { shadow = HudManager.Instance.ShadowQuad != null ? HudManager.Instance.ShadowQuad.gameObject : null; } catch { }
            cam.orthographicSize = size * 3.2f;
            if (shadow != null) shadow.SetActive(false);
            Shot(name);
            overviewRestore = () => { cam.orthographicSize = size; if (shadow != null) shadow.SetActive(true); };
        }

        private static void BuildCabinets(PlayerControl lp) {
            dir = Path.Combine(BepInEx.Paths.GameRootPath, "UCShots", "cabinets");
            Directory.CreateDirectory(dir);
            var s = new List<(float, Action)>();
            void Add(float w, Action a) => s.Add((w, a));
            CookieCabinets.Cabinet E = null, F = null, G = null, P2 = null;
            List<Vector2> before = null;
            string style = CookieCabinets.Style();

            Add(0f, () => {
                var r = CookieSettings.Current;
                r.Enabled = true;
                r.Count = 6;
                r.Poison = true;
                r.Kinds = CookieSettings.AllKinds;
                r.Effects = CookieSettings.AllEffects;
                CookieSettings.Changed();
                Log($"cabinets: map key '{CookieCabinets.MapKey() ?? "null"}', style '{style ?? "none (floor)"}', ship {ShipStatus.Instance.name}");
                foreach (var st in CookieCabinets.Styles) for (int k = 0; k < 3; k++) CookieCabinets.CabSprite(st, k);
                CookieCabinets.SearchIcon();
                Log($"cabinet pictures from files: {CookieCabinets.fromFile.Count}/18, search icon from file {CookieCabinets.SearchIconFromFile}");
                WinterCookies.HostSpawn();
                Log($"spawn: {CookieCabinets.cabinets.Count} cabinets, {WinterCookies.cookies.Count} cookies, in cabinets {WinterCookies.cookies.Count(c => c.Cab != CookieCabinets.None)}, on the floor {WinterCookies.cookies.Count(c => c.Cab == CookieCabinets.None)}, deadly {PoisonCount()}");
                foreach (var c in CookieCabinets.cabinets) Log("  cabinet " + Cab(c));
            });
            if (style == null) {
                // original map: floor cookies as before
                Add(0.5f, () => {
                    // a cookie away from consoles (a console in range takes the Use button, as before)
                    var cons = UnityEngine.Object.FindObjectsOfType<Console>().Select(k => (Vector2)k.transform.position).ToList();
                    var c = WinterCookies.cookies.Where(k => k.Kind != WinterCookies.PoisonKind)
                        .OrderByDescending(k => cons.Count == 0 ? 0f : cons.Min(q => (q - k.Pos).sqrMagnitude)).FirstOrDefault();
                    if (c != null) SnapFeet(lp, c.Pos + new Vector2(0.4f, 0f));
                });
                Add(1.2f, () => { Log($"floor cookie near: use button owned {CookieUse.Owned}, label '{CookieUse.Label}', cabinets {CookieCabinets.cabinets.Count}"); Shot("floor_cookie"); });
                Add(0.5f, () => Overview("floor_overview"));
                Add(0.5f, () => overviewRestore?.Invoke());
                Add(0.5f, () => Log("all done"));
                Add(0.5f, () => Application.Quit());
                steps = s;
                return;
            }
            Add(0.6f, () => Overview("overview"));
            Add(0.6f, () => overviewRestore?.Invoke());
            // an empty cabinet: SEARCH, progress, open + "empty"
            Add(0.3f, () => {
                E = Holding(k => k == null);
                Log("empty cabinet: " + Cab(E));
                if (E != null) SnapFeet(lp, E.Front);
            });
            Add(1.0f, () => { Log($"near: use button owned {CookieUse.Owned}, label '{CookieUse.Label}', target #{CookieCabinets.Target(lp)?.Index}"); Shot("cabinet_near"); });
            Add(0.1f, () => { CookieCabinets.DiagHold = true; CookieCabinets.DiagStart(E); });
            Add(1.0f, () => { Log(FormattableString.Invariant($"searching: progress {CookieCabinets.Progress:F2}, label '{CookieUse.Label}'")); Shot("search_progress"); });
            Add(1.25f, () => { Log($"after 2 s: {Cab(E)}, hint '{CookieFx.HintShown}'"); Shot("cabinet_empty"); CookieCabinets.DiagHold = false; });
            // the host refuses a second search of the open cabinet and a searcher too far away
            Add(0.3f, () => {
                if (E == null) return;
                int eaten = WinterCookies.cookies.Count(k => k.Eaten);
                CookieCabinets.HostSearch(lp, WinterCookies.phase, E.Index);
                var far = CookieCabinets.cabinets.Where(c => !c.Open).OrderByDescending(c => (c.Pos - lp.GetTruePosition()).sqrMagnitude).FirstOrDefault();
                if (far != null) CookieCabinets.HostSearch(lp, WinterCookies.phase, far.Index);
                Log($"refusals: twice -> eaten {WinterCookies.cookies.Count(k => k.Eaten)} (was {eaten}), far cabinet -> {Cab(far)}");
            });
            // break-offs: moving, letting go
            Add(0.3f, () => {
                F = Holding(k => k == null) ?? Holding(k => k != null && k.Kind != WinterCookies.PoisonKind);
                Log("break-off cabinet: " + Cab(F));
                if (F != null) SnapFeet(lp, F.Front);
            });
            Add(1.0f, () => { CookieCabinets.DiagHold = true; CookieCabinets.DiagStart(F); });
            Add(0.7f, () => { if (F != null) SnapFeet(lp, F.Front + new Vector2(0.4f, 0f)); });
            Add(0.3f, () => Log($"moved: searching {CookieCabinets.Searching}, broken off '{CookieCabinets.LastCancel}', {Cab(F)}"));
            Add(0.2f, () => { if (F != null) SnapFeet(lp, F.Front); });
            Add(0.8f, () => CookieCabinets.DiagStart(F));
            Add(0.6f, () => CookieCabinets.DiagHold = false);
            Add(0.2f, () => Log($"let go: searching {CookieCabinets.Searching}, broken off '{CookieCabinets.LastCancel}', {Cab(F)}"));
            // a full cabinet: the card
            Add(0.3f, () => {
                G = Holding(k => k != null && k.Kind != WinterCookies.PoisonKind);
                Log("full cabinet: " + Cab(G));
                if (G != null) SnapFeet(lp, G.Front);
            });
            Add(1.0f, () => { CookieCabinets.DiagHold = true; CookieCabinets.DiagStart(G); });
            Add(1.0f, () => Shot("search_progress_full"));
            Add(1.3f, () => { Log($"found: {Cab(G)}, eaten {WinterCookies.cookies.Count(k => k.Eaten)}, state '{WinterCookies.DiagState()}'"); Shot("cabinet_found"); CookieCabinets.DiagHold = false; });
            Add(0.8f, () => Shot("cabinet_open"));
            // the meeting: same cabinets, all closed, new contents
            Add(0.3f, () => {
                before = CookieCabinets.cabinets.Select(c => c.Pos).ToList();
                Log("contents before: " + string.Join(" ", WinterCookies.cookies.Where(k => k.Cab != CookieCabinets.None).Select(k => $"{k.Cab}={WinterCookies.KindNames[k.Kind]}{(k.Eaten ? "(eaten)" : "")}"))
                    + $", open {CookieCabinets.cabinets.Count(c => c.Open)}");
                WinterCookies.DiagMeeting();
            });
            Add(1.0f, () => {
                var now = CookieCabinets.cabinets.Select(c => c.Pos).ToList();
                bool same = before != null && before.Count == now.Count && before.Zip(now, (a, b) => (a - b).sqrMagnitude < 0.0001f).All(x => x);
                Log($"after the meeting: part {WinterCookies.phase}, same cabinets {same} ({now.Count}), open {CookieCabinets.cabinets.Count(c => c.Open)}, contents: "
                    + string.Join(" ", WinterCookies.cookies.Where(k => k.Cab != CookieCabinets.None).Select(k => $"{k.Cab}={WinterCookies.KindNames[k.Kind]}")));
                if (E != null) SnapFeet(lp, E.Front);
            });
            Add(1.0f, () => Shot("after_meeting"));
            // the Burnt Cookie from a cabinet, then a ghost cannot search
            Add(0.3f, () => {
                P2 = Holding(k => k != null && k.Kind == WinterCookies.PoisonKind);
                Log("deadly cabinet: " + Cab(P2));
                if (P2 != null) SnapFeet(lp, P2.Front);
            });
            Add(1.0f, () => { if (P2 != null) Log(FormattableString.Invariant($"at the deadly cabinet: {Vector2.Distance(lp.GetTruePosition(), P2.Pos):F2} away, can move {lp.CanMove}")); CookieCabinets.DiagHold = true; CookieCabinets.DiagStart(P2); });
            Add(2.4f, () => { CookieCabinets.DiagHold = false; Log($"bonbon: dead {lp.Data.IsDead}, {Cab(P2)}"); Shot("cabinet_bonbon"); });
            Add(0.6f, () => {
                var other = CookieCabinets.cabinets.FirstOrDefault(c => !c.Open);
                if (other != null) SnapFeet(lp, other.Front);
            });
            Add(0.8f, () => Log($"ghost near a cabinet: use button owned {CookieUse.Owned}, target {(CookieUse.Owned ? "yes" : "-")}"));
            Add(0.5f, () => Log("all done"));
            Add(0.5f, () => Application.Quit());
            steps = s;
        }
    }
}
