// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * WinterBody - whole-figure costumes (Snowman, Yeti: the image IS the figure). The crewmate's body, skin and visor
 * cosmetic are hidden while such a hat is worn; the hat keeps its own front layer, which the costume code animates.
 * The ladder keeps them hidden too (the climb image is the whole figure); dead, vent, moving platform and other body
 * types get the crewmate back. Cold Case keeps its own copy of this body-only logic (it is standalone).
 */

using System.Collections.Generic;
using UnityEngine;

namespace UnknownsColdCase {
    internal static class WinterBody {
        /// <summary>Hat names whose image is the whole figure (WinterCostumes adds them from Costume.HidesBody).</summary>
        internal static readonly HashSet<string> BodylessHats = new();

        // What was hidden on one player, to put back when the costume comes off.
        private sealed class Hidden {
            public Transform Body, Skin, Visor;
            public Vector3 BodyScale, SkinScale, VisorScale;
        }
        private static readonly Dictionary<int, Hidden> hidden = new();
        // Key: the hat's native pointer. The entry keeps the hat's wrapper, so the address cannot be handed out again.
        private sealed class Owner { public HatParent Hat; public CosmeticsLayer Co; public PlayerControl Pc; public int Id; }
        private static readonly Dictionary<System.IntPtr, Owner> owners = new();

        private static Owner OwnerOf(HatParent hat) {
            var key = hat.Pointer;
            if (owners.TryGetValue(key, out var e) && Fast.Alive(e.Co)) return e;
            CosmeticsLayer co = null; PlayerControl pc = null;
            try { co = hat.GetComponentInParent<CosmeticsLayer>(); pc = hat.GetComponentInParent<PlayerControl>(); } catch { }
            if (owners.Count > 256) owners.Clear();
            return owners[key] = new Owner { Hat = hat, Co = co, Pc = pc, Id = Fast.Alive(co) ? co.GetInstanceID() : 0 };
        }

        private static void Scale0(Transform t) {
            if (!Fast.Alive(t)) return;
            var s = t.localScale;
            if (s.x != 0f || s.y != 0f || s.z != 0f) t.localScale = Fast.Zero3;
        }

        private static void Restore(int id) {
            if (!hidden.TryGetValue(id, out var h)) return;
            hidden.Remove(id);
            try {
                if (h.Body != null) h.Body.localScale = h.BodyScale;
                if (h.Skin != null) h.Skin.localScale = h.SkinScale;
                if (h.Visor != null) h.Visor.localScale = h.VisorScale;
            } catch { }
        }

        /// <summary>Called from the hat update for every hat: hides the body under a whole-figure costume, otherwise puts a
        /// previously hidden body back.</summary>
        internal static void Handle(HatParent hat, bool bodyless) {
            if (!bodyless && hidden.Count == 0) return;                    // the usual case: nobody wears such a costume
            var o = OwnerOf(hat);
            if (bodyless) HideBodyOnly(o.Co, o.Pc, o.Id);
            else if (o.Id != 0) Restore(o.Id);
        }

        private static void HideBodyOnly(CosmeticsLayer co, PlayerControl pc, int id) {
            if (!Fast.Alive(co)) return;
            SpriteRenderer body = null;
            try { body = co.currentBodySprite?.BodySprite; } catch { }
            bool off = false;
            try {
                if (Fast.Alive(pc)) { var d = pc.Data; off = !Fast.Alive(d) || d.IsDead || pc.inVent || pc.inMovingPlat; }
            } catch { }
            if (!Fast.Alive(body) || off || co.CurrentBodyType != PlayerBodyTypes.Normal) { Restore(id); return; }
            if (!hidden.TryGetValue(id, out var h)) {
                // Another mod's whole-figure costume (worn just before) may still have the body at scale 0 in this frame:
                // taking that as the original would leave the crewmate invisible later. Its own restore comes this frame.
                if (body.transform.localScale == Vector3.zero) return;
                h = new Hidden { Body = body.transform, BodyScale = body.transform.localScale };
                try { if (co.skin != null) { h.Skin = co.skin.transform; h.SkinScale = h.Skin.localScale; } } catch { }
                try { if (co.visor != null) { h.Visor = co.visor.transform; h.VisorScale = h.Visor.localScale; } } catch { }
                if (hidden.Count > 256) hidden.Clear();
                hidden[id] = h;
            }
            Scale0(h.Body); Scale0(h.Skin); Scale0(h.Visor);
        }

        internal static void ResetAll() {
            foreach (var id in new List<int>(hidden.Keys)) Restore(id);
            owners.Clear();
        }
    }
}
