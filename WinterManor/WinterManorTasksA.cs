// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere Winter, Gruppe A. Apply schaltet sie auf der Karte ein (WinterTaskKit.Use prueft, ob Atlas die Art kennt)
// und traegt Bilder und Texte ein.
// Die Bilder liegen als Resources/wmanor/task_wm_<art>_<teil>.png; erzeugt mit tools/wm_tasks_a (Prompts, Rohbilder in
// _rework/winter/roh/MA, bau_bilder.py schneidet und passt sie ein). Kennt das installierte Atlas eine Art nicht, bleibt der
// bisherige Baustein aus WinterManor.CustomTasks stehen.

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterManorTasksA
{
    internal static void Apply(AtlasMapDef d)
    {
        if (WinterTaskKit.Use(d, TaskTypes.UploadData, "tapedeck", "Record the Carols"))
            Own(d, "tapedeck", "mic", "reel", "knob", "player", "roller", "lever", "note", "meter");

        if (WinterTaskKit.Use(d, TaskTypes.EmptyGarbage, "sack", "Take Out the Wrapping Paper"))
            Own(d, "sack", "open", "closed", "item0", "item1", "item2", "item3", "item4", "chute", "scene");

        if (WinterTaskKit.Use(d, TaskTypes.FixWiring, "bulbs", "Hang the Fairy Lights"))
            Own(d, "bulbs", "rail", "bulb", "dead", "cap", "box", "plug");

        if (WinterTaskKit.Use(d, TaskTypes.SwipeCard, "signature", "Sign the Guest Book"))
            Own(d, "signature", "book", "ink", "quill", "blotter");

        if (WinterTaskKit.Use(d, TaskTypes.UnlockSafe, "wallsafe", "Unlock the Safe"))
            Own(d, "wallsafe", "safe", "open", "painting", "lamp", "book", "bookopen", "note", "dial",
                "sym0", "sym1", "sym2", "sym3", "sym4", "sym5");

        if (WinterTaskKit.Use(d, TaskTypes.CalibrateDistributor, "moodlight", "Balance the Dimmer Board"))
        {
            Own(d, "moodlight", "base", "key", "fill", "back");
            WinterTaskKit.Art(d, "moodlight", ("task_moodlight_knob.png", "task_wm_tapedeck_knob.png"));
        }

        if (WinterTaskKit.Use(d, TaskTypes.ResetBreakers, "boilers", "Release the Boiler Pressure"))
            Own(d, "boilers", "pipes", "gauge", "wheel", "steam");

        if (WinterTaskKit.Use(d, TaskTypes.DivertPower, "patchboard", "Route Generator Power"))
        {
            Own(d, "patchboard", "board", "jack", "plug", "card", "lever", "plate");
            foreach (var s in new[] { "Weapons", "Shields", "LifeSupp", "Nav", "Security", "Comms", "UpperEngine", "LowerEngine" })
                WinterTaskKit.Art(d, "patchboard", ($"task_patchboard_icon_{s}.png", $"task_wm_patchboard_icon_{s}.png"));
        }
    }

    /// <summary>Bilder eines Bausteins: task_&lt;art&gt;_&lt;teil&gt;.png -> task_wm_&lt;art&gt;_&lt;teil&gt;.png (Resources/wmanor).</summary>
    private static void Own(AtlasMapDef d, string kind, params string[] parts)
    {
        foreach (var p in parts) WinterTaskKit.Art(d, kind, ($"task_{kind}_{p}.png", $"task_wm_{kind}_{p}.png"));
    }
}
