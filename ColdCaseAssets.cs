// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// ColdCaseAssets - die grossen Bilder kommen aus dem Asset-Repo statt aus der DLL (Muster: Atlas' AtlasAssetStore).
//
// Seit 12.12.2026 stecken die Bilder nicht mehr in der DLL (Vorgabe: die DLL so klein wie moeglich, ein Mod-Update soll nicht
// alle Bilder neu laden): Kostueme, Karten, Minispielbilder, Beschwoerungskreis, Haustiere und Plaetzchen liegen in Paketen
// (.hwp, Liste in ColdCaseAssetCatalog.g.cs, erzeugt von tools/build_assets_repo.py) im Ordner BepInEx/coldcase-assets.
// In der DLL bleiben map.json, Kartenknopf und -symbol je Karte und das Menuesymbol der Plaetzchen. Ablauf:
//   - Start (aus Load, vor PatchAll): Pakete, deren Groesse und Zeitstempel zum zuletzt bestaetigten Stand passen
//     (verified.txt), gelten sofort als da; damit stehen Kostueme und Karten beim normalen Start ohne Warten bereit.
//     Danach prueft ein Hintergrund-Task alles Uebrige voll (SHA-256); was fehlt oder abweicht, wird geladen. Auch die
//     bestaetigten Pakete werden voll geprueft, wenn das zuletzt vor mehr als sieben Tagen geschah (Zeile "#full" in
//     verified.txt); vorher las jeder Start rund 110 MB von der Platte, waehrend das Spiel selbst laedt.
//   - Download: raw.githubusercontent.com am Katalog-Tag, anonym (klappt, sobald das Repo oeffentlich ist), im
//     Hintergrund, vier gleichzeitig, Wiederholung mit Pause. Antwortet das Repo mit 401/403/404 (privat oder noch
//     nicht angelegt), schreibt der Store EINE Zeile ins Log und versucht es erst beim naechsten Start wieder; die
//     Mod laeuft dann ohne Kostueme, Winterkarten und Haustiere.
//   - Reihenfolge: Kostueme, Karten und Bilder zuerst, die Vorspanne zuletzt. Waehlt der Host eine Winterkarte, deren Pakete
//     hier noch in der Schlange stehen, kommen sie nach ganz vorn (D14). Den Ladestand zeigt Forgotten Fixes (DownloadBoard).
//   - Wer etwas braucht, fragt Ready("hats_") usw. oder meldet sich mit WhenReady an (Kostueme, Karten melden sich
//     dann nachtraeglich an, sobald ihre Pakete da sind).
//   - Aufraeumen: sind alle Pakete bestaetigt, loescht der Store im eigenen Ordner alles, was nicht zum Katalog
//     gehoert (alte Pakete, Fremddateien); halbe Downloads (.part) beim Start. Nie ausserhalb des Ordners.
// Lesen: Open/Read/Exists nehmen den Ressourcennamen ("UnknownsColdCase.Resources.hats.hw_santa_1.png"); zuerst
// die DLL, dann die bestaetigten Pakete. ResourceAssembly verpackt das fuer Atlas (AtlasMapDef.ResourceAssembly).
//
// Paketformat HWP1: "HWP1", uint32 Anzahl, je Eintrag uint16 Namenslaenge, Name (UTF-8, ohne
// "UnknownsColdCase.Resources."), uint64 Offset, uint32 Laenge; danach die Dateien hintereinander.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnknownsColdCase;

internal static class ColdCaseAssets
{
    private const string LogPrefix = "[ColdCase/Assets]";
    internal const string ResRoot = "UnknownsColdCase.Resources.";
    internal const string DefaultSourceBase = "https://raw.githubusercontent.com/DaUnknown-0/UnknownsColdCase-Assets/";
    private const string StampFile = "verified.txt";
    private const int Parallel = 4;
    private const int MaxTries = 3;
    private static readonly float[] Backoff = { 0f, 15f, 60f };

    internal static string Folder => Path.Combine(BepInEx.Paths.BepInExRootPath, "coldcase-assets");
    internal static string Source { get; private set; } = DefaultSourceBase + ColdCaseAssetCatalog.Tag + "/files/";

    /// <summary>DLL plus Pakete als "Assembly" fuer Atlas (Kartenpaket, Knoepfe, Minispielbilder).</summary>
    internal static readonly Assembly ResourceAssembly = new ColdCaseResourceAssembly();
    private static readonly Assembly Own = typeof(ColdCaseAssets).Assembly;

    private sealed class Entry
    {
        public string Name, Sha256;
        public string File, Url;                         // Ablage und Quelle; Url null = Katalog-Tag (Source)
        public long Size;
        public long OkLength, OkTicks;                   // bestaetigter Stand; 0 = nicht bestaetigt
        public long StatAt;                              // Environment.TickCount64 der letzten Pruefung am Ort
        public Dictionary<string, (long Off, int Len)> Index;
        public int Tries;
        public float RetryAt;
        public long Got;                                 // Bytes des laufenden Downloads
        public bool Loading;
    }

    // Katalog der DLL; dazu kommen zur Laufzeit die Pakete der Online-Kostueme (AddExtra, ColdCaseExtraCostumes).
    // Liste und Woerterbuch nur unter Gate aendern; wer sie durchlaeuft, nimmt Snapshot().
    private static readonly List<Entry> Entries = ColdCaseAssetCatalog.Files
        .Select(f => new Entry { Name = f.Name, Size = f.Size, Sha256 = f.Sha256, File = PathOf(f.Name) }).ToList();
    private static readonly Dictionary<string, Entry> ByName = Entries.ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);

    private static Entry[] Snapshot() { lock (Gate) return Entries.ToArray(); }
    private static string UrlOf(Entry e) => e.Url ?? Source + Uri.EscapeDataString(e.Name);
    private static readonly object Gate = new();
    private static readonly List<string> Queue = new();
    private static readonly List<(string Prefix, Action Run)> Waiting = new();
    private static MonoBehaviour _host;
    private static volatile bool _saving;
    private static bool _verifying, _verified, _unavailable, _stampsDirty, _cleaned, _gaveUpLogged;
    private static int _active, _loaded;
    private const string FullMark = "#full";
    private static readonly TimeSpan FullEvery = TimeSpan.FromDays(7);
    private static long _fullTicks;                                     // letzte vollstaendige Pruefung (UTC)
    private static long _nextTick;                                      // Environment.TickCount64

    private static void Log(string s) => ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {s}");
    private static void Warn(string s) => ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} {s}");

    internal static int Total { get { lock (Gate) return Entries.Count; } }
    internal static int ReadyCount { get { lock (Gate) return Entries.Count(e => e.OkLength > 0); } }

    /// <summary>Ein Paket ausserhalb des DLL-Katalogs (Online-Kostuem): wird geprueft und bei Bedarf von url geladen,
    /// liegt in file. Ein bekannter Name mit derselben Pruefsumme bleibt, wie er ist.</summary>
    internal static void AddExtra(string name, long size, string sha256, string url, string file)
    {
        Entry e;
        lock (Gate)
        {
            if (ByName.TryGetValue(name, out var old))
            {
                if (old.Sha256 == sha256) return;
                Warn($"{name} is listed twice with different checksums, keeping the first");
                return;
            }
            e = new Entry { Name = name, Size = size, Sha256 = sha256, Url = url, File = file };
            Entries.Add(e);
            ByName[name] = e;
        }
        Task.Run(() => Check(e)).ContinueWith(t =>
        {
            if (t.IsFaulted || !t.Result)
            {
                lock (Queue) if (!Queue.Contains(name)) Queue.Add(name);
            }
            else _stampsDirty = true;
        });
    }

    // Ein Update-Paket darf auch Dateien ersetzen, die in der DLL eingebettet sind (Symbole usw.).
    private static bool OverridesEmbedded(string res)
    {
        var e = Locate(res, out _, out _);
        return e != null && e.Url != null && Confirmed(e);
    }

    /// <summary>Die Dateinamen eines bestaetigten Pakets ("hats.hw_santa_1.png" ...), sonst leer.</summary>
    internal static List<string> PackageFiles(string name)
    {
        lock (Gate)
            return ByName.TryGetValue(name, out var e) && e.Index != null ? e.Index.Keys.ToList() : new List<string>();
    }

    /// <summary>Ein ersetztes Online-Paket aus dem Store nehmen (die Datei raeumt ColdCaseExtraCostumes beim naechsten Start weg).</summary>
    internal static void RemoveExtra(string name)
    {
        lock (Gate)
        {
            if (name == null || !ByName.TryGetValue(name, out var e) || e.Url == null) return;
            Entries.Remove(e);
            ByName.Remove(name);
        }
        lock (Queue) Queue.Remove(name);
    }

    /// <summary>Alle Pakete, deren Name mit prefix beginnt ("hats_", "glacier_", "wmanor_", "pets_"), bestaetigt?</summary>
    internal static bool Ready(string prefix)
    {
        lock (Gate)
            return Entries.Where(e => e.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).All(e => e.OkLength > 0);
    }

    /// <summary>Ein einzelnes Paket (exakter Name) bestaetigt?</summary>
    internal static bool PackageReady(string name)
    {
        lock (Gate) return ByName.TryGetValue(name, out var e) && e.OkLength > 0;
    }

    /// <summary>action sofort ausfuehren, wenn die Pakete da sind, sonst (im Hauptthread) sobald sie da sind.</summary>
    internal static void WhenReady(string prefix, Action action)
    {
        if (Ready(prefix)) { Run(prefix, action); return; }
        lock (Waiting) Waiting.Add((prefix, action));
    }

    private static void Run(string prefix, Action a)
    {
        try { a(); } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} start of {prefix}* content failed: {e}"); }
    }

    // ------------------------------------------------------------------ Lesen

    /// <summary>Stream einer Ressource: eingebettet, sonst aus einem bestaetigten Paket, sonst null.</summary>
    internal static Stream Open(string res)
    {
        if (OverridesEmbedded(res)) return new MemoryStream(ReadPacked(res), false);
        var s = Own.GetManifestResourceStream(res);
        if (s != null) return s;
        var data = ReadPacked(res);
        return data == null ? null : new MemoryStream(data, false);
    }

    /// <summary>Bytes einer Ressource (eingebettet oder aus einem Paket), sonst null.</summary>
    internal static byte[] Read(string res)
    {
        if (OverridesEmbedded(res)) return ReadPacked(res);
        using (var s = Own.GetManifestResourceStream(res))
            if (s != null)
            {
                var data = new byte[s.Length];
                int read = 0;
                while (read < data.Length) { int n = s.Read(data, read, data.Length - read); if (n <= 0) break; read += n; }
                return read == data.Length ? data : null;
            }
        return ReadPacked(res);
    }

    internal static bool Exists(string res)
    {
        try { if (Own.GetManifestResourceInfo(res) != null) return true; } catch { }
        return Locate(res, out _, out _) != null;
    }

    internal static IEnumerable<string> PackedNames()
    {
        lock (Gate)
            return Entries.Where(e => e.OkLength > 0 && e.Index != null).SelectMany(e => e.Index.Keys).Select(k => ResRoot + k).ToList();
    }

    private static Entry Locate(string res, out long off, out int len)
    {
        off = 0; len = 0;
        if (res == null || !res.StartsWith(ResRoot, StringComparison.Ordinal)) return null;
        string key = res.Substring(ResRoot.Length);
        // von hinten: zur Laufzeit angehaengte Update-Pakete (AddExtra) gewinnen gegen den Katalog der DLL
        lock (Gate)
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                var e = Entries[i];
                if (e.OkLength > 0 && e.Index != null && e.Index.TryGetValue(key, out var at)) { off = at.Off; len = at.Len; return e; }
            }
        return null;
    }

    private static byte[] ReadPacked(string res)
    {
        var e = Locate(res, out long off, out int len);
        if (e == null || !Confirmed(e)) return null;
        try
        {
            using var fs = new FileStream(e.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            fs.Seek(off, SeekOrigin.Begin);
            var data = new byte[len];
            int read = 0;
            while (read < len) { int n = fs.Read(data, read, len - read); if (n <= 0) break; read += n; }
            return read == len ? data : null;
        }
        catch { return null; }
    }

    private static string PathOf(string file) => Path.Combine(Folder, file);

    /// <summary>Bestaetigt und seitdem am Ort unveraendert (Groesse + Zeitstempel, hoechstens einmal pro Sekunde gestat).</summary>
    private static bool Confirmed(Entry e)
    {
        long now = Environment.TickCount64;
        lock (Gate)
        {
            if (e.OkLength == 0) return false;
            if (now - e.StatAt < 1000) return true;
        }
        try
        {
            var fi = new FileInfo(e.File);
            if (fi.Exists && fi.Length == e.OkLength && fi.LastWriteTimeUtc.Ticks == e.OkTicks) { lock (Gate) e.StatAt = now; return true; }
        }
        catch { }
        lock (Gate) { e.OkLength = 0; e.Index = null; }
        lock (Queue) if (!_unavailable && !Queue.Contains(e.Name)) Queue.Add(e.Name);
        Warn($"{e.Name} changed on disk, loading it again");
        return false;
    }

    /// <summary>Inhaltsverzeichnis eines Pakets lesen (ohne Unity-Aufrufe). null bei kaputtem Paket.</summary>
    private static Dictionary<string, (long, int)> ReadIndex(string path, long size)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var br = new BinaryReader(fs, Encoding.UTF8);
            if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "HWP1") return null;
            int count = br.ReadInt32();
            var map = new Dictionary<string, (long, int)>(count, StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                int n = br.ReadUInt16();
                string name = Encoding.UTF8.GetString(br.ReadBytes(n));
                long off = (long)br.ReadUInt64();
                int len = (int)br.ReadUInt32();
                if (off < 0 || off + len > size) return null;
                map[name] = (off, len);
            }
            return map;
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------ Start und Pruefen

    /// <summary>Aus ColdCasePlugin.Load (vor PatchAll): Quelle, Altlasten, schnelle Bestaetigung, Hintergrundpruefung.</summary>
    internal static void Start(MonoBehaviour host, string sourceOverride)
    {
        _host = host;
        string s = sourceOverride?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            if (!s.EndsWith("/")) s += "/";
            if (s.StartsWith(DefaultSourceBase, StringComparison.Ordinal) || s.StartsWith("http://127.0.0.1:", StringComparison.Ordinal))
                Source = s;
            else Warn($"download source '{s}' ignored (only the asset repository or a local test server)");
        }
        try
        {
            Directory.CreateDirectory(Folder);
            foreach (var part in Directory.GetFiles(Folder, "*.part"))
                try { File.Delete(part); } catch { }
        }
        catch (Exception e) { Warn($"folder: {e.Message}"); }
        int quick = TrustStamps();
        Log($"{quick}/{Total} packages ready from the last check ({Folder})");
        VerifyAll();
    }

    /// <summary>Pakete, deren Datei genau dem zuletzt bestaetigten Stand entspricht, sofort freigeben.</summary>
    private static int TrustStamps()
    {
        int n = 0;
        try
        {
            string path = PathOf(StampFile);
            if (!File.Exists(path)) return 0;
            foreach (var line in File.ReadAllLines(path))
            {
                var p = line.Split('\t');
                if (p.Length == 2 && p[0] == FullMark) { long.TryParse(p[1], out _fullTicks); continue; }
                if (p.Length != 4 || !ByName.TryGetValue(p[0], out var e) || p[3] != e.Sha256) continue;
                if (!long.TryParse(p[1], out long len) || !long.TryParse(p[2], out long ticks) || len != e.Size) continue;
                var fi = new FileInfo(e.File);
                if (!fi.Exists || fi.Length != len || fi.LastWriteTimeUtc.Ticks != ticks) continue;
                var idx = ReadIndex(fi.FullName, len);
                if (idx == null) continue;
                lock (Gate) { e.OkLength = len; e.OkTicks = ticks; e.Index = idx; e.StatAt = Environment.TickCount64; }
                n++;
            }
        }
        catch (Exception ex) { Warn($"{StampFile} unreadable ({ex.Message}), checking everything"); }
        return n;
    }

    private static void SaveStamps()
    {
        try
        {
            List<string> lines;
            lock (Gate) lines = Entries.Where(e => e.OkLength > 0).Select(e => $"{e.Name}\t{e.OkLength}\t{e.OkTicks}\t{e.Sha256}").ToList();
            lines.Add($"{FullMark}\t{_fullTicks}");
            string path = PathOf(StampFile), tmp = path + ".part";
            File.WriteAllLines(tmp, lines);
            File.Move(tmp, path, true);
        }
        catch { }
    }

    private static void VerifyAll()
    {
        if (_verifying) return;
        _verifying = true;
        Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long age = DateTime.UtcNow.Ticks - _fullTicks;
            bool full = age < 0 || age > FullEvery.Ticks;
            var bad = new List<string>();
            int hashed = 0;
            foreach (var e in Snapshot())
            {
                bool known;
                lock (Gate) known = e.OkLength > 0;
                if (known && !full) continue;
                hashed++;
                if (!Check(e)) bad.Add(e.Name);
            }
            if (full && bad.Count == 0) _fullTicks = DateTime.UtcNow.Ticks;
            if (hashed > 0) _stampsDirty = true;
            return (bad, hashed, sw.ElapsedMilliseconds);
        }).ContinueWith(t =>
        {
            _verifying = false;
            _verified = true;
            if (t.IsFaulted) { Warn($"check failed: {t.Exception?.GetBaseException().Message}"); return; }
            var (bad, hashed, ms) = t.Result;
            if (bad.Count == 0) Log($"all {Total} packages present, {hashed} of them checked in full ({ms} ms)");
            else
            {
                Log($"{Total - bad.Count}/{Total} packages verified, {bad.Count} missing or changed ({ms} ms), loading from {Source}");
                bad = bad.OrderBy(n => Awaited(n) ? 0 : 1).ToList();
                BoardStart(bad);
                lock (Queue) foreach (var n in bad) if (!Queue.Contains(n)) Queue.Add(n);
            }
        });
    }

    /// <summary>Darauf wartet jemand. Die Vorspanne kommen leise nach, ohne sie beginnt die Runde mit dem normalen Vorspann.</summary>
    private static bool Awaited(string name) => !name.StartsWith("intro_", StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ Ladestand fuer alle Mods (C20, DownloadBoard)

    private static volatile List<string> _board;             // erwartete Pakete, die beim Start fehlten; null = nichts anzuzeigen
    private static long _boardAt;

    private static void BoardStart(List<string> missing)
    {
        var mine = missing.Where(n => { lock (Gate) return ByName.TryGetValue(n, out var e) && e.Url == null && Awaited(n); }).ToList();
        _board = mine.Count > 0 ? mine : null;
    }

    /// <summary>Zweimal je Sekunde die Summe eintragen; fertig, aufgegeben oder nicht erreichbar nimmt den Eintrag weg.</summary>
    private static void BoardTick(long now)
    {
        var names = _board;
        if (names == null || now < _boardAt) return;
        _boardAt = now + 500;
        long done = 0, total = 0;
        bool open = false;
        lock (Gate)
            foreach (var n in names)
            {
                if (!ByName.TryGetValue(n, out var e)) continue;
                total += e.Size;
                if (e.OkLength > 0) { done += e.Size; continue; }
                done += Math.Min(Interlocked.Read(ref e.Got), e.Size);
                if (e.Loading || e.Tries < MaxTries) open = true;
            }
        if (open && !_unavailable) { DownloadBoard.Report(ColdCasePlugin.PluginName, done, total); return; }
        _board = null;
        DownloadBoard.Done(ColdCasePlugin.PluginName);
    }

    // ------------------------------------------------------------------ gewaehlte Karte zuerst (D14)

    // Kartenschluessel bei Atlas und Namensanfang der Pakete ("glacier_map.hwp", "glacier_tasks.hwp", ...)
    private static readonly (string Key, string Prefix)[] MapPackages =
    {
        ("glacier", "glacier_"), ("krampusmarket", "krampusmarket_"), ("polarwinter", "polarwinter_"), ("wintermanor", "wmanor_"),
    };
    private static long _preferAt;
    private static string _preferred;
    private static bool _noRequestedKey;                     // Atlas fehlt oder ist zu alt: nicht jede Sekunde neu scheitern

    private static void PreferRequestedMap()
    {
        if (_noRequestedKey || !ColdCasePlugin.HasAtlas) return;
        lock (Queue) if (Queue.Count == 0) return;
        string key;
        try { key = RequestedMapKey(); }
        catch (Exception e)
        {
            _noRequestedKey = true;
            Log($"map preference off ({e.GetType().Name})");
            return;
        }
        if (string.IsNullOrEmpty(key)) return;
        string prefix = MapPackages.FirstOrDefault(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Prefix;
        if (prefix == null) return;                          // keine Karte von Cold Case
        int moved;
        lock (Queue)
        {
            var mine = Queue.Where(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
            if (mine.Count == 0 || Queue.Take(mine.Count).SequenceEqual(mine)) return;
            foreach (var n in mine) Queue.Remove(n);
            Queue.InsertRange(0, mine);
            moved = mine.Count;
        }
        if (_preferred != key) { _preferred = key; Log($"host chose '{key}': {moved} package(s) moved to the front of the download queue"); }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static string RequestedMapKey() => UnknownsAtlas.AtlasMaps.RequestedKey;

    /// <summary>Ein Paket voll pruefen (Groesse, SHA-256, Inhaltsverzeichnis). Hintergrund.</summary>
    private static bool Check(Entry e)
    {
        try
        {
            var fi = new FileInfo(e.File);
            if (!fi.Exists || fi.Length != e.Size) { Unconfirm(e); return false; }
            string hash;
            using (var fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sha = SHA256.Create())
                hash = Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
            if (hash != e.Sha256) { Unconfirm(e); return false; }
            var idx = ReadIndex(fi.FullName, fi.Length);
            if (idx == null) { Unconfirm(e); return false; }
            fi.Refresh();
            lock (Gate) { e.OkLength = fi.Length; e.OkTicks = fi.LastWriteTimeUtc.Ticks; e.Index = idx; e.StatAt = Environment.TickCount64; }
            return true;
        }
        catch { Unconfirm(e); return false; }
    }

    private static void Unconfirm(Entry e) { lock (Gate) { e.OkLength = 0; e.Index = null; } }

    // ------------------------------------------------------------------ Takt (Hauptthread)

    internal static void Tick()
    {
        // zehnmal je Sekunde: hier werden nur Hintergrundarbeiten angestossen
        long tick = Environment.TickCount64;
        if (tick < _nextTick) return;
        _nextTick = tick + 100;
        if (!Fast.Alive(_host)) return;
        BoardTick(tick);
        if (_stampsDirty && _active == 0 && !_saving)
        {
            _stampsDirty = false;
            _saving = true;
            Task.Run(() => { SaveStamps(); _saving = false; });
        }
        if (Waiting.Count > 0)
        {
            List<(string, Action)> due;
            lock (Waiting) { due = Waiting.Where(w => Ready(w.Prefix)).ToList(); foreach (var d in due) Waiting.Remove(d); }
            foreach (var (prefix, a) in due) { Log($"{prefix}* packages ready, starting that content"); Run(prefix, a); }
        }
        if (_verified && !_cleaned && !_verifying && !_saving && !_stampsDirty && _active == 0 && ReadyCount == Total)
        {
            _cleaned = true;
            _saving = true;                                   // no stamp write while the folder is cleaned
            Task.Run(() => { Cleanup(); _saving = false; });
        }
        if (_unavailable) return;
        if (tick >= _preferAt) { _preferAt = tick + 1000; PreferRequestedMap(); }
        lock (Queue)
        {
            int scanned = 0;
            while (_active < Parallel && Queue.Count > 0 && scanned < Queue.Count)
            {
                string n = Queue[0];
                Entry e;
                lock (Gate) ByName.TryGetValue(n, out e);
                if (e == null) { Queue.RemoveAt(0); continue; }
                if (Time.realtimeSinceStartup < e.RetryAt) { Queue.RemoveAt(0); Queue.Add(n); scanned++; continue; }
                Queue.RemoveAt(0);
                if (e.Tries >= MaxTries) continue;
                e.Tries++;
                e.Loading = true;
                _active++;
                BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(_host, Fetch(e));
            }
        }
    }

    private static IEnumerator Fetch(Entry e)
    {
        // Direkt auf die Platte und dabei geprueft (FileDownload): kein Paket liegt mehr ganz im Speicher oder wird im
        // Hauptthread umkopiert (40 MB standen dort fast eine halbe Sekunde). Nur Stillstand bricht ab, keine langsame Leitung.
        string url = UrlOf(e), agent = $"UnknownsColdCase/{ColdCasePlugin.PluginVersion}";
        var load = Task.Run(() => Load(e, url, agent));
        while (!load.IsCompleted) yield return null;
        string error = load.IsFaulted ? load.Exception?.GetBaseException().Message ?? "download failed" : load.Result;
        bool pointless = error != null && FileDownload.Pointless(error);
        _active--;
        e.Loading = false;
        Interlocked.Exchange(ref e.Got, 0);
        if (error == null)
        {
            _loaded++;
            _stampsDirty = true;
            if (_active == 0 && ReadyCount == Total) Log($"all {Total} packages ready ({_loaded} downloaded since start)");
            yield break;
        }
        if (e.Url != null && pointless)
        {
            // Online-Kostuem: Paket fehlt (noch) im Repo; nur dieses Paket aufgeben, der Rest laeuft weiter
            Warn($"{e.Name}: {error.Trim()} at {e.Url}, skipped until the next start");
            yield break;
        }
        if (pointless)
        {
            // Repo privat oder (noch) nicht da: eine Zeile, kein weiterer Versuch in dieser Sitzung.
            if (!_unavailable)
            {
                _unavailable = true;
                lock (Queue) Queue.Clear();
                Log($"asset repository not available ({error.Trim()}); Cold Case costumes and maps stay off until " +
                    $"the packages are in {Folder} (next start tries again)");
            }
            yield break;
        }
        if (e.Tries < MaxTries)
        {
            e.RetryAt = Time.realtimeSinceStartup + Backoff[Math.Min(e.Tries, Backoff.Length - 1)];
            lock (Queue) Queue.Add(e.Name);
        }
        else if (!_gaveUpLogged)
        {
            _gaveUpLogged = true;
            Warn($"download failed ({error.Trim()}), giving up until the next start; content of missing packages stays off");
        }
    }

    /// <summary>Hintergrund: laden (Groesse und SHA-256 prueft FileDownload, erst dann kommt die Datei an ihren Platz) und
    /// das Inhaltsverzeichnis lesen. null = fertig, sonst der Grund.</summary>
    private static async Task<string> Load(Entry e, string url, string agent)
    {
        string error = await FileDownload.ToFile(url, e.File, e.Size, e.Sha256, agent,
            n => Interlocked.Exchange(ref e.Got, n), CancellationToken.None).ConfigureAwait(false);
        if (error != null) return error;
        var fi = new FileInfo(e.File);
        var idx = ReadIndex(e.File, fi.Length);
        if (idx == null) return "package index unreadable";
        lock (Gate) { e.OkLength = fi.Length; e.OkTicks = fi.LastWriteTimeUtc.Ticks; e.Index = idx; e.StatAt = Environment.TickCount64; }
        return null;
    }

    /// <summary>Alles im eigenen Ordner loeschen, was nicht zum aktuellen Katalog gehoert (nur Dateien, keine Unterordner).</summary>
    private static void Cleanup()
    {
        try
        {
            string root = Path.GetFullPath(Folder);
            var gone = new List<string>();
            long bytes = 0;
            foreach (var f in Directory.GetFiles(root))
            {
                string name = Path.GetFileName(f);
                if (ByName.ContainsKey(name) || name.Equals(StampFile, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(f)), root, StringComparison.OrdinalIgnoreCase)) continue;
                try { long len = new FileInfo(f).Length; File.Delete(f); gone.Add(name); bytes += len; } catch { }
            }
            if (gone.Count > 0)
                Log($"removed {gone.Count} file(s) that are not part of catalog {ColdCaseAssetCatalog.Tag} ({bytes / 1024} KB): " +
                    string.Join(", ", gone.Take(10)) + (gone.Count > 10 ? ", ..." : ""));
        }
        catch (Exception e) { Warn($"cleanup failed: {e.Message}"); }
    }
}

/// <summary>Ressourcen der DLL plus der Pakete als "eingebettete Ressourcen" (fuer AtlasMapDef.ResourceAssembly).</summary>
internal sealed class ColdCaseResourceAssembly : Assembly
{
    private static readonly Assembly Own = typeof(ColdCaseResourceAssembly).Assembly;

    public override Stream GetManifestResourceStream(string name) => ColdCaseAssets.Open(name);

    public override ManifestResourceInfo GetManifestResourceInfo(string resourceName) =>
        ColdCaseAssets.Exists(resourceName) ? new ManifestResourceInfo(this, resourceName, ResourceLocation.Embedded) : null;

    public override string[] GetManifestResourceNames() =>
        Own.GetManifestResourceNames().Concat(ColdCaseAssets.PackedNames()).Distinct().ToArray();

    public override string FullName => "UnknownsColdCase.Resources+Assets";
}

/// <summary>Takt fuer den Store (Downloads, Nachmeldungen).</summary>
public class ColdCaseAssetHost : MonoBehaviour
{
    public ColdCaseAssetHost(IntPtr ptr) : base(ptr) { }
    private void Update()
    {
        ColdCaseAssets.Tick();
    }
}
