// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * Christmas Cookies menu (2026-10-20, replaces the TOR options 1940-1943): one card with
 *   on/off, the deadly Burnt Cookie (on/off), cookies per meeting, how many meetings whole-round effects last, pickup range,
 *   one switch per cookie kind (which kinds show up) and one per effect (which effects go into the pot),
 *   the cookie bag, the impostors' Trick Cookie and the Sugar Shock (2026-10-21, WinterCookiesPlus.cs),
 *   "all on" / "all off" per list.
 * At least one kind and one effect stay on. With fewer active effects than active kinds the effects are
 * handed out twice (WinterCookies.EnsureMapping), so any combination is valid.
 *
 * Entry: an item in the UTS lobby menu (AppDomain contract "UTS.LobbyMenu.Add", order 61); without UTS a small
 * button of its own in the bottom-left lobby corner.
 * Only the host changes anything; guests see the same card read-only. The host's choice lives in
 * BepInEx/config/com.daunknown.unknownscoldcase.cookies.cfg and goes to everyone over module 246 Sub 45 (SubBase + 5):
 * when a player joins, on every change, when the game starts and with the first spawn of the round
 * (the spawn message itself also carries the active kinds and effects).
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Hazel;
using UnityEngine;
using UnityEngine.UI;

namespace UnknownsColdCase {
    internal sealed class CookieRules {
        public bool Enabled;
        public int Count = 6;
        public int Meetings = 1;
        public int Range = 1;
        public uint Kinds = CookieSettings.AllKinds;
        public ulong Effects = CookieSettings.AllEffects;
        public bool Poison = true;              // one Burnt Cookie per spawn
        public bool Bag = true;                 // carry up to two cookies, eat them later
        public bool Trick = true;               // impostors lay one Trick Cookie between two meetings
        public bool Shock = true;               // the third cookie between two meetings brings a Sugar Crash

        public CookieRules Clone() => (CookieRules)MemberwiseClone();

        public void Write(MessageWriter w) {
            w.Write(Enabled);
            w.Write((byte)Count);
            w.Write((byte)Meetings);
            w.Write((byte)Range);
            w.Write((ushort)Kinds);
            w.Write(Effects);
            w.Write(Poison);
            w.Write(Bag);
            w.Write(Trick);
            w.Write(Shock);
        }

        public static CookieRules Read(MessageReader r) => new CookieRules {
            Enabled = r.ReadBoolean(), Count = r.ReadByte(), Meetings = r.ReadByte(), Range = r.ReadByte(),
            Kinds = r.ReadUInt16(), Effects = r.ReadUInt64(), Poison = r.ReadBoolean(),
            Bag = r.ReadBoolean(), Trick = r.ReadBoolean(), Shock = r.ReadBoolean(),
        };

        public override string ToString() =>
            $"on {Enabled}, {Count} per meeting, {Meetings} meeting(s), range {Range}, kinds {Count1(Kinds)}/12, effects {Count1(Effects)}/{(int)CookieEffect.Count}, deadly {Poison}, bag {Bag}, trick {Trick}, shock {Shock}";
        internal static int Count1(ulong m) { int n = 0; while (m != 0) { n += (int)(m & 1); m >>= 1; } return n; }
    }

    internal static class CookieSettings {
        internal const uint AllKinds = (1u << WinterCookies.KindCount) - 1;
        internal static readonly ulong AllEffects = (1UL << (int)CookieEffect.Count) - 1;

        /// <summary>The rules that apply right now: the host's own, or the last ones the host sent.</summary>
        internal static CookieRules Current = new CookieRules();

        private static ConfigFile cfg;
        private static ConfigEntry<bool> cEnabled, cPoison, cBag, cTrick, cShock;
        private static ConfigEntry<int> cCount, cMeetings, cRange;
        private static ConfigEntry<string> cKindsOff, cEffectsOff;

        internal static void Load() {
            try {
                cfg = new ConfigFile(Path.Combine(Paths.ConfigPath, "com.daunknown.unknownscoldcase.cookies.cfg"), true);
                cEnabled = cfg.Bind("Christmas Cookies", "Enabled", false, "Cookies on the map (host setting, sent to everyone).");
                cCount = cfg.Bind("Christmas Cookies", "Cookies Per Meeting", 6, "How many cookies the host scatters at the start and after every meeting (1-20).");
                cMeetings = cfg.Bind("Christmas Cookies", "Round Effects Last Meetings", 1, "Whole-round effects end with this meeting after eating (1-3).");
                cRange = cfg.Bind("Christmas Cookies", "Pickup Range", 1, "0 short, 1 normal, 2 long.");
                cPoison = cfg.Bind("Christmas Cookies", "Deadly Cookie", true, "One Burnt Cookie per spawn: whoever eats it dies.");
                cBag = cfg.Bind("Christmas Cookies", "Cookie Bag", true, "Players carry up to two cookies and eat them later.");
                cTrick = cfg.Bind("Christmas Cookies", "Trick Cookie", true, "Impostors lay one Trick Cookie between two meetings: it always hinders.");
                cShock = cfg.Bind("Christmas Cookies", "Sugar Shock", true, "The third cookie between two meetings brings a Sugar Crash on top.");
                cKindsOff = cfg.Bind("Christmas Cookies", "Disabled Cookies", "", "Cookie kinds that do not show up, comma separated.");
                cEffectsOff = cfg.Bind("Christmas Cookies", "Disabled Effects", "", "Effects that are not in the pot, comma separated.");
                Current = FromConfig();
                ColdCasePlugin.Logger?.LogInfo($"{WinterCookies.LogPrefix} rules from the config: {Current}");
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"{WinterCookies.LogPrefix} config failed: {e}");
            }
        }

        private static CookieRules FromConfig() {
            var r = new CookieRules();
            if (cfg == null) return r;
            r.Enabled = cEnabled.Value;
            r.Count = Mathf.Clamp(cCount.Value, 1, 20);
            r.Meetings = Mathf.Clamp(cMeetings.Value, 1, 3);
            r.Range = Mathf.Clamp(cRange.Value, 0, 2);
            r.Poison = cPoison.Value;
            r.Bag = cBag.Value;
            r.Trick = cTrick.Value;
            r.Shock = cShock.Value;
            var koff = Split(cKindsOff.Value);
            r.Kinds = 0;
            for (int k = 0; k < WinterCookies.KindCount; k++) if (!koff.Contains(WinterCookies.KindNames[k])) r.Kinds |= 1u << k;
            var eoff = Split(cEffectsOff.Value);
            r.Effects = 0;
            for (int i = 0; i < (int)CookieEffect.Count; i++) if (!eoff.Contains(((CookieEffect)i).ToString())) r.Effects |= 1UL << i;
            if (r.Kinds == 0) r.Kinds = AllKinds;
            if (r.Effects == 0) r.Effects = AllEffects;
            return r;
        }

        private static HashSet<string> Split(string s) =>
            new HashSet<string>((s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));

        private static void Save() {
            if (cfg == null) return;
            var r = Current;
            cEnabled.Value = r.Enabled;
            cCount.Value = r.Count;
            cMeetings.Value = r.Meetings;
            cRange.Value = r.Range;
            cPoison.Value = r.Poison;
            cBag.Value = r.Bag;
            cTrick.Value = r.Trick;
            cShock.Value = r.Shock;
            cKindsOff.Value = string.Join(",", Enumerable.Range(0, WinterCookies.KindCount).Where(k => (r.Kinds & (1u << k)) == 0).Select(k => WinterCookies.KindNames[k]));
            cEffectsOff.Value = string.Join(",", Enumerable.Range(0, (int)CookieEffect.Count).Where(i => (r.Effects & (1UL << i)) == 0).Select(i => ((CookieEffect)i).ToString()));
            try { cfg.Save(); } catch { }
        }

        /// <summary>May this client change the rules? The host, or anybody outside an online lobby (menus, freeplay).</summary>
        internal static bool CanEdit() {
            var ac = AmongUsClient.Instance;
            if (ac == null) return true;
            try { if (ac.NetworkMode == NetworkModes.FreePlay) return true; } catch { }
            return ac.AmHost;
        }

        /// <summary>The host changed something in the menu.</summary>
        internal static void Changed() {
            if (!CanEdit()) return;
            if (Current.Kinds == 0) Current.Kinds = AllKinds;
            if (Current.Effects == 0) Current.Effects = AllEffects;
            Save();
            Broadcast();
        }

        internal static void Broadcast() {
            if (!WinterCookies.AmHost()) return;
            var r = Current.Clone();
            WinterCookies.Send(WinterCookies.SubRules, r.Write);
        }

        internal static void ApplyFromHost(CookieRules r) {
            r.Count = Mathf.Clamp(r.Count, 1, 20);
            r.Meetings = Mathf.Clamp(r.Meetings, 1, 3);
            r.Range = Mathf.Clamp(r.Range, 0, 2);
            bool changed = r.ToString() != Current.ToString() || r.Kinds != Current.Kinds || r.Effects != Current.Effects;
            Current = r;
            if (changed) {
                ColdCasePlugin.Logger?.LogInfo($"{WinterCookies.LogPrefix} rules from the host: {r}");
                CookieMenu.RefreshIfOpen();
            }
        }

        // ---- when to send ----
        private static float sendAt = -1f, resendAt;
        internal static void Tick() {
            if (!ColdCaseFrame.AmHost) return;
            float t = Time.realtimeSinceStartup;
            if (sendAt > 0f && t >= sendAt) { sendAt = -1f; Broadcast(); }
            // in the lobby every 20 s as a safety net (a guest whose join message got lost)
            if (t >= resendAt && WinterCookies.Live(LobbyBehaviour.Instance)) { resendAt = t + 20f; Broadcast(); }
        }

        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
        static class JoinedPatch {
            public static void Postfix() {
                try {
                    // the host plays by its own config; a guest waits for the host (off until then)
                    if (WinterCookies.AmHost()) { Current = FromConfig(); sendAt = Time.realtimeSinceStartup + 1f; }
                    else Current = new CookieRules();
                    CookieMenu.Close();
                } catch { }
            }
        }

        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnPlayerJoined))]
        static class PlayerJoinedPatch {
            public static void Postfix() { if (WinterCookies.AmHost()) sendAt = Time.realtimeSinceStartup + 2f; }
        }

        [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
        static class BeginGamePatch {
            public static void Postfix() { try { Broadcast(); } catch { } }
        }
    }

    /// <summary>The card itself (screen-space canvas in WinterUI's look).</summary>
    internal static class CookieMenu {
        private static GameObject root;
        internal static bool IsOpen => root != null;

        internal static void Toggle() { if (root != null) Close(); else Open(); }

        internal static void Close() {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
        }

        internal static void RefreshIfOpen() { if (root != null) { Close(); Open(); } }

        private static string T(string en, string de) => WinterCookies.De() ? de : en;
        private static readonly string[] RangeNames = { "Short", "Normal", "Long" };
        private static readonly string[] RangeNamesDe = { "Kurz", "Normal", "Weit" };

        private const float W = 1580f, H = 1010f, Pad = 34f;

        internal static void Open() {
            try {
                Close();
                bool edit = CookieSettings.CanEdit();
                var r = CookieSettings.Current;
                root = WinterUI.Canvas("WinterCookiesMenu", 9500, true);
                WinterUI.Backdrop(root, Close);
                var card = WinterUI.CenterPanel(root, new Vector2(W, H));
                float y = WinterUI.Title(card, "Christmas Cookies", 16f, 34f, WinterCookies.Theme);
                // the cookie tin (cookie_menu_icon.png): right of the title tab, in the game look left of the X
                if (WinterGameSkin.Ready)
                    Icon(card, CookieFx.MenuIcon(), new Vector2(-70f, -WinterUI.FrameW - 6f), 72f, new Vector2(1, 1));
                else
                    Icon(card, CookieFx.MenuIcon(), new Vector2(WinterUI.FrameW + 18f + Mathf.Clamp(14 * 34f * 0.62f + 90f, 260f, 760f) + 14f, -WinterUI.FrameW - 6f), 72f,
                         new Vector2(0, 1));
                WinterUI.CloseButton(card, "", Close);
                WinterUI.Text(card, edit
                        ? T("Host settings: saved and sent to every player.", "Host-Einstellungen: gespeichert und an alle Spieler geschickt.")
                        : T("Read only: the host decides.", "Nur lesen: der Host entscheidet."),
                    18f, edit ? WinterUI.Muted : WinterUI.Warn, new Vector2(Pad + 560f, -36f), new Vector2(700f, 30f));

                Action Do(Action change) => () => {
                    if (!CookieSettings.CanEdit()) return;
                    change();
                    CookieSettings.Changed();
                    RefreshIfOpen();
                };

                // ---- general row ----
                y -= 14f;
                float x = Pad;
                WinterUI.Button(card, r.Enabled ? T("On", "An") : T("Off", "Aus"), new Vector2(x, y), new Vector2(170f, 56f),
                    r.Enabled ? On : WinterUI.Grey, Do(() => r.Enabled = !r.Enabled), out _, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1));
                x += 200f;
                Stepper(card, ref x, y, T("Cookies per meeting", "Plätzchen pro Meeting"), r.Count.ToString(),
                    Do(() => r.Count = Mathf.Max(1, r.Count - 1)), Do(() => r.Count = Mathf.Min(20, r.Count + 1)), edit);
                Stepper(card, ref x, y, T("Round effects last", "Rundeneffekte halten"), r.Meetings + (r.Meetings == 1 ? T(" meeting", " Meeting") : T(" meetings", " Meetings")),
                    Do(() => r.Meetings = Mathf.Max(1, r.Meetings - 1)), Do(() => r.Meetings = Mathf.Min(3, r.Meetings + 1)), edit);
                WinterUI.Text(card, T("Pickup range", "Aufhebe-Reichweite"), 18f, WinterUI.Muted, new Vector2(x, y + 2f), new Vector2(240f, 24f));
                WinterUI.Button(card, (WinterCookies.De() ? RangeNamesDe : RangeNames)[Mathf.Clamp(r.Range, 0, 2)], new Vector2(x, y - 22f), new Vector2(200f, 44f),
                    On, Do(() => r.Range = (r.Range + 1) % 3), out _, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1));
                x += 230f;
                WinterUI.Text(card, T("Deadly cookie", "Tödliches Plätzchen"), 18f, WinterUI.Muted, new Vector2(x, y + 2f), new Vector2(300f, 24f));
                var pb = WinterUI.Button(card, "Burnt Cookie", new Vector2(x, y - 22f), new Vector2(300f, 44f),
                    r.Poison ? new Color(0.42f, 0.22f, 0.62f) : WinterUI.Grey, Do(() => r.Poison = !r.Poison), out var ptxt,
                    new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), 19f);
                ptxt.rectTransform.offsetMin = new Vector2(46f, 0f);
                if (!r.Poison) ptxt.color = WinterUI.Muted;
                var pic = new GameObject("Icon");
                pic.transform.SetParent(pb.transform, false);
                var prt = WinterUI.Rect(pic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f));
                prt.anchoredPosition = new Vector2(6f, 0f);
                prt.sizeDelta = new Vector2(40f, 40f);
                var pimg = pic.AddComponent<Image>();
                pimg.sprite = CookieFx.KindSprite(WinterCookies.PoisonKind);
                pimg.preserveAspect = true;
                pimg.raycastTarget = false;
                y -= 82f;

                // ---- rules on top (2026-10-21) ----
                x = Pad;
                RuleToggle(card, ref x, y, T("Cookie tin (2)", "Plätzchendose (2)"), r.Bag, Do(() => r.Bag = !r.Bag));
                RuleToggle(card, ref x, y, T("Trick Cookie (impostors)", "Trick Cookie (Impostoren)"), r.Trick, Do(() => r.Trick = !r.Trick));
                RuleToggle(card, ref x, y, T("Sugar Shock (3rd cookie)", "Zuckerschock (3. Plätzchen)"), r.Shock, Do(() => r.Shock = !r.Shock));
                y -= 64f;

                // ---- cookie kinds ----
                y = Section(card, y, T("Cookies", "Plätzchen") + $"  ({CookieRules.Count1(r.Kinds)}/12)",
                    Do(() => r.Kinds = CookieSettings.AllKinds), Do(() => r.Kinds = 1u));
                const int kCols = 6;
                float kw = (W - 2 * Pad - (kCols - 1) * 12f) / kCols;
                for (int k = 0; k < WinterCookies.KindCount; k++) {
                    int kk = k;
                    bool on = (r.Kinds & (1u << k)) != 0;
                    var pos = new Vector2(Pad + (k % kCols) * (kw + 12f), y - (k / kCols) * 62f);
                    var b = WinterUI.Button(card, WinterCookies.KindNames[k], pos, new Vector2(kw, 52f), on ? On : WinterUI.Grey,
                        Do(() => { uint m = r.Kinds ^ (1u << kk); if (m != 0) r.Kinds = m; }), out var txt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), 19f);
                    txt.rectTransform.offsetMin = new Vector2(52f, 0f);
                    if (!on) txt.color = WinterUI.Muted;
                    var icon = new GameObject("Icon");
                    icon.transform.SetParent(b.transform, false);
                    var irt = WinterUI.Rect(icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f));
                    irt.anchoredPosition = new Vector2(8f, 0f);
                    irt.sizeDelta = new Vector2(44f, 44f);
                    var img = icon.AddComponent<Image>();
                    img.sprite = CookieFx.KindSprite(k);
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    if (!on) img.color = new Color(1f, 1f, 1f, 0.45f);
                }
                y -= 2 * 62f + 18f;

                // ---- effects ----
                int eOn = CookieRules.Count1(r.Effects), kOn = CookieRules.Count1(r.Kinds);
                string note = eOn < kOn ? T($"  fewer effects than cookies: some are handed out twice", $"  weniger Effekte als Sorten: manche werden doppelt vergeben") : "";
                y = Section(card, y, T("Effects", "Effekte") + $"  ({eOn}/{(int)CookieEffect.Count}){note}",
                    Do(() => r.Effects = CookieSettings.AllEffects), Do(() => r.Effects = 1UL << (int)CookieEffect.SugarRush));
                const int eCols = 8;
                float ew = (W - 2 * Pad - (eCols - 1) * 12f) / eCols;
                for (int i = 0; i < (int)CookieEffect.Count; i++) {
                    int ii = i;
                    bool on = (r.Effects & (1UL << i)) != 0;
                    var pos = new Vector2(Pad + (i % eCols) * (ew + 12f), y - (i / eCols) * 43f);
                    var col = on ? Dim(CookieFx.Tint((CookieEffect)i)) : WinterUI.Grey;
                    WinterUI.Button(card, CookieFx.Name((CookieEffect)i), pos, new Vector2(ew, 36f), col,
                        Do(() => { ulong m = r.Effects ^ (1UL << ii); if (m != 0) r.Effects = m; }), out var txt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), 16f);
                    if (!on) txt.color = WinterUI.Muted;
                }
                y -= ((int)CookieEffect.Count + eCols - 1) / eCols * 43f;
                WinterUI.Text(card, T("Green: helps, red: hinders, purple: odd. The effect of each kind is drawn anew every round.",
                                          "Grün: hilft, Rot: stört, Lila: seltsam. Welche Sorte was bewirkt, wird jede Runde neu gelost."),
                    16f, WinterUI.Muted, new Vector2(Pad, y - 6f), new Vector2(W - 2 * Pad, 26f));
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogWarning($"{WinterCookies.LogPrefix} menu failed: {e}");
                Close();
            }
        }

        private static void RuleToggle(GameObject card, ref float x, float y, string label, bool on, Action flip) {
            WinterUI.Button(card, label, new Vector2(x, y), new Vector2(360f, 48f), on ? On : WinterUI.Grey, flip,
                out var txt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), 19f);
            if (!on) txt.color = WinterUI.Muted;
            x += 380f;
        }

        // "on" in the game look is the settings window's own teal plate; the drawn look keeps its green
        private static Color On => WinterGameSkin.Ready ? WinterUI.Teal : WinterUI.Green;

        private static Color Dim(Color c) => new Color(c.r * 0.62f, c.g * 0.62f, c.b * 0.62f, 1f);

        private static void Stepper(GameObject card, ref float x, float y, string label, string value, Action minus, Action plus, bool edit) {
            WinterUI.Text(card, label, 18f, WinterUI.Muted, Fast.V2(x, y + 2f), Fast.V2(300f, 24f));
            var c = edit ? WinterUI.Teal : WinterUI.Grey;
            WinterUI.Button(card, "-", Fast.V2(x, y - 22f), Fast.V2(50f, 44f), c, minus, out _, Fast.V2(0, 1), Fast.V2(0, 1), Fast.V2(0, 1), 30f);
            WinterUI.ValueBox(card, value, Fast.V2(x + 58f, y - 22f), Fast.V2(146f, 44f));
            WinterUI.Button(card, "+", Fast.V2(x + 212f, y - 22f), Fast.V2(50f, 44f), c, plus, out _, Fast.V2(0, 1), Fast.V2(0, 1), Fast.V2(0, 1), 30f);
            x += 310f;
        }

        // A section heading with "all on" / "all off"; returns the y below it.
        private static float Section(GameObject card, float y, string title, Action allOn, Action allOff) {
            WinterUI.SectionBar(card, title, new Vector2(Pad, y), W - 2 * Pad - 340f, 760f);
            float bx = -Pad;
            WinterUI.Button(card, T("All off", "Alle aus"), new Vector2(bx, y + 2f), new Vector2(150f, 38f), WinterUI.Grey, allOff,
                out _, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), 18f);
            WinterUI.Button(card, T("All on", "Alle an"), new Vector2(bx - 162f, y + 2f), new Vector2(150f, 38f), On, allOn,
                out _, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), 18f);
            return y - 48f;
        }

        // ---- entry: the UTS lobby menu, or our own corner button ----
        private const string AddKey = "UTS.LobbyMenu.Add";
        private static bool registered;
        private static float nextTry, lobbySince = -1f;
        private static GameObject fallback;

        internal static void Tick() {
            try {
                bool open = Fast.Alive(root);
                if (open && Input.GetKeyDown(KeyCode.Escape)) { Close(); open = false; }
                bool ship = Fast.Alive(ShipStatus.Instance);
                if (ship || !Fast.Alive(LobbyBehaviour.Instance)) {
                    if (lobbySince >= 0f || Fast.Alive(fallback) && fallback.activeSelf) {
                        lobbySince = -1f;
                        if (Fast.Alive(fallback)) fallback.SetActive(false);
                    }
                    if (open && ship && !WinterCookiesDiag.On) Close();
                    return;
                }
                if (registered && !Fast.Alive(fallback)) { if (lobbySince < 0f) lobbySince = Time.realtimeSinceStartup; return; }
                if (lobbySince < 0f) lobbySince = Time.realtimeSinceStartup;
                if (!registered && Time.realtimeSinceStartup >= nextTry) {
                    nextTry = Time.realtimeSinceStartup + 1f;
                    TryRegister();
                }
                bool wantFallback = !registered && Time.realtimeSinceStartup - lobbySince > 3f;
                if (wantFallback && fallback == null) BuildFallback();
                if (fallback != null && fallback.activeSelf != wantFallback) fallback.SetActive(wantFallback);
            } catch { }
        }

        private static void TryRegister() {
            try {
                if (AppDomain.CurrentDomain.GetData(AddKey) is not Action<string, int, Func<bool>, Func<string>, Action, Color> add) return;
                add("coldcase.cookies", 61,
                    () => LobbyBehaviour.Instance != null,
                    () => "Christmas Cookies" + (CookieSettings.Current.Enabled ? T(" (on)", " (an)") : ""),
                    Open, WinterCookies.Theme);
                registered = true;
                if (fallback != null) { UnityEngine.Object.Destroy(fallback); fallback = null; }
                ColdCasePlugin.Logger?.LogInfo($"{WinterCookies.LogPrefix} menu entry added to the UTS lobby menu.");
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{WinterCookies.LogPrefix} lobby menu entry failed: {e.Message}"); registered = true; }
        }

        private static void Icon(GameObject parent, Sprite sprite, Vector2 pos, float size, Vector2 anchor) {
            if (sprite == null) return;
            var go = new GameObject("MenuIcon");
            go.transform.SetParent(parent.transform, false);
            var rt = WinterUI.Rect(go, anchor, anchor, anchor);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static void BuildFallback() {
            try {
                fallback = WinterUI.Canvas("WinterCookiesButton", 9000, false);
                float x = 20f;
                try { if (AppDomain.CurrentDomain.GetData("UTS.LobbyButtons.NextFreeX") is float f && f > 0f) x = f; } catch { }
                var b = WinterUI.Button(fallback, "Christmas Cookies", new Vector2(x, 20f), new Vector2(270f, 58f), WinterCookies.Theme, Toggle,
                    out var txt, Vector2.zero, Vector2.zero, Vector2.zero, 22f);
                txt.rectTransform.offsetMin = new Vector2(48f, 0f);
                Icon(b, CookieFx.MenuIcon(), new Vector2(6f, 0f), 46f, new Vector2(0, 0.5f));

            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogWarning($"{WinterCookies.LogPrefix} lobby button failed: {e.Message}");
            }
        }
    }
}
