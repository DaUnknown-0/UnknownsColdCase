// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterSnowballs - a snowball fight in the lobby (user picked the idea on 2026-12-04). Pure fun, no effect on a round:
 * it only exists while the lobby is open.
 *
 *   - Right mouse button throws a snowball from your crewmate to the mouse position (at most Range away, one every
 *     Cooldown seconds). Right, not left: the left button walks when mouse movement is on.
 *   - The throw goes to everyone (module 246 Sub 10: target x, y as floats; the thrower is the sender of the message,
 *     never a field in it). Every client flies the ball itself and decides the hit itself: the ball flies in an arc,
 *     so it only hits where it is low, at the start and at the end. Positions differ a little between clients, a hit
 *     may show on one screen and miss on another. Nothing depends on it.
 *   - A hit bursts into snow and leaves a small lump of snow on the crewmate for a few seconds. The body colours stay
 *     as they are (user 2026-12-09: no more colouring, only a small part).
 *
 * Sounds (feedback 18.12.2026, host option 2239 "Snowball Sounds", on by default): a throw sound when a ball leaves the
 * hand and a random "ouch" when it hits a crewmate, quieter with distance from your own crewmate. Recorded voices from
 * the lobby clip, packed as WAV in extras_art.hwp (asset repo), loaded once the package is ready.
 *
 * Receivers limit what one sender may have in the air, so a modified client cannot flood the lobby with sprites.
 *
 * Inside a round the same snowballs serve two effects of the Christmas Cookies (Cookies/WinterCookiesWinter.cs):
 * Snowball Pocket (three throws, a hit slows) and Avalanche (snowballs fall on the eater). There a throw is only
 * taken from somebody who has snowballs left in his pocket.
 */

using System;
using System.Collections.Generic;
using Hazel;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterSnowballs {
        internal const byte SubThrow = 10;
        private const float Range = 7f, Cooldown = 0.55f, Speed = 8.5f, HitRadius = 0.42f, WhiteTime = 3f;
        private const int MaxPerThrower = 4;

        private sealed class Ball {
            public byte Thrower;
            public Vector2 From, To;
            public float Age, Life, Arc;
            public Transform Root, Pic, Shadow;
            public SpriteRenderer ShadowSr;
        }

        private sealed class Bit { public Transform T; public SpriteRenderer Sr; public Vector2 Vel; public float Age, Life, Size; public bool Flat, Drift; public Color Tint = Color.white; }

        // a snowball that falls straight down onto a player (the cookies' Avalanche)
        private sealed class Drop { public byte Target; public float Age, Life, White; public Transform Root, Pic, Shadow; }

        // the lump of snow that sticks to a player who was hit
        private sealed class Lump { public float Until; public bool Big; public Transform T; public SpriteRenderer Sr; }

        private static readonly List<Ball> balls = new();
        private static readonly List<Bit> bits = new();
        private static readonly List<Drop> drops = new();
        private static bool roundNow;                                          // this frame runs for the cookies, inside a round
        private static readonly Dictionary<byte, Lump> white = new();         // player id -> the snow sticking to him
        private static readonly List<byte> done = new();
        private static float nextThrow;
        private static bool hinted;
        private static Sprite ballSprite, shadowSprite, puffSprite, splatSprite;
        private static bool ballDrawn, splatDrawn;

        /// <summary>Self test: behave as if the lobby were open (the freeplay has none).</summary>
        internal static bool DiagForce;
        internal static int Thrown { get; private set; }
        internal static int Hits { get; private set; }

        private static bool Active() =>
            WinterExtras.On(WinterExtras.LobbySnowballs, true)
            && (DiagForce ? PlayerControl.LocalPlayer != null : WinterExtras.InLobby() && ColdCaseHandshake.HostHasColdCase());

        internal static void Boot() => ColdCaseHandshake.Subs[SubThrow] = OnThrow;

        internal static void Tick(float dt) {
            bool lobby = WinterExtras.On(WinterExtras.LobbySnowballs, true) && (DiagForce ? ColdCaseFrame.Me is not null : ColdCaseFrame.InLobby && ColdCaseFrame.HostHasMod);
            roundNow = !lobby && ColdCaseFrame.InRound && !ColdCaseFrame.Meeting && WinterCookies.Running();
            if (!lobby && !roundNow) {
                if (balls.Count > 0 || bits.Count > 0 || white.Count > 0 || drops.Count > 0) Clear();
                return;
            }
            var lp = ColdCaseFrame.Me;
            if (lobby && !hinted && !DiagForce) {
                hinted = true;
                try { HudManager.Instance.Notifier.AddDisconnectMessage(De() ? "Schneeballschlacht: Rechtsklick wirft einen Schneeball." : "Snowball fight: right-click throws a snowball."); } catch { }
            }
            try {
                if (Input.GetMouseButtonDown(1) && ColdCaseFrame.Now >= nextThrow && CanThrow(lp)) {
                    var cam = Camera.main;
                    if (cam != null) {
                        Vector2 target = cam.ScreenToWorldPoint(Input.mousePosition);
                        if (lobby) ThrowLocal(lp, target); else ThrowInRound(lp, target);
                    }
                }
            } catch (Exception e) { WinterExtras.LogOnce("snowball input", e); }
            Fly(dt);
            Whiten();
        }

        // Inside a round the snowballs belong to the Christmas Cookies (Snowball Pocket, Avalanche).
        private static bool RoundMode() {
            try { return WinterCookies.Running() && WinterCookies.InRound() && !WinterCookies.InMeeting(); } catch { return false; }
        }

        /// <summary>A throw out of the cookies' Snowball Pocket: takes one of its snowballs.</summary>
        internal static bool ThrowInRound(PlayerControl lp, Vector2 target) {
            if (!CookieWinter.CanThrow(lp)) return false;
            if (Fast.Dist((Vector2)lp.transform.position + Fast.V2(0f, 0.15f), target) < 0.3f) return false;   // no throw, no snowball lost
            ThrowLocal(lp, target);
            CookieWinter.UseCharge(lp.PlayerId);
            return true;
        }

        private static bool De() { try { return UCLocalization.ActiveCode == "german"; } catch { return false; } }

        private static bool CanThrow(PlayerControl lp) {
            try {
                if (lp == null || lp.Data == null) return false;
                if (Minigame.Instance != null) return false;
                var hud = HudManager.Instance;
                if (hud != null && hud.Chat != null && hud.Chat.IsOpenOrOpening) return false;
                if (GameSettingMenu.Instance != null || PlayerCustomizationMenu.Instance != null) return false;
                return true;
            } catch { return false; }
        }

        /// <summary>Throw of the local player: fly it here and tell the others.</summary>
        internal static void ThrowLocal(PlayerControl lp, Vector2 target) {
            nextThrow = Time.time + Cooldown;
            Spawn(lp, target);
            if (WinterExtras.FreePlay()) return;
            try {
                var ac = AmongUsClient.Instance;
                if (ac == null) return;
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write(SubThrow);
                w.Write(target.x); w.Write(target.y);
                ac.FinishRpcImmediately(w);
            } catch (Exception e) { WinterExtras.LogOnce("snowball send", e); }
        }

        private static void OnThrow(MessageReader r, PlayerControl sender) {
            float x = r.ReadSingle(), y = r.ReadSingle();
            if (sender == null) return;
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) return;
            if (Active()) { Spawn(sender, new Vector2(x, y)); return; }
            // in a round only somebody with a Snowball Pocket throws, and only as often as it has snowballs
            if (RoundMode() && CookieWinter.UseCharge(sender.PlayerId)) Spawn(sender, new Vector2(x, y));
        }

        private static void Spawn(PlayerControl thrower, Vector2 target) {
            if (thrower == null) return;
            int own = 0;
            foreach (var b in balls) if (b.Thrower == thrower.PlayerId) own++;
            if (own >= MaxPerThrower) return;
            Vector2 from = (Vector2)thrower.transform.position + new Vector2(0f, 0.15f);
            Vector2 d = target - from;
            float dist = d.magnitude;
            if (dist < 0.3f) return;
            if (dist > Range) { d = d / dist * Range; dist = Range; }
            var ball = new Ball { Thrower = thrower.PlayerId, From = from, To = from + d, Life = Mathf.Clamp(dist / Speed, 0.25f, 0.95f), Arc = 0.45f + 0.13f * dist };
            var root = new GameObject("ColdCase_Snowball") { layer = 11 };
            ball.Root = root.transform;
            ball.Shadow = Spr(ball.Root, Art.Shadow(), new Color(0f, 0f, 0f, 0.3f), out ball.ShadowSr).transform;
            ball.Pic = Spr(ball.Root, Art.Ball(), Color.white, out _).transform;
            balls.Add(ball);
            Thrown++;
            Sfx.Throw(from);
            Place(ball);
        }

        private static GameObject Spr(Transform parent, Sprite s, Color c, out SpriteRenderer sr) {
            var go = new GameObject("s") { layer = 11 };
            if (parent != null) go.transform.SetParent(parent, false);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.color = c;
            return go;
        }

        private static float Height(Ball b, float k) => Mathf.Sin(Mathf.PI * k) * b.Arc + 0.35f * (1f - k);

        private static void Place(Ball b) {
            float k = Mathf.Clamp01(b.Age / b.Life);
            Vector2 g = Fast.V2(b.From.x + (b.To.x - b.From.x) * k, b.From.y + (b.To.y - b.From.y) * k);
            float h = Height(b, k);
            // in front of everything that stands on the floor; the shadow stays on it
            b.Shadow.position = Fast.V3(g.x, g.y - 0.3f, g.y / 1000f + 0.0005f);
            float ss = Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(h / 1.4f));
            b.Shadow.localScale = Fast.V3(ss, ss, 1f);
            b.Pic.position = Fast.V3(g.x, g.y + h, -1f);
            b.Pic.localEulerAngles = Fast.V3(0f, 0f, b.Age * 420f);
        }

        private static void Fly(float dt) {
            for (int i = balls.Count - 1; i >= 0; i--) {
                var b = balls[i];
                b.Age += dt;
                float k = b.Age / b.Life;
                PlayerControl hit = null;
                if (Height(b, Mathf.Clamp01(k)) < 0.6f && k > 0.12f) {
                    float c = Mathf.Clamp01(k);
                    var g = Fast.V2(b.From.x + (b.To.x - b.From.x) * c, b.From.y + (b.To.y - b.From.y) * c);
                    try {
                        var all = ColdCaseFrame.Players;
                        for (int n = 0; n < ColdCaseFrame.PlayerCount; n++) {
                            // the feet lie at most 0.4 below the transform: a cheap look before asking for the exact place
                            if (all[n].Id == b.Thrower || !all[n].Alive || (roundNow && all[n].InVent) || Fast.Dist(all[n].Pos, g) > HitRadius + 1.5f) continue;
                            if (Fast.Dist(Fast.To2(all[n].Pc.transform.position), g) <= HitRadius) { hit = all[n].Pc; break; }
                        }
                    } catch { }
                }
                if (hit != null || k >= 1f) {
                    Vector2 at = hit != null ? (Vector2)hit.transform.position + Fast.V2(0f, 0.1f) : b.To + Fast.V2(0f, -0.25f);
                    Burst(at, hit != null);
                    if (hit != null) { Stick(hit.PlayerId, WhiteTime, false); Hits++; Sfx.Ouch(at); if (roundNow) CookieWinter.OnBallHit(hit); WinterTitles.SnowballHit(b.Thrower, !roundNow); }
                    if (b.Root != null) UnityEngine.Object.Destroy(b.Root.gameObject);
                    balls.RemoveAt(i);
                    continue;
                }
                Place(b);
            }
            for (int i = bits.Count - 1; i >= 0; i--) {
                var p = bits[i];
                p.Age += dt;
                bool alive = Fast.Alive(p.T);
                if (p.Age >= p.Life || !alive) {
                    if (alive) UnityEngine.Object.Destroy(p.T.gameObject);
                    bits.RemoveAt(i);
                    continue;
                }
                float k = p.Age / p.Life;
                if (p.Flat) {
                    p.Sr.color = Fast.Rgba(1f, 1f, 1f, 0.9f * (1f - k * k));
                    continue;
                }
                if (!p.Drift) p.Vel.y -= 5f * dt;                              // breath drifts, snow falls
                var at = p.T.position;
                p.T.position = Fast.V3(at.x + p.Vel.x * dt, at.y + p.Vel.y * dt, at.z);
                float s = p.Size * (1f - 0.6f * k);
                p.T.localScale = Fast.V3(s, s, 1f);
                p.Sr.color = Fast.Rgba(p.Tint.r, p.Tint.g, p.Tint.b, 1f - k);
            }
            for (int i = drops.Count - 1; i >= 0; i--) {
                var d = drops[i];
                d.Age += dt;
                PlayerControl p = null;
                try { var info = GameData.Instance != null ? GameData.Instance.GetPlayerById(d.Target) : null; p = info != null ? info.Object : null; } catch { }
                bool gone = p == null || p.Data == null || p.Data.IsDead || d.Root == null;
                if (gone || d.Age >= d.Life) {
                    if (!gone) {
                        Burst((Vector2)p.transform.position + Fast.V2(0f, 0.1f), true);
                        Stick(d.Target, d.White, true); Hits++;
                        Sfx.Ouch((Vector2)p.transform.position);
                    }
                    if (d.Root != null) UnityEngine.Object.Destroy(d.Root.gameObject);
                    drops.RemoveAt(i);
                    continue;
                }
                float k = d.Age / d.Life;
                Vector3 at = p.transform.position;
                d.Shadow.position = Fast.V3(at.x, at.y - 0.3f, at.y / 1000f + 0.0005f);
                float ss = Mathf.Lerp(0.5f, 1.5f, k);
                d.Shadow.localScale = Fast.V3(ss, ss, 1f);
                d.Pic.position = Fast.V3(at.x, at.y + 0.3f + 3.4f * (1f - k * k), -1f);
                d.Pic.localEulerAngles = Fast.V3(0f, 0f, d.Age * 300f);
            }
        }

        // ---------------------------------------------------------------- for the cookies' winter effects
        /// <summary>Snow sticks to this player for a while (every client shows it itself).</summary>
        internal static void WhitenFor(byte pid, float seconds) => Stick(pid, seconds, false);

        /// <summary>A few drifting puffs (Frost Breath).</summary>
        internal static void Puff(Vector2 at, int n, Color tint, float life, float scale = 1f) {
            for (int i = 0; i < n; i++) {
                var go = Spr(null, Art.Puff(), tint, out var sr);
                float size = UnityEngine.Random.Range(0.1f, 0.2f) * scale;
                go.transform.position = Fast.V3(at.x, at.y, -1f);
                go.transform.localScale = Fast.V3(size, size, 1f);
                bits.Add(new Bit { T = go.transform, Sr = sr, Vel = Fast.V2(UnityEngine.Random.Range(-0.3f, 0.3f), UnityEngine.Random.Range(0.15f, 0.5f)), Life = life, Size = size, Tint = tint, Drift = true });
            }
        }

        /// <summary>A big snowball falls onto this player and lands after fall seconds (Avalanche).</summary>
        internal static void DropOn(PlayerControl p, float fall, float whiteSeconds) {
            if (p == null) return;
            var d = new Drop { Target = p.PlayerId, Life = fall, White = whiteSeconds };
            var root = new GameObject("ColdCase_SnowDrop") { layer = 11 };
            d.Root = root.transform;
            d.Shadow = Spr(d.Root, Art.Shadow(), new Color(0f, 0f, 0f, 0.3f), out _).transform;
            d.Pic = Spr(d.Root, Art.Ball(), Color.white, out _).transform;
            d.Pic.localScale = new Vector3(1.9f, 1.9f, 1f);
            d.Pic.position = new Vector3(p.transform.position.x, p.transform.position.y + 3.7f, -1f);
            drops.Add(d);
        }

        private static void Burst(Vector2 at, bool onPlayer) {
            int n = onPlayer ? 12 : 7;
            for (int i = 0; i < n; i++) {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f), v = UnityEngine.Random.Range(0.8f, 2.4f);
                var go = Spr(null, Art.Puff(), Fast.White, out var sr);
                float size = UnityEngine.Random.Range(0.12f, 0.26f);
                go.transform.position = Fast.V3(at.x, at.y, -1f);
                go.transform.localScale = Fast.V3(size, size, 1f);
                bits.Add(new Bit { T = go.transform, Sr = sr, Vel = Fast.V2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.6f) * v, Life = UnityEngine.Random.Range(0.35f, 0.6f), Size = size });
            }
            if (!onPlayer) {
                var go = Spr(null, Art.Splat(), Fast.White, out var sr);
                go.transform.position = Fast.V3(at.x, at.y, at.y / 1000f + 0.0004f);
                go.transform.localEulerAngles = Fast.V3(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                float s = UnityEngine.Random.Range(0.8f, 1.1f);
                go.transform.localScale = Fast.V3(s, s * 0.6f, 1f);
                bits.Add(new Bit { T = go.transform, Sr = sr, Life = 4f, Flat = true });
            }
        }

        // Snow on a crewmate: a small lump on the body (a ball) or a cap on the head (Avalanche). It hangs on the player,
        // hides with him (vent, invisible) and melts away in its last half second. Nothing is recoloured.
        private static void Stick(byte pid, float seconds, bool big) {
            if (!white.TryGetValue(pid, out var l)) white[pid] = l = new Lump();
            l.Until = Mathf.Max(l.Until, Time.time + seconds);
            l.Big |= big;
        }

        private static void Whiten() {
            if (white.Count == 0) return;
            done.Clear();
            foreach (var kv in white) {
                var l = kv.Value;
                ref readonly var who = ref ColdCaseFrame.Find(kv.Key);
                float left = l.Until - ColdCaseFrame.Now;
                if (who.Pc is null || who.Dead || left <= 0f) { done.Add(kv.Key); continue; }
                var p = who.Pc;
                try {
                    if (!Fast.Alive(l.T)) {
                        var go = Spr(p.transform, Art.Splat(), Fast.White, out l.Sr);
                        go.layer = p.gameObject.layer;
                        l.T = go.transform;
                        float s = l.Big ? 0.62f : UnityEngine.Random.Range(0.3f, 0.38f);
                        l.T.localScale = Fast.V3(s, s * (l.Big ? 0.55f : 0.8f), 1f);
                        l.T.localPosition = l.Big ? Fast.V3(0f, 0.52f, -0.002f)
                            : Fast.V3(UnityEngine.Random.Range(-0.16f, 0.16f), UnityEngine.Random.Range(-0.02f, 0.24f), -0.002f);
                        l.T.localEulerAngles = Fast.V3(0f, 0f, l.Big ? 0f : UnityEngine.Random.Range(0f, 360f));
                    }
                    var cos = p.cosmetics;
                    var cur = Fast.Alive(cos) ? cos.currentBodySprite : null;
                    var body = cur?.BodySprite;
                    l.Sr.enabled = !who.InVent && p.Visible && (!Fast.Alive(body) || body.enabled);
                    l.Sr.color = Fast.Rgba(1f, 1f, 1f, Mathf.Clamp01(left / 0.5f));
                } catch (Exception e) { WinterExtras.LogOnce("snow lump", e); }
            }
            foreach (byte id in done) { if (white[id].T != null) UnityEngine.Object.Destroy(white[id].T.gameObject); white.Remove(id); }
        }

        /// <summary>Throw and hit sounds (WAV from extras_art.hwp, loaded once).</summary>
        private static class Sfx {
            private const string Res = "UnknownsColdCase.Resources.extras.";
            private const float Hearing = 9f;
            private static AudioClip throwClip;
            private static AudioClip[] ouchClips;
            private static bool loaded, failed;
            private static int lastOuch = -1;

            private static bool On {
                get {
                    try { return WinterExtras.SnowballSounds == null || WinterExtras.SnowballSounds.getBool(); }
                    catch { return true; }
                }
            }

            internal static void Throw(Vector2 at) { if (Load()) Play(throwClip, at, 0.55f); }

            internal static void Ouch(Vector2 at) {
                if (!Load() || ouchClips.Length == 0) return;
                int i = UnityEngine.Random.Range(0, ouchClips.Length);
                if (i == lastOuch && ouchClips.Length > 1) i = (i + 1) % ouchClips.Length;
                lastOuch = i;
                Play(ouchClips[i], at, 0.8f);
            }

            private static void Play(AudioClip clip, Vector2 at, float vol) {
                try {
                    if (clip == null || !On) return;
                    var lp = PlayerControl.LocalPlayer;
                    float dist = lp != null ? Fast.Dist(lp.transform.position, at) : 0f;
                    float k = Mathf.Clamp01(1f - dist / Hearing);
                    if (k <= 0.02f) return;
                    float pan = lp != null ? Mathf.Clamp((at.x - lp.transform.position.x) / Hearing, -0.6f, 0.6f) : 0f;
                    CookieFx.Play(clip, vol * k, pan);
                } catch { }
            }

            private static bool Load() {
                if (loaded) return throwClip != null;
                if (failed || !ColdCaseAssets.Ready("extras_")) return false;
                try {
                    throwClip = Wav("coldcase_snowball_throw", ColdCaseAssets.Read(Res + "snowball_throw.wav"));
                    var list = new List<AudioClip>();
                    for (int i = 1; i <= 3; i++) {
                        var c = Wav("coldcase_snowball_ouch_" + i, ColdCaseAssets.Read(Res + $"snowball_ouch_{i}.wav"));
                        if (c != null) list.Add(c);
                    }
                    ouchClips = list.ToArray();
                    loaded = true;
                    ColdCasePlugin.Logger.LogInfo($"[ColdCase/Snowballs] sounds ready (throw {(throwClip != null ? "ok" : "missing")}, {ouchClips.Length} ouch)");
                } catch (Exception e) {
                    failed = true;
                    ColdCasePlugin.Logger.LogWarning($"[ColdCase/Snowballs] sounds not loaded: {e.Message}");
                }
                return throwClip != null;
            }

            /// <summary>PCM 16 bit WAV (mono or stereo, mixed down) into a clip.</summary>
            private static AudioClip Wav(string name, byte[] d) {
                if (d == null || d.Length < 44 || d[0] != 'R' || d[8] != 'W') return null;
                int channels = 1, rate = 22050, bits = 16, pos = 12;
                while (pos + 8 <= d.Length) {
                    string id = System.Text.Encoding.ASCII.GetString(d, pos, 4);
                    int len = BitConverter.ToInt32(d, pos + 4);
                    int body = pos + 8;
                    if (id == "fmt ") {
                        channels = BitConverter.ToInt16(d, body + 2);
                        rate = BitConverter.ToInt32(d, body + 4);
                        bits = BitConverter.ToInt16(d, body + 14);
                    } else if (id == "data") {
                        if (bits != 16 || channels < 1) return null;
                        len = Math.Min(len, d.Length - body);
                        int frames = len / (2 * channels);
                        var data = new float[frames];
                        for (int f = 0; f < frames; f++) {
                            float sum = 0f;
                            for (int c = 0; c < channels; c++) sum += BitConverter.ToInt16(d, body + (f * channels + c) * 2) / 32768f;
                            data[f] = sum / channels;
                        }
                        var clip = AudioClip.Create(name, frames, 1, rate, false);
                        Fast.Samples(clip, data);
                        clip.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                        return clip;
                    }
                    pos = body + len + (len & 1);
                }
                return null;
            }
        }

        internal static void Clear() {
            foreach (var b in balls) if (b.Root != null) UnityEngine.Object.Destroy(b.Root.gameObject);
            balls.Clear();
            foreach (var p in bits) if (p.T != null) UnityEngine.Object.Destroy(p.T.gameObject);
            bits.Clear();
            foreach (var d in drops) if (d.Root != null) UnityEngine.Object.Destroy(d.Root.gameObject);
            drops.Clear();
            foreach (var l in white.Values) if (l.T != null) UnityEngine.Object.Destroy(l.T.gameObject);
            white.Clear();
        }

        private static class Art {
            static readonly Color Line = new Color(0.10f, 0.13f, 0.20f);
            static readonly Color Snow = new Color(0.96f, 0.98f, 1f);
            static readonly Color Shade = new Color(0.74f, 0.83f, 0.93f);

            // drawn pictures (extras_art): the ball 0.27 units across like the painted one, the splat a little wider than tall
            internal static Sprite Ball() => WinterArt.Or(ref ballSprite, ref ballDrawn, "snowball.png", 0.27f, 0.5f, 0.5f, BallPainted);
            internal static Sprite Splat() => WinterArt.Or(ref splatSprite, ref splatDrawn, "snow_splat.png", 0.74f, 0.5f, 0.5f, SplatPainted);

            private static Sprite BallPainted() {
                if (ballSprite != null) return ballSprite;
                var c = new WinterCanvas(0.32f, 0.32f, 256f, 0.16f, 0.16f);
                c.Shape((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.13f), Snow, Line, 0.024f);
                c.Fill((x, y) => Mathf.Max(WinterCanvas.Circle(x, y, 0f, 0f, 0.106f), -WinterCanvas.Circle(x, y, -0.03f, 0.03f, 0.115f)), Shade);
                return ballSprite = c.ToSprite("cc_snowball");
            }

            internal static Sprite Shadow() {
                if (shadowSprite != null) return shadowSprite;
                var c = new WinterCanvas(0.4f, 0.2f, 128f, 0.2f, 0.1f);
                c.Fill((x, y) => WinterCanvas.Ellipse(x, y, 0f, 0f, 0.13f, 0.045f), Color.white, 0.05f);
                return shadowSprite = c.ToSprite("cc_snowball_shadow");
            }

            internal static Sprite Puff() {
                if (puffSprite != null) return puffSprite;
                var c = new WinterCanvas(1f, 1f, 64f, 0.5f, 0.5f);
                c.Fill((x, y) => WinterCanvas.Circle(x, y, 0f, 0f, 0.36f), Snow, 0.12f);
                return puffSprite = c.ToSprite("cc_snow_puff");
            }

            // snow left on the floor: a few lumps around the middle
            private static Sprite SplatPainted() {
                if (splatSprite != null) return splatSprite;
                var c = new WinterCanvas(0.8f, 0.8f, 160f, 0.4f, 0.4f);
                var rnd = new System.Random(11);
                var lumps = new List<(float x, float y, float r)> { (0f, 0f, 0.17f) };
                for (int i = 0; i < 9; i++) {
                    float a = i / 9f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.5f, d = 0.13f + (float)rnd.NextDouble() * 0.12f;
                    lumps.Add((Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.05f + (float)rnd.NextDouble() * 0.06f));
                }
                float Sdf(float x, float y) { float m = 9f; foreach (var l in lumps) m = Mathf.Min(m, WinterCanvas.Circle(x, y, l.x, l.y, l.r)); return m; }
                c.Fill((x, y) => Sdf(x, y) - 0.012f, new Color(0.62f, 0.72f, 0.84f, 0.9f));
                c.Fill(Sdf, Snow);
                return splatSprite = c.ToSprite("cc_snow_splat");
            }
        }
    }
}
