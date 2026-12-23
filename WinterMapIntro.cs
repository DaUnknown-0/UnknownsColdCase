// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterMapIntro - Vorspanne der Winterkarten aus map.json (zuerst "Krampus Market", Assets/Cinematics/krampusmarket:
// Kranfahrt ueber den Markt, Gluehweinstand, die Lichter erloeschen mit den Glockenschlaegen, Hoerner vor dem Mond, Titel).
//
// Wie WinterManorIntro: abgespielt wird von Unknown's Atlas (AtlasCinematic, Host-Option 1728), Cold Case meldet nur die Karte
// an und liefert die Eintraege des Pakets (Format HWP1: meta.json, f0000.jpg ..., audio_de.pcm, audio_en.pcm). Seit 23.12.2026
// kommt es wie Karten und Kostueme aus dem Asset-Repo (Paket intro_<key>.hwp, ColdCaseAssets). Solange es noch laedt, gilt eine
// von Hand abgelegte Datei BepInEx/coldcase-assets/intro/<key>_intro.cine (Unterordner, den ColdCaseAssets nicht aufraeumt).
// Fehlt es beim Host, gibt es keinen Vorspann; fehlt es bei einem Gast, sieht der fuer dieselbe Dauer eine schwarze Flaeche.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace UnknownsColdCase;

internal static class WinterMapIntro
{
    private const string LogPrefix = "[ColdCase/Intro]";

    /// <summary>Karten mit gerendertem Vorspann (Schluessel wie in WinterMaps).</summary>
    private static readonly HashSet<string> Keys = new(StringComparer.Ordinal) { "krampusmarket" };

    private sealed class Pack
    {
        public string File, Key;
        public string IndexOf;
        public Dictionary<string, (long Off, int Len)> Index;
    }

    internal static void Register(string mapKey)
    {
        if (!Keys.Contains(mapKey)) return;
        try { RegisterWithAtlas(mapKey); }
        catch (Exception e) { ColdCasePlugin.Logger.LogWarning($"{LogPrefix} needs Unknown's Atlas with map intros ({e.GetType().Name})"); }
    }

    // Eigene Methode: fehlt AtlasCinematic (altes Atlas), scheitert erst ihr JIT.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterWithAtlas(string mapKey)
    {
        var pack = new Pack { File = mapKey + "_intro.cine", Key = mapKey };
        UnknownsAtlas.AtlasCinematic.RegisterIntro(mapKey, name => Read(pack, name));
        string p = PackPath(pack);
        ColdCasePlugin.Logger.LogInfo($"{LogPrefix} intro registered for '{mapKey}', pack {(ColdCaseAssets.PackageReady(PackageOf(mapKey)) ? PackageOf(mapKey) : p != null ? Path.GetFileName(p) : "not loaded yet")}");
    }

    private static string PackageOf(string mapKey) => "intro_" + mapKey + ".hwp";

    /// <summary>Ein Eintrag aus dem Paket des Asset-Repos (tools/build_assets_repo.py, CINE_PACKS) oder null.</summary>
    internal static byte[] FromCatalog(string mapKey, string name) =>
        ColdCaseAssets.PackageReady(PackageOf(mapKey)) ? ColdCaseAssets.Read(ColdCaseAssets.ResRoot + "intro." + mapKey + "." + name) : null;

    private static string PackPath(Pack pack)
    {
        try
        {
            string a = Path.Combine(ColdCaseAssets.Folder, "intro", pack.File);
            if (File.Exists(a)) return a;
        }
        catch { }
        return null;
    }

    /// <summary>Ein Eintrag des Pakets oder null, solange es fehlt. Jeder Aufruf liest nur seinen Ausschnitt.</summary>
    private static byte[] Read(Pack pack, string name)
    {
        try
        {
            var packed = FromCatalog(pack.Key, name);
            if (packed != null) return packed;
            string path = PackPath(pack);
            if (path == null) return null;
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (pack.Index == null || pack.IndexOf != path) { pack.Index = ReadIndex(s); pack.IndexOf = path; }
            if (pack.Index == null || !pack.Index.TryGetValue(name, out var at)) return null;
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
