// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// GlacierGondolaDiag - Zwei-Client-Test des Kill- und Meldeschutzes der Gondel auf Glacier Lodge. Nur online mit
// UC_COLDCASE_DIAG=gondola (Skript tools/gondola/duo_gondola.sh [tiering]); angebunden in GlacierGondola.Diag.
//
// Nach dem Meeting des Plans haelt der Test das Rundenende an (Prefix auf DuoTest.DuoHost.EndRound, nur Host) und
// faehrt mit dem Host einmal vom Tal hinauf. Client B ruft vor, waehrend und nach der Fahrt auf seinem eigenen Client
// Helpers.checkMuderAttempt(B, Host), der Host umgekehrt checkMuderAttempt(Host, B). Es wird niemand getoetet: der
// Test liest nur das Ergebnis, MurderPlayer wird nie gerufen.
//
// Ob die Umleitung auf checkMuderAttempt lebt, zeigt ein eigener leerer Postfix (Kanarienvogel wie DetourWatchdog in
// Forgotten Fixes), abgefragt mit checkMuderAttempt(null, ich): TOR bricht dort sofort mit SuppressKill ab, ohne
// Nebenwirkung. Alle Postfixe der Methode haengen an derselben Umleitung, der Kanarienvogel steht also fuer den
// Gondel-Postfix mit. Mit Tiering ruft jede Seite vor der Fahrt die Methode so oft, bis die Umleitung ausfaellt
// (Promotion durch Tiered Compilation), und schreibt, ob GlacierGondola.HealKillPatch beim Fahrtbeginn lief.
//
// Melde-Sperre ohne Leiche: Beobachter auf ReportButton.DoClick (Prefix mit Priority.Last liest __runOriginal, also das
// Urteil aller anderen Prefixe, darunter GlacierGondolaReportButtonPatch) und auf PlayerControl.ReportClosest (dort
// angehalten, es wird nichts gemeldet). Dazu CmdReportDeadBody(null) des Fahrgasts: es darf kein Meeting kommen.
//
// Nachrichten: Modul 246 Sub 251, nur in diesem Modus registriert. B -> Host "rep <was> ...", Host -> B "do <was>".
// Pruefzeilen beim Host: "[ColdCase/Gondola] duo check <nr> <was>: OK|FAIL (...)", am Ende "duo host: summary".

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TheOtherRoles;
using UnityEngine;
using UnknownsAtlas;
using UnknownsCollection;

namespace UnknownsColdCase;

internal sealed class GlacierGondolaDuo
{
    private const string LogPrefix = "[ColdCase/Gondola]";
    internal const byte DuoSub = 251;
    private const string Perform = "PerformKill";

    private static GlacierGondolaDuo _cur;

    private readonly bool _host;
    private readonly string _who;
    private readonly Action<byte> _ride;
    private readonly Action<Vector2> _snap;
    private readonly bool _tiering;
    private readonly Steps _steps = new();
    private readonly Dictionary<string, string[]> _rep = new();
    private readonly Queue<string[]> _cues = new();
    private AtlasFerry _f;
    private PlayerControl _lp;
    private bool _hello, _gotHi, _started, _summary;
    private float _nextHello, _afterMeetingAt = -1f, _lastRunningAt = -99f;
    private int _ok, _fail;

    // Umleitung und Heilung (beide Seiten)
    private bool _armed, _preRideAlive = true, _healRan, _healBefore = true;
    private float _healSeen = float.NaN;
    // Ausfall provozieren (nur mit Tiering)
    private bool _dropping, _dropped, _naturalAlive = true;
    private float _dropUntil, _dropProbeAt;
    private int _dropCalls;
    private Action _dropDone;
    private string _prepMine = "-";

    // Host: eigene Messwerte
    private string _baseD = "-", _baseR = "-";
    private bool _reportedRiding;

    // B: Blick auf die Fahrt
    // (die erste Sekunde nach der Luecke getrennt: dort hing der Fahrgast schon im Lauf von GG sichtbar hinter der Kabine)
    private bool _watch, _rideSeen, _inGap;
    private int _seatSamples, _seatFar, _reSamples, _reFar;
    private float _seatMax, _reMax, _gapEndAt = -99f;
    private int _stopSamples, _stopFar;
    private float _stopMax;
    private Vector2 _lastCar;

    // Kanarienvogel, Melde-Beobachter, Haltepunkt (einmal je Sitzung)
    private static Harmony _canaryH, _obsH, _hold;
    private static long _canary;
    private static bool _obsOn, _obsSeen, _obsRun, _passing;
    private static int _obsClosest;
    private static MethodInfo _cma;
    private static FieldInfo _healAtF;
    private static bool _healAtLooked;
    internal static bool ReleaseEnd, EndHeld;

    internal GlacierGondolaDuo(Action<byte> ride, Action<Vector2> snap)
    {
        _ride = ride;
        _snap = snap;
        _host = AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
        _who = _host ? "host" : "client";
        string tc = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation");
        _tiering = tc != "0";
        ReleaseEnd = EndHeld = false;
        _cur = this;
        ColdCaseHandshake.Subs[DuoSub] = (r, sender) =>
        {
            string s;
            try { s = r.ReadString(); } catch { return; }
            try { _cur?.OnMsg(s); } catch (Exception e) { Note("message failed: " + e.Message); }
        };
        InstallCanary();
        if (_host) { InstallReportObservers(); InstallHold(); }
        Say($"kill guard test armed, tiered compilation {(_tiering ? "on" : "off")} (DOTNET_TieredCompilation={tc ?? "unset"}), " +
            $"canary {(GlacierGondolaDuoSession.Canary ? "from the start (PatchAll)" : _canaryH != null ? "added at the map build" : "missing")}");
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
        try { AtlasMaps.Shot("gondoladuo", $"{_who}_{tag}"); } catch (Exception e) { Say("shot failed: " + e.Message); }
    }

    private static string N(float x) => x.ToString("0.0", CultureInfo.InvariantCulture);
    private static string N2(float x) => x.ToString("0.00", CultureInfo.InvariantCulture);
    private static string B01(bool b) => b ? "1" : "0";
    private static string Get(string[] a, int i) => a != null && i < a.Length ? a[i] : "-";
    private static string Rest(string[] a, int i) => a != null && i < a.Length ? string.Join(" ", a, i, a.Length - i) : "-";
    private static string Alive(string s) => s == "1" ? "alive" : s == "0" ? "dropped" : "?";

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

    private PlayerControl Other()
    {
        foreach (var p in PlayerControl.AllPlayerControls)
            if (p != null && p != _lp && p.Data != null && !p.Data.Disconnected) return p;
        return null;
    }

    private static string Roles(PlayerControl p)
    {
        if (p == null) return "-";
        try { return (RoleInfo.GetRolesString(p, false, true) ?? "null").Replace('\n', ' ').Replace('\r', ' '); }
        catch (Exception e) { return "error " + e.Message; }
    }

    // ------------------------------------------------------------------ Umleitung, Heilung, Pruefaufruf

    private static void InstallCanary()
    {
        _cma ??= AccessTools.Method(typeof(Helpers), nameof(Helpers.checkMuderAttempt));
        if (_canaryH != null || GlacierGondolaDuoSession.Canary) return;      // seit dem Laden da (PatchAll), keine Heilung mehr
        try
        {
            var post = AccessTools.Method(typeof(GlacierGondolaDuo), nameof(CanaryPost));
            if (_cma == null || post == null) { Note("canary: method not found"); return; }
            var h = new Harmony("unknowns.coldcase.gondola.duocanary");
            h.Patch(_cma, postfix: new HarmonyMethod(post));
            _canaryH = h;
        }
        catch (Exception e) { Note("canary not installed: " + e); }
    }

    internal static void CanaryPost() => _canary++;
    private static bool CanaryReady => _canaryH != null || GlacierGondolaDuoSession.Canary;

    /// <summary>Laeuft die Umleitung auf checkMuderAttempt noch? Aufruf ohne Taeter: TOR bricht sofort ab.</summary>
    internal static string ProbeError;

    internal static bool DetourAlive()
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null || !CanaryReady) return false;
        long c = _canary;
        ProbeError = null;
        try { Helpers.checkMuderAttempt(null, lp); }
        catch (Exception e) { ProbeError = $"{e.GetType().Name}: {e.Message}"; }   // dann liefen keine Postfixe: kein Beleg
        return _canary != c;
    }

    internal static float HealAt()
    {
        try
        {
            if (!_healAtLooked)
            {
                _healAtLooked = true;
                _healAtF = typeof(GlacierGondola).GetField("_healAt", BindingFlags.NonPublic | BindingFlags.Static);
                if (_healAtF == null || _healAtF.FieldType != typeof(float)) { _healAtF = null; Note("GlacierGondola._healAt not found, refreshes are not visible"); }
            }
            return _healAtF != null ? (float)_healAtF.GetValue(null) : float.NaN;
        }
        catch { return float.NaN; }
    }

    private static float HealAge() { float h = HealAt(); return float.IsNaN(h) ? -1f : Time.realtimeSinceStartup - h; }

    /// <summary>Die Pruefung wie bei einem Rollen-Kill: direkt (wie TOR und UC) und per Reflection.</summary>
    private static (string D, string R) Attempt(PlayerControl killer, PlayerControl target)
    {
        string d, r;
        try { d = Helpers.checkMuderAttempt(killer, target).ToString(); } catch (Exception e) { d = "error:" + e.GetType().Name; }
        try { r = _cma != null ? _cma.Invoke(null, new object[] { killer, target, false, false, false, false })?.ToString() ?? "null" : "nomethod"; }
        catch (Exception e) { r = "error:" + (e.InnerException ?? e).GetType().Name; }
        return (d, r);
    }

    /// <summary>Heilungen von GlacierGondola.HealKillPatch sehen (Zeitstempel _healAt aendert sich) und den Zustand der
    /// Umleitung direkt davor festhalten: im Testfenster wird jede Frame ohne Fahrgast einmal geprobt.</summary>
    private void WatchHeal()
    {
        float h = HealAt();
        if (float.IsNaN(h)) return;
        if (float.IsNaN(_healSeen)) { _healSeen = h; return; }
        if (h != _healSeen)
        {
            _healSeen = h;
            bool after = DetourAlive();
            if (_armed) { _healRan = true; _healBefore = _preRideAlive; }
            Say($"HealKillPatch ran{(_armed ? " in the test window" : "")}, riderNow {GlacierGondola.RiderNow}, detour before " +
                $"{(_armed ? (_preRideAlive ? "alive" : "dropped") : "not watched")}, after {(after ? "alive" : "dropped")}");
            return;
        }
        if (_armed && !_dropping && GlacierGondola.RiderNow == GlacierGondola.NoRider) _preRideAlive = DetourAlive();
    }

    /// <summary>Vor der Fahrt: Zustand der Umleitung, mit Tiering bis zum Ausfall hochrufen.</summary>
    private void StartPrep(Action done)
    {
        _armed = true;
        _healRan = false;
        _healBefore = true;
        _healSeen = HealAt();
        _naturalAlive = DetourAlive();
        _preRideAlive = _naturalAlive;
        _dropped = false;
        _dropCalls = 0;
        if (!_tiering || !_naturalAlive) { Finish(); return; }
        _dropping = true;
        _dropUntil = Time.time + 12f;
        _dropProbeAt = Time.time + 0.25f;
        _dropDone = done;
        Say("provoking the tiering drop of the detour on Helpers.checkMuderAttempt");

        void Finish() { _prepMine = PrepLine(); done(); }
    }

    private string PrepLine() => $"{B01(_naturalAlive)} {_dropCalls} {B01(_dropped)} {B01(_preRideAlive)} {N(HealAge())}";

    private void DropTick(float now)
    {
        var lp = _lp;
        for (int i = 0; i < 60; i++) { try { Helpers.checkMuderAttempt(null, lp); } catch { } }
        _dropCalls += 60;
        if (now < _dropProbeAt) return;
        _dropProbeAt = now + 0.25f;
        bool alive = DetourAlive();
        if (alive && now < _dropUntil) return;
        _dropping = false;
        _dropped = !alive;
        _preRideAlive = alive;
        Say(_dropped ? $"detour dropped after {_dropCalls} calls" : $"no drop after {_dropCalls} calls in 12 s (the method is probably compiled for good already)");
        _prepMine = PrepLine();
        var d = _dropDone;
        _dropDone = null;
        d?.Invoke();
    }

    private string PrepText(string[] a, int i) =>
        $"detour at the start {Alive(Get(a, i))}, {Get(a, i + 1)} calls to provoke a drop, dropped {(Get(a, i + 2) == "1" ? "yes" : "no")}, " +
        $"right before the ride {Alive(Get(a, i + 3))}, last kill guard refresh {Get(a, i + 4)} s before the prep";

    // ------------------------------------------------------------------ Melde-Knopf beobachten (nur Host)

    private static void InstallReportObservers()
    {
        if (_obsH != null) return;
        try
        {
            var click = AccessTools.Method(typeof(ReportButton), nameof(ReportButton.DoClick));
            var closest = AccessTools.Method(typeof(PlayerControl), "ReportClosest");
            var pre1 = AccessTools.Method(typeof(GlacierGondolaDuo), nameof(ClickObs));
            var pre2 = AccessTools.Method(typeof(GlacierGondolaDuo), nameof(ClosestObs));
            if (click == null || closest == null || pre1 == null || pre2 == null) { Note("report observers: method not found"); return; }
            var h = new Harmony("unknowns.coldcase.gondola.duoreport");
            h.Patch(click, prefix: new HarmonyMethod(pre1) { priority = Priority.Last });
            h.Patch(closest, prefix: new HarmonyMethod(pre2) { priority = Priority.First });
            _obsH = h;
        }
        catch (Exception e) { Note("report observers not installed: " + e.Message); }
    }

    private static void ClickObs(bool __runOriginal)
    {
        if (!_obsOn) return;
        _obsSeen = true;
        _obsRun = __runOriginal;
    }

    private static bool ClosestObs()
    {
        if (!_obsOn) return true;
        _obsClosest++;
        return false;                                    // im Test nie wirklich melden
    }

    /// <summary>Den Melde-Knopf druecken: laesst die Prefix-Kette das Original laufen, und kommt es bis ReportClosest?</summary>
    private static (bool Run, int Closest, string State) ReportProbe()
    {
        var hud = HudManager.InstanceExists ? HudManager.Instance : null;
        var rb = hud != null ? hud.ReportButton : null;
        if (rb == null || _obsH == null) return (false, 0, rb == null ? "no report button" : "observers missing");
        string st = $"button active {rb.isActiveAndEnabled}";
        _obsSeen = false;
        _obsRun = false;
        int c0 = _obsClosest;
        _obsOn = true;
        try { rb.DoClick(); }
        catch (Exception e) { st += ", click threw " + e.GetType().Name; }
        finally { _obsOn = false; }
        if (!_obsSeen) st += ", observer not reached";
        return (_obsSeen && _obsRun, _obsClosest - c0, st);
    }

    // ------------------------------------------------------------------ Takt

    internal void Tick(AtlasFerry f, PlayerControl lp)
    {
        _f = f;
        _lp = lp;
        float now = Time.time;
        if (f.Running) _lastRunningAt = now;
        try { WatchHeal(); } catch (Exception e) { Say("heal watch: " + e.Message); }
        if (_dropping)
        {
            try { DropTick(now); }
            catch (Exception e) { _dropping = false; Say("drop failed: " + e.Message); _prepMine = PrepLine(); var d = _dropDone; _dropDone = null; d?.Invoke(); }
        }
        if (!_host)
        {
            if (!_gotHi && now >= _nextHello) { _nextHello = now + 2f; Send("rep hello"); }
            try { WatchRide(); } catch (Exception e) { Say("ride watch: " + e.Message); }
            if (!_dropping && _cues.Count > 0)
            {
                var a = _cues.Dequeue();
                try { Cue(a); } catch (Exception e) { Say($"cue {Get(a, 1)} failed: {e.Message}"); }
            }
            return;
        }
        if (_started && !_summary) _steps.Tick(now, s => Check("-", "script", false, s));
    }

    private void OnMsg(string s)
    {
        var a = s.Split(' ');
        if (a.Length < 2) return;
        if (!_host)
        {
            if (a[0] != "do") return;
            if (a[1] == "hi") _gotHi = true;
            else _cues.Enqueue(a);
            return;
        }
        if (a[0] != "rep") return;
        if (a[1] == "hello")
        {
            if (!_hello) { _hello = true; Say("B is ready"); }
            Send("do hi");
            return;
        }
        _rep[a[1]] = a;
        Say("B reports: " + s.Substring(4));
        if (a[1] == "meet")
            Check("5a", "B: a meeting during the ride ends it there too", Get(a, 2) == "0" && Get(a, 3) == "255" && Get(a, 4) == "1",
                  $"B: ride running {Get(a, 2)}, riderNow {Get(a, 3)}, ride seen just before {Get(a, 4)}");
        else if (a[1] == "aftermeet")
            Check("5b", "B: after the meeting on the map and moveable", Get(a, 2) == "1", "B: " + Rest(a, 3));
    }

    // ------------------------------------------------------------------ Meeting der Regressionsfahrt (aus GlacierGondola.Diag)

    internal void MeetingBegan(bool running, byte rider, Vector2 p)
    {
        bool during = Time.time - _lastRunningAt < 1.5f;
        float dS = Vector2.Distance(p, GlacierGondola.PlatSummit), dV = Vector2.Distance(p, GlacierGondola.PlatValley);
        if (!_host) { Send($"rep meet {B01(running)} {rider} {B01(during)}"); return; }
        Check("5a", "host: a meeting during the ride ends it and puts the rider on a platform",
              !running && rider == GlacierGondola.NoRider && during && Mathf.Min(dS, dV) < 0.6f,
              $"ride running {running}, riderNow {rider}, ride seen just before {during}, {N2(dS)} m from the summit platform, {N2(dV)} m from the valley platform");
    }

    internal void AfterMeeting(bool ok, string detail)
    {
        _afterMeetingAt = Time.time;
        if (_host) Check("5b", "host: after the meeting on the map and moveable", ok, detail);
        else Send($"rep aftermeet {B01(ok)} {detail}");
    }

    // ------------------------------------------------------------------ B: Auftraege des Hosts

    private void Cue(string[] a)
    {
        var h = Other();
        switch (a[1])
        {
            case "base":
            {
                var (d, r) = Attempt(_lp, h);
                bool alive = DetourAlive();
                Say($"before the ride: checkMuderAttempt(me, host) {d} (reflection {r}), detour {(alive ? "alive" : "dropped")}, riderNow {GlacierGondola.RiderNow}");
                Send($"rep base {d} {r} {B01(alive)} {GlacierGondola.RiderNow} {Roles(_lp)}");
                return;
            }
            case "prep":
                _watch = true; _rideSeen = false; _inGap = false; _gapEndAt = -99f;
                _seatSamples = _seatFar = _reSamples = _reFar = _stopSamples = _stopFar = 0; _seatMax = _reMax = _stopMax = 0f;
                _lastCar = new Vector2(999f, 999f);
                StartPrep(() => Send("rep prep " + _prepMine));
                return;
            case "check":
            {
                bool riding = GlacierGondola.Riding(h);
                var (d, r) = Attempt(_lp, h);
                bool alive = DetourAlive();
                _armed = false;
                Say($"during the ride: checkMuderAttempt(me, rider) {d} (reflection {r}), riderNow {GlacierGondola.RiderNow}, rule says riding {riding}, " +
                    $"detour {(alive ? "alive" : "dropped")}, HealKillPatch in the window {_healRan} (detour before {(_healRan ? (_healBefore ? "alive" : "dropped") : (_preRideAlive ? "alive" : "dropped"))})");
                Shot("check");
                Send($"rep check {d} {r} {B01(alive)} {GlacierGondola.RiderNow} {B01(_healRan)} {B01(riding)} {B01(_healRan ? _healBefore : _preRideAlive)} {N(HealAge())}");
                return;
            }
            case "after":
            {
                var (d, r) = Attempt(_lp, h);
                Say($"after the arrival: checkMuderAttempt(me, host) {d} (reflection {r}), riderNow {GlacierGondola.RiderNow}");
                Send($"rep after {d} {r} {GlacierGondola.RiderNow}");
                return;
            }
        }
    }

    /// <summary>B: sitzt der fremde Fahrgast in der Kabine? Ausserhalb der Luecke je Frame gemessen.</summary>
    private void WatchRide()
    {
        if (!_watch || _f == null) return;
        var f = _f;
        if (f.Running)
        {
            _rideSeen = true;
            bool gap = f.GapProgress >= 0f;
            if (_inGap && !gap) _gapEndAt = Time.time;
            _inGap = gap;
            var car = f.Car;
            if (f.Elapsed > 0.6f && !gap && car != null && car.enabled)
            {
                PlayerControl rp = null;
                foreach (var p in PlayerControl.AllPlayerControls) if (p != null && p.PlayerId == f.Rider) rp = p;
                if (rp != null)
                {
                    Vector2 cpos = car.transform.position;
                    float d = Vector2.Distance(rp.GetTruePosition(), cpos + new Vector2(0f, -0.78f));
                    bool stopped = (cpos - _lastCar).sqrMagnitude < 1e-6f || Vector2.Distance(cpos, GlacierGondola.CabinSummit) < 0.05f
                                   || Vector2.Distance(cpos, GlacierGondola.CabinValley) < 0.05f;   // an der Station angekommen
                    _lastCar = cpos;
                    if (stopped)
                    {
                        _stopSamples++;
                        if (d > _stopMax) _stopMax = d;
                        if (d > 0.5f) _stopFar++;
                    }
                    else if (Time.time - _gapEndAt < 1f)
                    {
                        _reSamples++;
                        if (d > _reMax) _reMax = d;
                        if (d > 0.5f) _reFar++;
                    }
                    else
                    {
                        _seatSamples++;
                        if (d > _seatMax) _seatMax = d;
                        if (d > 0.5f && ++_seatFar <= 20)
                            Say($"rider off the seat by {N2(d)} m at t {N2(f.Elapsed)} s, cabin {N(car.transform.position.x)},{N(car.transform.position.y)}, " +
                                $"rider {N(rp.GetTruePosition().x)},{N(rp.GetTruePosition().y)}, {N2(Time.time - _gapEndAt)} s after the clouds");
                    }
                }
            }
            return;
        }
        if (!_rideSeen) return;
        _watch = false;
        Say($"the host's ride is over: {_seatSamples} samples, {_seatFar} over 0.5 m from the seat, at most {N2(_seatMax)} m; " +
            $"first second after the clouds: {_reSamples} samples, {_reFar} over 0.5 m, at most {N2(_reMax)} m; " +
            $"cabin standing: {_stopSamples} samples, {_stopFar} over 0.5 m, at most {N2(_stopMax)} m");
        Send($"rep rideover {_seatSamples} {_seatFar} {N2(_seatMax)} {_reSamples} {_reFar} {N2(_reMax)} {_stopSamples} {_stopFar} {N2(_stopMax)}");
    }

    // ------------------------------------------------------------------ Host: Ablauf

    /// <summary>Nach dem Meeting: erst los, wenn B da ist und das Rundenende des Plans gehalten wird.</summary>
    internal bool TryStart()
    {
        if (_started) return true;
        float since = _afterMeetingAt < 0f ? 0f : Time.time - _afterMeetingAt;
        if (!_hello)
        {
            if (since < 40f) return false;
            _started = true;
            Check("-", "B answers the test messages", false, "no hello from B within 40 s after the meeting");
            Summary();
            return true;
        }
        if (!EndHeld && since < 25f) return false;
        _started = true;
        Say(EndHeld ? "the plan's round end is held, kill guard test begins" : "round end not held (plan not found?), kill guard test begins anyway");
        Plan();
        return true;
    }

    private void Plan()
    {
        var s = _steps;
        s.Add(0f, () => _snap(GlacierGondola.PlatValley));
        s.Add(1.5f, () => Say($"roles: host {Roles(_lp)}; B {Roles(Other())}; tiered compilation {(_tiering ? "on" : "off")}"));
        s.Add(0.2f, () =>
        {
            Send("do base");
            var (d, r) = Attempt(_lp, Other());
            _baseD = d; _baseR = r;
            Say($"before the ride: checkMuderAttempt(me, B) {d} (reflection {r}), detour {(DetourAlive() ? "alive" : "dropped")}");
            var (run, closest, st) = ReportProbe();
            Check("4", "report button before the ride lets the click through", run,
                  $"original runs {run}, ReportClosest reached {closest}x, {st}");
        });
        s.Wait(() => _rep.ContainsKey("base"), "B's baseline", 10f);
        s.Add(0f, () =>
        {
            var a = _rep.TryGetValue("base", out var v) ? v : null;
            Check("1", "baseline: B on the host before the ride is a kill", Get(a, 2) == Perform,
                  $"B: {Get(a, 2)} (reflection {Get(a, 3)}), detour {Alive(Get(a, 4))}, B's riderNow {Get(a, 5)}; B {Rest(a, 6)}");
            Check("2", "baseline: the host on B before the ride is a kill", _baseD == Perform, $"host: {_baseD} (reflection {_baseR})");
        });
        bool hostPrep = false;
        s.Add(0.3f, () =>
        {
            Send("do prep");
            StartPrep(() => hostPrep = true);
        });
        s.Wait(() => hostPrep && _rep.ContainsKey("prep"), "the prep on both sides", 25f);
        s.Add(0f, () =>
        {
            var a = _rep.TryGetValue("prep", out var v) ? v : null;
            Say("prep B: " + PrepText(a, 2));
            Say("prep host: " + PrepText(_prepMine.Split(' '), 0));
        });
        s.Add(0.4f, () => { _reportedRiding = false; _ride(0); });
        s.Wait(() => _f != null && _f.Running && _f.Elapsed > 2f && _f.GapProgress < 0f && GlacierGondola.Riding(_lp), "the host's ride", 10f);
        s.Add(0f, () =>
        {
            Send("do check");
            var b = Other();
            var (d, r) = Attempt(_lp, b);
            bool alive = DetourAlive();
            _armed = false;
            Check("2a", "host (rider) on B during the ride is no kill", d != Perform && r != Perform,
                  $"host: {d} (reflection {r}), riderNow {GlacierGondola.RiderNow}, t {N(_f.Elapsed)} s");
            string before = _healRan ? (_healBefore ? "alive" : "dropped") : (_preRideAlive ? "alive" : "dropped");
            Check("3", $"host: detour on checkMuderAttempt alive during the ride (tiering {(_tiering ? "on" : "off")})", alive,
                  $"{PrepText(_prepMine.Split(' '), 0)}; HealKillPatch at the ride start {_healRan}, detour right before it {before}, now {(alive ? "alive" : "dropped")}");
            var (run, closest, st) = ReportProbe();
            Check("4a", "the rider's report button is blocked during the ride", !run && closest == 0,
                  $"original runs {run}, ReportClosest reached {closest}x, rule says riding {GlacierGondola.Riding(_lp)}, {st}");
            Shot("riding");
            _reportedRiding = MeetingHud.Instance != null;
            try { _lp.CmdReportDeadBody(null); } catch (Exception e) { Say("report: " + e.Message); }
        });
        s.Add(1.0f, () =>
        {
            bool meeting = MeetingHud.Instance != null;
            Check("4a", "the rider's CmdReportDeadBody is refused during the ride", !meeting && !_reportedRiding && _f.Running,
                  $"meeting {meeting}, ride still running {_f.Running}");
            if (meeting) { try { MeetingHud.Instance.RpcClose(); } catch { } }
        });
        s.Wait(() => _rep.ContainsKey("check"), "B's check during the ride", 8f);
        s.Add(0f, () =>
        {
            var a = _rep.TryGetValue("check", out var v) ? v : null;
            byte me = _lp.PlayerId;
            Check("1a", "B on the rider during the ride is no kill", Get(a, 2) != Perform && Get(a, 3) != Perform && Get(a, 2) != "-",
                  $"B: {Get(a, 2)} (reflection {Get(a, 3)}), B's riderNow {Get(a, 5)} (host is {me}), rule on B says riding {Get(a, 7)}");
            var p = _rep.TryGetValue("prep", out var pv) ? pv : null;
            Check("3", $"B: detour on checkMuderAttempt alive during the ride (tiering {(_tiering ? "on" : "off")})", Get(a, 4) == "1",
                  $"{PrepText(p, 2)}; HealKillPatch at the ride start {(Get(a, 6) == "1")}, detour right before it {Alive(Get(a, 8))}, now {Alive(Get(a, 4))}, last refresh {Get(a, 9)} s ago");
        });
        s.Wait(() => _f != null && !_f.Running, "the arrival", 25f);
        s.Add(1.5f, () =>
        {
            float d = Vector2.Distance(_lp.GetTruePosition(), GlacierGondola.PlatSummit);
            Check("5c", "host: the ride after the meeting ends at the summit platform", d < 0.6f && _lp.moveable && GlacierGondola.RiderNow == GlacierGondola.NoRider,
                  $"{N2(d)} m from the summit platform, moveable {_lp.moveable}, riderNow {GlacierGondola.RiderNow}");
            Send("do after");
            var (dd, rr) = Attempt(_lp, Other());
            Check("2b", "host on B after the arrival is a kill again", dd == Perform, $"host: {dd} (reflection {rr}), before the ride {_baseD}");
            var (run, closest, st) = ReportProbe();
            Check("4b", "report button after the arrival lets the click through", run, $"original runs {run}, ReportClosest reached {closest}x, {st}");
            Shot("arrived");
        });
        s.Wait(() => _rep.ContainsKey("after"), "B's check after the arrival", 8f);
        s.Add(0f, () =>
        {
            var a = _rep.TryGetValue("after", out var v) ? v : null;
            var b = _rep.TryGetValue("base", out var bv) ? bv : null;
            Check("1b", "B on the host after the arrival is a kill again", Get(a, 2) == Perform && Get(a, 4) == "255",
                  $"B: {Get(a, 2)} (reflection {Get(a, 3)}), B's riderNow {Get(a, 4)}, before the ride {Get(b, 2)}");
        });
        s.Wait(() => _rep.ContainsKey("rideover"), "B's view of the ride", 6f);
        s.Add(0f, () =>
        {
            var a = _rep.TryGetValue("rideover", out var v) ? v : null;
            int n = int.TryParse(Get(a, 2), out int x) ? x : 0;
            Check("5d", "B saw the host seated in the moving cabin (outside the first second after the clouds)", n >= 5 && Get(a, 3) == "0",
                  $"{n} samples, {Get(a, 3)} over 0.5 m from the seat, at most {Get(a, 4)} m; not judged: first second after the clouds " +
                  $"{Get(a, 5)} samples, {Get(a, 6)} over 0.5 m, at most {Get(a, 7)} m; cabin standing {Get(a, 8)} samples, {Get(a, 9)} over 0.5 m, at most {Get(a, 10)} m");
        });
        s.Add(0.5f, Summary);
    }

    private void Summary()
    {
        if (_summary) return;
        _summary = true;
        Say($"summary: {_ok} OK, {_fail} FAIL; tiered compilation {(_tiering ? "on" : "off")}");
        Shot("summary");
        ReleaseEnd = true;
    }

    // ------------------------------------------------------------------ Rundenende des Plans anhalten (nur Host)

    private static void InstallHold()
    {
        if (_hold != null) return;
        try
        {
            var t = AccessTools.TypeByName("DuoTest.DuoHost");
            var er = t != null ? AccessTools.Method(t, "EndRound") : null;
            var pre = AccessTools.Method(typeof(GlacierGondolaDuo), nameof(HoldPrefix));
            if (er == null || pre == null) { Note("DuoTest plan not found, the round end is not held"); return; }
            _hold = new Harmony("unknowns.coldcase.gondola.duohold");
            _hold.Patch(er, prefix: new HarmonyMethod(pre));
            Note("the plan's round end waits for this test");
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
        EndHeld = true;
        float t0 = Time.realtimeSinceStartup;
        const float limit = 300f;
        Note($"the plan reached {m.Name}, held");
        while (Time.realtimeSinceStartup - t0 < limit && GlacierGondola.Current != null && !ReleaseEnd) yield return null;
        float waited = Time.realtimeSinceStartup - t0;
        Note($"{m.Name} goes on after {N(waited)} s{(waited >= limit ? " (time limit)" : "")}");
        IEnumerator inner = null;
        _passing = true;
        try { inner = m.Invoke(null, args) as IEnumerator; }
        catch (Exception e) { Note($"{m.Name} could not be started: {e.Message}"); }
        finally { _passing = false; }
        if (inner != null) yield return inner;
    }

    // ------------------------------------------------------------------ Schrittliste (wie WinterSummon.Seq)

    private sealed class Steps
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
}

/// <summary>Nur mit UC_COLDCASE_DIAG=gondola (Prepare): der Kanarienvogel haengt schon beim Laden (PatchAll) an
/// checkMuderAttempt, damit der Test die Umleitung ueber die ganze Sitzung beobachten kann, ohne sie beim Kartenbau
/// selbst neu anzulegen. Alle 10 s (HudManager.Update) eine Probe; jeder Wechsel und jede Heilung durch
/// GlacierGondola.HealKillPatch wird geloggt. Jede Probe ist ein Aufruf von checkMuderAttempt und zaehlt fuer Tiering mit
/// (Lauf T4 mit einer Probe je halbe Sekunde: Ausfall beim Lobby-Beitritt, nach rund 30 Proben von selbst wieder da),
/// deshalb selten.</summary>
internal static class GlacierGondolaDuoSession
{
    internal static bool Canary;
    private static float _next, _healSeen = float.NaN;
    private static int _state = -1, _heals, _drops;

    internal static bool Wanted()
    {
        try { return string.Equals(Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG"), "gondola", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    private static void Note(string s) => ColdCasePlugin.Logger.LogInfo($"[ColdCase/Gondola] duo session: {s}");

    internal static void Watch()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _next || PlayerControl.LocalPlayer == null) return;
        _next = now + 10f;
        float h = GlacierGondolaDuo.HealAt();
        bool alive = GlacierGondolaDuo.DetourAlive();
        if (!alive && GlacierGondolaDuo.ProbeError != null)
        {
            Note($"probe threw {GlacierGondolaDuo.ProbeError} (no verdict)");
            return;
        }
        string where = ShipStatus.Instance != null ? "in a round" : LobbyBehaviour.Instance != null ? "in the lobby" : "elsewhere";
        if (!float.IsNaN(h) && h != _healSeen)
        {
            if (!float.IsNaN(_healSeen) || h > 0f)
            {
                _heals++;
                Note($"HealKillPatch #{_heals} ({where}, riderNow {GlacierGondola.RiderNow}), detour before {(_state == 1 ? "alive" : _state == 0 ? "dropped" : "unknown")}, after {(alive ? "alive" : "dropped")}");
            }
            _healSeen = h;
        }
        int st = alive ? 1 : 0;
        if (st != _state)
        {
            if (st == 0) _drops++;
            Note($"detour on Helpers.checkMuderAttempt {(alive ? "alive" : "DROPPED")} ({where}, {now:0.0} s after the start, drops so far {_drops}, heals so far {_heals})");
            _state = st;
        }
    }
}

[HarmonyPatch(typeof(Helpers), nameof(Helpers.checkMuderAttempt))]
internal static class GlacierGondolaDuoCanaryPatch
{
    private static bool Prepare() => GlacierGondolaDuoSession.Canary = GlacierGondolaDuoSession.Wanted();
    public static void Postfix() => GlacierGondolaDuo.CanaryPost();
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class GlacierGondolaDuoSessionPatch
{
    private static bool Prepare() => GlacierGondolaDuoSession.Wanted();
    public static void Postfix()
    {
        try { GlacierGondolaDuoSession.Watch(); } catch { }
    }
}
