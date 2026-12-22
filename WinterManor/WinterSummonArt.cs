// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummonArt - Bilder, Bewegung, Effekte und Klaenge des Winter-Beschwoerungskreises (WinterSummon.cs).
//
// Bilder: Resources/wmanor/summon_*.png (tools/summon/bilder_bauen.py aus den Rohbildern des lokalen Modells). Fehlt eine
// Datei (aelteres Paket), zeichnet der Code einen schlichten Ersatz, nichts stuerzt ab. Die Groesse kommt aus dem Code
// (Hoehe in Weltmetern je Bild), nicht aus der Datei.
// Bewegung ohne Einzelbilder: Gehen als Wippen und Kippen, weicher Schatten, Schneestaub an den Fuessen, Aufblitzen und
// Ein- und Ausblenden; fuer die Aktion (Sack auf, Sprung, Tatze, Fratze) wechselt das Bild fuer knapp eine Sekunde.
// Klaenge: nur Atlas' vorhandener Klangvorrat (AtlasMaps.Sfx), leiser mit der Entfernung; keine eigenen Tondateien.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnknownsAtlas;
using Object = UnityEngine.Object;

namespace UnknownsColdCase;

internal static partial class WinterSummon
{
    private const string Res = "UnknownsColdCase.Resources.wmanor.";
    private const float FloorZ = 9f;                                     // Atlas: Bodenkacheln (AtlasMuseumBuilder.FloorZ)

    internal static float Depth(float standY) => (standY + 0.3636f) / 1000f - 0.0002f;

    // ------------------------------------------------------------------ Bilder

    private static readonly Dictionary<string, Sprite> Sprites = new();

    /// <summary>Bild aus Resources/wmanor, auf eine Hoehe in Weltmetern gebracht (hoechstens maxW breit); null ohne Datei.</summary>
    internal static Sprite Art(string file, float height, Vector2 pivot, float maxW = 99f)
    {
        string key = $"{file}|{height}|{maxW}|{pivot.x}|{pivot.y}";
        if (Sprites.TryGetValue(key, out var s) && s != null) return s;
        try
        {
            if (!ColdCaseAssets.Exists(Res + file)) return null;
            var data = ColdCaseAssets.Read(Res + file);
            if (data == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "cc_" + file };
            if (!ImageConversion.LoadImage(tex, data, false)) { Object.Destroy(tex); return null; }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            float ppu = Mathf.Max(tex.height / height, tex.width / maxW);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            Sprites[key] = s;
            return s;
        }
        catch (Exception e) { LogOnce("art " + file, e); return null; }
    }

    private static Sprite Painted(string key, Func<Sprite> paint)
    {
        if (Sprites.TryGetValue(key, out var s) && s != null) return s;
        s = paint();
        Sprites[key] = s;
        return s;
    }

    private static readonly Color Ink = new(0.09f, 0.11f, 0.16f);

    private static Sprite CircleSprite() => Art("summon_circle.png", 2.5f, new Vector2(0.5f, 0.5f), 3.9f) ?? Painted("circle", () =>
    {
        var c = new WinterCanvas(4f, 2.8f, 80f, 2f, 1.4f);
        c.Fill((x, y) => Mathf.Abs(WinterCanvas.Ellipse(x, y, 0f, 0f, RingRx + 0.12f, RingRy + 0.12f)) - 0.07f, new Color(0.62f, 0.85f, 1f, 0.85f), 0.03f);
        c.Fill((x, y) => Mathf.Abs(WinterCanvas.Ellipse(x, y, 0f, 0f, RingRx - 0.28f, RingRy - 0.22f)) - 0.025f, new Color(0.78f, 0.92f, 1f, 0.7f), 0.02f);
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI / 5f + Mathf.PI / 10f;
            float cx = Mathf.Cos(a) * (RingRx - 0.08f), cy = Mathf.Sin(a) * (RingRy - 0.06f);
            c.Fill((x, y) => WinterCanvas.Box(x, y, cx, cy, 0.05f, 0.05f, 0.01f), new Color(0.85f, 0.95f, 1f, 0.9f), 0.02f);
        }
        return c.ToSprite("cc_summon_circle");
    });

    private static Sprite FrostSprite() => Art("summon_frost.png", 1.5f, new Vector2(0.5f, 0.5f), 3.4f) ?? Painted("frost", () =>
    {
        var c = new WinterCanvas(4.2f, 2.8f, 60f, 2.1f, 1.4f);
        var rnd = new System.Random(3);
        for (int i = 0; i < 26; i++)
        {
            float cx = ((float)rnd.NextDouble() * 2f - 1f) * 1.6f, cy = ((float)rnd.NextDouble() * 2f - 1f) * 1.0f, r = 0.25f + (float)rnd.NextDouble() * 0.35f;
            c.Fill((x, y) => WinterCanvas.Circle(x, y, cx, cy, r), new Color(0.9f, 0.96f, 1f, 0.35f), 0.15f);
        }
        return c.ToSprite("cc_summon_frost");
    });

    private static Sprite CandleSprite(bool lit) => Art(lit ? "summon_candle_on.png" : "summon_candle_off.png", lit ? 0.72f : 0.5f, new Vector2(0.5f, 0.04f))
        ?? Painted(lit ? "candle_on" : "candle_off", () =>
        {
            var c = new WinterCanvas(0.4f, lit ? 0.72f : 0.5f, 120f, 0.2f, 0.02f);
            c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.05f, 0.14f, 0.04f, 0.02f), new Color(0.2f, 0.2f, 0.24f), Ink, 0.015f);
            c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.25f, 0.08f, 0.17f, 0.02f), new Color(0.96f, 0.94f, 0.88f), Ink, 0.015f);
            if (lit) c.Shape((x, y) => WinterCanvas.Ellipse(x, y, 0f, 0.53f, 0.05f, 0.1f), new Color(1f, 0.78f, 0.3f), new Color(0.75f, 0.35f, 0.05f), 0.012f);
            return c.ToSprite(lit ? "cc_summon_candle_on" : "cc_summon_candle_off");
        });

    private static Sprite BookSprite() => Art("summon_book.png", 1.15f, new Vector2(0.5f, 0.04f)) ?? Painted("book", () =>
    {
        var c = new WinterCanvas(0.9f, 1.15f, 100f, 0.45f, 0.02f);
        c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.45f, 0.06f, 0.42f, 0.02f), new Color(0.38f, 0.24f, 0.14f), Ink, 0.02f);
        c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.05f, 0.22f, 0.04f, 0.02f), new Color(0.38f, 0.24f, 0.14f), Ink, 0.02f);
        c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.9f, 0.4f, 0.13f, 0.03f), new Color(0.55f, 0.75f, 0.92f), Ink, 0.02f);
        c.Shape((x, y) => WinterCanvas.Box(x, y, -0.18f, 0.93f, 0.17f, 0.08f, 0.02f), new Color(0.95f, 0.92f, 0.84f), Ink, 0.012f);
        c.Shape((x, y) => WinterCanvas.Box(x, y, 0.18f, 0.93f, 0.17f, 0.08f, 0.02f), new Color(0.95f, 0.92f, 0.84f), Ink, 0.012f);
        return c.ToSprite("cc_summon_book");
    });

    private static Sprite IceSprite() => Art("summon_ice.png", 1.3f, new Vector2(0.5f, 0.05f), 1.2f) ?? Painted("ice", () =>
    {
        var c = new WinterCanvas(1.1f, 1.3f, 90f, 0.55f, 0.04f);
        c.Shape((x, y) => WinterCanvas.Box(x, y, 0f, 0.62f, 0.46f, 0.56f, 0.12f), new Color(0.7f, 0.88f, 1f, 0.55f), new Color(0.3f, 0.5f, 0.75f, 0.95f), 0.025f);
        c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.25f, 0.95f, -0.05f, 1.05f, 0.03f), new Color(1f, 1f, 1f, 0.8f), 0.01f);
        return c.ToSprite("cc_summon_ice");
    });

    private static readonly string[] Key = { "krampus", "perchta", "wendigo", "julkatze" };

    /// <summary>Hoehe und groesste Breite (Weltmeter) je Wesen, Stand- und Aktionsbild.</summary>
    private static (float H, float W) Size(WinterBeing b, bool act) => b switch
    {
        WinterBeing.Krampus => act ? (2.05f, 2.4f) : (2.2f, 2.0f),
        WinterBeing.Perchta => act ? (2.05f, 2.0f) : (2.15f, 1.9f),
        WinterBeing.Wendigo => act ? (1.9f, 2.7f) : (2.6f, 2.0f),
        _ => act ? (1.55f, 2.6f) : (1.9f, 2.4f),
    };

    private static readonly Sprite[] _beingArt = new Sprite[8];

    /// <summary>Bild des Wesens; je Karte einmal nachgeschlagen (der Schluessel des Vorrats ist ein zusammengebauter Text).</summary>
    private static Sprite BeingSprite(WinterBeing b, bool act)
    {
        int i = (int)b * 2 + (act ? 1 : 0);
        if (!Fast.Alive(_beingArt[i])) _beingArt[i] = FindBeingSprite(b, act);
        return _beingArt[i];
    }

    private static Sprite FindBeingSprite(WinterBeing b, bool act)
    {
        string file = b == WinterBeing.Perchta ? (act ? "summon_perchta_ugly.png" : "summon_perchta_fair.png") : $"summon_{Key[(int)b]}{(act ? "_act" : "")}.png";
        var (h, w) = Size(b, act);
        var s = Art(file, h, new Vector2(0.5f, 0.03f), w);
        if (s == null && act) s = BeingSprite(b, false);
        return s ?? Painted("being_" + (int)b, () => PaintBeing(b));
    }

    internal static Sprite Portrait(WinterBeing b)
    {
        string file = $"summon_portrait_{Key[(int)b]}.png";
        return Art(file, 1f, new Vector2(0.5f, 0.5f)) ?? BeingSprite(b, false);
    }

    /// <summary>Ersatzfigur ohne Bilddatei: dunkle Silhouette mit leuchtenden Augen in der Farbe des Wesens.</summary>
    private static Sprite PaintBeing(WinterBeing b)
    {
        var (h, _) = Size(b, false);
        var c = new WinterCanvas(1.6f, h, 70f, 0.8f, 0.02f);
        Color body = b switch
        {
            WinterBeing.Krampus => new Color(0.36f, 0.22f, 0.14f),
            WinterBeing.Perchta => new Color(0.86f, 0.9f, 0.96f),
            WinterBeing.Wendigo => new Color(0.75f, 0.76f, 0.78f),
            _ => new Color(0.08f, 0.08f, 0.1f),
        };
        c.Shape((x, y) => WinterCanvas.Ellipse(x, y, 0f, h * 0.42f, 0.5f, h * 0.4f), body, Ink, 0.03f);
        c.Shape((x, y) => WinterCanvas.Circle(x, y, 0f, h * 0.84f, 0.3f), body, Ink, 0.03f);
        Color eye = b == WinterBeing.Wendigo ? new Color(0.5f, 0.85f, 1f) : b == WinterBeing.YuleCat ? new Color(0.75f, 1f, 0.35f) : new Color(1f, 0.85f, 0.2f);
        c.Fill((x, y) => WinterCanvas.Circle(x, y, -0.11f, h * 0.86f, 0.05f), eye, 0.01f);
        c.Fill((x, y) => WinterCanvas.Circle(x, y, 0.11f, h * 0.86f, 0.05f), eye, 0.01f);
        return c.ToSprite("cc_summon_being_" + (int)b);
    }

    private static Sprite Dot() => Painted("dot", () =>
    {
        var c = new WinterCanvas(0.32f, 0.32f, 100f, 0.16f, 0.16f);
        c.Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.02f), Fast.White, 0.14f);
        return c.ToSprite("cc_summon_dot");
    });

    private static Sprite Shadow() => Painted("shadow", () =>
    {
        var c = new WinterCanvas(1.6f, 0.6f, 80f, 0.8f, 0.3f);
        c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0f, 0f, 0.55f, 0.16f), Color.white, 0.12f);
        return c.ToSprite("cc_summon_shadow");
    });

    private static Sprite Glow() => Painted("glow", () =>
    {
        var c = new WinterCanvas(1.2f, 1.2f, 64f, 0.6f, 0.6f);
        c.Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.05f), Color.white, 0.5f);
        return c.ToSprite("cc_summon_glow");
    });

    private static Sprite Eyes() => Painted("eyes", () =>
    {
        var c = new WinterCanvas(0.8f, 0.4f, 100f, 0.4f, 0.2f);
        foreach (float ex in new[] { -0.16f, 0.16f })
        {
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, ex, 0f, 0.07f, 0.05f), Fast.Rgba(0.7f, 1f, 0.35f, 0.55f), 0.09f);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, ex, 0f, 0.055f, 0.04f), Fast.Rgba(0.85f, 1f, 0.45f, 1f), 0.012f);
            c.Fill((x, y) => WinterCanvas.Ellipse(x, y, ex, 0f, 0.012f, 0.035f), Fast.Rgba(0.05f, 0.08f, 0.02f, 1f), 0.008f);
        }
        return c.ToSprite("cc_summon_eyes");
    });

    private static Sprite Streak() => Painted("streak", () =>
    {
        var c = new WinterCanvas(0.5f, 0.12f, 100f, 0.25f, 0.06f);
        c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.2f, 0f, 0.2f, 0f, 0.012f), Fast.White, 0.03f);
        return c.ToSprite("cc_summon_streak");
    });

    private static Sprite Shard() => Painted("shard", () =>
    {
        var c = new WinterCanvas(0.24f, 0.24f, 100f, 0.12f, 0.12f);
        c.Shape((x, y) => WinterCanvas.Tri(x, y, -0.08f, -0.07f, 0.09f, -0.03f, -0.01f, 0.09f), Fast.Rgba(0.78f, 0.92f, 1f), Fast.Rgba(0.3f, 0.5f, 0.75f), 0.012f);
        return c.ToSprite("cc_summon_shard");
    });

    private static Sprite Slash() => Painted("slash", () =>
    {
        var c = new WinterCanvas(1.2f, 1.2f, 90f, 0.6f, 0.6f);
        for (int i = -1; i <= 1; i++)
        {
            float o = i * 0.18f;
            c.Fill((x, y) => WinterCanvas.Capsule(x, y, -0.42f + o, 0.42f + o, 0.42f + o, -0.42f + o, 0.035f), Fast.Rgba(0.92f, 0.97f, 1f), 0.02f);
        }
        return c.ToSprite("cc_summon_slash");
    });

    private static Sprite Haze() => Painted("haze", () =>
    {
        var c = new WinterCanvas(3.2f, 1.8f, 40f, 1.6f, 0.9f);
        c.Fill((x, y) =>
        {
            float u = x / 1.6f, v = y / 0.9f;
            return 0.55f - Mathf.Sqrt(u * u + v * v) * 0.62f;           // Mitte duenn, Rand dicht
        }, new Color(0.93f, 0.96f, 1f, 1f), 0.6f);
        return c.ToSprite("cc_summon_haze");
    });

    private static Sprite SackSprite()
    {
        if (Sprites.TryGetValue("sack", out var s) && s != null) return s;
        try
        {
            var tex = CookieFx.LoadCookieTexture("krampus_sack.png");      // der Sack des Krampus-Ereignisses (Cookies)
            if (tex != null)
            {
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.09f), tex.width / 1.25f);
                s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                Sprites["sack"] = s;
                return s;
            }
        }
        catch { }
        return Painted("sack_paint", () =>
        {
            var c = new WinterCanvas(1.25f, 1.3f, 80f, 0.62f, 0.1f);
            c.Shape((x, y) => WinterCanvas.Ellipse(x, y, 0f, 0.5f, 0.5f, 0.55f), new Color(0.55f, 0.4f, 0.24f), Ink, 0.03f);
            return c.ToSprite("cc_summon_sack");
        });
    }

    // ------------------------------------------------------------------ Welt-Objekte des Kreises

    private static SpriteRenderer _circleSr, _frostSr, _bookSr, _bookGlow, _circleGlow;
    private static readonly SpriteRenderer[] CandleSr = new SpriteRenderer[5], CandleGlow = new SpriteRenderer[5];
    private static readonly float[] CandleLitAt = new float[5];
    private static float _awakeAt = -1f, _spentAt = -1f;

    private static SpriteRenderer Make(string name, Sprite s, Vector3 at, Transform parent = null)
    {
        var go = new GameObject(name) { layer = _layer };
        go.transform.SetParent(parent != null ? parent : _root, false);
        go.transform.localPosition = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        return sr;
    }

    /// <summary>Streckt ein Bodenbild auf Breite und Hoehe in Weltmetern (ungleichmaessig, das Sprite bleibt wie es ist).</summary>
    private static void FitTo(SpriteRenderer sr, float w, float h)
    {
        if (sr == null || sr.sprite == null) return;
        var size = sr.sprite.bounds.size;
        if (size.x < 0.01f || size.y < 0.01f) return;
        sr.transform.localScale = new Vector3(w / size.x, h / size.y, 1f);
    }

    private static void BuildView()
    {
        _circleSr = Make("SummonCircle", CircleSprite(), new Vector3(Center.x, Center.y, FloorZ - 1.4f));
        FitTo(_circleSr, CircleW, CircleH);                        // auf den Teppich gestreckt (das Bild selbst ist flacher)
        _frostSr = Make("SummonFrost", FrostSprite(), new Vector3(Center.x, Center.y, FloorZ - 1.45f));
        FitTo(_frostSr, CircleW * 0.88f, CircleH * 0.74f);
        _frostSr.color = new Color(1f, 1f, 1f, 0f);
        _circleGlow = Make("SummonCircleGlow", Glow(), new Vector3(Center.x, Center.y, FloorZ - 1.5f));
        _circleGlow.transform.localScale = new Vector3(4.6f, 3.2f, 1f);
        _circleGlow.color = new Color(0.6f, 0.85f, 1f, 0f);
        for (int k = 0; k < 5; k++)
        {
            var p = CandlePos[k];
            CandleSr[k] = Make($"SummonCandle_{k}", CandleSprite(false), new Vector3(p.x, p.y, Depth(p.y)));
            CandleGlow[k] = Make("Glow", Glow(), new Vector3(0f, 0.6f, -0.0005f), CandleSr[k].transform);
            CandleGlow[k].transform.localScale = new Vector3(0.9f, 0.9f, 1f);
            CandleGlow[k].color = new Color(1f, 0.75f, 0.35f, 0f);
            CandleLitAt[k] = -1f;
        }
        _bookSr = Make("SummonBook", BookSprite(), new Vector3(BookSpot.x, BookSpot.y + 0.15f, Depth(BookSpot.y + 0.15f)));
        _bookGlow = Make("Glow", Glow(), new Vector3(0f, 1.0f, -0.0005f), _bookSr.transform);
        _bookGlow.transform.localScale = new Vector3(1.2f, 0.9f, 1f);
        _awakeAt = _spentAt = -1f;
        _candleOn = _candleOff = null;                             // ein Ersatzbild darf einem spaeter geladenen Paket weichen
        for (int k = 0; k < 5; k++) CandleShown[k] = 0;
        _frostA = 0f; _ringA = -1f; _circleShown = 0; _circleSeenAt = -1f;
        for (int i = 0; i < _beingArt.Length; i++) _beingArt[i] = null;
    }

    private static void DestroyView()
    {
        BlizzardDestroy();
        foreach (var kv in IceSr) if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
        IceSr.Clear();
        foreach (var f in FxList) if (f.Sr != null) Object.Destroy(f.Sr.gameObject);
        FxList.Clear();
        if (_toastRoot != null) Object.Destroy(_toastRoot);
        _toastRoot = null; _toastText = null;
        _circleSr = _frostSr = _bookSr = _bookGlow = _circleGlow = null;
        for (int k = 0; k < 5; k++) { CandleSr[k] = null; CandleGlow[k] = null; }
    }

    // Stand der Anzeige: nur Aenderungen gehen an die Engine. Ausserhalb des Bilds (Sicherheitskameras zeigen den Kreis
    // trotzdem) laeuft das Flackern gedrosselt weiter.
    private static Sprite _candleOn, _candleOff;
    private static readonly int[] CandleShown = new int[5];              // 0 unbekannt, sonst 1 + brennt + 2 * kalt
    private static float _frostA, _ringA = -1f, _circleSeenAt;
    private static int _circleShown;

    private static void CircleView(float now)
    {
        if (!Fast.Alive(_circleSr)) return;
        bool locked = now < _lockedUntil;
        float frost = _cold ? 0.7f : locked ? 0.45f + 0.15f * Mathf.Sin(now * 6f) : 0f;
        if (_spentAt >= 0f && _cold) frost *= Mathf.Clamp01((now - _spentAt) / 1.2f);
        float frostA = Mathf.MoveTowards(_frostA, frost, ColdCaseFrame.Dt * 1.5f);
        if (frostA != _frostA) { _frostA = frostA; _frostSr.color = Fast.Rgba(1f, 1f, 1f, frostA); }
        if (!ColdCaseFrame.InView(Center.x, Center.y, 3.5f) && !ColdCaseFrame.InView(BookSpot.x, BookSpot.y, 2f))
        {
            if (now - _circleSeenAt < 0.2f && now >= _circleSeenAt) return;
        }
        _circleSeenAt = now;
        if (!Fast.Alive(_candleOn)) _candleOn = CandleSprite(true);
        if (!Fast.Alive(_candleOff)) _candleOff = CandleSprite(false);
        for (int k = 0; k < 5; k++)
        {
            var sr = CandleSr[k];
            if (!Fast.Alive(sr)) continue;
            bool lit = (_litMask & (1 << k)) != 0;
            int state = 1 + (lit ? 1 : 0) + (_cold ? 2 : 0);
            if (!lit && CandleShown[k] == state) continue;                // aus und unveraendert: steht still
            if (CandleShown[k] != state)
            {
                CandleShown[k] = state;
                sr.sprite = lit ? _candleOn : _candleOff;
                sr.color = _cold ? Fast.Rgba(0.78f, 0.88f, 1f) : Fast.White;
            }
            float pop = lit && CandleLitAt[k] >= 0f ? Mathf.Clamp01((now - CandleLitAt[k]) / 0.25f) : 1f;
            float flick = lit ? 1f + 0.04f * Mathf.Sin(now * 13f + k * 2.1f) : 1f;
            sr.transform.localScale = Fast.V3(1f, (0.85f + 0.15f * pop) * flick, 1f);
            if (Fast.Alive(CandleGlow[k]))
                CandleGlow[k].color = Fast.Rgba(1f, 0.75f, 0.35f, lit ? 0.55f + 0.2f * Mathf.Sin(now * 9f + k * 1.7f) : 0f);
        }
        float ring = _litMask == 31 ? 0.55f + 0.25f * Mathf.Sin(now * 5f) : 0.12f * BitCount(_litMask);
        if (_awakeAt >= 0f) ring = Mathf.Max(ring, 1f - (now - _awakeAt) / 0.8f);
        if (_spentAt >= 0f) ring = Mathf.Max(ring, 1f - (now - _spentAt) / 1.2f);
        ring = Mathf.Clamp01(ring) * 0.7f;
        if (ring != _ringA) { _ringA = ring; _circleGlow.color = Fast.Rgba(0.6f, 0.85f, 1f, ring); }
        int shown = _cold ? 2 : 1;
        if (shown != _circleShown) { _circleShown = shown; _circleSr.color = _cold ? Fast.Rgba(0.85f, 0.92f, 1f, 0.75f) : Fast.White; }
        if (Fast.Alive(_bookGlow)) _bookGlow.color = Fast.Rgba(0.55f, 0.8f, 1f, _cold ? 0.1f : 0.3f + 0.15f * Mathf.Sin(now * 2.2f));
    }

    private static int BitCount(int m) { int n = 0; for (int k = 0; k < 5; k++) if ((m & (1 << k)) != 0) n++; return n; }

    private static void CandleLit(int k)
    {
        CandleLitAt[k] = Time.time;
        var p = CandlePos[k] + Fast.V2(0f, 0.6f);
        for (int i = 0; i < 6; i++)
            Spawn(Dot(), p, Fast.V2(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.3f, 1.2f)), Fast.Rgba(1f, 0.8f, 0.4f), 0.5f, 0.15f, true);
        Sfx("pop", CandlePos[k], 0.6f, 10f);
    }

    private static void CircleAwake()
    {
        _awakeAt = Time.time;
        for (int i = 0; i < 18; i++)
        {
            float a = i * Mathf.PI * 2f / 18f;
            Spawn(Dot(), Center + Fast.V2(Mathf.Cos(a) * RingRx, Mathf.Sin(a) * RingRy), Fast.V2(0f, 0.8f), Fast.Rgba(0.7f, 0.9f, 1f), 0.9f, 0.2f);
        }
        Sfx("chime", Center, 0.8f, 14f);
    }

    private static void CircleSpent()
    {
        _spentAt = Time.time;
        for (int k = 0; k < 5; k++)
            for (int i = 0; i < 4; i++)
                Spawn(Dot(), CandlePos[k] + Fast.V2(0f, 0.55f), Fast.V2(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(0.4f, 0.8f)), Fast.Rgba(0.55f, 0.55f, 0.6f, 0.7f), 1.4f, 0.3f, false, i * 0.12f);
        Sfx("boom", Center, 0.55f, 16f);
        Sfx("whoosh", Center, 0.7f, 16f);
    }

    // ------------------------------------------------------------------ Eis

    private static readonly Dictionary<byte, SpriteRenderer> IceSr = new();
    private static readonly Dictionary<byte, float> IceAt = new();

    private static void FreezeFx(byte pid, bool hadLit)
    {
        IceAt[pid] = Time.time;
        var p = Player(pid);
        Vector2 at = p != null ? p.GetTruePosition() : Center;
        for (int i = 0; i < 10; i++)
            Spawn(Shard(), at + Fast.V2(0f, 0.5f), Fast.V2(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(0.4f, 1.8f)), Fast.White, 0.6f, 0.22f, true);
        if (hadLit)
            for (int k = 0; k < 5; k++)
                Spawn(Dot(), CandlePos[k] + Fast.V2(0f, 0.55f), Fast.V2(0f, 0.6f), Fast.Rgba(0.6f, 0.6f, 0.65f, 0.7f), 1.0f, 0.25f);
        Sfx("clack", at, 1f, 12f);
        Sfx("whoosh", Center, 0.5f, 12f);
    }

    private static void ThawFx(byte pid)
    {
        var p = Player(pid);
        if (p == null) return;
        Vector2 at = p.GetTruePosition();
        for (int i = 0; i < 8; i++)
            Spawn(Shard(), at + new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f), UnityEngine.Random.Range(0.2f, 1f)), new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(0f, 1.2f)), Color.white, 0.5f, 0.22f, true);
        Sfx("splash", at, 0.45f, 10f);
    }

    private static void IceView(float now)
    {
        if (IceSr.Count == 0 && FrozenUntil.Count == 0) return;
        List<byte> gone = null;
        foreach (var kv in IceSr) if (!IsFrozen(kv.Key) || _meeting) (gone ??= new List<byte>()).Add(kv.Key);
        if (gone != null) foreach (var pid in gone) { if (IceSr[pid] != null) Object.Destroy(IceSr[pid].gameObject); IceSr.Remove(pid); }
        foreach (var kv in FrozenUntil)
        {
            if (now >= kv.Value || _meeting) continue;
            var p = Player(kv.Key);
            if (p == null || !Alive(p)) continue;
            if (!IceSr.TryGetValue(kv.Key, out var sr) || sr == null) IceSr[kv.Key] = sr = Make("SummonIce", IceSprite(), Vector3.zero);
            Vector2 feet = p.GetTruePosition();
            float age = IceAt.TryGetValue(kv.Key, out float at) ? now - at : 1f;
            float grow = Mathf.Clamp01(age / 0.2f);
            float shake = kv.Value - now < 0.8f ? 0.03f * Mathf.Sin(now * 60f) : 0f;      // kurz vor dem Auftauen zittert es
            var tr = sr.transform;
            tr.localPosition = Fast.V3(feet.x + shake, feet.y - 0.12f, Depth(feet.y) - 0.0006f);
            tr.localScale = Fast.V3(0.6f + 0.4f * grow, grow, 1f);
            sr.color = Fast.Rgba(1f, 1f, 1f, 0.92f);
        }
    }

    // ------------------------------------------------------------------ Wesen: Anzeige

    private static GameObject _beingGo;
    private static SpriteRenderer _bodySr, _shadowSr, _eyesSr, _sackSr;
    private static float _nextStepSound, _nextBell, _nextCall, _nextDust, _sackAt = -1f;
    private static Vector2 _sackPos;

    private static void BeingViewStart()
    {
        BeingViewEnd();
        _beingGo = new GameObject("SummonBeing") { layer = _layer };
        _beingGo.transform.SetParent(_root, false);
        _shadowSr = Make("Shadow", Shadow(), new Vector3(0f, 0.02f, 0.0004f), _beingGo.transform);
        _shadowSr.color = new Color(0f, 0f, 0f, 0f);
        _bodySr = Make("Body", BeingSprite(_being, false), Vector3.zero, _beingGo.transform);
        _bodySr.color = new Color(1f, 1f, 1f, 0f);
        if (_being == WinterBeing.YuleCat)
        {
            _eyesSr = Make("Eyes", Eyes(), Vector3.zero);                // eigene Tiefe vor dem Sichtschatten
            _eyesSr.color = new Color(1f, 1f, 1f, 0f);
        }
        _nextStepSound = _nextBell = _nextCall = _nextDust = 0f;
        // Aufblitzen am Kreis
        Color c = BeingColor(_being);
        for (int i = 0; i < 16; i++)
            Spawn(Dot(), Center + new Vector2(UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(-0.4f, 0.3f)), new Vector2(0f, UnityEngine.Random.Range(0.6f, 1.6f)), c, 1.1f, 0.25f, false, i * 0.03f);
    }

    private static void BeingViewEnd()
    {
        if (_beingGo != null) Object.Destroy(_beingGo);
        if (_eyesSr != null) Object.Destroy(_eyesSr.gameObject);
        if (_sackSr != null) Object.Destroy(_sackSr.gameObject);
        _beingGo = null; _bodySr = _shadowSr = _eyesSr = _sackSr = null;
        _sackAt = -1f;
    }

    private static Color BeingColor(WinterBeing b) => b switch
    {
        WinterBeing.Krampus => Fast.Rgba(1f, 0.55f, 0.3f),
        WinterBeing.Perchta => _variant == 0 ? Fast.Rgba(1f, 0.95f, 0.7f) : Fast.Rgba(0.6f, 0.75f, 0.85f),
        WinterBeing.Wendigo => Fast.Rgba(0.75f, 0.9f, 1f),
        _ => Fast.Rgba(0.75f, 1f, 0.4f),
    };

    private static void BeingViewTick(float dt, float now)
    {
        if (_beingGo == null || _bodySr == null) return;
        bool host = Host();
        Vector2 goal = host ? _pos : _netPos;
        Vector2 before = _shownPos;
        if (host) _shownPos = goal;
        else
        {
            float gap = Fast.Dist(_shownPos, goal);
            _shownPos = Toward(_shownPos, goal, Mathf.Max(WalkSpeed() * 1.3f, gap * 4f) * dt);
        }
        Vector2 step = Fast.V2(_shownPos.x - before.x, _shownPos.y - before.y);
        _moving = step.x * step.x + step.y * step.y > 1e-7f;
        if (Mathf.Abs(step.x) > 0.0005f) _faceLeft = step.x < 0f;

        float t = now - _beingStart;
        float rise = Mathf.Clamp01(t / RiseSecs);
        float fade = _leaveAt >= 0f ? 1f - Mathf.Clamp01((now - _leaveAt) / FadeSecs) : 1f;
        float alpha = rise * fade;
        bool act = now < _actUntil;
        // Wendigo: im Sturm unsichtbar, sichtbar nur auf der Jagd und beim Zugriff
        if (_being == WinterBeing.Wendigo)
        {
            float hunt = _marked != 255 ? Mathf.Clamp01((now - _markedAt) / 0.6f) * (0.55f + 0.35f * Mathf.Clamp01((now - _markedAt) / Grace)) : 0f;
            alpha *= Mathf.Max(hunt, act ? 1f : 0f);
        }
        // Perchta mit haesslichem Gesicht: erst schoen, nach einer Sekunde kippt das Gesicht (Blitz)
        Sprite pic;
        if (_being == WinterBeing.Perchta) pic = BeingSprite(_being, _variant == 1 && t > RiseSecs);
        else pic = BeingSprite(_being, act);
        if (_bodySr.sprite != pic)
        {
            if (_being == WinterBeing.Perchta && _variant == 1) PerchtaFlip();
            _bodySr.sprite = pic;
        }

        // Gehen: Wippen und Kippen; Perchta schwebt; der Wendigo zuckt
        float bob = 0f, tilt = 0f, squash = 1f;
        switch (_being)
        {
            case WinterBeing.Krampus:
            case WinterBeing.YuleCat:
                if (_moving && !act)
                {
                    float ph = now * (_being == WinterBeing.Krampus ? 7f : 5.5f);
                    bob = Mathf.Abs(Mathf.Sin(ph)) * 0.07f;
                    tilt = Mathf.Sin(ph) * (_being == WinterBeing.Krampus ? 4f : 2.5f);
                }
                if (act) squash = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01((_actUntil - now) / ActSecs) * Mathf.PI);
                break;
            case WinterBeing.Perchta:
                bob = 0.12f + 0.08f * Mathf.Sin(now * 2.1f);
                tilt = Mathf.Sin(now * 1.3f) * 2f;
                break;
            case WinterBeing.Wendigo:
                tilt = Mathf.Sin(now * 17f) * (act ? 0f : 1.5f);
                if (act) squash = 1.1f;
                break;
        }
        float riseScale = _being == WinterBeing.Perchta ? 1f : 0.6f + 0.4f * rise;
        _beingGo.transform.localPosition = Fast.V3(_shownPos.x, _shownPos.y, Depth(_shownPos.y));
        var bodyTr = _bodySr.transform;
        bodyTr.localPosition = Fast.V3(0f, bob, 0f);
        bodyTr.localRotation = Fast.RotZ(_faceLeft ? tilt : -tilt);
        bodyTr.localScale = Fast.V3(riseScale * (2f - squash), riseScale * squash, 1f);
        _bodySr.flipX = !_faceLeft;                                      // die Bilder blicken nach links
        _bodySr.color = Fast.Rgba(1f, 1f, 1f, alpha);
        _shadowSr.color = Fast.Rgba(0f, 0f, 0f, 0.3f * alpha);
        _shadowSr.transform.localScale = Fast.V3(_being == WinterBeing.YuleCat ? 1.6f : 1.1f, 1f, 1f);

        if (_eyesSr != null)
        {
            // Augen der Yule Cat ueber dem Sichtschatten: in der Dunkelheit zu sehen, bevor man die Katze sieht
            var (h, _) = Size(_being, act);
            float blink = Mathf.Repeat(now, 4.1f) < 0.12f ? 0.1f : 1f;
            // mit Bild sitzt der Kopf vorn (etwa 0,3 der Breite zur Blickrichtung), der Platzhalter ist symmetrisch
            float w = _bodySr.sprite != null ? _bodySr.sprite.bounds.size.x * _bodySr.transform.localScale.x : 0f;
            if (_catArt < 0) _catArt = ColdCaseAssets.Exists(Res + "summon_julkatze.png") ? 1 : 0;
            float ex = _catArt == 1 ? (act ? 0.25f : 0.3f) * w : 0.05f;
            float ey = act ? EyeHeightAct : EyeHeight;
            _eyesSr.transform.localPosition = Fast.V3(_shownPos.x + (_faceLeft ? -ex : ex), _shownPos.y + bob + h * ey, TopZ() - 0.02f);
            _eyesSr.color = Fast.Rgba(1f, 1f, 1f, alpha * blink * (0.75f + 0.25f * Mathf.Sin(now * 3f)));
        }

        // Schneestaub an den Fuessen
        if (_moving && alpha > 0.3f && now >= _nextDust && _being != WinterBeing.Perchta)
        {
            _nextDust = now + 0.12f;
            Spawn(Dot(), _shownPos + Fast.V2(UnityEngine.Random.Range(-0.3f, 0.3f), 0.05f), Fast.V2(UnityEngine.Random.Range(-0.3f, 0.3f), 0.25f), Fast.Rgba(0.92f, 0.95f, 1f, 0.6f), 0.6f, 0.16f);
        }
        // Perchta zieht einen Schleier aus Schneeflocken
        if (_being == WinterBeing.Perchta && alpha > 0.3f && now >= _nextDust)
        {
            _nextDust = now + 0.18f;
            Spawn(Dot(), _shownPos + Fast.V2(UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(0.2f, 1.8f)), Fast.V2(0f, -0.25f), BeingColor(_being), 1.0f, 0.12f);
        }
        SackTick(now);
        BeingSounds(now, alpha);
    }

    private const float EyeHeight = 0.64f, EyeHeightAct = 0.72f;
    private static int _catArt = -1;

    private static void PerchtaFlip()
    {
        for (int i = 0; i < 12; i++)
            Spawn(Dot(), _shownPos + Fast.V2(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.3f, 1.9f)), Fast.V2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.5f, 1f)), Fast.Rgba(0.75f, 0.85f, 1f), 0.5f, 0.2f);
        Sfx("slam", _shownPos, 0.6f, 14f);
    }

    private static void TakeFx(WinterBeing b, Vector2 at)
    {
        switch (b)
        {
            case WinterBeing.Krampus:
                if (_sackSr == null) _sackSr = Make("SummonSack", SackSprite(), Fast.Zero3);
                _sackAt = Time.time;
                _sackPos = at;
                Sfx("thud", at, 1f, 14f);
                Sfx("slam", at, 0.6f, 14f);
                break;
            case WinterBeing.Perchta:
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    Spawn(Dot(), at + Fast.V2(Mathf.Cos(a) * 0.5f, 0.4f + Mathf.Sin(a) * 0.3f), Fast.V2(-Mathf.Sin(a), Mathf.Cos(a) * 0.6f + 0.6f) * 1.2f, Fast.Rgba(0.85f, 0.9f, 1f), 0.9f, 0.22f);
                }
                Sfx("whoosh", at, 1f, 14f);
                break;
            case WinterBeing.Wendigo:
                Spawn(Slash(), at + Fast.V2(0f, 0.6f), Fast.Zero2, Fast.White, 0.45f, 1f);
                for (int i = 0; i < 20; i++)
                    Spawn(Dot(), at + Fast.V2(UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(0f, 0.8f)), Fast.V2(UnityEngine.Random.Range(-1.8f, 1.8f), UnityEngine.Random.Range(-0.3f, 1.4f)), Fast.Rgba(0.93f, 0.96f, 1f), 0.9f, 0.2f);
                Sfx("growl", at, 1f, 16f);
                Sfx("slam", at, 0.7f, 16f);
                break;
            default:
                Spawn(Slash(), at + Fast.V2(0f, 0.55f), Fast.Zero2, Fast.Rgba(0.8f, 1f, 0.5f), 0.4f, 0.9f);
                for (int i = 0; i < 10; i++)
                    Spawn(Dot(), at + Fast.V2(UnityEngine.Random.Range(-0.3f, 0.3f), 0.3f), Fast.V2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(0.2f, 1.2f)), Fast.Rgba(0.2f, 0.2f, 0.25f, 0.8f), 0.7f, 0.18f);
                Sfx("growl", at, 1f, 16f);
                Sfx("slam", at, 0.6f, 16f);
                break;
        }
    }

    // der Sack faellt von oben ueber das Opfer, staucht sich und verschwindet mit dem Krampus
    private static void SackTick(float now)
    {
        if (_sackSr == null || _sackAt < 0f) return;
        float t = now - _sackAt;
        float k = Mathf.Clamp01(t / 0.28f);
        float squash = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01((t - 0.28f) / 0.3f) * Mathf.PI);
        float fade = t > 1.6f ? 1f - Mathf.Clamp01((t - 1.6f) / 0.5f) : 1f;
        _sackSr.transform.localPosition = Fast.V3(_sackPos.x, _sackPos.y - 0.08f + (1f - k) * 1.1f, Depth(_sackPos.y) - 0.001f);
        _sackSr.transform.localScale = Fast.V3(squash, 2f - squash, 1f);
        _sackSr.color = Fast.Rgba(1f, 1f, 1f, k * fade);
        if (t > 2.2f) { Object.Destroy(_sackSr.gameObject); _sackSr = null; _sackAt = -1f; }
    }

    private static void HowlFx(byte pid)
    {
        var p = Player(pid);
        Vector2 at = p != null ? p.GetTruePosition() : _pos;
        Sfx("roar", at, 0.9f, 22f);
        for (int i = 0; i < 14; i++)
            Spawn(Dot(), _pos + new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0f, 1.2f)), new Vector2(UnityEngine.Random.Range(-1.2f, 1.2f), UnityEngine.Random.Range(0f, 1f)), new Color(0.93f, 0.96f, 1f), 0.8f, 0.2f);
    }

    private static void ShieldFx(Vector2 at)
    {
        for (int i = 0; i < 20; i++)
        {
            float a = i * Mathf.PI * 2f / 20f;
            Spawn(Dot(), at + new Vector2(Mathf.Cos(a) * 0.7f, 0.45f + Mathf.Sin(a) * 0.7f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.4f, new Color(1f, 0.9f, 0.55f), 0.8f, 0.2f);
        }
        Sfx("ding", at, 1f, 16f);
    }

    // ------------------------------------------------------------------ Klaenge

    private static void Sfx(string clip, Vector2 at, float vol, float range)
    {
        try
        {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null) return;
            float near = Mathf.Clamp01(1f - Fast.Dist(lp.GetTruePosition(), at) / range);
            float v = vol * near * near;
            if (v < 0.03f) return;
            AtlasMaps.Sfx(clip, v);
        }
        catch { }
    }

    private static void BeingSound(bool start)
    {
        if (!start) { Sfx("whoosh", _shownPos, 0.6f, 14f); return; }
        switch (_being)
        {
            case WinterBeing.Krampus: Sfx("chime", Center, 1f, 20f); Sfx("thud", Center, 0.8f, 16f); break;
            case WinterBeing.Perchta: Sfx(_variant == 0 ? "chime" : "organ", Center, 1f, 20f); break;
            case WinterBeing.Wendigo: Sfx("rush", Center, 1f, 60f); Sfx("roar", Center, 0.6f, 24f); break;
            default: Sfx("growl", Center, 0.9f, 20f); break;
        }
    }

    // Glocken vor dem Sehen: der Krampus ist bis 14 m zu hoeren; Schritte, Sturm und das Knurren der Katze
    private static void BeingSounds(float now, float alpha)
    {
        if (_leaveAt >= 0f) return;
        switch (_being)
        {
            case WinterBeing.Krampus:
                if (now >= _nextBell) { _nextBell = now + (_moving ? 0.9f : 1.6f); Sfx("chime", _shownPos, _moving ? 0.75f : 0.5f, 14f); }
                if (_moving && now >= _nextStepSound) { _nextStepSound = now + 0.55f; Sfx("thud", _shownPos, 0.4f, 10f); }
                break;
            case WinterBeing.YuleCat:
                if (now >= _nextCall) { _nextCall = now + 3.2f; Sfx("growl", _shownPos, 0.55f, 13f); }
                break;
            case WinterBeing.Wendigo:
                if (now >= _nextCall) { _nextCall = now + 2.4f; var lp = PlayerControl.LocalPlayer; if (lp != null) Sfx("rush", lp.GetTruePosition(), 0.45f, 1f); }
                break;
        }
    }

    // ------------------------------------------------------------------ Schneesturm (jeder Client)

    private static SpriteRenderer _hazeSr;
    private sealed class StreakItem { public Transform T; public SpriteRenderer Sr; public float X, Y, Speed, Phase; }
    private static readonly List<StreakItem> Streaks = new();
    private const float WindX = -0.943858f, WindY = -0.330350f;         // (-1 | -0,35) auf Laenge 1
    private static bool _stormOn;
    private static float _stormAlpha = -1f;
    private const int StreakCount = 110;

    private static void BlizzardView(float now, float dt)
    {
        if (_blizzard <= 0.001f || _meeting)
        {
            if (_stormOn) StormShow(false);
            return;
        }
        var cam = ColdCaseFrame.Cam;
        if (cam is null || !Fast.Alive(_root)) return;
        Vector3 c = cam.transform.position;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        float z = TopZ() - 0.03f;
        if (!Fast.Alive(_hazeSr))
        {
            _hazeSr = Make("SummonHaze", Haze(), Fast.Zero3);
            var tilt = Fast.RotZ(Mathf.Atan2(WindY, WindX) * Mathf.Rad2Deg);
            for (int i = 0; i < StreakCount; i++)
            {
                var s = new StreakItem
                {
                    X = c.x + UnityEngine.Random.Range(-halfW, halfW), Y = c.y + UnityEngine.Random.Range(-halfH, halfH),
                    Speed = UnityEngine.Random.Range(5f, 9f), Phase = UnityEngine.Random.Range(0f, 6.28f),
                };
                s.Sr = Make("SummonStreak", Streak(), Fast.V3(s.X, s.Y, z));
                s.T = s.Sr.transform;
                s.T.localRotation = tilt;
                Streaks.Add(s);
            }
            _stormOn = true;
            _stormAlpha = -1f;
        }
        if (!_stormOn) StormShow(true);
        var ht = _hazeSr.transform;
        ht.localPosition = Fast.V3(c.x, c.y, z + 0.01f);
        ht.localScale = Fast.V3(halfW * 2f / 3.2f * 1.08f, halfH * 2f / 1.8f * 1.08f, 1f);
        bool tint = _stormAlpha != _blizzard;                            // nur waehrend des Auf- und Abziehens
        _stormAlpha = _blizzard;
        if (tint) _hazeSr.color = Fast.Rgba(1f, 1f, 1f, 0.8f * _blizzard);
        var streakTint = Fast.Rgba(1f, 1f, 1f, 0.75f * _blizzard);
        foreach (var s in Streaks)
        {
            if (!Fast.Alive(s.T)) continue;
            s.X += WindX * s.Speed * dt;
            s.Y += WindY * s.Speed * dt + Mathf.Sin(now * 3f + s.Phase) * 0.4f * dt;
            if (s.X < c.x - halfW - 0.5f) s.X += 2f * halfW + 1f;
            if (s.X > c.x + halfW + 0.5f) s.X -= 2f * halfW + 1f;
            if (s.Y < c.y - halfH - 0.5f) s.Y += 2f * halfH + 1f;
            if (s.Y > c.y + halfH + 0.5f) s.Y -= 2f * halfH + 1f;
            s.T.localPosition = Fast.V3(s.X, s.Y, z);
            if (tint) s.Sr.color = streakTint;
        }
    }

    private static void StormShow(bool on)
    {
        _stormOn = on;
        _stormAlpha = -1f;
        if (Fast.Alive(_hazeSr)) _hazeSr.gameObject.SetActive(on);
        foreach (var s in Streaks) if (Fast.Alive(s.T)) s.T.gameObject.SetActive(on);
    }

    private static void BlizzardDestroy()
    {
        if (_hazeSr != null) Object.Destroy(_hazeSr.gameObject);
        _hazeSr = null;
        _stormOn = false;
        foreach (var s in Streaks) if (s.T != null) Object.Destroy(s.T.gameObject);
        Streaks.Clear();
    }

    private static float _topZ = float.NaN;
    private static float _topZAt = -100f;

    /// <summary>z knapp vor dem Schatten-Viereck der Kamera (wie Atlas' PropTops): dort ueberdeckt der Sichtschatten nichts.</summary>
    private static float TopZ()
    {
        if (!float.IsNaN(_topZ) && Time.time - _topZAt < 5f) return _topZ;
        _topZAt = Time.time;
        try
        {
            foreach (var sc in Object.FindObjectsOfType<ShadowCollab>())
                if (sc != null && sc.ShadowQuad != null) return _topZ = sc.ShadowQuad.transform.position.z - 0.05f;
        }
        catch { }
        return _topZ = -1f;
    }

    // ------------------------------------------------------------------ Teilchen

    private sealed class Fx
    {
        public SpriteRenderer Sr;
        public Transform T;
        public float Born, Life, Size, X, Y, Z;
        public Vector2 V;
        public Color C;
        public bool Gravity;
    }

    private static readonly List<Fx> FxList = new();

    private static void Spawn(Sprite s, Vector2 at, Vector2 v, Color c, float life, float size, bool gravity = false, float delay = 0f)
    {
        if (_root == null || s == null || FxList.Count > 400) return;
        var sr = Make("SummonFx", s, new Vector3(at.x, at.y, Depth(at.y - 1.5f)));
        sr.color = new Color(c.r, c.g, c.b, 0f);
        float sc = size / Mathf.Max(0.01f, s.bounds.size.x);              // size = Breite des Bildes in Metern
        sr.transform.localScale = new Vector3(sc, sc, 1f);
        FxList.Add(new Fx { Sr = sr, T = sr.transform, X = at.x, Y = at.y, Z = Depth(at.y - 1.5f), Born = Time.time + delay, Life = life, Size = sc, V = v, C = c, Gravity = gravity });
    }

    private static void FxTick(float now, float dt)
    {
        for (int i = FxList.Count - 1; i >= 0; i--)
        {
            var f = FxList[i];
            if (!Fast.Alive(f.Sr)) { FxList.RemoveAt(i); continue; }
            float t = now - f.Born;
            if (t < 0f) continue;
            if (t > f.Life) { Object.Destroy(f.Sr.gameObject); FxList.RemoveAt(i); continue; }
            if (f.Gravity) f.V.y -= 4f * dt;
            f.X += f.V.x * dt; f.Y += f.V.y * dt;
            f.T.localPosition = Fast.V3(f.X, f.Y, f.Z);
            float a = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((f.Life - t) / (f.Life * 0.6f));
            f.Sr.color = Fast.Rgba(f.C.r, f.C.g, f.C.b, f.C.a * a);
        }
    }

    // ------------------------------------------------------------------ Hinweis oben in der Mitte

    private static GameObject _toastRoot;
    private static TMPro.TextMeshProUGUI _toastText;
    private static float _toastUntil = -1f;

    internal static void Toast(string text)
    {
        try
        {
            if (_toastRoot == null)
            {
                _toastRoot = WinterUI.Canvas("ColdCase_SummonToast", 8800, false);
                var box = WinterUI.Panel(_toastRoot, Fast.V2(1000f, 96f), Fast.V2(0.5f, 1f), Fast.V2(0.5f, 1f), Fast.V2(0f, -120f));
                _toastText = WinterUI.Label(box, "", 32f, Fast.White, Fast.Zero2, Vector2.one, Fast.V2(0.5f, 0.5f), Fast.Zero2,
                                            Fast.V2(-40f, -10f), TMPro.TextAlignmentOptions.Center);
            }
            WinterUI.SetText(_toastText, text);
            _toastRoot.SetActive(true);
            _toastUntil = Time.time + 4f;
            Log("toast: " + text);
        }
        catch (Exception e) { LogOnce("toast", e); }
    }

    private static void ToastTick(float now)
    {
        if (_toastUntil < 0f || !Fast.Alive(_toastRoot) || !_toastRoot.activeSelf) return;
        float left = _toastUntil - now;
        if (left <= 0f || MeetingHud.Instance != null) { _toastRoot.SetActive(false); _toastUntil = -1f; return; }
        var cg = _toastRoot.GetComponent<CanvasGroup>() ?? _toastRoot.AddComponent<CanvasGroup>();
        cg.alpha = Mathf.Clamp01(left / 0.5f);
        cg.blocksRaycasts = false;
    }
}
