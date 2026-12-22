// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterManorWorld - die Welt-Mechanik von Hollowmere im Winter (rein lokal, nichts geht uebers Netz):
//   - Schneefall: Flocken in der Welt um die Kamera, die im Freien fallen und ueber dem Haus, dem Gewaechshaus und der Gruft
//     unsichtbar sind (drinnen schneit es nicht).
//   - Atemwoelkchen: jeder lebende Spieler im Freien atmet etwa alle 1,6 Sekunden eine kleine Wolke aus (in Blickrichtung).
//   - Kaelte-Sabotage ("Cold Snap" = O2 der Skeld): solange sie laeuft, zieht vom Bildschirmrand ein Frostrand herein.
//   - Aufgaben ohne Konsole: die Kartendaten sind die grosse Hollowmere-Fassung ohne AlignEngine-Konsolen;
//     "Align Engine Output" fliegt vor der Task-Vergabe aus den Listen (wie ein TrimTasks). "Clear Asteroids"
//     ("Shoo the Crows") hat seit 11.12. eine eigene Konsole im Brunnenhof (WinterManorTasksD) und bleibt.
// Bilder sind zur Laufzeit gezeichnet (weiche Scheiben, Frostrand), Layer 11 fuer die Welt, Kamera-Kind fuer den Rand.

using System.Collections.Generic;
using UnityEngine;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal sealed class WinterManorWorld : IAtlasMapWorld
{
    // Drinnen in Weltmetern (villa_layout: Haus 0-34 x 0-24, Gewaechshaus 40-50 x 2-12, Gruft 44-50 x 28-36; wx = x - 17, wy = 14 - y)
    private static readonly WinterBox[] Indoor =
    {
        new(-17.2f, -10.2f, 17.2f, 14.2f),
        new(22.8f, 1.8f, 33.2f, 12.2f),
        new(26.8f, -22.2f, 33.2f, -13.8f),
    };

    internal static bool IsIndoor(Vector2 p) => WinterBox.Any(Indoor, p.x, p.y);

    private const int FlakeCount = 240;
    private Transform _root;
    private WinterFlakes _flakes;
    private WinterBreath _breath;
    private SpriteRenderer _frost;
    private float _frostAlpha, _coldCheckAt;
    private bool _cold, _hidden, _frostShown;

    private static Sprite _dot, _frostSprite;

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

    // Frostrand: Mitte frei, Rand weiss-blau mit Eisnadeln
    private static Sprite FrostSprite()
    {
        if (_frostSprite != null) return _frostSprite;
        const int w = 256, h = 144;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        var rnd = new System.Random(7);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float edge = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                float a = Mathf.Clamp01((edge - 0.62f) / 0.38f);
                a = a * a * (0.75f + 0.25f * (float)rnd.NextDouble());
                px[y * w + x] = Fast.C32(214, 232, 255, (byte)(235 * a));
            }
        Fast.Pixels(tex, px);
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        _frostSprite = Sprite.Create(tex, new Rect(0, 0, w, h), Fast.V2(0.5f, 0.5f), 100f);
        _frostSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        return _frostSprite;
    }

    // ------------------------------------------------------------------ Aufgaben ohne Konsole

    private bool _tasksTrimmed;

    /// <summary>Ohne AlignEngine-Konsolen waere "Align Engine Output" unloesbar; die Crew koennte dann nicht ueber Tasks
    /// gewinnen. Die Aufgabe fliegt aus den Listen der Karte, bevor der Host Tasks verteilt (Kartenbau und erster Tick,
    /// beides harmlos doppelt).</summary>
    private void TrimTasks()
    {
        if (_tasksTrimmed) return;
        var ship = ShipStatus.Instance;
        if (ship == null) return;
        _tasksTrimmed = true;
        int before = Count(ship.CommonTasks) + Count(ship.ShortTasks) + Count(ship.LongTasks);
        ship.CommonTasks = WithoutConsoleless(ship.CommonTasks);
        ship.ShortTasks = WithoutConsoleless(ship.ShortTasks);
        ship.LongTasks = WithoutConsoleless(ship.LongTasks);
        int after = Count(ship.CommonTasks) + Count(ship.ShortTasks) + Count(ship.LongTasks);
        if (after != before) ColdCasePlugin.Logger.LogInfo($"[ColdCase/Manor] removed {before - after} task(s) without console (Align Engine Output)");
    }

    private static int Count(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<NormalPlayerTask> a) => a?.Length ?? 0;

    private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<NormalPlayerTask> WithoutConsoleless(
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<NormalPlayerTask> a)
    {
        if (a == null) return a;
        var keep = new List<NormalPlayerTask>();
        foreach (var t in a) if (t == null || t.TaskType != TaskTypes.AlignEngineOutput) keep.Add(t);
        return keep.Count == a.Length ? a : new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<NormalPlayerTask>(keep.ToArray());
    }

    public void OnBuilt(Transform worldRoot)
    {
        _tasksTrimmed = false;
        try { TrimTasks(); } catch (System.Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase/Manor] task trim failed: {e.Message}"); }
        var go = new GameObject("ColdCase_WinterManor") { layer = 11 };
        go.transform.SetParent(worldRoot, false);
        _root = go.transform;
        var cam = Camera.main;
        Vector3 c = cam != null ? cam.transform.position : Vector3.zero;
        _flakes = new WinterFlakes(_root, Dot(), FlakeCount, Indoor, c, 0.13f, Fast.White, 0.55f, 0.9f, 0.55f, 1.25f, -0.35f, 0.15f);
        _breath = new WinterBreath(_root, Dot(), Indoor);
        _hidden = _cold = false;
        _coldCheckAt = 0f;
        ColdCasePlugin.Logger.LogInfo($"[ColdCase/Manor] winter world built: {FlakeCount} snowflakes");
        try { WinterSummon.Build(worldRoot); } catch (System.Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase/Manor] summoning circle failed: {e}"); }
    }

    public void Tick(float dt)
    {
        if (!_tasksTrimmed) { try { TrimTasks(); } catch { } }
        WinterSummon.Tick(dt);                                    // Beschwoerungskreis: laeuft auch im Meeting (Aufraeumen)
        if (!Fast.Alive(_root)) return;
        var cam = ColdCaseFrame.Cam;
        if (cam is null) return;
        Vector3 c = cam.transform.position;
        float halfH = cam.orthographicSize + 0.6f, halfW = halfH * cam.aspect + 0.6f;
        bool cutscene = ColdCaseFrame.Meeting;
        if (_hidden != cutscene) { _hidden = cutscene; _root.gameObject.SetActive(!cutscene); }
        if (cutscene) return;

        // Schneefall
        float t = ColdCaseFrame.Now;
        var fl = _flakes.All;
        for (int i = 0; i < fl.Length; i++)
        {
            ref var f = ref fl[i];
            f.Y -= f.Fall * dt;
            f.X += (f.Drift + Mathf.Sin(t * 0.9f + f.Phase) * 0.25f) * dt;
            if (f.Y < c.y - halfH) { f.Y = c.y + halfH; f.X = c.x + Random.Range(-halfW, halfW); }
            if (f.X < c.x - halfW) f.X += 2 * halfW;
            else if (f.X > c.x + halfW) f.X -= 2 * halfW;
            if (f.Y > c.y + halfH) f.Y -= 2 * halfH;
            _flakes.Show(ref f);
        }

        // Atemwoelkchen
        _breath.Tick(t, dt, 0f);

        // Kaelte-Sabotage: Frostrand (zehnmal je Sekunde nachsehen, die Blende selbst laeuft jeden Frame)
        if (t >= _coldCheckAt || t < _coldCheckAt - 1f)
        {
            _coldCheckAt = t + 0.1f;
            _cold = false;
            try
            {
                var ship = ShipStatus.Instance;
                if (Fast.Alive(ship) && ship.Systems.TryGetValue(SystemTypes.LifeSupp, out var sys))
                {
                    var o2 = sys.TryCast<LifeSuppSystemType>();
                    _cold = o2 != null && o2.IsActive;
                }
            }
            catch { }
        }
        _frostAlpha = Mathf.MoveTowards(_frostAlpha, _cold ? 0.85f + 0.1f * Mathf.Sin(t * 1.7f) : 0f, dt * 0.6f);
        if (_frostAlpha > 0f && !Fast.Alive(_frost))
        {
            var go = new GameObject("ColdCase_Frost") { layer = 5 };
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = Fast.V3(0f, 0f, -29f);
            _frost = go.AddComponent<SpriteRenderer>();
            _frost.sprite = FrostSprite();
        }
        if (Fast.Alive(_frost) && (_frostAlpha > 0f || _frostShown))
        {
            _frostShown = _frostAlpha > 0f;                       // nach dem Ausblenden ein letztes Mal schreiben, dann Ruhe
            float sc = Mathf.Max(0.01f, _frost.transform.parent.lossyScale.y);
            float h = cam.orthographicSize * 2f / sc, w = h * cam.aspect;
            _frost.transform.localScale = Fast.V3(w / 2.56f, h / 1.44f, 1f);
            _frost.color = Fast.Rgba(1f, 1f, 1f, _frostAlpha);
        }
    }

    public float VisionFactor(Vector2 pos) => WinterSummon.VisionFactor(pos);

    public void OnDestroy()
    {
        try { WinterSummon.Destroy(); } catch { }
        _flakes = null;                                           // Flocken und Atem haengen unter _root
        _breath = null;
        if (_root != null) Object.Destroy(_root.gameObject);
        if (_frost != null) Object.Destroy(_frost.gameObject);
        _root = null;
        _frost = null;
    }
}
