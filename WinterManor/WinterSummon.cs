// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummon - der Winter-Beschwoerungskreis von Hollowmere im Winter (User 10.12.: "bessere Daemonen", vier Winterwesen:
// Krampus, Frau Perchta, Wendigo, Yule Cat). Nur auf dieser Karte (WinterManorWorld haengt ihn ein), abschaltbar ueber
// die Einstellung 2220 (WinterSummonSetup.cs).
//
// Ablauf (eine "Runde" = von Spielbeginn oder Meeting-Ende bis zum naechsten Meeting):
//   - Buch "Book of Long Nights" auf einem Lesepult in der Long Library ("READ"): zeigt die Kerzenfolge dieser Runde und die
//     vier Wesen mit ihrer Regel. Die Folge wuerfelt der Host je Runde neu, wer liest, steht in der Leserliste der Runde.
//   - Kreis in der Mitte des Seance Parlour, fuenf Kerzen auf einer Ellipse (Kerze 0 oben, dann im Uhrzeigersinn). Jeder
//     Lebende darf anzuenden ("LIGHT"), Crew wie Impostor, auch mehrere gemeinsam. Die falsche Kerze: wer sie anzuendet,
//     erstarrt 5 s zu Eis, alle Kerzen gehen aus, der Kreis ist 6 s gesperrt.
//   - Brennen alle fuenf, ruft man am Kreis ("CALL") eines der vier Wesen. Wer das Buch in dieser Runde nicht gelesen hat,
//     erstarrt statt dessen (Kerzen aus, Sperre). Gelingt es, bleibt der Kreis bis zum naechsten Meeting kalt (Raureif).
//   - Wesen und Regeln: WinterSummonBeings.cs. Alles entscheidet der Host und sendet es; ein Meeting beendet jedes Wesen.
//
// Netz (Cold Cases Modul 246, Subs frei laut ID-Registry):
//   24 Licht [kerze]                    jeder -> Host
//   25 Kerzen [maske][anzuender]        Host -> alle
//   26 Vereisung [spieler][grund]       Host -> alle (Kerzen aus, Sperre; grund 0 falsche Folge, 1 ohne Buch)
//   27 Lesen                            jeder -> Host
//   28 Gelesen [spieler][f0..f4]        Host -> alle (die Folge der Runde; jeder merkt sie, damit ein neuer Host weitermachen kann)
//   29 Rufen [wesen]                    jeder -> Host
//   30 Beschwoerung [wesen][spieler][variante][x][y]   Host -> alle
//   31 Bewegung [x][y]                  Host -> alle, etwa fuenfmal je Sekunde
//   32 Ereignis [art][spieler][x][y]    Host -> alle (0 geholt, 1 weg, 2 Heulen, 3 verschont); Art 4 Schild gebrochen
//                                       kommt vom Client des Moerders.

using System;
using System.Collections.Generic;
using Hazel;
using TheOtherRoles;
using UnityEngine;
using UnknownsAtlas;
using UnknownsCollection;
using Object = UnityEngine.Object;

namespace UnknownsColdCase;

internal enum WinterBeing : byte { Krampus = 0, Perchta = 1, Wendigo = 2, YuleCat = 3 }

internal static partial class WinterSummon
{
    internal const byte SubFirst = 24, SubLight = 24, SubCandles = 25, SubFreeze = 26, SubRead = 27, SubReadResult = 28,
                        SubCall = 29, SubSummon = 30, SubMove = 31, SubEvent = 32, SubLast = 32;
    private const byte EvTaken = 0, EvGone = 1, EvHowl = 2, EvSpared = 3, EvShield = 4;
    private const string LogPrefix = "[ColdCase/Summon]";

    // ------------------------------------------------------------------ Plaetze (Weltmeter, Kartendaten WinterManorData)
    // Kreis auf dem runden Teppich des Seance Parlour. Der Teppich liegt laut Kartendaten (villa_floor_map.py, rug 17,0 | 4,3
    // mit 2,3 x 1,6) in der Welt bei 0 | 9,7 und misst 4,6 x 3,2 m; der Kreis sitzt mittig darauf und fuellt 89 % davon, im
    // Seitenverhaeltnis des Teppichs (vorher 0,3 m zu hoch und mit 3,9 x 2,18 m flachgedrueckt). Oben bleibt das Baerenfell
    // vor dem Kamin frei, die Konsolen am Seance-Tisch (Hand-Scanner, -3,2/-4,7 | 10,8) liegen 1,8 m neben der linken Kerze,
    // "Set the Seance Table" (0 | 6,75) 2,4 m unter den unteren Kerzen. Das Lesepult steht in der Long Library zwischen
    // Kandelaber, Globus und Lesetisch, 2,2 m von der Upload-Konsole am Lesetisch: wer davor steht, bekommt den Use-Knopf des
    // Pults, nicht den der Konsole.
    internal static readonly Vector2 Center = new(0f, 9.7f);
    internal const float CircleW = 4.1f, CircleH = 2.84f;         // Kreisbild in der Welt (summon_circle.png, 900 x 503, gestreckt)
    internal const float RingRx = 1.56f, RingRy = 1.08f;          // Ellipse durch die Sternspitzen (Funken, Ersatzbild)
    // Sternspitzen von summon_circle.png als Anteil der halben Bildbreite und -hoehe: 0 oben, dann im Uhrzeigersinn
    private static readonly Vector2[] StarTip =
        { new(0.011f, 0.833f), new(0.716f, 0.404f), new(0.529f, -0.531f), new(-0.507f, -0.531f), new(-0.711f, 0.396f) };
    internal static readonly Vector2 BookSpot = new(-13.6f, -2.6f);
    private const float CandleReach = 0.7f, CallReach = 1.9f, BookReach = 0.9f, Slack = 1.5f;
    private const float FreezeSecs = 5f, LockSecs = 6f, SafeStart = 20f;

    internal static readonly Vector2[] CandlePos = new Vector2[5];

    static WinterSummon()
    {
        for (int k = 0; k < 5; k++)                                    // jede Kerze steht genau auf ihrer Sternspitze
            CandlePos[k] = Center + new Vector2(StarTip[k].x * CircleW * 0.5f, StarTip[k].y * CircleH * 0.5f);
    }

    // ------------------------------------------------------------------ Zustand (jeder Client, Neubau je Karte)
    private static bool _built;
    private static Transform _root;
    private static int _layer;
    private static int _litMask;                       // Bit k = Kerze k brennt
    private static byte _lastLighter = 255;
    private static bool _cold;                         // in dieser Runde gelungen: Kreis kalt
    private static float _lockedUntil;
    private static int[] _roundOrder;                  // Folge der Runde (aus der Lese-Nachricht), auch fuer einen neuen Host
    private static readonly HashSet<byte> Readers = new();
    private static bool _meeting;
    private static float _roundStart = -1f;
    private static readonly Dictionary<byte, float> FrozenUntil = new();
    private static bool _localFrozen;

    /// <summary>Frau Perchtas schoenes Gesicht: der naechste Mordversuch auf jemanden aus der Crew scheitert (bis zum Meeting).</summary>
    internal static bool GroupShield;
    /// <summary>Opfer der Wesen in dieser Partie (Rollenzeile, keine Mord-Szene; WinterSummonSetup).</summary>
    internal static readonly Dictionary<byte, WinterBeing> VictimBy = new();

    // Host
    private static int _step;
    private static readonly System.Random Rnd = new();

    private static readonly HashSet<string> Logged = new();
    internal static void LogOnce(string what, Exception e)
    {
        if (Logged.Add(what)) ColdCasePlugin.Logger?.LogError($"{LogPrefix} {what} failed (logged once): {e}");
    }
    private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {s}");

    // ------------------------------------------------------------------ Aufbau und Abbau (WinterManorWorld)

    internal static void Build(Transform worldRoot)
    {
        Destroy();
        VictimBy.Clear();
        GroupShield = false;
        if (!WinterSummonSetup.On()) { Log("off (option 2220)"); return; }
        // eigene Ebene in Weltkoordinaten (der worldRoot haengt am Schiff und kann skaliert sein)
        _layer = worldRoot.gameObject.layer;
        var go = new GameObject("ColdCase_WinterSummon") { layer = _layer };
        go.transform.SetParent(worldRoot, false);
        var ls = worldRoot.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, ls.x), 1f / Mathf.Max(1e-4f, ls.y), 1f / Mathf.Max(1e-4f, ls.z));
        go.transform.position = Vector3.zero;
        _root = go.transform;
        _built = true;
        ResetRound(true);
        BuildView();
        WinterSummonPath.Ensure();
        DiagStart();
        Log($"built: circle at {Center.x:F1},{Center.y:F1}, book at {BookSpot.x:F1},{BookSpot.y:F1}");
    }

    internal static void Destroy()
    {
        EndBeing(true);
        CloseBook();
        CloseChooser();
        Unfreeze();
        DestroyView();
        if (_root != null) Object.Destroy(_root.gameObject);
        _root = null;
        _built = false;
        FrozenUntil.Clear();
        Readers.Clear();
        _roundOrder = null;
        _diag = null;
    }

    private static void ResetRound(bool full)
    {
        _litMask = 0; _lastLighter = 255; _cold = false; _lockedUntil = 0f; _step = 0;
        _roundOrder = null;
        Readers.Clear();
        FrozenUntil.Clear();
        Unfreeze();
        GroupShield = false;
        if (full) _roundStart = -1f;
    }

    private static void OnMeetingStart()
    {
        EndBeing(true);
        CloseBook();
        CloseChooser();
        ResetRound(false);
        _roundStart = -1f;
    }

    // ------------------------------------------------------------------ Takt (WinterManorWorld.Tick, jeder Client)

    internal static void Tick(float dt)
    {
        if (!_built) return;
        float now = Time.time;
        bool meeting = ColdCaseFrame.Meeting;
        if (meeting && !_meeting) OnMeetingStart();
        if (meeting != _meeting && Fast.Alive(_root)) _root.gameObject.SetActive(!meeting);
        _meeting = meeting;
        var lp = ColdCaseFrame.Me;
        if (!meeting && _roundStart < 0f && lp != null && lp.CanMove) _roundStart = now;

        try { FreezeTick(now, lp); } catch (Exception e) { LogOnce("freeze", e); }
        try { CircleView(now); } catch (Exception e) { LogOnce("circle view", e); }
        try { BeingTick(dt, now, meeting); } catch (Exception e) { LogOnce("being", e); }
        try { FxTick(now, dt); } catch (Exception e) { LogOnce("fx", e); }
        try { UiTick(now); } catch (Exception e) { LogOnce("ui", e); }
        if (!meeting) { try { OfferUse(lp, now); } catch (Exception e) { LogOnce("use", e); } }
        try { DiagTick(now); } catch (Exception e) { LogOnce("diag", e); }
    }

    internal static float VisionFactor(Vector2 pos) => _built ? Mathf.Lerp(1f, BlizzardVision, _blizzard) : 1f;

    // ------------------------------------------------------------------ Hilfen

    internal static bool Host()
    {
        if (_diag != null && _diag.AsClient) return false;      // Selbsttest: nachgestellter Hostwechsel
        try { return WinterExtras.FreePlay() || (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost); } catch { return false; }
    }

    internal static PlayerControl Player(byte id)
    {
        if (id == 255) return null;
        try { var info = GameData.Instance != null ? GameData.Instance.GetPlayerById(id) : null; return info != null ? info.Object : null; } catch { return null; }
    }

    internal static bool Alive(PlayerControl p)
    {
        try { return p != null && p.Data != null && !p.Data.IsDead && !p.Data.Disconnected; } catch { return false; }
    }

    internal static bool IsImp(PlayerControl p)
    {
        try { return p != null && p.Data != null && p.Data.Role != null && p.Data.Role.IsImpostor; } catch { return false; }
    }

    /// <summary>Erledigte Aufgaben; Impostor zaehlen wie null.</summary>
    internal static int TasksDone(PlayerControl p)
    {
        if (IsImp(p)) return 0;
        int n = 0;
        try
        {
            var t = p.Data.Tasks;
            if (t != null) for (int i = 0; i < t.Count; i++) if (t[i] != null && t[i].Complete) n++;
        }
        catch { }
        return n;
    }

    internal static int TasksTotal(PlayerControl p)
    {
        try { return p.Data.Tasks != null ? p.Data.Tasks.Count : 0; } catch { return 0; }
    }

    internal static bool Shielded(PlayerControl target) => GroupShield && Alive(target) && !IsImp(target) && !IsNeutral(target);

    /// <summary>Neutral nach den Rollen von The Other Roles und der Add-ons (Unknown's Collection haengt ihre Rollen an dieselbe
    /// Liste): der Segen gilt nur der Crew (D06, 26.12.).</summary>
    private static bool IsNeutral(PlayerControl p)
    {
        try { foreach (var role in RoleInfo.getRoleInfoForPlayer(p, false)) if (role != null && role.isNeutral) return true; }
        catch { }
        return false;
    }

    private static bool LocalAlive() => Alive(PlayerControl.LocalPlayer);

    private static bool KillsAllowed(float now) => _roundStart >= 0f && now - _roundStart >= SafeStart && !_meeting;

    // ------------------------------------------------------------------ Use-Knopf

    private static void OfferUse(PlayerControl lp, float now)
    {
        if (ColdCaseFrame.MeDead || _localFrozen || BookOpen || ChooserOpen) return;
        if (AtlasMaps.CanReach(BookSpot, BookReach))
        {
            AtlasMaps.OfferUse("READ", "task_villa_btn_secret.png", RequestRead);
            return;
        }
        if (_cold)
        {
            if (AtlasMaps.CanReach(Center, CallReach)) AtlasMaps.OfferUse("COLD", "task_villa_btn_candle.png", null, false, false);
            return;
        }
        if (now < _lockedUntil)
        {
            if (AtlasMaps.CanReach(Center, CallReach)) AtlasMaps.OfferUse("LIGHT", "task_villa_btn_candle.png", null, false, false);
            return;
        }
        if (_litMask == 31)
        {
            if (AtlasMaps.CanReach(Center, CallReach)) AtlasMaps.OfferUse("CALL", "task_villa_btn_blow.png", OpenChooser);
            return;
        }
        int best = -1;
        float bestD = float.MaxValue;
        Vector2 me = lp.GetTruePosition();
        for (int k = 0; k < 5; k++)
        {
            if ((_litMask & (1 << k)) != 0 || !AtlasMaps.CanReach(CandlePos[k], CandleReach)) continue;
            float d = Fast.Dist(me, CandlePos[k]);
            if (d < bestD) { bestD = d; best = k; }
        }
        if (best >= 0)
        {
            int idx = best;
            AtlasMaps.OfferUse("LIGHT", "task_villa_btn_candle.png", () => RequestLight(idx));
        }
    }

    // ------------------------------------------------------------------ Anfragen (eigener Client)

    private static void RequestLight(int k)
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null) return;
        if (Host()) HostLight(lp, k);
        else Send(SubLight, w => w.Write((byte)k));
    }

    private static void RequestRead()
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null) return;
        if (Host()) HostRead(lp);
        else Send(SubRead, null);
    }

    internal static void RequestCall(WinterBeing b)
    {
        var lp = PlayerControl.LocalPlayer;
        CloseChooser();
        if (lp == null) return;
        if (Host()) HostCall(lp, b);
        else Send(SubCall, w => w.Write((byte)b));
    }

    // ------------------------------------------------------------------ Host: Entscheidungen

    private static int[] EnsureOrder()
    {
        if (_roundOrder != null && _roundOrder.Length == 5) return _roundOrder;
        var o = new[] { 0, 1, 2, 3, 4 };
        for (int i = 4; i > 0; i--) { int j = Rnd.Next(i + 1); (o[i], o[j]) = (o[j], o[i]); }
        _roundOrder = o;
        // ein neuer Host mitten in der Runde: so viele Schritte, wie schon Kerzen brennen
        _step = 0;
        for (int k = 0; k < 5; k++) if ((_litMask & (1 << k)) != 0) _step++;
        return o;
    }

    private static bool RoundOpen() => _built && !_meeting && WinterSummonSetup.On();

    private static void HostLight(PlayerControl who, int k)
    {
        float now = Time.time;
        if (!RoundOpen() || _cold || now < _lockedUntil || k < 0 || k > 4) return;
        if (!Alive(who) || who.inVent || IsFrozen(who.PlayerId)) return;
        if (Fast.Dist(who.GetTruePosition(), CandlePos[k]) > CandleReach + Slack) return;
        if ((_litMask & (1 << k)) != 0) return;
        var order = EnsureOrder();
        // Schritt = Zahl der brennenden Kerzen (gezuendet wird nur in richtiger Folge). So stimmt er auch bei einem Host,
        // der mitten im Ritual uebernimmt und die Folge schon vom Buch kennt.
        _step = 0;
        for (int i = 0; i < 5; i++) if ((_litMask & (1 << i)) != 0) _step++;
        if (_step < 5 && order[_step] == k)
        {
            _step++;
            int mask = _litMask | (1 << k);
            byte pid = who.PlayerId;
            Send(SubCandles, w => { w.Write((byte)mask); w.Write(pid); });
            ApplyCandles(mask, pid);
            Log($"{who.Data?.PlayerName} lit candle {k} (step {_step}/5)");
        }
        else HostFail(who, 0);
    }

    private static void HostFail(PlayerControl who, byte reason)
    {
        _step = 0;
        byte pid = who.PlayerId;
        Send(SubFreeze, w => { w.Write(pid); w.Write(reason); });
        ApplyFreeze(pid, reason);
        Log($"{who.Data?.PlayerName} {(reason == 0 ? "lit the wrong candle" : "called without reading")}: frozen");
    }

    private static void HostRead(PlayerControl who)
    {
        if (!RoundOpen() || !Alive(who)) return;
        if (Vector2.Distance(who.GetTruePosition(), BookSpot) > BookReach + Slack) return;
        var o = EnsureOrder();
        byte pid = who.PlayerId;
        Send(SubReadResult, w => { w.Write(pid); for (int i = 0; i < 5; i++) w.Write((byte)o[i]); });
        ApplyRead(pid, o);
    }

    private static void HostCall(PlayerControl who, WinterBeing b)
    {
        float now = Time.time;
        if (!RoundOpen() || _cold || now < _lockedUntil || _litMask != 31 || (byte)b > 3) return;
        if (!Alive(who) || who.inVent || IsFrozen(who.PlayerId)) return;
        if (Fast.Dist(who.GetTruePosition(), Center) > CallReach + Slack) return;
        if (!Readers.Contains(who.PlayerId)) { HostFail(who, 1); return; }
        byte variant = 0;
        if (b == WinterBeing.Perchta) variant = PerchtaFair(who) ? (byte)0 : (byte)1;
        byte pid = who.PlayerId;
        Vector2 at = Center + Fast.V2(0f, -0.15f);
        Send(SubSummon, w => { w.Write((byte)b); w.Write(pid); w.Write(variant); w.Write(at.x); w.Write(at.y); });
        ApplySummon(b, pid, variant, at);
        HostBeingStart();
        Log($"{who.Data?.PlayerName} called {Name(b)}{(b == WinterBeing.Perchta ? (variant == 0 ? " (fair face)" : " (ugly face)") : "")}");
    }

    /// <summary>Perchta zeigt ihr schoenes Gesicht, wenn der Beschwoerer mindestens die Haelfte seiner Aufgaben hat (kein Impostor,
    /// ohne Aufgaben zaehlt als nichts getan).</summary>
    private static bool PerchtaFair(PlayerControl who)
    {
        if (_diag != null && _diag.ForceFace >= 0) return _diag.ForceFace == 0;
        if (IsImp(who)) return false;
        int total = TasksTotal(who);
        return total > 0 && TasksDone(who) * 2 >= total;
    }

    // ------------------------------------------------------------------ Anwenden (alle Clients)

    private static void ApplyCandles(int mask, byte lighter)
    {
        int newly = mask & ~_litMask;
        _litMask = mask & 31;
        _lastLighter = lighter;
        for (int k = 0; k < 5; k++) if ((newly & (1 << k)) != 0) CandleLit(k);
        var lp = PlayerControl.LocalPlayer;
        if (_litMask == 31)
        {
            CircleAwake();
            if (lp != null && lp.PlayerId == lighter && LocalAlive()) OpenChooser();
        }
    }

    private static void ApplyFreeze(byte pid, byte reason)
    {
        float now = Time.time;
        bool hadLit = _litMask != 0;
        _litMask = 0;
        _lockedUntil = now + LockSecs;
        FrozenUntil[pid] = now + FreezeSecs;
        FreezeFx(pid, hadLit);
        var lp = PlayerControl.LocalPlayer;
        if (lp != null && lp.PlayerId == pid)
        {
            CloseBook();
            CloseChooser();
            Toast(reason == 0 ? "Wrong candle! The cold seizes you." : "You never read the Book of Long Nights. The cold seizes you.");
        }
    }

    private static void ApplyRead(byte pid, int[] order)
    {
        _roundOrder = order;
        Readers.Add(pid);
        var lp = PlayerControl.LocalPlayer;
        if (lp != null && lp.PlayerId == pid) OpenBook(order);
    }

    private static void ApplySummon(WinterBeing b, byte summoner, byte variant, Vector2 at)
    {
        _cold = true;
        _litMask = 0;
        CircleSpent();
        StartBeing(b, summoner, variant, at);
        if (b == WinterBeing.Perchta && variant == 0)
        {
            GroupShield = true;
            WinterSummonSetup.HealShieldPatch();
            Toast("Frau Perchta shows her fair face: the next attack on the crew will fail.");
        }
        else if (b == WinterBeing.Perchta) Toast("Frau Perchta shows her ugly face. Who has been lazy?");
        else if (b == WinterBeing.Krampus) Toast("The Krampus is loose. Listen for his bells!");
        else if (b == WinterBeing.Wendigo) Toast("A blizzard rises. The Wendigo hunts whoever stands alone.");
        else Toast("The Yule Cat prowls the house. Woe to anyone without a hat!");
    }

    internal static void UseShield(PlayerControl target)
    {
        GroupShield = false;
        byte pid = target.PlayerId;
        Send(SubEvent, w => { w.Write(EvShield); w.Write(pid); w.Write(0f); w.Write(0f); });
        ApplyShieldUsed(pid);
    }

    private static void ApplyShieldUsed(byte pid)
    {
        GroupShield = false;
        var p = Player(pid);
        try { if (p != null) p.ShowFailedMurder(); } catch { }
        if (p != null) ShieldFx(p.GetTruePosition());
        Toast("Frau Perchta's blessing broke an attack!");
        Log($"shield broke an attack on {p?.Data?.PlayerName ?? "#" + pid}");
    }

    // ------------------------------------------------------------------ Vereisung

    internal static bool IsFrozen(byte pid) => FrozenUntil.TryGetValue(pid, out float until) && Time.time < until;

    private static void FreezeTick(float now, PlayerControl lp)
    {
        if (FrozenUntil.Count > 0)
        {
            List<byte> done = null;
            foreach (var kv in FrozenUntil) if (now >= kv.Value) (done ??= new List<byte>()).Add(kv.Key);
            if (done != null) foreach (var pid in done) { FrozenUntil.Remove(pid); ThawFx(pid); }
        }
        bool me = lp != null && IsFrozen(lp.PlayerId) && LocalAlive() && !_meeting;
        if (me)
        {
            try
            {
                if (Minigame.Instance != null) Minigame.Instance.ForceClose();
                lp.moveable = false;
                lp.MyPhysics.body.velocity = Fast.Zero2;
            }
            catch { }
            _localFrozen = true;
        }
        else if (_localFrozen) Unfreeze();
        IceView(now);
    }

    private static void Unfreeze()
    {
        if (!_localFrozen) return;
        _localFrozen = false;
        try
        {
            if (PlayerControl.LocalPlayer != null && !BookOpen && !ChooserOpen && MeetingHud.Instance == null && ExileController.Instance == null)
                PlayerControl.LocalPlayer.moveable = true;
        }
        catch { }
    }

    // ------------------------------------------------------------------ Netz

    private static void Send(byte sub, Action<MessageWriter> body)
    {
        if (WinterExtras.FreePlay()) return;
        var ac = AmongUsClient.Instance;
        if (ac == null || PlayerControl.LocalPlayer == null) return;
        try
        {
            var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
            w.Write(sub);
            body?.Invoke(w);
            ac.FinishRpcImmediately(w);
        }
        catch (Exception e) { LogOnce("send " + sub, e); }
    }

    private static bool Finite(float x, float y) => !(float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y));

    internal static void OnRpc(byte sub, MessageReader r, PlayerControl sender)
    {
        switch (sub)
        {
            case SubLight:
            {
                int k = r.ReadByte();
                if (_built && Host() && sender != null) HostLight(sender, k);
                return;
            }
            case SubCandles:
            {
                int mask = r.ReadByte(); byte lighter = r.ReadByte();
                if (!_built || !UCRpc.RequireHost("Summon.Candles") || _meeting) return;
                ApplyCandles(mask, lighter);
                return;
            }
            case SubFreeze:
            {
                byte pid = r.ReadByte(), reason = r.ReadByte();
                if (!_built || !UCRpc.RequireHost("Summon.Freeze") || _meeting) return;
                ApplyFreeze(pid, reason);
                return;
            }
            case SubRead:
                if (_built && Host() && sender != null) HostRead(sender);
                return;
            case SubReadResult:
            {
                byte pid = r.ReadByte();
                var o = new int[5];
                for (int i = 0; i < 5; i++) o[i] = r.ReadByte();
                if (!_built || !UCRpc.RequireHost("Summon.Read") || _meeting) return;
                for (int i = 0; i < 5; i++) if (o[i] > 4) return;
                ApplyRead(pid, o);
                return;
            }
            case SubCall:
            {
                byte b = r.ReadByte();
                if (_built && Host() && sender != null && b <= 3) HostCall(sender, (WinterBeing)b);
                return;
            }
            case SubSummon:
            {
                byte b = r.ReadByte(), pid = r.ReadByte(), variant = r.ReadByte();
                float x = r.ReadSingle(), y = r.ReadSingle();
                if (!_built || !UCRpc.RequireHost("Summon.Being") || _meeting || b > 3 || !Finite(x, y)) return;
                ApplySummon((WinterBeing)b, pid, variant, new Vector2(x, y));
                return;
            }
            case SubMove:
            {
                float x = r.ReadSingle(), y = r.ReadSingle();
                if (!_built || !UCRpc.RequireHost("Summon.Move") || !Finite(x, y)) return;
                OnMove(new Vector2(x, y));
                return;
            }
            case SubEvent:
            {
                byte kind = r.ReadByte(), pid = r.ReadByte();
                float x = r.ReadSingle(), y = r.ReadSingle();
                if (!_built || !Finite(x, y)) return;
                if (kind == EvShield)
                {
                    // kommt vom Client des Moerders (D11: nur wer toeten kann), bei einer Bombe vom Opfer selbst; der Host darf immer
                    if (sender == null || !GroupShield) return;
                    if (sender.PlayerId != pid && !UnknownsNet.SenderIsHost(sender) && !(Alive(sender) && KillGate.MayKill(sender)))
                    {
                        ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} blessing reported as spent by {sender.Data?.PlayerName ?? "?"}, ignored");
                        return;
                    }
                    ApplyShieldUsed(pid);
                    return;
                }
                if (!UCRpc.RequireHost("Summon.Event")) return;
                OnEvent(kind, pid, new Vector2(x, y));
                return;
            }
        }
    }
}
