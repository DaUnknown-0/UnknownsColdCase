// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterPets - the winter pets (Mini Reindeer, Scarf Penguin, Gingerbread Man, Mini Krampus; User 06.11.: "alle neuen Haustiere
 * bis auf Fledermaus und Bit in die Weihnachts-Mod"). Drawn by MiniMax H3-Image (01.12., Assets/Branding/winter_pets_h3/make_h3_pets.py; the Blender sheets from Assets/Branding/winter_pets are in git history), embedded here.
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
    };

    internal static void Publish()
    {
        try
        {
            var asm = typeof(WinterPets).Assembly;
            var list = new List<object>();
            foreach (var (key, name) in Pets)
            {
                byte[] sheet = Read(asm, $"UnknownsColdCase.Resources.pets.pet_{key}.png");
                byte[] meta = Read(asm, $"UnknownsColdCase.Resources.pets.pet_{key}.json");
                if (sheet == null || meta == null) { ColdCasePlugin.Logger.LogWarning($"[ColdCase] pet {key}: resources missing"); continue; }
                list.Add(new object[] { key, name, sheet, System.Text.Encoding.UTF8.GetString(meta), "pet_Crewmate", null });
            }
            AppDomain.CurrentDomain.SetData("UTSPets.External", list.ToArray());
            ColdCasePlugin.Logger.LogInfo($"[ColdCase] {list.Count} winter pet(s) handed to the pet tab");
        }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase] winter pets: {e.Message}"); }
    }

    private static byte[] Read(System.Reflection.Assembly asm, string name)
    {
        using var s = asm.GetManifestResourceStream(name);
        if (s == null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }
}
