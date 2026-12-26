// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Copy of a file shared by several mods: change the original (Shared/CalmEffects.cs), not this one.

/*
 * CalmEffects - one switch against flashing, camera shake and tilted pictures for all mods.
 *
 * The value lives in the AppDomain ("TORMods.CalmEffects", object[] { Func<bool>, Action<bool> }) and is owned by the mod
 * that comes first. That mod also puts the one entry "Reduce Flashes and Shaking" into the toggle list of the settings page
 * ("Unknowns.Options.Toggles", drawn by Unknown's Collection). Every other mod only reads it.
 *
 *   CalmEffects.Register(configEntry)   once in Load(). Keeps the config key each mod already has: whoever had the switch
 *                                       on in any of the mods has it on everywhere.
 *   CalmEffects.On                      true: no flash brighter than a third, no shake, no tilt. Only this player's screen.
 */

using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace UnknownsColdCase
{
    internal static class CalmEffects
    {
        private const string Key = "TORMods.CalmEffects";
        private const string ToggleKey = "Unknowns.Options.Toggles";
        private static ConfigEntry<bool> own;
        private static Func<bool> read;

        public static bool On
        {
            get
            {
                try { return read != null && read(); }
                catch { return false; }
            }
        }

        public static void Register(ConfigEntry<bool> entry)
        {
            own = entry;
            var domain = AppDomain.CurrentDomain;
            lock (domain)
            {
                if (domain.GetData(Key) is object[] shared && shared.Length == 2 && shared[0] is Func<bool> get && shared[1] is Action<bool> set)
                {
                    read = get;
                    if (own.Value && !get()) set(true);
                    var before = set;
                    // a change through the switch reaches the config of every mod
                    shared[1] = (Action<bool>)(v => { before(v); own.Value = v; });
                    own.Value = get();
                    return;
                }
                read = () => own.Value;
                var mine = new object[] { read, (Action<bool>)(v => own.Value = v) };
                domain.SetData(Key, mine);
                if (!(domain.GetData(ToggleKey) is List<object> list)) domain.SetData(ToggleKey, list = new List<object>());
                list.Add(new object[] { (Func<string>)(() => "Reduce Flashes and Shaking"), read, (Action<bool>)(v => ((Action<bool>)mine[1])(v)) });
            }
        }
    }
}
