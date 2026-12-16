// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterPets - the winter pets (Mini Reindeer, Scarf Penguin, Gingerbread Man, Mini Krampus; User 06.11.: "alle neuen Haustiere
 * bis auf Fledermaus und Bit in die Weihnachts-Mod"; Gingerdead Man added 13.12.). Drawn by MiniMax H3-Image (01.12.), moving since 12.12. (Assets/Branding/pet_anim
 * bends the one standing picture into walk, idle and pet frames). The sheets are not in the DLL: they come from the asset
 * repository (package "pets_winter", ColdCaseAssets), so the pets are handed over once that package is there.
 *
 * Forgotten Fixes (UsefulTORStuff) owns the pet tab (UTSPets). It reads pets of other mods from the AppDomain key
 * "UTSPets.External": object[] of object[] { key, name, sheet PNG, layout JSON (cell, cols, idle, walk, fps, height, drop),
 * carrier or null, lockedTo hashes or null }. No reference to that mod; without it nothing happens.
 * Players without Cold Case see the carrier pet (a mini crewmate) in their place.
 */

using System;
using System.Collections.Generic;
using System.IO;

namespace UnknownsColdCase;

internal static class WinterPets
{
    private static readonly (string Key, string Name)[] Pets =
    {
        ("reindeer", "Mini Reindeer"), ("penguin", "Scarf Penguin"), ("gingerbread", "Gingerbread Man"), ("krampus", "Mini Krampus"),
        ("gingerdead", "Gingerdead Man"),   // 13.12.: the gingerbread victim (sad face, stitched belly, jam), the mod's own cold case
    };

    /// <summary>Hands the pets over as soon as their package is there (at once on a normal start, else after the download;
    /// the pet tab looks for new pets every few seconds).</summary>
    internal static void Publish()
    {
        if (!ColdCaseAssets.Ready("pets_")) ColdCasePlugin.Logger.LogInfo("[ColdCase] winter pets wait for their asset package");
        ColdCaseAssets.WhenReady("pets_", HandOver);
    }

    private static void HandOver()
    {
        try
        {
            var list = new List<object>();
            foreach (var (key, name) in Pets)
            {
                byte[] sheet = ColdCaseAssets.Read($"UnknownsColdCase.Resources.pets.pet_{key}.png");
                byte[] meta = ColdCaseAssets.Read($"UnknownsColdCase.Resources.pets.pet_{key}.json");
                if (sheet == null || meta == null) { ColdCasePlugin.Logger.LogWarning($"[ColdCase] pet {key}: resources missing"); continue; }
                list.Add(new object[] { key, name, sheet, System.Text.Encoding.UTF8.GetString(meta), "pet_Crewmate", null });
            }
            AppDomain.CurrentDomain.SetData("UTSPets.External", list.ToArray());
            ColdCasePlugin.Logger.LogInfo($"[ColdCase] {list.Count} winter pet(s) handed to the pet tab");
        }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase] winter pets: {e.Message}"); }
    }
}
