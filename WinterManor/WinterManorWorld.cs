// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterManorWorld - die Welt-Mechanik von Hollowmere im Winter (rein lokal, nichts geht uebers Netz):
//   - Schneefall: Flocken in der Welt um die Kamera, die im Freien fallen und ueber dem Haus, dem Gewaechshaus und der Gruft
//     unsichtbar sind (drinnen schneit es nicht).
//   - Atemwoelkchen: jeder lebende Spieler im Freien atmet etwa alle 1,6 Sekunden eine kleine Wolke aus (in Blickrichtung).
//   - Kaelte-Sabotage ("Cold Snap" = O2 der Skeld): solange sie laeuft, zieht vom Bildschirmrand ein Frostrand herein.
//   - Aufgaben ohne Konsole: die Kartendaten sind die grosse Hollowmere-Fassung ohne AlignEngine-Konsolen;
//     "Align Engine Output" fliegt vor der Task-Vergabe aus den Listen (wie TrimTasks in Halloween). "Clear Asteroids"
//     ("Shoo the Crows") hat seit 11.12. eine eigene Konsole im Brunnenhof (WinterManorTasksD) und bleibt.
// Bilder sind zur Laufzeit gezeichnet (weiche Scheiben, Frostrand), Layer 11 fuer die Welt, Kamera-Kind fuer den Rand.

using System.Collections.Generic;
using UnityEngine;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal sealed class WinterManorWorld : IAtlasMapWorld
{
    // Drinnen in Weltmetern (villa_layout: Haus 0-34 x 0-24, Gewaechshaus 40-50 x 2-12, Gruft 44-50 x 28-36; wx = x - 17, wy = 14 - y)
    private static readonly Rect[] Indoor =
    {
        Rect.MinMaxRect(-17.2f, -10.2f, 17.2f, 14.2f),
        Rect.MinMaxRect(22.8f, 1.8f, 33.2f, 12.2f),
        Rect.MinMaxRect(26.8f, -22.2f, 33.2f, -13.8f),
    };

    internal static bool IsIndoor(Vector2 p)
    {
        foreach (var r in Indoor) if (r.Contains(p)) return true;
        return false;
    }

    private const int FlakeCount = 240;
    private Transform _root;
    private readonly List<(Transform T, SpriteRenderer Sr, float Speed, float Drift, float Phase)> _flakes = new();
    private readonly List<(Transform T, SpriteRenderer Sr, float Born, Vector3 Vel)> _puffs = new();
    private readonly Dictionary<byte, float> _nextBreath = new();
    private SpriteRenderer _frost;
    private float _frostAlpha;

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
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        _dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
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
                px[y * w + x] = new Color32(214, 232, 255, (byte)(235 * a));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        _frostSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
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
        for (int i = 0; i < FlakeCount; i++)
        {
            var f = new GameObject("flake") { layer = 11 };
            f.transform.SetParent(_root, false);
            var sr = f.AddComponent<SpriteRenderer>();
            sr.sprite = Dot();
            float s = Random.Range(0.05f, 0.13f);
            f.transform.localScale = new Vector3(s / 0.32f, s / 0.32f, 1f);
            f.transform.position = new Vector3(c.x + Random.Range(-9f, 9f), c.y + Random.Range(-6f, 6f), -5f);
            sr.color = new Color(1f, 1f, 1f, Random.Range(0.55f, 0.9f));
            _flakes.Add((f.transform, sr, Random.Range(0.55f, 1.25f), Random.Range(-0.35f, 0.15f), Random.Range(0f, 6.28f)));
        }
        ColdCasePlugin.Logger.LogInfo($"[ColdCase/Manor] winter world built: {FlakeCount} snowflakes");
        try { WinterSummon.Build(worldRoot); } catch (System.Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase/Manor] summoning circle failed: {e}"); }
    }

    public void Tick(float dt)
    {
        if (!_tasksTrimmed) { try { TrimTasks(); } catch { } }
        WinterSummon.Tick(dt);                                    // Beschwoerungskreis: laeuft auch im Meeting (Aufraeumen)
        if (_root == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 c = cam.transform.position;
        float halfH = cam.orthographicSize + 0.6f, halfW = halfH * cam.aspect + 0.6f;
        bool cutscene = ExileController.Instance != null || MeetingHud.Instance != null;
        if (_root.gameObject.activeSelf == cutscene) _root.gameObject.SetActive(!cutscene);
        if (cutscene) return;

        // Schneefall
        float t = Time.time;
        for (int i = 0; i < _flakes.Count; i++)
        {
            var (tr, sr, speed, drift, phase) = _flakes[i];
            if (tr == null) continue;
            var p = tr.position;
            p.y -= speed * dt;
            p.x += (drift + Mathf.Sin(t * 0.9f + phase) * 0.25f) * dt;
            if (p.y < c.y - halfH) { p.y = c.y + halfH; p.x = c.x + Random.Range(-halfW, halfW); }
            if (p.x < c.x - halfW) p.x += 2 * halfW;
            else if (p.x > c.x + halfW) p.x -= 2 * halfW;
            if (p.y > c.y + halfH) p.y -= 2 * halfH;
            tr.position = new Vector3(p.x, p.y, -5f);
            bool show = !IsIndoor(new Vector2(p.x, p.y));
            if (sr.enabled != show) sr.enabled = show;
        }

        // Atemwoelkchen
        try
        {
            foreach (var pc in PlayerControl.AllPlayerControls)
            {
                if (pc == null || pc.Data == null || pc.Data.IsDead || pc.inVent) continue;
                Vector2 pos = pc.GetTruePosition();
                if (IsIndoor(pos)) continue;
                if (!_nextBreath.TryGetValue(pc.PlayerId, out float due)) { _nextBreath[pc.PlayerId] = t + Random.Range(0.2f, 1.6f); continue; }
                if (t < due) continue;
                _nextBreath[pc.PlayerId] = t + Random.Range(1.4f, 1.9f);
                bool left = pc.cosmetics != null && pc.cosmetics.FlipX;
                var head = pc.transform.position + new Vector3(left ? -0.32f : 0.32f, 0.28f, 0f);
                var go = new GameObject("breath") { layer = 11 };
                go.transform.SetParent(_root, false);
                go.transform.position = new Vector3(head.x, head.y, pc.transform.position.z - 0.02f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Dot();
                sr.color = new Color(0.92f, 0.95f, 1f, 0f);
                go.transform.localScale = Vector3.one * 0.35f;
                _puffs.Add((go.transform, sr, t, new Vector3(left ? -0.22f : 0.22f, 0.12f, 0f)));
            }
        }
        catch { }
        for (int i = _puffs.Count - 1; i >= 0; i--)
        {
            var (tr, sr, born, vel) = _puffs[i];
            float age = t - born;
            if (tr == null || age > 1.1f)
            {
                if (tr != null) Object.Destroy(tr.gameObject);
                _puffs.RemoveAt(i);
                continue;
            }
            tr.position += vel * dt;
            float k = age / 1.1f;
            tr.localScale = Vector3.one * (0.35f + 0.9f * k);
            sr.color = new Color(0.92f, 0.95f, 1f, 0.55f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.2f)));
        }

        // Kaelte-Sabotage: Frostrand
        bool cold = false;
        try
        {
            if (ShipStatus.Instance != null && ShipStatus.Instance.Systems.TryGetValue(SystemTypes.LifeSupp, out var sys))
            {
                var o2 = sys.TryCast<LifeSuppSystemType>();
                cold = o2 != null && o2.IsActive;
            }
        }
        catch { }
        _frostAlpha = Mathf.MoveTowards(_frostAlpha, cold ? 0.85f + 0.1f * Mathf.Sin(t * 1.7f) : 0f, dt * 0.6f);
        if (_frost == null && _frostAlpha > 0f)
        {
            var go = new GameObject("ColdCase_Frost") { layer = 5 };
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -29f);
            _frost = go.AddComponent<SpriteRenderer>();
            _frost.sprite = FrostSprite();
        }
        if (_frost != null)
        {
            float sc = Mathf.Max(0.01f, _frost.transform.parent.lossyScale.y);
            float h = cam.orthographicSize * 2f / sc, w = h * cam.aspect;
            _frost.transform.localScale = new Vector3(w / 2.56f, h / 1.44f, 1f);
            _frost.color = new Color(1f, 1f, 1f, _frostAlpha);
        }
    }

    public float VisionFactor(Vector2 pos) => WinterSummon.VisionFactor(pos);

    public void OnDestroy()
    {
        try { WinterSummon.Destroy(); } catch { }
        foreach (var p in _puffs) if (p.T != null) Object.Destroy(p.T.gameObject);
        _puffs.Clear();
        _flakes.Clear();
        if (_root != null) Object.Destroy(_root.gameObject);
        if (_frost != null) Object.Destroy(_frost.gameObject);
        _root = null;
        _frost = null;
    }
}
