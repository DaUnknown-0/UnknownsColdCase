// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Based on The Other Roles (https://github.com/TheOtherRolesAU/TheOtherRoles), GPL-3.0.

/*
 * UNKNOWN'S COLD CASE - the winter add-on for Unknown's Collection (private until the user says otherwise).
 *
 *   - WinterCostumes.cs: full-body winter costume hats (Krampus, Snowman, Gingerbread, Yeti, Christmas Sweater) with
 *     idle/walk animation; kill scenes follow later (the playback is already there).
 *   - Maps for Unknown's Atlas (soft dependency): Glacier Lodge and Krampus Market as grayboxes, later a winter
 *     Hollowmere and the Polaris Express winter edition.
 *
 * Started on 2026-11-05 as a COMPLETELY standalone mod (user): the costume engine, asset store, updater and handshake
 * are its own and reference no other add-on. It runs on UC's infrastructure (RPC channel 230, option tabs, tick/reset
 * hooks), hence the hard dependency on Unknown's Collection, which in turn never mentions this mod.
 *
 * Family plumbing like the other mods: Mod Manager registration (AppDomain, with "DeletePaths" for the red delete
 * button), self-updater (ColdCaseUpdater), version line in the shared "Unknown's Collective" readout. The version is
 * stamped from the git tag by the release workflow.
 */

using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace UnknownsColdCase;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInProcess("Among Us.exe")]
[BepInDependency("me.eisbison.theotherroles", BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency("com.tormod.unknownscollection", BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(AtlasGuid, BepInDependency.DependencyFlags.SoftDependency)]
public class ColdCasePlugin : BasePlugin
{
    public const string PluginGuid = "com.daunknown.unknownscoldcase";
    public const string PluginName = "Unknown's Cold Case";
    public const string PluginVersion = "1.1.0";
    public static readonly System.Version Version = System.Version.Parse(PluginVersion);
    internal const string AtlasGuid = "com.daunknown0.atlas";
    internal static readonly Color Ice = new Color(0.55f, 0.85f, 1f);

    public static ManualLogSource Logger { get; private set; }
    public static ConfigEntry<bool> CfgEnabled;
    // One switch for all mods (CalmEffects.cs), this is only where Cold Case remembers it. Local, no lobby effect.
    public static ConfigEntry<bool> ReduceFlashes;
    internal static bool Calm => CalmEffects.On;

    /// <summary>Unknown's Atlas is loaded (the maps need it).</summary>
    internal static bool HasAtlas { get; private set; }

    public override void Load()
    {
        Logger = Log;
        CfgEnabled = Config.Bind("General", "Enabled", true, "Master switch of Unknown's Cold Case.");
        ReduceFlashes = Config.Bind("Accessibility", "ReduceFlashes", false,
            "Damp flashing, shaking and swaying pictures on your screen (one switch for all mods, also in the settings menu: \"Reduce Flashes and Shaking\"). Only affects you.");

        // Mod Manager (hosted by Forgotten Fixes / UsefulTORStuff): AppDomain registry, no compile-time
        // reference. Before the Enabled gate, so a disabled mod still shows up there. DeletePaths tells the
        // delete button which folders belong to this mod (relative to the BepInEx folder).
        try
        {
            var modData = new System.Collections.Generic.Dictionary<string, object>
            {
                { "Guid", PluginGuid },
                { "Name", PluginName },
                { "Version", Version },
                { "RepositoryOwner", ColdCaseUpdater.RepositoryOwner },
                { "RepositoryName", ColdCaseUpdater.RepositoryName },
                { "ButtonColor", Ice },
                { "Enabled", CfgEnabled },
                { "RuntimeEnabled", CfgEnabled.Value },
                { "DeletePaths", new[] { "coldcase-assets", "config/UnknownsColdCase" } },
            };
            System.AppDomain.CurrentDomain.SetData($"ModManager.RegisteredMod.{PluginGuid}", modData);
        }
        catch (System.Exception ex)
        {
            Logger.LogError($"[ColdCase] Failed to register in Mod Manager: {ex}");
        }

        AddComponent<ColdCaseUpdater>();

        if (!CfgEnabled.Value)
        {
            Logger.LogInfo($"[ColdCase] {PluginName} {PluginVersion}: Enabled=false - patches NOT applied.");
            return;
        }

        CalmEffects.Register(ReduceFlashes);

        // Artwork comes from the asset repository (ColdCaseAssets), not from the DLL. Before PatchAll: the costume
        // setup there asks whether the packages are ready.
        var source = Config.Bind("Assets", "DownloadSource", "",
            "Leave empty. Test override for the asset download (only the asset repository or http://127.0.0.1:<port>/).");
        var assetHost = AddComponent<ColdCaseAssetHost>();
        ColdCaseAssets.Start(assetHost, source.Value);
        // costumes added later without a mod update (extra/costumes.json in the asset repository)
        ColdCaseExtraCostumes.Start(assetHost);

        // winter pets for Forgotten Fixes' pet tab (handed over through the AppDomain, no reference to that mod)
        WinterPets.Publish();

        // PatchAll runs the HarmonyPrepare hook that sets the costumes up (WinterCostumes.KillHook.Prepare).
        // Every option created from here to the end of Load is this mod's (HostOptionGate).
        var optionsBefore = HostOptionGate.Snapshot();
        new Harmony(PluginGuid).PatchAll();
        // host options of the small winter features, after the costume options so they follow them in the list
        WinterExtras.CreateOptions();

        try { HasAtlas = IL2CPPChainloader.Instance.Plugins.ContainsKey(AtlasGuid); } catch { }
        if (HasAtlas)
        {
            try { RegisterMaps(); }
            catch (System.Exception ex) { Logger.LogError($"[ColdCase] winter map registration failed: {ex}"); }
        }
        HostOptionGate.AddNewSince(optionsBefore);
        ColdCaseHandshake.RegisterPause(Config);
        Logger.LogInfo($"[ColdCase] {PluginName} {PluginVersion} loaded{(HasAtlas ? "" : " (Unknown's Atlas missing: no winter maps)")}.");
    }

    // Separate method so the Atlas types are only resolved when Atlas is actually installed.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void RegisterMaps() => WinterMaps.Register();
}

// Version line in the top-corner PingTracker readout, folded into the shared "Unknown's
// Collective" line alongside this project family's other mods (see UnknownsCollective.cs).
[HarmonyPatch(typeof(PingTracker), nameof(PingTracker.Update))]
internal static class ColdCaseVersionDisplayPatch
{
    private static string cachedLine;

    [HarmonyPriority(Priority.Low)]
    public static void Postfix(PingTracker __instance)
    {
        if (ReferenceEquals(__instance, null) || ReferenceEquals(__instance.text, null) || __instance.text.m_CachedPtr == System.IntPtr.Zero) return;   // no Unity ==: it boxes a bool per call (il2cpp heap), every frame in every mod
        string text = __instance.text.text;
        if (string.IsNullOrEmpty(text)) return;

        cachedLine ??= $"<color=#8CD9FF>{ColdCasePlugin.PluginName}</color> v{VersionDisplay.Format(ColdCasePlugin.Version)}";
        UnknownsCollective.Contribute(ColdCasePlugin.PluginGuid, cachedLine);
        text = UnknownsCollective.Render(__instance.text, text);
        // TMP rebuilds its mesh on every assignment, even with an identical string
        if (!string.Equals(__instance.text.text, text, System.StringComparison.Ordinal))
            __instance.text.text = text;
    }
}
