// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// GlacierIce - die Ice Rink auf Glacier Lodge ist glatt (User 06.12.: "Ja, richtig glatt"). Auf der Eisflaeche nimmt der
// eigene Spieler Schwung mit: der Stick beschleunigt nur langsam in seine Richtung, losgelassen gleitet man fast ungebremst
// weiter, bis man an die Bande stoesst und leicht zurueckprallt. Verlaesst man die Flaeche, gilt sofort wieder die normale
// Bewegung.
//
// Rein lokal: jeder bewegt nur seine eigene Figur, die anderen sehen das Gleiten ueber die normale Positionsuebertragung.
// Die Eisflaeche ist die Raumflaeche "rink" aus map.json. Die Rechnung laeuft nach allen anderen Geschwindigkeits-Patches
// (Plaetzchen, Giant), damit deren Faktoren in die Hoechstgeschwindigkeit eingehen. Tote, Spieler im Vent und alles, was
// CanMove abschaltet (Aufgaben, Meetings, Kill-Szenen), loescht den Schwung.
//
// Selbsttest nur mit Atlas-Einstellung Diagnostics.TaskTest = "ice" auf Glacier Lodge: Spieler auf das Eis setzen,
// 1,5 s nach rechts schieben, loslassen und messen, wie weit er gleitet; Fotos nach <Spiel>\AtlasShots.

using System;
using HarmonyLib;
using UnityEngine;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal sealed class GlacierIceWorld : IAtlasMapWorld
{
    internal const string Key = "glacier";
    private const string LogPrefix = "[ColdCase/Ice]";

    /// <summary>Beschleunigung in Stickrichtung (Einheiten/s^2), Luftwiderstand (1/s), Prallfaktor an der Bande,
    /// Hoechstgeschwindigkeit als Vielfaches der Laufgeschwindigkeit.</summary>
    private const float Accel = 2.4f, Drag = 0.12f, Bounce = 0.35f, TopSpeed = 1.3f;

    internal static GlacierIceWorld Current;

    private readonly Vector2[] _ice;
    private Vector2 _min, _max;
    private bool _on, _announced;
    private Vector2 _v, _lastPos;

    internal GlacierIceWorld(Vector2[] ice)
    {
        _ice = ice;
        _min = new Vector2(float.MaxValue, float.MaxValue);
        _max = new Vector2(float.MinValue, float.MinValue);
        foreach (var p in ice) { _min = Vector2.Min(_min, p); _max = Vector2.Max(_max, p); }
    }

    /// <summary>Eisflaeche aus der Kartendefinition; ohne Raum "rink" gibt es keine Welt.</summary>
    internal static GlacierIceWorld TryCreate(AtlasMapDef d)
    {
        if (d?.Rooms == null) return null;
        foreach (var r in d.Rooms)
            if (r.Key == "rink" && r.Area != null && r.Area.Length >= 3) return new GlacierIceWorld(r.Area);
        ColdCasePlugin.Logger.LogWarning($"{LogPrefix} no room 'rink' in the map data, the ice stays rough");
        return null;
    }

    public void OnBuilt(Transform worldRoot)
    {
        Current = this;
        _on = false; _v = Vector2.zero;
        _diag = Diag.Wanted ? new Diag(this) : null;
    }

    public float VisionFactor(Vector2 pos) => 1f;

    public void OnDestroy()
    {
        if (Current == this) Current = null;
        _on = false; _diag = null;
    }

    public void Tick(float dt) => _diag?.Tick();

    internal bool OnIce(Vector2 p)
    {
        if (p.x < _min.x || p.y < _min.y || p.x > _max.x || p.y > _max.y) return false;
        bool inside = false;
        for (int i = 0, j = _ice.Length - 1; i < _ice.Length; j = i++)
        {
            Vector2 a = _ice[i], b = _ice[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }

    /// <summary>PlayerPhysics.FixedUpdate des eigenen Spielers, nach allen anderen Patches: body.velocity ist dort
    /// die gewuenschte Laufgeschwindigkeit aus dem Stick (samt Faktoren), daraus wird die Gleitgeschwindigkeit.</summary>
    internal void Step(PlayerPhysics ph)
    {
        var pc = ph.myPlayer;
        var body = ph.body;
        // the position first: almost every step of a round is off the ice
        bool can = Fast.Alive(pc) && Fast.Alive(body) && OnIce(pc.GetTruePosition());
        if (can)
        {
            var d = pc.Data;
            can = Fast.Alive(d) && !d.IsDead && pc.CanMove && !pc.inVent;
        }
        if (!can)
        {
            _on = false;   // beim Verlassen kein Nachgleiten: die normale Bewegung gilt sofort
            return;
        }

        float dt = Time.fixedDeltaTime;
        Vector2 want = body.velocity;
        Vector2 bodyPos = body.position;
        if (!_on)
        {
            _on = true;
            _v = want;                 // mit dem Schwung vom Laufen aufs Eis
            if (!_announced) { _announced = true; ColdCasePlugin.Logger.LogInfo($"{LogPrefix} on the ice (first time this round)"); }
        }
        else
        {
            // Was die Physik wirklich zugelassen hat: an der Bande bleibt die Bewegung in Wandrichtung stecken.
            Vector2 got = Fast.V2((bodyPos.x - _lastPos.x) / dt, (bodyPos.y - _lastPos.y) / dt);
            if (got.x * got.x + got.y * got.y > 100f) got = _v;                  // Sprung (Teleport, Leiter): nicht als Aufprall werten
            if (Mathf.Abs(_v.x) > 0.4f && Mathf.Abs(got.x) < 0.25f * Mathf.Abs(_v.x)) _v.x = -Bounce * _v.x;
            if (Mathf.Abs(_v.y) > 0.4f && Mathf.Abs(got.y) < 0.25f * Mathf.Abs(_v.y)) _v.y = -Bounce * _v.y;
        }

        float walk = Mathf.Max(0.5f, ph.TrueSpeed);
        float wantSq = want.x * want.x + want.y * want.y, wantLen = Mathf.Sqrt(wantSq);
        float top = TopSpeed * Mathf.Max(walk, wantLen);
        if (wantSq > 0.0004f)
        {
            float push = Accel * walk / 2.5f * dt / wantLen;
            _v.x += want.x * push; _v.y += want.y * push;
        }
        float keep = Mathf.Exp(-Drag * dt);
        _v.x *= keep; _v.y *= keep;
        float len = Mathf.Sqrt(_v.x * _v.x + _v.y * _v.y);
        if (len > top) { _v.x *= top / len; _v.y *= top / len; len = top; }
        if (len * len < 0.0025f && wantSq < 0.0004f) _v = Fast.Zero2;
        body.velocity = _v;
        _lastPos = bodyPos;
    }

    internal string DiagState() => $"on ice {_on}, v {_v.x:F2},{_v.y:F2}";

    // ------------------------------------------------------------------ Selbsttest (Diagnostics.TaskTest = "ice")

    private Diag _diag;
    internal static float DiagPush, DiagPushY;   // Stick-Ersatz fuer den Test, 0 = losgelassen

    private sealed class Diag
    {
        internal static bool Wanted =>
            string.Equals(AtlasPlugin.CfgTaskTest?.Value?.Split(',')[0].Trim(), "ice", StringComparison.OrdinalIgnoreCase);

        private readonly GlacierIceWorld _w;
        private float _t0 = -1f;
        private int _phase;
        private Vector2 _start, _release;
        private float _lastLog;

        internal Diag(GlacierIceWorld w) { _w = w; }

        private static void Log(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} diag: {s}");

        private static void Shot(string tag)
        {
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "AtlasShots");
                System.IO.Directory.CreateDirectory(dir);
                string file = System.IO.Path.Combine(dir, $"ice_{tag}_{DateTime.Now:HHmmss}.png");
                ScreenCapture.CaptureScreenshot(file);
                Log($"shot -> {file}");
            }
            catch (Exception e) { Log($"shot failed: {e.Message}"); }
        }

        internal void Tick()
        {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || !lp.CanMove) return;
            if (_t0 < 0f) { _t0 = Time.time; return; }
            float t = Time.time - _t0;
            Vector2 p = lp.GetTruePosition();
            switch (_phase)
            {
                case 0 when t > 0.5f:
                    // linker Rand der Bahn, mittig in der Hoehe
                    Vector2 feet = new((_w._min.x + 1.2f), (_w._min.y + _w._max.y) * 0.5f);
                    Vector2 off = lp.GetTruePosition() - (Vector2)lp.transform.position;
                    try { lp.NetTransform.RpcSnapTo(feet - off); } catch (Exception e) { Log($"snap failed: {e.Message}"); }
                    Log($"placed at {feet.x:F2},{feet.y:F2}, ice box {_w._min.x:F1}..{_w._max.x:F1} x {_w._min.y:F1}..{_w._max.y:F1}");
                    _phase = 1;
                    break;
                case 1 when t > 1.2f:
                    _start = p;
                    Log($"push right from {p.x:F2},{p.y:F2}, onIce {_w.OnIce(p)}");
                    DiagPush = 1f;
                    _phase = 2;
                    break;
                case 2 when t > 2.7f:
                    DiagPush = 0f;
                    _release = p;
                    Log($"released after 1.5 s at {p.x:F2} (pushed {p.x - _start.x:F2}), {_w.DiagState()}");
                    Shot("released");
                    _phase = 3;
                    break;
                case 3:
                    if (t - _lastLog > 0.25f) { _lastLog = t; Log($"t {t - 2.7f:F1} s: x {p.x:F2}, glided {p.x - _release.x:F2}, {_w.DiagState()}"); }
                    if (t > 3.5f && _phase == 3) { Shot("gliding"); _phase = 4; }
                    break;
                case 4:
                    if (t - _lastLog > 0.25f) { _lastLog = t; Log($"t {t - 2.7f:F1} s: x {p.x:F2}, glided {p.x - _release.x:F2}, {_w.DiagState()}"); }
                    if (t > 6.5f)
                    {
                        Shot("end");
                        Log($"result: pushed {_release.x - _start.x:F2}, glided {p.x - _release.x:F2} without input");
                        // zweiter Stoss: von oben mittig nach Sueden gegen die Bande
                        Vector2 top = new((_w._min.x + _w._max.x) * 0.5f, _w._max.y - 1.2f);
                        Vector2 off2 = lp.GetTruePosition() - (Vector2)lp.transform.position;
                        try { lp.NetTransform.RpcSnapTo(top - off2); } catch { }
                        _phase = 5;
                    }
                    break;
                case 5 when t > 7.2f:
                    _start = p;
                    Log($"push down from {p.x:F2},{p.y:F2}, onIce {_w.OnIce(p)}");
                    DiagPushY = -1f;
                    _phase = 6;
                    break;
                case 6 when t > 8.4f:
                    DiagPushY = 0f;
                    _release = p;
                    Log($"released at y {p.y:F2}, {_w.DiagState()}");
                    _phase = 7;
                    break;
                case 7:
                    if (t - _lastLog > 0.2f) { _lastLog = t; Log($"t {t - 8.4f:F1} s: y {p.y:F2}, {_w.DiagState()}"); }
                    if (t > 9.6f && _phase == 7) { Shot("bounce"); _phase = 8; }
                    break;
                case 8:
                    if (t - _lastLog > 0.2f) { _lastLog = t; Log($"t {t - 8.4f:F1} s: y {p.y:F2}, {_w.DiagState()}"); }
                    if (t > 11.5f)
                    {
                        Shot("end2");
                        // Endmarke, auf die der Kartentest wartet
                        AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: all done (ice)");
                        _phase = 9;
                    }
                    break;
            }
        }
    }
}

[HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.FixedUpdate))]
internal static class GlacierIcePatch
{
    [HarmonyPriority(Priority.Last)]
    public static void Postfix(PlayerPhysics __instance)
    {
        try
        {
            var w = GlacierIceWorld.Current;
            if (w == null || !Fast.Alive(__instance) || !ColdCaseFrame.IsMe(__instance.myPlayer)) return;
            if ((GlacierIceWorld.DiagPush != 0f || GlacierIceWorld.DiagPushY != 0f) && __instance.body != null)
                __instance.body.velocity = Fast.V2(GlacierIceWorld.DiagPush, GlacierIceWorld.DiagPushY) * __instance.TrueSpeed;
            w.Step(__instance);
        }
        catch { }
    }
}
