// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterBlackIce - patches of black ice on the floor of every map.
 *
 * Host option 2253 (off by default, a gameplay feature: everybody needs the mod), option 2254 sets how many. At the
 * start of every stretch of a round (round start, end of a meeting) the host spreads the patches over the map, in
 * front of task consoles, so people cross them on their way. On a patch you keep your momentum like on the Glacier
 * Lodge rink: the stick only slowly turns you, letting go you glide on until you leave the patch. A patch is only a
 * pale sheen on the floor and lies in the dark like everything else on the floor, so you see it only inside your
 * vision. Chases get messy: whoever runs over the ice cannot stop or turn, the killer neither.
 *
 * Furniture, walls and consoles are painted into the floor picture on most maps (on The Skeld they are one sprite), so
 * no draw order can put the ice under them. Instead every client photographs the map under each patch (without players
 * and shadows) and keeps the sheen only where the floor goes on: flooded from spots one can stand on, stopped by the
 * outlines everything in this game is drawn with. Only the picture is cut, the sliding area stays the whole ellipse.
 *
 * The host decides where (module 246):
 *     Sub 39 place [count] then count x [x][y][rx][ry]   these patches lie on the map now (count 0 = none)
 * Clients only take this from the host. Sliding is local (every client moves only its own player), the others see it
 * through the normal position updates. With every meeting the patches thaw on every screen; afterwards the host
 * places new ones.
 */

using System;
using System.Collections.Generic;
using HarmonyLib;
using Hazel;
using TheOtherRoles;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterBlackIce {
        internal const byte SubPlace = 39;
        private const float FirstDelay = 2f, MinApart = 5f;
        /// <summary>Acceleration along the stick (units/s^2 at walking speed 2.5), drag (1/s), top speed as a multiple of
        /// walking. A little rougher than the rink: the patches are small.</summary>
        private const float Accel = 2.6f, Drag = 0.25f, TopSpeed = 1.25f;

        public static CustomOption Patches, Count;

        internal struct Patch { public Vector2 C; public float Rx, Ry; }
        private static readonly List<Patch> patches = new();
        private static readonly List<GameObject> views = new();
        private static readonly List<Sprite> sheets = new();

        // host
        private static float canMoveSince = -1f;
        private static bool placedThisStretch;
        private static readonly System.Random rnd = new();

        // own player on the ice
        private static bool on;
        private static Vector2 v;

        // self test
        internal static bool DiagNoHost;
        internal static float DiagPush, DiagPushY;
        /// <summary>Self test: exactly these patches, without the fitting.</summary>
        internal static void DiagPlace(List<Patch> list) { placedThisStretch = true; Place(list); }
        internal static int Placed => patches.Count;
        internal static IReadOnlyList<Patch> All => patches;
        internal static bool OnNow => on;
        internal static Vector2 Speed => v;

        internal static void CreateOptions() {
            var g = CustomOption.CustomOptionType.General;
            Patches = CustomOption.Create(2253, g, "Black Ice Patches", false);
            Count = CustomOption.Create(2254, g, "Number Of Ice Patches", 4f, 2f, 8f, 1f, Patches);
            ColdCaseHandshake.Subs[SubPlace] = OnPlace;
            ColdCaseHandshake.AddFeature("Black Ice Patches", () => Patches);
        }

        private static bool Wanted() => WinterExtras.On(Patches, false) && ColdCaseHandshake.HostHasColdCase();
        private static bool AmHost() { try { return WinterExtras.FreePlay() || (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost); } catch { return false; } }
        private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo("[ColdCase/Extras] black ice: " + s);

        internal static bool OnIce(Vector2 p) {
            for (int i = 0; i < patches.Count; i++) {
                var q = patches[i];
                float dx = (p.x - q.C.x) / q.Rx, dy = (p.y - q.C.y) / q.Ry;
                if (dx * dx + dy * dy <= 1f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- tick
        internal static void Tick(float dt) {
            if (!ColdCaseFrame.InRound) {
                if (patches.Count > 0 || canMoveSince >= 0f) { Thaw(); canMoveSince = -1f; placedThisStretch = false; }
                return;
            }
            if (ColdCaseFrame.Meeting) {
                if (patches.Count > 0) Thaw();
                canMoveSince = -1f;
                placedThisStretch = false;
                return;
            }
            DrawNext();
            if ((ColdCaseFrame.AmHost || ColdCaseFrame.FreePlay) && !DiagNoHost) HostTick();
        }

        private static void HostTick() {
            if (!Wanted()) {
                if (patches.Count > 0) { Thaw(); Send(new List<Patch>()); Log("thawed (option off)"); }
                canMoveSince = -1f;
                placedThisStretch = false;
                return;
            }
            if (canMoveSince < 0f) {
                var lp = ColdCaseFrame.Me;
                if (lp is null || !lp.CanMove) return;
                canMoveSince = Time.time;
            }
            if (placedThisStretch || Time.time - canMoveSince < FirstDelay) return;
            HostPlace();
        }

        /// <summary>Host: spread the patches over the map, in front of task consoles, apart from each other.</summary>
        internal static void HostPlace() {
            int n = Mathf.Clamp(Mathf.RoundToInt(WinterExtras.Num(Count, 4f)), 1, 12);
            var cands = new List<Vector2>();
            try {
                foreach (var c in ShipStatus.Instance.AllConsoles) {
                    if (c == null) continue;
                    Vector2 p = c.transform.position;
                    if (Mathf.Abs(p.x) > 200f || Mathf.Abs(p.y) > 200f) continue;       // parked far outside (unused consoles)
                    cands.Add(OntoFloor(p));
                }
            } catch { }
            var list = new List<Patch>();
            for (int tries = 0; tries < 200 && list.Count < n && cands.Count > 0; tries++) {
                // (the fitting below drops a few; picking from all consoles keeps the count)
                int k = rnd.Next(cands.Count);
                var at = cands[k];
                cands.RemoveAt(k);
                bool near = false;
                foreach (var q in list) if (Fast.Dist(q.C, at) < MinApart) { near = true; break; }
                if (near || !Enclosed(at)) continue;
                float rx = 1.4f + (float)rnd.NextDouble() * 0.8f;
                if (Fit(new Patch { C = at, Rx = rx, Ry = rx * (0.55f + (float)rnd.NextDouble() * 0.15f) }, out var f)) list.Add(f);
            }
            HostPlace(list);
        }

        internal static void HostPlace(List<Patch> want) {
            // the furniture and walls are painted into the floor picture on most maps: a patch must not reach over them,
            // so each one is shrunk until its rim lies on free, reachable floor (or dropped)
            var list = new List<Patch>();
            foreach (var q in want) if (Fit(q, out var f)) list.Add(f);
            placedThisStretch = true;
            Log($"places {list.Count} patches");
            Place(list);
            Send(list);
        }

        internal static int Shrunk, Dropped;

        private static bool Fit(Patch q, out Patch fitted) {
            int mask = Constants.ShipAndObjectsMask;
            fitted = q;
            foreach (float k in new[] { 1f, 0.85f, 0.7f, 0.58f, 0.48f }) {
                if (q.Rx * k < 0.7f) break;                               // too small to matter: drop it
                bool free = true;
                for (int i = 0; i < 16 && free; i++) {
                    float a = i * Mathf.PI * 2f / 16f;
                    var rim = q.C + Fast.V2(Mathf.Cos(a) * q.Rx * k, Mathf.Sin(a) * q.Ry * k);
                    // colliders sit at the foot of the painted walls and furniture, the pictures reach further: keep some
                    // room around every rim point, and on the upper half also above it (walls are painted upwards)
                    try {
                        if (WinterCookies.Blocked(rim, 0.12f, mask) || Crosses(q.C, rim, mask)) free = false;
                        else if (rim.y > q.C.y && Crosses(q.C, rim + Fast.V2(0f, 0.8f), mask)) free = false;
                    } catch { free = false; }
                }
                if (!free) continue;
                if (k < 1f) Shrunk++;
                fitted = new Patch { C = q.C, Rx = q.Rx * k, Ry = q.Ry * k };
                return true;
            }
            Dropped++;
            return false;
        }

        // Consoles sit on walls: move the spot a step out onto free floor (as the mistletoe does)
        private static Vector2 OntoFloor(Vector2 p) {
            int mask = Constants.ShipAndObjectsMask;
            foreach (float d in new[] { 1.8f, 1.4f, 1.1f }) {     // a bit into the room: more free floor around the patch
                for (int i = 0; i < 8; i++) {
                    float a = (270f + i * 45f) * Mathf.Deg2Rad;
                    var cand = p + Fast.V2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    try { if (!WinterCookies.Blocked(cand, 0.3f, mask) && !Crosses(p, cand, mask)) return cand; } catch { return p; }
                }
            }
            return p;
        }

        // A console on an outer wall can be stepped "onto floor" that lies outside the map (ice over the hull and the
        // guns): from there at least one way leads into the void without ever meeting a wall
        private static bool Enclosed(Vector2 p) {
            int mask = Constants.ShipAndObjectsMask;
            try {
                return Crosses(p, p + Fast.V2(80f, 0f), mask) && Crosses(p, p + Fast.V2(-80f, 0f), mask)
                    && Crosses(p, p + Fast.V2(0f, 80f), mask) && Crosses(p, p + Fast.V2(0f, -80f), mask);
            } catch { return true; }
        }

        /// <summary>Self test: which spots in front of consoles count as outside the map, with a picture of each (red dot).</summary>
        internal static string DiagOutside(string map) {
            var sb = new System.Text.StringBuilder();
            var bad = new List<Vector2>();
            int all = 0;
            foreach (var c in ShipStatus.Instance.AllConsoles) {
                if (c == null) continue;
                Vector2 p = c.transform.position;
                if (Mathf.Abs(p.x) > 200f || Mathf.Abs(p.y) > 200f) continue;
                var at = OntoFloor(p);
                all++;
                if (Enclosed(at)) continue;
                bad.Add(at);
                sb.Append(FormattableString.Invariant($" ({at.x:F1},{at.y:F1})"));
            }
            const int w = 420, h = 280, cols = 4;
            if (bad.Count > 0) {
                int rows = (bad.Count + cols - 1) / cols, W = w * cols, H = h * rows;
                var sheet = new Color32[W * H];
                for (int i = 0; i < sheet.Length; i++) sheet[i] = Fast.C32(255, 255, 255, 255);
                for (int n = 0; n < bad.Count; n++) {
                    var px = Photo(bad[n], w, h);
                    int ox = n % cols * w, oy = (rows - 1 - n / cols) * h;
                    for (int y = 0; y < h - 2; y++)
                        for (int x = 0; x < w - 2; x++) {
                            var col = px[y * w + x];
                            if (Mathf.Abs(x - w / 2) < 6 && Mathf.Abs(y - h / 2) < 6) col = Fast.C32(255, 0, 0, 255);
                            sheet[(oy + y) * W + ox + x] = Fast.C32(col.r, col.g, col.b, 255);
                        }
                }
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                Fast.Pixels(tex, sheet);
                tex.Apply(false);
                var dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "UCShots", "coldcase");
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"outside_{map}.png"), ImageConversion.EncodeToPNG(tex));
                UnityEngine.Object.Destroy(tex);
            }
            return $"{bad.Count} of {all} outside:{sb}";
        }

        private static bool Crosses(Vector2 a, Vector2 b, int mask) {
            foreach (var h in Physics2D.LinecastAll(a, b, mask)) if (h.collider != null && !h.collider.isTrigger) return true;
            return false;
        }

        private static void Send(List<Patch> list) {
            if (WinterExtras.FreePlay()) return;
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null) return;
            try {
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write(SubPlace);
                w.Write((byte)list.Count);
                foreach (var q in list) { w.Write(q.C.x); w.Write(q.C.y); w.Write(q.Rx); w.Write(q.Ry); }
                ac.FinishRpcImmediately(w);
            } catch (Exception e) { WinterExtras.LogOnce("black ice send", e); }
        }

        private static void OnPlace(MessageReader r, PlayerControl sender) {
            int n = r.ReadByte();
            var list = new List<Patch>();
            for (int i = 0; i < n; i++) {
                float x = r.ReadSingle(), y = r.ReadSingle(), rx = r.ReadSingle(), ry = r.ReadSingle();
                if (float.IsNaN(x + y + rx + ry) || float.IsInfinity(x + y + rx + ry)) return;
                list.Add(new Patch { C = Fast.V2(x, y), Rx = Mathf.Clamp(rx, 0.3f, 4f), Ry = Mathf.Clamp(ry, 0.3f, 4f) });
            }
            if (!UCRpc.RequireHost("black ice place")) return;
            if (!WinterExtras.InRound() || MeetingHud.Instance != null) return;
            Place(list);
        }

        // ---------------------------------------------------------------- every client
        // The ice is slippery at once; the pictures follow one after the other (DrawNext).
        private static void Place(List<Patch> list) {
            Thaw();
            patches.AddRange(list);
        }

        /// <summary>One piece of work per frame until every patch has its picture: first the photo of the floor, in the next
        /// frame the drawing. All of them in one frame made a visible hitch (D16, 2026-12-26).</summary>
        private static void DrawNext() {
            if (views.Count >= patches.Count) return;
            var q = patches[views.Count];
            GameObject go = null;
            try {
                if (floorPhoto == null) { SheetSize(q, out int w, out int h); floorPhoto = Photo(q.C, w, h); return; }
                var sheet = Sheet(q, floorPhoto);
                sheets.Add(sheet);
                go = new GameObject("ColdCase_BlackIce") { layer = 8 };
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags |= HideFlags.HideAndDontSave;
                go.AddComponent<SpriteRenderer>().sprite = sheet;
                go.transform.position = Fast.V3(q.C.x, q.C.y, LieZ(q));
            } catch (Exception e) { WinterExtras.LogOnce("black ice picture", e); }
            floorPhoto = null;
            views.Add(go);                                    // also a failed one: the next patch is due
        }

        private static Color32[] floorPhoto;                  // of the patch that is drawn next

        /// <summary>Behind everybody who can stand on the patch (players sit at y / 1000), in front of the floor.
        /// Furniture that is a picture of its own lies in front too, and is cut out of the sheen anyway.</summary>
        internal static float LieZ(Patch q) => (q.C.y + q.Ry) / 1000f + 0.02f;

        internal static string DiagDump(Vector2 c) {
            var sb = new System.Text.StringBuilder();
            try {
                foreach (var sr in ShipStatus.Instance.GetComponentsInChildren<SpriteRenderer>(false)) {
                    if (sr == null || !sr.enabled || sr.sprite == null) continue;
                    var b = sr.bounds;
                    if (c.x < b.min.x || c.x > b.max.x || c.y < b.min.y || c.y > b.max.y) continue;
                    sb.Append(FormattableString.Invariant($" [{sr.name} z {sr.transform.position.z:F4} layer {sr.sortingLayerName} order {sr.sortingOrder}]"));
                }
            } catch (Exception e) { sb.Append(" dump failed " + e.Message); }
            return sb.ToString();
        }

        private static void Thaw() {
            patches.Clear();
            floorPhoto = null;
            foreach (var go in views) if (go != null) UnityEngine.Object.Destroy(go);
            views.Clear();
            foreach (var s in sheets) {
                if (s == null) continue;
                if (s.texture != null) UnityEngine.Object.Destroy(s.texture);
                UnityEngine.Object.Destroy(s);
            }
            sheets.Clear();
            on = false;
        }

        /// <summary>PlayerPhysics.FixedUpdate of the own player, after the other speed patches: body.velocity is the
        /// wanted walking velocity from the stick (with all factors); on the ice it becomes the gliding velocity.</summary>
        private static void Step(PlayerPhysics ph) {
            var pc = ph.myPlayer;
            var body = ph.body;
            if (!Fast.Alive(pc) || !Fast.Alive(body)) { on = false; return; }
            Vector2 pos = pc.GetTruePosition();
            if (!OnIce(pos)) { on = false; return; }
            var data = pc.Data;
            if (!Fast.Alive(data) || data.IsDead || !pc.CanMove || pc.inVent) { on = false; return; }
            // the rink on Glacier Lodge has its own rule
            try { if (GlacierIceWorld.Current != null && GlacierIceWorld.Current.OnIce(pos)) { on = false; return; } } catch { }
            float dt = Time.fixedDeltaTime;
            Vector2 want = body.velocity;
            if (!on) { on = true; v = want; }
            float walk = Mathf.Max(0.5f, ph.TrueSpeed);
            float top = TopSpeed * Mathf.Max(walk, want.magnitude);
            if (want.sqrMagnitude > 0.0004f) v += want.normalized * (Accel * walk / 2.5f) * dt;
            v *= Mathf.Exp(-Drag * dt);
            if (v.magnitude > top) v = v.normalized * top;
            if (v.sqrMagnitude < 0.0025f && want.sqrMagnitude < 0.0004f) v = Fast.Zero2;
            body.velocity = v;
        }

        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.FixedUpdate))]
        static class SlidePatch {
            [HarmonyPriority(Priority.Last)]
            public static void Postfix(PlayerPhysics __instance) {
                try {
                    bool push = DiagPush != 0f || DiagPushY != 0f;
                    if (patches.Count == 0 && !push) { on = false; return; }
                    if (!Fast.Alive(__instance) || !__instance.AmOwner) return;
                    if (push && __instance.body != null)
                        __instance.body.velocity = Fast.V2(DiagPush, DiagPushY) * __instance.TrueSpeed;
                    if (patches.Count == 0) { on = false; return; }
                    Step(__instance);
                } catch { }
            }
        }

        // ---------------------------------------------------------------- only the floor
        private const float Ppu = 70f;
        /// <summary>Largest colour step between two neighbouring floor pixels, and from the floor's own colour.</summary>
        private const int MaxStep = 14, MaxOff = 48;

        /// <summary>The map as painted under this spot, rows from the bottom: no interface, players or shadows.</summary>
        private static Color32[] Photo(Vector2 c, int w, int h) {
            var go = new GameObject("ColdCase_IceCamera");
            var before = RenderTexture.active;
            RenderTexture rt = null;
            Texture2D tex = null;
            try {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = h / Ppu / 2f;
                cam.aspect = w / (float)h;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 200f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.allowMSAA = false;
                cam.allowHDR = false;
                // layers left out: UI 5, players 8, shadows 10, ghosts 14, UI colliders 15, map 16
                cam.cullingMask = ~((1 << 5) | (1 << 8) | (1 << 10) | (1 << 14) | (1 << 15) | (1 << 16));
                go.transform.position = Fast.V3(c.x, c.y, -50f);
                rt = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false);
                Color32[] px = tex.GetPixels32();               // one block copy instead of one interop read per pixel
                return px;
            } finally {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.Destroy(tex);
                UnityEngine.Object.Destroy(go);
            }
        }

        private static int Apart(Color32 a, Color32 b) => Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));

        /// <summary>1 where the patch may show (floor), 0 over furniture and walls, one value per pixel.</summary>
        private static float[] FloorMask(Patch q, Color32[] px, int w, int h) {
            // spots to flood from: free to stand on, and nothing solid just below (walls and furniture are painted
            // upwards from their colliders)
            int mask = Constants.ShipAndObjectsMask;
            var spots = new List<int>();
            for (float dy = -q.Ry; dy <= q.Ry; dy += 0.15f)
                for (float dx = -q.Rx; dx <= q.Rx; dx += 0.15f) {
                    if (dx * dx / (q.Rx * q.Rx) + dy * dy / (q.Ry * q.Ry) > 1f) continue;
                    var at = q.C + Fast.V2(dx, dy);
                    if (WinterCookies.Blocked(at, 0.15f, mask) || Crosses(at, at + Fast.V2(0f, -0.8f), mask)) continue;
                    int i = Mathf.Clamp((int)(dx * Ppu + w * 0.5f), 0, w - 1), j = Mathf.Clamp((int)(dy * Ppu + h * 0.5f), 0, h - 1);
                    spots.Add(j * w + i);
                }
            var floor = new bool[w * h];
            if (spots.Count > 0) {
                // the floor's colour: the middle value of all those spots
                var r = new List<int>(); var g = new List<int>(); var b = new List<int>();
                foreach (int k in spots) { r.Add(px[k].r); g.Add(px[k].g); b.Add(px[k].b); }
                r.Sort(); g.Sort(); b.Sort();
                var own = Fast.C32((byte)r[r.Count / 2], (byte)g[g.Count / 2], (byte)b[b.Count / 2], 255);
                var open = new Stack<int>();
                foreach (int k in spots) if (!floor[k] && Apart(px[k], own) <= MaxOff) { floor[k] = true; open.Push(k); }
                void Visit(int from, int to) {
                    if (floor[to] || Apart(px[to], px[from]) > MaxStep || Apart(px[to], own) > MaxOff) return;
                    floor[to] = true;
                    open.Push(to);
                }
                while (open.Count > 0) {
                    int k = open.Pop(), x = k % w, y = k / w;
                    if (x > 0) Visit(k, k - 1);
                    if (x < w - 1) Visit(k, k + 1);
                    if (y > 0) Visit(k, k - w);
                    if (y < h - 1) Visit(k, k + w);
                }
            }
            // close seams and specks in the floor (grow, then shrink), one pixel more for the soft edge of the outlines
            floor = Grow(Grow(Grow(floor, w, h, true, 3), w, h, false, 3), w, h, true, 1);
            var k2 = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) {
                    int sum = 0, n = 0;
                    for (int v = Math.Max(0, y - 1); v <= Math.Min(h - 1, y + 1); v++)
                        for (int u = Math.Max(0, x - 1); u <= Math.Min(w - 1, x + 1); u++) { n++; if (floor[v * w + u]) sum++; }
                    k2[y * w + x] = sum / (float)n;
                }
            return k2;
        }

        /// <summary>Grows (or shrinks) the area by steps pixels.</summary>
        private static bool[] Grow(bool[] a, int w, int h, bool grow, int steps) {
            for (int s = 0; s < steps; s++) {
                var o = (bool[])a.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) {
                        int k = y * w + x;
                        if (a[k] == grow) continue;
                        if ((x > 0 && a[k - 1] == grow) || (x < w - 1 && a[k + 1] == grow) || (y > 0 && a[k - w] == grow) || (y < h - 1 && a[k + w] == grow)) o[k] = grow;
                    }
                a = o;
            }
            return a;
        }

        // ---------------------------------------------------------------- picture (drawn per patch, in its own size)
        private const float ArtAlpha = 0.6f;
        private static Color32[] artPx;
        private static int artW, artH;
        private static bool artTried;

        /// <summary>Pixels of the drawn puddle, read once; null while the picture package is not there.</summary>
        private static Color32[] Art(out int w, out int h) {
            if (artPx == null && !artTried) {
                artPx = WinterArt.Pixels("black_ice.png", out artW, out artH);
                artTried = artPx != null || WinterArt.Ready;
            }
            w = artW; h = artH;
            return artPx;
        }

        private static void SheetSize(Patch q, out int w, out int h) {
            w = Mathf.CeilToInt(2.1f * q.Rx * Ppu);
            h = Mathf.CeilToInt(2.1f * q.Ry * Ppu);
        }

        private static Sprite Sheet(Patch q, Color32[] photo) {
            SheetSize(q, out int w, out int h);
            var c = new WinterCanvas((w - 0.5f) / Ppu, (h - 0.5f) / Ppu, Ppu, w * 0.5f / Ppu, h * 0.5f / Ppu);
            float rx = q.Rx, ry = q.Ry;
            // the drawn puddle (extras_art), stretched to this patch and thin enough that the floor shows through
            var art = Art(out int aw, out int ah);
            if (art != null) c.Blit(art, aw, ah, ArtAlpha);
            // the shapes are those of a round patch, stretched to this one (only without the picture)
            void Fill(Func<float, float, float> sdf, Color color, float soft) { if (art == null) c.Fill((x, y) => sdf(x / rx, y / ry), color, soft); }
            // the sheen: pale blue, thicker towards the middle, with a frosty rim
            Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 1f), Fast.Rgba(0.70f, 0.86f, 1f, 0.42f), 0.12f);
            Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.72f), Fast.Rgba(0.80f, 0.92f, 1f, 0.22f), 0.3f);
            Fill((x, y) => Mathf.Abs(WinterCanvas.Circle(x, y, 0f, 0f, 0.96f)) - 0.03f, Fast.Rgba(0.93f, 0.98f, 1f, 0.55f), 0.04f);
            // glossy streaks
            Fill((x, y) => WinterCanvas.Capsule(x, y, -0.55f, 0.15f, -0.1f, 0.5f, 0.05f), Fast.Rgba(1f, 1f, 1f, 0.55f), 0.05f);
            Fill((x, y) => WinterCanvas.Capsule(x, y, -0.35f, -0.05f, -0.15f, 0.12f, 0.035f), Fast.Rgba(1f, 1f, 1f, 0.45f), 0.04f);
            Fill((x, y) => WinterCanvas.Capsule(x, y, 0.25f, -0.45f, 0.6f, -0.2f, 0.03f), Fast.Rgba(1f, 1f, 1f, 0.35f), 0.04f);
            // a few hairline cracks
            var crack = Fast.Rgba(0.55f, 0.72f, 0.9f, 0.5f);
            Fill((x, y) => Mathf.Min(WinterCanvas.Capsule(x, y, 0.1f, 0.05f, 0.45f, 0.3f, 0.008f), WinterCanvas.Capsule(x, y, 0.45f, 0.3f, 0.62f, 0.22f, 0.008f)), crack, 0.01f);
            Fill((x, y) => WinterCanvas.Capsule(x, y, 0.1f, 0.05f, 0.2f, -0.25f, 0.008f), crack, 0.01f);
            try {
                var floor = FloorMask(q, photo, w, h);
                c.Mask(floor);
                if (WinterExtrasDiag.On) DiagSave(q, photo, floor, w, h);
            } catch (Exception e) { WinterExtras.LogOnce("black ice floor", e); }      // the whole ellipse then
            return c.ToSprite("cc_black_ice");
        }

        /// <summary>Self test: what the camera saw and what was kept as floor, side by side.</summary>
        private static void DiagSave(Patch q, Color32[] photo, float[] floor, int w, int h) {
            var tex = new Texture2D(w * 2, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * 2 * h];
            float inside = 0f; int all = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) {
                    var p = photo[y * w + x];
                    float k = floor[y * w + x];
                    px[y * w * 2 + x] = Fast.C32(p.r, p.g, p.b, 255);
                    px[y * w * 2 + w + x] = Fast.C32((byte)(p.r * k + 255f * (1f - k)), (byte)(p.g * k), (byte)(p.b * k + 255f * (1f - k)), 255);
                    float dx = (x + 0.5f - w * 0.5f) / Ppu / q.Rx, dy = (y + 0.5f - h * 0.5f) / Ppu / q.Ry;
                    if (dx * dx + dy * dy <= 1f) { inside += k; all++; }
                }
            Fast.Pixels(tex, px);
            tex.Apply(false);
            var dir = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "UCShots", "coldcase");
            System.IO.Directory.CreateDirectory(dir);
            var name = FormattableString.Invariant($"mask_{q.C.x:F1}_{q.C.y:F1}");
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), ImageConversion.EncodeToPNG(tex));
            UnityEngine.Object.Destroy(tex);
            Log(FormattableString.Invariant($"{name}: floor {inside / Mathf.Max(1, all):F2} of the ellipse, z {LieZ(q):F4}"));
        }
    }
}
