// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// KrampusMarketWorld - Welt-Mechanik von "Krampus Market": die Lichtsabotage laeuft wie im Vorspann ab (User 11.11.).
// Die Turmglocke schlaegt, und mit jedem Schlag geht bei EINEM Spieler das Licht aus, bis der ganze Markt dunkel ist.
//
// Ohne eigene Nachricht: jeder Client erkennt den Beginn der Sabotage am Schaltersystem der Skeld (Ist- ungleich
// Sollstellung) und rechnet die Reihenfolge selbst aus. Sie haengt nur an Dingen, die bei allen gleich sind (lebende
// Spieler und die Schalterstellung zu Beginn), also hoeren alle dieselben Schlaege und jeder kennt seinen eigenen.
// Die Dunkelheit selbst bleibt die von Among Us: SwitchSystem.Value ist der rein lokale Helligkeitswert, den das
// Spiel bei einer Lichtsabotage langsam auf 0 zieht (TOR liest denselben Wert fuer seine Rollen). Bis zum eigenen
// Schlag haelt diese Welt ihn auf 255, beim Schlag setzt sie ihn auf 0. Wer von der Sabotage ohnehin nichts merkt
// (Impostor, Geister), bekommt trotzdem einen Platz in der Reihe, damit die Reihenfolge keine Rolle verraet.
// Nach der Reparatur hellt das Spiel wie gewohnt wieder auf.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal sealed class KrampusMarketWorld : IAtlasMapWorld
{
    internal const string Key = "krampusmarket";
    private const string LogPrefix = "[ColdCase/Krampus]";

    /// <summary>Zeit bis zum ersten Schlag und Dauer der ganzen Reihe (der Abstand ergibt sich aus der Spielerzahl).</summary>
    private const float FirstStroke = 0.8f, WholeRow = 8f, MinGap = 0.5f, MaxGap = 1.2f;

    private bool _active;
    private float _startedAt, _gap;
    private int _count, _struck, _localSlot;
    private bool _localOut;

    public void OnBuilt(Transform worldRoot) { }
    public float VisionFactor(Vector2 pos) => 1f;
    public void OnDestroy() { _active = false; _ship = null; _switches = null; }

    private ShipStatus _ship;
    private SwitchSystem _switches;

    /// <summary>Schaltersystem der Karte, einmal je Schiff gesucht.</summary>
    private SwitchSystem Switches()
    {
        var now = ShipStatus.Instance;
        if (!Fast.Alive(now)) return null;
        if (_switches == null || !Fast.Alive(_ship) || _ship.Pointer != now.Pointer) { _ship = now; _switches = FindSwitches(now); }
        return _switches;
    }

    private static SwitchSystem FindSwitches(ShipStatus ship)
    {
        try
        {
            if (!ship.Systems.ContainsKey(SystemTypes.Electrical)) return null;
            return ship.Systems[SystemTypes.Electrical].TryCast<SwitchSystem>();
        }
        catch { return null; }
    }

    public void Tick(float dt)
    {
        var sys = Switches();
        bool lightsOut = sys != null && sys.ActualSwitches != sys.ExpectedSwitches;
        if (!lightsOut) { _active = false; return; }
        if (!_active) Begin(sys);

        float t = Time.time - _startedAt;
        int due = t < FirstStroke ? 0 : Math.Min(_count, 1 + (int)((t - FirstStroke) / _gap));
        while (_struck < due)
        {
            bool mine = _struck == _localSlot;
            if (mine) { _localOut = true; sys.Value = 0; }
            Bell(mine ? 0.9f : 0.45f);
            _struck++;
        }
        // Until the own stroke the light stays on: the game lowers the value a little every tick, this puts it back.
        // After it the value stays down: every switch somebody flips sends the host's value along, and a host
        // whose own stroke is still to come would light this client up again for a moment.
        if (_localSlot >= 0) sys.Value = _localOut ? (byte)0 : (byte)255;
    }

    private void Begin(SwitchSystem sys)
    {
        _active = true;
        _startedAt = Time.time;
        _struck = 0;
        _localOut = false;
        _localSlot = -1;
        int seed = sys.ActualSwitches ^ sys.ExpectedSwitches;
        var row = new List<(int Rank, byte Id)>();
        try
        {
            foreach (var p in PlayerControl.AllPlayerControls)
            {
                if (p == null || p.Data == null || p.Data.IsDead || p.Data.Disconnected) continue;
                row.Add(((p.PlayerId * 37 + seed * 11) % 251, p.PlayerId));
            }
        }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} player row: {e.Message}"); }
        row.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Id.CompareTo(b.Id));
        _count = row.Count;
        _gap = Mathf.Clamp(WholeRow / Mathf.Max(1, _count), MinGap, MaxGap);
        var lp = PlayerControl.LocalPlayer;
        if (lp != null) _localSlot = row.FindIndex(r => r.Id == lp.PlayerId);
        ColdCasePlugin.Logger.LogInfo($"{LogPrefix} lights sabotage: {_count} stroke(s), one every {_gap:F2} s, own stroke {(_localSlot >= 0 ? (_localSlot + 1).ToString() : "none")}");
    }

    // ------------------------------------------------------------------ Glocke

    private const int Rate = 24000;
    private static AudioClip _bell;

    private static void Bell(float volume)
    {
        try
        {
            if (_bell == null) _bell = CcSfx.Clip("krampus_bell") ?? MakeBell();   // Aufnahme, sonst errechnet
            SoundManager.Instance.PlaySound(_bell, false, volume);
        }
        catch { }
    }

    private static AudioClip MakeBell()
    {
        // Teiltoene einer Turmglocke (Unterton, Prime, Terz, Quinte, Oktave und zwei hohe), die hohen klingen schneller ab
        (float Ratio, float Amp, float Decay)[] partials =
        {
            (0.5f, 0.55f, 0.9f), (1f, 1f, 1.3f), (1.19f, 0.7f, 1.8f), (1.5f, 0.5f, 2.4f),
            (2f, 0.6f, 3.2f), (2.76f, 0.3f, 5f), (4.07f, 0.18f, 7f),
        };
        const float f0 = 196f, seconds = 2.6f;
        int n = (int)(Rate * seconds);
        var s = new float[n];
        float peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, v = 0f;
            foreach (var p in partials) v += p.Amp * Mathf.Exp(-p.Decay * t) * Mathf.Sin(2f * Mathf.PI * f0 * p.Ratio * t);
            v *= Mathf.Clamp01(t / 0.004f) * Mathf.Clamp01((seconds - t) / 0.2f);   // Anschlag ohne Knacks, Ende ohne Abriss
            s[i] = v;
            peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        if (peak > 0f) for (int i = 0; i < n; i++) s[i] *= 0.8f / peak;
        var clip = AudioClip.Create("coldcase_krampus_bell", n, 1, Rate, false);
        clip.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        Fast.Samples(clip, s);
        return clip;
    }
}
