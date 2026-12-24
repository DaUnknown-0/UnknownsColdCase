// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterCostumes - full-body winter costume hats (2026-11-06: Krampus, Snowman, Gingerbread, Yeti, Christmas Sweater) with
 *   - an idle loop (up to 16 frames) and a 12-frame walk loop on the crewmate's own run cycle,
 *   - a back layer and a ladder pose,
 *   - optional accent masks tinted in the wearer's colour (hw_<key>_acc_N),
 *   - a frame-by-frame kill cutscene per costume in the vanilla kill-overlay slot (none drawn yet, the playback is ready).
 *
 * Cold Case's own costume engine (as of 2026-11-05; Cold Case is standalone, user 2026-11-05). Not part of it: costume
 * locks, live extra legs, masquerades, corpse costumes and map scenes. The hats go through UC's registration path (UCHats' private ResolveHatsDirectory / Register / SetBounceNode by
 * reflection); their files in TheOtherHats are called UC_CC_<key>*.png. Setup runs from a HarmonyPrepare of the kill
 * hook, which this plugin's PatchAll calls during Load().
 *
 * Kill cutscenes play ONLY when the killer is wearing the matching costume, on a normal field kill that no role cutscene
 * has already claimed, and only if the HOST has them on (option 2200, then one per costume from 2201).
 *
 * WinterCostumes.Preview("<key>") plays a cutscene locally as if the local player had just been killed.
 */

using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Unity.IL2CPP.Utils;
using TheOtherRoles;
using TheOtherRoles.Modules.CustomHats;
using UnityEngine;
using UnknownsCollection;

namespace UnknownsColdCase {
    public static class WinterCostumes {
        private const string Res = "UnknownsColdCase.Resources.hats.";
        private const float HatFps = 10f;
        private const float KillFps = 15f;
        private const int IdleFrames = 16;
        private const int WalkFrames = 12;     // = the 12 sprites of the crewmate's own run cycle
        // Which walk frame the run cycle starts on. The painted legs are tied to the crewmate's
        // own run animation; if the legs look out of step in a playtest, this is the one knob.
        private const int WalkPhaseOffset = 0;

        private sealed class Costume {
            public string Key;          // file key of the hat frames  (hw_<Key>_...)
            public string KillKey;      // file key of the kill frames (hk_<KillKey>_...); null = no cutscene (vanilla kill)
            public string Name;         // hat name in the shop
            public string HatId;
            public int KillFrames;
            public int[] Flashes;       // frames on which the red band flashes
            public float KillHold;      // seconds the last kill frame stays up before the overlay closes (0 = closes right away)
            public bool HasLegs;        // walk loop has painted legs -> hide the back layer while running
            public Sprite[] Idle, Walk;
            public bool HasAccent;      // highlight masks (hw_<Key>_acc_N) that are tinted in the wearer's colour
            public Sprite[] IdleAcc, WalkAcc, ClimbAcc;
            public bool FramesTried, MoveFramesTried;
            public KillScene[] Alt;     // further cutscenes of this costume; one of all is picked at random
            public bool HidesBody;      // the image IS the figure: body, skin and visor cosmetic are hidden (WinterBody.BodylessHats)
            public bool NoLiveBob;      // no walk bob at all: idle frames while walking, sync held while alive (User 2026-10-24)
            public bool KillerLayers;   // the main cutscene shows the crewmate under the costume in the KILLER's colour (u*/o* layers)
            // Still walk (spider, 2026-10-17): the crewmate keeps its idle pose while moving (no run
            // animation, no bob, StillWalkPatch) and the costume plays its own walk loop on its own clock,
            // WalkFps frames per second, as many frames as hw_<Key>_walk_N exist (painted on the idle pose).
            public bool StillWalk;
            public float WalkFps = HatFps;
            public float IdleFps = HatFps;   // own idle clock (Weeping Angel: 16 GPT frames tell a little story, 10 fps was too hectic)
            // Take-off (Weeping Angel flies, User 2026-10-26): the first WalkIntro walk frames rise from the ground and play once
            // when the wearer starts moving, then the rest loops; on stopping they play backwards (landing) before the idle frames.
            public int WalkIntro;
            // Online costume (2026-10-30): listed in the asset repository's extra/costumes.json, pictures in Package.
            public bool Online;
            public string Package;
        }

        private sealed class KillScene {
            public string Key;          // file key (hk_<Key>_...)
            public int Frames;
            public int[] Flashes;
            public float Hold;          // seconds the last frame stays up (Costume.KillHold)
            public bool Killer;         // has the u*/o* layers (crewmate under / parts over the costume, killer's colour)
        }

        private static readonly Dictionary<Costume, KillScene> mainScene = new();

        /// <summary>The costume's own cutscene or one of its alternatives. <paramref name="key"/> names
        /// one exactly (preview); otherwise every kill draws afresh. The cutscene only ever plays on
        /// the victim's client, so the draw needs no syncing.</summary>
        private static KillScene PickScene(Costume c, string key = null) {
            if (!mainScene.TryGetValue(c, out var main))
                mainScene[c] = main = new KillScene { Key = c.KillKey, Frames = c.KillFrames, Flashes = c.Flashes, Hold = c.KillHold, Killer = c.KillerLayers };
            if (c.Alt == null || c.Alt.Length == 0) return main;
            if (key != null) return c.Alt.FirstOrDefault(x => x.Key == key) ?? main;
            int i = UnityEngine.Random.Range(0, c.Alt.Length + 1);
            return i == 0 ? main : c.Alt[i - 1];
        }

        // Not readonly: online costumes (ColdCaseExtraCostumes) are appended at runtime, after the options were created, so
        // they never shift an option ID. The order of this table decides the option IDs: new costumes always go to the end.
        // A costume whose main picture is not in the DLL yet (hw_<key>_1.png) is simply not registered.
        private static Costume[] Costumes = {
            // 2026-11-06 (User 05.11.: "Die Skins, die du vorgeschlagen hast, alle einbauen", Winter in Cold Case, drawn by GPT,
            // first only standing and walking). Accent = the wearer's colour on scarf, sweater pattern and the like.
            // 2026-11-06 (User: "Skin genau auf der Laufanimation malen, continuous motion"): GPT paints each costume on the
            // game's own 12 run frames and the standing pose (villa_qwen/run_template.py, costume_set.py), so walk frame k sits
            // exactly on run frame k. The image is the whole figure, the crewmate underneath is hidden (HidesBody).
            new Costume { Key = "krampus", KillKey = null, Name = "Winter Krampus", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "snowman", KillKey = null, Name = "Winter Snowman", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "gingerbread", KillKey = null, Name = "Winter Gingerbread", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "yeti", KillKey = null, Name = "Winter Yeti", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "xmassweater", KillKey = null, Name = "Winter Christmas Sweater", HasLegs = false, HasAccent = true, HidesBody = true },
            // 2026-11-06, second set (User picked Santa, Elf, Nutcracker, Snow Queen): same pipeline, gpt/costume_winter2. Accent =
            // coat and hat, tunic and hat, uniform jacket, cape, plus the visible crewmate body.
            new Costume { Key = "santa", KillKey = null, Name = "Winter Santa Claus", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "elf", KillKey = null, Name = "Winter Elf", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "nutcracker", KillKey = null, Name = "Winter Nutcracker", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "snowqueen", KillKey = null, Name = "Winter Snow Queen", HasLegs = false, HasAccent = true, HidesBody = true },
            // 2026-11-08, sets three and four (User picked all twelve in the costume shop page, drawn by GPT): same pipeline,
            // gpt/costume_winter3 and costume_winter4. Accent = the parts drawn cyan in the lineup plus the visible crewmate body.
            new Costume { Key = "snowglobe", KillKey = null, Name = "Winter Snow Globe", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "skipatrol", KillKey = null, Name = "Winter Ski Patrol", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "gondola", KillKey = null, Name = "Winter Gondola", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "marketstall", KillKey = null, Name = "Winter Market Stall", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "lucia", KillKey = null, Name = "Winter Saint Lucia", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "conductor", KillKey = null, Name = "Winter Night Conductor", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "jackfrost", KillKey = null, Name = "Winter Jack Frost", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "xmastree", KillKey = null, Name = "Winter Christmas Tree", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "giftbox", KillKey = null, Name = "Winter Gift Box", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "tomte", KillKey = null, Name = "Winter Tomte", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "lumberjack", KillKey = null, Name = "Winter Lumberjack", HasLegs = false, HasAccent = true, HidesBody = true },
            new Costume { Key = "sweep", KillKey = null, Name = "Winter Chimney Sweep", HasLegs = false, HasAccent = true, HidesBody = true },
        };

        // ==================== host options (2026-10-07) ====================
        //
        // The host decides for the whole lobby whether the costume cutscenes play at all and which of them (TOR settings,
        // General tab, block "Unknown's Cold Case"). 2200 is the header, one toggle per costume WITH a cutscene from 2201
        // (ID-Registry.md: 2200-2299 belong to Cold Case). Only created once the first costume has a kill scene.
        public static CustomOption Anims;
        private static readonly Dictionary<string, CustomOption> perCostume = new();

        private static void CreateOptions() {
            try {
                if (!Costumes.Any(c => c.KillKey != null)) return;
                var g = CustomOption.CustomOptionType.General;
                Anims = CustomOption.Create(2200, g, "Winter Costume Kill Animations", true, null, true, null, "Unknown's Cold Case");
                int id = 2201;
                foreach (var c in Costumes) {
                    if (c.KillKey == null) continue;
                    if (id == 2220) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase] no free option id for {c.Name}"); continue; }
                    perCostume[c.Key] = CustomOption.Create(id++, g, "Kill Animation: " + c.Name.Replace("Winter ", ""), true, Anims);
                }
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"[ColdCase] CreateOptions failed: {e}");
            }
        }

        private static bool On(CustomOption o, bool fallback) {
            try { return o == null ? fallback : o.getBool(); } catch { return fallback; }
        }

        private static bool Enabled => On(Anims, true) && ColdCaseHandshake.HostHasColdCase();
        private static bool CostumeEnabled(Costume c) => Enabled && (!perCostume.TryGetValue(c.Key, out var o) || On(o, true));

        private static readonly Dictionary<string, Costume> ByHatName = new();
        private static readonly Dictionary<string, Costume> ByHatId = new();

        /// <summary>Kostuem-Schluessel ("sadako", "xeno" ...) zu einer Hut-Id, sonst null (Rauswurf-Sonderszenen).</summary>
        internal static string CostumeKeyOfHat(string hatId) =>
            hatId != null && ByHatId.TryGetValue(hatId, out var c) ? c.Key : null;
        private static readonly HashSet<string> OwnFiles = new();

        private static bool setupDone;
        private static bool loggedAnimError, loggedKillError;
        private static Action<HatParent> setBounceNode;
        private static Func<string, Sprite> loadHatSprite;

        // ==================== setup ====================

        private static void Setup() {
            if (setupDone) return;
            setupDone = true;
            CreateOptions();
            try {
                const BindingFlags priv = BindingFlags.NonPublic | BindingFlags.Static;
                var hats = typeof(UCHats);
                var mDir = hats.GetMethod("ResolveHatsDirectory", priv);
                var mRegister = hats.GetMethod("Register", priv);
                var mBounce = hats.GetMethod("SetBounceNode", priv);
                if (mDir == null || mRegister == null) {
                    ColdCasePlugin.Logger?.LogWarning("[ColdCase] UCHats helpers not found - costumes skipped.");
                    return;
                }
                if (mBounce != null) setBounceNode = (Action<HatParent>)Delegate.CreateDelegate(typeof(Action<HatParent>), mBounce);
                loadHatSprite = LoadHatSprite;
                hatsDir = mDir; hatsRegister = mRegister;
                registerHats = () => RegisterHats(mDir, mRegister);

                var harmony = new Harmony("daunknown.unknownscoldcase.costumes");
                var dl = AccessTools.Method(typeof(CustomHatManager), "GenerateDownloadList");
                if (dl != null)
                    harmony.Patch(dl, postfix: new HarmonyMethod(AccessTools.Method(typeof(WinterCostumes), nameof(StripOwnFiles))));
                var late = AccessTools.Method(typeof(HatParent), nameof(HatParent.LateUpdate));
                if (late != null)
                    harmony.Patch(late, postfix: new HarmonyMethod(AccessTools.Method(typeof(WinterCostumes), nameof(HatLateUpdate))));

                UCFx.RegisterTick(Tick);
                UCFx.RegisterReset(ResetAll);
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogError($"[ColdCase] setup failed: {ex}");
                return;
            }
            // The frames live in the asset packages (ColdCaseAssets): the hats join the shop right away on a normal
            // start, otherwise once the download is done. Without the packages there are no costumes at all.
            if (!ColdCaseAssets.Ready("hats_"))
                ColdCasePlugin.Logger?.LogInfo("[ColdCase] costume hats wait for their asset packages.");
            ColdCaseAssets.WhenReady("hats_", () => registerHats());
        }

        private static Action registerHats;
        private static MethodInfo hatsDir, hatsRegister;

        /// <summary>Costume hats are in the shop (their asset packages are there and the registration went through).</summary>
        internal static bool HatsRegistered { get; private set; }

        private static void RegisterHats(MethodInfo mDir, MethodInfo mRegister) {
            try {
                string dir = mDir.Invoke(null, null) as string;
                if (dir == null) {
                    ColdCasePlugin.Logger?.LogWarning("[ColdCase] hats directory not resolved - costumes skipped.");
                    return;
                }

                var pending = new List<CustomHat>();
                var byName = new Dictionary<string, Costume>();
                foreach (var c in Costumes) {
                    if (c.Online) continue;                          // online costumes register on their own (RegisterOnline)
                    var hat = MakeHat(dir, c);
                    if (hat == null) continue;
                    pending.Add(hat);
                    byName[c.Name] = c;
                }
                if (pending.Count == 0) return;
                if (!(bool)mRegister.Invoke(null, new object[] { pending })) return;
                Adopt(pending, byName);
                HatsRegistered = true;
                KickTorHatLoader();
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] registered {ByHatName.Count} costume hat(s).");
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogError($"[ColdCase] costume registration failed: {ex}");
            }
            RegisterOnline();
        }

        // One costume as a TOR hat: main picture, back and ladder picture written into TheOtherHats.
        private static CustomHat MakeHat(string dir, Costume c) {
            bool Extract(string res, string file) => ExtractIfNeeded(dir, Res + res, file);
            string main = $"UC_CC_{c.Key}.png", back = $"UC_CC_{c.Key}_back.png", climb = $"UC_CC_{c.Key}_climb.png";
            // TOR draws the registered hat itself (cosmetics menu, meeting icons) with the 450-wide calibration:
            // costumes on a wider canvas ship a 450 cut-out as hw_<key>_main.png (2026-10-26)
            string mainRes = ColdCaseAssets.Exists(Res + $"hw_{c.Key}_main.png") ? $"hw_{c.Key}_main.png" : $"hw_{c.Key}_1.png";
            if (!Extract(mainRes, main)) return null;
            bool backOk = ColdCaseAssets.Exists(Res + $"hw_{c.Key}_back.png") && Extract($"hw_{c.Key}_back.png", back);
            bool climbOk = ColdCaseAssets.Exists(Res + $"hw_{c.Key}_climb.png") && Extract($"hw_{c.Key}_climb.png", climb);
            OwnFiles.Add(main); OwnFiles.Add(back); OwnFiles.Add(climb);
            var hat = new CustomHat {
                Name = c.Name, Author = "DaUnknown-0", Package = "Unknown's Cold Case",
                Resource = main, Adaptive = false, Bounce = true, Behind = backOk,
            };
            if (backOk) hat.BackResource = back;
            if (climbOk) hat.ClimbResource = climb;
            return hat;
        }

        // Register removes hats that lost a name collision from the list it was handed.
        private static void Adopt(List<CustomHat> registered, Dictionary<string, Costume> byName) {
            foreach (var hat in registered) {
                if (!byName.TryGetValue(hat.Name, out var c)) continue;
                c.HatId = UCHats.HatIdOf(c.Name);
                ByHatName[c.Name] = c;
                if (c.HidesBody) WinterBody.BodylessHats.Add(c.Name);
                ByHatId[c.HatId] = c;
            }
            hatKinds.Clear();
        }

        // ==================== online costumes (2026-10-30) ====================
        //
        // User: "so, dass ich später einfach Kostüme hinzufügen kann, ohne Updates zu benötigen". ColdCaseExtraCostumes
        // reads extra/costumes.json from the asset repository and hands every entry over here; its pictures come in their
        // own package. Such a costume joins the shop once the regular costumes are registered AND its package is
        // verified. No host option of its own (option IDs must stay fixed): its kill scene follows the main toggle.

        private static readonly List<Costume> onlineWaiting = new();

        internal static bool KnowsCostume(string key, string name) =>
            Costumes.Any(c => c.Key == key || c.Name == name || (c.KillKey != null && c.KillKey == key));

        internal static void AddOnline(ColdCaseExtraCostumes.Def d) {
            var known = Costumes.FirstOrDefault(c => c.Online && c.Key == d.Key);
            if (known != null) { UpdateOnline(known, d); return; }
            if (KnowsCostume(d.Key, d.Name)) {
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] online costume '{d.Key}' clashes with a known costume, skipped.");
                return;
            }
            var c = new Costume {
                Key = d.Key, Name = d.Name, Online = true, Package = d.Package,
                HasLegs = d.HasLegs, HasAccent = d.HasAccent, HidesBody = d.HidesBody, NoLiveBob = d.NoLiveBob,
                StillWalk = d.StillWalk, WalkFps = d.WalkFps, IdleFps = d.IdleFps, WalkIntro = d.WalkIntro,
                KillKey = d.KillFrames > 0 ? d.KillKey ?? d.Key : null, KillFrames = d.KillFrames, Flashes = d.Flashes, KillHold = d.KillHold,
                KillerLayers = d.KillerLayers, Alt = AltScenes(d),
            };
            Costumes = Costumes.Append(c).ToArray();
            RefreshStillWalk();
            lock (onlineWaiting) onlineWaiting.Add(c);
            ColdCaseAssets.WhenReady(d.Package, RegisterOnline);
        }

        // Reload (lobby join, /loadwinter): the same key again. Behaviour applies at once; a new package replaces the old
        // one once it is verified (frames reloaded, the shop picture rewritten). A new name needs a restart (hat IDs come from it).
        private static void UpdateOnline(Costume c, ColdCaseExtraCostumes.Def d) {
            c.HasLegs = d.HasLegs; c.HasAccent = d.HasAccent; c.NoLiveBob = d.NoLiveBob; c.StillWalk = d.StillWalk;
            c.WalkFps = d.WalkFps; c.IdleFps = d.IdleFps; c.WalkIntro = d.WalkIntro;
            SetKill(c, d);
            RefreshStillWalk();
            if (d.Name != c.Name) ColdCasePlugin.Logger?.LogInfo($"[ColdCase] online costume '{c.Key}' renamed to '{d.Name}': takes effect after a restart.");
            if (d.Package == c.Package) return;
            string old = c.Package;
            ColdCaseAssets.WhenReady(d.Package, () => {
                if (c.Package != old) return;                                  // overtaken by an even newer package
                c.Package = d.Package;
                ColdCaseAssets.RemoveExtra(old);
                ReloadCostume(c);
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] online costume '{c.Key}' updated to {d.Package}.");
            });
        }

        private static KillScene[] AltScenes(ColdCaseExtraCostumes.Def d) =>
            d.Alt?.Select(a => new KillScene { Key = a.Key, Frames = a.Frames, Flashes = a.Flashes, Hold = a.Hold, Killer = a.Killer }).ToArray();

        private static void SetKill(Costume c, ColdCaseExtraCostumes.Def d) {
            if (d.KillFrames > 0) {
                c.KillKey = d.KillKey ?? c.KillKey ?? d.Key ?? c.Key;
                c.KillFrames = d.KillFrames; c.Flashes = d.Flashes; c.KillHold = d.KillHold; c.KillerLayers = d.KillerLayers;
            }
            if (d.Alt != null) c.Alt = AltScenes(d);
            mainScene.Remove(c);
        }

        // Pictures changed: the frames load afresh the next time the hat is drawn (the old ones stay until then, a few MB
        // per update and session), TOR's hat data is renewed. Kill scenes need nothing: EndSequence drops every picture and
        // the next kill reads them through ColdCaseAssets again.
        private static void ReloadCostume(Costume c) {
            c.FramesTried = c.MoveFramesTried = false;
            c.Idle = c.Walk = c.IdleAcc = c.WalkAcc = c.ClimbAcc = null;
            mainScene.Remove(c);
            try {
                string dir = hatsDir?.Invoke(null, null) as string;
                if (dir != null) MakeHat(dir, c);                              // rewrites UC_CC_<key>*.png for the next start
            } catch { }
            RefreshTorHat(c);
        }

        /// <summary>Update packages arrived or went away (file names like "hats.hw_freddy_1.png"): reload what they touch.</summary>
        internal static void ResourcesChanged(List<string> files) {
            int n = 0;
            foreach (var c in Costumes) {
                string prefix = $"hats.hw_{c.Key}_";
                if (!files.Any(f => f.StartsWith(prefix, StringComparison.Ordinal))) continue;
                ReloadCostume(c);
                n++;
            }
            ColdCasePlugin.Logger?.LogInfo($"[ColdCase] update: {files.Count} file(s) changed, {n} costume(s) reloaded; kill scenes use the new pictures from the next kill.");
        }

        // Tweaks of built-in costumes. The values from the DLL are kept once, so a tweak that leaves the list reverts
        // without a restart.
        private static readonly Dictionary<Costume, Costume> tweakBase = new();

        internal static void ApplyTweaks(List<ColdCaseExtraCostumes.Tweak> tweaks) {
            foreach (var kv in tweakBase) CopyTweakable(kv.Value, kv.Key);
            foreach (var t in tweaks) {
                var c = Costumes.FirstOrDefault(x => !x.Online && x.Key == t.Key);
                if (c == null) { ColdCasePlugin.Logger?.LogInfo($"[ColdCase] tweak for unknown costume '{t.Key}' skipped."); continue; }
                if (!tweakBase.ContainsKey(c)) { var b = new Costume(); CopyTweakable(c, b); tweakBase[c] = b; }
                c.WalkFps = t.WalkFps ?? c.WalkFps; c.IdleFps = t.IdleFps ?? c.IdleFps; c.WalkIntro = t.WalkIntro ?? c.WalkIntro;
                c.HasAccent = t.HasAccent ?? c.HasAccent; c.HasLegs = t.HasLegs ?? c.HasLegs; c.NoLiveBob = t.NoLiveBob ?? c.NoLiveBob;
                c.StillWalk = t.StillWalk ?? c.StillWalk; c.HidesBody = t.HidesBody ?? c.HidesBody;
                if (t.Kill != null) SetKill(c, t.Kill);
            }
            foreach (var c in tweakBase.Keys) {
                mainScene.Remove(c);
                if (c.HatId == null) continue;
                if (c.HidesBody) WinterBody.BodylessHats.Add(c.Name); else WinterBody.BodylessHats.Remove(c.Name);
                // accent masks and walk frames depend on these flags: load them again
                c.FramesTried = c.MoveFramesTried = false;
                c.Idle = c.Walk = c.IdleAcc = c.WalkAcc = c.ClimbAcc = null;
            }
            RefreshStillWalk();
            hatKinds.Clear();
            if (tweaks.Count > 0 || tweakBase.Count > 0) ColdCasePlugin.Logger?.LogInfo($"[ColdCase] {tweaks.Count} costume tweak(s) applied.");
        }

        private static void CopyTweakable(Costume from, Costume to) {
            to.WalkFps = from.WalkFps; to.IdleFps = from.IdleFps; to.WalkIntro = from.WalkIntro;
            to.HasAccent = from.HasAccent; to.HasLegs = from.HasLegs; to.NoLiveBob = from.NoLiveBob;
            to.StillWalk = from.StillWalk; to.HidesBody = from.HidesBody;
            to.KillKey = from.KillKey; to.KillFrames = from.KillFrames; to.Flashes = from.Flashes;
            to.KillHold = from.KillHold; to.KillerLayers = from.KillerLayers; to.Alt = from.Alt;
        }

        // 2026-10-30 (the first bat lacked a back image and needed a restart): TOR reads a hat's pictures only when it
        // registers the hat and derives InFront from the back image, and with InFront the back layer stays off, so the
        // costume code does not animate (HatLateUpdateCore). A new package therefore also renews TOR's view data and
        // InFront, and rebuilds the hats players wear right now. Open wardrobe chips follow the next time the tab opens.
        private static void RefreshTorHat(Costume c) {
            try {
                if (c.HatId == null) return;                                   // not registered yet: RegisterOnline reads the new files
                var cache = AccessTools.Field(typeof(CustomHatManager), "ViewDataCache")?.GetValue(null) as Dictionary<string, HatViewData>;
                if (cache == null || !cache.TryGetValue(c.Name, out var view) || view == null) {
                    ColdCasePlugin.Logger?.LogWarning($"[ColdCase] online costume '{c.Key}': TOR's hat data not found, new pictures after a restart.");
                    return;
                }
                string mainRes = ColdCaseAssets.Exists(Res + $"hw_{c.Key}_main.png") ? $"hw_{c.Key}_main.png" : $"hw_{c.Key}_1.png";
                var main = LoadHatSprite(Res + mainRes);
                if (main != null) { view.MainImage = main; view.FloorImage = main; }
                var back = ColdCaseAssets.Exists(Res + $"hw_{c.Key}_back.png") ? LoadHatSprite(Res + $"hw_{c.Key}_back.png") : null;
                view.BackImage = back;
                var climb = ColdCaseAssets.Exists(Res + $"hw_{c.Key}_climb.png") ? LoadHatSprite(Res + $"hw_{c.Key}_climb.png") : null;
                if (climb != null) { view.ClimbImage = climb; view.LeftClimbImage = climb; }
                if (HatManager.InstanceExists)
                    foreach (var data in HatManager.Instance.allHats)
                        if (data != null && data.name == c.Name) { data.InFront = back == null; break; }
                foreach (var pc in PlayerControl.AllPlayerControls.ToArray()) {
                    var worn = pc != null && pc.cosmetics != null ? pc.cosmetics.hat : null;
                    if (worn != null && worn.Hat != null && worn.Hat.name == c.Name) worn.PopulateFromViewData();
                }
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] online costume '{c.Key}': TOR's hat data renewed (back image {(back != null ? "yes" : "no")}).");
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] online costume '{c.Key}': refreshing TOR's hat failed: {ex.Message}");
            }
        }

        // Main thread (ColdCaseAssets.Tick / RegisterHats): every waiting online costume whose package is there.
        private static void RegisterOnline() {
            if (!HatsRegistered || hatsDir == null || hatsRegister == null) return;
            List<Costume> due;
            lock (onlineWaiting) {
                due = onlineWaiting.Where(c => ColdCaseAssets.PackageReady(c.Package)).ToList();
                foreach (var c in due) onlineWaiting.Remove(c);
            }
            if (due.Count == 0) return;
            try {
                string dir = hatsDir.Invoke(null, null) as string;
                if (dir == null) return;
                var pending = new List<CustomHat>();
                var byName = new Dictionary<string, Costume>();
                foreach (var c in due) {
                    var hat = MakeHat(dir, c);
                    if (hat == null) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase] online costume '{c.Key}': main picture missing, skipped."); continue; }
                    pending.Add(hat);
                    byName[c.Name] = c;
                }
                if (pending.Count == 0 || !(bool)hatsRegister.Invoke(null, new object[] { pending })) return;
                Adopt(pending, byName);
                KickTorHatLoader();
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] online costume(s) in the shop: {string.Join(", ", pending.Select(h => h.Name))}.");
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogError($"[ColdCase] online costume registration failed: {ex}");
            }
        }

        // TOR moves UnregisteredHats into the HatManager on GetHatById until the list is empty once, then never again
        // (HatManagerPatches.isLoaded). Hats that arrive later (download finished mid-session) need that pass once more.
        private static void KickTorHatLoader() {
            try {
                var t = typeof(CustomHatManager).Assembly.GetType("TheOtherRoles.Modules.CustomHats.Patches.HatManagerPatches");
                var f = t?.GetField("isLoaded", BindingFlags.NonPublic | BindingFlags.Static);
                if (f != null && f.GetValue(null) is bool loaded && loaded) {
                    f.SetValue(null, false);
                    ColdCasePlugin.Logger?.LogInfo("[ColdCase] costume hats arrived after TOR's hat loading, adding them now.");
                }
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] late hat registration: {ex.Message}");
            }
        }

        private static void StripOwnFiles(List<string> __result) {
            try { __result?.RemoveAll(f => OwnFiles.Contains(f)); } catch { }
        }

        // Embedded (icons) or from the asset packages (all costume and kill frames, ColdCaseAssets).
        private static byte[] ReadResource(string logicalName) => ColdCaseAssets.Read(logicalName);

        // Writes the embedded PNG into TheOtherHats when it is missing or differs (UCHats' rule:
        // a normal start does no I/O beyond one read, new artwork still refreshes the file).
        private static bool ExtractIfNeeded(string dir, string resourceName, string fileName) {
            try {
                byte[] data = ReadResource(resourceName);
                if (data == null) {
                    ColdCasePlugin.Logger?.LogWarning($"[ColdCase] embedded resource missing: {resourceName}");
                    return false;
                }
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, fileName);
                if (File.Exists(path)) {
                    var existing = File.ReadAllBytes(path);
                    if (existing.Length == data.Length && existing.SequenceEqual(data)) return true;
                }
                File.WriteAllBytes(path, data);
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] wrote {fileName}.");
                return true;
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogError($"[ColdCase] could not extract {fileName}: {ex.Message}");
                return false;
            }
        }

        // Same calibration as UCHats.LoadHatSprite / TOR's CreateHatSprite: pivot (0.53, 0.575) and
        // pixelsPerUnit = texture.width * 0.375, DXT5 without a CPU copy (the hat-memory diet).
        // 2026-10-26: frames may be WIDER than the 450x562 hat canvas (tails or tentacles at real crewmate
        // size): the scale then comes from the height (base width = height * 450/562) and the extra width is padding
        // on both sides, so a 450x562 frame behaves exactly as before.
        private static Sprite LoadHatSprite(string logicalName) => LoadHatSprite(logicalName, true);

        private static Sprite LoadHatSprite(string logicalName, bool highQuality) {
            try {
                byte[] data = ReadResource(logicalName);
                if (data == null) return null;
                var texture = new Texture2D(2, 2, TextureFormat.ARGB32, true);
                if (!ImageConversion.LoadImage(texture, data, false)) { UnityEngine.Object.Destroy(texture); return null; }
                try { texture.Compress(highQuality); } catch { }
                texture.Apply(false, true);
                float baseW = Mathf.Min(texture.width, texture.height * (450f / 562f));
                float pivotX = ((texture.width - baseW) * 0.5f + 0.53f * baseW) / texture.width;
                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(pivotX, 0.575f), baseW * 0.375f);
                if (sprite == null) return null;
                texture.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                return sprite;
            } catch (Exception ex) {
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] sprite load failed ({logicalName}): {ex.Message}");
                return null;
            }
        }

        // Plain sprite from this assembly (the role's button icon), cached per file.
        private static readonly Dictionary<string, Sprite> iconCache = new();
        internal static Sprite LoadIcon(string file, float pixelsPerUnit) {
            if (iconCache.TryGetValue(file, out var cached) && cached != null) return cached;
            try {
                byte[] data = ReadResource(Res + file);
                if (data == null) return null;
                var tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (!ImageConversion.LoadImage(tex, data, false)) return null;
                tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
                sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                iconCache[file] = sprite;
                return sprite;
            } catch { return null; }
        }

        // ==================== hat animation (idle / walk) ====================

        // 2026-10-26 (User: "sehr, sehr langer Freeze beim ersten Laden der Hüte" in the hats tab): the shop shows every
        // costume at once and this used to load all their frames right there on the main thread (~850 pictures in one go).
        // Now the arrays are set up empty and HatFrameLoader fills them, a few milliseconds per game frame (idle frames of
        // every costume first, then the accent masks). Until a picture is there the hat keeps the one it shows.
        // 0.1.3.23 (User: game crashed): 0.1.3.21 decoded the pictures on a worker thread into raw pixel arrays; the worker
        // ran far ahead of the uploads and the managed heap grew from 90 to 900 MB (2.2 GB process, 32 bit). Now Unity
        // decodes on the main thread again (native memory, one picture per frame), and walk frames, walk masks and body
        // frames are only loaded once a real player wears the costume (the wardrobe only shows the idle loop).
        private static void EnsureFrames(Costume c) {
            if (c.FramesTried) return;
            c.FramesTried = true;
            if (!ColdCaseAssets.Exists(Res + $"hw_{c.Key}_1.png")) {
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] {c.Name}: idle frames missing - hat stays static.");
                return;
            }
            // up to 16 idle frames, as many as exist (2026-10-30: the bat stands on a single picture)
            int idleCount = 1;
            while (idleCount < IdleFrames && ColdCaseAssets.Exists(Res + $"hw_{c.Key}_{idleCount + 1}.png")) idleCount++;
            c.Idle = new Sprite[idleCount];
            HatFrameLoader.Want(c.Idle, idleCount, i => Res + $"hw_{c.Key}_{i + 1}.png", 0);
            // Optional: without the masks the costume simply shows no player colour.
            if (c.HasAccent && ColdCaseAssets.Exists(Res + $"hw_{c.Key}_acc_1.png")) {
                c.IdleAcc = new Sprite[idleCount];
                HatFrameLoader.Want(c.IdleAcc, idleCount, i => Res + $"hw_{c.Key}_acc_{i + 1}.png", 2);
            }
        }

        /// <summary>Walk, walk accent and body frames: only for a costume a real player wears.</summary>
        private static void EnsureMoveFrames(Costume c) {
            if (c.MoveFramesTried || c.Idle == null) return;
            c.MoveFramesTried = true;
            // the wearer's colour on the ladder picture (2026-12-24: every costume was grey while climbing)
            if (c.HasAccent && ColdCaseAssets.Exists(Res + $"hw_{c.Key}_climb_acc.png")) {
                c.ClimbAcc = new Sprite[1];
                HatFrameLoader.Want(c.ClimbAcc, 1, _ => Res + $"hw_{c.Key}_climb_acc.png", 3);
            }
            int walkCount = WalkFrames;
            if (c.StillWalk) {
                // own loop: as many frames as the resources hold (up to 96)
                walkCount = 0;
                while (walkCount < 96 && ColdCaseAssets.Exists(Res + $"hw_{c.Key}_walk_{walkCount + 1}.png")) walkCount++;
            }
            if (walkCount > 0) {
                var walk = new Sprite[walkCount];
                HatFrameLoader.Want(walk, walkCount, i => Res + $"hw_{c.Key}_walk_{i + 1}.png", 1);
                if (c.HasAccent && ColdCaseAssets.Exists(Res + $"hw_{c.Key}_walk_acc_1.png")) {
                    c.WalkAcc = new Sprite[walkCount];
                    HatFrameLoader.Want(c.WalkAcc, walkCount, i => Res + $"hw_{c.Key}_walk_acc_{i + 1}.png", 3);
                }
                c.Walk = walk;
            }
        }

        /// <summary>Loads the costume frames without a freeze and without a memory spike (see EnsureFrames).</summary>
        private static class HatFrameLoader {
            private sealed class Job { public Sprite[] Arr; public int Index; public string Path; public int Stage; public long Order; }
            private const float BudgetMs = 4f;
            private static readonly List<Job> todo = new();
            private static long order;
            private static int uploaded;
            private static float mainMs;
            private static bool tickOn;

            internal static void Want(Sprite[] arr, int count, Func<int, string> path, int stage) {
                for (int i = 0; i < count; i++) todo.Add(new Job { Arr = arr, Index = i, Path = path(i), Stage = stage, Order = order++ });
                if (!tickOn) { tickOn = true; UCFx.RegisterTick(Tick); }
            }

            // at least one picture per frame, more while the budget lasts; the lowest stage first, in request order
            private static void Tick() {
                if (todo.Count == 0) return;
                float t0 = Time.realtimeSinceStartup;
                do {
                    int best = 0;
                    for (int i = 1; i < todo.Count; i++)
                        if (todo[i].Stage < todo[best].Stage || (todo[i].Stage == todo[best].Stage && todo[i].Order < todo[best].Order)) best = i;
                    var job = todo[best];
                    todo.RemoveAt(best);
                    float t1 = Time.realtimeSinceStartup;
                    var sp = LoadHatSprite(job.Path, false);
                    if (sp != null && job.Index < job.Arr.Length) job.Arr[job.Index] = sp;
                    mainMs += (Time.realtimeSinceStartup - t1) * 1000f;
                    uploaded++;
                } while (todo.Count > 0 && (Time.realtimeSinceStartup - t0) * 1000f < BudgetMs);
                if (todo.Count == 0) {
                    ColdCasePlugin.Logger?.LogInfo($"[ColdCase] costume frames loaded: {uploaded} pictures, {mainMs:F0} ms on the main thread in total");
                    uploaded = 0; mainMs = 0f;
                }
            }
        }

        // ---- accent layer: the costume's highlights in the wearer's colour ----
        //
        // A whole-figure costume covers the crewmate, so the player colour cannot show through
        // anywhere. Its highlights (scarf, sweater pattern, bobble) are
        // therefore a second sprite per frame: a white mask whose alpha is the highlight strength.
        // It sits as a child renderer right in front of the hat's front layer, with the same
        // material, flip and mask settings, tinted in the body colour of whoever wears the hat.
        private sealed class Accent {
            public HatParent Hat;                    // keeps the wrapper, so the pointer used as key stays taken
            public SpriteRenderer Sr;
            public IntPtr Sprite, Material;          // last written state: only changes go to the renderer
            public bool Flip, On;
            public SpriteMaskInteraction Mask;
            public int SortLayer, SortOrder, Layer;
            public Color Tint;
            public float FullAt;                     // next complete write (in case somebody else touched the renderer)
        }
        private static readonly Dictionary<IntPtr, Accent> accents = new();

        private const string AccentName = "ColdCaseAccent";

        private static void HideAccent(HatParent hat) {
            if (accents.Count == 0 || !Fast.Alive(hat)) return;
            if (accents.TryGetValue(hat.Pointer, out var a) && Fast.Alive(a.Sr)) { a.On = false; if (a.Sr.enabled) a.Sr.enabled = false; return; }
            // not (or no longer) in the map: an accent object left on the hat must not keep showing an old mask
            var front = hat.FrontLayer;
            if (!Fast.Alive(front) || front.transform.childCount == 0) return;
            var left = FindAccent(front);
            if (left != null && left.enabled) left.enabled = false;
        }

        // 2026-10-30 (User screenshot: Predator with the pink Thing tentacles and the Angel Ghost halo on top): the map used
        // to be cleared at 256 entries (every wardrobe chip counts), but the accent objects stayed on the hats, still
        // enabled with the last costume's mask, and a second one was added. Now the map only drops destroyed entries,
        // and a hat's existing accent object is always reused (and any extra one removed).
        private static SpriteRenderer FindAccent(SpriteRenderer front) {
            SpriteRenderer found = null;
            var t = front.transform;
            for (int i = t.childCount - 1; i >= 0; i--) {
                var ch = t.GetChild(i);
                if (ch == null || ch.name != AccentName) continue;
                var r = ch.GetComponent<SpriteRenderer>();
                if (found == null && r != null) { found = r; continue; }
                UnityEngine.Object.Destroy(ch.gameObject);
            }
            return found;
        }

        private static void ShowAccent(HatParent hat, SpriteRenderer front, Sprite sprite, float now) {
            var id = hat.Pointer;
            if (!accents.TryGetValue(id, out var a) || !Fast.Alive(a.Sr)) {
                if (accents.Count > 256)
                    foreach (var dead in accents.Where(kv => !Fast.Alive(kv.Value.Sr)).Select(kv => kv.Key).ToList()) accents.Remove(dead);
                var sr = FindAccent(front);
                if (sr == null) {
                    var go = new GameObject(AccentName) { layer = front.gameObject.layer };
                    go.transform.SetParent(front.transform, false);
                    go.transform.localPosition = Fast.V3(0f, 0f, -0.0002f);
                    sr = go.AddComponent<SpriteRenderer>();
                }
                accents[id] = a = new Accent { Hat = hat, Sr = sr };
            }
            var r = a.Sr;
            bool full = now >= a.FullAt;
            var pic = Fast.Alive(sprite) ? sprite.Pointer : IntPtr.Zero;
            if (full || pic != a.Sprite) { a.Sprite = pic; r.sprite = sprite; }
            bool flip = front.flipX;
            if (full || flip != a.Flip) { a.Flip = flip; r.flipX = flip; }
            var fm = front.sharedMaterial;
            var mat = Fast.Alive(fm) ? fm.Pointer : IntPtr.Zero;
            if (full || mat != a.Material) { a.Material = mat; r.sharedMaterial = fm; }
            var mask = front.maskInteraction;
            if (full || mask != a.Mask) { a.Mask = mask; r.maskInteraction = mask; }
            int sortLayer = front.sortingLayerID, sortOrder = front.sortingOrder;
            if (full || sortLayer != a.SortLayer) { a.SortLayer = sortLayer; r.sortingLayerID = sortLayer; }
            if (full || sortOrder != a.SortOrder) { a.SortOrder = sortOrder; r.sortingOrder = sortOrder; }
            int layer = front.gameObject.layer;
            if (full || layer != a.Layer) { a.Layer = layer; r.gameObject.layer = layer; }
            Color body = Fast.White;
            try {
                int colorId = hat.matProperties.ColorId;
                var bodies = Palette.PlayerColors;
                if (bodies != null && colorId >= 0 && colorId < bodies.Length) body = bodies[colorId];
            } catch { }
            // The game drives the front layer's alpha for ghosts and invisibility - follow it.
            body.a = front.color.a;
            if (full || body.r != a.Tint.r || body.g != a.Tint.g || body.b != a.Tint.b || body.a != a.Tint.a) { a.Tint = body; r.color = body; }
            if (full || !a.On) { a.On = true; r.enabled = true; }
            if (full) a.FullAt = now + 0.2f;
        }

        // HatParent -> wearing player. Shop previews and the lobby dummy have none (always idle).
        // Key: native pointer; the entry keeps the hat's wrapper, so the address stays taken.
        private static readonly Dictionary<IntPtr, (HatParent hat, PlayerControl pc, float recheck)> owners = new();

        // ---- no walk bob for a living wearer (Angel Ghost) ----
        // The bob is SpriteAnimNodeSync snapping the front layer to the head node of the run cycle. While the wearer
        // is alive and off the ladder the sync is switched off, but only while he stands still, so the picture stays
        // at its idle height. As a ghost (own float animation) or on a ladder it runs as usual.
        private static readonly HashSet<int> heldBob = new();

        private static PowerTools.SpriteAnimNodeSync SyncOf(HatParent hat) {
            try { return hat.SpriteSyncNode != null ? hat.SpriteSyncNode : hat.GetComponent<PowerTools.SpriteAnimNodeSync>(); } catch { return null; }
        }

        private static void HoldBob(HatParent hat) {
            try {
                var sync = SyncOf(hat);
                if (sync == null) return;
                var pc = OwnerOf(hat);
                bool alive = pc != null && pc.Data != null && !pc.Data.IsDead && !pc.onLadder;
                if (alive) {
                    if (sync.enabled && !StillWalkMoving(pc)) { sync.enabled = false; heldBob.Add(hat.GetInstanceID()); }
                } else if (!sync.enabled) {
                    sync.enabled = true;
                    heldBob.Remove(hat.GetInstanceID());
                }
            } catch { }
        }

        private static void ReleaseBob(HatParent hat) {
            if (heldBob.Count == 0 || !heldBob.Remove(hat.GetInstanceID())) return;
            try { var sync = SyncOf(hat); if (sync != null) sync.enabled = true; } catch { }
        }

        private static PlayerControl OwnerOf(HatParent hat) {
            var id = hat.Pointer;
            if (owners.TryGetValue(id, out var e) && (Fast.Alive(e.pc) || Time.time < e.recheck)) return e.pc;
            PlayerControl pc = null;
            try { pc = hat.GetComponentInParent<PlayerControl>(); } catch { }
            if (owners.Count > 256) owners.Clear();
            owners[id] = (hat, pc, Time.time + 2f);
            return pc;
        }

        // Runs after TOR's LateUpdatePrefix (which skips the original for cached custom hats), so
        // this is the last writer of the sprite in the frame - same slot UCHats uses for its hats.
        private static void HatLateUpdate(HatParent __instance) {
            if (!Fast.Alive(__instance)) return;
            bool accentShown = false;
            try {
                var kind = KindOf(__instance.Hat);
                WinterBody.Handle(__instance, kind.Bodyless);
                accentShown = HatLateUpdateCore(__instance, kind.C);
            } catch (Exception ex) {
                if (!loggedAnimError) {
                    loggedAnimError = true;
                    ColdCasePlugin.Logger?.LogError($"[ColdCase] hat animation failed (logged once): {ex}");
                }
            }
            // Any other hat, the corpse pose, a hidden front layer: no highlights.
            if (!accentShown) {
                try { HideAccent(__instance); } catch { }
            }
        }

        // What a hat means to this file, asked once per hat: reading a name builds two strings per call, and this runs for
        // every hat on screen in every frame. The entry keeps the HatData wrapper, so its address stays taken.
        // Cleared whenever costumes are registered or tweaked.
        private sealed class HatKind { public HatData Data; public Costume C; public bool Bodyless; }
        private static readonly HatKind noHat = new();
        private static readonly Dictionary<IntPtr, HatKind> hatKinds = new();

        private static HatKind KindOf(HatData hat) {
            if (!Fast.Alive(hat)) return noHat;
            var key = hat.Pointer;
            if (hatKinds.TryGetValue(key, out var k)) return k;
            string name = hat.name;
            k = new HatKind { Data = hat };
            if (name != null) {
                ByHatName.TryGetValue(name, out k.C);
                k.Bodyless = WinterBody.BodylessHats.Contains(name);
            }
            return hatKinds[key] = k;
        }

        // Returns whether the accent layer is showing for this hat in this frame.
        private static bool HatLateUpdateCore(HatParent __instance, Costume c) {
            bool ours = c != null;
            if (!ours || !c.NoLiveBob) ReleaseBob(__instance);      // hat changed: the next hat bobs normally again
            if (!ours) return false;

            setBounceNode?.Invoke(__instance);
            if (c.NoLiveBob) HoldBob(__instance);

            var front = __instance.FrontLayer;
            var back = __instance.BackLayer;
            if (DiagOn && DiagTick(__instance, front, back)) return false;
            if (!Fast.Alive(front) || !front.enabled) return false;
            var shown = front.sprite;
            if (!Fast.Alive(shown)) return false;
            // Ladder / corpse pose: SetClimbAnim and SetFloorAnim switch the back layer off and put
            // their own image on the front layer. Never write over that.
            if (!Fast.Alive(back) || !back.enabled) {
                if (c.ClimbAcc == null || !Fast.Alive(c.ClimbAcc[0])) return false;
                var climber = OwnerOf(__instance);
                if (!Fast.Alive(climber) || !climber.onLadder) return false;      // corpse pose: no ladder mask
                ShowAccent(__instance, front, c.ClimbAcc[0], Time.time);
                return true;
            }

            EnsureFrames(c);
            if (c.Idle == null) return false;
            var owner = OwnerOf(__instance);
            if (Fast.Alive(owner)) EnsureMoveFrames(c); else owner = null;
            float now = Time.time;

            bool running = false;
            float cycle = -1f;
            int introFrame = -1;
            if (c.Walk != null && !c.NoLiveBob && c.StillWalk) {
                // No run animation to read (StillWalkPatch keeps the idle pose): moving = real velocity.
                var pc = owner;
                if (pc != null && StillWalkMoving(pc)) {
                    running = true;
                    if (!walkStart.TryGetValue(pc.PlayerId, out float t0)) {
                        t0 = Time.time;
                        // moving again while landing: take off from the height reached so far
                        if (landStart.TryGetValue(pc.PlayerId, out float l1)) {
                            int left = c.WalkIntro - 1 - Mathf.FloorToInt((Time.time - l1) * c.WalkFps);
                            if (left > 0) t0 -= left / c.WalkFps;
                        }
                        walkStart[pc.PlayerId] = t0;
                    }
                    landStart.Remove(pc.PlayerId);
                    int intro = Mathf.Clamp(c.WalkIntro, 0, c.Walk.Length - 1);
                    if (intro > 0) {
                        int k = Mathf.FloorToInt((Time.time - t0) * c.WalkFps);
                        introFrame = k < intro ? k : intro + (k - intro) % (c.Walk.Length - intro);
                    } else cycle = ((Time.time - t0) * c.WalkFps / c.Walk.Length) % 1f;
                } else if (pc != null) {
                    if (walkStart.Remove(pc.PlayerId) && c.WalkIntro > 0) landStart[pc.PlayerId] = Time.time;
                    if (c.WalkIntro > 0 && landStart.TryGetValue(pc.PlayerId, out float l0)) {
                        int k = Mathf.FloorToInt((Time.time - l0) * c.WalkFps);
                        int intro = Mathf.Clamp(c.WalkIntro, 0, c.Walk.Length - 1);
                        if (k < intro) { running = true; introFrame = intro - 1 - k; }
                        else landStart.Remove(pc.PlayerId);
                    }
                }
            } else if (c.Walk != null && !c.NoLiveBob) {
                if (owner != null) {
                    try {
                        var phys = owner.MyPhysics;
                        var anims = Fast.Alive(phys) ? phys.Animations : null;
                        if (Fast.Alive(anims) && anims.IsPlayingRunAnimation()) {
                            running = true;
                            var spriteAnim = anims.Animator;
                            var animator = Fast.Alive(spriteAnim) ? spriteAnim.m_animator : null;
                            if (Fast.Alive(animator)) {
                                float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                                cycle = t - Mathf.Floor(t);
                            }
                        }
                    } catch { }
                }
            }

            Sprite frame = null;
            int at = 0;
            if (running) {
                int n = c.Walk.Length;
                int i = introFrame >= 0 ? introFrame : cycle >= 0f ? Mathf.FloorToInt(cycle * n) : Mathf.FloorToInt(now * HatFps);
                if (!c.StillWalk) i += WalkPhaseOffset;
                at = (i % n + n) % n;
                frame = c.Walk[at];
                if (!Fast.Alive(frame)) running = false;                      // walk frames still loading (HatFrameLoader): idle meanwhile
            }
            if (!running) { at = Mathf.FloorToInt(now * c.IdleFps) % c.Idle.Length; frame = c.Idle[at]; }
            if (Fast.Alive(frame) && shown.Pointer != frame.Pointer) front.sprite = frame;

            // The back layer holds the dark trouser openings of the standing pose. While the
            // painted legs walk, they would stay behind as fixed blobs on the floor.
            // (Renderer.forceRenderingOff is stripped from this game build, hence the scale.)
            SetHidden(back, running && c.HasLegs);

            Sprite[] accStrip = running ? c.WalkAcc : c.IdleAcc;
            if (accStrip == null || !Fast.Alive(frame)) return false;
            ShowAccent(__instance, front, accStrip[at], now);
            return true;
        }

        // Hides a layer without touching `enabled` (the pose guards read that) or its colour (the
        // game drives alpha for ghosts and invisibility).
        private static void SetHidden(SpriteRenderer sr, bool hide) {
            if (!Fast.Alive(sr)) return;
            var t = sr.transform;
            bool hidden = t.localScale.x == 0f;
            if (hidden != hide) t.localScale = hide ? Fast.Zero3 : Fast.One3;
        }

        // ---- still walk (spider): idle pose while moving, the costume's own walk loop ----

        // When each player started moving; the loop starts at frame 0 (the planted idle stance) every time.
        private static readonly Dictionary<byte, float> walkStart = new();
        // When a flying costume (WalkIntro) stopped: the take-off frames run backwards from there (landing).
        private static readonly Dictionary<byte, float> landStart = new();

        // no built-in costume walks still, only online ones may
        private static bool anyStillWalk;
        private static void RefreshStillWalk() => anyStillWalk = Costumes.Any(c => c.StillWalk);

        private static bool WearsStillWalk(PlayerControl pc) {
            var c = ShownCostume(pc);
            return c != null && c.StillWalk;
        }

        // 2026-10-30 (User: "während Camo wirklich der gesamte Skin versteckt", beim Engel blieb etwas übrig): TOR's
        // camouflage and morph go through setLook, which changes what is DRAWN (the hat on the cosmetics layer) but not
        // CurrentOutfit. Everything that asks "which costume does this player show" therefore reads the drawn hat, and
        // nothing counts under a global camouflage. Before, a camouflaged angel still glided without its run cycle
        // (StillWalkPatch) and a camouflaged killer still got his costume's kill scene.
        private static bool GlobalCamo() {
            try { return Camouflager.camouflageTimer > 0f || Helpers.MushroomSabotageActive(); } catch { return false; }
        }

        private static Costume ShownCostume(PlayerControl pc) {
            try {
                if (pc == null || GlobalCamo()) return null;
                var drawn = pc.cosmetics != null && pc.cosmetics.hat != null ? pc.cosmetics.hat.Hat : null;
                if (drawn != null) return ByHatName.TryGetValue(drawn.name, out var c) ? c : null;
                var hatId = pc.CurrentOutfit != null ? pc.CurrentOutfit.HatId : null;
                return hatId != null && ByHatId.TryGetValue(hatId, out var c2) ? c2 : null;
            } catch { return null; }
        }

        // User 2026-10-26 ("komische Bewegungen, vor allem beim Neustarten der Animation"): the velocity drops to zero for a
        // moment on a turn and between network updates of other players; every such dip restarted the walk loop at frame 0
        // (and showed one idle frame). A stop now only counts after StopGrace seconds without movement.
        private const float StopGrace = 0.18f;
        private static readonly Dictionary<byte, float> lastMoving = new();

        private static bool StillWalkMoving(PlayerControl pc) {
            try {
                if (pc.onLadder || pc.inVent || pc.inMovingPlat) { lastMoving.Remove(pc.PlayerId); return false; }
                var body = pc.MyPhysics != null ? pc.MyPhysics.body : null;
                if (body != null && body.velocity.sqrMagnitude > 0.01f) { lastMoving[pc.PlayerId] = Time.time; return true; }
                return lastMoving.TryGetValue(pc.PlayerId, out float t) && Time.time - t < StopGrace;
            } catch { return false; }
        }

        // HandleAnimation picks run or idle from body.velocity. For a still-walk costume the velocity is
        // zero for the duration of this one call, so the game itself settles on the idle animation
        // (no run cycle, no bob, no switching back and forth); the physics step runs elsewhere and is
        // untouched. The facing direction is then set from the real velocity. Ghosts, ladders, vents
        // and moving platforms keep the vanilla handling.
        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleAnimation))]
        static class StillWalkPatch {
            static void Prefix(PlayerPhysics __instance, [HarmonyArgument(0)] bool amDead, out Vector2? __state) {
                __state = null;
                if (!anyStillWalk) return;
                try {
                    if (amDead || __instance == null || __instance.body == null || ByHatId.Count == 0) return;
                    var pc = __instance.myPlayer;
                    if (pc == null || pc.onLadder || pc.inVent || pc.inMovingPlat || !WearsStillWalk(pc)) return;
                    __state = __instance.body.velocity;
                    __instance.body.velocity = Fast.Zero2;
                } catch { __state = null; }
            }

            static void Postfix(PlayerPhysics __instance, Vector2? __state) {
                if (__state == null) return;
                try {
                    var v = __state.Value;
                    __instance.body.velocity = v;
                    // Through the cosmetics layer: it turns body, hat, visor and skin together.
                    // (PlayerPhysics.FlipX alone turned only the body - playtest 2026-10-17: crewmate
                    // looking left inside a costume looking right.)
                    var cos = __instance.myPlayer != null ? __instance.myPlayer.cosmetics : null;
                    if (cos == null || Mathf.Abs(v.x) <= 0.01f) return;
                    bool left = v.x < 0f;
                    if (cos.FlipX != left) cos.SetFlipX(left);
                } catch { }
            }
        }

        // ==================== kill cutscene: selection ====================

        private static Costume CostumeOfKiller(NetworkedPlayerInfo killer, NetworkedPlayerInfo victim) {
            try {
                // Masked kills arrive as (victim, victim); meeting kills are guesses, not costume kills.
                if (killer == null || victim == null || killer.PlayerId == victim.PlayerId) return null;
                if (MeetingHud.Instance != null) return null;
                // What the killer LOOKS like right now - a camouflaged killer shows no costume, a morphed one the
                // target's (the drawn hat, see ShownCostume; CurrentOutfit ignores setLook).
                if (GlobalCamo()) return null;
                var pc = killer.Object;
                Costume c = null;
                if (pc != null) c = ShownCostume(pc);
                else if (killer.DefaultOutfit != null && killer.DefaultOutfit.HatId != null) ByHatId.TryGetValue(killer.DefaultOutfit.HatId, out c);
                return c != null && c.KillKey != null ? c : null;
            } catch { return null; }
        }

        private static int ColorIdOf(NetworkedPlayerInfo info) {
            try { if (info?.DefaultOutfit != null) return info.DefaultOutfit.ColorId; } catch { }
            return 0;
        }

        // The killer's colour as it looks right now (same outfit CostumeOfKiller read the costume from).
        private static int KillerColorIdOf(NetworkedPlayerInfo info) {
            try { var pc = info?.Object; if (pc != null && pc.CurrentOutfit != null) return pc.CurrentOutfit.ColorId; } catch { }
            return ColorIdOf(info);
        }

        [HarmonyPatch(typeof(KillOverlay), nameof(KillOverlay.ShowKillAnimation),
            typeof(NetworkedPlayerInfo), typeof(NetworkedPlayerInfo))]
        static class KillHook {
            // Called by the plugin-wide PatchAll during Load() - the earliest point this file gets.
            static bool Prepare() {
                Setup();
                return true;
            }

            // Last, and only if nobody before us (UCKillOverlay's role cutscenes) has already
            // replaced the vanilla overlay: HarmonyX runs every prefix even after one returned false.
            [HarmonyPriority(Priority.Last)]
            static bool Prefix([HarmonyArgument(0)] NetworkedPlayerInfo killer,
                               [HarmonyArgument(1)] NetworkedPlayerInfo victim, bool __runOriginal) {
                try {
                    if (!__runOriginal || !Enabled || ByHatId.Count == 0) return true;
                    var c = CostumeOfKiller(killer, victim);
                    if (c == null || !CostumeEnabled(c)) return true;
                    queue.Add((c, PickScene(c), ColorIdOf(victim), KillerColorIdOf(killer), Time.time + 20f));
                    return false;                       // suppress the vanilla overlay
                } catch (Exception e) {
                    ColdCasePlugin.Logger?.LogError($"[ColdCase] kill hook: {e}");
                    return true;
                }
            }
        }

        /// <summary>Plays a cutscene without a costume behind it (Ravenhollow's demon, 2026-10-24) for the local
        /// victim: frames hk_&lt;key&gt;_back/vrest/vbody/vshade/front_NN, no killer layers. False when the frames are
        /// not there (the caller then shows nothing).</summary>
        public static bool PlayStandaloneScene(string key, int frames, int[] flashes, float hold, int victimColor) {
            try {
                Setup();
                if (!ColdCaseAssets.Exists(Res + $"hk_{key}_back_01.png")) return false;
                var c = new Costume { Key = key, KillKey = key, Name = key };
                var scene = new KillScene { Key = key, Frames = frames, Flashes = flashes, Hold = hold, Killer = false };
                queue.Add((c, scene, victimColor, victimColor, Time.time + 20f));
                return true;
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] standalone scene {key}: {e.Message}");
                return false;
            }
        }

        /// <summary>Plays a costume cutscene locally as if the local player had just been killed.
        /// Returns a short status line. "&lt;costume&gt;random" draws like a real kill.</summary>
        // Scenes without a costume (map deaths later): key, label, frames, flashes, hold.
        private static readonly (string Key, string Label, int Frames, int[] Flashes, float Hold)[] Standalone = {
        };

        /// <summary>Every playable kill scene as "key|Label" (Role Control builds its list from this, by reflection):
        /// each costume's main scene, its alternatives, "random" for costumes with several, then the map scenes.</summary>
        public static string[] SceneList() {
            var list = new List<string>();
            foreach (var c in Costumes) {
                if (c.KillKey == null) continue;
                string name = c.Name.Replace("Winter ", "");
                bool alts = c.Alt != null && c.Alt.Length > 0;
                list.Add($"{c.KillKey}|{name}{(alts ? ": 1" : "")}");
                if (alts) {
                    for (int i = 0; i < c.Alt.Length; i++) list.Add($"{c.Alt[i].Key}|{name}: {i + 2}");
                    list.Add($"{c.Key}random|{name}: Random");
                }
            }
            foreach (var s in Standalone) list.Add($"{s.Key}|{s.Label}");
            return list.ToArray();
        }

        public static string Preview(string key) {
            try {
                Setup();
                key = (key ?? string.Empty).Trim().ToLowerInvariant();
                foreach (var s in Standalone) {
                    if (s.Key != key && !(key.Length >= 4 && s.Key.StartsWith(key))) continue;
                    if (!HudManager.InstanceExists) return "Kein HUD - erst in eine Lobby oder Runde gehen.";
                    int col = 0;
                    try { col = PlayerControl.LocalPlayer.Data.DefaultOutfit.ColorId; } catch { }
                    EndSequence();
                    queue.Clear();
                    return PlayStandaloneScene(s.Key, s.Frames, s.Flashes ?? Array.Empty<int>(), s.Hold, col)
                        ? $"Kill-Szene {s.Label} wird abgespielt." : $"Szene {s.Label}: Bilder noch nicht geladen.";
                }
                bool random = key.EndsWith("random", StringComparison.Ordinal);
                if (random) key = key.Substring(0, key.Length - "random".Length);
                var c = Costumes.Where(x => x.KillKey != null).FirstOrDefault(x => x.Key == key || x.KillKey == key
                                                     || (x.Alt != null && x.Alt.Any(s => s.Key == key))
                                                     || (key.Length >= 3 && x.Key.StartsWith(key)));
                if (c == null) return "Unbekannt. Moeglich: " + string.Join(", ", SceneList().Select(s => s.Split('|')[0]));
                if (!HudManager.InstanceExists) return "Kein HUD - erst in eine Lobby oder Runde gehen.";
                int color = 0;
                try { color = PlayerControl.LocalPlayer.Data.DefaultOutfit.ColorId; } catch { }
                EndSequence();
                queue.Clear();
                // An alternative's own key plays exactly that scene, the costume's main key the main one.
                var scene = !random && (key == c.KillKey || (c.Alt != null && c.Alt.Any(s => s.Key == key))) ? PickScene(c, key) : PickScene(c);
                // With killer layers the local player is the killer; the victim gets a contrast colour (as in the preview page).
                int victim = color;
                if (scene.Killer) {
                    int n = 18;
                    try { n = Palette.PlayerColors.Length; } catch { }
                    victim = (color + 5) % Mathf.Max(1, n);
                }
                queue.Add((c, scene, victim, color, Time.time + 20f));
                return $"Kill-Szene {c.Name} wird abgespielt.";
            } catch (Exception e) {
                return "Fehler: " + e.Message;
            }
        }

        // ==================== kill cutscene: playback ====================

        private static readonly List<(Costume c, KillScene scene, int victimColor, int killerColor, float expires)> queue = new();
        // Back to front. u* = the killer's crewmate under the costume, o* = its parts in front of the costume,
        // v* = the victim; each split into an untinted rest plus a body and a shade mask (split_victim.py).
        // Scenes without killer layers (KillScene.Killer false) skip the u*/o* files entirely.
        private static readonly string[] Layers = { "urest", "ubody", "ushade", "back", "orest", "obody", "oshade", "vrest", "vbody", "vshade", "front" };
        private static readonly int[] KillerBody = { 1, 5 }, KillerShade = { 2, 6 };
        private const int LayerBody = 8, LayerShade = 9;
        private static bool IsKillerLayer(int i) => Layers[i][0] == 'u' || Layers[i][0] == 'o';
        private const float StageWidth = 9.44f;
        private static readonly Color BandDark = new Color(0.588f, 0.055f, 0.078f, 1f);
        private static readonly Color BandFlash = new Color(0.925f, 0.235f, 0.204f, 1f);

        private static GameObject root;
        private static Costume active;
        private static KillScene activeScene;
        private static float startTime;
        private static int shownFrame;
        private static SpriteRenderer band;
        private static readonly SpriteRenderer[] layerSr = new SpriteRenderer[Layers.Length];

        private static void Tick() {
            if (queue.Count == 0 && root is null) return;
            try {
                for (int i = queue.Count - 1; i >= 0; i--)
                    if (Time.time > queue[i].expires) queue.RemoveAt(i);

                bool uiBlocked = MeetingHud.Instance != null || ExileController.Instance != null;
                if (root != null) {
                    if (uiBlocked) { EndSequence(); return; }
                    int frame = Mathf.FloorToInt((Time.time - startTime) * KillFps);
                    if (frame >= activeScene.Frames) {
                        // the last frame stays up for the scene's hold (Medusa's statue), then the overlay closes
                        if (Time.time - startTime < activeScene.Frames / KillFps + activeScene.Hold) return;
                        EndSequence();
                        return;
                    }
                    if (frame != shownFrame) {
                        if (frame > shownFrame + 1) statSkipped += frame - shownFrame - 1;
                        float t0 = Time.realtimeSinceStartup;
                        ShowFrame(frame);
                        statSlowest = Mathf.Max(statSlowest, Time.realtimeSinceStartup - t0);
                        statShown++;
                    }
                    return;
                }
                if (queue.Count == 0 || uiBlocked) return;
                if (!HudManager.InstanceExists) return;        // .Instance would build an empty phantom
                var hud = HudManager.Instance;
                var next = queue[0];
                queue.RemoveAt(0);
                Build(hud, next.c, next.scene, next.victimColor, next.killerColor);
            } catch (Exception e) {
                if (!loggedKillError) {
                    loggedKillError = true;
                    ColdCasePlugin.Logger?.LogError($"[ColdCase] kill cutscene failed (logged once): {e}");
                }
                EndSequence();
            }
        }

        private static AudioClip playingStinger;

        // The stinger the vanilla overlay would have played (we suppress that overlay, so its sound
        // has to be started here). The stab sound itself comes from MurderPlayer and is untouched.
        private static void PlayVanillaStinger(HudManager hud) {
            try {
                if (!Constants.ShouldPlaySfx() || SoundManager.Instance == null) return;
                var overlay = hud != null ? hud.KillOverlay : null;
                var anims = overlay != null ? overlay.KillAnims : null;
                if (anims == null || anims.Length == 0 || anims[0] == null || anims[0].Stinger == null) return;
                var src = SoundManager.Instance.PlaySound(anims[0].Stinger, false, 1f);
                if (src != null) src.volume = anims[0].StingerVolume;
                playingStinger = anims[0].Stinger;
                if (DiagOn) ColdCasePlugin.Logger?.LogInfo($"[ColdCase] vanilla stinger '{anims[0].Stinger.name}' volume {anims[0].StingerVolume:F2}");
            } catch (Exception e) {
                if (DiagOn) ColdCasePlugin.Logger?.LogWarning($"[ColdCase] stinger failed: {e.Message}");
            }
        }

        private static SpriteRenderer MakeSr(string name, int order, int layer) {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(root.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            return sr;
        }

        private static void Build(HudManager hud, Costume c, KillScene scene, int victimColor, int killerColor) {
            int layer = hud.gameObject.layer;
            root = new GameObject("ColdCaseKill") { layer = layer };
            root.transform.SetParent(hud.transform, false);
            root.transform.localPosition = new Vector3(0f, 0f, -500f);
            active = c;
            activeScene = scene;
            startTime = Time.time;
            shownFrame = -1;

            // Stage: black field with the red slanted band of the vanilla kill overlay.
            var white = UCAssets.OverlayWhite;
            var dim = MakeSr("dim", 0, layer);
            dim.sprite = white;
            dim.color = new Color(0.04f, 0.024f, 0.04f, 1f);
            dim.transform.localScale = new Vector3(400f, 400f, 1f);
            band = MakeSr("band", 1, layer);
            band.sprite = white;
            band.color = BandDark;
            float unit = white != null ? Mathf.Max(0.0001f, white.bounds.size.y) : 0.04f;
            band.transform.localScale = new Vector3(400f, 5.2f / unit, 1f);
            band.transform.localRotation = Quaternion.Euler(0f, 0f, 6.8f);

            // The stage is 9.44 x 5.9 units (the HUD camera shows 6 units of height); the scale follows
            // from the width of whatever resolution the frames were exported at (ShowFrame).
            for (int i = 0; i < Layers.Length; i++) {
                layerSr[i] = MakeSr(Layers[i], 10 + i, layer);
                layerSr[i].maskInteraction = SpriteMaskInteraction.None;
            }
            // Body and shade masks are white; the renderer colour tints them in the victim's (v*) or
            // the killer's (u*, o*) colours.
            Tint(LayerBody, LayerShade, victimColor);
            foreach (int k in new[] { 0, 1 }) Tint(KillerBody[k], KillerShade[k], killerColor);
            var sc = scene;
            KillFramePrefetch.Start(scene.Frames, Layers.Length, (f, l) => FramePath(sc, f, l));
            ShowFrame(0);
            PlayVanillaStinger(hud);
        }

        private static void Tint(int bodyLayer, int shadeLayer, int colorId) {
            Color body = Color.red, shade = Fast.Rgba(0.5f, 0f, 0f, 1f);
            try {
                var bodies = Palette.PlayerColors;
                var shades = Palette.ShadowColors;
                if (bodies != null && colorId >= 0 && colorId < bodies.Length) body = bodies[colorId];
                if (shades != null && colorId >= 0 && colorId < shades.Length) shade = shades[colorId];
            } catch { }
            layerSr[bodyLayer].color = Fast.Rgba(body.r, body.g, body.b, 1f);
            layerSr[shadeLayer].color = Fast.Rgba(shade.r, shade.g, shade.b, 1f);
        }

        // The picture each layer currently shows, and one texture + sprite per decoded picture for the whole scene: a
        // layer that holds still or comes back to an earlier picture costs nothing (KillFramePrefetch, 2026-10-26).
        private static readonly KillFramePrefetch.Picture[] shownPic = new KillFramePrefetch.Picture[Layers.Length];
        private static readonly Dictionary<KillFramePrefetch.Picture, (Texture2D tex, Sprite sprite, float fit)> picSprites = new();

        private static string FramePath(KillScene scene, int frame, int layer) =>
            !scene.Killer && IsKillerLayer(layer) ? null : Res + $"hk_{scene.Key}_{Layers[layer]}_{frame + 1:00}.png";

        private static bool loggedRawError;

        private static void ShowFrame(int frame) {
            shownFrame = frame;
            for (int i = 0; i < Layers.Length; i++) {
                string path = FramePath(activeScene, frame, i);
                if (path == null) continue;
                var pic = KillFramePrefetch.Get(frame, i, path);
                if (pic == null || pic == shownPic[i]) continue;
                if (!picSprites.TryGetValue(pic, out var entry)) {
                    var tex = new Texture2D(Math.Max(2, pic.W), Math.Max(2, pic.H), TextureFormat.RGBA32, false);
                    tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                    bool ok;
                    ok = false;
                    if (pic.Rgba != null && pic.W > 1 && pic.H > 1 && pic.Rgba.Length >= pic.W * pic.H * 4) {
                        // pinned managed array straight into the texture (no Il2Cpp array copy)
                        var pin = System.Runtime.InteropServices.GCHandle.Alloc(pic.Rgba, System.Runtime.InteropServices.GCHandleType.Pinned);
                        try {
                            tex.LoadRawTextureData(pin.AddrOfPinnedObject(), pic.W * pic.H * 4);
                            tex.Apply(false, true);
                            ok = true;
                        } catch (Exception e) {
                            if (!loggedRawError) {
                                loggedRawError = true;
                                ColdCasePlugin.Logger?.LogWarning($"[ColdCase] raw kill frame upload failed ({pic.W}x{pic.H}, {pic.Rgba.Length} bytes, texture {tex.width}x{tex.height} {tex.format} mips {tex.mipmapCount}): {e.Message}");
                            }
                        } finally { pin.Free(); }
                    }
                    if (!ok) {
                        UnityEngine.Object.Destroy(tex);
                        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                        ok = ImageConversion.LoadImage(tex, pic.Png, true);
                    }
                    if (!ok) { UnityEngine.Object.Destroy(tex); continue; }
                    // Cropped frames (made by a crop script) carry their place on the stage; the
                    // pivot puts the stage centre where the full frame's centre was, so nothing moves.
                    int stageW = tex.width;
                    var pivot = Fast.V2(0.5f, 0.5f);
                    if (TryReadCrop(pic.Png, out int cw, out int ch, out int cx, out int cy)) {
                        stageW = cw;
                        pivot = Fast.V2((cw * 0.5f - cx) / Mathf.Max(1, tex.width),
                                            (ch * 0.5f - (ch - cy - tex.height)) / Mathf.Max(1, tex.height));
                    }
                    var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, 100f);
                    sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                    entry = (tex, sprite, StageWidth * 100f / Mathf.Max(1, stageW));
                    picSprites[pic] = entry;
                    KillFramePrefetch.Release(pic);                             // on the GPU now: buffer back to the pool
                }
                if (layerSr[i] != null) {
                    // a blink frame is a black stage: as big as the stage it stood as a black wall in the middle of the
                    // picture (User 2026-10-26: "2 Bilder/Trennwand"), so it covers the whole screen instead
                    float k = pic.Blackout ? 12f : 1f;
                    layerSr[i].transform.localScale = Fast.V3(entry.fit * k, entry.fit * k, 1f);
                    layerSr[i].sprite = entry.sprite;
                }
                shownPic[i] = pic;
            }
            if (band != null) band.color = Array.IndexOf(activeScene.Flashes, frame) >= 0
                ? (ColdCasePlugin.Calm ? Color.Lerp(BandDark, BandFlash, 0.2f) : BandFlash) : BandDark;
        }

        /// <summary>The "hkcrop" text chunk of a cropped kill frame: stage width/height and the top-left corner of
        /// the cropped picture on it. Read from the PNG bytes up to the first IDAT; false = uncropped file.</summary>
        private static bool TryReadCrop(byte[] png, out int stageW, out int stageH, out int x, out int y) {
            stageW = stageH = x = y = 0;
            try {
                int p = 8;                                                      // after the PNG signature
                while (p + 8 <= png.Length) {
                    int len = (png[p] << 24) | (png[p + 1] << 16) | (png[p + 2] << 8) | png[p + 3];
                    if (len < 0 || p + 12 + len > png.Length) return false;
                    bool idat = png[p + 4] == 'I' && png[p + 5] == 'D' && png[p + 6] == 'A' && png[p + 7] == 'T';
                    if (idat) return false;
                    bool text = png[p + 4] == 't' && png[p + 5] == 'E' && png[p + 6] == 'X' && png[p + 7] == 't';
                    if (text) {
                        string s = System.Text.Encoding.Latin1.GetString(png, p + 8, len);
                        if (s.StartsWith("hkcrop\0", StringComparison.Ordinal)) {
                            var v = s.Substring(7).Split(',');
                            return v.Length == 4 && int.TryParse(v[0], out stageW) && int.TryParse(v[1], out stageH)
                                && int.TryParse(v[2], out x) && int.TryParse(v[3], out y) && stageW > 0 && stageH > 0;
                        }
                    }
                    p += 12 + len;
                }
            } catch { }
            return false;
        }

        // playback statistics of the running scene (logged with UC_COLDCASE_DIAG, 2026-10-26)
        private static int statShown, statSkipped;
        private static float statSlowest;

        private static void EndSequence() {
            if (DiagOn && activeScene != null)
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] diag playback {activeScene.Key}: {statShown + 1} frames shown, {statSkipped} skipped, slowest change {statSlowest * 1000f:F1} ms, {picSprites.Count} pictures");
            statShown = statSkipped = 0; statSlowest = 0f;
            KillFramePrefetch.Stop();
            for (int i = 0; i < shownPic.Length; i++) shownPic[i] = null;
            foreach (var e in picSprites.Values) {
                if (e.sprite != null) UnityEngine.Object.Destroy(e.sprite);
                if (e.tex != null) UnityEngine.Object.Destroy(e.tex);
            }
            picSprites.Clear();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            active = null;
            activeScene = null;
            band = null;
            for (int i = 0; i < Layers.Length; i++) layerSr[i] = null;
        }

        // ==================== self test (only with the environment variable UC_COLDCASE_DIAG=1) ====================
        //
        // Starts a freeplay round on its own, puts each costume on the local player, photographs
        // standing / walking / every kill scene into <game>\UCShots\coldcase\ and, once, the bare
        // crewmate together with the hat canvas rectangle in screen pixels - the measurement the
        // costume artwork is calibrated against. Ends with "[ColdCase] diag: all done" and quits.
        // Nothing here runs without the environment variable; no config entry, nothing to forget on.

        // "1" = every costume (calibration, standing, walking, kill scenes), "costumes:<key>,<key>" = only these,
        // "map" = only start the freeplay and stay 60 s (Atlas' ForceMap + MapShot photograph a winter map meanwhile),
        // "walk:x,y;x,y;..." = a walk through any Atlas map: the player is put on each spot in turn and photographed.
        private static readonly string DiagMode = Environment.GetEnvironmentVariable("UC_COLDCASE_DIAG") ?? "";
        private static readonly bool DiagOn = DiagMode == "1" || DiagMode == "map" || DiagMode.StartsWith("costumes:", StringComparison.Ordinal)
                                             || DiagMode.StartsWith("walk:", StringComparison.Ordinal)
                                             || DiagMode.StartsWith("extras", StringComparison.Ordinal) && DiagMode != "extrasduo";   // steps in WinterExtrasDiag
        private static bool diagHideHat;
        private static string diagRectTag;
        private static float diagWalk;
        private static bool diagRunInPlace;
        private static string diagDir;

        private static bool DiagTick(HatParent hat, SpriteRenderer front, SpriteRenderer back) {
            try {
                var lp = PlayerControl.LocalPlayer;
                if (lp == null || OwnerOf(hat) != lp) return false;
                if (diagRectTag != null && front != null && front.sprite != null && Camera.main != null) {
                    var sp = front.sprite;
                    float ppu = sp.pixelsPerUnit;
                    // via the parent: the layer itself may be scaled to zero (hidden) right now
                    var par = front.transform.parent;
                    var lpz = front.transform.localPosition;
                    var a = par.TransformPoint(lpz + new Vector3(-sp.pivot.x / ppu, -sp.pivot.y / ppu, 0f));
                    var b = par.TransformPoint(lpz + new Vector3((sp.rect.width - sp.pivot.x) / ppu, (sp.rect.height - sp.pivot.y) / ppu, 0f));
                    var sa = Camera.main.WorldToScreenPoint(a);
                    var sb = Camera.main.WorldToScreenPoint(b);
                    float nt = -1f;
                    try { nt = lp.MyPhysics.Animations.Animator.m_animator.GetCurrentAnimatorStateInfo(0).normalizedTime; } catch { }
                    ColdCasePlugin.Logger?.LogInfo(FormattableString.Invariant(
                        $"[ColdCase] rect {diagRectTag} {sa.x:F2} {sa.y:F2} {sb.x:F2} {sb.y:F2} screen {Screen.width} {Screen.height} flip {(front.flipX ? 1 : 0)} run {nt:F3} frontLocal {front.transform.localPosition.x:F4} {front.transform.localPosition.y:F4}"));
                    diagRectTag = null;
                }
                SetHidden(front, diagHideHat);
                if (diagHideHat) {
                    SetHidden(back, true);
                    return true;
                }
            } catch { }
            return false;
        }

        [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
        static class DiagMenuPatch {
            static bool fired;
            static void Postfix(MainMenuManager __instance) {
                if (!DiagOn || fired) return;
                fired = true;
                __instance.StartCoroutine(DiagEnterFreeplay());
            }
        }

        private static IEnumerator DiagEnterFreeplay() {
            ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag: waiting for the login ...");
            float t0 = Time.time;
            while (true) {
                bool ok = false;
                try { ok = EOSManager.Instance != null && EOSManager.Instance.HasFinishedLoginFlow(); } catch { }
                if (ok) break;
                if (Time.time - t0 > 60f) { ColdCasePlugin.Logger?.LogError("[ColdCase] diag: login timeout"); yield break; }
                yield return null;
            }
            try {
                var popover = UnityEngine.Object.FindObjectOfType<FreeplayPopover>(true);
                if (popover == null) { ColdCasePlugin.Logger?.LogError("[ColdCase] diag: no FreeplayPopover"); yield break; }
                for (var t = popover.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                popover.Show();
                // UC_COLDCASE_MAP=polus|airship|fungle|mira: the self test on another map than Skeld
                if (!Enum.TryParse(Environment.GetEnvironmentVariable("UC_COLDCASE_MAP") ?? "", true, out MapNames map)) map = MapNames.Skeld;
                popover.PlayMap(map);
                ColdCasePlugin.Logger?.LogInfo($"[ColdCase] diag: freeplay started ({map})");
            } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"[ColdCase] diag: freeplay failed: {e}"); }
        }

        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.FixedUpdate))]
        static class DiagWalkPatch {
            static void Postfix(PlayerPhysics __instance) {
                try {
                    if (!DiagOn || diagWalk == 0f || __instance == null || !__instance.AmOwner || __instance.body == null) return;
                    __instance.body.velocity = Fast.V2(diagWalk * 2.5f, 0f);
                } catch { }
            }
        }

        // Runs on the spot: the run animation plays while the player does not move, so the hat
        // canvas rectangle logged with each shot is exact (no camera lag).
        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.HandleAnimation))]
        static class DiagRunInPlacePatch {
            static bool Prefix(PlayerPhysics __instance) {
                try {
                    if (!DiagOn || !diagRunInPlace || __instance == null || !__instance.AmOwner) return true;
                    if (!__instance.Animations.IsPlayingRunAnimation()) __instance.Animations.PlayRunAnimation();
                    return false;
                } catch { return true; }
            }
        }

        private static List<(float wait, Action act)> diagSteps;
        private static int diagStep;
        private static float diagAt = -1f;

        // Every sprite renderer of the player with everything Unity sorts by (layer, order, queue, world z).
        private static void DiagDumpRenderers(PlayerControl lp, string tag) {
            try {
                var cam = Camera.main;
                foreach (var sr in lp.GetComponentsInChildren<SpriteRenderer>(true)) {
                    if (sr == null) continue;
                    string path = sr.name;
                    for (var t = sr.transform.parent; t != null && t != lp.transform; t = t.parent) path = t.name + "/" + path;
                    var mat = sr.sharedMaterial;
                    ColdCasePlugin.Logger?.LogInfo(FormattableString.Invariant(
                        $"[ColdCase] sr {tag} {path} on {(sr.enabled && sr.gameObject.activeInHierarchy ? 1 : 0)} layer {sr.sortingLayerName}({sr.sortingLayerID}) order {sr.sortingOrder} z {sr.transform.position.z:R} lz {sr.transform.localPosition.z:R} queue {(mat != null ? mat.renderQueue : -1)} mat {(mat != null ? mat.name : "-")} prio {sr.rendererPriority} sprite {(sr.sprite != null ? sr.sprite.name : "-")}"));
                }
                if (cam != null) ColdCasePlugin.Logger?.LogInfo(FormattableString.Invariant($"[ColdCase] cam z {cam.transform.position.z:R} ortho {cam.orthographic} sortmode {cam.transparencySortMode} axis {cam.transparencySortAxis}"));
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase] diag dump: {e.Message}"); }
        }

        private static void DiagShot(string name) {
            try {
                ScreenCapture.CaptureScreenshot(Path.Combine(diagDir, name + ".png"));
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase] diag shot {name}: {e.Message}"); }
        }

        private static void DiagBuild(PlayerControl lp) {
            diagDir = Path.Combine(BepInEx.Paths.GameRootPath, "UCShots", "coldcase");
            Directory.CreateDirectory(diagDir);
            var steps = new List<(float, Action)>();
            void Add(float wait, Action act) => steps.Add((wait, act));
            var worn = Costumes.Where(c => c.HatId != null).ToList();
            if (DiagMode.StartsWith("extras", StringComparison.Ordinal)) { diagSteps = steps; return; }   // WinterExtrasDiag runs the test
            if (DiagMode.StartsWith("walk:", StringComparison.Ordinal)) {
                var spots = new List<Vector2>();
                foreach (var part in DiagMode.Substring(5).Split(';', StringSplitOptions.RemoveEmptyEntries)) {
                    var xy = part.Split(',');
                    if (xy.Length == 2 && float.TryParse(xy[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                        && float.TryParse(xy[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y))
                        spots.Add(new Vector2(x, y));
                }
                Add(4f, () => ColdCasePlugin.Logger?.LogInfo($"[ColdCase] diag walk: {spots.Count} spot(s)"));
                for (int i = 0; i < spots.Count; i++) {
                    var spot = spots[i];
                    string tag = $"walk_{i:00}";
                    Add(0.2f, () => { try { if (Minigame.Instance != null) Minigame.Instance.Close(); lp.NetTransform.SnapTo(spot); } catch { } });
                    Add(1.6f, () => DiagShot(tag));
                }
                Add(1.0f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag: all done"));
                Add(0f, () => Application.Quit());
                diagSteps = steps;
                return;
            }
            if (DiagMode == "map") {
                Add(60f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag map: 60 s over"));
                Add(1.0f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag: all done"));
                Add(0f, () => Application.Quit());
                diagSteps = steps;
                return;
            }
            if (DiagMode.StartsWith("costumes:", StringComparison.Ordinal)) {
                // UC_COLDCASE_DIAG=costumes:snowman,yeti - only these costumes: standing, walking right and left,
                // then each kill scene with shots through to the end (and after it, to see whether the last frame holds)
                var keys = DiagMode.Substring("costumes:".Length).Split(',').Select(k => k.Trim()).Where(k => k.Length > 0).ToList();
                var pick = Costumes.Where(c => c.HatId != null && keys.Contains(c.Key)).ToList();
                Add(0.5f, () => { try { lp.RpcSetColor(10); } catch { } });
                // size reference: the plain crewmate without a costume (2026-10-26)
                Add(0.6f, () => { try { lp.RpcSetHat("hat_NoHat"); } catch { } });
                Add(1.0f, () => DiagShot("plain_idle"));
                foreach (var c in pick) {
                    var cc = c;
                    Add(1.6f, () => lp.RpcSetHat(cc.HatId));
                    Add(0.4f, () => DiagShot(cc.Key + "_idle_0"));
                    Add(0.5f, () => DiagShot(cc.Key + "_idle_1"));
                    Add(0.3f, () => { diagWalk = 0.65f; });
                    for (int k = 0; k < 4; k++) { int kk = k; Add(0.13f, () => DiagShot(cc.Key + "_walk_" + kk)); }
                    Add(0.1f, () => { diagWalk = -0.65f; });
                    Add(0.5f, () => DiagShot(cc.Key + "_walkleft"));
                    Add(0.1f, () => { diagWalk = 0f; });
                    Add(0.15f, () => DiagShot(cc.Key + "_land"));                // flying costume: landing frames
                    Add(0.65f, () => { try { lp.RpcSetColor(4); } catch { } });
                    Add(0.6f, () => DiagShot(cc.Key + "_idle_color4"));
                    Add(0.2f, () => { try { lp.RpcSetColor(10); } catch { } });
                }
                if (keys.Contains("wardrobe")) {
                    // 0.1.3.23: what opening the wardrobe loads (every costume's idle loop), with the memory before and after
                    void Mem(string when) {
                        long priv = 0; try { priv = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64; } catch { }
                        ColdCasePlugin.Logger?.LogInfo($"[ColdCase] diag wardrobe {when}: managed {GC.GetTotalMemory(false) / 1048576} MB, process {priv / 1048576} MB");
                    }
                    Add(0.5f, () => { Mem("before"); foreach (var c in Costumes) EnsureFrames(c); });
                    for (int k = 0; k < 6; k++) { int kk = k; Add(5f, () => Mem($"after {5 * (kk + 1)} s")); }
                }
                void SceneShots(string shotKey, string sceneKey, int frames, float hold) {
                    float len = frames / KillFps;
                    // shots at 15/35/55/75/95 % of the scene, 0.5 s after its end (Medusa: statue still held) and after the hold
                    var shots = new List<(string tag, float t)>();
                    foreach (float f in new[] { 0.15f, 0.35f, 0.55f, 0.75f, 0.95f }) shots.Add(((shots.Count).ToString(), len * f));
                    shots.Add(("hold", len + 0.5f));
                    shots.Add(("after", len + hold + 1.0f));
                    Add(shots[0].t + 0.05f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag preview: " + Preview(sceneKey)));
                    for (int i = 0; i < shots.Count; i++) {
                        string tag = shotKey + "_kill_" + shots[i].tag;
                        Add(i + 1 < shots.Count ? shots[i + 1].t - shots[i].t : 0.5f, () => DiagShot(tag));
                    }
                }
                foreach (var c in pick) {
                    if (c.KillKey == null) continue;
                    SceneShots(c.Key, c.KillKey, c.KillFrames, c.KillHold);
                    // alternative scenes too (2026-10-26: xenobite, jasonlift redrawn)
                    if (c.Alt != null) foreach (var s in c.Alt) SceneShots(s.Key, s.Key, s.Frames, s.Hold);
                }
                Add(1.0f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag: all done"));
                Add(0f, () => Application.Quit());
                diagSteps = steps;
                return;
            }
            Add(0.5f, () => { try { lp.RpcSetColor(10); } catch { } });
            if (worn.Count > 0) {
                // --- calibration: the bare crewmate with the hat canvas rectangle, standing and walking
                string oldSkin = null;
                try { oldSkin = lp.Data.DefaultOutfit.SkinId; } catch { }
                Add(0.3f, () => { try { lp.RpcSetSkin("skin_None"); } catch { } });
                Add(2.0f, () => lp.RpcSetHat(worn[0].HatId));
                Add(0.25f, () => { diagHideHat = true; });
                Add(0.5f, () => { diagRectTag = "calib_idle"; DiagShot("calib_idle"); });
                Add(0.6f, () => { diagRunInPlace = true; });
                for (int k = 0; k < 44; k++) {
                    int kk = k;
                    Add(0.071f, () => { diagRectTag = "calib_run_" + kk; DiagShot("calib_run_" + kk); });
                }
                Add(0.3f, () => { diagRunInPlace = false; });
                Add(0.7f, () => { diagWalk = 1f; });
                for (int k = 0; k < 6; k++) {
                    int kk = k;
                    Add(0.11f, () => { diagRectTag = "calib_walk_" + kk; DiagShot("calib_walk_" + kk); });
                }
                Add(0.4f, () => { diagWalk = 0f; diagHideHat = false; });
                Add(0.3f, () => { try { if (!string.IsNullOrEmpty(oldSkin)) lp.RpcSetSkin(oldSkin); } catch { } });
            }
            foreach (var c in worn) {
                var cc = c;
                Add(1.6f, () => lp.RpcSetHat(cc.HatId));
                Add(0.4f, () => { diagRectTag = cc.Key + "_idle"; DiagShot(cc.Key + "_idle"); });
                Add(0.6f, () => { diagWalk = 1f; });
                for (int k = 0; k < 4; k++) {
                    int kk = k;
                    Add(0.13f, () => { diagRectTag = cc.Key + "_walk_" + kk; DiagShot(cc.Key + "_walk_" + kk); });
                }
                Add(0.7f, () => { diagWalk = -1f; });
                Add(0.2f, () => DiagShot(cc.Key + "_walkleft"));
                Add(0.6f, () => { diagWalk = 0f; });
            }
            foreach (var c in Costumes) {
                if (c.KillKey == null) continue;
                var cc = c;
                var keys = new List<string> { cc.KillKey };
                if (cc.Alt != null) foreach (var alt in cc.Alt) keys.Add(alt.Key);
                foreach (var key in keys) {
                    var kk = key;
                    Add(0.55f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag preview: " + Preview(kk)));
                    Add(0.55f, () => DiagShot(kk + "_kill_1"));
                    Add(0.75f, () => DiagShot(kk + "_kill_2"));
                    Add(0.9f, () => DiagShot(kk + "_kill_3"));
                    Add(1.0f, () => DiagShot(kk + "_kill_4"));
                    Add(1.0f, () => DiagShot(kk + "_kill_5"));
                }
            }
            Add(1.0f, () => ColdCasePlugin.Logger?.LogInfo("[ColdCase] diag: all done"));
            Add(0f, () => Application.Quit());
            diagSteps = steps;
        }

        [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
        static class DiagHudPatch {
            static void Postfix() {
                try {
                    if (!DiagOn) return;
                    if (AmongUsClient.Instance == null || AmongUsClient.Instance.NetworkMode != NetworkModes.FreePlay) return;
                    var lp = PlayerControl.LocalPlayer;
                    if (ShipStatus.Instance == null || lp == null) { diagAt = -1f; return; }
                    float now = Time.realtimeSinceStartup;
                    if (diagAt < 0f) { diagAt = now + 8f; return; }
                    if (now < diagAt) return;
                    if (diagSteps == null) DiagBuild(lp);
                    if (diagStep >= diagSteps.Count) return;
                    var step = diagSteps[diagStep++];
                    try { step.act(); } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"[ColdCase] diag step {diagStep}: {e.Message}"); }
                    diagAt = now + step.wait;
                } catch { }
            }
        }

        private static void ResetAll() {
            WinterBody.ResetAll();
            EndSequence();
            queue.Clear();
        }
    }
}
