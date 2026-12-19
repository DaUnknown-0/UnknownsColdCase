// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterManor - Hollowmere Manor im Winter (User 05.11.: "Hollowmere für Winter vorbereiten", eigene Kopie in Cold Case, von keinem
// anderen Add-on abhaengig). Grundriss, Raeume, Konsolen und Minispiele sind die der grossen Hollowmere-Variante
// (WinterManorData.g.cs, kopiert von tools/winter_manor.py); Boden und Dinge im Freien sind eingeschneit (Resources/wmanor).
// Welt-Mechanik: WinterManorWorld (Schneefall draussen, Atemwoelkchen, Frostrand bei der Kaelte-Sabotage).
// Die Mechaniken der Herbstfassung (Engel, Beschwoerung, Geheimgaenge, Dixi ...) gehoeren nicht dazu.
// Weihnachtsdeko: WinterManorXmas.g.cs (tools/winter_xmas.py, nach winter_manor.py laufen lassen), Muetzen: WinterManorHats.g.cs
// (tools/winter_hats.py, danach). Vorspann: WinterManorIntro.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterManor
{
    public const string Key = "wintermanor";
    public const string DisplayName = "Hollowmere Manor: Winter";
    private const string Ns = "UnknownsColdCase.Resources.wmanor";

    internal static void Register()
    {
        if (typeof(AtlasMapDef).GetField("World") == null)
        {
            ColdCasePlugin.Logger.LogError($"[ColdCase/Manor] {DisplayName} needs Unknown's Atlas 1.0.0.2 or newer - map not registered");
            return;
        }
        bool ok = AtlasMaps.Register(Key, "Hollowmere Winter", Make, ColdCaseAssets.ResourceAssembly, Ns,
            button: "button_wmanor.png", icon: "icon_wmanor.png", contentVersion: ColdCasePlugin.PluginVersion);
        ColdCasePlugin.Logger.LogInfo($"[ColdCase/Manor] {DisplayName} {(ok ? "registered with" : "NOT registered with")} Unknown's Atlas");
        if (ok) { WinterManorIntro.Register(); ColdCaseLive.Source(Key); }
    }

    // wie Hollowmere: Aufgaben aus Airship am selben Platz (Reihenfolge nie umstellen, jeder Eintrag reserviert einen Task-Index)
    private static readonly (TaskTypes, int, string, SystemTypes)[] Borrowed =
    {
        (TaskTypes.MakeBurger, 4, "LowerEngine/MakeBurger/0", SystemTypes.LowerEngine),
        (TaskTypes.UnlockSafe, 4, "Admin/UnlockSafe/0", SystemTypes.Admin),
        (TaskTypes.ResetBreakers, 4, "Electrical/PressureValve/0", SystemTypes.Electrical),
        (TaskTypes.FixShower, 4, "Storage/WaterBench/0", SystemTypes.Storage),
        (TaskTypes.CleanToilet, 4, "UpperEngine/Campfire/0", SystemTypes.UpperEngine),
        (TaskTypes.PutAwayPistols, 4, "UpperEngine/CampGenerator/0", SystemTypes.UpperEngine),
        (TaskTypes.PolishRuby, 4, "MainHall/Catering/0", SystemTypes.MainHall),
        (TaskTypes.PickUpTowels, 4, "Storage/FeedPlant/0", SystemTypes.Storage),
    };

    private static AtlasMapDef Make()
    {
        var d = new AtlasMapDef
        {
            Key = Key, DisplayName = DisplayName, ResourcePrefix = "villa",
            ResourceAssembly = ColdCaseAssets.ResourceAssembly, ResourceNamespace = Ns, BuiltInEffects = false,
            MinimapFile = "villa_minimap_large.png",
            MinX = WinterManorData.MinX, MinY = WinterManorData.MinY, MaxX = WinterManorData.MaxX, MaxY = WinterManorData.MaxY,
            Walls = WinterManorData.Walls, ShadowWalls = WinterManorData.ShadowWalls,
            Opaque = WinterManorData.Opaque, OpaqueCastsShadow = WinterManorData.OpaqueCastsShadow,
            // Weihnachtsdeko (tools/winter_xmas.py): eigener Atlas, Sperren am Fuss der grossen Stuecke
            // dazu die Winterdeko (tools/winter_deco.py): Sperren am Fuss der grossen Stuecke
            Glass = WinterManorData.Glass.Concat(WinterManorXmas.Glass).Concat(WinterManorDeco.Glass).ToArray(), Rooms = WinterManorData.Rooms, Hallways = WinterManorData.Hallways,
            FloorPixelsPerMeter = WinterManorData.FloorPixelsPerMeter, FloorTiles = WinterManorData.FloorTiles,
            PropPixelsPerMeter = WinterManorData.PropPixelsPerMeter,
            // Weihnachtsmuetzen (tools/winter_hats.py) stehen hinten: die Indizes von PropTops gelten fuer WinterManorData.Props
            // Winterdeko innen und aussen (tools/winter_deco.py) ganz hinten
            Props = WinterManorData.Props.Concat(WinterManorXmas.Props).Concat(WinterManorHats.Props).Concat(WinterManorDeco.Props).ToArray(),
            // "Bake Cookies" haengt im Winter am Lebkuchentisch statt am Herd (tools/winter_xmas.py, User 09.12.)
            // "Shoo the Crows" bekommt eine eigene Konsole im Brunnenhof (WinterManorTasksD, 11.12.)
            ConsoleSprites = WinterManorData.ConsoleSprites.Select(c => c.Key == WinterManorXmas.BakeConsole.Key ? WinterManorXmas.BakeConsole : c)
                .Append(WinterManorTasksD.CrowsConsole).ToArray(),
            Consoles = new Dictionary<string, Vector2>(WinterManorData.Consoles) { [WinterManorXmas.BakeConsole.Key] = WinterManorXmas.BakeConsoleAt,
                [WinterManorTasksD.CrowsConsole.Key] = WinterManorTasksD.CrowsConsoleAt },
            ForeignTasks = Borrowed,
            EmergencyButton = WinterManorData.EmergencyButton, SurveillanceConsole = WinterManorData.SurveillanceConsole,
            AdminTable = WinterManorData.AdminTable, FreeplayLaptop = WinterManorData.FreeplayLaptop,
            Spawn = WinterManorData.Spawn, SpawnRadius = WinterManorData.SpawnRadius,
            Vents = WinterManorData.Vents, VentNetworks = WinterManorData.VentNetworks,
            VerticalDoors = WinterManorData.VerticalDoors, HorizontalDoors = WinterManorData.HorizontalDoors,
            Cameras = WinterManorData.Cameras, MapButtons = WinterManorData.MapButtons, MapLabels = WinterManorData.MapLabels,
            CameraColor = new Color(0.07f, 0.09f, 0.13f),
            // Halle (Spawn), Vorplatz, Friedhof, Brunnenhof, Gewaechshaus
            ViewSpots = new Vector2[] { new(0f, -1.0f), new(1.0f, -13.0f), new(28.0f, -6.0f), new(17.0f, -15.0f), new(28.0f, 7.0f) },
            TaskNames = TaskNames(), CustomTasks = CustomTasks(), TaskArt = TaskArt(), TaskText = TaskText(),
        };
        typeof(AtlasMapDef).GetField("CameraZoom")?.SetValue(d, 1.35f);
        typeof(AtlasMapDef).GetField("PropTops")?.SetValue(d, WinterManorData.PropTops);
        // Kollisionspruefung 15.11. (W-2): das Teleskop hatte die Box um das Rohr, die Stativbeine standen 0,6 m davor frei.
        // Atlas kennt ConsoleFootprints erst seit 15.11.; aelteres Atlas: Feld fehlt, nichts passiert.
        typeof(AtlasMapDef).GetField("ConsoleFootprints")?.SetValue(d, new System.Collections.Generic.Dictionary<string, float[]>
        {
            ["Nav/StabilizeSteeringConsole/0"] = new[] { -0.55f, -0.53f, 0.6f, 0.2f },
            // Kollisionspruefung 16.12. (W-1): die Box aus dem Bild spannte sich von der Vogelscheuche bis zum Glockenpfosten
            // ueber leeren Boden. Leer = keine Box, die beiden Pfosten sperren als Glas (winter_manor.py COLLISION_ADD).
            ["Weapons/WeaponConsole/0"] = new float[0],
            // W-15: die automatische Box endete 0,31 bis 0,38 m noerdlich des gezeichneten Fusses. SurveillanceConsole bleibt
            // automatisch: als SystemConsole prueft sie die Linie zum Konsolenpunkt, und der laege dann in der Box.
            ["UpperEngine/FuelEngineConsole/0"] = new[] { -0.33f, -0.3f, 0.19f, 0.53f },
            ["Electrical/CalibrateConsole/0"] = new[] { -0.31f, -0.23f, 0.53f, 0.38f },
            ["Storage/gasCanConsole/0"] = new[] { -0.44f, -0.26f, 0.45f, 0.34f },
        });
        // Eigenes Minispiel fuer "Bake Cookies" (ausstechen, backen) erst ab dem Atlas mit dem Baustein "bake"; ein aelteres
        // Atlas kennt die Art nicht und wuerde das Minispiel sofort schliessen, dort bleibt es beim geliehenen Minispiel.
        if (typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.BakeMechanic") != null) d.CustomTasks[TaskTypes.MakeBurger] = "bake";
        d.World = new WinterManorWorld();
        AddTaskFx(d);
        // Eigene Minispiele (10.12.), je Gruppe eine Datei; ein Fehler in einer Gruppe darf die Karte nicht kosten
        foreach (var apply in new System.Action<AtlasMapDef>[] { WinterManorTasksA.Apply, WinterManorTasksB.Apply, WinterManorTasksC.Apply, WinterManorTasksD.Apply, WinterTasksChute.Apply })
        {
            try { apply(d); }
            catch (System.Exception e) { ColdCasePlugin.Logger.LogError($"[ColdCase/Manor] own minigames: {e}"); }
        }
        return d;
    }

    // Welt-Effekte der sichtbaren Tasks (Beweis fuer andere Spieler, AtlasWorldFx). Feld und Typ gibt es erst ab dem
    // Atlas mit TaskFx, daher per Reflection; aelteres Atlas: Feld fehlt, nichts passiert.
    private static void AddTaskFx(AtlasMapDef d)
    {
        try
        {
            var dict = typeof(AtlasMapDef).GetField("TaskFx")?.GetValue(d) as System.Collections.IDictionary;
            var type = typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.AtlasTaskFx");
            if (dict == null || type == null) return;
            void Add(TaskTypes task, string kind, string art, int count, float scale, float time, float spread, float dy, Color? color = null)
            {
                var fx = System.Activator.CreateInstance(type);
                type.GetField("Kind").SetValue(fx, kind);
                type.GetField("Art").SetValue(fx, art);
                type.GetField("Count").SetValue(fx, count);
                type.GetField("Scale").SetValue(fx, scale);
                type.GetField("Time").SetValue(fx, time);
                type.GetField("Spread").SetValue(fx, spread);
                type.GetField("Dy").SetValue(fx, dy);
                if (color.HasValue) type.GetField("Color").SetValue(fx, color.Value);
                dict[task] = fx;
            }
            Add(TaskTypes.PrimeShields, "lamps", "task_fx_flame.png", 4, 0.35f, 6f, 0.4f, 1.0f);                 // Light the Advent Candles
            Add(TaskTypes.ClearAsteroids, "burst", "task_wm_crows_glide.png", 4, 0.45f, 1.4f, 2.0f, 0.7f);       // Shoo the Crows
            Add(TaskTypes.EmptyGarbage, "burst", "task_fx_paper.png", 6, 0.5f, 1.2f, 1.2f, 0.6f);                // Take Out the Wrapping Paper
        }
        catch (System.Exception e) { ColdCasePlugin.Logger.LogWarning($"[ColdCase/Manor] task effects: {e.Message}"); }
    }

    private static Dictionary<TaskTypes, string> CustomTasks() => new()
    {
        { TaskTypes.FixWiring, "splice" }, { TaskTypes.SwipeCard, "timecard" }, { TaskTypes.CalibrateDistributor, "climate" },
        { TaskTypes.ChartCourse, "constellation" }, { TaskTypes.CleanO2Filter, "dust" }, { TaskTypes.DivertPower, "route" },
        { TaskTypes.PrimeShields, "lanterns" }, { TaskTypes.StabilizeSteering, "projector" }, { TaskTypes.UnlockManifolds, "hiero" },
        { TaskTypes.UploadData, "audio" }, { TaskTypes.AlignEngineOutput, "generator" }, { TaskTypes.ClearAsteroids, "moths" },
        { TaskTypes.EmptyGarbage, "bins" }, { TaskTypes.FuelEngines, "refuel" }, { TaskTypes.InspectSample, "pigment" },
        { TaskTypes.StartReactor, "spirit" },
        { TaskTypes.RestoreOxy, "waterworks" }, { TaskTypes.FixLights, "fusebox" },
        { TaskTypes.ResetBreakers, "valves" }, { TaskTypes.FixShower, "watering" }, { TaskTypes.CleanToilet, "roast" },
        { TaskTypes.PutAwayPistols, "generator" }, { TaskTypes.PolishRuby, "lunch" },
        { TaskTypes.PickUpTowels, "feed" },
    };

    // Minispiel-Bilder: dieselben Dateien wie Hollowmere (Resources/wmanor/task_villa_*.png)
    private static Dictionary<string, string> TaskArt() => new()
    {
        { "task_museum_panel.png", "task_villa_panel.png" }, { "task_wald_panel.png", "task_villa_panel.png" },
        { "task_shop_panel.png", "task_villa_panel.png" }, { "task_steel_panel.png", "task_villa_machine.png" },
        { "task_ui_plaque.png", "task_ui_plaque_wmanor.png" },      // Titelschild der gemeinsamen Rueckmeldung (04.12.)
        { "dust:task_museum_dino.png", "task_villa_flue.png" }, { "dust:task_museum_dust.png", "task_villa_soot.png" },
        { "dust:task_brush.png", "task_villa_brush.png" },
        { "moths:task_gallery.png", "task_villa_window.png" }, { "moths:task_moth.png", "task_villa_bat.png" },
        { "moths:task_torch.png", "task_villa_broom.png" }, { "moths:task_jar.png", "task_villa_openwindow.png" },
        { "lanterns:task_dock_night.png", "task_villa_chapel.png" }, { "lanterns:task_lantern_on.png", "task_villa_candle_on.png" },
        { "lanterns:task_lantern_off.png", "task_villa_candle_off.png" },
        { "climate:task_gauge_band.png", "task_villa_gauge_band.png" }, { "climate:task_needle.png", "task_villa_needle.png" },
        { "generator:task_generator.png", "task_villa_generator.png" },
        { "refuel:task_boiler.png", "task_villa_drum.png" }, { "refuel:task_can.png", "task_villa_jerrycan.png" },
        { "constellation:task_card.png", "task_villa_starcard.png" }, { "constellation:task_sky.png", "task_villa_sky.png" },
        { "projector:task_sky.png", "task_villa_moonsky.png" },
        { "pigment:task_vial.png", "task_villa_vial.png" }, { "pigment:task_strip.png", "task_villa_strip.png" },
        { "audio:task_photo.png", "task_villa_reelcan.png" }, { "audio:task_deer.png", "task_villa_scene.png" },
        { "audio:task_pc.png", "task_villa_recorder.png" }, { "audio:task_dock.png", "task_villa_reeldock.png" },
        { "audio:task_sdcard.png", "task_villa_tape.png" }, { "audio:task_audioguide.png", "task_villa_reel.png" },
        { "audio:task_icon_dino.png", "task_villa_icon_candle.png" }, { "audio:task_icon_mummy.png", "task_villa_icon_skull.png" },
        { "audio:task_icon_planet.png", "task_villa_icon_bat.png" }, { "audio:task_icon_gem.png", "task_villa_icon_key.png" },
        { "audio:task_icon_painting.png", "task_villa_icon_raven.png" },
        { "timecard:task_timecard.png", "task_villa_callsheet.png" }, { "timecard:task_clock.png", "task_villa_watch.png" },
        { "bins:task_bin_paper.png", "task_villa_bin_paper.png" }, { "bins:task_bin_glass.png", "task_villa_bin_glass.png" },
        { "bins:task_bin_rest.png", "task_villa_bin_rest.png" }, { "bins:task_container.png", "task_villa_container.png" },
        { "bins:task_trash_brochure.png", "task_villa_trash_brochure.png" }, { "bins:task_trash_ticket.png", "task_villa_trash_ticket.png" },
        { "bins:task_trash_bottle.png", "task_villa_trash_bottle.png" }, { "bins:task_trash_jar.png", "task_villa_trash_jar.png" },
        { "bins:task_trash_wrapper.png", "task_villa_trash_wrapper.png" }, { "bins:task_trash_apple.png", "task_villa_trash_apple.png" },
        { "route:task_socket.png", "task_villa_socket.png" }, { "route:task_plug.png", "task_villa_plug.png" },
        { "route:task_switch_plate.png", "task_villa_switchplate.png" }, { "route:task_switch_lever.png", "task_villa_switchlever.png" },
        { "fusebox:task_fuse_ok.png", "task_villa_fuse_ok.png" }, { "fusebox:task_fuse_dead.png", "task_villa_fuse_dead.png" },
        { "fusebox:task_fuse_new.png", "task_villa_fuse_new.png" },
        { "fusebox:task_switch_plate.png", "task_villa_switchplate.png" }, { "fusebox:task_switch_lever.png", "task_villa_switchlever.png" },
        { "hiero:task_cartouche.png", "task_villa_tile.png" },
        { "hiero:task_glyph0.png", "task_villa_rune0.png" }, { "hiero:task_glyph1.png", "task_villa_rune1.png" },
        { "hiero:task_glyph2.png", "task_villa_rune2.png" }, { "hiero:task_glyph3.png", "task_villa_rune3.png" },
        { "hiero:task_glyph4.png", "task_villa_rune4.png" }, { "hiero:task_glyph5.png", "task_villa_rune5.png" },
        { "hiero:task_glyph6.png", "task_villa_rune6.png" }, { "hiero:task_glyph7.png", "task_villa_rune7.png" },
        { "hiero:task_glyph8.png", "task_villa_rune8.png" }, { "hiero:task_glyph9.png", "task_villa_rune9.png" },
        { "waterworks:task_pipes.png", "task_villa_pipes.png" }, { "waterworks:task_valve.png", "task_villa_wheel.png" },
        { "waterworks:task_card.png", "task_villa_plan.png" },
        { "watering:task_hold_center.png", "task_villa_water_bench.png" }, { "watering:task_hold_off.png", "task_villa_plant_dry.png" },
        { "watering:task_hold_on.png", "task_villa_plant_wet.png" }, { "watering:task_hold_tool.png", "task_villa_wateringcan.png" },
        { "roast:task_hold_center.png", "task_villa_campfire.png" }, { "roast:task_hold_off.png", "task_villa_marsh_raw.png" },
        { "roast:task_hold_on.png", "task_villa_marsh_gold.png" },
        { "lunch:task_bin_paper.png", "task_villa_plate.png" }, { "lunch:task_bin_glass.png", "task_villa_tray.png" },
        { "lunch:task_bin_rest.png", "task_villa_trashbag.png" },
        { "lunch:task_trash_brochure.png", "task_villa_sandwich.png" }, { "lunch:task_trash_ticket.png", "task_villa_cookie.png" },
        { "lunch:task_trash_bottle.png", "task_villa_soda.png" }, { "lunch:task_trash_jar.png", "task_villa_coffee.png" },
        { "lunch:task_trash_wrapper.png", "task_villa_napkin.png" }, { "lunch:task_trash_apple.png", "task_villa_peel.png" },
        { "feed:task_hold_center.png", "task_villa_feed_plant.png" }, { "feed:task_hold_off.png", "task_villa_feed_hungry.png" },
        { "feed:task_hold_on.png", "task_villa_feed_fed.png" }, { "feed:task_hold_tool.png", "task_villa_feed_meat.png" },
        // Bake Cookies (tools/gen_bake_task.py)
        { "bake:task_bake_board.png", "task_villa_bake_board.png" }, { "bake:task_bake_tray.png", "task_villa_bake_tray.png" },
        { "bake:task_bake_cutter.png", "task_villa_bake_cutter.png" },
        { "bake:task_bake_raw.png", "task_villa_bake_raw.png" }, { "bake:task_bake_done.png", "task_villa_bake_done.png" },
        { "bake:task_bake_raw_1.png", "task_villa_bake_raw_1.png" }, { "bake:task_bake_done_1.png", "task_villa_bake_done_1.png" },
        { "bake:task_bake_raw_2.png", "task_villa_bake_raw_2.png" }, { "bake:task_bake_done_2.png", "task_villa_bake_done_2.png" },
        { "bake:task_bake_raw_3.png", "task_villa_bake_raw_3.png" }, { "bake:task_bake_done_3.png", "task_villa_bake_done_3.png" },
    };

    private static Dictionary<string, string> TaskText() => new()
    {
        { "audio:FIND THE ANIMAL", "FIND THE SCENE" }, { "audio:EXHIBIT", "SCENE" },
        { "audio:TRACK 1", "REEL 1" }, { "audio:TRACK 2", "REEL 2" }, { "audio:TRACK 3", "REEL 3" },
        { "bins:PAPER", "SCRIPTS" }, { "bins:GLASS", "BOTTLES" }, { "bins:OTHER", "PROPS" },
        { "climate:TEMP", "KEY" }, { "climate:HUMIDITY", "FILL" }, { "climate:LIGHT", "BACK" },
        { "waterworks:PLAN", "FLUE" }, { "lanterns:LIGHT THE LANTERNS", "LIGHT THE CANDLES" },
        { "watering:HOLD ON EACH ONE", "WATER EACH PLANT" }, { "watering:DONE", "ALL WATERED" },
        { "roast:HOLD ON EACH ONE", "TOAST EACH ONE" }, { "roast:DONE", "PERFECTLY GOLDEN" },
        { "lunch:PAPER", "FOOD" }, { "lunch:GLASS", "DRINKS" }, { "lunch:OTHER", "TRASH" },
        { "feed:HOLD ON EACH ONE", "FEED EVERY MOUTH" }, { "feed:DONE", "FED AND HAPPY" },
    };

    // winterliche Namen; die Kaelte-Sabotage ist die O2-Sabotage der Skeld (zwei Kamine wieder anheizen)
    private static Dictionary<TaskTypes, string> TaskNames() => new()
    {
        { TaskTypes.FixWiring, "Hang the Fairy Lights" },
        { TaskTypes.SwipeCard, "Sign the Guest Book" },
        { TaskTypes.CalibrateDistributor, "Balance the Dimmer Board" },
        { TaskTypes.ChartCourse, "Chart the Winter Stars" },
        { TaskTypes.CleanO2Filter, "Sweep the Chimney" },
        { TaskTypes.DivertPower, "Route Generator Power" },
        { TaskTypes.PrimeShields, "Light the Advent Candles" },
        { TaskTypes.StabilizeSteering, "Focus the Telescope" },
        { TaskTypes.UnlockManifolds, "Open the Puzzle Box" },
        { TaskTypes.UploadData, "Record the Carols" },
        { TaskTypes.AlignEngineOutput, "Tune the Generator" },
        { TaskTypes.ClearAsteroids, "Shoo the Crows" },
        { TaskTypes.EmptyGarbage, "Take Out the Wrapping Paper" },
        { TaskTypes.FuelEngines, "Refuel the Generators" },
        { TaskTypes.InspectSample, "Mix the Mulled Wine" },
        { TaskTypes.StartReactor, "Set the Seance Table" },
        { TaskTypes.SubmitScan, "Warm-Up Check" },
        { TaskTypes.ResetReactor, "The Ritual Freezes Over" },
        { TaskTypes.RestoreOxy, "Cold Snap" },
        { TaskTypes.FixLights, "Lights Out" },
        { TaskTypes.FixComms, "Snowed-In Radio" },
        { TaskTypes.MakeBurger, "Bake Cookies" },
        { TaskTypes.UnlockSafe, "Unlock the Safe" },
        { TaskTypes.ResetBreakers, "Release the Boiler Pressure" },
        { TaskTypes.FixShower, "Water the Winter Plants" },
        { TaskTypes.CleanToilet, "Roast Chestnuts" },
        { TaskTypes.PutAwayPistols, "Tune the Generator" },
        { TaskTypes.PolishRuby, "Grab Hot Cocoa" },
        { TaskTypes.PickUpTowels, "Feed the Plant" },
    };
}
