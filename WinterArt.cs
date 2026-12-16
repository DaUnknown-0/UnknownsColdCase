// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnknownsColdCase
{
    /// <summary>
    /// Drawn pictures for the winter extras (mistletoe, lobby tree, snowman, snow heap, snowball, ice block, black ice).
    /// User 2026-12-16: the extras were still painted by code (WinterCanvas) and looked like test graphics. The pictures
    /// live in Resources/extras and travel in the asset package "extras_art", never inside the DLL.
    ///
    /// Every getter returns null while the package is not there (first start before the download, or no network). The
    /// callers then keep their own WinterCanvas painting, so nothing is ever missing. Once the package arrives, Version
    /// goes up and callers that cached a painted sprite can build the drawn one.
    /// </summary>
    internal static class WinterArt
    {
        private const string Res = "UnknownsColdCase.Resources.extras.";
        private const string LogPrefix = "[ColdCase/Art]";

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> Failed = new HashSet<string>();
        private static bool waiting;

        /// <summary>Goes up when the package arrives late: cached fallbacks are then worth building again.</summary>
        internal static int Version { get; private set; }

        internal static bool Ready => ColdCaseAssets.Ready("extras_");

        private static byte[] Bytes(string file)
        {
            try { return ColdCaseAssets.Read(Res + file); } catch { return null; }
        }

        private static void Wait()
        {
            if (waiting || Ready) return;
            waiting = true;
            ColdCaseAssets.WhenReady("extras_", () => { waiting = false; Failed.Clear(); Version++; });
        }

        /// <summary>
        /// The picture as a sprite: `width` units wide, pivot (px, py) as a share of the picture (0 0 = bottom left).
        /// One sprite per file and size, built once. null when the picture is not available.
        /// </summary>
        internal static Sprite Get(string file, float width, float px, float py)
        {
            string key = FormattableString.Invariant($"{file}|{width:F3}|{px:F3}|{py:F3}");
            if (Sprites.TryGetValue(key, out var have) && have != null) return have;
            if (Failed.Contains(file)) return null;
            try
            {
                var data = Bytes(file);
                if (data == null) { Wait(); if (Ready) Failed.Add(file); return null; }
                var tex = new Texture2D(2, 2, TextureFormat.ARGB32, true) { name = "cc_art_" + file };
                if (!ImageConversion.LoadImage(tex, data, false)) { UnityEngine.Object.Destroy(tex); Failed.Add(file); return null; }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                // the game runs as a 32 bit process close to its memory limit: block compression, no readable copy
                try { tex.Compress(true); } catch { }
                tex.Apply(false, true);
                tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(px, py), tex.width / Mathf.Max(0.01f, width));
                s.name = "cc_art_" + file;
                s.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                Sprites[key] = s;
                return s;
            }
            catch (Exception e)
            {
                Failed.Add(file);
                ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} picture {file} failed: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// The drawn picture if it is there, otherwise the caller's own painting. A painted sprite is only kept until the
        /// package has arrived: the next call then returns the drawn one (objects built before keep what they have).
        /// </summary>
        internal static Sprite Or(ref Sprite cache, ref bool drawn, string file, float width, float px, float py, Func<Sprite> paint)
        {
            if (cache != null && drawn) return cache;
            var art = Get(file, width, px, py);
            if (art != null) { drawn = true; return cache = art; }
            if (cache == null) cache = paint();
            return cache;
        }

        /// <summary>
        /// The pixels of a picture (rows from the bottom) for painters that work it into their own canvas (black ice is
        /// cut to the floor per patch). The texture is thrown away again, only the array stays with the caller.
        /// </summary>
        internal static Color32[] Pixels(string file, out int w, out int h)
        {
            w = h = 0;
            if (Failed.Contains(file)) return null;
            Texture2D tex = null;
            try
            {
                var data = Bytes(file);
                if (data == null) { Wait(); if (Ready) Failed.Add(file); return null; }
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, data, false)) { Failed.Add(file); return null; }
                w = tex.width; h = tex.height;
                var il = tex.GetPixels32();
                var px = new Color32[il.Length];
                for (int i = 0; i < px.Length; i++) px[i] = il[i];
                return px;
            }
            catch (Exception e)
            {
                Failed.Add(file);
                ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} pixels of {file} failed: {e.Message}");
                return null;
            }
            finally
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }
    }
}
