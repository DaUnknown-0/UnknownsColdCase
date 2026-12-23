// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterManorIntro - Vorspann "Hollowmere Manor: A Winter Night" vor dem Rollen-Intro der Winterkarte (User 06.11.: Schneekugel,
// in 3D; Ablauf: Kugel wird geschuettelt, Fahrt durch den Kamin in die Weihnachtsfeier, Licht aus, rote Augen, Bit zeigt das
// Haus, Titel). Gerendert in Blender (Assets/Cinematics/wintermanor, build_winter.py + sfx_winter.py + make_pack_winter.py).
//
// Abgespielt wird er von Unknown's Atlas (AtlasCinematic): Host-Entscheidung (Option 1728 "Atlas: Map Intro", einmal pro Abend /
// jede Runde / aus), Ueberspringen durch den Host fuer alle und die Darstellung liegen dort. Cold Case meldet nur die Karte an
// und liefert die Eintraege des Pakets (Format HWP1: meta.json, f0000.jpg ..., audio_de.pcm, audio_en.pcm).
//
// Das Paket ist zu gross fuer die DLL (~34 MB). Seit 23.12.2026 kommt es aus dem Asset-Repo (intro_wintermanor.hwp,
// WinterMapIntro.FromCatalog). Solange es noch laedt, gilt eine von Hand abgelegte Datei: zuerst
// BepInEx/coldcase-assets/intro/wintermanor_intro.cine (Unterordner: ColdCaseAssets raeumt im Hauptordner alles weg, was nicht in
// seinem Katalog steht), sonst UnknownsColdCase_intro.cine neben der DLL. Fehlt es beim Host, gibt es
// keinen Vorspann; fehlt es bei einem Gast, sieht der fuer dieselbe Dauer eine schwarze Flaeche (Atlas).

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace UnknownsColdCase;

internal static class WinterManorIntro
{
    private const string LogPrefix = "[ColdCase/Intro]";
    internal const string FileName = "wintermanor_intro.cine";
    private const string NextToDll = "UnknownsColdCase_intro.cine";

    internal static void Register()
    {
        try { RegisterWithAtlas(); }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} needs Unknown's Atlas with map intros ({e.GetType().Name})"); }
    }

    // Eigene Methode: fehlt AtlasCinematic (altes Atlas), scheitert erst ihr JIT.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterWithAtlas()
    {
        UnknownsAtlas.AtlasCinematic.RegisterIntro(WinterManor.Key, Read);
        string p = PackPath();
        ColdCasePlugin.Logger.LogInfo($"{LogPrefix} intro registered for '{WinterManor.Key}', pack {(ColdCaseAssets.PackageReady("intro_" + WinterManor.Key + ".hwp") ? "intro_" + WinterManor.Key + ".hwp" : p != null ? Path.GetFileName(p) : "not loaded yet")}");
    }

    private static string PackPath()
    {
        try
        {
            string a = Path.Combine(ColdCaseAssets.Folder, "intro", FileName);
            if (File.Exists(a)) return a;
            string dir = Path.GetDirectoryName(typeof(WinterManorIntro).Assembly.Location);
            if (!string.IsNullOrEmpty(dir))
            {
                string b = Path.Combine(dir, NextToDll);
                if (File.Exists(b)) return b;
            }
        }
        catch { }
        return null;
    }

    private static string _indexOf;
    private static Dictionary<string, (long Off, int Len)> _index;

    /// <summary>Ein Eintrag des Pakets oder null, solange es fehlt. Jeder Aufruf liest nur seinen Ausschnitt.</summary>
    private static byte[] Read(string name)
    {
        try
        {
            var packed = WinterMapIntro.FromCatalog(WinterManor.Key, name);
            if (packed != null) return packed;
            string path = PackPath();
            if (path == null) return null;
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (_index == null || _indexOf != path) { _index = ReadIndex(s); _indexOf = path; }
            if (_index == null || !_index.TryGetValue(name, out var at)) return null;
            s.Seek(at.Off, SeekOrigin.Begin);
            var data = new byte[at.Len];
            int read = 0;
            while (read < data.Length) { int n = s.Read(data, read, data.Length - read); if (n <= 0) break; read += n; }
            return read == data.Length ? data : null;
        }
        catch { return null; }
    }

    /// <summary>HWP1: 'HWP1', uint32 Anzahl, je Eintrag uint16 Namenslaenge, Name, uint64 Offset, uint32 Laenge.</summary>
    private static Dictionary<string, (long, int)> ReadIndex(Stream s)
    {
        s.Seek(0, SeekOrigin.Begin);
        var br = new BinaryReader(s, Encoding.UTF8, true);
        if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "HWP1") return null;
        int count = br.ReadInt32();
        if (count <= 0 || count > 100000) return null;
        var map = new Dictionary<string, (long, int)>(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            int nl = br.ReadUInt16();
            string n = Encoding.UTF8.GetString(br.ReadBytes(nl));
            long off = br.ReadInt64();
            int len = br.ReadInt32();
            map[n] = (off, len);
        }
        return map;
    }
}
