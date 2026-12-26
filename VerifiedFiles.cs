// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Copy of a file shared by several mods: change the original (Shared/VerifiedFiles.cs), not this one.

/*
 * VerifiedFiles - remembers which downloaded files had the right checksum, so a normal start does not read hundreds of
 * megabytes again. A file counts as good while size and write time are the remembered ones; everything is read again
 * every seven days (rot on the disk), and a file whose size, time or expected checksum changed at once.
 *
 *   var seen = VerifiedFiles.Load(folder);            text file verified.txt in that folder; missing or damaged = empty
 *   seen.Trusted(path, size, sha256)                  quick answer from size and time only, never reads the file
 *   seen.IsGood(path, size, sha256)                   quick answer or full check, never on the main thread
 *   seen.Add(path, sha256)                            right after a checked download
 *   seen.Save()                                       when something changed
 * Same file format as Unknown's Cold Case had before: "#full <utc ticks>", then name, size, ticks, sha256 per line (tab).
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace UnknownsColdCase
{
    internal sealed class VerifiedFiles
    {
        public const string FileName = "verified.txt";
        private static readonly TimeSpan FullEvery = TimeSpan.FromDays(7);

        private readonly Dictionary<string, (long size, long ticks, string sha)> known = new Dictionary<string, (long, long, string)>(StringComparer.OrdinalIgnoreCase);
        private readonly string folder;
        private long fullAt;
        private bool changed;

        /// <summary>This start reads every file in full.</summary>
        public bool Full { get; private set; }

        private VerifiedFiles(string folder) => this.folder = folder;

        public static VerifiedFiles Load(string folder)
        {
            var v = new VerifiedFiles(folder);
            try
            {
                string path = Path.Combine(folder, FileName);
                if (File.Exists(path))
                    foreach (var line in File.ReadAllLines(path))
                    {
                        var p = line.Split('\t');
                        if (p.Length == 2 && p[0] == "#full") long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out v.fullAt);
                        else if (p.Length == 4 && long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out long size)
                                 && long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks))
                            v.known[p[0]] = (size, ticks, p[3]);
                    }
            }
            catch { v.known.Clear(); v.fullAt = 0; }
            long now = DateTime.UtcNow.Ticks;
            v.Full = v.fullAt <= 0 || v.fullAt > now || now - v.fullAt > FullEvery.Ticks;
            if (v.Full) { v.fullAt = now; v.changed = true; }
            return v;
        }

        public bool Trusted(string path, long size, string sha256)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length != size) return false;
            lock (known)
                return known.TryGetValue(NameOf(path), out var k) && k.size == size && k.ticks == file.LastWriteTimeUtc.Ticks
                    && string.Equals(k.sha, sha256, StringComparison.OrdinalIgnoreCase);
        }

        public bool IsGood(string path, long size, string sha256)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length != size) return false;
            if (!Full && Trusted(path, size, sha256)) return true;
            string name = NameOf(path);
            long ticks = file.LastWriteTimeUtc.Ticks;
            if (!string.Equals(Sha256(path), sha256, StringComparison.OrdinalIgnoreCase))
            {
                lock (known) changed |= known.Remove(name);
                return false;
            }
            lock (known) { known[name] = (size, ticks, sha256.ToLowerInvariant()); changed = true; }
            return true;
        }

        public void Add(string path, string sha256)
        {
            var file = new FileInfo(path);
            if (!file.Exists) return;
            lock (known) { known[NameOf(path)] = (file.Length, file.LastWriteTimeUtc.Ticks, sha256.ToLowerInvariant()); changed = true; }
        }

        public void Save()
        {
            var lines = new List<string>();
            lock (known)
            {
                if (!changed) return;
                changed = false;
                lines.Add("#full\t" + fullAt.ToString(CultureInfo.InvariantCulture));
                foreach (var k in known)
                    lines.Add(string.Join("\t", k.Key, k.Value.size.ToString(CultureInfo.InvariantCulture), k.Value.ticks.ToString(CultureInfo.InvariantCulture), k.Value.sha));
            }
            try
            {
                string path = Path.Combine(folder, FileName), part = path + ".part";
                File.WriteAllLines(part, lines);
                File.Move(part, path, true);
            }
            catch { lock (known) changed = true; }
        }

        private string NameOf(string path) => Path.GetRelativePath(folder, path).Replace('\\', '/');

        private static string Sha256(string path)
        {
            using var sha = SHA256.Create();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            return Convert.ToHexString(sha.ComputeHash(stream));
        }
    }
}
