// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Copy of a file shared by several mods: change the original (Shared/FeaturePause.cs), not this one.

/*
 * FeaturePause - "Play without ..." next to the start button (D18, 2026-12-26).
 *
 * A mod whose features need the mod on every computer blocks the start while somebody lacks it. The host then had to
 * switch each role, mode and extra off by hand and on again later. This button does it for one round.
 *
 *   FeaturePause.Register("Halloween", Config, blocked, german, log, switches)    once in Load()
 *     blocked    true while the start is refused AND switching these features off would open it
 *     switches   FeaturePause.Option(() => SpawnRate) for an option of The Other Roles (off = its first value),
 *                FeaturePause.Own("treats", isOn, set) for a rule with a menu of its own
 *
 * One button for all mods (AppDomain "TORMods.FeaturePause", object[] { string name, Func<int> state, Action pause,
 * Action resume }; state 1 = blocked, 2 = paused): the mod that registered first draws it, only the host sees it.
 *
 * What was switched off is remembered in the config of the mod, so it also survives a crash. It comes back when the next
 * lobby of this host loads (after the round), or by the same button before. Only what is still off comes back: a value the
 * host changed in between stays. Options belong to a preset of The Other Roles, another preset waits for its own turn.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using TheOtherRoles;
using TMPro;
using UnityEngine;

namespace UnknownsColdCase
{
    internal static class FeaturePause
    {
        private const string Key = "TORMods.FeaturePause";

        public sealed class Switch
        {
            public Func<string> Id;
            public Func<bool> On;
            public Func<int> Value;
            public Action<int> Set;                  // 0 = off, else a value Value() gave before
            public bool Preset;                      // stored per preset of The Other Roles
        }

        private static ConfigEntry<string> memory;   // "preset=0|1785=3|treats=1", empty = nothing paused
        private static Func<bool> isBlocked, isGerman;
        private static Action<string> write;
        private static Switch[] all = Array.Empty<Switch>();
        private static object[] mine;
        private static List<object> table;

        public static Switch Option(Func<CustomOption> option) => new Switch
        {
            Id = () => option()?.id.ToString(),
            On = () => option() != null && option().selection > 0,
            Value = () => option()?.selection ?? 0,
            Set = v => SetOption(option(), v),
            Preset = true,
        };

        public static Switch Own(string id, Func<bool> on, Action<bool> set) => new Switch
        {
            Id = () => id, On = on, Value = () => on() ? 1 : 0, Set = v => set(v > 0),
        };

        public static void Register(string name, ConfigFile config, Func<bool> blocked, Func<bool> german, Action<string> log, params Switch[] switches)
        {
            memory = config.Bind("Lobby", "PausedFeatures", "", "Written by the mod: features the host switched off for one round, they come back in the next lobby.");
            isBlocked = blocked;
            isGerman = german;
            write = log;
            all = switches;
            mine = new object[] { name, (Func<int>)State, (Action)Pause, (Action)Resume };
            var domain = AppDomain.CurrentDomain;
            lock (domain)
            {
                table = domain.GetData(Key) as List<object>;
                if (table == null) domain.SetData(Key, table = new List<object>());
                table.Add(mine);
            }
        }

        // ---------------------------------------------------------------- the switches of this mod

        private static int State()
        {
            try
            {
                if (isBlocked() && all.Any(IsOn)) return 1;
                return string.IsNullOrEmpty(memory.Value) ? 0 : 2;
            }
            catch { return 0; }
        }

        private static bool IsOn(Switch s) { try { return s.On(); } catch { return false; } }

        private static void Pause()
        {
            var stored = Read();
            foreach (var s in all)
            {
                if (!IsOn(s)) continue;
                try
                {
                    stored[s.Id()] = s.Value();
                    s.Set(0);
                }
                catch (Exception e) { write($"[FeaturePause] {s.Id()} not switched off: {e.Message}"); }
            }
            stored["preset"] = CustomOption.preset;
            Store(stored);
            write($"[FeaturePause] off for this round: {memory.Value}");
        }

        private static void Resume()
        {
            var stored = Read();
            if (stored.Count == 0) { memory.Value = ""; return; }
            bool otherPreset = stored.TryGetValue("preset", out int preset) && preset != CustomOption.preset;
            var back = new List<string>();
            foreach (var s in all)
            {
                string id = s.Id();
                if (id == null || !stored.TryGetValue(id, out int value) || (s.Preset && otherPreset)) continue;
                stored.Remove(id);
                if (IsOn(s)) continue;                              // the host decided anew in the meantime
                try { s.Set(value); back.Add($"{id}={value}"); }
                catch (Exception e) { write($"[FeaturePause] {id} not switched on again: {e.Message}"); }
            }
            if (!otherPreset || stored.Count <= 1) stored.Clear();
            Store(stored);
            write($"[FeaturePause] back on: {string.Join(", ", back)}{(stored.Count > 0 ? $"; waiting for preset {preset + 1}: {memory.Value}" : "")}");
        }

        private static Dictionary<string, int> Read()
        {
            var d = new Dictionary<string, int>();
            foreach (var part in (memory.Value ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && int.TryParse(part.Substring(eq + 1), out int v)) d[part.Substring(0, eq)] = v;
            }
            return d;
        }

        private static void Store(Dictionary<string, int> d) => memory.Value = string.Join("|", d.Select(kv => $"{kv.Key}={kv.Value}"));

        // CustomOption.updateSelection saves and sends only while its settings page is open, and throws without one
        private static void SetOption(CustomOption o, int value)
        {
            if (o == null) return;
            o.selection = Math.Clamp(value, 0, o.selections.Length - 1);
            try { o.onChange?.Invoke(); } catch { }
            try
            {
                if (o.optionBehaviour != null && o.optionBehaviour is StringOption row)
                {
                    row.oldValue = row.Value = o.selection;
                    row.ValueText.text = o.selections[o.selection].ToString();
                }
            }
            catch { }
            if (o.entry != null) o.entry.Value = o.selection;
            CustomOption.ShareOptionChange((uint)o.id);
        }

        // ---------------------------------------------------------------- lobby

        private static bool freshLobby;
        private static long nextLook;
        private static GameObject button;
        private static TextMeshPro label;
        private static string shown;

        private static bool German { get { try { return isGerman(); } catch { return false; } } }

        [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
        private static class LobbyStart
        {
            public static void Postfix() { freshLobby = true; button = null; label = null; shown = null; nextLook = 0; }
        }

        [HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
        private static class LobbyUpdate
        {
            [HarmonyPriority(Priority.Last)]
            public static void Postfix(GameStartManager __instance)
            {
                if (mine == null) return;
                long now = Environment.TickCount64;
                if (now < nextLook) return;
                nextLook = now + 300;
                try { Look(__instance); }
                catch (Exception e)
                {
                    nextLook = now + 5000;
                    write($"[FeaturePause] {e.Message}");
                }
            }
        }

        private static void Look(GameStartManager lobby)
        {
            var ac = AmongUsClient.Instance;
            if (ac == null || PlayerControl.LocalPlayer == null || ac.NetworkMode == NetworkModes.FreePlay) return;
            if (freshLobby)
            {
                freshLobby = false;
                if (ac.AmHost && !string.IsNullOrEmpty(memory.Value)) Resume();
            }
            if (table.Count == 0 || !ReferenceEquals(table[0], mine)) return;       // another mod draws the button
            int want = 0;
            var names = new List<string>();
            if (ac.AmHost && lobby.startState == GameStartManager.StartingStates.NotStarting)
            {
                var states = Entries().Select(e => (Name: (string)e[0], State: ((Func<int>)e[1])())).ToList();
                want = states.Any(s => s.State == 1) ? 1 : states.Any(s => s.State == 2) ? 2 : 0;
                names = states.Where(s => want > 0 && s.State == want).Select(s => s.Name).ToList();
            }
            Show(lobby, want, string.Join(" & ", names));
        }

        private static List<object[]> Entries()
        {
            lock (AppDomain.CurrentDomain) return table.OfType<object[]>().Where(e => e.Length >= 4).ToList();
        }

        private static void Show(GameStartManager lobby, int want, string names)
        {
            if (want == 0)
            {
                if (button != null && button.activeSelf) button.SetActive(false);
                return;
            }
            var start = lobby.StartButton;
            if (start == null) return;
            if (button == null) Build(start);
            if (!button.activeSelf) button.SetActive(true);
            // right of START (the messages of the game cover the left side), whatever its parent is scaled to; its collider goes
            // off under an open panel (Forgotten Fixes), ours too
            var at = start.transform.position + new Vector3(2.42f, 0f, 0f);
            if ((button.transform.position - at).sqrMagnitude > 1e-4f) button.transform.position = at;
            var theirs = start.GetComponent<Collider2D>();
            var ours = button.GetComponent<Collider2D>();
            if (theirs != null && ours != null && ours.enabled != theirs.enabled) ours.enabled = theirs.enabled;
            string text = want == 1 ? (German ? $"Ohne {names}\nspielen" : $"Play without\n{names}")
                                    : (German ? $"{names}\nwieder an" : $"{names}\nback on");
            if (text == shown || label == null) return;
            shown = text;
            label.text = text;
        }

        private static void Build(PassiveButton start)
        {
            button = UnityEngine.Object.Instantiate(start.gameObject, start.transform.parent);
            button.name = "FeaturePauseButton";
            button.transform.localScale = start.transform.localScale * 0.72f;
            foreach (var t in button.GetComponentsInChildren<TextTranslatorTMP>(true)) UnityEngine.Object.DestroyImmediate(t);
            foreach (var a in button.GetComponentsInChildren<AspectPosition>(true)) UnityEngine.Object.DestroyImmediate(a);
            label = button.GetComponentInChildren<TextMeshPro>(true);
            if (label != null)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 1f;
                label.fontSizeMax = label.fontSize * 0.75f;
                label.enableWordWrapping = false;
                label.margin = Vector4.zero;
                label.alignment = TextAlignmentOptions.Center;
                // START has one line: its text box is too low for two, so ours fills the button
                var face = button.GetComponent<BoxCollider2D>();
                var box = label.rectTransform;
                if (face != null && box.lossyScale.x > 0f && box.lossyScale.y > 0f)
                {
                    var scale = button.transform.lossyScale;
                    box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
                    box.sizeDelta = new Vector2(face.size.x * scale.x * 0.9f / box.lossyScale.x, face.size.y * scale.y * 0.8f / box.lossyScale.y);
                    var middle = button.transform.TransformPoint(face.offset);
                    box.position = new Vector3(middle.x, middle.y, box.position.z);
                }
            }
            var press = button.GetComponent<PassiveButton>();
            press.OnClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            press.OnClick.AddListener((Action)Pressed);
            press.SetButtonEnableState(true);
            shown = null;
        }

        private static void Pressed()
        {
            try
            {
                var ac = AmongUsClient.Instance;
                if (ac == null || !ac.AmHost) return;
                var states = Entries().Select(e => (Entry: e, State: ((Func<int>)e[1])())).ToList();
                bool pause = states.Any(s => s.State == 1);
                foreach (var s in states)
                    if (s.State == (pause ? 1 : 2)) ((Action)s.Entry[pause ? 2 : 3])();
                nextLook = 0;
            }
            catch (Exception e) { write($"[FeaturePause] {e.Message}"); }
        }

        // self test of the mods: the same as the click
        internal static void DiagPress() => Pressed();
        internal static string DiagState() => $"state {State()}, memory '{memory?.Value}', button {(button != null && button.activeInHierarchy ? shown?.Replace("\n", " ") : "hidden")}";
    }
}
