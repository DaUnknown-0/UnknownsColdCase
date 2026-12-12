// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummonDiag - Selbsttest des Winter-Beschwoerungskreises. Nur im Freeplay mit der Atlas-Einstellung
// Diagnostics.TaskTest = "summon" auf Hollowmere Winter (Aufruf: bash pruefe.sh WS test wintermanor summon 300 <name>).
// Der Testspieler selbst wird nie geholt; die Dummys sind die Opfer, je Wesen hoechstens einer.
//
// Ablauf: Kreis ansehen; ohne Buch richtig anzuenden und rufen (Vereisung); Buch lesen; falsche Kerze (Vereisung, Sperre);
// dann je einmal Krampus, Perchta schoen (Schild gegen einen Mordversuch), Perchta haesslich, Wendigo (zwei Dummys beim
// Testspieler, einer allein), Yule Cat (ein Dummy ohne, einer mit Hut); zuletzt ein Meeting mitten im Auftritt. Fotos nach
// <Spiel>\AtlasShots\task_summon_<schritt>_<Uhrzeit>.png, Fehler als "diag: FAIL" im Log.
//
// Zwei-Client-Test (Klasse Duo, unten): nur online mit UC_COLDCASE_DIAG=summon (Skript tools/summon/duo_summon.sh).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TheOtherRoles;
using UnityEngine;
using UnknownsAtlas;
using UnknownsCollection;

namespace UnknownsColdCase;

internal static partial class WinterSummon
{
    private static Diag _diag;

    internal static bool DiagSpared(byte pid) => (_diag != null && _diag.Spare == pid) || (_duo != null && _duo.Spares(pid));

    private static void DiagStart()
    {
        _diag = null;
        try
        {
            if (WinterExtras.FreePlay() && string.Equals(AtlasPlugin.CfgTaskTest?.Value?.Split(',')[0].Trim(), "summon", StringComparison.OrdinalIgnoreCase))
                _diag = new Diag();
        }
        catch { }
        if (_diag != null) Log("diag: self test armed");
        _duo = null;
        try { if (Duo.Wanted) _duo = new Duo(); }
        catch (Exception e) { Log("duo: start failed " + e.Message); }
    }

    private static void DiagTick(float now)
    {
        _diag?.Tick(now);
        _duo?.Tick(now);
    }

    /// <summary>Selbsttest: der Kreis darf in derselben Runde noch einmal (sonst bliebe er nach dem ersten Wesen kalt).</summary>
    private static void DiagRearm()
    {
        EndBeing(true);
        _cold = false; _litMask = 0; _lockedUntil = 0f; _step = 0; _spentAt = -1f; _awakeAt = -1f;
        FrozenUntil.Clear();
        GroupShield = false;
    }

    private sealed class Diag
    {
        internal int ForceFace = -1;
        internal byte Spare = 255;
        /// <summary>Nachgestellter Hostwechsel: solange gesetzt, ist dieser Client kein Host (WinterSummon.Host).</summary>
        internal bool AsClient;
        private bool _emu;                 // ein Ersatz-Host fuehrt die Yule Cat weiter und meldet ihre Position wie SubMove
        private Vector2 _emuPos;
        private int _emuWp;
        private float _emuNext;

        private readonly List<(float Delay, Action Do, Func<bool> Until, string Name, float Limit)> _plan = new();
        private int _i;
        private float _next = -1f, _waitSince = -1f, _stable = -1f;
        private bool _planned;
        private readonly List<PlayerControl> _d = new();
        private PlayerControl _lp;
        private bool _trace, _slowLogged;
        private float _armAt = -1f;
        private float _lapStart;
        private float _nextTrace;

        private static void Fail(string s) => ColdCasePlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {s}");
        private static void Info(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} diag: {s}");
        private static void Shot(string tag) { try { AtlasMaps.Shot("summon", tag); } catch (Exception e) { Info("shot failed: " + e.Message); } }

        private void Add(float delay, Action a, string name = null) => _plan.Add((delay, a, null, name, 0f));
        private void Wait(Func<bool> until, string name, float limit = 45f) => _plan.Add((0f, null, until, name, limit));

        // Atlas' eigener Aufgaben-Test liest denselben TaskTest-Wert, findet zu "summon" kein Minispiel und meldet sonst nach
        // 22 s "diag: all done" (wie in GlacierGondola.cs): sein Startzeitpunkt wird solange nach hinten geschoben.
        private static System.Reflection.FieldInfo _atlasDiagAt;
        private static bool _looked;
        private static void HoldAtlasDiag()
        {
            try
            {
                if (!_looked)
                {
                    _looked = true;
                    _atlasDiagAt = typeof(AtlasPlugin).Assembly.GetType("UnknownsAtlas.AtlasTasks")
                        ?.GetField("_diagAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    if (_atlasDiagAt == null || _atlasDiagAt.FieldType != typeof(float)) { _atlasDiagAt = null; Info("cannot hold the Atlas task test"); }
                }
                _atlasDiagAt?.SetValue(null, Time.time + 600f);
            }
            catch { _atlasDiagAt = null; }
        }

        private PlayerControl D(int i) => i < _d.Count ? _d[i] : null;

        private static void Snap(PlayerControl p, Vector2 feet)
        {
            if (p == null) return;
            try
            {
                Vector2 off = p.GetTruePosition() - (Vector2)p.transform.position;
                p.NetTransform.SnapTo(feet - off);
            }
            catch (Exception e) { Info("snap failed: " + e.Message); }
        }

        private void LightAll(int[] order)
        {
            for (int i = 0; i < 5; i++)
            {
                int k = order[i];
                Add(0.45f, () => { Snap(_lp, CandlePos[k] + new Vector2(0f, -0.35f)); });
                Add(0.25f, () => RequestLight(k));
            }
            Add(0.4f, () => { Snap(_lp, Center + new Vector2(0f, -1.6f)); if (_litMask != 31) Fail($"candles lit mask {_litMask} (want 31)"); });
        }

        private static string Pos(PlayerControl p) { try { var v = p.GetTruePosition(); return $"{v.x:F1},{v.y:F1}"; } catch { return "?"; } }
        private static bool Dead(PlayerControl p) { try { return p == null || p.Data == null || p.Data.IsDead; } catch { return true; } }

        private void Plan()
        {
            _lp = PlayerControl.LocalPlayer;
            Spare = _lp.PlayerId;
            foreach (var p in PlayerControl.AllPlayerControls) if (p != null && p != _lp && Alive(p)) _d.Add(p);
            Info($"{_d.Count} dummies, path circle->library {WinterSummonPath.PathLength(Center, BookSpot):F1} m, circle->hall {WinterSummonPath.PathLength(Center, new Vector2(0f, 1.5f)):F1} m");
            float route = WinterSummonPath.PathLength(Center, CatRoute[0]);
            for (int i = 1; i < CatRoute.Length; i++) route += WinterSummonPath.PathLength(CatRoute[i - 1], CatRoute[i]);
            Info($"cat route {route:F0} m, walk speed {WalkSpeed():F2}, cat covers {CatSpeed * WalkSpeed() * (CatSecs - RiseSecs):F0} m");
            if (_d.Count < 6) Fail($"only {_d.Count} dummies (want 6), some beings run without victims");
            var order = EnsureOrder();
            Info($"order {string.Join("-", order)}");
            Vector2 stand = Center + new Vector2(0f, -1.6f);
            Vector2[] far = { new(13.5f, -1.5f), new(14.5f, -2.3f), new(12.5f, -2.8f), new(15.0f, -0.8f), new(13.0f, -0.5f), new(14.0f, -3.2f) };

            // 1. der Kreis
            Add(0.2f, () => { Snap(_lp, stand); for (int i = 0; i < _d.Count; i++) Snap(_d[i], far[i % far.Length]); });
            Add(1.2f, () => Shot("1_circle"), "circle");
            // 2. ohne Buch: richtig anzuenden, rufen -> Vereisung
            LightAll(order);
            Add(0.3f, () => RequestCall(WinterBeing.Krampus));
            Add(0.5f, () =>
            {
                Info($"unread call: frozen {IsFrozen(_lp.PlayerId)} (want True), lit {_litMask} (want 0), locked {Time.time < _lockedUntil} (want True), being {BeingActive} (want False)");
                if (!IsFrozen(_lp.PlayerId) || BeingActive) Fail("calling without the book did not freeze");
                Shot("2_unread_freeze");
            });
            // 3. das Buch
            Add(6.5f, () => Snap(_lp, BookSpot + new Vector2(0.5f, -0.35f)));
            Add(0.5f, () => RequestRead());
            Add(1.2f, () => { Info($"book open {BookOpen} (want True), reader {Readers.Contains(_lp.PlayerId)}"); if (!BookOpen) Fail("book did not open"); Shot("3_book"); });
            Add(0.6f, () => CloseBook());
            // 4. falsche Kerze
            Add(0.3f, () => Snap(_lp, CandlePos[order[1]] + new Vector2(0f, -0.35f)));
            Add(0.5f, () => RequestLight(order[1]));
            Add(0.6f, () =>
            {
                Info($"wrong candle: frozen {IsFrozen(_lp.PlayerId)} (want True), moveable {_lp.moveable} (want False), lit {_litMask}");
                if (!IsFrozen(_lp.PlayerId)) Fail("the wrong candle did not freeze");
                Shot("4_wrong_freeze");
            });
            Add(6.6f, () => Info($"after the freeze: frozen {IsFrozen(_lp.PlayerId)}, moveable {_lp.moveable} (want True), locked {Time.time < _lockedUntil}"));
            Wait(() => KillsAllowed(Time.time), "20 s round start");

            // 5. Krampus: Opfer D0 nahe am Kreis
            Add(0.2f, () => { Snap(D(0), new Vector2(3.0f, 7.4f)); });
            LightAll(order);
            Add(0.3f, () => Shot("5_lit"));
            Add(0.3f, () => OpenChooser());
            Add(0.8f, () => { if (!ChooserOpen) Fail("chooser did not open"); Shot("5_chooser"); });
            Add(0.2f, () => RequestCall(WinterBeing.Krampus));
            Add(2.6f, () => { Info($"krampus at {_pos.x:F1},{_pos.y:F1}, cold {_cold}"); if (!BeingActive || _being != WinterBeing.Krampus) Fail("no krampus"); Shot("5_krampus"); });
            Wait(() => D(0) == null || Dead(D(0)) || !BeingActive, "krampus take");
            Add(0.25f, () => { Info($"krampus took D0: {Dead(D(0))} (want True), cause {(D(0) != null && VictimBy.TryGetValue(D(0).PlayerId, out var b) ? b.ToString() : "-")}"); if (!Dead(D(0))) Fail("krampus took nobody"); Shot("5_krampus_take"); });
            Wait(() => !BeingActive, "krampus gone");
            Add(0.5f, () => DiagRearm());

            // 6. Perchta, schoenes Gesicht: Schild gegen einen Mordversuch
            Add(0.2f, () => { ForceFace = 0; Snap(D(5), stand + new Vector2(0.8f, 0f)); });
            LightAll(order);
            Add(0.2f, () => RequestCall(WinterBeing.Perchta));
            Add(2.0f, () => { Info($"perchta fair: shield {GroupShield} (want True)"); if (!GroupShield) Fail("no shield"); Shot("6_perchta_fair"); });
            Add(0.3f, () =>
            {
                MurderAttemptResult r = MurderAttemptResult.PerformKill;
                int calls = WinterSummonSetup.ShieldCalls;
                Info($"D5 impostor {IsImp(D(5))} (want False), shielded {Shielded(D(5))} (want True), local impostor {IsImp(_lp)}");
                try { r = Helpers.checkMuderAttempt(_lp, D(5)); } catch (Exception e) { Info("attempt: " + e.Message); }
                Info($"kill attempt on D5 under the shield: {r} (want BlankKill), shield now {GroupShield} (want False), D5 alive {!Dead(D(5))}, postfix calls {WinterSummonSetup.ShieldCalls - calls} (want > 0)");
                if (r != MurderAttemptResult.BlankKill || GroupShield) Fail("the shield did not stop the attempt");
            });
            Add(0.3f, () => Shot("6_shield"));
            Wait(() => !BeingActive, "perchta gone");
            Add(0.5f, () => DiagRearm());

            // 7. Perchta, haessliches Gesicht: holt D1 (naechster am Kreis, alle null Aufgaben)
            Add(0.2f, () => { ForceFace = 1; Snap(D(1), new Vector2(-2.8f, 7.6f)); Snap(D(5), far[0]); });
            LightAll(order);
            Add(0.2f, () => RequestCall(WinterBeing.Perchta));
            Add(1.8f, () => Shot("7_perchta_ugly"));
            Wait(() => D(1) == null || Dead(D(1)) || !BeingActive, "perchta take");
            Add(0.25f, () => { Info($"perchta took D1: {Dead(D(1))} (want True)"); if (!Dead(D(1))) Fail("perchta took nobody"); Shot("7_perchta_take"); });
            Wait(() => !BeingActive, "perchta gone");
            Add(0.5f, () => { ForceFace = -1; DiagRearm(); });

            // 8. Wendigo: Testspieler mit D4 und D5 zusammen (sicher), D2 allein
            LightAll(order);
            Add(0.2f, () => { Snap(D(4), stand + new Vector2(-0.7f, 0f)); Snap(D(5), stand + new Vector2(0.7f, 0f)); Snap(D(2), new Vector2(3.9f, 7.2f)); });
            Add(0.2f, () => RequestCall(WinterBeing.Wendigo));
            Add(2.5f, () => { Info($"blizzard {_blizzard:F2}, vision factor {VisionFactor(Vector2.zero):F2}"); if (_blizzard < 0.5f) Fail("no blizzard"); Shot("8_wendigo_storm"); });
            Wait(() => _marked != 255 || !BeingActive, "wendigo howl");
            Add(0.6f, () => { Info($"wendigo marked {_marked} (want D2 = {D(2)?.PlayerId})"); if (D(2) != null && _marked != D(2).PlayerId) Fail("wendigo marked the wrong player"); Shot("8_wendigo_howl"); });
            Wait(() => D(2) == null || Dead(D(2)) || !BeingActive, "wendigo take");
            Add(0.25f, () =>
            {
                Info($"wendigo took D2: {Dead(D(2))} (want True), D4 alive {!Dead(D(4))}, D5 alive {!Dead(D(5))} (pairs are safe)");
                if (!Dead(D(2)) || Dead(D(4)) || Dead(D(5))) Fail("wendigo rule");
                Shot("8_wendigo_take");
            });
            Wait(() => !BeingActive && _blizzard < 0.05f, "wendigo gone");
            Add(0.5f, () => DiagRearm());

            // 9. Yule Cat: D3 ohne Hut, D4 mit Hut auf ihrem Weg in die Halle
            Add(0.2f, () =>
            {
                try { D(3)?.RpcSetHat("hat_NoHat"); } catch (Exception e) { Info("hat D3: " + e.Message); }
                try { D(4)?.RpcSetHat("hat_pk05_Cheese"); } catch (Exception e) { Info("hat D4: " + e.Message); }
                Snap(D(3), new Vector2(1.0f, 8.4f)); Snap(D(4), new Vector2(-1.0f, 8.4f)); Snap(D(5), far[1]);   // am ersten Wegpunkt (0, 8.8)
                _trace = true;
            });
            LightAll(order);
            Add(0.2f, () => { Info($"hats: D3 {WearsHat(D(3))} (want False), D4 {WearsHat(D(4))} (want True)"); RequestCall(WinterBeing.YuleCat); });
            Add(0.5f, () => Snap(_lp, new Vector2(0f, 8.2f)));
            Add(1.8f, () => Shot("9_cat"));
            Wait(() => D(3) == null || Dead(D(3)) || !BeingActive, "cat take");
            Add(0.25f, () => { Info($"cat ate D3: {Dead(D(3))} (want True)"); if (!Dead(D(3))) Fail("the cat ate nobody"); Shot("9_cat_take"); });
            Add(3.0f, () => { Info($"D4 with hat alive {!Dead(D(4))} (want True), cat at {_pos.x:F1},{_pos.y:F1}"); if (Dead(D(4))) Fail("the cat ate a player with a hat"); HostGone(); });
            Wait(() => !BeingActive, "cat gone");
            Add(0.5f, () => DiagRearm());
            // 9b. eine ganze Runde der Katze ohne Opfer (alle Dummys mit Hut), Spur alle 4 s
            Add(0.2f, () => { foreach (var p in _d) if (!Dead(p)) { try { p.RpcSetHat("hat_pk05_Cheese"); } catch { } } });
            LightAll(order);
            Add(0.2f, () => { _lapStart = Time.time; RequestCall(WinterBeing.YuleCat); });
            Add(16f, () => Snap(_lp, _pos + new Vector2(0.6f, -1.3f)));
            Add(0.6f, () => Shot("9b_cat_walk"));
            Add(0.4f, () => Snap(_lp, _pos + new Vector2(-0.6f, 1.6f)));
            Add(0.6f, () => Shot("9b_cat_walk2"));
            Wait(() => !BeingActive, "cat lap", 80f);
            Add(0.2f, () =>
            {
                Info($"cat lap: {Time.time - _lapStart:F0} s, waypoint {_waypoint} of {CatRoute.Length} (want all), at {_pos.x:F1},{_pos.y:F1}");
                if (_waypoint < CatRoute.Length) Fail("the cat did not finish her lap");
                _trace = false;
                DiagRearm();
            });

            // 9c. Hostwechsel mitten in der Runde der Katze, nachgestellt (ein lokales Spiel kann den Host nicht wechseln):
            // 14 s lang ist dieser Client nur Client, ein Ersatz-Host fuehrt die Katze und meldet sie wie der echte. Danach
            // uebernimmt er wieder: die Katze muss an ihrer Stelle der Runde weiterlaufen und die Runde beenden.
            LightAll(order);
            Add(0.2f, () => { _lapStart = Time.time; RequestCall(WinterBeing.YuleCat); });
            Add(14f, () =>
            {
                // _lastHeard zaehlt nur bei Clients (OnMove): hier neu ansetzen, sonst gilt der Host sofort als verstummt
                _emuPos = _pos; _emuWp = _waypoint; _emuNext = 0f; _emu = true; AsClient = true; _lastHeard = Time.time;
                Info($"takeover: now only a client at waypoint {_waypoint}, a stand-in host walks the cat on");
            });
            Add(14f, () =>
            {
                Info($"takeover: the client counted waypoint {_waypoint}, the stand-in host {_emuWp} (want equal), cat at {_pos.x:F1},{_pos.y:F1}");
                if (_waypoint != _emuWp) Fail("the client lost the cat's place on her lap");
                AsClient = false; _emu = false;
            });
            Wait(() => !BeingActive, "cat lap after the takeover", 80f);
            Add(0.2f, () =>
            {
                Info($"takeover: lap {Time.time - _lapStart:F0} s, waypoint {_waypoint} of {CatRoute.Length} (want all), at {_pos.x:F1},{_pos.y:F1}");
                if (_waypoint < CatRoute.Length) Fail("the cat did not finish her lap after the takeover");
                DiagRearm();
            });
            // 9d. spaete Uebernahme: der alte Host ist 3 s stumm (mehr als TakeoverMax, die Clients blenden bei 4 s aus), dann
            // wird dieser Client Host: das Wesen muss gehen statt bei den anderen unsichtbar weiterzulaufen.
            Add(0.2f, () => { Snap(_lp, far[0]); for (int i = 0; i < _d.Count; i++) if (!Dead(_d[i])) Snap(_d[i], far[i % far.Length]); });
            LightAll(order);
            Add(0.2f, () => RequestCall(WinterBeing.Krampus));
            Add(3.0f, () => { AsClient = true; _emu = false; _lastHeard = Time.time; Info($"late takeover: the host falls silent, being {BeingActive} (want True)"); });
            Add(3.0f, () => AsClient = false);
            Add(0.3f, () =>
            {
                bool leaving = !BeingActive || _leaveAt >= 0f;
                Info($"late takeover: the being leaves {leaving} (want True)");
                if (!leaving) Fail("a being taken over late went on");
            });
            Wait(() => !BeingActive, "the Krampus gone after the late takeover");
            Add(0.5f, () => DiagRearm());

            // 10. Meeting mitten im Auftritt (alle Dummys weit weg, damit der Krampus beim Meeting noch sucht)
            Add(0.2f, () => { for (int i = 0; i < _d.Count; i++) if (!Dead(_d[i])) Snap(_d[i], far[i % far.Length]); });
            LightAll(order);
            Add(0.2f, () => RequestCall(WinterBeing.Krampus));
            Add(3.0f, () => { Info($"before the meeting: being {BeingActive} (want True)"); if (!BeingActive) Fail("no being active before the meeting"); Shot("10_before_meeting"); });
            Add(0.2f, () => { try { _lp.CmdReportDeadBody(null); } catch (Exception e) { Info("meeting: " + e.Message); } });
            Wait(() => MeetingHud.Instance != null, "meeting");
            Add(2.0f, () =>
            {
                Info($"in the meeting: being {BeingActive} (want False), blizzard {_blizzard:F2}, cold {_cold} (want False), readers {Readers.Count} (want 0)");
                if (BeingActive || _cold) Fail("the meeting did not clean up");
                Shot("10_meeting");
                try { MeetingHud.Instance.RpcClose(); } catch (Exception e) { Info("close: " + e.Message); }
            });
            Wait(() => MeetingHud.Instance == null && ExileController.Instance == null && _lp.CanMove, "after the meeting");
            Add(2.0f, () =>
            {
                Info($"after the meeting: moveable {_lp.moveable}, at {Pos(_lp)}, lit {_litMask}, being {BeingActive}, frozen {IsFrozen(_lp.PlayerId)}");
                Shot("10_after");
            });
            Add(0.5f, () => AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: all done (summon)"));
        }

        internal void Tick(float now)
        {
            HoldAtlasDiag();
            var lp = PlayerControl.LocalPlayer;
            if (lp == null) return;
            if (!_planned)
            {
                // Atlas' Sicht-Test (AtlasMapShot) setzt den Spieler 420 Frames nach dem Bau an Fotostellen und laesst zum
                // Schluss die Kameras offen: erst danach anfangen (sonst schliesst das Versetzen das Buch), die Kameras selbst
                // schliessen (sonst bleibt CanMove aus) und dann eine Sekunde ruhig stehen.
                if (_armAt < 0f) _armAt = now;
                if (now - _armAt < 24f) return;
                if (now - _armAt > 60f && !_slowLogged) { _slowLogged = true; Info($"still waiting: can move {lp.CanMove}, minigame {Minigame.Instance != null}"); }
                if (Minigame.Instance != null) { try { Minigame.Instance.ForceClose(); } catch { } _stable = -1f; return; }
                if (!lp.CanMove) { _stable = -1f; return; }
                if (_stable < 0f) { _stable = now; return; }
                if (now - _stable < 1f) return;
                _planned = true;
                try { Plan(); } catch (Exception e) { Fail("plan: " + e); _i = int.MaxValue; return; }
                _next = now + 0.1f;
            }
            if (AsClient && _emu && BeingActive)
            {
                // der Ersatz-Host: derselbe Schritt wie HostBeingTick fuer die Katze, gemeldet fuenfmal je Sekunde
                if (_emuWp < CatRoute.Length)
                {
                    Vector2 wp = CatRoute[_emuWp];
                    _emuPos = WinterSummonPath.Step(_emuPos, wp, CatSpeed * WalkSpeed() * Time.deltaTime);
                    if (Vector2.Distance(_emuPos, wp) < 0.3f) _emuWp++;
                }
                if (now >= _emuNext) { _emuNext = now + 0.2f; OnMove(_emuPos); }
            }
            if (_trace && BeingActive && now >= _nextTrace)
            {
                _nextTrace = now + 4f;
                Info($"cat at {_pos.x:F1},{_pos.y:F1}, waypoint {_waypoint}, {now - _beingStart:F0} s");
            }
            if (_i >= _plan.Count || now < _next) return;
            var step = _plan[_i];
            if (step.Until != null)
            {
                if (_waitSince < 0f) _waitSince = now;
                bool ok;
                try { ok = step.Until(); } catch { ok = false; }
                if (!ok && now - _waitSince < step.Limit) return;
                if (!ok) Fail($"timeout waiting for {step.Name}");
                _waitSince = -1f;
            }
            else
            {
                try { step.Do?.Invoke(); }
                catch (Exception e) { Fail($"step {_i} {step.Name}: {e.Message}"); }
            }
            _i++;
            _next = now + (_i < _plan.Count ? _plan[_i].Delay : 0f);
        }
    }

    // ================================================================== Zwei-Client-Test (DuoTest)
    // UC_COLDCASE_DIAG=summon, DuoTest-Plan "maps" nur mit "atlas-wintermanor" (tools/summon/duo_summon.sh), Host A und Client B.
    // Der Host steuert: er schickt B Auftraege ueber die Testnachricht Sub 250 (nur in diesem Modus registriert), B meldet
    // zurueck, was er sieht. Der Host vergleicht und schreibt je Pruefung eine Zeile "duo check <nr> <was>: OK|FAIL (...)".
    // Der Plan "maps" ruft sein Meeting gut 10 s nach dem Vorspann und beendet die Runde 10 s nach dem Meeting: beides haelt
    // der Host an (Prefix auf DuoTest DuoHost.MeetingTest und EndRound, nur in diesem Modus) und gibt es frei, wenn das Skript
    // so weit ist. Marken duerfen das Wort fuer "fertig" nicht enthalten: der Laeufer beendet den Lauf bei "DUO ... DONE" im
    // Host-Log, ohne Gross- und Kleinschreibung zu unterscheiden (Say ersetzt es vorsichtshalber).
    //
    // Ablauf: Runde 1: Host liest; B liest, zuendet eine richtige und eine falsche Kerze (1); Host zuendet vier Kerzen und geht
    // weit weg, B zuendet die fuenfte und ruft den Wendigo (4), B allein wird gewittert, Host stellt sich dazu (2); Krampus,
    // haessliche Perchta und Yule Cat ohne Opfer (beide geschont, volle Dauer, 2); die schoene Perchta, B vereist an einer
    // falschen Kerze, dann das Meeting des Plans (6). Runde 2: schoene Perchta, Mordversuch des Impostors (5); der Krampus holt
    // B (3) und bleibt bis zum Ende stehen (2). Hostwechsel (7) geht in diesem Aufbau nicht: ein lokales Spiel hat den Host
    // als Server, geht er, ist die Runde fuer alle zu Ende. Die Uebernahme eines Wesens stellt der Freeplay-Selbsttest nach
    // (Schritte 9c und 9d); der echte Wechsel laesst sich nur in einer Online-Runde sehen.

    private static Duo _duo;
    private const byte DuoSub = 250;      // Testnachricht in Cold Cases Modul 246, nur mit UC_COLDCASE_DIAG=summon registriert

    /// <summary>Schritte mit Wartezeit oder Bedingung, wie im Selbsttest; man darf hinten anhaengen, waehrend er laeuft.</summary>
    private sealed class Seq
    {
        private readonly List<(float Delay, Action Do, Func<bool> Until, string Name, float Limit)> _l = new();
        private int _i;
        private float _next, _waitSince = -1f;

        private bool Idle => _i >= _l.Count;

        internal void Add(float delay, Action a, string name = null)
        {
            if (Idle) _next = Time.time + delay;
            _l.Add((delay, a, null, name, 0f));
        }

        internal void Wait(Func<bool> until, string name, float limit)
        {
            if (Idle) _next = Time.time;
            _l.Add((0f, null, until, name, limit));
        }

        internal void Tick(float now, Action<string> fail)
        {
            for (int guard = 0; guard < 8 && _i < _l.Count && now >= _next; guard++)
            {
                var s = _l[_i];
                if (s.Until != null)
                {
                    if (_waitSince < 0f) _waitSince = now;
                    bool ok;
                    try { ok = s.Until(); } catch { ok = false; }
                    if (!ok && now - _waitSince < s.Limit) return;
                    if (!ok) fail($"timeout waiting for {s.Name}");
                    _waitSince = -1f;
                }
                else
                {
                    try { s.Do?.Invoke(); }
                    catch (Exception e) { fail($"step {_i} {s.Name}: {e.Message}"); }
                }
                _i++;
                _next = now + (_i < _l.Count ? _l[_i].Delay : 0f);
            }
        }
    }

    private sealed class Duo
    {
        internal static bool Wanted
        {
            get
            {
                try
                {
                    return string.Equals(Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG"), "summon", StringComparison.OrdinalIgnoreCase)
                           && AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode != NetworkModes.FreePlay;
                }
                catch { return false; }
            }
        }

        private static readonly Vector2 Far = new(13.5f, -1.5f);                 // Ostflur, weit weg vom Kreis
        private static readonly Vector2 Stand = Center + new Vector2(0f, -1.8f);

        private readonly bool _host;
        private readonly string _who;
        private readonly Seq _seq = new();
        private readonly HashSet<byte> _spare = new();
        private PlayerControl _lp, _b;
        private byte _bId = 255;
        private bool _planned, _hello, _gotCue;
        private float _stable = -1f, _nextHello;
        private string _attemptRes = "-";

        // Beobachtung (beide Seiten)
        private bool _wasActive, _wasShield, _wasAlive = true;
        private byte _wasMarked = 255;
        private WinterBeing _obsBeing;
        private byte _obsVariant;
        private float _obsStart, _stormFrom = -1f, _storm, _deathAt = -1f;
        private int _appear;

        // Host
        private readonly List<(WinterBeing B, byte V, float Secs, float Storm)> _mine = new();
        private readonly Dictionary<int, (WinterBeing B, byte V, float Secs, float Storm)> _theirs = new();
        private readonly HashSet<int> _compared = new();
        private readonly Dictionary<string, string> _rep = new();
        private int _ok, _fail;

        internal static bool ReleaseMeeting, ReleaseEnd;
        private static readonly List<(byte Killer, byte Victim, bool Blocked)> Overlays = new();

        internal bool Spares(byte pid) => _spare.Contains(pid);

        internal Duo()
        {
            _host = AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
            _who = _host ? "host" : "client";
            ReleaseMeeting = ReleaseEnd = false;
            Overlays.Clear();
            ColdCaseHandshake.Subs[DuoSub] = (r, sender) =>
            {
                string s;
                try { s = r.ReadString(); } catch { return; }
                try { _duo?.OnMsg(s); } catch (Exception e) { Note("message failed: " + e.Message); }
            };
            InstallOverlayRecorder();
            if (_host) InstallHold();
            Say("armed");
        }

        // ------------------------------------------------------------------ Ausgabe

        private static string Clean(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s ?? "", "done", "d-one", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private static void Note(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} duo: {Clean(s)}");
        private void Say(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} duo {_who}: {Clean(s)}");

        private void Check(string n, string what, bool ok, string detail)
        {
            if (ok) _ok++; else _fail++;
            string s = $"{LogPrefix} duo check {n} {what}: {(ok ? "OK" : "FAIL")} ({Clean(detail)})";
            if (ok) ColdCasePlugin.Logger.LogInfo(s); else ColdCasePlugin.Logger.LogWarning(s);
        }

        private void Shot(string tag)
        {
            try { AtlasMaps.Shot("summonduo", $"{_who}_{tag}"); } catch (Exception e) { Say("shot failed: " + e.Message); }
        }

        private static string N(float x) => x.ToString("0.0", CultureInfo.InvariantCulture);
        private static string N2(float x) => x.ToString("0.00", CultureInfo.InvariantCulture);
        private static string B01(bool b) => b ? "1" : "0";
        private static string OrderStr(int[] o) => o == null ? "-" : string.Join("", o);
        private static string Title(WinterBeing b, byte v) => b switch
        {
            WinterBeing.Perchta => v == 0 ? "Perchta-fair" : "Perchta-ugly",
            WinterBeing.YuleCat => "YuleCat",
            _ => b.ToString(),
        };
        private static int[] Order() => _roundOrder ?? EnsureOrder();

        private static Dictionary<string, string> Kv(string s)
        {
            var d = new Dictionary<string, string>();
            if (s == null) return d;
            foreach (var t in s.Split(' '))
            {
                int i = t.IndexOf('=');
                if (i > 0) d[t.Substring(0, i)] = t.Substring(i + 1);
            }
            return d;
        }
        private static string V(Dictionary<string, string> d, string k) => d.TryGetValue(k, out var v) ? v : "?";
        private string[] Rep(string key) => _rep.TryGetValue(key, out var s) ? s.Split(' ') : Array.Empty<string>();
        private static string Get(string[] a, int i) => i < a.Length ? a[i] : "-";

        private static void Send(string s)
        {
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null) return;
            try
            {
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write(DuoSub);
                w.Write(s);
                ac.FinishRpcImmediately(w);
            }
            catch (Exception e) { Note("send failed: " + e.Message); }
        }

        private void SnapMe(Vector2 feet)
        {
            try
            {
                Vector2 off = _lp.GetTruePosition() - (Vector2)_lp.transform.position;
                _lp.NetTransform.RpcSnapTo(feet - off);
            }
            catch (Exception e) { Say("snap failed: " + e.Message); }
        }

        private string StateStr()
        {
            var lp = PlayerControl.LocalPlayer;
            float now = Time.time;
            var frozen = FrozenUntil.Where(kv => now < kv.Value).Select(kv => kv.Key).OrderBy(x => x).ToList();
            return $"active={B01(BeingActive)} being={(BeingActive ? Title(_being, _variant) : "-")} shield={B01(GroupShield)} " +
                   $"frozen={(frozen.Count == 0 ? "-" : string.Join(".", frozen))} cold={B01(_cold)} lit={_litMask} locked={B01(now < _lockedUntil)} " +
                   $"moveable={B01(lp != null && lp.moveable)} canmove={B01(lp != null && lp.CanMove)} alive={B01(Alive(lp))} " +
                   $"meeting={B01(MeetingHud.Instance != null)} storm={N(_blizzard)}";
        }

        private (int, int) CompleteHalf()
        {
            int total = TasksTotal(_lp), need = (total + 1) / 2, n = TasksDone(_lp);
            try
            {
                var tasks = _lp.myTasks;
                for (int i = 0; i < tasks.Count && n < need; i++)
                {
                    var t = tasks[i];
                    if (t == null || t.IsComplete || t.TryCast<NormalPlayerTask>() == null) continue;
                    _lp.RpcCompleteTask(t.Id);
                    n++;
                }
            }
            catch (Exception e) { Say("tasks: " + e.Message); }
            return (n, total);
        }

        // ------------------------------------------------------------------ Takt

        internal void Tick(float now)
        {
            _lp = PlayerControl.LocalPlayer;
            if (_lp == null) return;
            try { Observe(now); } catch (Exception e) { LogOnce("duo observe", e); }
            if (!_host)
            {
                if (!_gotCue && now >= _nextHello && _lp.CanMove) { _nextHello = now + 2f; Send("rep hello"); }
                _seq.Tick(now, s => Say("FAIL " + s));
                return;
            }
            if (!_planned)
            {
                bool meeting = MeetingHud.Instance != null || ExileController.Instance != null;
                if (meeting || !_lp.CanMove || !_hello) { _stable = -1f; return; }
                if (_stable < 0f) { _stable = now; return; }
                if (now - _stable < 1f) return;
                _b = null;
                foreach (var p in PlayerControl.AllPlayerControls)
                    if (p != null && p != _lp && (_b == null || p.PlayerId < _b.PlayerId)) _b = p;
                if (_b == null) return;
                _bId = _b.PlayerId;
                _planned = true;
                try { Plan(); }
                catch (Exception e) { Check("-", "script plan", false, e.ToString()); ReleaseMeeting = ReleaseEnd = true; }
            }
            _seq.Tick(now, s => Check("-", "script", false, s));
        }

        /// <summary>Was jede Seite selbst sieht: Auftritte (Dauer, Sturm), Heulen und Schonung, Schild, eigener Tod.</summary>
        private void Observe(float now)
        {
            bool act = BeingActive;
            if (act && !_wasActive)
            {
                _obsBeing = _being; _obsVariant = _variant; _obsStart = now; _storm = 0f; _stormFrom = -1f;
                Say($"{Title(_being, _variant)} appears (#{_appear}), summoner {_summoner}");
            }
            if (act)
            {
                if (_blizzard > 0.5f) { if (_stormFrom < 0f) _stormFrom = now; }
                else if (_stormFrom >= 0f) { _storm += now - _stormFrom; _stormFrom = -1f; }
            }
            if (!act && _wasActive)
            {
                if (_stormFrom >= 0f) { _storm += now - _stormFrom; _stormFrom = -1f; }
                float secs = now - _obsStart;
                int i = _appear++;
                Say($"{Title(_obsBeing, _obsVariant)} gone after {N(secs)} s active (#{i}), storm over half strength {N(_storm)} s");
                if (_host) { _mine.Add((_obsBeing, _obsVariant, secs, _storm)); Compare(i); }
                else Send($"rep dur {i} {(byte)_obsBeing} {_obsVariant} {N2(secs)} {N2(_storm)}");
            }
            _wasActive = act;

            byte me = _lp.PlayerId;
            if (_marked != _wasMarked)
            {
                if (_marked == me) { Say("the Wendigo scents me (howl)"); if (!_host) Send("rep howl"); Shot("howl"); }
                else if (_wasMarked == me && act && Alive(_lp)) { Say("the Wendigo lost me (spared)"); if (!_host) Send("rep spared"); }
                _wasMarked = _marked;
            }
            if (GroupShield != _wasShield)
            {
                _wasShield = GroupShield;
                Say($"Perchta's shield {(GroupShield ? "up" : "gone")}");
                if (!GroupShield && !_host) Send("rep shieldgone");
            }
            bool alive = Alive(_lp);
            if (_wasAlive && !alive) { _deathAt = now; Say("I died"); }
            _wasAlive = alive;
            if (_deathAt >= 0f && now - _deathAt > 1.2f)
            {
                _deathAt = -1f;
                DeathReport();
            }
        }

        private void DeathReport()
        {
            byte me = _lp.PlayerId;
            bool known = VictimBy.TryGetValue(me, out var by);
            string line;
            try { line = RoleInfo.GetRolesString(_lp, false, false) ?? "null"; } catch (Exception e) { line = "error " + e.Message; }
            line = line.Replace('\n', ' ').Replace('\r', ' ');
            int calls = 0, shown = 0;
            foreach (var o in Overlays) if (o.Victim == me) { calls++; if (!o.Blocked) shown++; }
            Say($"after my death: victim of {(known ? Name(by) : "nothing known")}, role line '{line}', kill scenes against me {calls} (shown {shown})");
            Shot("dead");
            if (!_host) Send($"rep death {(known ? (byte)by : 255)} {shown} {calls} {line}");
        }

        // ------------------------------------------------------------------ Nachrichten

        private void OnMsg(string s)
        {
            var a = s.Split(' ');
            if (a.Length < 2) return;
            if (!_host && a[0] == "do") { _gotCue = true; Cue(a); return; }
            if (!_host || a[0] != "rep") return;
            string key = a[1];
            if (key == "hello")
            {
                if (!_hello) { _hello = true; Say("B is ready"); }
                Send("do hi");
                return;
            }
            if (key == "state" && a.Length > 2) key = "state:" + a[2];
            _rep[key] = s;
            Say("B reports: " + s.Substring(4));
            if (a[1] == "dur" && a.Length >= 7 && int.TryParse(a[2], out int i) && byte.TryParse(a[3], out byte b) && byte.TryParse(a[4], out byte v)
                && float.TryParse(a[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float secs)
                && float.TryParse(a[6], NumberStyles.Float, CultureInfo.InvariantCulture, out float storm))
            {
                _theirs[i] = ((WinterBeing)b, v, secs, storm);
                Compare(i);
            }
        }

        /// <summary>B: ein Auftrag des Hosts, hinten an die eigene Schrittliste.</summary>
        private void Cue(string[] a)
        {
            string cmd = a[1];
            int Arg(int i) => a.Length > i && int.TryParse(a[i], out int v) ? v : -1;
            float ArgF(int i) => a.Length > i && float.TryParse(a[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
            switch (cmd)
            {
                case "read":
                    _seq.Add(0f, () => SnapMe(BookSpot + new Vector2(0.5f, -0.35f)));
                    _seq.Add(0.6f, RequestRead);
                    _seq.Wait(() => BookOpen, "the book", 3f);
                    _seq.Add(0.3f, () =>
                    {
                        Say($"book open {BookOpen}, order {OrderStr(_roundOrder)}, reader {Readers.Contains(_lp.PlayerId)}");
                        Shot("book");
                        Send($"rep read {B01(BookOpen)} {OrderStr(_roundOrder)} {B01(Readers.Contains(_lp.PlayerId))}");
                    });
                    _seq.Add(0.8f, CloseBook);
                    return;
                case "light":
                {
                    int k = Arg(2);
                    if (k < 0 || k > 4) return;
                    _seq.Add(0f, () => SnapMe(CandlePos[k] + new Vector2(0f, -0.35f)));
                    _seq.Add(0.5f, () => RequestLight(k));
                    _seq.Add(0.8f, () =>
                    {
                        Say($"lit candle {k}: mask {_litMask}, frozen {IsFrozen(_lp.PlayerId)}, moveable {_lp.moveable}");
                        Send($"rep lit {k} {_litMask} {B01(IsFrozen(_lp.PlayerId))} {B01(_lp.moveable)}");
                    });
                    return;
                }
                case "call":
                {
                    int k = Arg(2), b = Arg(3);
                    if (k < 0 || k > 4 || b < 0 || b > 3) return;
                    _seq.Add(0f, () => SnapMe(CandlePos[k] + new Vector2(0f, -0.35f)));
                    _seq.Add(0.5f, () => RequestLight(k));
                    _seq.Wait(() => _litMask == 31, "all five candles", 3f);
                    _seq.Add(0.4f, () =>
                    {
                        bool chooser = ChooserOpen;
                        Say($"all five candles burn, chooser open {chooser}, calling {Name((WinterBeing)b)}");
                        Shot("chooser");
                        RequestCall((WinterBeing)b);
                        Send($"rep called {B01(chooser)} {_litMask}");
                    });
                    return;
                }
                case "move":
                    _seq.Add(0f, () =>
                    {
                        Say($"after the ice: canMove {_lp.CanMove}, moveable {_lp.moveable}, frozen {IsFrozen(_lp.PlayerId)}");
                        Send($"rep move {B01(_lp.CanMove)} {B01(_lp.moveable)} {B01(IsFrozen(_lp.PlayerId))}");
                    });
                    return;
                case "rearm":
                    _seq.Add(0f, () => { DiagRearm(); Say("circle rearmed for the next test"); });
                    return;
                case "tasks":
                    _seq.Add(0f, () =>
                    {
                        var (n, t) = CompleteHalf();
                        Say($"completed tasks: {n} of {t}");
                        Send($"rep tasks {n} {t}");
                    });
                    return;
                case "attempt":
                {
                    int pid = Arg(2);
                    _seq.Add(0f, () =>
                    {
                        var t = Player((byte)pid);
                        MurderAttemptResult r = MurderAttemptResult.PerformKill;
                        try { r = Helpers.checkMuderAttempt(_lp, t); } catch (Exception e) { Say("attempt: " + e.Message); }
                        Say($"kill attempt on player {pid} under Perchta's shield: {r}, shield now {GroupShield}");
                        Send($"rep attempt {r} {B01(GroupShield)}");
                    });
                    return;
                }
                case "snap":
                {
                    var to = new Vector2(ArgF(2), ArgF(3));
                    _seq.Add(0f, () => SnapMe(to));
                    _seq.Add(0.5f, () => { var p = _lp.GetTruePosition(); Send($"rep at {N2(p.x)} {N2(p.y)}"); });
                    return;
                }
                case "state":
                {
                    string tag = a.Length > 2 ? a[2] : "-";
                    _seq.Add(0f, () =>
                    {
                        string st = StateStr();
                        Say($"state {tag}: {st}");
                        Shot(tag);
                        Send($"rep state {tag} {st}");
                    });
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ Host: Vergleich und Plan

        private void Compare(int i)
        {
            if (_compared.Contains(i) || i >= _mine.Count || !_theirs.TryGetValue(i, out var t)) return;
            _compared.Add(i);
            var m = _mine[i];
            bool same = m.B == t.B && m.V == t.V;
            float d = Mathf.Abs(m.Secs - t.Secs);
            Check("2", $"{Title(m.B, m.V)} (#{i}) visible at B as long as at A", same && d <= 1.5f,
                $"A {N(m.Secs)} s, B {N(t.Secs)} s, diff {N(d)} s{(same ? "" : ", B saw " + Title(t.B, t.V))}");
            if (m.B == WinterBeing.Wendigo)
                Check("2", $"Wendigo storm (#{i}) holds at B", t.Storm >= 18f && Mathf.Abs(m.Storm - t.Storm) <= 1.5f,
                    $"A {N(m.Storm)} s, B {N(t.Storm)} s over half strength, want about 20 s");
        }

        private void Ask(Func<string> cmd, string key, float limit)
        {
            _seq.Add(0f, () => { _rep.Remove(key); Send("do " + cmd()); });
            _seq.Wait(() => _rep.ContainsKey(key), "B: " + key, limit);
        }

        private void Cue(string cmd) => _seq.Add(0f, () => Send("do " + cmd));

        private void SpareBoth() => _seq.Add(0f, () => { _spare.Clear(); _spare.Add(_lp.PlayerId); _spare.Add(_bId); });
        private void SpareHost() => _seq.Add(0f, () => { _spare.Clear(); _spare.Add(_lp.PlayerId); });

        private void HostRead()
        {
            _seq.Add(0.2f, () => SnapMe(BookSpot + new Vector2(0.5f, -0.35f)));
            _seq.Add(0.6f, RequestRead);
            _seq.Add(0.8f, () => { Say($"host read the book: open {BookOpen}, order {OrderStr(_roundOrder)}"); CloseBook(); });
        }

        private void LightHost(int n)
        {
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                _seq.Add(0.45f, () => SnapMe(CandlePos[Order()[idx]] + new Vector2(0f, -0.35f)));
                _seq.Add(0.25f, () => RequestLight(Order()[idx]));
            }
            _seq.Add(0.3f, () =>
            {
                int want = 0;
                for (int i = 0; i < n; i++) want |= 1 << Order()[i];
                if (_litMask != want) Say($"candles after the host lit {n}: mask {_litMask}, want {want}");
            });
        }

        /// <summary>Kerzen und Ruf: vom Host allein oder (byB) vier vom Host, die fuenfte und der Ruf von B.</summary>
        private void Summon(bool byB, WinterBeing b)
        {
            if (byB)
            {
                LightHost(4);
                Ask(() => $"call {Order()[4]} {(int)b}", "called", 8f);
            }
            else
            {
                LightHost(5);
                _seq.Add(0.3f, () => RequestCall(b));
            }
            _seq.Wait(() => BeingActive, Name(b), 3f);
        }

        /// <summary>Kreis fuer das naechste Wesen frei machen, beim Host und bei B.</summary>
        private void Rearm()
        {
            _seq.Add(1.0f, () => { DiagRearm(); Say("circle rearmed for the next test"); });
            Cue("rearm");
        }

        /// <summary>Ein Wesen ohne Opfer (beide geschont): es laeuft seine volle Zeit, B misst mit.</summary>
        private void Unharmed(WinterBeing b, float limit)
        {
            SpareBoth();
            Summon(false, b);
            _seq.Add(3.0f, () => { Say($"{Title(_being, _variant)} at {N(_pos.x)},{N(_pos.y)}"); Shot(Title(_being, _variant)); });
            string tag = "being" + (int)b;
            Ask(() => "state " + tag, "state:" + tag, 4f);
            _seq.Wait(() => !BeingActive, Name(b) + " gone", limit);
            Rearm();
        }

        private void Plan()
        {
            bool hostImp = IsImp(_lp), bImp = IsImp(_b);
            var fair = !hostImp ? _lp : (!bImp ? _b : null);
            bool fairB = fair == _b;
            var killer = bImp ? _b : _lp;
            var target = killer == _lp ? _b : _lp;
            Say($"plan: B is player {_bId}, host impostor {hostImp}, B impostor {bImp}, fair summoner {(fair == null ? "none" : fairB ? "B" : "host")}, " +
                $"shield test: {(killer == _lp ? "host" : "B")} attacks {(target == _lp ? "host" : "B")}");

            // ---------------------------------------------------------- Runde 1
            // 1. B handelt: Buch, richtige Kerze, falsche Kerze, danach wieder beweglich
            HostRead();
            Ask(() => "read", "read", 8f);
            _seq.Add(0.1f, () =>
            {
                var r = Rep("read");
                string o = OrderStr(_roundOrder);
                bool ok = Get(r, 2) == "1" && Get(r, 3) == o && Get(r, 4) == "1" && Readers.Contains(_bId);
                Check("1a", "B reads the book (request to the host, answer comes back)", ok,
                    $"B book open {Get(r, 2)}, B order {Get(r, 3)}, host order {o}, B reader at B {Get(r, 4)}, at host {Readers.Contains(_bId)}");
            });
            Ask(() => $"light {Order()[0]}", "lit", 5f);
            _seq.Add(0.1f, () =>
            {
                var r = Rep("lit");
                int want = 1 << Order()[0];
                bool ok = _litMask == want && Get(r, 3) == want.ToString() && _lastLighter == _bId;
                Check("1b", "B lights the right candle, A and B show the same candles", ok,
                    $"candle {Order()[0]}, mask at A {_litMask} (lighter {_lastLighter}), at B {Get(r, 3)}, want {want}");
            });
            Ask(() => $"light {Order()[2]}", "lit", 5f);
            _seq.Add(0.1f, () =>
            {
                var r = Rep("lit");
                bool ok = _litMask == 0 && IsFrozen(_bId) && Get(r, 3) == "0" && Get(r, 4) == "1" && Get(r, 5) == "0";
                Check("1c", "B lights a wrong candle: B frozen, candles out at A and B", ok,
                    $"mask at A {_litMask}, A sees B frozen {IsFrozen(_bId)}, mask at B {Get(r, 3)}, B frozen {Get(r, 4)}, B moveable {Get(r, 5)}");
                Shot("wrong_candle");
            });
            _seq.Add(5.6f, () => { });
            Ask(() => "move", "move", 4f);
            _seq.Add(0.1f, () =>
            {
                var r = Rep("move");
                bool ok = Get(r, 2) == "1" && Get(r, 3) == "1" && Get(r, 4) == "0" && !IsFrozen(_bId);
                Check("1d", "B can move again after the ice", ok,
                    $"B canMove {Get(r, 2)}, moveable {Get(r, 3)}, frozen {Get(r, 4)}, A sees B frozen {IsFrozen(_bId)}");
            });

            // 4. und 2. B ruft den Wendigo; B steht allein, wird gewittert, der Host stellt sich dazu
            _seq.Wait(() => Time.time >= _lockedUntil && KillsAllowed(Time.time), "circle unlocked and 20 s round start", 40f);
            SpareHost();
            _seq.Add(0f, () => { _rep.Remove("howl"); _rep.Remove("spared"); });
            LightHost(4);
            _seq.Add(0.3f, () => SnapMe(Far));
            Ask(() => $"call {Order()[4]} {(int)WinterBeing.Wendigo}", "called", 8f);
            _seq.Wait(() => BeingActive, "the Wendigo", 3f);
            _seq.Add(1.0f, () => { });
            Ask(() => "state call", "state:call", 4f);
            _seq.Add(0f, () =>
            {
                var r = Rep("called");
                var st = Kv(_rep.TryGetValue("state:call", out var s) ? s : null);
                bool ok = BeingActive && _being == WinterBeing.Wendigo && _summoner == _bId && Get(r, 2) == "1" && V(st, "being") == "Wendigo";
                Check("4", "B lights the last candle and calls (SubCall), the host starts the being, both see it", ok,
                    $"at A {(BeingActive ? Title(_being, _variant) : "none")} called by {_summoner} (B is {_bId}), B's chooser opened {Get(r, 2)}, B sees {V(st, "being")}");
                Shot("wendigo");
            });
            _seq.Wait(() => _marked == _bId || !BeingActive, "the Wendigo scenting B", 12f);
            // erst 0,8 s nach dem Wittern dazustellen (Frist 4 s): im selben Bild kamen Heulen und Loslassen bei B in einem
            // Paket an, und B's Beobachter (Vergleich je Bild) sah keinen der beiden Wechsel (Lauf 12.12.)
            _seq.Add(0.8f, () =>
            {
                bool marked = _marked == _bId;
                Say($"Wendigo marked {_marked}, host joins B: {marked}");
                if (marked && _b != null) SnapMe(_b.GetTruePosition() + new Vector2(0.7f, 0f));
            });
            _seq.Wait(() => _rep.ContainsKey("howl"), "B seeing the howl", 3f);
            _seq.Add(0f, () => Check("2", "B sees the Wendigo's howl (EvHowl)", _rep.ContainsKey("howl"), _rep.ContainsKey("howl") ? "reported by B" : "B reported nothing"));
            _seq.Wait(() => _rep.ContainsKey("spared"), "B seeing the sparing", 5f);
            _seq.Add(0f, () => Check("2", "B sees the Wendigo let go when the host joins", _rep.ContainsKey("spared") && _marked != _bId && Alive(_b),
                $"B reported it {_rep.ContainsKey("spared")}, marked at A {_marked}, B alive {Alive(_b)}"));
            _seq.Add(3.0f, () => Shot("wendigo_pair"));
            Ask(() => "state storm", "state:storm", 4f);
            _seq.Wait(() => !BeingActive, "the Wendigo leaving", 30f);
            Rearm();

            // 2. Krampus, haessliche Perchta und Yule Cat ohne Opfer: volle Dauer, B misst mit
            Unharmed(WinterBeing.Krampus, 40f);
            Unharmed(WinterBeing.Perchta, 40f);
            Unharmed(WinterBeing.YuleCat, 75f);

            // 6. Schoene Perchta (Schild), B vereist an einer falschen Kerze, dann das Meeting des Plans
            if (fair == null) _seq.Add(0f, () => Check("5", "a crew player for Perchta's fair face", false, "both players are impostors"));
            else if (fairB) Ask(() => "tasks", "tasks", 5f);
            else _seq.Add(0f, () => { var (n, t) = CompleteHalf(); Say($"host completed tasks: {n} of {t}"); });
            _seq.Wait(() => fair == null || (TasksTotal(fair) > 0 && TasksDone(fair) * 2 >= TasksTotal(fair)), "half of the summoner's tasks", 6f);
            _seq.Add(0.2f, () => Say($"fair summoner tasks {(fair != null ? TasksDone(fair) : 0)} of {(fair != null ? TasksTotal(fair) : 0)}"));
            SpareBoth();
            Summon(fairB, WinterBeing.Perchta);
            _seq.Add(0.2f, () =>
            {
                Say($"Perchta's face {(_variant == 0 ? "fair" : "ugly")}, shield {GroupShield}; circle opened again, being and shield stay");
                _cold = false; _litMask = 0; _lockedUntil = 0f; _step = 0;
            });
            Ask(() => $"light {Order()[1]}", "lit", 5f);
            _seq.Wait(() => IsFrozen(_bId), "B frozen", 2f);
            Ask(() => "state pre", "state:pre", 3f);
            _seq.Add(0f, () =>
            {
                var st = Kv(_rep.TryGetValue("state:pre", out var s) ? s : null);
                bool okA = BeingActive && GroupShield && IsFrozen(_bId);
                bool okB = V(st, "active") == "1" && V(st, "shield") == "1" && V(st, "frozen") == _bId.ToString();
                Check("6a", "before the meeting: being, ice and shield at A and B", okA && okB, $"A: {StateStr()} | B: {Rest(s)}");
                Shot("before_meeting");
                ReleaseMeeting = true;
                Say("the plan's meeting is released");
            });
            _seq.Wait(() => MeetingHud.Instance != null, "the plan's meeting", 30f);
            _seq.Add(1.5f, () => { });
            Ask(() => "state meet", "state:meet", 4f);
            _seq.Add(0f, () =>
            {
                var st = Kv(_rep.TryGetValue("state:meet", out var s) ? s : null);
                bool okA = !BeingActive && !GroupShield && !IsFrozen(_bId) && !_cold && _litMask == 0;
                bool okB = V(st, "active") == "0" && V(st, "shield") == "0" && V(st, "frozen") == "-" && V(st, "cold") == "0" && V(st, "lit") == "0";
                Check("6b", "in the meeting: being, ice and shield gone at A and B", okA && okB, $"A: {StateStr()} | B: {Rest(s)}");
                Shot("meeting");
            });
            _seq.Wait(() => MeetingHud.Instance == null && ExileController.Instance == null && _lp.CanMove, "the end of the plan's meeting", 120f);
            _seq.Add(2.5f, () => { });
            Ask(() => "state after", "state:after", 4f);
            _seq.Add(0f, () =>
            {
                var st = Kv(_rep.TryGetValue("state:after", out var s) ? s : null);
                bool okA = !BeingActive && !GroupShield && !_cold && _litMask == 0 && Time.time >= _lockedUntil && !IsFrozen(_bId);
                bool okB = V(st, "active") == "0" && V(st, "shield") == "0" && V(st, "frozen") == "-" && V(st, "cold") == "0" && V(st, "lit") == "0"
                           && V(st, "locked") == "0" && V(st, "moveable") == "1" && V(st, "canmove") == "1";
                Check("6c", "after the meeting: circle free again at A and B, B can move", okA && okB, $"A: {StateStr()} | B: {Rest(s)}");
            });

            // ---------------------------------------------------------- Runde 2
            // 5. Schoene Perchta, dann der Mordversuch des Impostors (die Startschilde endeten mit dem Meeting)
            HostRead();
            if (fairB) Ask(() => "read", "read", 8f);
            SpareBoth();
            Summon(fairB, WinterBeing.Perchta);
            _seq.Wait(() => GroupShield, "the shield", 2f);
            _seq.Add(0.5f, () => { });
            Ask(() => "state shield", "state:shield", 3f);
            _seq.Add(0f, () => _rep.Remove("shieldgone"));
            if (killer == _lp)
                _seq.Add(0.1f, () =>
                {
                    MurderAttemptResult r = MurderAttemptResult.PerformKill;
                    try { r = Helpers.checkMuderAttempt(_lp, target); } catch (Exception e) { Say("attempt: " + e.Message); }
                    _attemptRes = r.ToString();
                    Say($"host's kill attempt on B under Perchta's shield: {r}, shield now {GroupShield}");
                });
            else Ask(() => $"attempt {target.PlayerId}", "attempt", 4f);
            _seq.Add(1.0f, () => { });
            Ask(() => "state shield2", "state:shield2", 3f);
            _seq.Add(0f, () =>
            {
                string res = killer == _lp ? _attemptRes : Get(Rep("attempt"), 2);
                var before = Kv(_rep.TryGetValue("state:shield", out var s1) ? s1 : null);
                var after = Kv(_rep.TryGetValue("state:shield2", out var s2) ? s2 : null);
                bool sawB = killer == _b || _rep.ContainsKey("shieldgone");
                bool ok = res == "BlankKill" && V(before, "shield") == "1" && !GroupShield && V(after, "shield") == "0" && Alive(target) && sawB && _variant == 0;
                Check("5", "after the fair Perchta the first attack on a crewmate fails at A and B, the shield is gone at both", ok,
                    $"face {(_variant == 0 ? "fair" : "ugly")}, attacker {(killer == _lp ? "A" : "B")} got {res}, shield at B before {V(before, "shield")}, after: A {B01(GroupShield)}, B {V(after, "shield")}, " +
                    $"target alive {Alive(target)}, B saw it break {sawB}");
            });
            _seq.Wait(() => !BeingActive, "Perchta leaving", 12f);
            Rearm();

            // 3. und 2. Der Krampus holt B (der Host ist geschont) und bleibt danach bis zum Ende stehen
            _seq.Wait(() => KillsAllowed(Time.time), "20 s round start", 40f);
            SpareHost();
            Ask(() => $"snap {N2(Stand.x)} {N2(Stand.y)}", "at", 4f);
            LightHost(5);
            _seq.Add(0.3f, () => RequestCall(WinterBeing.Krampus));
            _seq.Add(0.3f, () => SnapMe(Far));
            _seq.Wait(() => !Alive(_b) || !BeingActive, "the Krampus taking B", 30f);
            _seq.Add(0.3f, () => { Say($"B alive {Alive(_b)}, victim of {(VictimBy.TryGetValue(_bId, out var hb) ? Name(hb) : "-")}"); Shot("krampus_take"); });
            _seq.Wait(() => _rep.ContainsKey("death"), "B's death report", 6f);
            _seq.Add(0f, () =>
            {
                var r = Rep("death");
                string line = r.Length > 5 ? string.Join(" ", r.Skip(5)) : "";
                bool byOk = Get(r, 2) == ((byte)WinterBeing.Krampus).ToString();
                bool lineOk = line.Contains(DeathLine(WinterBeing.Krampus)) && !line.Contains("killed by");
                bool sceneOk = Get(r, 3) == "0";
                bool hostOk = !Alive(_b) && VictimBy.TryGetValue(_bId, out var hb) && hb == WinterBeing.Krampus;
                Check("3", "B taken by the Krampus: B shows the being's death line and no murder scene against itself", byOk && lineOk && sceneOk && hostOk,
                    $"B: victim of {Get(r, 2)}, kill scenes against B shown {Get(r, 3)} of {Get(r, 4)}, role line '{line}'; A: B dead {!Alive(_b)}, victim of the Krampus {hostOk}");
            });
            _seq.Add(2.5f, () =>
            {
                var ac = AmongUsClient.Instance;
                bool running = ShipStatus.Instance != null && ac != null && ac.GameState == InnerNet.InnerNetClient.GameStates.Started;
                Check("3b", "the death does not end the round (blocked for the test)", running, $"ship {ShipStatus.Instance != null}, state {(ac != null ? ac.GameState.ToString() : "-")}");
            });
            _seq.Wait(() => !BeingActive, "the Krampus leaving", 40f);
            _seq.Add(2.0f, () =>
            {
                for (int i = 0; i < _mine.Count; i++)
                    if (!_compared.Contains(i)) Check("2", $"{Title(_mine[i].B, _mine[i].V)} (#{i}) measured at B", false, "B reported no duration");
                _spare.Clear();
                Say($"summary: {_ok} OK, {_fail} FAIL; check 7 (host change) not run: a local game ends when its host leaves");
                Shot("summary");
                ReleaseEnd = true;
            });
        }

        private static string Rest(string s) => s == null ? "nothing" : (s.Length > 4 ? s.Substring(4) : s);

        // ------------------------------------------------------------------ Kill-Szenen mitschreiben (alle Clients)

        private static Harmony _rec;

        private static void InstallOverlayRecorder()
        {
            if (_rec != null) return;
            try
            {
                var m = AccessTools.Method(typeof(KillOverlay), nameof(KillOverlay.ShowKillAnimation), new[] { typeof(NetworkedPlayerInfo), typeof(NetworkedPlayerInfo) });
                var pre = AccessTools.Method(typeof(Duo), nameof(OverlayRec));
                if (m == null || pre == null) { Note("kill scene recorder: method not found"); return; }
                _rec = new Harmony("unknowns.coldcase.summon.duorec");
                _rec.Patch(m, prefix: new HarmonyMethod(pre) { priority = Priority.First + 100 });
            }
            catch (Exception e) { Note("kill scene recorder not installed: " + e.Message); }
        }

        private static void OverlayRec(NetworkedPlayerInfo __0, NetworkedPlayerInfo __1)
        {
            try
            {
                if (__0 == null || __1 == null) return;
                bool hidden = __0.PlayerId == __1.PlayerId && VictimBy.ContainsKey(__1.PlayerId);
                Overlays.Add((__0.PlayerId, __1.PlayerId, hidden));
                Note($"kill scene requested: killer {__0.PlayerId}, victim {__1.PlayerId}, {(hidden ? "hidden" : "shown")}");
            }
            catch { }
        }

        // ------------------------------------------------------------------ Meeting und Rundenende des Plans anhalten (nur Host)

        private static Harmony _hold;
        private static bool _passing;

        private static void InstallHold()
        {
            if (_hold != null) return;
            try
            {
                var t = AccessTools.TypeByName("DuoTest.DuoHost");
                var mt = t != null ? AccessTools.Method(t, "MeetingTest") : null;
                var er = t != null ? AccessTools.Method(t, "EndRound") : null;
                var pre = AccessTools.Method(typeof(Duo), nameof(HoldPrefix));
                if (mt == null || er == null || pre == null) { Note("DuoTest plan not found, nothing held"); return; }
                _hold = new Harmony("unknowns.coldcase.summon.duohold");
                _hold.Patch(mt, prefix: new HarmonyMethod(pre));
                _hold.Patch(er, prefix: new HarmonyMethod(pre));
                Note("the plan's meeting and round end wait for this test");
            }
            catch (Exception e) { Note("hold not installed: " + e.Message); }
        }

        private static bool HoldPrefix(MethodBase __originalMethod, object[] __args, ref IEnumerator __result)
        {
            if (_passing) return true;
            __result = HoldThen(__originalMethod, __args);
            return false;
        }

        private static IEnumerator HoldThen(MethodBase m, object[] args)
        {
            bool meeting = m.Name == "MeetingTest";
            float t0 = Time.realtimeSinceStartup, limit = meeting ? 480f : 300f;
            Note($"the plan reached {m.Name}, held");
            while (Time.realtimeSinceStartup - t0 < limit && _built && !(meeting ? ReleaseMeeting : ReleaseEnd)) yield return null;
            Note($"{m.Name} goes on after {N(Time.realtimeSinceStartup - t0)} s{(Time.realtimeSinceStartup - t0 >= limit ? " (time limit)" : "")}");
            IEnumerator inner = null;
            _passing = true;
            try { inner = m.Invoke(null, args) as IEnumerator; }
            catch (Exception e) { Note($"{m.Name} could not be started: {e.Message}"); }
            finally { _passing = false; }
            if (inner != null) yield return inner;
        }
    }
}
