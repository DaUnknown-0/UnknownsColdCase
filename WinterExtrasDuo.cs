// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterExtrasDuo - Zwei-Client-Test (DuoTest, Host A und Client B) fuer die Netzwege der Winter-Extras und der
// Christmas Cookies. Nur online mit UC_COLDCASE_DIAG=extrasduo (Skript tools/extras/duo_extras.sh [tiering]); ohne die
// Variable wird nichts registriert, gepatcht oder geloggt. Angebunden in WinterExtras.TickPatch.
//
// Der Host steuert: er schickt B Auftraege ueber die Testnachricht Modul 246 Sub 252 ("do <nr> <befehl> ..."), B fuehrt
// sie selbst aus und meldet zurueck, was er sieht ("rep <nr> schluessel=wert ..."). Beide Seiten bauen ihre Ansicht mit
// derselben Funktion (Snap), der Host vergleicht und schreibt je Pruefung eine Zeile
// "[ColdCase/ExtrasDuo] duo check <nr> <was>: OK|FAIL (...)", am Ende "duo host: summary <ok> OK, <fail> FAIL".
// Den Start der Runde, das Meeting und das Rundenende des DuoTest-Plans "maps" haelt der Host an (Prefix auf
// DuoHost.StartRound, MeetingTest, EndRound), bis der Test so weit ist. Marken duerfen das Wort fuer "fertig" nicht
// enthalten: der Laeufer beendet den Lauf bei "DUO ... DONE" im Host-Log (Clean ersetzt es).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using TheOtherRoles;
using UnityEngine;
using UnknownsAtlas;
using UnknownsCollection;

namespace UnknownsColdCase {
    internal static class WinterExtrasDuo {
        private const string LogPrefix = "[ColdCase/ExtrasDuo]";
        private const byte DuoSub = 252;      // Testnachricht in Cold Cases Modul 246, nur in diesem Modus registriert
        private static readonly bool Wanted = string.Equals(Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG"), "extrasduo", StringComparison.OrdinalIgnoreCase);

        private static Run _run;

        internal static void Tick() {
            if (!Wanted) return;
            try {
                var ac = AmongUsClient.Instance;
                if (ac == null || ac.NetworkMode == NetworkModes.FreePlay || PlayerControl.LocalPlayer == null) return;
                if (_run == null) {
                    if (LobbyBehaviour.Instance == null) return;
                    _run = new Run(ac.AmHost);
                }
                _run.Tick(Time.time);
            } catch (Exception e) { WinterExtras.LogOnce("duo tick", e); }
        }

        // ------------------------------------------------------------------ Schrittliste

        private sealed class Seq {
            private readonly List<(float Delay, Action Do, Func<bool> Until, string Name, float Limit)> _l = new();
            private int _i;
            private float _next, _waitSince = -1f;

            internal void Add(float delay, Action a, string name = null) {
                if (_i >= _l.Count) _next = Time.time + delay;
                _l.Add((delay, a, null, name, 0f));
            }

            internal void Pause(float seconds) => Add(seconds, () => { });

            internal void Wait(Func<bool> until, string name, float limit) {
                if (_i >= _l.Count) _next = Time.time;
                _l.Add((0f, null, until, name, limit));
            }

            internal void Tick(float now, Action<string> fail) {
                for (int guard = 0; guard < 8 && _i < _l.Count && now >= _next; guard++) {
                    var s = _l[_i];
                    if (s.Until != null) {
                        if (_waitSince < 0f) _waitSince = now;
                        bool ok;
                        try { ok = s.Until(); } catch { ok = false; }
                        if (!ok && now - _waitSince < s.Limit) return;
                        if (!ok) fail($"timeout waiting for {s.Name}");
                        _waitSince = -1f;
                    } else {
                        try { s.Do?.Invoke(); }
                        catch (Exception e) { fail($"step {_i} {s.Name}: {e}"); }
                    }
                    _i++;
                    _next = now + (_i < _l.Count ? _l[_i].Delay : 0f);
                }
            }
        }

        /// <summary>Antwort von B auf einen Auftrag; leer, solange keine kam.</summary>
        private sealed class Reply {
            internal bool Got;
            internal Dictionary<string, string> D = new();
            internal string this[string k] => D.TryGetValue(k, out var v) ? v : "?";
            public override string ToString() => Got ? string.Join(" ", D.Select(kv => kv.Key + "=" + kv.Value)) : "no reply";
        }

        private sealed class Run {
            private readonly bool _host;
            private readonly string _who;
            private readonly Seq _seq = new();
            private readonly Dictionary<int, Reply> _pending = new();
            private int _rid, _ok, _fail;
            private bool _planned, _hello, _gotHi, _releaseStart, _releaseMeeting, _releaseEnd;
            private float _nextHello, _stable = -1f;
            private PlayerControl _lp, _other;
            private byte _aId = 255, _bId = 255;
            private static Run _cur;

            // Beobachtung (beide Seiten), mit "reset" geleert
            private readonly HashSet<byte> _frozenSeen = new(), _slowSeen = new();
            private readonly List<(byte By, Vector2 From, Vector2 To)> _balls = new();
            private readonly HashSet<object> _ballSeen = new();
            private float _path, _frozenSpeed = -1f;
            private Vector2 _lastKrampus, _firstKrampus;
            private bool _krampusOut, _caughtSeen, _krampusFroze;
            private int _thrown0, _hits0, _built0;

            internal Run(bool host) {
                _host = host;
                _who = host ? "host" : "client";
                _cur = this;
                ColdCaseHandshake.Subs[DuoSub] = (r, sender) => {
                    string s;
                    try { s = r.ReadString(); } catch { return; }
                    try { _cur?.OnMsg(s); } catch (Exception e) { Note("message failed: " + e); }
                };
                if (_host) InstallHold();
                Say($"armed, tiered compilation {(Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") != "0" ? "on" : "off")}");
            }

            // ------------------------------------------------------------ Ausgabe
            private static string Clean(string s) => Regex.Replace(s ?? "", "done", "d-one", RegexOptions.IgnoreCase);
            private static void Note(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} duo: {Clean(s)}");
            private void Say(string s) => ColdCasePlugin.Logger.LogInfo($"{LogPrefix} duo {_who}: {Clean(s)}");

            private void Check(string n, string what, bool ok, string detail) {
                if (ok) _ok++; else _fail++;
                string s = $"{LogPrefix} duo check {n} {what}: {(ok ? "OK" : "FAIL")} ({Clean(detail).Replace('\n', ' ').Replace('\r', ' ')})";
                if (ok) ColdCasePlugin.Logger.LogInfo(s); else ColdCasePlugin.Logger.LogWarning(s);
            }

            /// <summary>Eine Pruefung als Schritt: genau eine Zeile, auch wenn die Auswertung wirft.</summary>
            private void Judge(string n, string what, Func<(bool, string)> f) => _seq.Add(0f, () => {
                try { var (ok, detail) = f(); Check(n, what, ok, detail); } catch (Exception e) { Check(n, what, false, "check threw: " + e.Message); }
            });

            private void Shot(string tag) {
                try { AtlasMaps.Shot("extrasduo", $"{_who}_{tag}"); } catch (Exception e) { Say("shot failed: " + e.Message); }
            }

            private static string F(float x) => x.ToString("0.00", CultureInfo.InvariantCulture);
            private static float P(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : float.NaN;
            private static string B01(bool b) => b ? "1" : "0";
            private static string V(Vector2 v) => F(v.x) + "," + F(v.y);
            private static Vector2 Vec(string s) {
                var a = (s ?? "").Split(',');
                return a.Length >= 2 ? new Vector2(P(a[0]), P(a[1])) : new Vector2(float.NaN, float.NaN);
            }
            private static float Gap(string a, string b) => Vector2.Distance(Vec(a), Vec(b));
            private static string NoBlank(string s) => (s ?? "").Replace(' ', '_');

            private static Dictionary<string, string> Kv(string s) {
                var d = new Dictionary<string, string>();
                if (s == null) return d;
                foreach (var t in s.Split(' ')) {
                    int i = t.IndexOf('=');
                    if (i > 0) d[t.Substring(0, i)] = t.Substring(i + 1);
                }
                return d;
            }

            // ------------------------------------------------------------ Reflection auf private Zustaende
            private static object Field(Type t, string name, object on = null) =>
                t.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | (on == null ? BindingFlags.Static : BindingFlags.Instance))?.GetValue(on);

            // ------------------------------------------------------------ Netz
            private static void Send(string s) {
                var ac = AmongUsClient.Instance;
                if (ac == null || PlayerControl.LocalPlayer == null) return;
                try {
                    var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                    w.Write(DuoSub);
                    w.Write(s);
                    ac.FinishRpcImmediately(w);
                } catch (Exception e) { Note("send failed: " + e.Message); }
            }

            private Reply Ask(Func<string> cmd, float limit = 8f) {
                var r = new Reply();
                _seq.Add(0f, () => {
                    int id = ++_rid;
                    _pending[id] = r;
                    Send($"do {id} {cmd()}");
                });
                _seq.Wait(() => r.Got, "the reply of B", limit);
                return r;
            }
            private Reply Ask(string cmd, float limit = 8f) => Ask(() => cmd, limit);

            private void OnMsg(string s) {
                var a = s.Split(' ');
                if (a.Length < 1) return;
                if (_host) {
                    if (a[0] == "hello") {
                        if (!_hello) { _hello = true; Say("B is ready"); }
                        Send("hi");
                        return;
                    }
                    if (a[0] == "rep" && a.Length >= 2 && int.TryParse(a[1], out int id) && _pending.TryGetValue(id, out var r)) {
                        r.D = Kv(string.Join(" ", a.Skip(2)));
                        r.Got = true;
                        _pending.Remove(id);
                        Say($"B reports #{id}: {string.Join(" ", a.Skip(2))}");
                    }
                    return;
                }
                if (a[0] == "hi") { _gotHi = true; return; }
                if (a[0] == "do" && a.Length >= 3 && int.TryParse(a[1], out int rid)) {
                    try { Cue(rid, a.Skip(2).ToArray()); }
                    catch (Exception e) { Say("FAIL cue " + a[2] + ": " + e); Answer(rid, "error=" + NoBlank(e.Message)); }
                }
            }

            private void Answer(int rid, string payload) => Send($"rep {rid} {payload}");

            // ------------------------------------------------------------ Spieler
            private PlayerControl Other() {
                foreach (var p in PlayerControl.AllPlayerControls)
                    if (p != null && p != _lp && p.Data != null && !p.Data.Disconnected) return p;
                return null;
            }

            private PlayerControl A => _host ? _lp : _other;
            private PlayerControl B => _host ? _other : _lp;
            private static string PosOf(PlayerControl p) => p == null ? "?" : V(p.GetTruePosition());

            private void SnapMe(Vector2 feet) {
                try {
                    Vector2 off = _lp.GetTruePosition() - (Vector2)_lp.transform.position;
                    _lp.NetTransform.RpcSnapTo(feet - off);
                } catch (Exception e) { Say("snap failed: " + e.Message); }
            }

            private bool RoundReady() {
                var lp = PlayerControl.LocalPlayer;
                return ShipStatus.Instance != null && lp != null && lp.CanMove && IntroCutscene.Instance == null
                       && MeetingHud.Instance == null && ExileController.Instance == null;
            }

            private void ClearEffects() {
                foreach (var kv in WinterCookies.active.ToList())
                    foreach (var a in kv.Value.ToList()) WinterCookies.End(a, "duo test");
            }

            private void ResetLatches() {
                _frozenSeen.Clear(); _slowSeen.Clear(); _balls.Clear(); _frozenSpeed = -1f;
                _path = 0f; _krampusOut = false; _caughtSeen = false; _krampusFroze = false;
                _thrown0 = WinterSnowballs.Thrown; _hits0 = WinterSnowballs.Hits; _built0 = WinterSnowmen.Built;
            }

            // ------------------------------------------------------------ Takt
            internal void Tick(float now) {
                _lp = PlayerControl.LocalPlayer;
                _other = Other();
                if (_other != null) { _aId = A != null ? A.PlayerId : (byte)255; _bId = B != null ? B.PlayerId : (byte)255; }
                try { Observe(); } catch (Exception e) { WinterExtras.LogOnce("duo observe", e); }
                if (!_host) {
                    if (!_gotHi && now >= _nextHello) { _nextHello = now + 2f; Send("hello"); }
                    _seq.Tick(now, s => Say("FAIL " + s));
                    return;
                }
                if (!_planned) {
                    if (!_hello || _other == null || LobbyBehaviour.Instance == null) { _stable = -1f; return; }
                    if (_stable < 0f) { _stable = now; return; }
                    if (now - _stable < 2f) return;
                    _planned = true;
                    try { Plan(); }
                    catch (Exception e) { Check("-", "script plan", false, e.ToString()); _releaseStart = _releaseMeeting = _releaseEnd = true; }
                }
                _seq.Tick(now, s => Say("script: " + s));
            }

            private void Observe() {
                foreach (byte pid in new[] { _aId, _bId }) {
                    if (pid == 255) continue;
                    if (WinterCookies.Has(pid, CookieEffect.BrainFreeze)) {
                        _frozenSeen.Add(pid);
                        _frozenSpeed = WinterCookies.SpeedMult(pid);
                    }
                    if (CookieWinter.SlowMult(pid) < 1f) _slowSeen.Add(pid);
                }
                if (Field(typeof(WinterSnowballs), "balls") is IEnumerable balls) {
                    foreach (var ball in balls) {
                        if (ball == null || !_ballSeen.Add(ball)) continue;
                        var t = ball.GetType();
                        _balls.Add(((byte)Field(t, "Thrower", ball), (Vector2)Field(t, "From", ball), (Vector2)Field(t, "To", ball)));
                    }
                }
                string phase = Field(typeof(WinterKrampus), "phase")?.ToString() ?? "None";
                if (phase != "None") {
                    var pos = (Vector2)Field(typeof(WinterKrampus), "pos");
                    if (!_krampusOut) { _krampusOut = true; _firstKrampus = pos; _lastKrampus = pos; }
                    _path += Vector2.Distance(pos, _lastKrampus);
                    _lastKrampus = pos;
                }
                if (_bId != 255 && WinterKrampus.Sacked == _bId) _caughtSeen = true;
                if ((bool)Field(typeof(WinterKrampus), "frozen")) _krampusFroze = true;
            }

            // ------------------------------------------------------------ Ansicht beider Seiten
            private string Effects(byte pid) {
                if (!WinterCookies.active.TryGetValue(pid, out var l) || l.Count == 0) return "-";
                return string.Join(",", l.Where(a => !a.Used).Select(a => a.Fx.ToString()).OrderBy(x => x));
            }

            private string Snap(string what, string arg = null) {
                switch (what) {
                    case "rules": {
                        var r = CookieSettings.Current;
                        var opts = new[] { WinterExtras.SnowmanBodies, WinterExtras.SnowmanDelay, WinterExtras.LobbySnowballs, WinterExtras.NicholasBoots,
                            WinterExtras.KrampusEvent, WinterMistletoe.Truce, WinterSnowVents.SnowedVents, WinterSnowVents.DigTime,
                            WinterBlizzard.Storms, WinterBlackIce.Patches };
                        return $"rules={NoBlank(r.ToString())}|{r.Kinds}|{r.Effects} on={B01(WinterCookies.On())} " +
                               $"opts={string.Join(",", opts.Select(o => o == null ? "-" : o.selection.ToString()))} hostcc={B01(ColdCaseHandshake.HostHasColdCase())}";
                    }
                    case "cookies": {
                        var l = WinterCookies.cookies.OrderBy(c => c.Index).ToList();
                        string list = l.Count == 0 ? "-" : string.Join(";", l.Select(c => $"{c.Index}:{c.Kind}:{V(c.Pos)}:{B01(c.Eaten)}"));
                        string map = l.Count == 0 ? "-" : string.Join(",", Enumerable.Range(0, WinterCookies.KindCount).Select(k => ((int)WinterCookies.EffectOf((byte)k)).ToString()));
                        return $"phase={WinterCookies.phase} seed={WinterCookies.seed} n={l.Count} list={list} map={map}";
                    }
                    case "fx": {
                        var c = int.TryParse(arg, out int idx) ? WinterCookies.cookies.FirstOrDefault(k => k.Index == idx) : null;
                        return $"a={Effects(_aId)} b={Effects(_bId)} eaten={(c == null ? "?" : B01(c.Eaten))} " +
                               $"speedA={F(WinterCookies.SpeedMult(_aId))} speedB={F(WinterCookies.SpeedMult(_bId))} vision={F(WinterCookies.VisionMult(_lp.PlayerId, out _))}";
                    }
                    case "latch": {
                        var pa = WinterCookies.Get(_aId, CookieEffect.SnowballPocket);
                        var pb = WinterCookies.Get(_bId, CookieEffect.SnowballPocket);
                        return $"froA={B01(_frozenSeen.Contains(_aId))} froB={B01(_frozenSeen.Contains(_bId))} frospeed={F(_frozenSpeed)} " +
                               $"slowA={B01(_slowSeen.Contains(_aId))} slowB={B01(_slowSeen.Contains(_bId))} " +
                               $"pocketA={(pa == null ? 0 : pa.Count)} pocketB={(pb == null ? 0 : pb.Count)} " +
                               $"thrown={WinterSnowballs.Thrown - _thrown0} hits={WinterSnowballs.Hits - _hits0} " +
                               $"balls={(_balls.Count == 0 ? "-" : string.Join(";", _balls.Select(b => $"{b.By}:{V(b.From)}:{V(b.To)}")))} " +
                               $"a={Effects(_aId)} b={Effects(_bId)} posA={PosOf(A)} posB={PosOf(B)}";
                    }
                    case "boots": {
                        var l = new List<string>();
                        if (Field(typeof(WinterBoots), "boots") is IDictionary d)
                            foreach (DictionaryEntry kv in d) {
                                var t = kv.Value.GetType();
                                l.Add($"{kv.Key}:{V((Vector2)Field(t, "Pos", kv.Value))}:{B01((bool)Field(t, "Open", kv.Value))}");
                            }
                        l.Sort(StringComparer.Ordinal);
                        return $"n={l.Count} list={(l.Count == 0 ? "-" : string.Join(";", l))} a={Effects(_aId)} b={Effects(_bId)}";
                    }
                    case "ice": {
                        var l = WinterBlackIce.All;
                        return $"n={l.Count} list={(l.Count == 0 ? "-" : string.Join(";", l.Select(q => $"{V(q.C)}:{F(q.Rx)}:{F(q.Ry)}")))}";
                    }
                    case "vents": {
                        var ids = new List<int>();
                        foreach (var v in ShipStatus.Instance.AllVents) if (v != null && WinterSnowVents.IsSnowed(v)) ids.Add(v.Id);
                        ids.Sort();
                        bool can = false;
                        try { can = _lp.roleCanUseVents(); } catch { }
                        return $"n={WinterSnowVents.Count} ids={(ids.Count == 0 ? "-" : string.Join(",", ids))} canvent={B01(can)}";
                    }
                    case "mistle":
                        return $"has={B01(WinterMistletoe.Has)} spot={V(WinterMistletoe.Spot)} a={PosOf(A)} b={PosOf(B)}";
                    case "storm":
                        return $"active={B01(WinterBlizzard.Active)} wind={V(WinterBlizzard.Wind)} len={F((float)Field(typeof(WinterBlizzard), "length"))} " +
                               $"strength={F(WinterBlizzard.Strength)} vision={F(WinterBlizzard.VisionFactor())}";
                    case "krampus":
                        return $"phase={Field(typeof(WinterKrampus), "phase")} pos={V((Vector2)Field(typeof(WinterKrampus), "pos"))} first={V(_firstKrampus)} " +
                               $"out={B01(_krampusOut)} path={F(_path)} sacked={WinterKrampus.Sacked} caught={B01(_caughtSeen)} froze={B01(_krampusFroze)} " +
                               $"frozen={B01((bool)Field(typeof(WinterKrampus), "frozen"))} moveable={B01(_lp.moveable)}";
                    case "meet": return MeetSnap();
                    case "body": return BodySnap();
                    case "ready": return $"ready={B01(RoundReady())} alive={B01(WinterCookies.IsAlive(_lp))} pos={PosOf(_lp)} imp={B01(WinterCookies.IsImp(_lp))}";
                    default: return "unknown=1";
                }
            }

            private static bool Selectable(PlayerVoteArea pva) {
                if (pva == null) return false;
                try {
                    pva.Select();
                    bool open = pva.Buttons != null && pva.Buttons.activeSelf;
                    if (pva.Buttons != null) pva.Buttons.SetActive(false);
                    return open;
                } catch { return false; }
            }

            private string MeetSnap() {
                var mh = MeetingHud.Instance;
                if (mh == null) return "hud=0";
                PlayerVoteArea pa = null, pb = null;
                foreach (var pva in mh.playerStates) {
                    if (pva == null) continue;
                    if (pva.TargetPlayerId == _aId) pa = pva;
                    if (pva.TargetPlayerId == _bId) pb = pva;
                }
                if (pa == null || pb == null) return "hud=1 areas=0";
                // TOR schreibt die Namen jedes Bild neu, der Krampus haengt das Schild erst danach an (Priority.Last). Zur
                // Zeit dieses Ticks fehlt es in .text also immer: gelesen wird, was im letzten Bild gezeichnet wurde.
                string drawn = "";
                try { drawn = pb.NameText != null ? pb.NameText.GetParsedText() ?? "" : ""; } catch { }
                bool tag = drawn.Contains("[sacked]") || drawn.Contains("[im Sack]");
                bool mark = pb.transform.Find("ColdCase_SackMark") != null;
                bool selB = Selectable(pb), selA = Selectable(pa);
                return $"hud=1 state={mh.state} vfA={pa.VotedFor} vfB={pb.VotedFor} didA={B01(pa.DidVote)} didB={B01(pb.DidVote)} " +
                       $"tag={B01(tag)} mark={B01(mark)} selA={B01(selA)} selB={B01(selB)} sacked={WinterKrampus.Sacked}";
            }

            private string BodySnap() {
                int bodies = 0, oldOn = 0, snow = 0;
                float scale = 0f;
                foreach (var b in UnityEngine.Object.FindObjectsOfType<DeadBody>()) {
                    if (b == null || b.ParentId != _bId) continue;
                    bodies++;
                    var root = b.transform.Find("ColdCase_Snowman");
                    if (root != null) { snow++; scale = root.localScale.y; }
                    foreach (var sr in b.GetComponentsInChildren<SpriteRenderer>(true))
                        if (sr != null && sr.enabled && (root == null || !sr.transform.IsChildOf(root)) && sr.gameObject.activeInHierarchy) oldOn++;
                }
                return $"bodies={bodies} snowman={snow} scaleY={F(scale)} oldsprites={oldOn} built={WinterSnowmen.Built - _built0} dead={B01(B != null && B.Data.IsDead)}";
            }

            // ------------------------------------------------------------ B: Auftraege
            private void Reply1(int rid, float delay, Func<string> f) => _seq.Add(delay, () => {
                string s;
                try { s = f(); } catch (Exception e) { s = "error=" + NoBlank(e.Message); Say("snapshot failed: " + e); }
                Answer(rid, s);
            });

            private void Cue(int rid, string[] a) {
                string cmd = a[0];
                string Arg(int i) => a.Length > i ? a[i] : "";
                switch (cmd) {
                    case "q":
                        Reply1(rid, 0f, () => Snap(Arg(1), Arg(2)));
                        return;
                    case "ready":
                        _seq.Wait(RoundReady, "the round", 60f);
                        Reply1(rid, 0.5f, () => Snap("ready"));
                        return;
                    case "reset":
                        _seq.Add(0f, ResetLatches);
                        Reply1(rid, 0f, () => "ok=1");
                        return;
                    case "clear":
                        _seq.Add(0f, ClearEffects);
                        Reply1(rid, 0f, () => "ok=1");
                        return;
                    case "snap": {
                        var to = Vec(Arg(1));
                        _seq.Add(0f, () => SnapMe(to));
                        Reply1(rid, 0.6f, () => Snap("ready"));
                        return;
                    }
                    case "throw": {
                        var to = Vec(Arg(1));
                        bool lobby = Arg(2) == "lobby";
                        bool thrown = false;
                        _seq.Add(0f, () => {
                            if (lobby) { WinterSnowballs.ThrowLocal(_lp, to); thrown = true; }
                            else thrown = WinterSnowballs.ThrowInRound(_lp, to);
                            Say($"threw a snowball to {V(to)}: {thrown}");
                        });
                        Reply1(rid, 1.6f, () => "thrown1=" + B01(thrown) + " " + Snap("latch"));
                        return;
                    }
                    case "eat": {
                        int idx = int.Parse(Arg(1));
                        _seq.Add(0f, () => {
                            var c = WinterCookies.cookies.FirstOrDefault(k => k.Index == idx);
                            if (c == null) Say("eat: cookie " + idx + " not found");
                            else SnapMe(c.Pos);
                        });
                        _seq.Add(1.0f, () => {
                            var c = WinterCookies.cookies.FirstOrDefault(k => k.Index == idx);
                            Say($"eating cookie {idx} (request to the host): {(c == null ? "missing" : "distance " + F(Vector2.Distance(_lp.GetTruePosition(), c.Pos)))}");
                            WinterCookies.RequestEat(c);
                        });
                        Reply1(rid, 1.5f, () => Snap("fx", idx.ToString()));
                        return;
                    }
                    case "boot":
                        _seq.Add(0f, () => {
                            if (WinterBoots.DiagMine(out var pos, out _)) SnapMe(pos);
                            else Say("boot: no boot of my own");
                        });
                        _seq.Wait(() => WinterBoots.DiagMine(out _, out bool open) && open, "my boot open", 6f);
                        Reply1(rid, 0.8f, () => Snap("boots"));
                        return;
                    case "dig": {
                        var v = VentOf(int.Parse(Arg(1)));
                        _seq.Add(0f, () => { if (v != null) SnapMe(v.transform.position); });
                        _seq.Wait(() => v == null || !WinterSnowVents.IsSnowed(v), "the vent free", 6f);
                        Reply1(rid, 0.3f, () => Snap("vents"));
                        return;
                    }
                    case "attempt": {
                        string res = "-";
                        _seq.Add(0f, () => {
                            try { res = Helpers.checkMuderAttempt(_lp, A).ToString(); } catch (Exception e) { res = "error:" + e.GetType().Name; }
                            Say($"kill check B on A: {res}, mistletoe has {WinterMistletoe.Has}");
                        });
                        Reply1(rid, 0f, () => "res=" + res);
                        return;
                    }
                    case "vote": {
                        byte target = byte.Parse(Arg(1));
                        _seq.Add(0f, () => {
                            Say($"voting for {target} (sacked {WinterKrampus.Sacked})");
                            MeetingHud.Instance.CmdCastVote(_lp.PlayerId, target);
                        });
                        Reply1(rid, 0.5f, () => "ok=1");
                        return;
                    }
                    case "proceed":
                        _seq.Add(0f, () => {
                            var m = MeetingHud.Instance;
                            if (m != null && m.ProceedButton != null && m.ProceedButton.gameObject.activeInHierarchy) m.ProceedButton.OnClick.Invoke();
                        });
                        Reply1(rid, 0f, () => "ok=1");
                        return;
                    case "shot":
                        _seq.Add(0f, () => Shot(Arg(1)));
                        Reply1(rid, 0f, () => "ok=1");
                        return;
                    default:
                        Answer(rid, "error=unknown");
                        return;
                }
            }

            private static Vent VentOf(int id) {
                foreach (var v in ShipStatus.Instance.AllVents) if (v != null && v.Id == id) return v;
                return null;
            }

            // ------------------------------------------------------------ Host: Hilfen fuer den Plan
            private void Do(Action a, float delay = 0f) => _seq.Add(delay, a);

            private static void SetOption(CustomOption o, int selection) {
                if (o != null) o.selection = selection;
            }

            private static void SetRules(ulong effects) {
                CookieSettings.Current = new CookieRules {
                    Enabled = true, Count = 8, Meetings = 1, Range = 2, Effects = effects,
                    Poison = false, Bag = false, Trick = false, Shock = false,
                };
                CookieSettings.Broadcast();
            }

            private static ulong Bit(CookieEffect fx) => 1UL << (int)fx;

            /// <summary>Beide Seiten: Beobachtungen leeren und (auf Wunsch) alle laufenden Effekte beenden.</summary>
            private void Fresh(bool effects = true) {
                if (effects) { Do(ClearEffects); Ask("clear"); }
                Do(ResetLatches);
                Ask("reset");
            }

            /// <summary>A an den Rundenanfang, B mit diesem Abstand daneben.</summary>
            private void Place(Func<Vector2> a, Func<Vector2> b) {
                Do(() => SnapMe(a()), 0.1f);
                Ask(() => "snap " + V(b()));
                _seq.Pause(0.4f);
            }

            private WinterCookies.Cookie _pick;
            private void Pick() => Do(() => {
                _pick = WinterCookies.cookies.FirstOrDefault(c => !c.Eaten && c.Cab == CookieCabinets.None);
                Say(_pick == null ? "no cookie left to eat" : $"picked cookie {_pick.Index} ({WinterCookies.KindNames[_pick.Kind]}, {WinterCookies.EffectOf(_pick.Kind)}) at {V(_pick.Pos)}");
            });

            private static bool Has(string list, CookieEffect fx) => (list ?? "").Split(',').Contains(fx.ToString());

            private Vector2 _spawn;

            // ------------------------------------------------------------ Host: Plan
            private void Plan() {
                Say($"plan: A is player {_aId}, B is player {_bId}");
                Lobby();
                RoundStart();
                Boots();
                Cookies();
                Freezing();
                SnowballsInRound();
                Extras();
                Krampus();
                Snowman();
                Do(() => {
                    Say($"summary: {_ok} OK, {_fail} FAIL");
                    _releaseEnd = true;
                }, 2f);
            }

            private void Lobby() {
                Do(() => {
                    SetOption(WinterExtras.SnowmanBodies, 1);
                    SetOption(WinterExtras.SnowmanDelay, 0);
                    SetOption(WinterExtras.LobbySnowballs, 1);
                    SetOption(WinterExtras.NicholasBoots, 1);
                    SetOption(WinterExtras.KrampusEvent, 1);
                    SetOption(WinterMistletoe.Truce, 1);
                    SetOption(WinterSnowVents.SnowedVents, 1);
                    SetOption(WinterSnowVents.DigTime, 0);
                    SetOption(WinterBlizzard.Storms, 1);
                    SetOption(WinterBlackIce.Patches, 1);
                    CustomOption.ShareOptionSelections();
                    // der Test loest selbst aus: kein eigener Wurf des Hosts dazwischen
                    WinterKrampus.DiagNoRoll = true;
                    WinterMistletoe.DiagNoHost = true;
                    WinterSnowVents.DiagNoHost = true;
                    WinterBlizzard.DiagNoHost = true;
                    WinterBlackIce.DiagNoHost = true;
                    SetRules(Bit(CookieEffect.NightOwl) | Bit(CookieEffect.Brittle));
                    Say("options and cookie rules set");
                });
                _seq.Pause(3f);
                var rules = Ask("q rules");
                Judge("a1", "cookie rules and options of the host arrive at B", () => {
                    var mine = Kv(Snap("rules"));
                    bool ok = rules["rules"] == mine["rules"] && rules["on"] == "1" && rules["opts"] == mine["opts"] && rules["hostcc"] == "1";
                    return (ok, $"A rules {mine["rules"]} opts {mine["opts"]} | B rules {rules["rules"]} on {rules["on"]} opts {rules["opts"]} hostcc {rules["hostcc"]}");
                });

                // b) Lobby: A wirft, B sieht den Ball; dann umgekehrt
                Vector2 aPos = default, bPos = default;
                Do(() => { aPos = _lp.GetTruePosition(); bPos = aPos + new Vector2(1.8f, 0f); });
                Ask(() => "snap " + V(bPos));
                Fresh(false);
                _seq.Pause(0.5f);
                Vector2 aim = default;
                Do(() => { aim = _other.transform.position; WinterSnowballs.ThrowLocal(_lp, aim); });
                _seq.Pause(1.6f);
                var b1 = Ask("q latch");
                Judge("b1", "lobby snowball of A appears at B (Sub 10)", () => {
                    var mine = _balls.FirstOrDefault(x => x.By == _aId);
                    var theirs = b1["balls"].Split(';').Select(x => x.Split(':')).FirstOrDefault(x => x.Length == 3 && x[0] == _aId.ToString());
                    bool ok = theirs != null && Vector2.Distance(Vec(theirs[2]), mine.To) <= 0.3f && Vector2.Distance(Vec(theirs[1]), mine.From) <= 0.8f;
                    return (ok, $"A threw {V(mine.From)}->{V(mine.To)}, hits at A {WinterSnowballs.Hits - _hits0} | B balls {b1["balls"]}, hits {b1["hits"]}");
                });
                Fresh(false);
                var thr = Ask(() => $"throw {V(_lp.transform.position)} lobby");
                Judge("b2", "lobby snowball of B appears at A (Sub 10)", () => {
                    var mine = _balls.Where(x => x.By == _bId).ToList();
                    var theirs = thr["balls"].Split(';').Select(x => x.Split(':')).FirstOrDefault(x => x.Length == 3 && x[0] == _bId.ToString());
                    bool ok = mine.Count == 1 && theirs != null && Vector2.Distance(Vec(theirs[2]), mine[0].To) <= 0.3f;
                    return (ok, $"B threw {(theirs != null ? theirs[1] + "->" + theirs[2] : "nothing")}, A sees {(mine.Count > 0 ? V(mine[0].From) + "->" + V(mine[0].To) : "no ball of B")}, hits at A {WinterSnowballs.Hits - _hits0}");
                });
                Do(() => { _releaseStart = true; Say("round start released"); }, 0.5f);
            }

            private void RoundStart() {
                _seq.Wait(RoundReady, "the round at A", 180f);
                var ready = Ask("ready", 90f);
                Do(() => {
                    _spawn = _lp.GetTruePosition();
                    Say($"round: spawn {V(_spawn)}, A impostor {WinterCookies.IsImp(_lp)}, B impostor {ready["imp"]}");
                });
            }

            private void Boots() {
                _seq.Pause(1.5f);
                var list = Ask("q boots");
                Judge("d1", "St. Nicholas boots stand at the same places at A and B (round 1)", () => {
                    var mine = Kv(Snap("boots"));
                    var ma = mine["list"].Split(';').Select(x => x.Split(':')).Where(x => x.Length == 3).ToDictionary(x => x[0], x => x[1]);
                    var mb = list["list"].Split(';').Select(x => x.Split(':')).Where(x => x.Length == 3).ToDictionary(x => x[0], x => x[1]);
                    bool both = ma.Count == 2 && mb.Count == 2 && ma.Keys.All(mb.ContainsKey);
                    var gaps = both ? ma.Keys.Select(k => Gap(ma[k], mb[k])).ToList() : new List<float>();
                    return (both && gaps.All(g => g <= 0.35f), $"A {mine["list"]} | B {list["list"]} | gaps {string.Join(",", gaps.Select(F))}");
                });
                Do(() => WinterBoots.DiagNext = CookieEffect.CinnamonStick);
                var open = Ask("boot", 12f);
                _seq.Pause(0.3f);
                Judge("d2", "B opens his boot: open at A and B, gift runs for B (Sub 54 request)", () => {
                    var mine = Kv(Snap("boots"));
                    bool openA = mine["list"].Split(';').Any(x => x.StartsWith(_bId + ":") && x.EndsWith(":1"));
                    bool openB = open["list"].Split(';').Any(x => x.StartsWith(_bId + ":") && x.EndsWith(":1"));
                    bool ok = openA && openB && Has(mine["b"], CookieEffect.CinnamonStick) && Has(open["b"], CookieEffect.CinnamonStick);
                    return (ok, $"A open {B01(openA)} effects of B {mine["b"]} | B open {B01(openB)} effects {open["b"]}");
                });
                Do(() => Shot("boots"));
                Ask("shot boots");
            }

            private void Cookies() {
                Fresh();
                _seq.Wait(() => WinterCookies.phase >= 1 && WinterCookies.cookies.Count > 0, "the cookies of the round", 20f);
                CompareCookies("a2", "laid cookies are the same at A and B (round start)");

                // a3: B isst (Anfrage an den Host, Antwort an alle)
                Pick();
                Reply r3 = null;
                CookieEffect want3 = default;
                Do(() => want3 = _pick != null ? WinterCookies.EffectOf(_pick.Kind) : CookieEffect.Count);
                r3 = Ask(() => $"eat {_pick?.Index ?? 0}", 12f);
                _seq.Pause(0.3f);
                Judge("a3", "B eats a cookie (Sub 1 request, Sub 2 answer): gone at A and B, effect at B, A knows it", () => {
                    bool goneA = _pick != null && WinterCookies.cookies.Any(c => c.Index == _pick.Index && c.Eaten);
                    bool ok = goneA && r3["eaten"] == "1" && Has(Effects(_bId), want3) && Has(r3["b"], want3);
                    return (ok, $"cookie {_pick?.Index} effect {want3}: A eaten {B01(goneA)} effects of B {Effects(_bId)} speed {F(WinterCookies.SpeedMult(_bId))} | B eaten {r3["eaten"]} effects {r3["b"]} speed {r3["speedB"]} vision {r3["vision"]}");
                });

                // a4: A isst, B sieht es
                Pick();
                CookieEffect want4 = default;
                Do(() => {
                    want4 = _pick != null ? WinterCookies.EffectOf(_pick.Kind) : CookieEffect.Count;
                    if (_pick != null) SnapMe(_pick.Pos);
                });
                Do(() => WinterCookies.RequestEat(_pick), 1.0f);
                _seq.Pause(1.0f);
                var r4 = Ask(() => $"q fx {_pick?.Index ?? 0}");
                Judge("a4", "A eats a cookie: gone at A and B, effect of A known at B (Sub 2)", () => {
                    bool goneA = _pick != null && WinterCookies.cookies.Any(c => c.Index == _pick.Index && c.Eaten);
                    bool ok = goneA && r4["eaten"] == "1" && Has(Effects(_aId), want4) && Has(r4["a"], want4);
                    return (ok, $"cookie {_pick?.Index} effect {want4}: A eaten {B01(goneA)} effects {Effects(_aId)} speed {F(WinterCookies.SpeedMult(_aId))} | B eaten {r4["eaten"]} effects of A {r4["a"]} speed {r4["speedA"]}");
                });

                // a5: Hot Chocolate wehrt eine schlechte Wirkung ab (Effekt-Byte 249)
                Fresh();
                Do(() => WinterCookies.DiagEatAs(_other, CookieEffect.HotChocolate));
                _seq.Pause(1.0f);
                var hot = Ask("q fx");
                Judge("a5", "Hot Chocolate given to B by the host is on at A and B (Sub 2)", () => {
                    bool ok = Has(Effects(_bId), CookieEffect.HotChocolate) && Has(hot["b"], CookieEffect.HotChocolate);
                    return (ok, $"A {Effects(_bId)} | B {hot["b"]}");
                });
                Do(() => {
                    SetRules(Bit(CookieEffect.Fruitcake));
                    WinterCookies.HostSpawn();
                    Say($"second spawn with only Fruitcake (bad: {CookiePlus.IsBad(CookieEffect.Fruitcake)}), part {WinterCookies.phase}");
                }, 0.3f);
                _seq.Pause(1.5f);
                CompareCookies("a2b", "a new spawn replaces the list at A and B");
                Pick();
                var r5 = Ask(() => $"eat {_pick?.Index ?? 0}", 12f);
                _seq.Pause(0.3f);
                Judge("a5b", "Hot Chocolate blocks the bad effect of a cookie (value 249) at A and B alike", () => {
                    bool goneA = _pick != null && WinterCookies.cookies.Any(c => c.Index == _pick.Index && c.Eaten);
                    bool a = goneA && !Has(Effects(_bId), CookieEffect.HotChocolate) && !Has(Effects(_bId), CookieEffect.Fruitcake);
                    bool b = r5["eaten"] == "1" && !Has(r5["b"], CookieEffect.HotChocolate) && !Has(r5["b"], CookieEffect.Fruitcake);
                    return (a && b, $"A eaten {B01(goneA)} effects of B {Effects(_bId)} speed {F(WinterCookies.SpeedMult(_bId))} | B eaten {r5["eaten"]} effects {r5["b"]} speed {r5["speedB"]}");
                });
                Do(() => SetRules(Bit(CookieEffect.NightOwl) | Bit(CookieEffect.Brittle)));
            }

            private void CompareCookies(string n, string what) {
                _seq.Pause(1.0f);
                var r = Ask("q cookies");
                Judge(n, what, () => {
                    var mine = Kv(Snap("cookies"));
                    bool ok = r["phase"] == mine["phase"] && r["list"] == mine["list"] && r["map"] == mine["map"] && mine["n"] != "0";
                    return (ok, $"A part {mine["phase"]} n {mine["n"]} {mine["list"]} map {mine["map"]} | B part {r["phase"]} n {r["n"]} {r["list"]} map {r["map"]}");
                });
            }

            private void Freezing() {
                // a6: Frost Breath von B trifft A (Sub 55 von B an A)
                Fresh();
                Place(() => _spawn, () => _spawn + new Vector2(2.6f, 0f));
                Do(ResetLatches);
                Ask("reset");
                Do(() => WinterCookies.DiagEatAs(_other, CookieEffect.FrostBreath));
                _seq.Pause(1.0f);
                Ask(() => "snap " + V(_lp.GetTruePosition() + new Vector2(0.4f, 0f)));
                _seq.Pause(1.0f);
                var f1 = Ask("q latch");
                Judge("a6", "Frost Breath of B freezes A at A and B (Sub 55)", () => {
                    bool ok = _frozenSeen.Contains(_aId) && f1["froA"] == "1" && !Has(Effects(_bId), CookieEffect.FrostBreath) && !Has(f1["b"], CookieEffect.FrostBreath);
                    return (ok, $"A frozen {B01(_frozenSeen.Contains(_aId))} speed while frozen {F(_frozenSpeed)} breath left {B01(Has(Effects(_bId), CookieEffect.FrostBreath))} | B sees A frozen {f1["froA"]} breath left {B01(Has(f1["b"], CookieEffect.FrostBreath))} pos {f1["posA"]} {f1["posB"]}");
                });
                _seq.Pause(3.0f);

                // a7: umgekehrt
                Fresh();
                Place(() => _spawn, () => _spawn + new Vector2(2.6f, 0f));
                Do(ResetLatches);
                Ask("reset");
                Do(() => WinterCookies.DiagEatAs(_lp, CookieEffect.FrostBreath));
                _seq.Pause(1.0f);
                Do(() => SnapMe(_other.GetTruePosition() + new Vector2(-0.4f, 0f)));
                _seq.Pause(1.2f);
                var f2 = Ask("q latch");
                Judge("a7", "Frost Breath of A freezes B at A and B (Sub 55)", () => {
                    bool ok = _frozenSeen.Contains(_bId) && f2["froB"] == "1" && !Has(f2["a"], CookieEffect.FrostBreath);
                    return (ok, $"A sees B frozen {B01(_frozenSeen.Contains(_bId))} | B frozen {f2["froB"]} speed while frozen {f2["frospeed"]} breath of A left {B01(Has(f2["a"], CookieEffect.FrostBreath))}");
                });
                _seq.Pause(3.0f);

                // a8: Thin Ice (Sub 55, Ursache Eis): B steht still
                Fresh();
                Place(() => _spawn, () => _spawn + new Vector2(2.6f, 0f));
                Do(ResetLatches);
                Ask("reset");
                Do(() => WinterCookies.DiagEatAs(_other, CookieEffect.ThinIce));
                _seq.Wait(() => _frozenSeen.Contains(_bId), "B frozen by thin ice", 8f);
                var f3 = Ask("q latch");
                Judge("a8", "Thin Ice freezes B who stands still, A sees it (Sub 55)", () => {
                    bool ok = _frozenSeen.Contains(_bId) && f3["froB"] == "1";
                    return (ok, $"A sees B frozen {B01(_frozenSeen.Contains(_bId))} | B frozen {f3["froB"]}");
                });
                Fresh();
                _seq.Pause(0.5f);
            }

            private void SnowballsInRound() {
                Fresh();
                Place(() => _spawn, () => _spawn + new Vector2(2.2f, 0f));
                Do(() => {
                    WinterCookies.DiagEatAs(_lp, CookieEffect.SnowballPocket);
                    WinterCookies.DiagEatAs(_other, CookieEffect.SnowballPocket);
                });
                _seq.Pause(1.0f);
                Do(ResetLatches);
                Ask("reset");
                bool thrownA = false;
                Do(() => thrownA = WinterSnowballs.ThrowInRound(_lp, _other.transform.position), 0.2f);
                _seq.Pause(1.6f);
                var s1 = Ask("q latch");
                Judge("b3", "in-round snowball of A appears at B and costs a charge there (Sub 10)", () => {
                    bool seen = s1["balls"].Split(';').Any(x => x.StartsWith(_aId + ":"));
                    bool ok = thrownA && seen && s1["pocketA"] == "2";
                    var pa = WinterCookies.Get(_aId, CookieEffect.SnowballPocket);
                    return (ok, $"A threw {B01(thrownA)}, pocket {pa?.Count ?? 0} | B balls {s1["balls"]}, pocket of A {s1["pocketA"]}");
                });
                Judge("a9", "snowball hit on B reaches A (Sub 56): B is slowed on A's screen", () => {
                    bool ok = _slowSeen.Contains(_bId) && s1["slowB"] == "1";
                    return (ok, $"A sees B slowed {B01(_slowSeen.Contains(_bId))}, hits at A {WinterSnowballs.Hits - _hits0} | B slowed itself {s1["slowB"]}, hits at B {s1["hits"]}");
                });
                _seq.Pause(3.5f);
                Fresh(false);
                var s2 = Ask(() => $"throw {V(_lp.transform.position)} round", 10f);
                Judge("b4", "in-round snowball of B appears at A and costs a charge there (Sub 10)", () => {
                    var pb = WinterCookies.Get(_bId, CookieEffect.SnowballPocket);
                    bool seen = _balls.Any(x => x.By == _bId);
                    bool ok = s2["thrown1"] == "1" && seen && pb != null && pb.Count == 2;
                    return (ok, $"B threw {s2["thrown1"]} | A sees ball {B01(seen)}, pocket of B {pb?.Count ?? 0}");
                });
                Judge("a10", "snowball hit on A reaches B (Sub 56): A is slowed on B's screen", () => {
                    bool ok = _slowSeen.Contains(_aId) && s2["slowA"] == "1";
                    return (ok, $"A slowed itself {B01(_slowSeen.Contains(_aId))}, hits at A {WinterSnowballs.Hits - _hits0} | B sees A slowed {s2["slowA"]}, hits at B {s2["hits"]}");
                });
                _seq.Pause(3.0f);
                Fresh();
            }

            private void Extras() {
                // e1: Glatteis
                Do(() => { WinterBlackIce.HostPlace(); }, 0.2f);
                _seq.Pause(1.5f);
                var ice = Ask("q ice");
                Judge("e1", "black ice patches are the same at A and B (Sub 39)", () => {
                    var mine = Kv(Snap("ice"));
                    return (mine["n"] != "0" && ice["list"] == mine["list"], $"A n {mine["n"]} {mine["list"]} | B n {ice["n"]} {ice["list"]}");
                });
                Do(() => WinterBlackIce.HostPlace(new List<WinterBlackIce.Patch>()));
                _seq.Pause(1.0f);
                var ice0 = Ask("q ice");
                Judge("e1b", "black ice removed at A and B (Sub 39 with count 0)", () => {
                    var mine = Kv(Snap("ice"));
                    return (mine["n"] == "0" && ice0["n"] == "0", $"A {mine["n"]} | B {ice0["n"]}");
                });

                // e2: Schneehaufen auf Vents
                Do(() => WinterSnowVents.HostSnow(null));
                _seq.Pause(1.5f);
                var v1 = Ask("q vents");
                Judge("e2", "snowed-in vents are the same at A and B (Sub 35)", () => {
                    var mine = Kv(Snap("vents"));
                    return (mine["n"] != "0" && v1["ids"] == mine["ids"], $"A {mine["ids"]} | B {v1["ids"]}");
                });
                int dug = -1;
                bool bDigs = false;
                Do(() => {
                    bDigs = v1["canvent"] == "1";
                    var mine = Kv(Snap("vents"));
                    bool aCan = mine["canvent"] == "1";
                    var first = mine["ids"].Split(',')[0];
                    dug = (bDigs || aCan) && int.TryParse(first, out int id) ? id : -1;
                    Say($"digger: {(bDigs ? "B" : aCan ? "A" : "nobody can vent")}, vent {dug}");
                });
                var v2 = new Reply();
                Do(() => {
                    // gegraben wird von einem Impostor: B per Auftrag, sonst A selbst
                    if (dug < 0) return;
                    if (bDigs) {
                        int id = ++_rid;
                        _pending[id] = v2;
                        Send($"do {id} dig {dug}");
                    } else {
                        var vent = VentOf(dug);
                        if (vent != null) SnapMe(vent.transform.position);
                    }
                });
                _seq.Wait(() => dug < 0 || (bDigs ? v2.Got : !WinterSnowVents.IsSnowed(VentOf(dug))), "the vent dug free", 10f);
                _seq.Pause(0.8f);
                var v3 = Ask("q vents");
                Judge("e3", "a vent dug free is free at A and B (Sub 36)", () => {
                    var mine = Kv(Snap("vents"));
                    bool free = dug >= 0 && !WinterSnowVents.IsSnowed(VentOf(dug));
                    bool freeB = dug >= 0 && !v3["ids"].Split(',').Contains(dug.ToString());
                    return (free && freeB && v3["ids"] == mine["ids"], $"digger {(bDigs ? "B" : "A")}, vent {dug}: A {mine["ids"]} | B {v3["ids"]}");
                });
                Do(() => WinterSnowVents.HostSnow(new List<int>()));
                _seq.Pause(1.0f);

                // e4: Mistelzweig
                Place(() => _spawn, () => _spawn + new Vector2(2.6f, 0f));
                var out1 = Ask("attempt");
                string outA = "-";
                Do(() => { try { outA = Helpers.checkMuderAttempt(_lp, _other).ToString(); } catch (Exception e) { outA = "error:" + e.GetType().Name; } });
                Do(() => WinterMistletoe.HostHangAt(_spawn + new Vector2(2.6f, 0f)));
                _seq.Pause(1.0f);
                var m1 = Ask("q mistle");
                Judge("e4", "mistletoe hangs at the same spot at A and B (Sub 33)", () => {
                    var mine = Kv(Snap("mistle"));
                    bool ok = mine["has"] == "1" && m1["has"] == "1" && Gap(mine["spot"], m1["spot"]) <= 0.05f;
                    return (ok, $"A has {mine["has"]} {mine["spot"]} | B has {m1["has"]} {m1["spot"]}");
                });
                var in1 = Ask("attempt");
                Judge("e4b", "under the mistletoe the kill check refuses the kill on B's and on A's client", () => {
                    string inA = Helpers.checkMuderAttempt(_lp, _other).ToString();
                    bool ok = out1["res"] == "PerformKill" && outA == "PerformKill" && in1["res"] == "SuppressKill" && inA == "SuppressKill";
                    return (ok, $"outside: B->A {out1["res"]}, A->B {outA}; with mistletoe on B: B->A {in1["res"]}, A->B {inA}");
                });
                Do(() => {
                    SetOption(WinterMistletoe.Truce, 0);
                    CustomOption.ShareOptionSelections();
                    WinterMistletoe.DiagNoHost = false;
                });
                _seq.Pause(1.5f);
                var m2 = Ask("q mistle");
                Judge("e4c", "mistletoe taken down at A and B (Sub 34)", () => {
                    var mine = Kv(Snap("mistle"));
                    return (mine["has"] == "0" && m2["has"] == "0", $"A has {mine["has"]} | B has {m2["has"]}");
                });
                Do(() => WinterMistletoe.DiagNoHost = true);

                // e5: Blizzard
                Do(() => WinterBlizzard.HostStorm(), 0.5f);
                _seq.Pause(7f);
                var w1 = Ask("q storm");
                Judge("e5", "blizzard runs at A and B with the same wind and length (Sub 37)", () => {
                    var mine = Kv(Snap("storm"));
                    bool ok = mine["active"] == "1" && w1["active"] == "1" && Gap(mine["wind"], w1["wind"]) <= 0.02f && mine["len"] == w1["len"]
                              && P(mine["strength"]) > 0.9f && P(w1["strength"]) > 0.9f;
                    return (ok, $"A wind {mine["wind"]} len {mine["len"]} strength {mine["strength"]} vision {mine["vision"]} | B wind {w1["wind"]} len {w1["len"]} strength {w1["strength"]} vision {w1["vision"]}");
                });
                Do(() => Shot("storm"));
                Ask("shot storm");
                Do(() => {
                    SetOption(WinterBlizzard.Storms, 0);
                    CustomOption.ShareOptionSelections();
                    WinterBlizzard.DiagNoHost = false;
                });
                _seq.Pause(1.5f);
                var w2 = Ask("q storm");
                Judge("e5b", "blizzard calmed at A and B (Sub 38)", () => {
                    var mine = Kv(Snap("storm"));
                    return (mine["active"] == "0" && w2["active"] == "0", $"A active {mine["active"]} | B active {w2["active"]}");
                });
                Do(() => WinterBlizzard.DiagNoHost = true);
            }

            private void Krampus() {
                Fresh();
                // A weit weg, der Krampus kommt 4,5 Einheiten neben B und laeuft zu ihm
                Place(() => _spawn + new Vector2(-4f, 0f), () => _spawn + new Vector2(1f, 0f));

                // c0: er gibt auf (Sub 22). Gefragt wird nach 1,2 s: kaeme die Nachricht nicht an, stuende er bei B noch,
                // weil B ihn sonst erst nach 4 s Funkstille von sich aus gehen laesst.
                Do(() => {
                    WinterKrampus.DiagTarget = 255;
                    WinterKrampus.DiagSpawn(_other.GetTruePosition() + new Vector2(8f, 0f));
                });
                _seq.Pause(0.8f);
                var g1 = Ask("q krampus");
                Do(() => AccessTools.Method(typeof(WinterKrampus), "HostGone").Invoke(null, new object[] { (byte)0 }));
                _seq.Pause(1.2f);
                var g2 = Ask("q krampus");
                Judge("c0", "the Krampus who gives up leaves at B too (Sub 22)", () => {
                    var mine = Kv(Snap("krampus"));
                    bool ok = g1["phase"] == "Waiting" && (g2["phase"] == "Leaving" || g2["phase"] == "None")
                              && (mine["phase"] == "Leaving" || mine["phase"] == "None");
                    return (ok, $"before: B {g1["phase"]} | 1.2 s after: A {mine["phase"]}, B {g2["phase"]}");
                });
                _seq.Pause(2f);
                Do(ResetLatches);
                Ask("reset");
                Do(() => {
                    WinterKrampus.DiagTarget = _bId;
                    WinterKrampus.DiagSpawn(_other.GetTruePosition() + new Vector2(4.5f, 0f));
                });
                _seq.Pause(1.2f);
                var k1 = Ask("q krampus");
                Judge("c1", "the Krampus appears at B where the host put him (Sub 20)", () => {
                    var mine = Kv(Snap("krampus"));
                    bool ok = k1["out"] == "1" && k1["phase"] == "Waiting" && Gap(mine["first"], k1["first"]) <= 0.05f;
                    return (ok, $"A {mine["phase"]} first {mine["first"]} | B {k1["phase"]} first {k1["first"]}");
                });
                _seq.Pause(2.2f);
                Do(() => Shot("krampus_walk"));
                var k2 = Ask("q krampus");
                Judge("c2", "B sees the Krampus walk along with the host (Sub 21)", () => {
                    var mine = Kv(Snap("krampus"));
                    bool ok = P(k2["path"]) > 0.6f && (k2["caught"] == "1" || Gap(mine["pos"], k2["pos"]) <= 1.2f);
                    return (ok, $"A pos {mine["pos"]} path {mine["path"]} {mine["phase"]} | B pos {k2["pos"]} path {k2["path"]} {k2["phase"]}");
                });
                _seq.Wait(() => WinterKrampus.Sacked == _bId, "the Krampus catching B", 15f);
                _seq.Pause(0.8f);
                var k3 = Ask("q krampus");
                Judge("c3", "B is caught and stuck: sacked at A and B (Sub 23)", () => {
                    bool ok = WinterKrampus.Sacked == _bId && k3["sacked"] == _bId.ToString() && k3["froze"] == "1";
                    return (ok, $"A sacked {WinterKrampus.Sacked} (B is {_bId}) | B sacked {k3["sacked"]} froze {k3["froze"]} frozen {k3["frozen"]} moveable {k3["moveable"]} phase {k3["phase"]}");
                });
                Ask("shot sack");
                _seq.Pause(3.0f);
                var k4 = Ask("q krampus");
                Judge("c3b", "B can move again after the catch scene", () => (k4["moveable"] == "1" && k4["frozen"] == "0" && k4["phase"] == "None",
                    $"B moveable {k4["moveable"]} frozen {k4["frozen"]} phase {k4["phase"]}"));
                Do(() => WinterKrampus.DiagTarget = 255);

                // Meeting 1 (selbst geoeffnet): B im Sack
                Do(() => _lp.CmdReportDeadBody(null), 0.5f);
                _seq.Wait(() => MeetingHud.Instance != null && MeetingHud.Instance.state == MeetingHud.VoteStates.NotVoted, "the meeting with the sacked player", 40f);
                _seq.Pause(1.5f);
                var mt = Ask("q meet");
                Judge("c4", "meeting: the sacked B is not votable at A and at B", () => {
                    var mine = Kv(Snap("meet"));
                    bool ok = mine["vfB"] == "252" && mt["vfB"] == "252" && mine["selB"] == "0" && mt["selB"] == "0" && mt["selA"] == "0" && mine["selA"] == "1"
                              && mine["tag"] == "1" && mt["tag"] == "1" && mine["mark"] == "1" && mt["mark"] == "1";
                    return (ok, $"A vfB {mine["vfB"]} tag {mine["tag"]} mark {mine["mark"]} select B {mine["selB"]} select A {mine["selA"]} | B vfB {mt["vfB"]} tag {mt["tag"]} mark {mt["mark"]} select self {mt["selB"]} select A {mt["selA"]}");
                });
                Do(() => Shot("meeting_sack"));
                Ask("shot meeting_sack");
                Do(() => MeetingHud.Instance.CmdCastVote(_aId, _bId));
                Ask(() => $"vote {_aId}");
                _seq.Pause(1.5f);
                Judge("c5", "host refuses a vote on the sacked player and a vote from him", () => {
                    var mine = Kv(Snap("meet"));
                    return (mine["didA"] == "0" && mine["vfB"] == "252", $"A's vote on B counted {mine["didA"]} (vfA {mine["vfA"]}), B's vote for A: vfB {mine["vfB"]}");
                });
                Do(() => MeetingHud.Instance.CmdCastVote(_aId, 253));
                _seq.Wait(() => MeetingHud.Instance == null || MeetingHud.Instance.state == MeetingHud.VoteStates.Results, "the results", 20f);
                Judge("c6", "the meeting reaches its results with only A voting (B counts as voted)", () =>
                    (MeetingHud.Instance != null && MeetingHud.Instance.state == MeetingHud.VoteStates.Results, $"state {(MeetingHud.Instance != null ? MeetingHud.Instance.state.ToString() : "no meeting")}"));
                CloseMeeting();
                var k5 = Ask("q krampus");
                Judge("c7", "after the meeting B is free again at A and B", () => (WinterKrampus.Sacked == 255 && k5["sacked"] == "255" && k5["moveable"] == "1",
                    $"A sacked {WinterKrampus.Sacked} | B sacked {k5["sacked"]} moveable {k5["moveable"]}"));

                // Meeting 2: das des Plans. Jetzt ist B wieder waehlbar.
                Do(() => { _releaseMeeting = true; Say("the plan's meeting is released"); }, 1f);
                _seq.Wait(() => MeetingHud.Instance != null && MeetingHud.Instance.state == MeetingHud.VoteStates.NotVoted, "the plan's meeting", 60f);
                var mt2 = Ask("q meet", 5f);
                Judge("c7b", "next meeting: B is votable again at A and B", () => {
                    var mine = Kv(Snap("meet"));
                    bool ok = mine["vfB"] != "252" && mt2["vfB"] != "252" && mine["selB"] == "1" && mt2["selA"] == "1" && mine["tag"] == "0" && mt2["tag"] == "0";
                    return (ok, $"A vfB {mine["vfB"]} select B {mine["selB"]} tag {mine["tag"]} | B vfB {mt2["vfB"]} select A {mt2["selA"]} tag {mt2["tag"]}");
                });
                _seq.Wait(() => MeetingHud.Instance == null && ExileController.Instance == null, "the end of the plan's meeting", 150f);
            }

            private void CloseMeeting() {
                _seq.Pause(5f);
                Do(() => {
                    var m = MeetingHud.Instance;
                    if (m != null && m.ProceedButton != null && m.ProceedButton.gameObject.activeInHierarchy) m.ProceedButton.OnClick.Invoke();
                });
                Ask("proceed");
                _seq.Wait(() => MeetingHud.Instance == null, "the meeting closing", 25f);
                Do(() => {
                    if (MeetingHud.Instance != null) { Say("meeting did not close, RpcClose"); MeetingHud.Instance.RpcClose(); }
                });
                _seq.Wait(RoundReady, "the round after the meeting at A", 60f);
                Ask("ready", 60f);
                _seq.Pause(1.0f);
            }

            private void Snowman() {
                _seq.Wait(RoundReady, "the round before the kill", 60f);
                Ask("ready", 60f);
                Place(() => _spawn, () => _spawn + new Vector2(1.6f, 0f));
                Do(ResetLatches);
                Ask("reset");
                Do(() => {
                    Say($"A kills B, body should snow over after {F(WinterExtras.Num(WinterExtras.SnowmanDelay, 6f))} s");
                    Helpers.MurderPlayer(_lp, _other, true);
                }, 0.3f);
                _seq.Pause(6f);
                Do(() => Shot("snowman"));
                var body = Ask("q body");
                Ask("shot snowman");
                Judge("f1", "after the kill the body becomes a snowman at A and B", () => {
                    var mine = Kv(Snap("body"));
                    bool ok = mine["snowman"] == "1" && body["snowman"] == "1" && mine["oldsprites"] == "0" && body["oldsprites"] == "0"
                              && P(mine["scaleY"]) > 0.1f && P(body["scaleY"]) > 0.1f;
                    return (ok, $"A bodies {mine["bodies"]} snowman {mine["snowman"]} scaleY {mine["scaleY"]} old pictures {mine["oldsprites"]} | B bodies {body["bodies"]} snowman {body["snowman"]} scaleY {body["scaleY"]} old pictures {body["oldsprites"]} B dead {body["dead"]}");
                });
            }

            // ------------------------------------------------------------ Rundenstart, Meeting und Rundenende des Plans anhalten
            private static Harmony _hold;
            private static bool _passing;

            private static void InstallHold() {
                if (_hold != null) return;
                try {
                    var t = AccessTools.TypeByName("DuoTest.DuoHost");
                    if (t == null) { Note("DuoTest plan not found, nothing held"); return; }
                    var pre = AccessTools.Method(typeof(Run), nameof(HoldPrefix));
                    _hold = new Harmony("unknowns.coldcase.extras.duohold");
                    foreach (var name in new[] { "StartRound", "MeetingTest", "EndRound" }) {
                        var m = AccessTools.Method(t, name);
                        if (m == null) { Note("DuoTest step not found: " + name); continue; }
                        _hold.Patch(m, prefix: new HarmonyMethod(pre));
                    }
                    Note("the plan's round start, meeting and round end wait for this test");
                } catch (Exception e) { Note("hold not installed: " + e.Message); }
            }

            private static bool HoldPrefix(MethodBase __originalMethod, object[] __args, ref IEnumerator __result) {
                if (_passing) return true;
                __result = HoldThen(__originalMethod, __args);
                return false;
            }

            private static IEnumerator HoldThen(MethodBase m, object[] args) {
                float t0 = Time.realtimeSinceStartup;
                float limit = m.Name == "StartRound" ? 120f : m.Name == "MeetingTest" ? 720f : 420f;
                Note($"the plan reached {m.Name}, held");
                bool Released() => _cur == null || (m.Name == "StartRound" ? _cur._releaseStart : m.Name == "MeetingTest" ? _cur._releaseMeeting : _cur._releaseEnd);
                while (Time.realtimeSinceStartup - t0 < limit && !Released()) yield return null;
                Note($"{m.Name} goes on after {F(Time.realtimeSinceStartup - t0)} s{(Time.realtimeSinceStartup - t0 >= limit ? " (time limit)" : "")}");
                IEnumerator inner = null;
                _passing = true;
                try { inner = m.Invoke(null, args) as IEnumerator; }
                catch (Exception e) { Note($"{m.Name} could not be started: {e.Message}"); }
                finally { _passing = false; }
                if (inner != null) yield return inner;
            }
        }
    }
}
