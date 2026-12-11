// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterTaskKit - Helfer fuer die eigenen Minispiele der Winterkarten (10.12.2026). Die Bausteine liegen in Unknown's Atlas;
// ein aelteres Atlas kennt die neuen Arten nicht und wuerde das Minispiel sofort schliessen. Deshalb schaltet jede Karte eine
// Art nur ein, wenn Atlas sie kennt (AtlasMinigame.Knows, per Reflection, weil es die Methode erst ab diesem Stand gibt);
// sonst bleibt der Eintrag aus der Kartendatei stehen.

using System.Reflection;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterTaskKit
{
    private static MethodInfo _knows;
    private static bool _looked;

    /// <summary>Kennt das installierte Atlas diese Baustein-Art?</summary>
    internal static bool Knows(string kind)
    {
        try
        {
            if (!_looked)
            {
                _looked = true;
                _knows = typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.AtlasMinigame")
                    ?.GetMethod("Knows", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            }
            return _knows != null && (bool)_knows.Invoke(null, new object[] { kind });
        }
        catch { return false; }
    }

    /// <summary>Eigenes Minispiel fuer eine Aufgabe einschalten, wenn Atlas die Art kennt; optional neuer Aufgabenname.
    /// Liefert, ob eingeschaltet wurde (dann lohnen sich die TaskArt/TaskText-Eintraege).</summary>
    internal static bool Use(AtlasMapDef d, TaskTypes task, string kind, string name = null)
    {
        if (d == null || !Knows(kind)) return false;
        d.CustomTasks[task] = kind;
        if (name != null) d.TaskNames[task] = name;
        return true;
    }

    /// <summary>Bilder eines Bausteins fuer diese Karte: "kind:datei_im_baustein" -> eigene Datei.</summary>
    internal static void Art(AtlasMapDef d, string kind, params (string From, string To)[] files)
    {
        foreach (var (from, to) in files) d.TaskArt[kind + ":" + from] = to;
    }

    /// <summary>Texte eines Bausteins fuer diese Karte: "kind:TEXT IM BAUSTEIN" -> eigener Text.</summary>
    internal static void Text(AtlasMapDef d, string kind, params (string From, string To)[] texts)
    {
        foreach (var (from, to) in texts) d.TaskText[kind + ":" + from] = to;
    }
}
