// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterOutdoor - Schneeflocken und Atemwoelkchen fuer die Winterkarten (Hollowmere im Winter, Heiligabend-Nachtfahrt).
// Beide Welten rechnen ihre Bewegung selbst; hier liegt nur, was der Engine gemeldet wird. Die Orte der Flocken stehen
// auf der .NET-Seite: je Flocke und Frame bleibt eine Zuweisung, und keine, solange sie ueber einem Dach unsichtbar ist.

using System.Collections.Generic;
using UnityEngine;

namespace UnknownsColdCase;

/// <summary>Achsenparalleles Rechteck in Weltmetern (Rect.Contains waere ein Engine-Aufruf je Flocke und Haus).</summary>
internal readonly struct WinterBox
{
    private readonly float _x0, _y0, _x1, _y1;
    internal WinterBox(float x0, float y0, float x1, float y1) { _x0 = x0; _y0 = y0; _x1 = x1; _y1 = y1; }
    internal bool Contains(float x, float y) => x >= _x0 && x < _x1 && y >= _y0 && y < _y1;

    internal static bool Any(WinterBox[] boxes, float x, float y)
    {
        for (int i = 0; i < boxes.Length; i++) if (boxes[i].Contains(x, y)) return true;
        return false;
    }
}

internal sealed class WinterFlakes
{
    internal struct Flake
    {
        public Transform T;
        public SpriteRenderer Sr;
        public float X, Y, Fall, Drift, Phase, Size;
        public bool Shown;
    }

    internal readonly Flake[] All;
    private readonly WinterBox[] _indoor;
    private const float Z = -5f;

    internal WinterFlakes(Transform root, Sprite dot, int count, WinterBox[] indoor, Vector3 cam, float maxSize, Color tint,
                          float alphaMin, float alphaMax, float fallMin, float fallMax, float driftMin, float driftMax)
    {
        _indoor = indoor;
        All = new Flake[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("flake") { layer = 11 };
            go.transform.SetParent(root, false);
            ref var f = ref All[i];
            f.T = go.transform;
            f.Sr = go.AddComponent<SpriteRenderer>();
            f.Sr.sprite = dot;
            f.Size = Random.Range(0.05f, maxSize) / 0.32f;
            f.T.localScale = Fast.V3(f.Size, f.Size, 1f);
            f.X = cam.x + Random.Range(-9f, 9f);
            f.Y = cam.y + Random.Range(-6f, 6f);
            f.T.position = Fast.V3(f.X, f.Y, Z);
            f.Sr.color = Fast.Fade(tint, Random.Range(alphaMin, alphaMax));
            f.Fall = Random.Range(fallMin, fallMax);
            f.Drift = Random.Range(driftMin, driftMax);
            f.Phase = Random.Range(0f, 6.28f);
            f.Shown = true;
        }
    }

    /// <summary>Neuen Ort zeigen; ueber einem Dach unsichtbar.</summary>
    internal void Show(ref Flake f)
    {
        bool show = !WinterBox.Any(_indoor, f.X, f.Y);
        if (show) f.T.position = Fast.V3(f.X, f.Y, Z);
        if (show != f.Shown) { f.Shown = show; f.Sr.enabled = show; }
    }
}

/// <summary>Jeder lebende Spieler im Freien atmet etwa alle 1,6 Sekunden eine kleine Wolke aus (in Blickrichtung).</summary>
internal sealed class WinterBreath
{
    private sealed class Puff { public Transform T; public SpriteRenderer Sr; public float Born, X, Y, Z, Vx, Vy; }

    private readonly List<Puff> _puffs = new();
    private readonly Stack<Puff> _free = new();
    private readonly Dictionary<byte, float> _next = new();
    private readonly Transform _root;
    private readonly Sprite _dot;
    private readonly WinterBox[] _indoor;

    internal WinterBreath(Transform root, Sprite dot, WinterBox[] indoor) { _root = root; _dot = dot; _indoor = indoor; }

    /// <summary>drift: zusaetzliche waagrechte Geschwindigkeit (Fahrtwind).</summary>
    internal void Tick(float t, float dt, float drift)
    {
        try
        {
            var players = ColdCaseFrame.Players;
            int n = ColdCaseFrame.PlayerCount;
            for (int i = 0; i < n; i++)
            {
                ref var p = ref players[i];
                if (p.Dead || p.InVent || WinterBox.Any(_indoor, p.Pos.x, p.Pos.y)) continue;
                if (!_next.TryGetValue(p.Id, out float due)) { _next[p.Id] = t + Random.Range(0.2f, 1.6f); continue; }
                if (t < due) continue;
                _next[p.Id] = t + Random.Range(1.4f, 1.9f);
                var cos = p.Pc.cosmetics;
                bool left = Fast.Alive(cos) && cos.FlipX;
                var at = p.Pc.transform.position;
                var f = Take();
                f.Born = t;
                f.X = at.x + (left ? -0.32f : 0.32f); f.Y = at.y + 0.28f; f.Z = at.z - 0.02f;
                f.Vx = (left ? -0.22f : 0.22f) + drift; f.Vy = 0.12f;
                _puffs.Add(f);
            }
        }
        catch { }
        for (int i = _puffs.Count - 1; i >= 0; i--)
        {
            var f = _puffs[i];
            float age = t - f.Born;
            if (!Fast.Alive(f.T)) { _puffs.RemoveAt(i); continue; }
            if (age > 1.1f)
            {
                f.Sr.enabled = false;
                _free.Push(f);
                _puffs.RemoveAt(i);
                continue;
            }
            f.X += f.Vx * dt; f.Y += f.Vy * dt;
            f.T.position = Fast.V3(f.X, f.Y, f.Z);
            float k = age / 1.1f, s = 0.35f + 0.9f * k;
            f.T.localScale = Fast.V3(s, s, s);
            f.Sr.color = Fast.Rgba(0.92f, 0.95f, 1f, 0.55f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.2f)));
        }
    }

    private Puff Take()
    {
        if (_free.Count > 0)
        {
            var old = _free.Pop();
            if (Fast.Alive(old.T)) { old.Sr.enabled = true; return old; }
        }
        var go = new GameObject("breath") { layer = 11 };
        go.transform.SetParent(_root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _dot;
        return new Puff { T = go.transform, Sr = sr };
    }
}
