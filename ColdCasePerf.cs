// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// ColdCasePerf - Grundlagen fuer billige Takte.
//
// In einem Il2CppInterop-Build ist JEDER Aufruf von UnityEngine.Mathf, jeder Konstruktor, Operator und jede
// Eigenschaft von Vector2/Vector3/Color, Time.time und Unitys "obj != null" ein il2cpp_runtime_invoke; jeder mit
// Rueckgabewert laesst ausserdem ein geboxtes Objekt im Il2Cpp-Heap liegen, und der schrumpft nie.
//
//   Mathf       gleichnamige Klasse in reinem .NET. Ein Typ des eigenen Namensraums gewinnt gegen den aus
//               "using UnityEngine", darum benutzt die ganze Mod sie, ohne dass sich Aufrufe aendern. Formeln und
//               Rundung sind die von Unity.
//   Fast        Vektoren und Farben ueber Felder statt Konstruktor/Operator, Lebend-Pruefung ohne Engine-Aufruf.
//   ColdCaseFrame  was viele Takte im selben Frame wissen wollen (Zeit, Meeting, eigener Spieler, alle Spieler mit
//               Position), genau einmal je Frame abgefragt.

using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace UnknownsColdCase;

internal static class Mathf
{
    public const float PI = (float)Math.PI;
    public const float Deg2Rad = (float)Math.PI / 180f;
    public const float Rad2Deg = 57.29578f;
    public const float Infinity = float.PositiveInfinity;
    public const float NegativeInfinity = float.NegativeInfinity;
    private const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;

    public static float Sin(float f) => (float)Math.Sin(f);
    public static float Cos(float f) => (float)Math.Cos(f);
    public static float Tan(float f) => (float)Math.Tan(f);
    public static float Asin(float f) => (float)Math.Asin(f);
    public static float Acos(float f) => (float)Math.Acos(f);
    public static float Atan(float f) => (float)Math.Atan(f);
    public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
    public static float Sqrt(float f) => (float)Math.Sqrt(f);
    public static float Pow(float f, float p) => (float)Math.Pow(f, p);
    public static float Exp(float p) => (float)Math.Exp(p);
    public static float Log(float f) => (float)Math.Log(f);
    public static float Log(float f, float p) => (float)Math.Log(f, p);
    public static float Log10(float f) => (float)Math.Log10(f);
    public static float Ceil(float f) => (float)Math.Ceiling(f);
    public static float Floor(float f) => (float)Math.Floor(f);
    public static float Round(float f) => (float)Math.Round(f);
    public static int CeilToInt(float f) => (int)Math.Ceiling(f);
    public static int FloorToInt(float f) => (int)Math.Floor(f);
    public static int RoundToInt(float f) => (int)Math.Round(f);

    [MethodImpl(Inline)] public static float Abs(float f) => Math.Abs(f);
    [MethodImpl(Inline)] public static int Abs(int v) => Math.Abs(v);
    [MethodImpl(Inline)] public static float Min(float a, float b) => a < b ? a : b;
    [MethodImpl(Inline)] public static int Min(int a, int b) => a < b ? a : b;
    [MethodImpl(Inline)] public static float Max(float a, float b) => a > b ? a : b;
    [MethodImpl(Inline)] public static int Max(int a, int b) => a > b ? a : b;
    [MethodImpl(Inline)] public static float Sign(float f) => f >= 0f ? 1f : -1f;
    [MethodImpl(Inline)] public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    [MethodImpl(Inline)] public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    [MethodImpl(Inline)] public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

    public static float Min(params float[] v)
    {
        if (v.Length == 0) return 0f;
        float m = v[0];
        for (int i = 1; i < v.Length; i++) if (v[i] < m) m = v[i];
        return m;
    }

    public static float Max(params float[] v)
    {
        if (v.Length == 0) return 0f;
        float m = v[0];
        for (int i = 1; i < v.Length; i++) if (v[i] > m) m = v[i];
        return m;
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
    public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;

    public static float SmoothStep(float from, float to, float t)
    {
        t = Clamp01(t);
        t = -2f * t * t * t + 3f * t * t;
        return to * t + from * (1f - t);
    }

    public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);

    public static float PingPong(float t, float length)
    {
        t = Repeat(t, length * 2f);
        return length - Abs(t - length);
    }

    public static float DeltaAngle(float current, float target)
    {
        float d = Repeat(target - current, 360f);
        return d > 180f ? d - 360f : d;
    }

    public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);

    public static float MoveTowards(float current, float target, float maxDelta) =>
        Abs(target - current) <= maxDelta ? target : current + Sign(target - current) * maxDelta;

    public static float MoveTowardsAngle(float current, float target, float maxDelta)
    {
        float d = DeltaAngle(current, target);
        return -maxDelta < d && d < maxDelta ? target : MoveTowards(current, current + d, maxDelta);
    }

    public static bool Approximately(float a, float b) =>
        Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), float.Epsilon * 8f);

    /// <summary>Rauschen lebt in der Engine.</summary>
    public static float PerlinNoise(float x, float y) => UnityEngine.Mathf.PerlinNoise(x, y);
}

internal static class Fast
{
    private const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;

    /// <summary>Unitys "o != null" ohne Engine-Aufruf: Wrapper da und das native Objekt nicht zerstoert.</summary>
    [MethodImpl(Inline)]
    public static bool Alive(UnityEngine.Object o) => !ReferenceEquals(o, null) && o.m_CachedPtr != IntPtr.Zero;

    [MethodImpl(Inline)] public static Vector2 V2(float x, float y) => new Vector2 { x = x, y = y };
    [MethodImpl(Inline)] public static Vector3 V3(float x, float y, float z) => new Vector3 { x = x, y = y, z = z };
    [MethodImpl(Inline)] public static Vector3 V3(float x, float y) => new Vector3 { x = x, y = y };
    [MethodImpl(Inline)] public static Vector3 V3(Vector2 p, float z) => new Vector3 { x = p.x, y = p.y, z = z };
    [MethodImpl(Inline)] public static Vector2 To2(Vector3 p) => new Vector2 { x = p.x, y = p.y };
    [MethodImpl(Inline)] public static Color Rgba(float r, float g, float b, float a = 1f) => new Color { r = r, g = g, b = b, a = a };
    public static Vector2 Zero2 { [MethodImpl(Inline)] get => default; }
    public static Vector3 Zero3 { [MethodImpl(Inline)] get => default; }
    public static Vector3 One3 { [MethodImpl(Inline)] get => new Vector3 { x = 1f, y = 1f, z = 1f }; }
    public static Color White { [MethodImpl(Inline)] get => new Color { r = 1f, g = 1f, b = 1f, a = 1f }; }
    public static Color Clear { [MethodImpl(Inline)] get => default; }
    [MethodImpl(Inline)] public static Color Fade(Color c, float a) { c.a = a; return c; }
    /// <summary>Wie new Color32(r, g, b, a), ohne den Interop-Aufruf je Pixel.</summary>
    [MethodImpl(Inline)] public static Color32 C32(byte r, byte g, byte b, byte a) => new Color32 { r = r, g = g, b = b, a = a };

    /// <summary>Wie SetPixels32, ohne Kopie des ganzen Bilds auf den Il2Cpp-Heap (der nie schrumpft): die Bytes gehen
    /// direkt in die Textur. Nur fuer RGBA32 ohne Mipmaps, alles andere nimmt den normalen Weg.</summary>
    public static void Pixels(Texture2D tex, Color32[] px)
    {
        if (tex.format != TextureFormat.RGBA32 || tex.mipmapCount != 1 || px.Length != tex.width * tex.height) { tex.SetPixels32(px); return; }
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(px, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { tex.LoadRawTextureData(pin.AddrOfPinnedObject(), px.Length * 4); }
        finally { pin.Free(); }
    }

    /// <summary>Wie SetPixels(Color[]), Kanaele auf 0..1 begrenzt und gerundet wie in Unity.</summary>
    public static void Pixels(Texture2D tex, Color[] px)
    {
        var c = new Color32[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            ref var p = ref px[i];
            c[i] = new Color32 { r = Byte(p.r), g = Byte(p.g), b = Byte(p.b), a = Byte(p.a) };
        }
        Pixels(tex, c);
    }

    [MethodImpl(Inline)] private static byte Byte(float v) => v <= 0f ? (byte)0 : v >= 1f ? (byte)255 : (byte)(v * 255f + 0.5f);

    private static Il2CppStructArray<float> _chunk;

    /// <summary>Wie clip.SetData(samples, 0) fuer einen Kanal, aber ueber ein kleines wiederverwendetes Feld statt einer
    /// Il2Cpp-Kopie in voller Laenge.</summary>
    public static void Samples(AudioClip clip, float[] s)
    {
        const int per = 8192;
        for (int pos = 0; pos < s.Length; pos += per)
        {
            int n = Math.Min(per, s.Length - pos);
            var t = n == per ? _chunk ??= new Il2CppStructArray<float>(per) : new Il2CppStructArray<float>(n);
            for (int i = 0; i < n; i++) t[i] = s[pos + i];
            clip.SetData(t, pos);
        }
    }

    [MethodImpl(Inline)]
    public static Quaternion RotZ(float deg)
    {
        // wie Quaternion.Euler(0, 0, deg)
        float h = deg * (MathF.PI / 360f);
        return new Quaternion { z = MathF.Sin(h), w = MathF.Cos(h) };
    }

    public static float Sq(Vector2 a, Vector2 b)
    {
        float x = a.x - b.x, y = a.y - b.y;
        return x * x + y * y;
    }

    [MethodImpl(Inline)] public static float Dist(Vector2 a, Vector2 b) => (float)Math.Sqrt(Sq(a, b));

    /// <summary>Naeher als r (wie Vector2.Distance(a, b) kleiner r)?</summary>
    [MethodImpl(Inline)] public static bool Within(Vector2 a, Vector2 b, float r) => r > 0f && Sq(a, b) < r * r;

    /// <summary>Kreuzen sich die Strecken p1-p2 und a-b?</summary>
    public static bool Cross(Vector2 p1, Vector2 p2, Vector2 a, Vector2 b) =>
        Side(a, b, p1) * Side(a, b, p2) < 0f && Side(p1, p2, a) * Side(p1, p2, b) < 0f;

    [MethodImpl(Inline)]
    private static float Side(Vector2 u, Vector2 v, Vector2 w) => (v.x - u.x) * (w.y - u.y) - (v.y - u.y) * (w.x - u.x);
}

/// <summary>Schnappschuss eines Frames fuer alle Takte, die an HudManager.Update haengen. Begin laeuft als erster
/// Postfix; alles ausser der Zeit wird erst bei der ersten Frage im Frame geholt.</summary>
[HarmonyPatch]
internal static class ColdCaseFrame
{
    internal struct Pl
    {
        public PlayerControl Pc;
        public byte Id;
        public Vector2 Pos;              // GetTruePosition
        public bool Dead, InVent, Me;    // Dead auch, solange Data fehlt
        public bool Alive;               // wie WinterCookies.IsAlive: Daten da, nicht tot, noch verbunden
    }

    private static int _hudAt = -1;
    private static bool _hudOpen;

    /// <summary>Nur das Meeting selbst, ohne den Rauswurf-Bildschirm.</summary>
    internal static bool MeetingHudOpen
    {
        get
        {
            if (_hudAt != _stamp) { _hudAt = _stamp; _hudOpen = Fast.Alive(MeetingHud.Instance); }
            return _hudOpen;
        }
    }

    private static int _stamp;
    internal static int Stamp => _stamp;
    private static int _meetingAt = -1, _meAt = -1, _playersAt = -1;
    private static bool _meeting;

    /// <summary>Time.time und Time.deltaTime dieses Frames.</summary>
    internal static float Now { get; private set; }
    internal static float Dt { get; private set; }

    [HarmonyPostfix]
    [HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    internal static void Begin(HudManager __instance)
    {
        _stamp++;
        if (!ReferenceEquals(__instance, null) && (_hud is null || _hud.Pointer != __instance.Pointer))
        {
            _hud = __instance;
            _uiCam = null;
        }
        Now = Time.time;
        Dt = Time.deltaTime;
    }

    private static HudManager _hud;
    private static Camera _uiCam;

    /// <summary>Das HUD, dessen Update gerade laeuft; echtes null, wenn es keins (mehr) gibt.</summary>
    internal static HudManager Hud => Fast.Alive(_hud) ? _hud : null;

    /// <summary>Kamera des HUD, einmal je HUD geholt.</summary>
    internal static Camera UiCam
    {
        get
        {
            if (Fast.Alive(_uiCam)) return _uiCam;
            var h = Hud;
            if (h is null) return null;
            var c = h.UICamera;
            return _uiCam = Fast.Alive(c) ? c : null;
        }
    }

    /// <summary>Meeting oder Rauswurf-Bildschirm offen.</summary>
    internal static bool Meeting
    {
        get
        {
            if (_meetingAt != _stamp)
            {
                _meetingAt = _stamp;
                _meeting = MeetingHudOpen || Fast.Alive(ExileController.Instance);
            }
            return _meeting;
        }
    }

    // ------------------------------------------------------------------ eigener Spieler

    private static PlayerControl _me;
    private static Vector2 _mePos;
    private static bool _meDead;

    private static void ReadMe()
    {
        if (_meAt == _stamp) return;
        _meAt = _stamp;
        var lp = PlayerControl.LocalPlayer;
        _me = Fast.Alive(lp) ? lp : null;
        if (_me == null) { _meDead = true; return; }
        _mePos = _me.GetTruePosition();
        var d = _me.Data;
        _meDead = !Fast.Alive(d) || d.IsDead;
    }

    /// <summary>Lokaler Spieler oder echtes null.</summary>
    internal static PlayerControl Me { get { ReadMe(); return _me; } }
    /// <summary>Ist das der eigene Spieler? Nur ein Zeigervergleich, fuer Patches auf FixedUpdate.</summary>
    internal static bool IsMe(PlayerControl pc)
    {
        ReadMe();
        return !ReferenceEquals(_me, null) && !ReferenceEquals(pc, null) && pc.Pointer == _me.Pointer;
    }
    internal static Vector2 MePos { get { ReadMe(); return _mePos; } }
    /// <summary>Tot, oder noch keine Spielerdaten.</summary>
    internal static bool MeDead { get { ReadMe(); return _meDead; } }

    // ------------------------------------------------------------------ alle Spieler

    private static Pl[] _players = new Pl[16];
    private static int _count;

    /// <summary>Alle lebenden Wrapper aus AllPlayerControls; gueltig sind die ersten PlayerCount Eintraege.</summary>
    internal static Pl[] Players { get { ReadPlayers(); return _players; } }
    internal static int PlayerCount { get { ReadPlayers(); return _count; } }

    private static void ReadPlayers()
    {
        if (_playersAt == _stamp) return;
        _playersAt = _stamp;
        _count = 0;
        var me = Me;
        foreach (var pc in PlayerControl.AllPlayerControls)
        {
            if (!Fast.Alive(pc)) continue;
            if (_count == _players.Length) Array.Resize(ref _players, _count * 2);
            var d = pc.Data;
            ref var p = ref _players[_count++];
            p.Pc = pc;
            p.Id = pc.PlayerId;
            p.Me = !ReferenceEquals(me, null) && pc.Pointer == me.Pointer;
            p.Pos = p.Me ? _mePos : pc.GetTruePosition();
            p.Dead = !Fast.Alive(d) || d.IsDead;
            p.Alive = !p.Dead && !d.Disconnected;
            p.InVent = pc.inVent;
        }
        for (int i = _count; i < _players.Length && !ReferenceEquals(_players[i].Pc, null); i++) _players[i] = default;
    }

    private static Pl _none;

    /// <summary>Der Spieler mit dieser Id aus dem Schnappschuss; Pc ist null, wenn es ihn nicht gibt.</summary>
    internal static ref readonly Pl Find(byte id)
    {
        ReadPlayers();
        for (int i = 0; i < _count; i++) if (_players[i].Id == id) return ref _players[i];
        return ref _none;
    }

    // ------------------------------------------------------------------ Runde oder Lobby

    private static int _roundAt = -1;
    private static bool _round, _lobby, _free;

    private static void ReadRound()
    {
        if (_roundAt == _stamp) return;
        _roundAt = _stamp;
        _round = _lobby = _free = false;
        var c = AmongUsClient.Instance;
        if (!Fast.Alive(c)) return;
        _free = c.NetworkMode == NetworkModes.FreePlay;
        if (Me == null) return;
        if (Fast.Alive(ShipStatus.Instance)) _round = _free || c.GameState == InnerNet.InnerNetClient.GameStates.Started;
        else _lobby = Fast.Alive(LobbyBehaviour.Instance);
    }

    /// <summary>Karte da, Spieler da, Runde gestartet (oder Freeplay), einmal je Frame. Nur fuer Takte: beim
    /// Szenenwechsel ruht der Schnappschuss, Netzwerkcode fragt WinterExtras.InRound.</summary>
    internal static bool InRound { get { ReadRound(); return _round; } }
    internal static bool InLobby { get { ReadRound(); return _lobby; } }
    internal static bool FreePlay { get { ReadRound(); return _free; } }

    // ------------------------------------------------------------------ Kamera

    private static int _camAt = -1;
    private static Camera _cam;

    /// <summary>Camera.main (eine Tag-Suche der Engine) einmal je Frame; echtes null, wenn es keine gibt.</summary>
    internal static Camera Cam
    {
        get
        {
            if (_camAt == _stamp && Fast.Alive(_cam)) return _cam;
            _camAt = _stamp;
            var c = Camera.main;
            return _cam = Fast.Alive(c) ? c : null;
        }
    }

    // ------------------------------------------------------------------ Host

    private static int _hostAt = -1;
    private static bool _host;

    internal static bool AmHost
    {
        get
        {
            if (_hostAt != _stamp)
            {
                _hostAt = _stamp;
                var c = AmongUsClient.Instance;
                _host = Fast.Alive(c) && c.AmHost;
            }
            return _host;
        }
    }

    private static int _hostModAt = -1;
    private static bool _hostMod;

    /// <summary>ColdCaseHandshake.HostHasColdCase, einmal je Frame.</summary>
    internal static bool HostHasMod
    {
        get
        {
            if (_hostModAt != _stamp) { _hostModAt = _stamp; _hostMod = ColdCaseHandshake.HostHasColdCase(); }
            return _hostMod;
        }
    }

    // ------------------------------------------------------------------ Bildausschnitt

    private static int _viewAt = -1;
    private static float _viewX, _viewY, _viewW, _viewH;

    /// <summary>Liegt der Punkt im Bild der Hauptkamera (mit Rand)?</summary>
    internal static bool InView(float x, float y, float margin)
    {
        if (_viewAt != _stamp)
        {
            _viewAt = _stamp;
            var c = Cam;
            if (c is null) { _viewW = _viewH = -1e6f; }
            else
            {
                var p = c.transform.position;
                _viewX = p.x; _viewY = p.y; _viewH = c.orthographicSize; _viewW = _viewH * c.aspect;
            }
        }
        return Math.Abs(x - _viewX) <= _viewW + margin && Math.Abs(y - _viewY) <= _viewH + margin;
    }

    /// <summary>Rundenende: keine Spieler der alten Szene festhalten.</summary>
    internal static void Reset()
    {
        _me = null; _cam = null; _count = 0;
        Array.Clear(_players, 0, _players.Length);
        _hudAt = _meetingAt = _meAt = _playersAt = _hostAt = _roundAt = _camAt = _hostModAt = _viewAt = -1;
    }
}
