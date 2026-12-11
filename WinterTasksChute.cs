// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigenes Minispiel fuer "Empty Chute" auf Hollowmere Winter und Glacier Lodge (Auftrag EC, 11.12.): Baustein "chute" aus
// Unknown's Atlas (AtlasWinterChute*.cs). Schritt 0 oben: verkeilte Stuecke in der richtigen Reihenfolge aus der Klappe ziehen;
// Schritt 1 unten: die Weichenklappe so stellen, dass jedes Stueck in seinen Behaelter faellt.
//   Hollowmere: "Clear the Coal Chute", Scheite im Kohleschacht (Fireplace Room), unten Kohle in den Eimer, Scheite in den Korb
//   (Greenhouse).
//   Glacier: "Clear the Ski Chute", Ski und Stoecke im Rueckgabeschacht (Avalanche Pad), unten Ski in die Kiste, Stoecke in den
//   Eimer (Ski Rental).
// Bilder: Resources/wmanor/task_wm_chute_*.png und Resources/maps/glacier/task_glacier_chute_*.png (tools/winter_chute/make_images.py);
// die Hintergruende sind vorhandene Szenen der Karte (Kaminzimmer-Wand, Gewaechshausfenster, Huette im Schnee, Skiverleih).
// Ein aelteres Atlas kennt "chute" nicht: dann bleibt das Minispiel des Spiels.

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterTasksChute
{
    private static readonly string[] Parts = { "piece0", "piece1", "piece2", "hatch", "item0", "item1", "bin0", "bin1" };

    internal static void Apply(AtlasMapDef d)
    {
        bool glacier = d.Key == "glacier";
        if (!WinterTaskKit.Use(d, TaskTypes.EmptyChute, "chute", glacier ? "Clear the Ski Chute" : "Clear the Coal Chute")) return;
        string pre = glacier ? "task_glacier_chute_" : "task_wm_chute_";
        foreach (var p in Parts) WinterTaskKit.Art(d, "chute", ($"task_chute_{p}.png", $"{pre}{p}.png"));
        if (glacier)
        {
            WinterTaskKit.Art(d, "chute", ("task_chute_scene0.png", "task_glacier_siren_scene.png"),
                ("task_chute_scene1.png", "task_glacier_skiwax_scene.png"));
            WinterTaskKit.Text(d, "chute", ("THE CHUTE IS CLEAR", "THE SKI CHUTE IS CLEAR"), ("ALL SORTED", "SKIS AND POLES PUT AWAY"));
        }
        else
        {
            WinterTaskKit.Art(d, "chute", ("task_chute_scene0.png", "task_wm_matchlight_scene.png"),
                ("task_chute_scene1.png", "task_wm_measure_scene.png"));
            WinterTaskKit.Text(d, "chute", ("PULL OUT THE TOP ONE FIRST", "PULL OUT THE TOP LOG FIRST"),
                ("THE CHUTE IS CLEAR", "THE COAL CAN RUN AGAIN"), ("ALL SORTED", "COAL AND LOGS SORTED"));
        }
    }
}
