// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Aufnahmen statt errechneter Klaenge (seit 23.12.): Paket "sfx" des Asset-Repos, Eintraege "sfx.<name>.ogg", nur echte
// CC0-Aufnahmen (SOUNDS.md dort). Clip() gibt null zurueck, solange das Paket fehlt; der Aufrufer rechnet dann wie bisher.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace UnknownsColdCase;

internal static class CcSfx
{
    private static readonly Dictionary<string, AudioClip> Clips = new();
    private static readonly ConcurrentDictionary<string, Task<CcOgg.Pcm>> Work = new();

    private static string Res(string name) => ColdCaseAssets.ResRoot + "sfx." + name + ".ogg";

    /// <summary>Im Hintergrund entschluesseln, damit der erste Einsatz nicht ruckelt.</summary>
    internal static void Warm(string name)
    {
        if (string.IsNullOrEmpty(name) || Work.ContainsKey(name) || (Clips.TryGetValue(name, out var c) && c != null)) return;
        if (ColdCaseAssets.Exists(Res(name))) Work[name] = Task.Run(() => Decode(name));
    }

    /// <summary>Clip einer Aufnahme (einmal angelegt) oder null.</summary>
    internal static AudioClip Clip(string name)
    {
        if (Clips.TryGetValue(name, out var c) && c != null) return c;
        try
        {
            var pcm = Work.TryRemove(name, out var t) ? t.GetAwaiter().GetResult() : ColdCaseAssets.Exists(Res(name)) ? Decode(name) : null;
            c = CcOgg.Clip(pcm, "cc_sfx_" + name);
            if (c != null) Clips[name] = c;
            return c;
        }
        catch (Exception e)
        {
            ColdCasePlugin.Logger?.LogWarning($"[Sfx] {name}: {e.Message}");
            return null;
        }
    }

    private static CcOgg.Pcm Decode(string name)
    {
        var data = ColdCaseAssets.Read(Res(name));
        if (data == null) return null;
        using var s = new MemoryStream(data, false);
        return CcOgg.Decode(s);
    }
}
