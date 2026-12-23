// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Ogg ueber den NVorbis-Decoder, den Unknown's Collection mitbringt (per Reflection). Decode laeuft auch in einem
// Hintergrund-Thread (nur verwaltete Daten), Clip nur im Hauptthread.

using System;
using System.IO;
using UnityEngine;

namespace UnknownsColdCase;

internal static class CcOgg
{
    internal sealed class Pcm { public float[] Data; public int Length, Channels, Rate; }

    /// <summary>Null, wenn der Decoder fehlt.</summary>
    internal static Pcm Decode(Stream stream)
    {
        var t = Type.GetType("NVorbis.VorbisReader, UnknownsCollection");
        if (t == null) return null;
        var reader = Activator.CreateInstance(t, stream, false) as IDisposable;
        try
        {
            int ch = (int)t.GetProperty("Channels").GetValue(reader);
            int rate = (int)t.GetProperty("SampleRate").GetValue(reader);
            long total = Convert.ToInt64(t.GetProperty("TotalSamples").GetValue(reader));
            var buf = new float[total * ch];
            var read = t.GetMethod("ReadSamples", new[] { typeof(float[]), typeof(int), typeof(int) });
            int got = 0;
            while (got < buf.Length)
            {
                int r = (int)read.Invoke(reader, new object[] { buf, got, buf.Length - got });
                if (r <= 0) break;
                got += r;
            }
            return new Pcm { Data = buf, Length = got, Channels = ch, Rate = rate };
        }
        finally { reader?.Dispose(); }
    }

    internal static AudioClip Clip(Pcm pcm, string name)
    {
        if (pcm == null || pcm.Length < pcm.Channels) return null;
        var clip = AudioClip.Create(name, pcm.Length / pcm.Channels, pcm.Channels, pcm.Rate, false);
        clip.SetData(pcm.Data, 0);
        clip.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        return clip;
    }
}
