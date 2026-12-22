// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// PolarWinterWorld - Welt-Mechanik der Heiligabend-Nachtfahrt (Kartendatei Resources/maps/polarwinter, "world": "polarwinter";
// User 06.11.). Die Zugfahrt selbst (Landschaft zieht vorbei, Rauch-Sabotage, Funken, Bremsen) gehoert Unknown's Atlas: diese
// Welt holt sich die Atlas-Welt "train" aus AtlasMapFile.Worlds und reicht alles an sie weiter. Dazu kommt, rein lokal:
//   - Schneefall im Freien: die Flocken treiben mit der Fahrt nach Westen (je schneller der Zug, desto staerker), ueber den
//     Wagen und dem Oberdeck-Bild sind sie unsichtbar.
//   - Atemwoelkchen fuer lebende Spieler auf den offenen Plattformen und dem Laufsteg.
// Die Fahrtgeschwindigkeit liest sie per Reflection aus AtlasTrainWorld.Speed (internal in Atlas); ohne sie gilt die Reisefahrt.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnknownsAtlas;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UnknownsColdCase;

internal sealed class PolarWinterWorld : IAtlasMapWorld
{
    internal const string Key = "polarwinter";

    // Drinnen (Weltmeter aus der Kartendatei): Wagen der Hauptebene ohne Plattform und Laufbrett, das Oberdeck-Bild
    private static readonly WinterBox[] Indoor =
    {
        new(-26.6f, 1.0f, 24.7f, 5.55f),
        new(-22.4f, -8.4f, 7.8f, -0.65f),
    };

    internal static bool IsIndoor(Vector2 p) => WinterBox.Any(Indoor, p.x, p.y);

    internal static void Register()
    {
        AtlasMapFile.Worlds[Key] = () => new PolarWinterWorld();
    }

    private readonly IAtlasMapWorld _train;
    private static Func<float> _speed;          // als Delegat: PropertyInfo.GetValue verpackt je Frame ein Ergebnis
    private static bool _speedLooked;

    private PolarWinterWorld()
    {
        try { if (AtlasMapFile.Worlds.TryGetValue("train", out var f) && f != null) _train = f(); }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase/Polar] Atlas train world unavailable: {e.Message}"); }
    }

    private static float Speed()
    {
        if (!_speedLooked)
        {
            _speedLooked = true;
            try
            {
                var get = typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.AtlasTrainWorld")
                    ?.GetProperty("Speed", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetGetMethod(true);
                if (get != null) _speed = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), get);
            }
            catch { }
        }
        try { if (_speed != null) return _speed(); }
        catch { }
        return 6f;
    }

    private const int FlakeCount = 260;
    private Transform _root;
    private WinterFlakes _flakes;
    private WinterBreath _breath;
    private bool _hidden;
    private float _stretch;
    private static Sprite _dot;

    private static Sprite Dot()
    {
        if (_dot != null) return _dot;
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = Fast.C32(255, 255, 255, (byte)(255 * a * a));
            }
        Fast.Pixels(tex, px);
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        _dot = Sprite.Create(tex, new Rect(0, 0, n, n), Fast.V2(0.5f, 0.5f), 100f);
        _dot.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        return _dot;
    }

    public void OnBuilt(Transform worldRoot)
    {
        try { _train?.OnBuilt(worldRoot); }
        catch (Exception e) { ColdCasePlugin.Logger.LogError($"[ColdCase/Polar] train world build failed: {e}"); }
        var go = new GameObject("ColdCase_PolarWinter") { layer = 11 };
        go.transform.SetParent(worldRoot, false);
        _root = go.transform;
        var cam = Camera.main;
        Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
        _flakes = new WinterFlakes(_root, Dot(), FlakeCount, Indoor, c, 0.12f, Fast.Rgba(0.9f, 0.94f, 1f), 0.5f, 0.85f, 0.35f, 0.9f, 0.8f, 1.25f);
        _breath = new WinterBreath(_root, Dot(), Indoor);
        _hidden = false;
        _stretch = 1f;
        ColdCasePlugin.Logger.LogInfo($"[ColdCase/Polar] Christmas Eve world built: {FlakeCount} snowflakes, train world {(_train != null ? "on" : "missing")}");
    }

    public void Tick(float dt)
    {
        try { _train?.Tick(dt); }
        catch { }
        if (!Fast.Alive(_root)) return;
        var cam = ColdCaseFrame.Cam;
        if (cam is null) return;
        Vector3 c = cam.transform.position;
        float halfH = cam.orthographicSize + 0.6f, halfW = halfH * cam.aspect + 0.6f;
        bool cutscene = ColdCaseFrame.Meeting;
        if (_hidden != cutscene) { _hidden = cutscene; _root.gameObject.SetActive(!cutscene); }
        if (cutscene) return;

        // Schnee: faellt "nach unten" (Sueden) und treibt mit dem Fahrtwind nach Westen
        float t = ColdCaseFrame.Now;
        float wind = 0.35f + Speed() * 0.55f;
        // Streckung im Fahrtwind: aendert sich nur beim Anfahren und Bremsen, erst ab einem Hundertstel neu schreiben
        float stretch = 1f + Mathf.Clamp01(wind / 4f) * 1.4f;
        bool scale = Mathf.Abs(stretch - _stretch) > 0.01f;
        if (scale) _stretch = stretch;
        var fl = _flakes.All;
        for (int i = 0; i < fl.Length; i++)
        {
            ref var f = ref fl[i];
            f.Y -= (f.Fall + Mathf.Sin(t * 1.1f + f.Phase) * 0.15f) * dt;
            f.X -= wind * f.Drift * dt;
            if (f.X < c.x - halfW) { f.X = c.x + halfW; f.Y = c.y + Random.Range(-halfH, halfH); }
            else if (f.X > c.x + halfW) f.X -= 2 * halfW;
            if (f.Y < c.y - halfH) f.Y += 2 * halfH;
            else if (f.Y > c.y + halfH) f.Y -= 2 * halfH;
            if (scale) f.T.localScale = Fast.V3(f.Size * stretch, f.Size, 1f);
            _flakes.Show(ref f);
        }

        // Atemwoelkchen im Freien (Plattform, Laufbrett, Fuehrerstand-Umlauf)
        _breath.Tick(t, dt, -wind * 0.25f);
    }

    public float VisionFactor(Vector2 pos)
    {
        try { return _train != null ? _train.VisionFactor(pos) : 1f; }
        catch { return 1f; }
    }

    public void OnDestroy()
    {
        try { _train?.OnDestroy(); }
        catch { }
        _flakes = null;                          // Flocken und Atem haengen unter _root
        _breath = null;
        if (_root != null) Object.Destroy(_root.gameObject);
        _root = null;
    }
}
