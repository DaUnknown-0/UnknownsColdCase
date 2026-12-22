// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummonBeings - die vier Winterwesen des Beschwoerungskreises (WinterSummon.cs). Der Host entscheidet Weg, Ziel und
// Opfer und sendet Bewegung (Sub 31) und Ereignisse (Sub 32); alle Clients zeigen nur. Fuer alle gilt: kein Tod in den
// ersten 20 s einer Runde, keiner waehrend eines Meetings, keiner im Vent; ein Meeting beendet das Wesen sofort.
//
//   Krampus   erscheint am Kreis und geht mit schweren Schritten durch das Haus (Wegsuche um die Waende, WinterSummonPath),
//             0,85-fache Laufgeschwindigkeit. Ziel: wer die wenigsten Aufgaben erledigt hat (Impostor zaehlen wie null),
//             bei Gleichstand der Naechste. In den Sack (Tod) kommt jeder, der ihm naeher als 0,75 m kommt, hoechstens zwei.
//             25 s oder bis der Sack voll ist. Glocken hoert man bis 14 m weit, also bevor man ihn sieht.
//   Perchta   schoenes Gesicht (Beschwoerer hat mindestens die Haelfte seiner Aufgaben, kein Impostor): ein Schild fuer alle
//             Nicht-Impostor bis zum Meeting, der erste Mordversuch scheitert sichtbar; sie bleibt 6 s. Haessliches Gesicht:
//             sie holt den Spieler in ihrer Naehe (9 m um den Kreis) mit den wenigsten Aufgaben, sonst den Beschwoerer;
//             sie schwebt als Geist geradewegs (auch durch Waende) mit Laufgeschwindigkeit hin, hoechstens 20 s, ein Opfer.
//   Wendigo   Schneesturm fuer alle, 20 s (Sicht auf 35 %). Wer keinen anderen Lebenden naeher als 3 m hat, wird nach 1 s
//             allein gewittert: Heulen, dann 4 s Gnadenfrist, in der der Wendigo sichtbar naeherkriecht. Ist man danach
//             noch allein, holt er einen. Zu zweit ist man sicher. Einer nach dem anderen, hoechstens zwei Opfer.
//   Yule Cat  eine riesige Katze schleicht eine Runde durch das Haus (feste Wegpunkte, 0,85-fache Laufgeschwindigkeit,
//             hoechstens 45 s). Sie frisst, wer ihr naeher als 1,4 m kommt und keinen Hut traegt, hoechstens zwei.
//             Ihre Augen leuchten ueber dem Sichtschatten: man sieht sie im Dunkeln, bevor man die Katze sieht.
//
// Tode laufen wie beim Burnt Cookie ueber TORs UncheckedMurderPlayer mit Opfer = Taeter (Helpers.MurderPlayer, im Freeplay
// MurderPlayer direkt): Ende-Pruefung, Geist, Lovers und Rundenexport wie bei jedem Tod, kein Schild haelt ein Wesen auf.
// Die Leiche bleibt liegen und kann gemeldet werden (bewusst: so bleibt der Tod im normalen Spielablauf, und "Snowman
// Bodies" macht wie bei jedem Tod einen Schneemann daraus).

using System;
using System.Collections.Generic;
using HarmonyLib;
using TheOtherRoles;
using UnityEngine;
using UnknownsAtlas;
using Object = UnityEngine.Object;

namespace UnknownsColdCase;

internal static partial class WinterSummon
{
    private const float RiseSecs = 1.2f, FadeSecs = 0.8f, ActSecs = 0.9f;
    private const float KrampusSecs = 25f, KrampusSpeed = 0.85f, KrampusReach = 0.75f;
    private const float FairSecs = 6f, UglySecs = 20f, PerchtaNear = 9f, PerchtaReach = 0.8f;
    private const float WendigoSecs = 20f, LoneDist = 3f, LoneBefore = 1f, Grace = 4f;
    private const float CatSecs = 60f, CatSpeed = 0.85f, CatReach = 1.4f;   // eine Runde dauert etwa 49 s (Simulation), Rest als Polster
    internal const float BlizzardVision = 0.35f;

    // Rundgang der Yule Cat (Weltmeter): Parlour, Halle, Long Library, untere Halle, Ostflur, Kaminzimmer, Sternwarte, zurueck
    private static readonly Vector2[] CatRoute =
    {
        new(0f, 8.8f), new(0f, 1.5f), new(-10.5f, -2.0f), new(-1.0f, -6.5f), new(7.8f, -2.0f), new(13.0f, -1.5f), new(12.0f, 9.5f), new(2.5f, 9.0f),
    };

    internal static string Name(WinterBeing b) => b switch
    {
        WinterBeing.Krampus => "the Krampus",
        WinterBeing.Perchta => "Frau Perchta",
        WinterBeing.Wendigo => "the Wendigo",
        _ => "the Yule Cat",
    };

    internal static string DeathLine(WinterBeing b) => b switch
    {
        WinterBeing.Krampus => "taken in the Krampus' sack",
        WinterBeing.Perchta => "taken by Frau Perchta",
        WinterBeing.Wendigo => "taken by the Wendigo",
        _ => "eaten by the Yule Cat",
    };

    private static int MaxTaken(WinterBeing b, byte variant)
    {
        int n = b == WinterBeing.Perchta ? (variant == 0 ? 0 : 1) : 2;
        if (_diag != null && n > 1) n = 1;                     // Selbsttest: genug Dummys fuer alle vier Wesen
        return n;
    }

    // ------------------------------------------------------------------ Zustand
    private static WinterBeing _being;
    private static byte _variant, _summoner = 255;
    private static float _beingStart = -1f, _beingEnd, _leaveAt = -1f, _lastHeard, _actUntil;
    private static Vector2 _pos, _netPos, _shownPos;
    private static int _taken;
    private static bool _faceLeft, _moving;
    internal static float _blizzard;
    // Host
    private static byte _target = 255, _marked = 255;
    private static float _nextTarget, _nextSend, _markedAt, _markCooldown;
    private static int _waypoint;
    private static readonly Dictionary<byte, float> AloneSince = new();
    private static Vector2 _lastSent;
    private static float _lastSentAt, _nextLoneScan;
    // Hostwechsel mitten im Auftritt: war dieser Client im letzten Takt schon Host? Ein neuer Host fuehrt das Wesen nur
    // weiter, wenn der alte sich vor hoechstens TakeoverMax gemeldet hat. Die uebrigen Clients blenden es nach 4 s
    // Funkstille aus und nehmen danach keine Bewegung mehr an: ein spaeter uebernommenes Wesen liefe bei ihnen unsichtbar
    // weiter und holte trotzdem Spieler.
    private static bool _hostBefore;
    private const float TakeoverMax = 2.5f;

    internal static bool BeingActive => _beingStart >= 0f;

    private static void StartBeing(WinterBeing b, byte summoner, byte variant, Vector2 at)
    {
        EndBeing(true);
        _being = b; _summoner = summoner; _variant = variant;
        float now = Time.time;
        _beingStart = now; _lastHeard = now; _leaveAt = -1f; _actUntil = 0f;
        _pos = _netPos = _shownPos = at;
        _taken = 0;
        _faceLeft = false;
        _beingEnd = now + RiseSecs + (b switch
        {
            WinterBeing.Krampus => KrampusSecs,
            WinterBeing.Perchta => variant == 0 ? FairSecs : UglySecs,
            WinterBeing.Wendigo => WendigoSecs,
            _ => CatSecs,
        });
        _target = 255; _marked = 255; _nextTarget = 0f; _nextSend = 0f; _markCooldown = 0f; _waypoint = 0;
        _lastSentAt = 0f; _nextLoneScan = 0f;
        _hostBefore = Host();
        AloneSince.Clear();
        BeingViewStart();
        BeingSound(true);
    }

    /// <summary>Wesen weg: sofort (Meeting, Abbau) oder mit Ausblenden.</summary>
    private static void EndBeing(bool now)
    {
        if (_beingStart < 0f) { _blizzard = now ? 0f : _blizzard; return; }
        if (now)
        {
            _beingStart = -1f; _leaveAt = -1f; _marked = 255;
            _blizzard = 0f;
            BeingViewEnd();
            return;
        }
        if (_leaveAt < 0f) _leaveAt = Time.time;
    }

    // ------------------------------------------------------------------ Takt

    private static void BeingTick(float dt, float now, bool meeting)
    {
        // Schneesturm: weich ein und aus
        bool storm = _beingStart >= 0f && _being == WinterBeing.Wendigo && _leaveAt < 0f && !meeting;
        _blizzard = Mathf.MoveTowards(_blizzard, storm ? 1f : 0f, dt / (storm ? 1.5f : 1.0f));
        BlizzardView(now, dt);
        if (_beingStart < 0f) return;
        if (meeting) { EndBeing(true); return; }
        bool host = Host();
        if (host && !_hostBefore && _leaveAt < 0f)
        {
            // gerade Host geworden (der alte ist gegangen)
            float silent = now - _lastHeard;
            if (Moves() && silent > TakeoverMax)
            {
                Log($"new host: {Name(_being)} was silent for {silent:F1} s, it leaves");
                HostGone();
            }
            else Log($"new host: {Name(_being)} goes on at {_pos.x:F1},{_pos.y:F1} ({_taken} taken, silent for {silent:F1} s)");
        }
        _hostBefore = host;
        if (host && _leaveAt < 0f) HostBeingTick(dt, now);
        else if (!host && _leaveAt < 0f && Moves() && now - _lastHeard > 4f) EndBeing(false);   // der Host ist verstummt
        if (_leaveAt >= 0f && now - _leaveAt > FadeSecs) { EndBeing(true); return; }
        BeingViewTick(dt, now);
    }

    /// <summary>Wie Vector2.MoveTowards.</summary>
    internal static Vector2 Toward(Vector2 from, Vector2 to, float max)
    {
        float x = to.x - from.x, y = to.y - from.y, sq = x * x + y * y;
        if (sq == 0f || (max >= 0f && sq <= max * max)) return to;
        float d = Mathf.Sqrt(sq);
        return Fast.V2(from.x + x / d * max, from.y + y / d * max);
    }

    private static bool Moves() => !(_being == WinterBeing.Perchta && _variant == 0);

    // ------------------------------------------------------------------ Host

    private static void HostBeingStart()
    {
        if (_being == WinterBeing.Perchta && _variant == 1) _target = PickPerchtaTarget(Center);
    }

    private static void HostBeingTick(float dt, float now)
    {
        if (now - _beingStart < RiseSecs) return;
        if (now >= _beingEnd || (_taken >= MaxTaken(_being, _variant) && _being != WinterBeing.Perchta) || (_being == WinterBeing.Perchta && _variant == 1 && _taken >= 1))
        {
            HostGone();
            return;
        }
        if (now < _actUntil) return;
        bool kills = KillsAllowed(now);
        float speed = WalkSpeed();
        switch (_being)
        {
            case WinterBeing.Krampus:
            {
                if (now >= _nextTarget) { _target = PickKrampusTarget(); _nextTarget = now + 1f; }
                var t = Player(_target);
                if (Valid(t)) _pos = WinterSummonPath.Step(_pos, t.GetTruePosition(), KrampusSpeed * speed * dt);
                if (kills) foreach (var p in PlayerControl.AllPlayerControls)
                    if (Valid(p) && Fast.Dist(p.GetTruePosition(), _pos) <= KrampusReach) { HostTake(p); break; }
                break;
            }
            case WinterBeing.Perchta:
            {
                if (_variant == 0) break;
                var t = Player(_target);
                if (!Valid(t)) { _target = PickPerchtaTarget(_pos); t = Player(_target); }
                if (t == null) break;
                Vector2 to = t.GetTruePosition();
                _pos = Toward(_pos, to, speed * dt);
                if (kills && Fast.Dist(_pos, to) <= PerchtaReach) HostTake(t);
                break;
            }
            case WinterBeing.Wendigo:
                HostWendigo(dt, now, kills);
                break;
            default:
            {
                if (_waypoint >= CatRoute.Length) { HostGone(); return; }
                Vector2 wp = CatRoute[_waypoint];
                _pos = WinterSummonPath.Step(_pos, wp, CatSpeed * speed * dt);
                if (Fast.Dist(_pos, wp) < 0.3f) _waypoint++;
                if (kills) foreach (var p in PlayerControl.AllPlayerControls)
                    if (Valid(p) && !WearsHat(p) && Fast.Dist(p.GetTruePosition(), _pos) <= CatReach) { HostTake(p); break; }
                break;
            }
        }
        // Herzschlag: auch ein stehendes Wesen (Wendigo vor dem Wittern) meldet sich einmal je Sekunde, sonst blenden es
        // die Clients nach 4 s Funkstille aus (Sturm, Heulen und Todeszeile gingen dann nur beim Host).
        if (_beingStart >= 0f && _leaveAt < 0f && now >= _nextSend && (Fast.Sq(_pos, _lastSent) > 1e-6f || now - _lastSentAt >= 1f))
        {
            _nextSend = now + 0.2f;
            _lastSent = _pos;
            _lastSentAt = now;
            Vector2 p = _pos;
            Send(SubMove, w => { w.Write(p.x); w.Write(p.y); });
        }
    }

    private static void HostWendigo(float dt, float now, bool kills)
    {
        // allein-Zeiten fuehren (zehnmal je Sekunde reicht: jeder Vergleich liest Positionen aus Il2Cpp)
        if (now >= _nextLoneScan)
        {
            _nextLoneScan = now + 0.1f;
            foreach (var p in PlayerControl.AllPlayerControls)
            {
                if (!Valid(p)) { if (p != null) AloneSince.Remove(p.PlayerId); continue; }
                if (Lone(p)) { if (!AloneSince.ContainsKey(p.PlayerId)) AloneSince[p.PlayerId] = now; }
                else AloneSince.Remove(p.PlayerId);
            }
        }
        if (_marked == 255)
        {
            if (!kills || now < _markCooldown) return;
            byte pick = 255;
            float since = float.MaxValue;
            foreach (var kv in AloneSince)
                if (now - kv.Value >= LoneBefore && kv.Value < since && !DiagSpared(kv.Key)) { since = kv.Value; pick = kv.Key; }
            var t = Player(pick);
            if (t == null) return;
            _marked = pick;
            _markedAt = now;
            // er taucht 3 m hinter dem Opfer im Schnee auf
            float a = (float)Rnd.NextDouble() * Mathf.PI * 2f;
            _pos = t.GetTruePosition() + Fast.V2(Mathf.Cos(a), Mathf.Sin(a)) * 3f;
            Vector2 at = _pos;
            Send(SubEvent, w => { w.Write(EvHowl); w.Write(pick); w.Write(at.x); w.Write(at.y); });
            OnEvent(EvHowl, pick, at);
            Log($"wendigo scents {t.Data?.PlayerName} (alone)");
            return;
        }
        var m = Player(_marked);
        if (!Valid(m) || !Lone(m))
        {
            byte pid = _marked;
            Vector2 at = _pos;
            _marked = 255;
            _markCooldown = now + 2f;
            Send(SubEvent, w => { w.Write(EvSpared); w.Write(pid); w.Write(at.x); w.Write(at.y); });
            OnEvent(EvSpared, pid, at);
            Log($"wendigo lost its prey ({(Valid(m) ? "found company" : "gone")})");
            return;
        }
        Vector2 to = m.GetTruePosition();
        float left = Mathf.Max(0.05f, Grace - (now - _markedAt));
        float d = Fast.Dist(_pos, to);
        _pos = Toward(_pos, to, Mathf.Max(0f, d - 0.5f) / left * dt);
        if (now - _markedAt >= Grace)
        {
            _pos = to;
            _marked = 255;
            _markCooldown = now + 2.5f;
            if (kills) HostTake(m);
        }
    }

    private static void HostTake(PlayerControl p)
    {
        if (!Valid(p)) return;
        byte pid = p.PlayerId;
        Vector2 at = p.GetTruePosition();
        _actUntil = Time.time + ActSecs;
        Send(SubEvent, w => { w.Write(EvTaken); w.Write(pid); w.Write(at.x); w.Write(at.y); });
        OnEvent(EvTaken, pid, at);
        try
        {
            if (WinterExtras.FreePlay())
            {
                HideNextKillAnimation();
                p.MurderPlayer(p, MurderResultFlags.Succeeded);
            }
            else Helpers.MurderPlayer(p, p, false);
            Log($"{Name(_being)} took {p.Data?.PlayerName} ({_taken}/{MaxTaken(_being, _variant)})");
        }
        catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} kill failed: {e.Message}"); }
    }

    private static System.Reflection.FieldInfo _hideAnimField;
    private static void HideNextKillAnimation()
    {
        try
        {
            _hideAnimField ??= AccessTools.Field(AccessTools.TypeByName("TheOtherRoles.Patches.KillAnimationCoPerformKillPatch"), "hideNextAnimation");
            _hideAnimField?.SetValue(null, true);
        }
        catch { }
    }

    private static void HostGone()
    {
        if (_leaveAt >= 0f) return;
        Vector2 at = _pos;
        Send(SubEvent, w => { w.Write(EvGone); w.Write((byte)255); w.Write(at.x); w.Write(at.y); });
        OnEvent(EvGone, 255, at);
        Log($"{Name(_being)} is gone ({_taken} taken)");
    }

    private static float WalkSpeed()
    {
        try { float s = PlayerControl.LocalPlayer.MyPhysics.TrueSpeed; if (s > 0.5f && s < 12f) return s; } catch { }
        return 2.5f;
    }

    /// <summary>Kann geholt werden: lebt, nicht im Vent, nicht auf Leiter oder Plattform, nicht der Testspieler im Selbsttest.</summary>
    private static bool Valid(PlayerControl p)
    {
        try
        {
            return p != null && p.Data != null && !p.Data.IsDead && !p.Data.Disconnected && !p.inVent && !p.onLadder && !p.inMovingPlat
                   && !DiagSpared(p.PlayerId);
        }
        catch { return false; }
    }

    private static bool Lone(PlayerControl p)
    {
        Vector2 me = p.GetTruePosition();
        foreach (var o in PlayerControl.AllPlayerControls)
        {
            if (o == null || o == p || !Alive(o) || o.inVent) continue;
            if (Fast.Dist(o.GetTruePosition(), me) <= LoneDist) return false;
        }
        return true;
    }

    internal static bool WearsHat(PlayerControl p)
    {
        try
        {
            string hat = null;
            try { hat = p.CurrentOutfit?.HatId; } catch { }
            if (string.IsNullOrEmpty(hat)) hat = p.Data?.DefaultOutfit?.HatId;
            return !string.IsNullOrEmpty(hat) && hat != "hat_NoHat";
        }
        catch { return false; }
    }

    private static byte PickKrampusTarget()
    {
        PlayerControl best = null;
        int bestTasks = int.MaxValue;
        float bestD = float.MaxValue;
        foreach (var p in PlayerControl.AllPlayerControls)
        {
            if (!Valid(p)) continue;
            int t = TasksDone(p);
            float d = Fast.Dist(p.GetTruePosition(), _pos);
            if (t < bestTasks || (t == bestTasks && d < bestD)) { best = p; bestTasks = t; bestD = d; }
        }
        return best != null ? best.PlayerId : (byte)255;
    }

    private static byte PickPerchtaTarget(Vector2 from)
    {
        PlayerControl best = null;
        int bestTasks = int.MaxValue;
        float bestD = float.MaxValue;
        foreach (var p in PlayerControl.AllPlayerControls)
        {
            if (!Valid(p)) continue;
            float d = Fast.Dist(p.GetTruePosition(), from);
            if (d > PerchtaNear) continue;
            int t = TasksDone(p);
            if (t < bestTasks || (t == bestTasks && d < bestD)) { best = p; bestTasks = t; bestD = d; }
        }
        if (best == null) { var s = Player(_summoner); if (Valid(s)) best = s; }
        return best != null ? best.PlayerId : (byte)255;
    }

    // ------------------------------------------------------------------ Nachrichten (alle Clients)

    private static void OnMove(Vector2 at)
    {
        if (_beingStart < 0f || _leaveAt >= 0f) return;
        _netPos = at;
        if (!Host())
        {
            _pos = at;                                         // ein neuer Host uebernimmt das Wesen dort, wo es steht
            // ... und die Yule Cat an der Stelle ihrer Runde: Wegpunkte mitzaehlen wie der Host (der zaehlt bei 0,3 m weiter;
            // hier kommen nur fuenf Positionen je Sekunde an, deshalb 0,6 m). Sonst liefe sie nach einem Hostwechsel zum
            // ersten Wegpunkt zurueck und begaenne die Runde von vorn.
            if (_being == WinterBeing.YuleCat)
                while (_waypoint < CatRoute.Length && Fast.Dist(at, CatRoute[_waypoint]) < 0.6f) _waypoint++;
        }
        _lastHeard = Time.time;
    }

    private static void OnEvent(byte kind, byte pid, Vector2 at)
    {
        _lastHeard = Time.time;
        switch (kind)
        {
            case EvTaken:
            {
                // Todeszeile zuerst: auch wenn das Wesen hier schon ausgeblendet ist, stirbt das Opfer nicht "durch sich selbst"
                VictimBy[pid] = _being;
                if (_beingStart < 0f) return;
                _taken++;                                          // auf allen Clients, damit ein neuer Host weiterzaehlt
                _actUntil = Time.time + ActSecs;
                if (_being == WinterBeing.Wendigo || _being == WinterBeing.Perchta) { _pos = _netPos = _shownPos = at + Fast.V2(0.25f, 0f); }
                _faceLeft = at.x < _shownPos.x;
                TakeFx(_being, at);
                var lp = PlayerControl.LocalPlayer;
                if (lp != null && lp.PlayerId == pid)
                    Toast(_being switch
                    {
                        WinterBeing.Krampus => "The Krampus stuffed you into his sack.",
                        WinterBeing.Perchta => "Frau Perchta came for the laziest one: you.",
                        WinterBeing.Wendigo => "You stood alone. The Wendigo took you.",
                        _ => "No hat, no mercy. The Yule Cat ate you.",
                    });
                if (_marked == pid) _marked = 255;
                return;
            }
            case EvGone:
                if (_beingStart >= 0f && _leaveAt < 0f) { _leaveAt = Time.time; BeingSound(false); }
                return;
            case EvHowl:
            {
                if (_beingStart < 0f) return;
                _marked = pid;
                _markedAt = Time.time;
                _pos = _netPos = _shownPos = at;
                HowlFx(pid);
                var lp = PlayerControl.LocalPlayer;
                if (lp != null && lp.PlayerId == pid) Toast("A howl right behind you! Find someone, quickly!");
                return;
            }
            case EvSpared:
                if (_marked == pid) _marked = 255;
                return;
        }
    }
}
