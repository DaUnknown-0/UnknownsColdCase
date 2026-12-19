// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterMaps - die eigenen Winterkarten fuer Unknown's Atlas (2026-11-06): Glacier Lodge und Krampus Market (Graybox) und
// Polaris Express als Heiligabend-Nachtfahrt (Daten der Atlas-Zugkarte, eigene Bilder, Welt PolarWinterWorld).
//
// Atlas-Dateiformat (AtlasMapFile): tools/gen_winter_map.py schreibt map.json und das Kartenpaket nach Resources/maps/<key>.
// In der DLL stecken nur map.json, Kartenknopf und -symbol ("UnknownsColdCase.Resources.maps.<key>.<datei>"); Boden, Objekte,
// Konsolen und Minispielbilder kommen seit 12.12.2026 aus dem Asset-Repo (Pakete "<key>_map", "glacier_tasks", ColdCaseAssets).
// Eine Karte meldet sich deshalb erst an, wenn ihre Pakete da sind: sofort bei einem normalen Start, sonst nach dem Download.
// Ohne Atlas oder mit einem Atlas ohne Kartenformat melden sich die Karten nicht an.
// Welt-Mechaniken: Krampus Market (Lichtsabotage im Glockentakt), Glacier Lodge (glatte Eisbahn, GlacierIce.cs).

using System.IO;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterMaps
{
    // key (auch Ressourcen-Praefix), kurzer Name fuer die Knoepfe
    private static readonly (string Key, string Label)[] Maps =
    {
        ("glacier", "Glacier Lodge"),
        ("krampusmarket", "Krampus Market"),
        ("polarwinter", "Christmas Eve Express"),   // Polaris Express als Heiligabend-Nachtfahrt (tools/polar_winter.py)
    };

    internal static void Register()
    {
        if (typeof(AtlasMaps).Assembly.GetType("UnknownsAtlas.AtlasMapFile") == null)
        {
            ColdCasePlugin.Logger.LogWarning("[ColdCase/Maps] Unknown's Atlas is too old for map files - winter maps not registered");
            return;
        }
        try { PolarWinterWorld.Register(); }
        catch (System.Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase/Maps] Christmas Eve world not registered: {e.Message}"); }
        foreach (var (key, label) in Maps)
        {
            string k = key, l = label;
            if (!ColdCaseAssets.Ready(k + "_")) ColdCasePlugin.Logger.LogInfo($"[ColdCase/Maps] {l} waits for its asset packages");
            ColdCaseAssets.WhenReady(k + "_", () =>
            {
                try { RegisterOne(k, l); }
                catch (System.Exception e) { ColdCasePlugin.Logger.LogError($"[ColdCase/Maps] {l}: registration failed: {e}"); }
            });
        }
        // Hollowmere im Winter: C#-Kartendaten statt map.json (Kopie der grossen Hollowmere-Variante)
        if (!ColdCaseAssets.Ready("wmanor_")) ColdCasePlugin.Logger.LogInfo("[ColdCase/Maps] Hollowmere Winter waits for its asset packages");
        ColdCaseAssets.WhenReady("wmanor_", () =>
        {
            try { WinterManor.Register(); }
            catch (System.Exception e) { ColdCasePlugin.Logger.LogError($"[ColdCase/Maps] Hollowmere Winter: registration failed: {e}"); }
        });
    }

    // Separate method: AtlasMapFile is only resolved once the check above has passed.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void RegisterOne(string key, string label)
    {
        var asm = ColdCaseAssets.ResourceAssembly;
        string ns = "UnknownsColdCase.Resources.maps." + key;
        string json;
        using (var s = asm.GetManifestResourceStream(ns + ".map.json"))
        {
            if (s == null) { ColdCasePlugin.Logger.LogError($"[ColdCase/Maps] {label}: map.json not embedded"); return; }
            using var r = new StreamReader(s);
            json = r.ReadToEnd();
        }
        var probe = AtlasMapFile.Read(json, asm, ns);            // fails loud here, not at the first round
        bool ok = AtlasMaps.Register(key, label, () => Make(key, json, asm, ns), asm, ns,
            button: $"button_{key}.png", icon: $"icon_{key}.png", contentVersion: ColdCasePlugin.PluginVersion);
        if (ok) { WinterMapIntro.Register(key); ColdCaseLive.Source(key); }
        ColdCasePlugin.Logger.LogInfo($"[ColdCase/Maps] {probe.DisplayName} {(ok ? "registered with" : "NOT registered with")} Unknown's Atlas " +
                                      $"({probe.Rooms?.Length ?? 0} rooms, {probe.Consoles?.Count ?? 0} consoles)");
    }

    // Fresh definition per build; maps with their own mechanics get a fresh world object with it.
    private static AtlasMapDef Make(string key, string json, System.Reflection.Assembly asm, string ns)
    {
        var d = AtlasMapFile.Read(json, asm, ns);
        if (key == KrampusMarketWorld.Key && d != null && d.World == null) d.World = new KrampusMarketWorld();
        if (key == GlacierIceWorld.Key && d != null && d.World == null) d.World = GlacierGondola.Wrap(d, GlacierIceWorld.TryCreate(d));   // Eisbahn + Seilbahn
        if (key == GlacierIceWorld.Key && d != null)
        {
            // Eigene Minispiele (10.12.), je Gruppe eine Datei; ein Fehler in einer Gruppe darf die Karte nicht kosten
            foreach (var apply in new System.Action<AtlasMapDef>[] { GlacierTasksA.Apply, GlacierTasksB.Apply, GlacierTasksC.Apply, WinterTasksChute.Apply })
            {
                try { apply(d); }
                catch (System.Exception e) { ColdCasePlugin.Logger.LogError($"[ColdCase/Maps] Glacier Lodge own minigames: {e}"); }
            }
        }
        return d;
    }
}
