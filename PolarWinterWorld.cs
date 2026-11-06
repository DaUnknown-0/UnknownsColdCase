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
    private static readonly Rect[] Indoor =
    {
        Rect.MinMaxRect(-26.6f, 1.0f, 24.7f, 5.55f),
        Rect.MinMaxRect(-22.4f, -8.4f, 7.8f, -0.65f),
    };

    internal static bool IsIndoor(Vector2 p)
    {
        foreach (var r in Indoor) if (r.Contains(p)) return true;
        return false;
    }

    internal static void Register()
    {
        AtlasMapFile.Worlds[Key] = () => new PolarWinterWorld();
    }

    private readonly IAtlasMapWorld _train;
    private static PropertyInfo _speedProp;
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
            try { _speedProp = typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.AtlasTrainWorld")?.GetProperty("Speed", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static); }
            catch { }
        }
        try { if (_speedProp != null) return (float)_speedProp.GetValue(null); }
        catch { }
        return 6f;
    }

    private const int FlakeCount = 260;
    private Transform _root;
    private readonly List<(Transform T, SpriteRenderer Sr, float Fall, float Drift, float Phase)> _flakes = new();
    private readonly List<(Transform T, SpriteRenderer Sr, float Born, Vector3 Vel)> _puffs = new();
    private readonly Dictionary<byte, float> _nextBreath = new();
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
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        _dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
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
        for (int i = 0; i < FlakeCount; i++)
        {
            var f = new GameObject("flake") { layer = 11 };
            f.transform.SetParent(_root, false);
            var sr = f.AddComponent<SpriteRenderer>();
            sr.sprite = Dot();
            float s = Random.Range(0.05f, 0.12f);
            f.transform.localScale = new Vector3(s / 0.32f, s / 0.32f, 1f);
            f.transform.position = new Vector3(c.x + Random.Range(-9f, 9f), c.y + Random.Range(-6f, 6f), -5f);
            sr.color = new Color(0.9f, 0.94f, 1f, Random.Range(0.5f, 0.85f));
            _flakes.Add((f.transform, sr, Random.Range(0.35f, 0.9f), Random.Range(0.8f, 1.25f), Random.Range(0f, 6.28f)));
        }
        ColdCasePlugin.Logger.LogInfo($"[ColdCase/Polar] Christmas Eve world built: {FlakeCount} snowflakes, train world {(_train != null ? "on" : "missing")}");
    }

    public void Tick(float dt)
    {
        try { _train?.Tick(dt); }
        catch { }
        if (_root == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 c = cam.transform.position;
        float halfH = cam.orthographicSize + 0.6f, halfW = halfH * cam.aspect + 0.6f;
        bool cutscene = ExileController.Instance != null || MeetingHud.Instance != null;
        if (_root.gameObject.activeSelf == cutscene) _root.gameObject.SetActive(!cutscene);
        if (cutscene) return;

        // Schnee: faellt "nach unten" (Sueden) und treibt mit dem Fahrtwind nach Westen
        float t = Time.time;
        float wind = 0.35f + Speed() * 0.55f;
        for (int i = 0; i < _flakes.Count; i++)
        {
            var (tr, sr, fall, drift, phase) = _flakes[i];
            if (tr == null) continue;
            var p = tr.position;
            p.y -= (fall + Mathf.Sin(t * 1.1f + phase) * 0.15f) * dt;
            p.x -= wind * drift * dt;
            if (p.x < c.x - halfW) { p.x = c.x + halfW; p.y = c.y + Random.Range(-halfH, halfH); }
            else if (p.x > c.x + halfW) p.x -= 2 * halfW;
            if (p.y < c.y - halfH) p.y += 2 * halfH;
            else if (p.y > c.y + halfH) p.y -= 2 * halfH;
            tr.position = new Vector3(p.x, p.y, -5f);
            float stretch = 1f + Mathf.Clamp01(wind / 4f) * 1.4f;
            float s = tr.localScale.y;
            tr.localScale = new Vector3(s * stretch, s, 1f);
            bool show = !IsIndoor(new Vector2(p.x, p.y));
            if (sr.enabled != show) sr.enabled = show;
        }

        // Atemwoelkchen im Freien (Plattform, Laufbrett, Fuehrerstand-Umlauf)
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
                _puffs.Add((go.transform, sr, t, new Vector3((left ? -0.22f : 0.22f) - wind * 0.25f, 0.12f, 0f)));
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
        foreach (var p in _puffs) if (p.T != null) Object.Destroy(p.T.gameObject);
        _puffs.Clear();
        _flakes.Clear();
        if (_root != null) Object.Destroy(_root.gameObject);
        _root = null;
    }
}
