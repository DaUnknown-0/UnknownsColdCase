// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// GlacierGondola - die Seilbahn der Glacier Lodge faehrt (User 10.12.: "Mach die Gondeln benutzbar").
//
// Pendelbahn mit zwei Kabinen im Gegenzug (AtlasFerry mit Style.Twin): an der Talstation und an der Bergstation haengt im
// Leerlauf je eine Kabine, am Bahnsteig daneben steht "RIDE" auf dem Use-Knopf. Wer einsteigt, faehrt allein (der Host
// entscheidet, wer zuerst kam); beide Kabinen fahren los, die leere kommt der wartenden Station entgegen. Das Seil verlaesst
// die Karte am Nordrand: dort verschwindet die Kabine in einer Wolkenbank, nach einer festen Zeit kommt sie ueber der anderen
// Station wieder aus den Wolken. Fuer den Fahrgast bleibt die Kamera am Kartenrand stehen (kein Blick ins Leere), die
// Wolken blenden kurz weiss auf, darunter springt er an die andere Station.
//
// Fair: Fahrgaeste koennen nicht toeten, nicht getoetet werden (TORs checkMuderAttempt, Rueckfall am Kill-Knopf), nicht
// melden und keine Aufgaben machen (AtlasFerry nimmt die Bewegung, damit sind Konsolen und Vents aus). Geister laufen wie
// ueberall. Ein Meeting setzt den Fahrgast an den Zielbahnsteig (AtlasFerry). Stirbt ein Fahrgast unterwegs, legt jeder
// Client die Leiche an den naechsten Bahnsteig, damit sie nicht ueber dem Fels liegt. Waehrend "Runaway Gondola"
// (Reaktor-Sabotage dieser Karte) steht die Bahn ("STOPPED" am Knopf, der Host lehnt ebenfalls ab).
//
// Dauer: Richtwert 65 % des Fusswegs zwischen den Bahnsteigen (tools/gondola/measure.py: 46,3 m), mit dem Spielertempo
// der Lobby skaliert; davon rund ein Fuenftel in den Wolken.
//
// Bilder: Resources/maps/glacier/gondola_*.png (tools/gondola/make_gondola_art.py). Die zwei ins Bodenbild gemalten Kabinen
// am Talseil decken Flicken ab (derselbe Boden ohne Kabinen), das Requisit "gondel" an der Bergstation wird ausgeblendet
// (an seinem Platz parkt die Bergkabine).
//
// Aeltere Atlas-Versionen ohne oeffentliche AtlasFerry: keine Gondelfahrt, die Karte bleibt wie bisher (gemalte Kabinen).
// Alles, was AtlasFerry anfasst, liegt in Ops (eigene, nicht eingebettete Methoden) und laeuft erst nach der Pruefung.
//
// Selbsttest nur mit Atlas-Einstellung Diagnostics.TaskTest = "gondola" auf Glacier Lodge: Bahnsteig Tal, Fahrt hinauf,
// Rueckfahrt, Sperre waehrend der Sabotage, Fahrt mit Meeting; Fotos nach <Spiel>\AtlasShots.

using System;
using System.Collections.Generic;
using HarmonyLib;
using TheOtherRoles;
using UnityEngine;
using UnknownsAtlas;
using Object = UnityEngine.Object;

namespace UnknownsColdCase;

internal sealed class GlacierGondola : IAtlasMapWorld
{
    private const string LogPrefix = "[ColdCase/Gondola]";
    internal const byte NoRider = 255;

    // Fahrweg (Weltmeter): Kabinenmitte an der Talstation, das Talseil hinauf in die Wolken, Luecke ausserhalb der Karte,
    // aus den Wolken an die Bergstation. Bahnsteige neben den Kabinen (Talstation westlich, Bergstation oestlich: auf
    // der anderen Seite stehen Konsolen, deren Use-Ziel den Knopf belegen wuerde).
    internal static readonly Vector2 CabinValley = new(-16.5f, -7.55f), CabinSummit = new(17f, 12.63f);
    internal static readonly Vector2 PlatValley = new(-18.2f, -7.9f), PlatSummit = new(18.5f, 12.2f);
    private const float CloudY = 16.1f;              // Kabinenmitte in der Wolkenbank (ueber dem Kartenrand y = 15)
    private const float CloudBase = 14.25f;           // Unterkante der Wolkenbank
    private const float MapTop = 15f, MapSide = 22f;
    private const float WalkMeters = 46.3f;           // measure.py, Bahnsteig zu Bahnsteig
    private const float BaseWalk = 2.5f;              // Laufgeschwindigkeit bei Spielertempo 1 (PlayerPhysics.Speed)
    private const float RideShare = 0.65f;            // Fahrt / Fussweg
    private const float RiderScale = 0.7f;
    // Bodenflicken: linke obere Ecke (Weltmeter), 112 px/m (make_gondola_art.py PATCHES)
    private static readonly Vector2[] PatchCorners = { new(-17.55f, 5.05f), new(-17.55f, 9.25f) };
    private const float PatchPpm = 112f;

    internal static GlacierGondola Current;
    /// <summary>Spieler-ID des Fahrgasts (255 = keiner), fuer die Kill- und Melde-Sperre; jeder Client aus dem eigenen
    /// Fahrtzustand.</summary>
    internal static byte RiderNow = NoRider;
    internal static bool DiagAllowReport;

    private readonly IAtlasMapWorld _inner;
    private object _ferry;                            // AtlasFerry, nur mit einem Atlas, der sie oeffentlich anbietet
    private Transform _root;
    private readonly List<GameObject> _objs = new();
    private SpriteRenderer _front0, _front1, _fade;
    // Kollision der parkenden Kabinen (Kollisionspruefung 16.12.2026, Fund G-1): die Talkabine war durchlaufbar, und der
    // gemalte Block an der Bergstation blieb stehen, waehrend die Kabine unterwegs war. Beide gelten jetzt nur im Stand.
    private Collider2D _blockValley, _blockSummit;
    private bool _blocksOn = true;
    private bool _camOwned;
    private float _lastGap = -1f, _topZ = float.NaN, _errAt;
    private byte _lastRider = NoRider;
    private bool _riderWasAlive;
    private float _bodyUntil;
    private byte _bodyOf = NoRider;
    private int _bodyFrom;

    private GlacierGondola(IAtlasMapWorld inner) { _inner = inner; }

    // ------------------------------------------------------------------ Anmeldung

    private static bool? _supported;

    /// <summary>Kennt das geladene Atlas die oeffentliche AtlasFerry mit Stil? Nur Reflection, kein Typbezug.</summary>
    internal static bool Supported()
    {
        if (_supported.HasValue) return _supported.Value;
        bool ok = false;
        try
        {
            var t = typeof(AtlasMaps).Assembly.GetType("UnknownsAtlas.AtlasFerry");
            ok = t != null && t.IsPublic && t.GetNestedType("Style") != null && t.GetProperty("GapProgress") != null
                 && t.GetProperty("LocalRiding") != null;
        }
        catch { ok = false; }
        _supported = ok;
        if (!ok) ColdCasePlugin.Logger.LogWarning($"{LogPrefix} Unknown's Atlas is too old for riding gondolas - Glacier Lodge keeps its painted cabins");
        return ok;
    }

    /// <summary>Welt der Karte um die Gondel ergaenzen (inner: Eisbahn, darf null sein). Ohne passendes Atlas bleibt inner.</summary>
    internal static IAtlasMapWorld Wrap(AtlasMapDef d, IAtlasMapWorld inner)
    {
        try { return d != null && Supported() ? new GlacierGondola(inner) : inner; }
        catch (Exception e) { ColdCasePlugin.Logger.LogError($"{LogPrefix} wrap: {e}"); return inner; }
    }

    private static float _healAt = -999f;     // Zeitpunkt der letzten Neusetzung (liest auch der Duo-Test, GlacierGondolaDiag)

    /// <summary>Den Kill-Schutz pruefen: Tiering kann die Umleitung auf TORs checkMuderAttempt still verlieren, dann treffen
    /// Rollen-Kills (Sheriff, Jackal, Vampire ...) einen Fahrgast; nur der Kill-Knopf der Impostor hat einen Rueckfall.
    /// Neu gesetzt wird nur, wenn die Probe den Ausfall zeigt (TorKillCheckGuard): beim Kartenbau sofort, waehrend einer
    /// Fahrt hoechstens alle 10 s geprobt.</summary>
    internal static void HealKillPatch(bool mapBuild)
    {
        bool set = mapBuild ? TorKillCheckGuard.Ensure("the gondola (map build)", true) : TorKillCheckGuard.Watch("the gondola (ride)");
        if (set) _healAt = Time.realtimeSinceStartup;
    }

    // ------------------------------------------------------------------ IAtlasMapWorld

    public void OnBuilt(Transform worldRoot)
    {
        try { _inner?.OnBuilt(worldRoot); }
        catch (Exception e) { ColdCasePlugin.Logger.LogError($"{LogPrefix} inner world OnBuilt: {e}"); }
        Current = this;
        RiderNow = NoRider;
        DiagAllowReport = false;
        _root = worldRoot;
        HealKillPatch(true);
        try { Ops.Build(this, worldRoot); }
        catch (Exception e)
        {
            _ferry = null;
            ColdCasePlugin.Logger.LogError($"{LogPrefix} gondola not built, the map keeps its painted cabins: {e}");
        }
    }

    public void Tick(float dt)
    {
        try { _inner?.Tick(dt); }
        catch (Exception e) { if (Time.time > _errAt) { _errAt = Time.time + 5f; ColdCasePlugin.Logger.LogWarning($"{LogPrefix} inner tick: {e.Message}"); } }
        if (_ferry == null) return;
        try { Ops.Tick(this, dt); }
        catch (Exception e) { if (Time.time > _errAt) { _errAt = Time.time + 5f; ColdCasePlugin.Logger.LogWarning($"{LogPrefix} tick: {e}"); } }
    }

    public float VisionFactor(Vector2 pos)
    {
        try { return _inner != null ? _inner.VisionFactor(pos) : 1f; }
        catch { return 1f; }
    }

    public void OnDestroy()
    {
        try { _inner?.OnDestroy(); }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} inner world OnDestroy: {e.Message}"); }
        ReleaseCamera();
        foreach (var go in _objs) if (go != null) Object.Destroy(go);
        _objs.Clear();
        if (_fade != null) Object.Destroy(_fade.gameObject);
        _fade = null; _front0 = _front1 = null;
        try { if (_blockSummit != null) _blockSummit.enabled = true; } catch { }
        _blockValley = _blockSummit = null;
        _ferry = null; _root = null; _diag = null;
        if (Current == this) Current = null;
        RiderNow = NoRider;
        DiagAllowReport = false;
    }

    // ------------------------------------------------------------------ Regeln (ohne Atlas-Bezug, fuer die Patches)

    internal static bool Riding(PlayerControl pc) => pc != null && Current != null && RiderNow != NoRider && pc.PlayerId == RiderNow;

    private static ShipStatus _reactorShip;
    private static ReactorSystemType _reactor;

    /// <summary>"Runaway Gondola" ist die Reaktor-Sabotage dieser Karte: solange sie laeuft, steht die Bahn.</summary>
    internal static string Blocked()
    {
        try
        {
            var ship = ShipStatus.Instance;
            if (!Fast.Alive(ship)) return null;
            if (_reactor == null || !Fast.Alive(_reactorShip) || _reactorShip.Pointer != ship.Pointer)
            {
                if (!ship.Systems.ContainsKey(SystemTypes.Reactor)) return null;
                _reactor = ship.Systems[SystemTypes.Reactor].TryCast<ReactorSystemType>();
                _reactorShip = ship;
            }
            var r = _reactor;
            return r != null && r.IsActive ? "STOPPED" : null;
        }
        catch { return null; }
    }

    /// <summary>Speed der Kabine, Dauer in den Wolken und erwartete Fahrzeit aus Fussweg und Spielertempo der Lobby.</summary>
    internal static (float Speed, float Gap, float Ride, float Walk) Timing()
    {
        float mod = 1f;
        try { mod = GameOptionsManager.Instance.currentNormalGameOptions.PlayerSpeedMod; } catch { }
        if (mod < 0.25f || mod > 5f) mod = 1f;
        float walk = WalkMeters / (BaseWalk * mod);
        float ride = RideShare * walk;
        float gap = Mathf.Max(1.4f, ride * 0.2f);
        float visible = (CloudY - CabinValley.y) + (CloudY - CabinSummit.y);
        float speed = Mathf.Clamp(visible / Mathf.Max(0.5f, ride - 0.9f - gap), 1.2f, 10f);
        return (speed, gap, visible / speed + gap + 0.9f, walk);
    }

    // ------------------------------------------------------------------ Grafik

    private static readonly Dictionary<string, Sprite> Sprites = new();

    private static Sprite LoadSprite(string file, float ppu, Vector2 pivot)
    {
        string key = $"{file}@{ppu}@{pivot.x},{pivot.y}";
        if (Sprites.TryGetValue(key, out var have) && have != null) return have;
        try
        {
            byte[] data = ColdCaseAssets.Read("UnknownsColdCase.Resources.maps.glacier." + file);
            if (data == null) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} missing picture {file}"); return null; }
            var tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            if (!ImageConversion.LoadImage(tex, data, false)) { Object.Destroy(tex); return null; }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(false, true);
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            Sprites[key] = s;
            return s;
        }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} picture {file}: {e.Message}"); return null; }
    }

    private static Sprite _white;

    private static Sprite White()
    {
        if (_white != null) return _white;
        var tex = new Texture2D(4, 4, TextureFormat.ARGB32, false);
        var px = new Color32[16];
        for (int i = 0; i < px.Length; i++) px[i] = Fast.C32(255, 255, 255, 255);
        Fast.Pixels(tex, px);
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), Fast.V2(0.5f, 0.5f), 4f);
        _white.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        return _white;
    }

    /// <summary>Neues Objekt unter der Kartenwelt, Weltposition in Metern (die Welt kann skaliert sein).</summary>
    private SpriteRenderer Place(string name, Sprite s, Vector3 pos, Material mat, int order = 0)
    {
        var go = new GameObject($"ColdCase_Gondola_{name}") { layer = 12 };
        go.transform.SetParent(_root, false);
        var ls = _root.lossyScale;
        go.transform.localScale = Fast.V3(1f / ls.x, 1f / ls.y, 1f);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingOrder = order;
        _objs.Add(go);
        return sr;
    }

    /// <summary>
    /// Sperrflaechen unter den parkenden Kabinen: an der Bergstation die vorhandene Glasflaeche des Requisits "gondel"
    /// (tools/glacier_layout.py, 16,3..17,7 / 11,7..12,7), an der Talstation eine eigene in gleicher Lage zur Kabine.
    /// Ebene ShortObjects wie Atlas' Glas: haelt Spieler auf, wirft keinen Sichtschatten.
    /// </summary>
    private void BuildBlocks(Transform root)
    {
        _blockValley = _blockSummit = null;
        _blocksOn = true;
        try
        {
            var probe = new Vector2(CabinSummit.x, CabinSummit.y - 0.45f);
            // Atlas baut das Glas neben der Kartenwelt (Schiff/Atlas_Museum/Atlas_Glass), darum vom Schiff aus suchen
            foreach (var c in root.root.GetComponentsInChildren<PolygonCollider2D>(true))
            {
                if (c == null || c.gameObject.layer != 12 || !c.gameObject.name.StartsWith("Glass_")) continue;
                var b = c.bounds;
                if (b.size.x > 2.2f || b.size.y > 1.6f) continue;
                if (probe.x < b.min.x || probe.x > b.max.x || probe.y < b.min.y || probe.y > b.max.y) continue;
                _blockSummit = c;
                break;
            }
            var go = new GameObject("ColdCase_Gondola_BlockValley") { layer = 12 };
            go.transform.SetParent(_root, false);
            var ls = _root.lossyScale;
            go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f);
            go.transform.position = new Vector3(CabinValley.x - 0.075f, CabinValley.y - 0.575f, 0f);   // Kabinenboden: x -17,2..-15,95, y -8,45..-7,8
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.25f, 0.65f);
            _objs.Add(go);
            _blockValley = box;
            if (_blockSummit == null) ColdCasePlugin.Logger.LogWarning($"{LogPrefix} no block found under the summit cabin");
        }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} cabin blocks: {e.Message}"); }
    }

    /// <summary>Im Stand sperren die Kabinen, waehrend der Fahrt (beide sind dann unterwegs) ist der Boden frei.</summary>
    private void BlockTick(bool parked)
    {
        if (parked == _blocksOn) return;
        _blocksOn = parked;
        try
        {
            if (_blockValley != null) _blockValley.enabled = parked;
            if (_blockSummit != null) _blockSummit.enabled = parked;
        }
        catch { }
    }

    /// <summary>Tiefe wie eine Figur, die an baseY steht (AtlasMuseumBuilder.SortZ mit dem ueblichen Fussversatz).</summary>
    private static float SortZ(float baseY) => (baseY + 0.3636f) / 1000f;

    /// <summary>Vor dem Sichtschatten der Kamera (wie die Dachteile der Atlas-Requisiten): Wolken bleiben hell.</summary>
    private float TopZ()
    {
        if (!float.IsNaN(_topZ)) return _topZ;
        try
        {
            foreach (var sc in Object.FindObjectsOfType<ShadowCollab>())
                if (sc != null && sc.ShadowQuad != null) return _topZ = sc.ShadowQuad.transform.position.z - 0.05f;
        }
        catch { }
        return -1f;
    }

    private void ReleaseCamera()
    {
        if (!_camOwned) return;
        _camOwned = false;
        try { if (HudManager.InstanceExists && HudManager.Instance.PlayerCam != null) HudManager.Instance.PlayerCam.Offset = Fast.Zero2; }
        catch { }
        if (_fade != null) _fade.enabled = false;
    }

    // ------------------------------------------------------------------ Alles, was AtlasFerry anfasst

    private static class Ops
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void Build(GlacierGondola g, Transform root)
        {
            var (speed, gap, ride, walk) = Timing();
            var style = new AtlasFerry.Style
            {
                SpritePpu = 120f,
                SpritePivot = new Vector2(0.53f, 0.5f),          // Laufrollen ueber dem Seil
                Upright = true,
                RiderOffset = new Vector2(0f, -0.78f),          // Fuesse hinter der unteren Wand, Kopf im Fenster
                Twin = true,
                GapSegment = 1,
                GapSeconds = gap,
                Blocked = Blocked,
                UseRadius = 1.3f,
                RideLabel = "RIDE",
            };
            var path = new[] { CabinValley, new Vector2(CabinValley.x, CloudY), new Vector2(CabinSummit.x, CloudY), CabinSummit };
            var f = AtlasFerry.Create(root, "gondola", "gondola_cabin.png", path, PlatValley, PlatSummit, speed, speed, RiderScale,
                                      "gondola_button.png", "clack", style);
            g._ferry = f;
            var mat = f.Car != null ? f.Car.sharedMaterial : null;

            // untere Kabinenwand vor dem Fahrgast, je Kabine ein Kind (folgt von selbst)
            var frontSprite = LoadSprite("gondola_cabin_front.png", 120f, new Vector2(0.53f, 0.5f));
            g._front0 = Front(f.Car, frontSprite);
            g._front1 = Front(f.OtherCar, frontSprite);

            // Wolkenbaenke ueber beiden Seilausgaengen (vor dem Sichtschatten, unmaskiert)
            var cloud = LoadSprite("gondola_clouds.png", 100f, new Vector2(0.5f, 0f));
            if (cloud != null)
                foreach (var x in new[] { CabinValley.x, CabinSummit.x })
                    g.Place("Clouds", cloud, new Vector3(x, CloudBase, g.TopZ()), null, 50);

            // Bodenflicken ueber den gemalten Kabinen am Talseil
            for (int i = 0; i < PatchCorners.Length; i++)
            {
                var sp = LoadSprite($"gondola_patch_{i}.png", PatchPpm, new Vector2(0f, 1f));
                if (sp != null) g.Place($"Patch{i}", sp, new Vector3(PatchCorners[i].x, PatchCorners[i].y, 8.99f), mat, -999);
            }

            // Bahnsteige: Bodenplatte und Schild
            var plate = LoadSprite("gondola_platform.png", 100f, new Vector2(0.5f, 0.5f));
            if (plate != null)
                foreach (var p in new[] { PlatValley, PlatSummit })
                    g.Place("Platform", plate, new Vector3(p.x, p.y - 0.15f, 8.98f), mat, -998);
            var up = LoadSprite("gondola_sign_up.png", 100f, new Vector2(0.5f, 0f));
            var down = LoadSprite("gondola_sign_down.png", 100f, new Vector2(0.5f, 0f));
            var signValley = new Vector2(-19.0f, -6.95f);
            var signSummit = new Vector2(19.35f, 13.5f);
            if (up != null) g.Place("SignValley", up, new Vector3(signValley.x, signValley.y, SortZ(signValley.y)), mat);
            if (down != null) g.Place("SignSummit", down, new Vector3(signSummit.x, signSummit.y, SortZ(signSummit.y)), mat);

            // Requisit "gondel" an der Bergstation: dort parkt jetzt die echte Kabine (Kollider bleibt, er liegt unter ihr)
            int hidden = 0;
            try
            {
                foreach (var (_, r, _) in AtlasMaps.Props("gondel"))
                    if (r != null) { r.enabled = false; hidden++; }
            }
            catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} prop gondel: {e.Message}"); }

            g.BuildBlocks(root);
            g._diag = Diag.Wanted || Diag.DuoWanted ? new Diag(g) : null;
            ColdCasePlugin.Logger.LogInfo($"{LogPrefix} ready: two cabins, {speed:F2} m/s, {gap:F1} s in the clouds, ride {ride:F1} s " +
                                          $"vs. walk {walk:F1} s ({ride / walk * 100f:F0} %), painted prop hidden {hidden}, " +
                                          $"patches {PatchCorners.Length}");
        }

        private static SpriteRenderer Front(SpriteRenderer car, Sprite s)
        {
            if (car == null || s == null) return null;
            var go = new GameObject("Front") { layer = car.gameObject.layer };
            go.transform.SetParent(car.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.0019f);   // vor dem Fahrgast (Fuesse 0,78 m unter der Mitte)
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sharedMaterial = car.sharedMaterial;
            return sr;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void Tick(GlacierGondola g, float dt)
        {
            var f = (AtlasFerry)g._ferry;
            byte rider = f.Rider;
            RiderNow = rider;
            if (rider != NoRider) HealKillPatch(false);
            SyncFront(g._front0, f.Car);
            SyncFront(g._front1, f.OtherCar);
            g.CameraTick(f.LocalRiding, f.GapProgress);
            g.BodyTick(f, rider);
            g.BlockTick(!f.Running);
            g._diag?.Tick(f);
        }

        private static void SyncFront(SpriteRenderer front, SpriteRenderer car)
        {
            if (!Fast.Alive(front)) return;
            bool on = Fast.Alive(car) && car.enabled;
            if (front.enabled != on) front.enabled = on;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static void DiagRide(GlacierGondola g, byte station)
        {
            ((AtlasFerry)g._ferry).Diag(station, p =>
            {
                var lp = PlayerControl.LocalPlayer;
                try { lp.NetTransform.RpcSnapTo(p); } catch { lp.NetTransform.SnapTo(p); }
            });
        }
    }

    // ------------------------------------------------------------------ Kamera und Blende des Fahrgasts

    private void CameraTick(bool riding, float gap)
    {
        if (!riding) { ReleaseCamera(); _lastGap = -1f; return; }
        var lp = ColdCaseFrame.Me;
        var cam = HudManager.InstanceExists ? HudManager.Instance.PlayerCam : null;
        var main = ColdCaseFrame.Cam;
        if (lp == null || cam == null || main == null) return;
        _camOwned = true;
        // Kamera am Kartenrand festhalten: die Kabine faehrt oben aus dem Bild in die Wolken
        float ortho = main.orthographicSize;
        float halfW = ortho * main.aspect;
        Vector2 p = lp.transform.position;
        float cx = Mathf.Clamp(p.x, -MapSide + halfW, MapSide - halfW);
        float cy = Mathf.Min(p.y, MapTop - ortho);
        cam.Offset = Fast.V2(cx - p.x, cy - p.y);
        // Sprung ueber die Luecke (AtlasFerry setzt den Fahrgast zur Haelfte um): Kamera sofort hinterher
        if (_lastGap >= 0f && _lastGap < 0.5f && gap >= 0.5f)
        {
            try { cam.SnapToTarget(); } catch { }
        }
        _lastGap = gap;
        // weisse Wolkenblende: hoch in der ersten, voll in der Mitte, weg im letzten Viertel der Luecke
        float a = gap < 0f ? 0f : gap < 0.25f ? gap / 0.25f : gap > 0.75f ? (1f - gap) / 0.25f : 1f;
        if (_fade == null && a > 0f)
        {
            var go = new GameObject("ColdCase_GondolaFade") { layer = 12 };
            _fade = go.AddComponent<SpriteRenderer>();
            _fade.sprite = White();
            _fade.sortingOrder = 32000;
        }
        if (_fade == null) return;
        _fade.enabled = a > 0.001f;
        if (!_fade.enabled) return;
        var c = main.transform.position;
        _fade.transform.position = Fast.V3(c.x, c.y, TopZ() - 0.2f);
        _fade.transform.localScale = Fast.V3(halfW * 2f + 2f, ortho * 2f + 2f, 1f);
        _fade.color = Fast.Rgba(0.93f, 0.96f, 1f, Mathf.SmoothStep(0f, 1f, a));
    }

    // ------------------------------------------------------------------ Leiche eines unterwegs gestorbenen Fahrgasts

    private void BodyTick(object ferry, byte rider)
    {
        if (rider != NoRider)
        {
            PlayerControl pc = null;
            ref readonly var who = ref ColdCaseFrame.Find(rider);
            pc = who.Pc;
            bool alive = pc != null && !who.Dead;
            if (rider == _lastRider && _riderWasAlive && !alive && pc != null)
            {
                // Seite nach der Position beim Tod: Talseil (x < 0) oder Bergseite
                _bodyOf = rider;
                _bodyFrom = pc.transform.position.x < 0f ? 0 : 1;
                _bodyUntil = Time.time + 4f;
                ColdCasePlugin.Logger.LogInfo($"{LogPrefix} rider {rider} died on the way, the body goes to the {(_bodyFrom == 0 ? "valley" : "summit")} platform");
            }
            _riderWasAlive = alive;
        }
        else _riderWasAlive = false;
        _lastRider = rider;
        if (_bodyOf == NoRider) return;
        if (Time.time > _bodyUntil) { _bodyOf = NoRider; return; }
        foreach (var b in Object.FindObjectsOfType<DeadBody>())
        {
            if (b == null || b.ParentId != _bodyOf) continue;
            Vector2 at = b.transform.position;
            if (InStation(at)) continue;
            var dest = (_bodyFrom == 0 ? PlatValley : PlatSummit) + Fast.V2(_bodyFrom == 0 ? -0.6f : 0.6f, -0.5f);
            b.transform.position = Fast.V3(dest.x, dest.y, dest.y / 1000f);
            ColdCasePlugin.Logger.LogInfo($"{LogPrefix} body of {_bodyOf} moved from {at.x:F1},{at.y:F1} to the platform");
        }
    }

    private static bool InStation(Vector2 p) =>
        (p.x > -21f && p.x < -12f && p.y > -14f && p.y < -6.6f) || (p.x > 13f && p.x < 21f && p.y > 6f && p.y < 13.9f);

    // ------------------------------------------------------------------ Selbsttest (Diagnostics.TaskTest = "gondola")

    private Diag _diag;

    private sealed class Diag
    {
        internal static bool Wanted =>
            string.Equals(AtlasPlugin.CfgTaskTest?.Value?.Split(',')[0].Trim(), "gondola", StringComparison.OrdinalIgnoreCase);

        /// <summary>Zwei-Client-Test (DuoTest, Plan "maps" auf Glacier Lodge) mit UC_COLDCASE_DIAG=gondola: der Host faehrt
        /// sofort nach dem Vorspann los, ein Client schaut vom Serpentinenweg aus zu; das Meeting des Plans faellt in die Fahrt.</summary>
        internal static bool DuoWanted
        {
            get
            {
                try
                {
                    return string.Equals(Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG"), "gondola", StringComparison.OrdinalIgnoreCase)
                           && AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode != NetworkModes.FreePlay;
                }
                catch { return false; }
            }
        }

        private static readonly Vector2 WatchSpot = new(-14.6f, -1.95f);   // Serpentine, Talseil im Bild
        private bool _duo = DuoWanted, _sawMeeting, _afterLogged, _clientPost, _clientSawPost;
        private byte _postFrom;
        private float _stable = -1f, _meetAt = -1f;

        private readonly GlacierGondola _g;
        private float _t0 = -1f, _rideAt = -1f, _waitUntil, _lastLog;
        private int _phase;
        private readonly HashSet<string> _shot = new();

        // Zwei-Client-Pruefung von Kill- und Meldeschutz nach dem Meeting (GlacierGondolaDiag.cs), nur im Duo-Modus
        private readonly GlacierGondolaDuo _k;

        internal Diag(GlacierGondola g)
        {
            _g = g;
            if (!_duo) return;
            try { _k = new GlacierGondolaDuo(Ride, Snap); }
            catch (Exception e) { Log($"kill guard test not armed: {e.Message}"); }
        }

        // Atlas' eigener Task-Autotest liest denselben TaskTest-Wert, findet zu "gondola" kein Minispiel und meldet nach
        // 22 s "diag: all done", was den Prueflauf mitten in diesem Test beendet (11.12.). Solange dieser Test laeuft,
        // wird sein Startzeitpunkt (privates Feld AtlasTasks._diagAt) immer wieder nach hinten geschoben. Nur Freeplay-Autotest.
        private static System.Reflection.FieldInfo _atlasDiagAt;
        private static bool _atlasDiagLooked;
        private static void HoldAtlasDiag()
        {
            try
            {
                if (!_atlasDiagLooked)
                {
                    _atlasDiagLooked = true;
                    _atlasDiagAt = typeof(AtlasPlugin).Assembly.GetType("UnknownsAtlas.AtlasTasks")
                        ?.GetField("_diagAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    if (_atlasDiagAt == null || _atlasDiagAt.FieldType != typeof(float)) { _atlasDiagAt = null; Log("cannot hold the Atlas task test"); }
                }
                _atlasDiagAt?.SetValue(null, Time.time + 600f);
            }
            catch { _atlasDiagAt = null; }
        }

        private static void Log(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} diag: {s}");
        private static void Fail(string s) => ColdCasePlugin.Logger.LogWarning($"{LogPrefix} diag: FAIL {s}");

        private void Shot(string tag)
        {
            if (!_shot.Add(tag)) return;
            try
            {
                string dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "AtlasShots");
                System.IO.Directory.CreateDirectory(dir);
                string file = System.IO.Path.Combine(dir, $"gondola_{tag}_{DateTime.Now:HHmmss}.png");
                ScreenCapture.CaptureScreenshot(file);
                Log($"shot -> {file}");
            }
            catch (Exception e) { Log($"shot failed: {e.Message}"); }
        }

        private static string UseLabel()
        {
            try
            {
                var ub = HudManager.InstanceExists ? HudManager.Instance.UseButton : null;
                return ub != null && ub.buttonLabelText != null ? $"'{ub.buttonLabelText.text}'" : "-";
            }
            catch { return "?"; }
        }

        private static PlayerControl Dummy(PlayerControl lp)
        {
            foreach (var p in PlayerControl.AllPlayerControls)
                if (p != null && p != lp && p.Data != null && !p.Data.IsDead) return p;
            return null;
        }

        private void Snap(Vector2 feet)
        {
            var lp = PlayerControl.LocalPlayer;
            Vector2 off = lp.GetTruePosition() - (Vector2)lp.transform.position;
            try { lp.NetTransform.RpcSnapTo(feet - off); } catch (Exception e) { Log($"snap failed: {e.Message}"); }
        }

        private void Ride(byte station)
        {
            _rideAt = Time.time;
            Ops.DiagRide(_g, station);
        }

        internal void Tick(AtlasFerry f)
        {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null) return;
            if (_duo) { DuoTick(f, lp); return; }
            HoldAtlasDiag();
            if (_t0 < 0f) { if (!lp.CanMove) return; _t0 = Time.time; return; }
            // Atlas macht in den ersten gut 20 s seine Ansichtsfotos und laesst am Ende die Kameras offen
            if (Time.time - _t0 < 25f) return;
            if (Minigame.Instance != null && !f.Running) { try { Minigame.Instance.ForceClose(); } catch { } _waitUntil = Time.time + 1f; return; }
            float t = Time.time - _t0;
            if (Time.time < _waitUntil) return;
            var car = f.Car;
            Vector2 cp = car != null ? (Vector2)car.transform.position : Fast.Zero2;
            float e = f.Running ? f.Elapsed : -1f;
            if (f.Running && Time.time - _lastLog > 0.5f)
            {
                _lastLog = Time.time;
                Log($"t {e:F1} s: cabin {cp.x:F1},{cp.y:F1} shown {(car != null && car.enabled)}, gap {f.GapProgress:F2}, " +
                    $"me {lp.transform.position.x:F1},{lp.transform.position.y:F1}, canMove {lp.CanMove}, riderNow {RiderNow}");
            }
            switch (_phase)
            {
                case 0 when t > 0.5f:
                {
                    var (speed, gap, ride, walk) = Timing();
                    float sp = -1f, ts = -1f;
                    try { sp = lp.MyPhysics.Speed; ts = lp.MyPhysics.TrueSpeed; } catch { }
                    Log($"walk speed field {sp:F2}, true {ts:F2} (assumed {BaseWalk:F2}); cabin {speed:F2} m/s, gap {gap:F1} s, " +
                        $"ride {ride:F1} s (measured {f.RideSeconds:F1} s) vs walk {walk:F1} s");
                    Snap(PlatValley);
                    _phase = 1; _waitUntil = Time.time + 1.2f;
                    break;
                }
                case 1:
                    Log($"at the valley platform, use button {UseLabel()} (want 'RIDE')");
                    Shot("0_valley_platform");
                    _phase = 2; _waitUntil = Time.time + 0.5f;
                    break;
                case 2:
                    Ride(0);
                    _phase = 3;
                    break;
                case 3:
                    RideShots(f, "up", cp, e);
                    if (!f.Running && Time.time - _rideAt > 1f)
                    {
                        float d = Fast.Dist(lp.GetTruePosition(), PlatSummit);
                        Log($"arrived up after {Time.time - _rideAt:F1} s, {d:F2} m from the summit platform (want < 0.6), canMove {lp.CanMove} (want True)");
                        if (d > 0.6f || !lp.CanMove) Fail("ride up did not end at the summit platform");
                        _phase = 4; _waitUntil = Time.time + 1.0f;
                    }
                    break;
                case 4:
                    Shot("up_9_arrived");
                    Log($"at the summit platform, use button {UseLabel()} (want 'RIDE')");
                    _phase = 5; _waitUntil = Time.time + 0.6f;
                    break;
                case 5:
                    Ride(1);
                    _phase = 6;
                    break;
                case 6:
                    RideShots(f, "down", cp, e);
                    if (!f.Running && Time.time - _rideAt > 1f)
                    {
                        float d = Fast.Dist(lp.GetTruePosition(), PlatValley);
                        Log($"arrived down after {Time.time - _rideAt:F1} s, {d:F2} m from the valley platform (want < 0.6)");
                        if (d > 0.6f) Fail("ride down did not end at the valley platform");
                        _phase = 7; _waitUntil = Time.time + 0.8f;
                    }
                    break;
                case 7:
                    // Sperre waehrend "Runaway Gondola"
                    try { ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Sabotage, (byte)SystemTypes.Reactor); }
                    catch (Exception ex) { Log($"sabotage failed: {ex.Message}"); }
                    _phase = 8; _waitUntil = Time.time + 1.5f;
                    break;
                case 8:
                {
                    string lab = UseLabel();
                    Log($"during Runaway Gondola: blocked '{Blocked()}', use button {lab} (want 'STOPPED')");
                    if (Blocked() == null) Fail("sabotage did not block the gondola");
                    Shot("stop_0_sabotage");
                    Ride(0);                                              // muss abgelehnt werden
                    _phase = 9; _waitUntil = Time.time + 0.5f;
                    break;
                }
                case 9:
                    Log($"ride request during the sabotage: running {f.Running} (want False)");
                    if (f.Running) Fail("gondola left during the sabotage");
                    try { ShipStatus.Instance.RpcUpdateSystem(SystemTypes.Reactor, 16); }
                    catch (Exception ex) { Log($"repair failed: {ex.Message}"); }
                    _phase = 10; _waitUntil = Time.time + 2.0f;
                    break;
                case 10:
                    Log($"after the repair: blocked '{Blocked()}', use button {UseLabel()}");
                    Snap(PlatValley);
                    _phase = 11; _waitUntil = Time.time + 0.6f;
                    break;
                case 11:
                    Ride(0);
                    _phase = 12;
                    break;
                case 12:
                    // unterwegs: Kill- und Meldesperre, dann Meeting
                    if (f.Running && e > 3.5f)
                    {
                        var d = Dummy(lp);
                        if (d != null)
                        {
                            // Logik der Sperre direkt (unabhaengig davon, ob die Umleitung auf TORs Methode noch lebt)
                            var p1 = MurderAttemptResult.PerformKill; GlacierGondolaKillCheckPatch.Postfix(d, lp, ref p1);
                            var p2 = MurderAttemptResult.PerformKill; GlacierGondolaKillCheckPatch.Postfix(lp, d, ref p2);
                            Log($"kill rule on the rider: {p1}, by the rider: {p2} (want SuppressKill both)");
                            if (p1 != MurderAttemptResult.SuppressKill || p2 != MurderAttemptResult.SuppressKill) Fail("kill rule does not protect the rider");
                            var r1 = Helpers.checkMuderAttempt(d, lp);
                            var r2 = Helpers.checkMuderAttempt(lp, d);
                            Log($"kill check on the rider: {r1} (want SuppressKill), by the rider: {r2} (want SuppressKill)");
                            if (r1 != MurderAttemptResult.SuppressKill || r2 != MurderAttemptResult.SuppressKill)
                            {
                                // Tiering kann die Harmony-Umleitung auf TOR-Methoden still verlieren (bekannter Plattformfehler,
                                // betrifft alle Postfixe dort). Neu aufbauen und erneut pruefen, um das von einem Logikfehler zu trennen.
                                try { new Harmony("daunknown.unknownscoldcase.gondola.diagheal").Patch(AccessTools.Method(typeof(Helpers), nameof(Helpers.checkMuderAttempt))); }
                                catch (Exception ex) { Log($"re-patch failed: {ex.Message}"); }
                                r1 = Helpers.checkMuderAttempt(d, lp);
                                r2 = Helpers.checkMuderAttempt(lp, d);
                                Log($"after rebuilding the detour: {r1}, {r2} (want SuppressKill both)");
                                if (r1 == MurderAttemptResult.SuppressKill && r2 == MurderAttemptResult.SuppressKill)
                                    Log("NOTE the detour on Helpers.checkMuderAttempt had been dropped (tiered compilation), the rule itself works");
                                else Fail("rider not protected from kills");
                            }
                        }
                        else Log("no dummy for the kill check");
                        try { lp.CmdReportDeadBody(null); } catch (Exception ex) { Log($"report: {ex.Message}"); }
                        _phase = 13; _waitUntil = Time.time + 1.0f;
                    }
                    break;
                case 13:
                    Log($"report while riding: meeting {(MeetingHud.Instance != null)} (want False), still running {f.Running}");
                    if (MeetingHud.Instance != null) Fail("rider could report");
                    Shot("meet_0_riding");
                    DiagAllowReport = true;                                // jetzt soll ein Meeting die Fahrt beenden
                    try { lp.CmdReportDeadBody(null); } catch (Exception ex) { Log($"meeting: {ex.Message}"); }
                    DiagAllowReport = false;
                    _phase = 14; _waitUntil = Time.time + 4f;
                    break;
                case 14:
                {
                    float d = Fast.Dist(lp.GetTruePosition(), PlatSummit);
                    Log($"meeting {(MeetingHud.Instance != null)}, running {f.Running} (want False), {d:F2} m from the summit platform, riderNow {RiderNow} (want 255)");
                    if (f.Running) Fail("ride survived the meeting");
                    Shot("meet_1_meeting");
                    try { if (MeetingHud.Instance != null) MeetingHud.Instance.RpcClose(); } catch (Exception ex) { Log($"close: {ex.Message}"); }
                    _phase = 15; _waitUntil = Time.time + 12f;
                    break;
                }
                case 15:
                {
                    Vector2 p = lp.GetTruePosition();
                    Log($"after the meeting: hud {(MeetingHud.Instance != null)}, at {p.x:F1},{p.y:F1}, canMove {lp.CanMove}, moveable {lp.moveable}, offset {HudManager.Instance.PlayerCam.Offset}");
                    if (p.y > MapTop || p.x < -MapSide || p.x > MapSide) Fail("rider stranded outside the map");
                    Shot("meet_2_after");
                    _phase = 16; _waitUntil = Time.time + 0.5f;
                    break;
                }
                case 16:
                    AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: all done (gondola)");
                    _phase = 17;
                    break;
            }
        }

        private void DuoTick(AtlasFerry f, PlayerControl lp)
        {
            bool host = AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;
            string who = host ? "host" : "client";
            bool meeting = MeetingHud.Instance != null || ExileController.Instance != null;
            var car = f.Car;
            Vector2 cp = car != null ? (Vector2)car.transform.position : Fast.Zero2;
            try { _k?.Tick(f, lp); } catch (Exception e) { if (Time.time - _lastLog > 2f) { _lastLog = Time.time; Log($"kill guard test tick: {e.Message}"); } }
            if (meeting)
            {
                if (!_sawMeeting)
                {
                    _sawMeeting = true;
                    Vector2 p = lp.GetTruePosition();
                    Log($"duo {who}: meeting began, ride running {f.Running} (want False), riderNow {RiderNow} (want 255), me at {p.x:F1},{p.y:F1}, " +
                        $"{Fast.Dist(p, PlatSummit):F2} m from summit platform, {Fast.Dist(p, PlatValley):F2} m from valley platform");
                    if (f.Running) Fail($"duo {who}: ride still running in the meeting");
                    _k?.MeetingBegan(f.Running, RiderNow, p);
                }
                if (_meetAt < 0f) _meetAt = Time.time;
                if (MeetingHud.Instance != null && Time.time - _meetAt > 3f) Shot($"duo_{who}_meeting");
                return;
            }
            // Host unterwegs (dabei ist CanMove aus): Verlauf loggen, auf der zweiten Fahrt das Meeting ausloesen
            if (host && (_phase == 2 || _phase == 4 || _phase == 22) && f.Running)
            {
                if (Time.time - _lastLog > 0.5f)
                {
                    _lastLog = Time.time;
                    Log($"duo host: t {f.Elapsed:F1} s, cabin {cp.x:F1},{cp.y:F1} shown {(car != null && car.enabled)}, gap {f.GapProgress:F2}, " +
                        $"me {lp.transform.position.x:F1},{lp.transform.position.y:F1}, riderNow {RiderNow}");
                    if (cp.y > 2f && cp.x < 0f) Shot($"duo_host_riding_{_phase}");
                }
                if (_phase == 4 && f.Elapsed > 9.5f && f.GapProgress < 0f)
                {
                    Log($"duo host: meeting while riding down at t {f.Elapsed:F1} s, cabin {cp.x:F1},{cp.y:F1}");
                    DiagAllowReport = true;
                    try { lp.CmdReportDeadBody(null); } catch (Exception ex) { Log($"meeting: {ex.Message}"); }
                    DiagAllowReport = false;
                    _phase = 5;
                }
                return;
            }
            if (!lp.CanMove) { _stable = -1f; return; }
            if (_stable < 0f) { _stable = Time.time; return; }
            float t = Time.time - _stable;
            if (_sawMeeting && _afterLogged)
            {
                if (Time.time < _waitUntil) return;
                if (host)
                {
                    // Kill- und Meldepruefung samt ganzer Fahrt (GlacierGondolaDiag.cs); ohne sie die alte zweite Fahrt
                    if (_phase == 20 && _k != null) { if (_k.TryStart()) _phase = 23; return; }
                    if (_phase == 20)
                    {
                        bool atSummit = Fast.Dist(lp.GetTruePosition(), PlatSummit) < Fast.Dist(lp.GetTruePosition(), PlatValley);
                        Snap(atSummit ? PlatSummit : PlatValley);
                        _postFrom = atSummit ? (byte)1 : (byte)0;
                        _phase = 21; _waitUntil = Time.time + 1.5f;
                    }
                    else if (_phase == 21) { Log($"duo host: second ride from {(_postFrom == 0 ? "valley" : "summit")}, use button {UseLabel()} (want 'RIDE')"); Ride(_postFrom); _phase = 22; }
                    else if (_phase == 22 && !f.Running && Time.time - _rideAt > 1f)
                    {
                        var dest = _postFrom == 0 ? PlatSummit : PlatValley;
                        Log($"duo host: second ride over, {Fast.Dist(lp.GetTruePosition(), dest):F2} m from the platform (want < 0.6), moveable {lp.moveable}");
                        _phase = 23;
                        AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: all done (gondola duo)");
                    }
                    return;
                }
                if (_phase == 30) { Snap(WatchSpot); _phase = 1; _clientPost = true; return; }
            }
            else if (_sawMeeting)
            {
                if (_afterLogged || t < 3f) return;
                _afterLogged = true;
                Vector2 p = lp.GetTruePosition();
                Vector2 off = Fast.Zero2;
                try { off = HudManager.Instance.PlayerCam.Offset; } catch { }
                Log($"duo {who}: after the meeting at {p.x:F1},{p.y:F1}, moveable {lp.moveable}, camera offset {off.x:F2},{off.y:F2} (want 0,0), " +
                    $"cabins at A and B: {(car != null ? car.transform.position.ToString() : "-")} / {(f.OtherCar != null ? f.OtherCar.transform.position.ToString() : "-")}");
                if (p.y > MapTop || p.x < -MapSide || p.x > MapSide || !lp.moveable) Fail($"duo {who}: stranded or frozen after the meeting");
                _k?.AfterMeeting(!(p.y > MapTop || p.x < -MapSide || p.x > MapSide || !lp.moveable) && off.sqrMagnitude < 0.0001f,
                                 $"at {p.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)},{p.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} " +
                                 $"moveable {lp.moveable} camera offset {off.magnitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}");
                Shot($"duo_{who}_after");
                // danach noch eine ganze Fahrt mit Zuschauer, damit die Luecke (Sprung des fremden Fahrgasts) sicher drankommt
                _phase = host ? 20 : 30; _waitUntil = Time.time + 2f;
                return;
            }
            if (host)
            {
                if (Time.time < _waitUntil) return;
                // vom Gipfel abwaerts: die Luecke kommt nach 1,5 bis 3,9 s, also sicher vor dem Meeting des Plans
                // ("report B" gut 10 s nach Rundenbeginn), das dann die Fahrt am Talseil trifft
                if (_phase == 0 && t > 0.5f) { Snap(PlatSummit); _phase = 1; _waitUntil = Time.time + 1.2f; return; }
                if (_phase == 1) { Log($"duo host: at the summit platform, use button {UseLabel()} (want 'RIDE')"); Ride(1); _phase = 2; return; }
                if (_phase == 2 && !f.Running && Time.time - _rideAt > 1f)
                {
                    Log($"duo host: first ride over before any meeting, {Fast.Dist(lp.GetTruePosition(), PlatValley):F2} m from the valley platform");
                    _phase = 3; _waitUntil = Time.time + 1.5f;
                    return;
                }
                // zweite Fahrt hinab, unterwegs (Talseil, im Blick des Clients) ein Meeting: die Fahrt muss auf allen
                // Clients enden und der Fahrgast sicher auf einem Bahnsteig stehen
                if (_phase == 3) { Log($"duo host: at the valley platform, use button {UseLabel()} (want 'RIDE')"); Ride(0); _phase = 4; return; }
                return;
            }
            if (_clientPost && _phase == 1 && f.Running) _clientSawPost = true;
            if (_clientPost && _clientSawPost && !f.Running && _phase == 1)
            {
                _phase = 2;
                Log("duo client: second ride over");
                AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: all done (gondola duo client)");
                return;
            }
            // Client: zum Zuschauen an den Serpentinenweg, dann jede Viertelsekunde, was er von der Fahrt sieht
            if (_phase == 0 && t > 0.3f) { Snap(WatchSpot); _phase = 1; return; }
            if (_phase == 1 && f.Running && Time.time - _lastLog > 0.25f)
            {
                _lastLog = Time.time;
                byte r = f.Rider;
                PlayerControl rp = null;
                foreach (var p in PlayerControl.AllPlayerControls) if (p != null && p.PlayerId == r) rp = p;
                string rider = "-";
                if (rp != null)
                {
                    Vector2 rpos = rp.GetTruePosition();
                    float inCab = Fast.Dist(rpos, cp + Fast.V2(0f, -0.78f));
                    rider = $"{rpos.x:F1},{rpos.y:F1} ({inCab:F2} m from the seat, scale {rp.transform.localScale.y:F2}, collider {(rp.Collider != null && rp.Collider.enabled)})";
                }
                Log($"duo client sees: t {f.Elapsed:F1} s, cabin {cp.x:F1},{cp.y:F1} shown {(car != null && car.enabled)}, other {(f.OtherCar != null ? f.OtherCar.transform.position.ToString() : "-")}, " +
                    $"gap {f.GapProgress:F2}, rider {r} at {rider}, riderNow {RiderNow}, use button {UseLabel()}");
                if (cp.x < 0f && cp.y > -3.2f && cp.y < 0.5f) Shot("duo_client_watch");
                if (cp.x < 0f && cp.y > 0.5f && cp.y < 1.2f) Shot("duo_client_watch2");
            }
        }

        /// <summary>Fotos einer Fahrt: Abfahrt, unterwegs, am Kartenrand, in den Wolken, Ankunft von oben.</summary>
        private void RideShots(AtlasFerry f, string dir, Vector2 cp, float e)
        {
            if (!f.Running || e < 0f) return;
            bool up = dir == "up";
            bool gap = f.GapProgress >= 0f;
            if (e > 0.7f) Shot($"{dir}_1_depart");
            if (up && !gap && cp.x < 0f && cp.y > 3.5f) Shot($"{dir}_2_midway");
            if (!up && !gap && cp.x < 0f && cp.y < 3.5f) Shot($"{dir}_2_midway");
            if (!gap && (up ? cp.x < 0f && cp.y > 13.2f : cp.x > 0f && cp.y > 14.2f)) Shot($"{dir}_3_edge");
            if (f.GapProgress > 0.45f && f.GapProgress < 0.7f) Shot($"{dir}_4_clouds");
            if (!gap && e > 2f && (up ? cp.x > 0f && cp.y < 14.6f : cp.x < 0f && cp.y < 13.5f)) Shot($"{dir}_5_arrive");
        }
    }
}

// ---------------------------------------------------------------------- Sperren fuer Fahrgaeste

/// <summary>Kein Kill auf oder durch einen Fahrgast (TORs Pruefstelle, wie Medic-Schild und Plaetzchen).</summary>
[HarmonyPatch(typeof(Helpers), nameof(Helpers.checkMuderAttempt))]
internal static class GlacierGondolaKillCheckPatch
{
    [HarmonyPriority(Priority.Last)]
    public static void Postfix([HarmonyArgument(0)] PlayerControl killer, [HarmonyArgument(1)] PlayerControl target, ref MurderAttemptResult __result)
    {
        try
        {
            if (GlacierGondola.Current == null || GlacierGondola.RiderNow == GlacierGondola.NoRider) return;
            if (killer != null && target != null && killer.PlayerId == target.PlayerId) return;
            if (GlacierGondola.Riding(killer) || GlacierGondola.Riding(target)) __result = MurderAttemptResult.SuppressKill;
        }
        catch { }
    }
}

/// <summary>Rueckfall am Kill-Knopf (die verwaltete Umleitung oben kann beim Tiering verloren gehen).</summary>
[HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
internal static class GlacierGondolaKillButtonPatch
{
    [HarmonyPriority(Priority.First)]
    public static void Prefix(KillButton __instance)
    {
        try
        {
            if (GlacierGondola.Current == null || GlacierGondola.RiderNow == GlacierGondola.NoRider || __instance == null) return;
            var target = __instance.currentTarget;
            if (target == null) return;
            if (GlacierGondola.Riding(PlayerControl.LocalPlayer) || GlacierGondola.Riding(target)) __instance.currentTarget = null;
        }
        catch { }
    }
}

/// <summary>Fahrgaeste melden nicht (Leiche und Notfall laufen beide hier durch).</summary>
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CmdReportDeadBody))]
internal static class GlacierGondolaReportPatch
{
    [HarmonyPriority(Priority.First)]
    public static bool Prefix(PlayerControl __instance)
    {
        try { if (!GlacierGondola.DiagAllowReport && GlacierGondola.Riding(__instance)) return false; }
        catch { }
        return true;
    }
}

[HarmonyPatch(typeof(ReportButton), nameof(ReportButton.DoClick))]
internal static class GlacierGondolaReportButtonPatch
{
    public static bool Prefix()
    {
        try { if (GlacierGondola.Riding(PlayerControl.LocalPlayer)) return false; }
        catch { }
        return true;
    }
}
