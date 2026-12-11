// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Glacier Lodge, Gruppe B. Apply schaltet sie auf der Karte ein (WinterTaskKit.Use prueft, ob Atlas die Art kennt)
// und traegt Bilder und Texte ein.
// Die Bilder liegen als Resources/maps/glacier/task_glacier_<art>_<teil>.png; erzeugt mit tools/glacier_tasks_b (Prompts,
// Rohbilder in _rework/winter/roh/GB, make_images.py schneidet und passt sie ein). Kennt das installierte Atlas eine Art nicht,
// bleibt der bisherige Baustein aus map.json (customTasks) stehen.
// Mehrstufige Aufgaben laufen unter einer Art (Atlas-Fabrik GlacierMechanicsB): "infusion" waehlt an der Konsole Sauna oder Bar,
// "chop" ist an geraden Schritten der Holzstapel und an ungeraden der Ofen ("stoke"), "snowprobe" ist an Schritt 0 die Sonde und
// an Schritt 1 die Lawinentafel ("riskboard"). Deshalb stehen die Bilder des zweiten Bausteins auch unter der ersten Art.

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class GlacierTasksB
{
    private static readonly string[] Infusion = { "bucket", "ladle", "stove", "bench", "towel", "cloud", "scene" };
    private static readonly string[] Taproom = { "tower", "handle", "mug", "counter", "fill", "back" };
    private static readonly string[] Chop = { "stump", "log", "half", "axe", "pile", "scene" };
    private static readonly string[] Stoke = { "stove", "door", "log", "basket", "fire", "embers", "scene" };
    private static readonly string[] Probe = { "grip", "rock", "flag", "card", "snow", "ground", "scene" };
    private static readonly string[] Board = { "board", "pointer", "bolt" };

    internal static void Apply(AtlasMapDef d)
    {
        // Look After the Guests: Aufguss in der Sauna (LowerEngine/AlignEngineConsole/1), Zapfhahn an der Bar (UpperEngine/.../0)
        if (WinterTaskKit.Use(d, TaskTypes.AlignEngineOutput, "infusion", "Look After the Guests"))
        {
            Own(d, "infusion", "infusion", Infusion);
            Own(d, "infusion", "taproom", Taproom);
        }
        if (WinterTaskKit.Knows("taproom")) Own(d, "taproom", "taproom", Taproom);

        // Stoke the Stoves: Holzstapel im Ski Rental, Oefen in Sauna und Bar
        if (WinterTaskKit.Use(d, TaskTypes.FuelEngines, "chop", "Stoke the Stoves"))
        {
            Own(d, "chop", "chop", Chop);
            Own(d, "chop", "stoke", Stoke);
        }
        if (WinterTaskKit.Knows("stoke")) Own(d, "stoke", "stoke", Stoke);

        // Log the Snow Report: Messpunkte mit der Sonde, Abgabe an der Lawinentafel im Ski Patrol HQ
        if (WinterTaskKit.Use(d, TaskTypes.UploadData, "snowprobe", "Log the Snow Report"))
        {
            Own(d, "snowprobe", "snowprobe", Probe);
            Own(d, "snowprobe", "riskboard", Board);
            WinterTaskKit.Art(d, "snowprobe", ("task_riskboard_card.png", "task_glacier_snowprobe_card.png"));
        }
        if (WinterTaskKit.Knows("riskboard"))
        {
            Own(d, "riskboard", "riskboard", Board);
            WinterTaskKit.Art(d, "riskboard", ("task_riskboard_card.png", "task_glacier_snowprobe_card.png"));
        }

        // Neue Aufgaben auf geliehenen Traegern: nur, wenn die Kartendatei die Leihaufgabe (mit Konsole) schon fuehrt
        if (Borrowed(d, TaskTypes.FixShower) && WinterTaskKit.Use(d, TaskTypes.FixShower, "skiwax", "Wax the Skis"))
            Own(d, "skiwax", "skiwax", "ski", "wax", "scraper", "bench", "gloss", "scene");
        if (Borrowed(d, TaskTypes.PickUpTowels) && WinterTaskKit.Use(d, TaskTypes.PickUpTowels, "resurface", "Resurface the Ice"))
            Own(d, "resurface", "resurface", "rink", "machine");

        // Roast Marshmallows an der Feuerschale (Cafeteria/CleanToilet/0); Baustein aus Hollowmere Winter (AtlasManorC_Stickroast.cs)
        if (WinterTaskKit.Use(d, TaskTypes.CleanToilet, "stickroast", "Roast Marshmallows"))
            Own(d, "stickroast", "stickroast", "fire", "stick", "top", "bottom", "flame", "scene");
    }

    private static bool Borrowed(AtlasMapDef d, TaskTypes t)
    {
        foreach (var f in d.ForeignTasks) if (f.Type == t) return true;
        return false;
    }

    /// <summary>Bilder: "kind:task_&lt;src&gt;_&lt;teil&gt;.png" -> task_glacier_&lt;src&gt;_&lt;teil&gt;.png (Resources/maps/glacier).</summary>
    private static void Own(AtlasMapDef d, string kind, string src, params string[] parts)
    {
        foreach (var p in parts) WinterTaskKit.Art(d, kind, ($"task_{src}_{p}.png", $"task_glacier_{src}_{p}.png"));
    }
}
