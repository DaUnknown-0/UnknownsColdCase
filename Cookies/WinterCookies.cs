// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
// Based on The Other Roles (https://github.com/TheOtherRolesAU/TheOtherRoles), GPL-3.0.

/*
 * Christmas Cookies (2026-10-20): cookies on the map, in the spirit of the cookie event of Roblox DOORS.
 *
 *  - Host setting in its own menu (lobby menu entry, WinterCookiesMenu.cs), off by default. At the start of the round and after every meeting the host scatters a number of
 *    cookies (host option) over random walkable spots of the current map; the old ones are gone.
 *  - 12 cookie kinds. Which kind does what is drawn by the host once per round (one seed, the same for everybody).
 *    Only the player who eats learns the effect (name plus a short line). Impostors eat too and get their own
 *    version of some effects. Ghosts cannot eat; running effects end with the death of the eater.
 *  - Eating = the Use button next to a cookie. No limit per player. "Whole round" effects end with the x-th meeting
 *    after eating (host option); timed effects end when a meeting starts.
 *
 * Network: Cold Case's module byte 246 on UC's channel 230, sub bytes 40-59 (SubBase + the numbers below; the subs
 * below 40 belong to the handshake and the winter extras, see ColdCaseHandshake.cs). Host-authoritative:
 *   Sub 0 spawn     host -> all   [seed int][kinds ushort][effects ulong][phase][n] n x [x short*100][y short*100][kind]
 *   Sub 1 eat req   any  -> host  [phase][cookie]
 *   Sub 2 eaten     host -> all   [phase][cookie][player][effect][p1][p2][impostor]
 *   Sub 3 shield    killer -> all [target][effect]   (a cookie shield took a kill)
 *   Sub 4 recomplete host -> all  [player][n] n x [task id uint]   (after the Extra Chore task rebuild)
 *   Sub 5 rules     host -> all   [on][count][meetings][range][kinds ushort][effects ulong]   (menu settings)
 *   Sub 6 cabinets  host -> all   [n] n x [x short*100][y short*100]   (own maps: the cabinets of the round, once)
 *   Sub 7 search    any  -> host  [phase][cabinet]
 *   Sub 8 searched  host -> all   [phase][cabinet][player][cookie or 255]   (the cabinet stands open; a cookie follows as Sub 2)
 *   Sub 9..13       cookie bag, Trick Cookie (WinterCookiesPlus.cs)
 * Sub 2 carries the cookie kind at the end; cookie 254 = eaten from the bag, 253 = the Sugar Shock, 255 = self test.
 * On own maps the cookies could hide in cabinets (switched off in Cold Case, CookieCabinets.Styles) instead of lying on the floor, see
 * WinterCookiesCabinets.cs. A cookie in a cabinet travels in Sub 0 with the cabinet's position.
 * Every client keeps the same list of running effects per player, so speed, size, shields, looks, glow, crows
 * and hiccups match everywhere; purely personal effects (vision, blur, sounds, arrows) only act on the eater.
 *
 * Patches go on game (Il2Cpp) methods where possible; the shield sits on TOR's checkMuderAttempt like the Medic
 * shield, with the Copycat's KillButton.DoClick fallback for the tiering detour loss.
 *
 * Rules from the host's Christmas Cookies menu (WinterCookiesMenu.cs, Sub 5), RPC module 238. See ID-Registry.md. Self test: UC_COLDCASE_DIAG=cookie (WinterCookiesDiag.cs).
 */

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hazel;
using UnityEngine;
using TheOtherRoles;
using UnknownsCollection;
using static TheOtherRoles.TheOtherRoles;

namespace UnknownsColdCase {
    internal enum CookieEffect : byte {
        IronTaffy, SugarRush, CinnamonStick, NightOwl, ShortcutCaramel, PrizeInside, GuidingMint, LuckyLolly,
        EchoDrop, Fruitcake, FogFudge, ExtraChore, Hiccups, LightsOut, Earmuffs, Jinkies, Butterfingers, Glowing,
        CrowCompany, Gobstopper, StaleStollen, Brittle, Nausea, Regurgitate, VolatileStarlight, NothingQ, SwapSweet,
        ShrinkSherbet, BigBite,
        // 2026-10-21 (Hexenkessel picks)
        DoubleDip, ReindeerCompass, PeekAPop, StickyToffee, VentMint, FizzPop, HomingHumbug, TattletaleTaffy,
        BrainFreeze, ReverseGummy, WrapperTrail, SugarCrash, CopycatCaramel, GhostlyGum,
        // 2026-12-04: only in the winter mod (Cookies/WinterCookiesWinter.cs). Keep them last and in this order.
        SnowmanDisguise, SnowballPocket, HotChocolate, FrostBreath, NaughtyList, ThinIce, Avalanche, FrozenPole,
        Count
    }

    /// <summary>One running effect of one player (the same object on every client).</summary>
    internal sealed class ActiveCookie {
        public byte Owner;
        public CookieEffect Fx;
        public bool Imp;
        public byte P1;
        public float Left;          // seconds left (timed effects)
        public int Meetings;        // meetings left (whole-round effects)
        public bool Round;
        public bool Used;           // shields: spent
        public int Saved = -1;      // Gobstopper: emergencies before
        public float Next;          // Hiccups: next hiccup (Time.time)
        public float Started;
        public bool Entered;        // Vent Mint (crew): the one vent trip has begun
        public int Count;           // Snowball Pocket: snowballs left; Avalanche: snowballs that fell
        public float T;             // Snowman Disguise, Thin Ice: seconds standing still
        public Vector2 Last;        // Snowman Disguise: where the player stood
    }

    public static class WinterCookies {
        internal const string LogPrefix = "[ColdCase/Cookies]";
        internal static readonly Color Theme = new Color(0.93f, 0.62f, 0.27f);      // gingerbread

        // ---- rules: the host's Christmas Cookies menu (WinterCookiesMenu.cs), synced through Sub 5 ----
        private static readonly float[] RangeValues = { 0.6f, 0.9f, 1.25f };

        internal static bool On() {
            if (WinterCookiesDiag.On) return true;
            return CookieSettings.Current.Enabled;
        }
        /// <summary>Effects run: the cookies are on, or the St. Nicholas boots (WinterBoots.cs) hand out cookie effects.</summary>
        internal static bool Running() => On() || WinterBoots.Wanted() || DiagForceRun;
        /// <summary>Self test of the winter effects: effects run without the cookies being switched on.</summary>
        internal static bool DiagForceRun;
        internal static int Count() => Mathf.Clamp(CookieSettings.Current.Count * 1, 1, 30);   // x2 under the Harvest omen (Omens.cs)
        internal static int MeetingsFor() => Mathf.Clamp(CookieSettings.Current.Meetings, 1, 5);
        internal static float Range() => RangeValues[Mathf.Clamp(CookieSettings.Current.Range, 0, RangeValues.Length - 1)];

        // ---- cookie kinds ----
        internal static readonly string[] KindNames = {
            "Cinnamon Star", "Vanilla Crescent", "Gingerbread Man", "Speculoos", "Linzer Eye", "Gingerbread Heart",
            "Fir Tree Cookie", "Coconut Macaroon", "Domino Cube", "Nut Corner", "Checkerboard Cookie", "Candy Cane",
            "Burnt Cookie",
        };
        internal const int KindCount = 12;              // the drawn kinds; the deadly one comes on top
        internal const byte PoisonKind = 12;            // Burnt Cookie: always the same look, always deadly
        internal const byte FxPoison = 250;             // its "effect" byte in Sub 2
        internal const byte FxBlocked = 249;            // Sub 2: a Hot Chocolate took this bad effect (p1 = the effect)
        internal static readonly HashSet<byte> poisoned = new();

        // ---- network ----
        internal const byte SubBase = 40, SubCount = 20;      // inside Cold Case's module 246
        private const byte SubSpawn = 0, SubEatReq = 1, SubEaten = 2, SubShield = 3, SubRecomplete = 4;
        internal const byte SubRules = 5;
        internal const byte SubCabinets = 6, SubSearchReq = 7, SubSearched = 8;

        // ---- state (same on every client) ----
        internal sealed class Cookie {
            public byte Index; public Vector2 Pos; public byte Kind; public bool Eaten; public byte Cab = CookieCabinets.None;
            // asked the host, no answer yet; a silent refusal (distance, phase) frees the cookie again after 3 s (audit N-1)
            private float pendingAt = -10f;
            public bool Pending { get => Time.time - pendingAt < 3f; set => pendingAt = value ? Time.time : -10f; }
        }
        internal static readonly List<Cookie> cookies = new();
        internal static int seed;
        internal static byte phase;
        private static long mappedKey = long.MinValue;
        internal static uint roundKinds = CookieSettings.AllKinds;
        internal static ulong roundEffects = CookieSettings.AllEffects;   // the rules the spawn came with
        private static readonly CookieEffect[] mapping = new CookieEffect[KindCount];
        internal static readonly Dictionary<byte, List<ActiveCookie>> active = new();
        private static readonly Dictionary<byte, ActiveCookie> lastCookie = new();
        private static bool wasMeeting;
        private static readonly System.Random rnd = new System.Random();

        // ---- helpers ----
        // These run every frame from Tick: Unity's == / != returns a bool that Il2CppInterop boxes on the
        // il2cpp heap, so the checks use the managed reference plus the native pointer instead (2026-11-13).
        internal static bool Live(UnityEngine.Object o) => !ReferenceEquals(o, null) && o.m_CachedPtr != IntPtr.Zero;
        internal static bool AmHost() => Live(AmongUsClient.Instance) && AmongUsClient.Instance.AmHost;
        internal static bool IsAlive(PlayerControl p) => Live(p) && !ReferenceEquals(p.Data, null) && p.Data.m_CachedPtr != IntPtr.Zero && !p.Data.IsDead && !p.Data.Disconnected;
        internal static bool InMeeting() => Live(MeetingHud.Instance) || Live(ExileController.Instance);
        internal static bool FreePlay() { try { return AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode == NetworkModes.FreePlay; } catch { return false; } }
        internal static bool InRound() {
            try {
                var ac = AmongUsClient.Instance;
                return Live(ac) && (ac.GameState == InnerNet.InnerNetClient.GameStates.Started || ac.NetworkMode == NetworkModes.FreePlay)
                    && Live(ShipStatus.Instance) && Live(PlayerControl.LocalPlayer);
            } catch { return false; }
        }
        internal static bool? LangOverride;           // the self test writes both languages
        internal static bool De() { if (LangOverride.HasValue) return LangOverride.Value; try { return UCLocalization.ActiveCode == "german"; } catch { return false; } }
        internal static bool IsImp(PlayerControl p) { try { return p != null && p.Data != null && p.Data.Role != null && p.Data.Role.IsImpostor; } catch { return false; } }

        internal static PlainShipRoom RoomAt(Vector2 p) {
            var ship = ShipStatus.Instance;
            if (ship == null) return null;
            PlainShipRoom hall = null;
            try {
                foreach (var r in ship.AllRooms) {
                    if (r == null || r.roomArea == null || r.RoomId == SystemTypes.Outside) continue;
                    if (!r.roomArea.OverlapPoint(p)) continue;
                    if (r.RoomId == SystemTypes.Hallway) { hall ??= r; continue; }
                    return r;
                }
            } catch { }
            return hall;
        }

        internal static string RoomName(byte room) {
            if (room == byte.MaxValue) return null;
            var sys = (SystemTypes)room;
            if (sys == SystemTypes.Hallway) return De() ? "einem Gang" : "a hallway";
            try {
                var tc = DestroyableSingleton<TranslationController>.Instance;
                if (tc != null) { var s = tc.GetString(sys); if (!string.IsNullOrEmpty(s)) return s; }
            } catch { }
            return sys.ToString();
        }

        internal static CookieEffect EffectOf(byte kind) {
            EnsureMapping();
            return mapping[Mathf.Clamp(kind, 0, KindCount - 1)];
        }

        // The draw of the round: every client derives the same effect per kind from the host's seed and the active
        // effects the spawn message carried. Fewer active effects than kinds: effects are handed out twice.
        internal static List<CookieEffect> EffectPool(ulong mask) {
            var pool = new List<CookieEffect>();
            for (int i = 0; i < (int)CookieEffect.Count; i++) if ((mask & (1UL << i)) != 0) pool.Add((CookieEffect)i);
            if (pool.Count == 0) for (int i = 0; i < (int)CookieEffect.Count; i++) pool.Add((CookieEffect)i);
            return pool;
        }

        private static void EnsureMapping() {
            long key = ((long)seed << 32) ^ (long)(roundEffects * 4099UL) ^ roundKinds;
            if (mappedKey == key) return;
            mappedKey = key;
            var rng = new System.Random(seed);
            var all = EffectPool(roundEffects);
            var pool = all.Where(t => t != CookieEffect.LuckyLolly).ToList();
            bool lucky = all.Contains(CookieEffect.LuckyLolly) && rng.NextDouble() < 0.3;     // the rare one
            if (lucky || pool.Count == 0) pool.Add(CookieEffect.LuckyLolly);
            for (int i = pool.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            int n = 0;
            for (int k = 0; k < KindCount; k++) {
                if ((roundKinds & (1u << k)) == 0) { mapping[k] = pool[0]; continue; }
                mapping[k] = pool[n % pool.Count];
                n++;
            }
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} draw of the round: " + string.Join(", ", Enumerable.Range(0, KindCount)
                .Where(k => (roundKinds & (1u << k)) != 0).Select(k => $"{KindNames[k]}={mapping[k]}")));
        }

        // ---- self registration ----
        private static bool booted;
        private static void Boot() {
            if (booted) return;
            booted = true;
            try {
                CookieSettings.Load();
                for (int i = 0; i < SubCount; i++) {
                    byte sub = (byte)i;
                    ColdCaseHandshake.Subs[(byte)(SubBase + i)] = (r, _) => HandleModuleRpc(sub, r);
                }
                ColdCaseHandshake.AddFeature("Christmas Cookies", "cookies", () => CookieSettings.Current.Enabled, on => {
                    CookieSettings.Current.Enabled = on;
                    CookieSettings.Changed();
                    CookieMenu.RefreshIfOpen();
                });
                WinterDeathCause.Ensure();
                UCFx.RegisterTick(Tick);
                var h = new Harmony("daunknown.unknownscoldcase.cookies");
                var m = AccessTools.Method(typeof(TeslaVersionHandshake), "AnyUCRoleEnabled");
                if (m != null) h.Patch(m, postfix: new HarmonyMethod(typeof(WinterCookies), nameof(HandshakePostfix)));
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"{LogPrefix} self registration failed: {e}");
            }
        }

        private static void HandshakePostfix(ref bool __result) {
            try { if (CookieSettings.Current.Enabled) __result = true; } catch { }
        }

        // ================================================================ RPC
        internal static void Send(byte sub, Action<MessageWriter> write) {
            if (FreePlay()) return;                         // nobody to tell
            // Joining a lobby, the host's OnGameJoined broadcast runs before its own player object exists:
            // UCRpc.Begin needs LocalPlayer.NetId. The lobby resend (every 20 s) delivers the rules then.
            if (AmongUsClient.Instance == null || PlayerControl.LocalPlayer == null) return;
            try {
                var w = UCRpc.Begin(ColdCaseHandshake.RpcId);
                w.Write((byte)(SubBase + sub));
                write(w);
                AmongUsClient.Instance.FinishRpcImmediately(w);
            } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} send {sub} failed: {e}"); }
        }

        private static void HandleModuleRpc(byte sub, MessageReader r) {
            try {
                switch (sub) {
                    case SubSpawn: {
                        int s = r.ReadInt32();
                        uint kinds = r.ReadUInt16();
                        ulong effects = r.ReadUInt64();
                        byte ph = r.ReadByte();
                        int n = r.ReadByte();
                        var list = new List<Cookie>();
                        for (int i = 0; i < n; i++) {
                            float x = r.ReadInt16() / 100f, y = r.ReadInt16() / 100f;
                            list.Add(new Cookie { Index = (byte)i, Pos = new Vector2(x, y), Kind = r.ReadByte() });
                        }
                        if (UCRpc.RequireHost("Cookies.Spawn")) ApplySpawn(s, kinds, effects, ph, list);
                        break;
                    }
                    case SubEatReq: {
                        byte ph = r.ReadByte(), idx = r.ReadByte();
                        if (AmHost()) HostEat(UCRpc.Sender, ph, idx, null);
                        break;
                    }
                    case SubEaten: {
                        byte ph = r.ReadByte(), idx = r.ReadByte(), pid = r.ReadByte(), fx = r.ReadByte(), p1 = r.ReadByte(), p2 = r.ReadByte();
                        bool imp = r.ReadBoolean();
                        byte kind = r.ReadByte();
                        if (UCRpc.RequireHost("Cookies.Eaten")) ApplyEaten(ph, idx, pid, (CookieEffect)fx, p1, p2, imp, kind);
                        break;
                    }
                    case SubShield: {
                        byte target = r.ReadByte(), fx = r.ReadByte();
                        // only somebody who can kill may say a shield took his kill (audit N-8, D11). The host speaks for the
                        // Witch's spells, a player for himself (TOR lets the victim of a bomb ask the kill check). No
                        // distance: Warlock, Vampire and Ninja kill from afar, and a refused message leaves a shield behind
                        // that is spent on the other screens.
                        var killer = UCRpc.Sender;
                        if (killer == null || Helpers.playerById(target) == null
                            || (killer.PlayerId != target && !UnknownsNet.SenderIsHost(killer) && !(IsAlive(killer) && KillGate.MayKill(killer)))) {
                            ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} shield message for {target} from {killer?.Data?.PlayerName ?? "?"} ignored.");
                            break;
                        }
                        ApplyShieldUsed(target, (CookieEffect)fx, false);
                        break;
                    }
                    case SubRules: {
                        var rules = CookieRules.Read(r);
                        if (UCRpc.RequireHost("Cookies.Rules")) CookieSettings.ApplyFromHost(rules);
                        break;
                    }
                    case SubCabinets:
                    case SubSearchReq:
                    case SubSearched:
                        CookieCabinets.HandleRpc(sub, r);
                        break;
                    case CookiePlus.SubTakeReq: case CookiePlus.SubTaken: case CookiePlus.SubBagEatReq:
                    case CookiePlus.SubTrickReq: case CookiePlus.SubTrickPlaced:
                        CookiePlus.HandleRpc(sub, r);
                        break;
                    case WinterBoots.SubOpenReq:
                        if (AmHost()) WinterBoots.HostOpen(UCRpc.Sender);
                        break;
                    case CookieWinter.SubFreeze: case CookieWinter.SubSnowHit:
                        CookieWinter.HandleRpc(sub, r);
                        break;
                    case SubRecomplete: {
                        byte pid = r.ReadByte();
                        int n = r.ReadByte();
                        var ids = new List<uint>();
                        for (int i = 0; i < n; i++) ids.Add(r.ReadUInt32());
                        if (UCRpc.RequireHost("Cookies.Recomplete")) ApplyRecomplete(pid, ids);
                        break;
                    }
                }
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"{LogPrefix} HandleRpc failed: {e}");
            }
        }

        // ================================================================ spawn (host)
        internal static void HostSpawn() {
            try {
                if (!AmHost() || !On() || ShipStatus.Instance == null) return;
                if (!FreePlay() && !ColdCaseHandshake.Ready()) return;
                if (seed == 0) seed = rnd.Next(1, int.MaxValue);
                byte ph = (byte)(phase + 1);
                var rules = CookieSettings.Current;
                uint kinds = rules.Kinds & CookieSettings.AllKinds;
                ulong effects = rules.Effects & CookieSettings.AllEffects;
                if (kinds == 0) kinds = CookieSettings.AllKinds;
                if (effects == 0) effects = CookieSettings.AllEffects;
                var kindList = Enumerable.Range(0, KindCount).Where(k => (kinds & (1u << k)) != 0).ToList();
                bool poison = rules.Poison;
                int want = Count() + (poison ? 1 : 0);
                List<Vector2> spots;
                if (CookieCabinets.Style() != null) {
                    // own maps: twice as many cabinets as cookies, placed once per round; the cookies move in
                    CookieCabinets.HostEnsure(want * 2);
                    spots = CookieCabinets.HostFill(want);
                    if (spots.Count < want) spots.AddRange(PickSpots(want - spots.Count));
                } else spots = PickSpots(want);
                var list = new List<Cookie>();
                for (int i = 0; i < spots.Count; i++)
                    list.Add(new Cookie { Index = (byte)i, Pos = spots[i], Kind = (byte)kindList[rnd.Next(kindList.Count)] });
                if (poison && list.Count > 0) list[list.Count - 1].Kind = PoisonKind;      // exactly one per spawn
                if (ph == 1) CookieSettings.Broadcast();      // the rules once more right at the start of the round
                Send(SubSpawn, w => {
                    w.Write(seed);
                    w.Write((ushort)kinds);
                    w.Write(effects);
                    w.Write(ph);
                    w.Write((byte)list.Count);
                    foreach (var c in list) {
                        w.Write(unchecked((ushort)(short)Mathf.RoundToInt(c.Pos.x * 100f)));
                        w.Write(unchecked((ushort)(short)Mathf.RoundToInt(c.Pos.y * 100f)));
                        w.Write(c.Kind);
                    }
                });
                // the receivers get the positions rounded to 1/100; the host uses the same
                foreach (var c in list) c.Pos = Fast.V2(Mathf.Round(c.Pos.x * 100f) / 100f, Mathf.Round(c.Pos.y * 100f) / 100f);
                ApplySpawn(seed, kinds, effects, ph, list);
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"{LogPrefix} spawn failed: {e}");
            }
        }

        private static void ApplySpawn(int s, uint kinds, ulong effects, byte ph, List<Cookie> list) {
            seed = s;
            roundKinds = kinds;
            roundEffects = effects;
            phase = ph;
            cookies.Clear();
            cookies.AddRange(list);
            EnsureMapping();
            CookieCabinets.OnSpawn();
            CookieFx.RebuildCookies();
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} part {ph}: {list.Count} cookies " + string.Join(" ", list.Select(c => FormattableString.Invariant($"[{KindNames[c.Kind]} {c.Pos.x:F1},{c.Pos.y:F1}]"))));
        }

        // Random walkable spots. A point only counts when a player can actually get there: the free floor test alone
        // (no collider within the cookie radius) also accepted points in the hollow space inside thick walls, which
        // has no collider of its own. So the host samples the room areas once per map and keeps only the points
        // that connect to a known reachable point (players, vents) through a chain of clear circle casts.
        private const float ReachRadius = 0.25f, ReachStep = 6.5f, UsableClear = 1.4f;
        internal static IntPtr reachShip;
        internal static readonly List<(Vector2 p, PlainShipRoom room)> reachable = new();

        internal static bool Blocked(Vector2 p, float r, int mask) {
            try {
                foreach (var c in Physics2D.OverlapCircleAll(p, r, mask)) if (c != null && !c.isTrigger) return true;
            } catch { return true; }
            return false;
        }

        internal static bool Clear(Vector2 a, Vector2 b, int mask) {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            try {
                foreach (var h in Physics2D.CircleCastAll(a, ReachRadius, d / len, len, mask))
                    if (h.collider != null && !h.collider.isTrigger) return false;
            } catch { return false; }
            return true;
        }

        internal static void BuildReachable(ShipStatus ship) {
            reachable.Clear();
            reachShip = ship.Pointer;
            int mask = Constants.ShipAndObjectsMask;
            var known = new List<Vector2>();
            try {
                foreach (var pc in PlayerControl.AllPlayerControls)
                    if (pc != null && pc.Data != null && !pc.Data.Disconnected) known.Add(pc.GetTruePosition());
            } catch { }
            try {
                foreach (var v in ship.AllVents) {
                    if (v == null) continue;
                    var c = (Vector2)v.transform.position;
                    // the line from the vent must be clear too: a vent close to a wall would otherwise seed a point
                    // behind it, in the void outside the room, and the chain grew from there (21.10., Skeld engines)
                    foreach (var off in new[] { new Vector2(0.7f, 0f), new Vector2(-0.7f, 0f), new Vector2(0f, -0.6f), new Vector2(0f, 0.6f) })
                        if (!Blocked(c + off, 0.3f, mask) && Clear(c, c + off, mask)) known.Add(c + off);
                }
            } catch { }
            var samples = new List<(Vector2 p, PlainShipRoom room)>();
            var rooms = new List<PlainShipRoom>();
            try { foreach (var r in ship.AllRooms) if (r != null && r.roomArea != null && r.RoomId != SystemTypes.Outside) rooms.Add(r); } catch { }
            foreach (var room in rooms) {
                var bb = room.roomArea.bounds;
                int want = Mathf.Clamp(Mathf.RoundToInt(bb.size.x * bb.size.y / 3f), 8, 60);
                for (int t = 0; t < want * 4 && want > 0; t++) {
                    var p = new Vector2(Mathf.Lerp(bb.min.x, bb.max.x, (float)rnd.NextDouble()), Mathf.Lerp(bb.min.y, bb.max.y, (float)rnd.NextDouble()));
                    if (!room.roomArea.OverlapPoint(p) || Blocked(p, 0.42f, mask)) continue;
                    samples.Add((p, room));
                    want--;
                }
            }
            // nothing next to something the Use button also wants (consoles, the emergency button, vents): the
            // vanilla target wins there and the cookie could not be eaten (21.10., Burnt Cookie at the Skeld button)
            var usable = new List<Vector2>();
            try { foreach (var c in UnityEngine.Object.FindObjectsOfType<Console>()) if (c != null) usable.Add(c.transform.position); } catch { }
            try { foreach (var c in UnityEngine.Object.FindObjectsOfType<SystemConsole>()) if (c != null) usable.Add(c.transform.position); } catch { }
            try { foreach (var v in ship.AllVents) if (v != null) usable.Add(v.transform.position); } catch { }
            int before = samples.Count;
            samples.RemoveAll(sp => usable.Any(u => (u - sp.p).sqrMagnitude < UsableClear * UsableClear));
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} spots: {before - samples.Count} sampled points dropped next to {usable.Count} usables");
            var open = new List<(Vector2 p, PlainShipRoom room)>(samples);
            for (int pass = 0; pass < 8 && open.Count > 0 && known.Count > 0; pass++) {
                int added = 0;
                for (int i = open.Count - 1; i >= 0; i--) {
                    var p = open[i].p;
                    var near = known.Where(k => (k - p).sqrMagnitude < ReachStep * ReachStep).OrderBy(k => (k - p).sqrMagnitude).Take(6);
                    if (!near.Any(k => Clear(k, p, mask))) continue;
                    known.Add(p);
                    reachable.Add(open[i]);
                    open.RemoveAt(i);
                    added++;
                }
                if (added == 0) break;
            }
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} spots: {reachable.Count} reachable of {samples.Count} sampled points in {rooms.Count} rooms");
        }

        private static List<Vector2> PickSpots(int n) {
            var spots = new List<Vector2>();
            var ship = ShipStatus.Instance;
            if (ship == null) return spots;
            if (reachShip != ship.Pointer || reachable.Count == 0) BuildReachable(ship);
            bool Spread(Vector2 p) {
                foreach (var s in spots) if ((s - p).sqrMagnitude < 2.5f * 2.5f) return false;
                return true;
            }
            // round-robin over the rooms in random order, a random reachable point of each
            var byRoom = reachable.GroupBy(x => x.room).Select(g => g.Select(x => x.p).OrderBy(_ => rnd.Next()).ToList()).OrderBy(_ => rnd.Next()).ToList();
            for (int pass = 0; pass < 6 && spots.Count < n && byRoom.Count > 0; pass++) {
                foreach (var list in byRoom) {
                    if (spots.Count >= n) break;
                    for (int i = 0; i < list.Count; i++) {
                        if (!Spread(list[i])) continue;
                        spots.Add(list[i]);
                        list.RemoveAt(i);
                        break;
                    }
                }
            }
            if (spots.Count < n) {
                // fallback: next to the vents (always walkable)
                try {
                    int mask = Constants.ShipAndObjectsMask;
                    var vents = ship.AllVents.ToArray().Where(v => v != null).OrderBy(_ => rnd.Next()).ToList();
                    foreach (var v in vents) {
                        if (spots.Count >= n) break;
                        var c = (Vector2)v.transform.position;
                        foreach (var off in new[] { Fast.V2(0.7f, 0f), Fast.V2(-0.7f, 0f), Fast.V2(0f, -0.6f), Fast.V2(0f, 0.6f) })
                            if (!Blocked(c + off, 0.42f, mask) && Clear(c, c + off, mask) && Spread(c + off)) { spots.Add(c + off); break; }
                    }
                } catch { }
            }
            return spots;
        }

        // ================================================================ eating
        internal static Cookie NearestCookie(PlayerControl lp, out float dist) {
            dist = float.MaxValue;
            return lp == null ? null : NearestCookie(lp.GetTruePosition(), out dist);
        }

        internal static Cookie NearestCookie(Vector2 me, out float dist) {
            dist = float.MaxValue;
            Cookie best = null;
            foreach (var c in cookies) {
                if (c.Eaten || c.Cab != CookieCabinets.None) continue;     // cabinet cookies come out by searching
                float d = Fast.Dist(me, c.Pos);
                if (d < dist && !c.Pending) { dist = d; best = c; }
            }
            return best;
        }

        /// <summary>Local player presses Use next to a cookie.</summary>
        internal static void RequestEat(Cookie c) {
            var lp = PlayerControl.LocalPlayer;
            if (c == null || c.Eaten || c.Pending || !IsAlive(lp)) return;
            if (AmHost()) { HostEat(lp, phase, c.Index, null); return; }
            c.Pending = true;
            Send(SubEatReq, w => { w.Write(phase); w.Write(c.Index); });
        }

        /// <summary>Host: validate, resolve the random parts, tell everyone. forced = the self test picks the effect.</summary>
        internal static void HostEat(PlayerControl eater, byte ph, byte idx, CookieEffect? forced) {
            try {
                if (!AmHost() || eater == null || !IsAlive(eater) || InMeeting()) return;
                if (forced.HasValue) { HostResolve(eater, phase, byte.MaxValue, forced.Value, byte.MaxValue); return; }
                if (ph != phase) return;
                var c = cookies.FirstOrDefault(k => k.Index == idx);
                if (c == null || c.Eaten) return;
                float reach = c.Cab != CookieCabinets.None ? CookieCabinets.SearchRange() : Range();
                if (Vector2.Distance(eater.GetTruePosition(), c.Pos) > reach + 0.9f) return;   // latency slack
                if (c.Kind == PoisonKind) { HostPoison(eater, ph, idx); return; }
                // a Trick Cookie (WinterCookiesPlus.cs) looks like any other kind but always hinders
                var fx = CookiePlus.HostTakeTrick(c.Index) ? CookiePlus.HostTrickEffect() : EffectOf(c.Kind);
                HostResolve(eater, ph, idx, fx, c.Kind);
            } catch (Exception e) {
                ColdCasePlugin.Logger?.LogError($"{LogPrefix} HostEat failed: {e}");
            }
        }

        // Effects that stand for another one: the card names the stand-in, the player gets the real one (P1).
        internal static bool IsStandIn(CookieEffect fx) => fx == CookieEffect.VolatileStarlight || fx == CookieEffect.CopycatCaramel;

        /// <summary>Host: the cookie is gone already (floor, cabinet, bag); roll the random parts and tell everyone.
        /// idx: the cookie, 254 from the bag, 253 the Sugar Shock, 255 the self test.</summary>
        internal static void HostResolve(PlayerControl eater, byte ph, byte idx, CookieEffect fx, byte kind) {
            byte p1 = byte.MaxValue, p2 = byte.MaxValue;
            if (fx == CookieEffect.VolatileStarlight || fx == CookieEffect.CopycatCaramel) {
                CookieEffect real;
                if (fx == CookieEffect.CopycatCaramel && CookiePlus.HostLastOtherEffect(eater.PlayerId, out var copied)) real = copied;
                else {
                    var pool = EffectPool(roundEffects).Where(t => !IsStandIn(t) && t != CookieEffect.Regurgitate).ToList();
                    if (pool.Count == 0) pool = EffectPool(CookieSettings.AllEffects).Where(t => !IsStandIn(t) && t != CookieEffect.Regurgitate).ToList();
                    real = pool[rnd.Next(pool.Count)];
                }
                p1 = (byte)real;
                p2 = RollParam(real, eater);
            } else p1 = RollParam(fx, eater);
            bool imp = IsImp(eater);
            byte pid = eater.PlayerId;
            // Hot Chocolate: the next bad effect bounces off (the cookie is eaten all the same)
            var wouldBe = IsStandIn(fx) ? (CookieEffect)p1 : fx;
            if (CookiePlus.IsBad(wouldBe) && Has(pid, CookieEffect.HotChocolate)) {
                byte blocked = (byte)wouldBe;
                Send(SubEaten, w => { w.Write(ph); w.Write(idx); w.Write(pid); w.Write(FxBlocked); w.Write(blocked); w.Write(byte.MaxValue); w.Write(imp); w.Write(kind); });
                ApplyEaten(ph, idx, pid, (CookieEffect)FxBlocked, blocked, byte.MaxValue, imp, kind);
                CookiePlus.HostAfterEat(eater, CookieEffect.Regurgitate, idx);       // counts as eaten, leaves nothing to copy
                return;
            }
            Send(SubEaten, w => { w.Write(ph); w.Write(idx); w.Write(pid); w.Write((byte)fx); w.Write(p1); w.Write(p2); w.Write(imp); w.Write(kind); });
            ApplyEaten(ph, idx, pid, fx, p1, p2, imp, kind);
            var realFx = IsStandIn(fx) ? (CookieEffect)p1 : fx;
            HostSideEffects(eater, realFx, imp);
            CookiePlus.HostAfterEat(eater, realFx, idx);
        }

        // ---- Burnt Cookie: the eater dies on the spot, the body stays (a kill without a killer) ----
        // Host-authoritative through TOR's own UncheckedMurderPlayer (Helpers.MurderPlayer, victim = source = target,
        // no animation): every client runs TOR's MurderPlayer path, so the end-of-game check, the body, the ghost,
        // Lovers dying together and GameHistory work as for any kill. It never goes through checkMuderAttempt, so no
        // shield (Medic, Iron Taffy, Hard Cookie, Armored, Time Master) stops it.
        internal static void HostPoison(PlayerControl eater, byte ph, byte idx) {
            try {
                if (!AmHost() || !IsAlive(eater) || InMeeting()) return;
                byte pid = eater.PlayerId;
                bool imp = IsImp(eater);
                Send(SubEaten, w => { w.Write(ph); w.Write(idx); w.Write(pid); w.Write(FxPoison); w.Write(byte.MaxValue); w.Write(byte.MaxValue); w.Write(imp); w.Write(PoisonKind); });
                ApplyEaten(ph, idx, pid, (CookieEffect)FxPoison, byte.MaxValue, byte.MaxValue, imp, PoisonKind);
                if (FreePlay()) {
                    HideNextKillAnimation();
                    eater.MurderPlayer(eater, MurderResultFlags.Succeeded);
                } else Helpers.MurderPlayer(eater, eater, false);
                ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {eater.Data?.PlayerName} ate the Burnt Cookie and died.");
            } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} poison failed: {e}"); }
        }

        private static System.Reflection.FieldInfo hideAnimField, firstKillField;
        private static void HideNextKillAnimation() {
            try {
                hideAnimField ??= AccessTools.Field(AccessTools.TypeByName("TheOtherRoles.Patches.KillAnimationCoPerformKillPatch"), "hideNextAnimation");
                hideAnimField?.SetValue(null, true);
            } catch { }
        }

        // TOR's MurderPlayer postfix cookies the self kill as a kill by the victim: undo what makes no sense for a cookie.
        private static string firstKillBefore;
        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
        static class PoisonMurderPatch {
            [HarmonyPriority(Priority.First)]
            public static void Prefix([HarmonyArgument(0)] PlayerControl target) {
                try {
                    if (target == null || !poisoned.Contains(target.PlayerId)) return;
                    firstKillField ??= AccessTools.Field(AccessTools.TypeByName("TheOtherRoles.TORMapOptions"), "firstKillName");
                    firstKillBefore = firstKillField?.GetValue(null) as string;
                } catch { }
            }
            [HarmonyPriority(Priority.Last)]
            public static void Postfix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target) {
                try {
                    if (target == null || __instance == null || __instance.PlayerId != target.PlayerId || !poisoned.Contains(target.PlayerId)) return;
                    // the first-kill shield of the next game is for a player an impostor picked, not for a cookie victim
                    if (string.IsNullOrEmpty(firstKillBefore) && firstKillField != null) firstKillField.SetValue(null, "");
                    // a Bait would "report" its own body from the grave
                    foreach (var k in Bait.active.Keys.ToList()) if (k.player != null && k.player.PlayerId == target.PlayerId) Bait.active.Remove(k);
                } catch { }
            }
        }

        // No kill cutscene for the cookie victim (it would show him killing himself, in a costume scene even).
        // First, so the costume hook (which honours __runOriginal) stays quiet as well.
        [HarmonyPatch(typeof(KillOverlay), nameof(KillOverlay.ShowKillAnimation), typeof(NetworkedPlayerInfo), typeof(NetworkedPlayerInfo))]
        static class PoisonOverlayPatch {
            [HarmonyPriority(Priority.First)]
            public static bool Prefix([HarmonyArgument(0)] NetworkedPlayerInfo killer, [HarmonyArgument(1)] NetworkedPlayerInfo victim) {
                try {
                    if (killer != null && victim != null && killer.PlayerId == victim.PlayerId && poisoned.Contains(victim.PlayerId)) return false;
                } catch { }
                return true;
            }
        }

        // Ghost and end-screen role lines: "killed by <himself>" becomes the cookie.
        [HarmonyPatch(typeof(RoleInfo), nameof(RoleInfo.GetRolesString))]
        static class PoisonRoleStringPatch {
            public static void Postfix(PlayerControl p, ref string __result) {
                try {
                    if (poisoned.Count == 0 || p == null || __result == null || !poisoned.Contains(p.PlayerId) || p.Data == null || !p.Data.IsDead) return;
                    int i = __result.IndexOf(" - killed by ", StringComparison.Ordinal);
                    if (i >= 0) __result = __result.Substring(0, i) + " - <color=#B98CFF>Burnt Cookie</color>";
                } catch { }
            }
        }

        private static byte RollParam(CookieEffect fx, PlayerControl eater) {
            switch (fx) {
                case CookieEffect.SwapSweet: {
                    var others = PlayerControl.AllPlayerControls.ToArray().Where(p => IsAlive(p) && p.PlayerId != eater.PlayerId).ToList();
                    return others.Count == 0 ? byte.MaxValue : others[rnd.Next(others.Count)].PlayerId;
                }
                case CookieEffect.NothingQ: return (byte)rnd.Next(4);
                case CookieEffect.VentMint: return IsImp(eater) ? CookiePlus.HostPickVentPair() : byte.MaxValue;   // the pair for everybody
                default: return byte.MaxValue;
            }
        }

        // Things only the host can do: the shared sabotage timer and the server-visible task list.
        private static void HostSideEffects(PlayerControl eater, CookieEffect fx, bool imp) {
            try {
                if (fx == CookieEffect.PrizeInside && imp) {
                    var sab = GetSab();
                    if (sab != null) { sab.Timer = 0f; sab.IsDirty = true; }      // dirty: the guests' sabotage menus hear it too (audit M-5)
                    ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} Prize Inside: sabotage cooldown reset ({(sab != null ? "ok" : "no system")}).");
                } else if (fx == CookieEffect.ExtraChore && !imp) {
                    HostExtraTask(eater);
                } else if (fx == CookieEffect.NaughtyList) {
                    bool came = WinterKrampus.HostHunt(eater);
                    ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} Naughty List: {(came ? "the Krampus comes for " + eater.Data?.PlayerName : "the Krampus is busy, nothing happens")}.");
                }
            } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} host side effect failed: {e.Message}"); }
        }

        private static SabotageSystemType GetSab() {
            var ship = ShipStatus.Instance;
            if (ship == null || ship.Systems == null) return null;
            if (!ship.Systems.TryGetValue(SystemTypes.Sabotage, out ISystemType sys) || sys == null) return null;
            return sys.TryCast<SabotageSystemType>();
        }

        // Extra Chore: rebuild the eater's list with one more short task (the Gambler/Auditor path: PlayerTuning's
        // HUD teardown plus the vanilla RpcSetTasks the server sees), then the eater re-completes what was done.
        private static void HostExtraTask(PlayerControl p) {
            var data = p?.Data;
            var ship = ShipStatus.Instance;
            if (data == null || data.Tasks == null || ship == null) return;
            var have = new List<byte>();
            var done = new List<uint>();
            for (int i = 0; i < data.Tasks.Count; i++) {
                var t = data.Tasks[i];
                if (t == null) return;
                have.Add(t.TypeId);
                if (t.Complete) done.Add(t.Id);
            }
            var pool = new List<byte>();
            void AddPool(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<NormalPlayerTask> arr) {
                if (arr == null) return;
                foreach (var t in arr) if (t != null && !have.Contains((byte)t.Index)) pool.Add((byte)t.Index);
            }
            AddPool(ship.ShortTasks);
            if (pool.Count == 0) AddPool(ship.LongTasks);
            if (pool.Count == 0) { ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} Extra Chore: no free task left."); return; }
            have.Add(pool[rnd.Next(pool.Count)]);
            bool ok = PlayerTuning.SendSetTasks(p.PlayerId, have.ToArray());
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} Extra Chore for {data.PlayerName}: {(ok ? "task added" : "refused")} ({have.Count} tasks, {done.Count} to re-complete).");
            if (!ok) return;
            var ids = done.Take(255).ToList();
            byte pid = p.PlayerId;
            // Die Nach-Erledigungen sind kein Crew-Fortschritt: UC's Auditor und Gambler sollen sie nicht als frisch
            // erledigte Tasks zaehlen (gemeinsame Liste in UCTaskCount).
            try { ExpectRecomplete(pid, ids); }
            catch (Exception e) { ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} Extra Chore: UC without the shared re-completion list ({e.GetType().Name})."); }
            Send(SubRecomplete, w => { w.Write(pid); w.Write((byte)ids.Count); foreach (var id in ids) w.Write(id); });
            ApplyRecomplete(pid, ids);
        }

        // Eigene Methode ohne Inlining: mit einer aelteren UC-Fassung (ohne UCTaskCount.ExpectRecomplete) scheitert erst der
        // JIT dieser Methode, und der Aufrufer faengt das ab.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ExpectRecomplete(byte pid, List<uint> ids) => UCTaskCount.ExpectRecomplete(pid, ids);

        // The eater's own client re-completes once the reset has landed (Gambler's RecompleteTick).
        private static readonly List<uint> recompleteIds = new();
        private static float recompleteSince = -1f;
        private static void ApplyRecomplete(byte pid, List<uint> ids) {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null || lp.PlayerId != pid || ids.Count == 0) return;
            recompleteIds.Clear();
            recompleteIds.AddRange(ids);
            recompleteSince = Time.time;
        }

        private static void RecompleteTick() {
            if (recompleteIds.Count == 0) return;
            var me = PlayerControl.LocalPlayer;
            if (me == null || me.Data == null || me.Data.Tasks == null || me.myTasks == null) return;
            bool landed = true;
            foreach (uint id in recompleteIds) {
                var info = me.Data.FindTaskById(id);
                if (info == null || info.Complete) landed = false;
                bool obj = false;
                foreach (var t in me.myTasks) if (t != null && t.Id == id) { obj = true; break; }
                if (!obj) landed = false;
            }
            if (!landed && Time.time - recompleteSince < 3f) return;
            int n = 0;
            foreach (uint id in recompleteIds) {
                var info = me.Data.FindTaskById(id);
                if (info == null || info.Complete) continue;
                try { me.RpcCompleteTask(id); n++; } catch { }
            }
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} re-completed {n}/{recompleteIds.Count} task(s) after the Extra Chore.");
            recompleteIds.Clear();
        }

        // ================================================================ applying an eaten cookie (every client)
        private static void ApplyEaten(byte ph, byte idx, byte pid, CookieEffect fx, byte p1, byte p2, bool imp, byte kind) {
            var c = idx >= CookiePlus.IdxSugarShock ? null : cookies.FirstOrDefault(k => k.Index == idx);
            if (c != null && ph == phase) { c.Eaten = true; c.Pending = false; CookieFx.RemoveCookie(c); }
            if (idx == CookiePlus.IdxBag) CookiePlus.RemoveFromBag(pid, kind);
            var p = Helpers.playerById(pid);
            if (p == null) return;
            bool local = PlayerControl.LocalPlayer != null && PlayerControl.LocalPlayer.PlayerId == pid;
            if (idx != WinterBoots.Idx && idx != CookiePlus.IdxSugarShock) WinterTitles.CookieEaten(pid);
            if ((byte)fx == FxPoison) {
                poisoned.Add(pid);
                if (local) { CookieFx.Munch(); CookieFx.ShowPoisonCard(); }
                ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {p.Data?.PlayerName} ate the Burnt Cookie.");
                return;
            }
            string kindName = idx == WinterBoots.Idx ? WinterBoots.Title(kind == WinterBoots.KindRod) : idx == CookiePlus.IdxSugarShock ? CookiePlus.SugarShockName() : kind < KindNames.Length ? KindNames[kind] : "Test Cookie";
            if ((byte)fx == FxBlocked) {
                var hot = Get(pid, CookieEffect.HotChocolate);
                if (hot != null) End(hot, "took a bad cookie");
                if (local) { CookieFx.Munch(); CookieFx.ShowBlockedCard(kind < KindNames.Length ? kind : (byte)0, kindName, (CookieEffect)p1, idx == WinterBoots.Idx, kind == WinterBoots.KindRod); }
                if (idx == WinterBoots.Idx) WinterBoots.OnOpened(pid);
                ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {p.Data?.PlayerName} ate {kindName}: {(CookieEffect)p1} bounced off the Hot Chocolate.");
                return;
            }
            CookieEffect shown = fx;
            CookieEffect real = fx;
            byte param = p1;
            if (IsStandIn(fx)) { real = (CookieEffect)p1; param = p2; }
            string extra = null;

            if (real == CookieEffect.Regurgitate) {
                bool undone = false;
                if (lastCookie.TryGetValue(pid, out var last) && last != null && List(pid).Contains(last)) {
                    End(last, "regurgitated");
                    undone = true;
                }
                lastCookie.Remove(pid);
                extra = undone ? null : (De() ? "Da war nichts, was wieder hochkommen konnte." : "There was nothing to bring back up.");
            } else {
                var a = Start(p, real, imp, param, ref extra);
                lastCookie[pid] = a;     // null for one-shot effects: nothing left to undo
            }
            if (local) {
                if (idx == WinterBoots.Idx) CookieFx.ShowBootCard(kind == WinterBoots.KindRod, kindName, real, imp, param);
                else {
                    CookieFx.Munch();
                    CookieFx.ShowPopup(kind < KindNames.Length ? kind : (byte)0, kindName, shown, real, imp, param, extra);
                }
            }
            if (idx == WinterBoots.Idx) WinterBoots.OnOpened(pid);       // the boot stands empty for everybody
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {p.Data?.PlayerName} ate {kindName}: {shown}{(shown != real ? " as " + real : "")}{(imp ? " (impostor)" : "")}.");
        }

        internal static List<ActiveCookie> List(byte pid) {
            if (!active.TryGetValue(pid, out var l)) { l = new List<ActiveCookie>(); active[pid] = l; }
            return l;
        }

        internal static float Seconds(CookieEffect fx) {
            switch (fx) {
                case CookieEffect.SugarRush: return 5f;
                case CookieEffect.GuidingMint: return 20f;
                case CookieEffect.EchoDrop: return 10f;
                case CookieEffect.Fruitcake: return 30f;
                case CookieEffect.FogFudge: return 60f;
                case CookieEffect.Hiccups: return 60f;
                case CookieEffect.LightsOut: return 10f;
                case CookieEffect.Earmuffs: return 60f;
                case CookieEffect.Jinkies: return 20f;
                case CookieEffect.Butterfingers: return 30f;
                case CookieEffect.Glowing: return 60f;
                case CookieEffect.CrowCompany: return 30f;
                case CookieEffect.Nausea: return 20f;
                case CookieEffect.NothingQ: return 12f;
                case CookieEffect.SwapSweet: return 30f;
                case CookieEffect.ReindeerCompass: return 15f;
                case CookieEffect.PeekAPop: return 5f;
                case CookieEffect.FizzPop: return 15f;
                case CookieEffect.BrainFreeze: return 3f;
                case CookieEffect.ReverseGummy: return 10f;
                case CookieEffect.WrapperTrail: return 30f;
                case CookieEffect.SugarCrash: return 40f;
                case CookieEffect.GhostlyGum: return 20f;
                case CookieEffect.FrostBreath: return 20f;
                case CookieEffect.ThinIce: return 40f;
                case CookieEffect.Avalanche: return 30f;
                case CookieEffect.DoubleDip: case CookieEffect.TattletaleTaffy: return float.MaxValue;   // until the next meeting is over
                default: return 0f;
            }
        }

        internal static bool IsRound(CookieEffect fx) =>
            fx == CookieEffect.IronTaffy || fx == CookieEffect.CinnamonStick || fx == CookieEffect.NightOwl || fx == CookieEffect.Gobstopper
            || fx == CookieEffect.StaleStollen || fx == CookieEffect.Brittle || fx == CookieEffect.ShrinkSherbet || fx == CookieEffect.BigBite
            || fx == CookieEffect.StickyToffee || fx == CookieEffect.VentMint || fx == CookieEffect.HomingHumbug
            || fx == CookieEffect.SnowmanDisguise || fx == CookieEffect.SnowballPocket || fx == CookieEffect.HotChocolate || fx == CookieEffect.FrozenPole;

        /// <summary>Lives through the next meeting and ends when it is over (the vote, the meeting report).</summary>
        internal static bool IsMeetingBound(CookieEffect fx) => fx == CookieEffect.DoubleDip || fx == CookieEffect.TattletaleTaffy;

        private static ActiveCookie Start(PlayerControl p, CookieEffect fx, bool imp, byte param, ref string extra) {
            bool local = p == PlayerControl.LocalPlayer;
            // one-shot effects
            switch (fx) {
                case CookieEffect.ShortcutCaramel:
                    if (local) { if (imp) KillTimerDelta(-2.5f); else extra = CompleteRandomTask(); }
                    return null;
                case CookieEffect.PrizeInside:
                    if (local && !imp) extra = RandomTaskStep();
                    return null;
                case CookieEffect.ExtraChore:
                    if (local && imp) KillTimerDelta(2.5f);
                    return null;
                case CookieEffect.LuckyLolly:
                    try { p.RemainingEmergencies++; } catch { }
                    return null;
                case CookieEffect.NaughtyList:          // the host sends the Krampus (HostSideEffects)
                    return null;
            }
            // the same effect again just refreshes the running one
            var list = List(p.PlayerId);
            var a = list.FirstOrDefault(x => x.Fx == fx);
            if (a == null) {
                a = new ActiveCookie { Owner = p.PlayerId, Fx = fx, Imp = imp, P1 = param, Started = Time.time };
                list.Add(a);
                OnBegin(p, a, ref extra);
            } else {
                a.Used = false;
                a.Imp = imp;
                if (fx == CookieEffect.SwapSweet && param != a.P1) { a.P1 = param; OnBegin(p, a, ref extra); }
            }
            a.Round = IsRound(fx);
            a.Left = Seconds(fx);
            a.Meetings = MeetingsFor();
            CookieWinter.OnStart(p, a);
            if (fx == CookieEffect.GuidingMint && local && !CookieFx.AnyBody()) {
                extra = De() ? "Hier gibt es nichts zu finden." : "There is nothing to find.";
                list.Remove(a);
                return null;
            }
            return a;
        }

        private static void OnBegin(PlayerControl p, ActiveCookie a, ref string extra) {
            switch (a.Fx) {
                case CookieEffect.Gobstopper:
                    try { a.Saved = p.RemainingEmergencies; p.RemainingEmergencies = 0; } catch { }
                    break;
                case CookieEffect.SwapSweet: {
                    var t = Helpers.playerById(a.P1);
                    if (t != null && t.Data != null) {
                        var o = t.Data.DefaultOutfit;
                        try { p.setLook(o.PlayerName, o.ColorId, o.HatId, o.VisorId, o.SkinId, o.PetId); } catch { }
                    } else extra = De() ? "Niemand da, mit dem du tauschen könntest." : "Nobody around to swap with.";
                    break;
                }
                case CookieEffect.Hiccups:
                    a.Next = Time.time + 1.2f;
                    break;
                default:
                    CookiePlus.OnBegin(p, a, ref extra);
                    break;
            }
        }

        /// <summary>Ends an effect on this client (every client calls it for the same reasons).</summary>
        internal static void End(ActiveCookie a, string why) {
            if (a == null) return;
            if (active.TryGetValue(a.Owner, out var l)) l.Remove(a);
            var p = Helpers.playerById(a.Owner);
            try {
                switch (a.Fx) {
                    case CookieEffect.Gobstopper:
                        if (p != null && a.Saved >= 0) p.RemainingEmergencies = Math.Max(p.RemainingEmergencies, a.Saved);
                        break;
                    case CookieEffect.SwapSweet:
                        if (p != null && !TorLookActive(p)) p.setDefaultLook();
                        break;
                    case CookieEffect.ShrinkSherbet:
                    case CookieEffect.BigBite:
                        if (p != null && SizeFactor(p.PlayerId) == 1f) RestoreSize(p);
                        break;
                }
            } catch { }
            CookiePlus.OnEnd(p, a);
            CookieWinter.OnEnd(p, a);
            CookieFx.OnEnd(a);
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {a.Fx} of player {a.Owner} ended ({why}).");
        }

        private static void EndAll(byte pid, string why) {
            if (!active.TryGetValue(pid, out var l)) return;
            foreach (var a in l.ToList()) End(a, why);
        }

        /// <summary>Starts an effect on a player on this client without a cookie and a card (the winter effects' freeze).
        /// Every client has to call it for the same reason.</summary>
        internal static ActiveCookie Give(PlayerControl p, CookieEffect fx, float seconds) {
            if (p == null) return null;
            string extra = null;
            var a = Start(p, fx, IsImp(p), byte.MaxValue, ref extra);
            if (a != null && seconds > 0f) a.Left = seconds;
            return a;
        }

        internal static bool Has(byte pid, CookieEffect fx) => Get(pid, fx) != null;
        internal static ActiveCookie Get(byte pid, CookieEffect fx) {
            if (active.Count == 0 || !active.TryGetValue(pid, out var l)) return null;
            foreach (var a in l) if (a.Fx == fx && !a.Used) return a;
            return null;
        }

        // ---- one-shot helpers (eater's own client) ----
        private static string CompleteRandomTask() {
            var me = PlayerControl.LocalPlayer;
            var open = OpenTasks(me);
            if (open.Count == 0) return De() ? "Du hattest keine offene Aufgabe mehr." : "You had no open task left.";
            var t = open[rnd.Next(open.Count)];
            try { me.RpcCompleteTask(t.Id); } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} complete task: {e.Message}"); }
            return TaskName(t);
        }

        private static string RandomTaskStep() {
            var me = PlayerControl.LocalPlayer;
            var open = OpenTasks(me);
            if (open.Count == 0) return De() ? "Du hattest keine offene Aufgabe mehr." : "You had no open task left.";
            var t = open[rnd.Next(open.Count)];
            try { t.NextStep(); } catch (Exception e) { ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} task step: {e.Message}"); }
            return TaskName(t);
        }

        private static string TaskName(PlayerTask t) {
            try {
                string n = DestroyableSingleton<TranslationController>.Instance.GetString(t.TaskType);
                return "(" + n + ")";
            } catch { return null; }
        }

        internal static List<NormalPlayerTask> OpenTasks(PlayerControl me) {
            var res = new List<NormalPlayerTask>();
            if (me == null || me.myTasks == null) return res;
            foreach (var t in me.myTasks) {
                if (t == null || t.IsComplete) continue;
                var n = t.TryCast<NormalPlayerTask>();
                if (n == null) continue;
                try { if (PlayerTask.TaskIsEmergency(t)) continue; } catch { }
                res.Add(n);
            }
            return res;
        }

        private static float pendingKillDelta;
        private static void KillTimerDelta(float d) {
            var lp = PlayerControl.LocalPlayer;
            if (lp == null) return;
            if (d > 0f || lp.killTimer > 0.05f) ApplyKillDelta(d);
            else pendingKillDelta += d;          // ready right now: the next cooldown gets the cut
        }

        private static void ApplyKillDelta(float d) {
            var lp = PlayerControl.LocalPlayer;
            try {
                float max = GameOptionsManager.Instance.currentNormalGameOptions.KillCooldown;
                lp.killTimer = Mathf.Max(0f, lp.killTimer + d);
                if (HudManager.InstanceExists) HudManager.Instance.KillButton.SetCoolDown(lp.killTimer, Mathf.Max(max, lp.killTimer));
                ColdCasePlugin.Logger?.LogInfo(FormattableString.Invariant($"{LogPrefix} kill cooldown {d:+0.0;-0.0} s -> {lp.killTimer:F1} s"));
            } catch { }
        }

        // ================================================================ queries for the patches
        internal static float SpeedMult(byte pid) {
            if (!active.TryGetValue(pid, out var l) || l.Count == 0) return CookiePlus.StuckMult(pid) * CookieWinter.SlowMult(pid);
            float m = 1f;
            foreach (var a in l) {
                switch (a.Fx) {
                    case CookieEffect.Avalanche: if (CookieWinter.AvalancheSlow(a)) m *= 0.6f; break;
                    case CookieEffect.SugarRush: m *= 1.4f; break;
                    case CookieEffect.CinnamonStick: m *= 1.08f; break;
                    case CookieEffect.Fruitcake: m *= 0.7f; break;
                    case CookieEffect.StaleStollen: m *= 0.9f; break;
                    case CookieEffect.Brittle: m *= 1.15f; break;
                    case CookieEffect.Nausea: m *= 1.2f; break;
                    case CookieEffect.ShrinkSherbet: m *= 1.05f; break;
                    case CookieEffect.BigBite: m *= 0.95f; break;
                    case CookieEffect.BrainFreeze: m = 0f; break;
                    case CookieEffect.SugarCrash: m *= a.Left > 20f ? 1.3f : 0.7f; break;
                }
            }
            return m * CookiePlus.StuckMult(pid) * CookieWinter.SlowMult(pid);
        }

        internal static float VisionMult(byte pid, out bool lightsOut) {
            lightsOut = false;
            if (!active.TryGetValue(pid, out var l) || l.Count == 0) return 1f;
            float m = 1f;
            foreach (var a in l) {
                switch (a.Fx) {
                    case CookieEffect.NightOwl: m *= 1.2f; break;
                    case CookieEffect.FogFudge: m *= 0.75f; break;
                    case CookieEffect.Brittle: m *= 0.8f; break;
                    case CookieEffect.LightsOut: lightsOut = true; break;
                    case CookieEffect.NothingQ: if (a.P1 == 1) m *= 0.4f; break;     // the fake lights sabotage
                }
            }
            return m;
        }

        internal static float SizeFactor(byte pid) {
            if (!active.TryGetValue(pid, out var l) || l.Count == 0) return 1f;
            float m = 1f;
            foreach (var a in l) {
                if (a.Fx == CookieEffect.ShrinkSherbet) m *= 0.78f;
                else if (a.Fx == CookieEffect.BigBite) m *= 1.25f;
            }
            return m;
        }

        // Which cookie shield (if any) stops this kill. Iron Taffy (crew) and Hard Cookie stop any kill, the impostor's
        // Iron Taffy only a Sheriff shot.
        internal static ActiveCookie ShieldFor(PlayerControl killer, PlayerControl target) {
            if (target == null || !active.TryGetValue(target.PlayerId, out var l)) return null;
            bool sheriff = false;
            try { sheriff = killer != null && Sheriff.sheriff != null && killer.PlayerId == Sheriff.sheriff.PlayerId; } catch { }
            foreach (var a in l) {
                if (a.Used) continue;
                if (a.Fx == CookieEffect.StaleStollen) return a;
                if (a.Fx == CookieEffect.IronTaffy && (!a.Imp || sheriff)) return a;
            }
            return null;
        }

        internal static bool KillBlocked(PlayerControl killer) {
            if (killer == null) return false;
            var a = Get(killer.PlayerId, CookieEffect.Butterfingers);
            return a != null && a.Imp;
        }

        /// <summary>A shield took the kill: tell everyone (the killer's client calls this).</summary>
        internal static void UseShield(PlayerControl killer, PlayerControl target, ActiveCookie a) {
            a.Used = true;
            byte tid = target.PlayerId, fx = (byte)a.Fx;
            Send(SubShield, w => { w.Write(tid); w.Write(fx); });
            ApplyShieldUsed(tid, a.Fx, true);
            try { target.ShowFailedMurder(); } catch { }
        }

        private static void ApplyShieldUsed(byte target, CookieEffect fx, bool fromHere) {
            var a = active.TryGetValue(target, out var l) ? CookieFx.FirstFx(l, fx) : null;
            if (a == null) return;
            a.Used = true;
            if (fx == CookieEffect.IronTaffy) End(a, "shield used");          // Hard Cookie keeps its speed malus for the round
            var lp = PlayerControl.LocalPlayer;
            if (lp != null && lp.PlayerId == target) CookieFx.ShieldFlash(fx);
            if (!fromHere) { try { Helpers.playerById(target)?.ShowFailedMurder(); } catch { } }
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} {fx} of player {target} stopped a kill.");
        }

        private static bool TorLookActive(PlayerControl p) {
            try {
                if (Camouflager.camouflageTimer > 0f || Helpers.MushroomSabotageActive()) return true;
                if (Morphling.morphTimer > 0f && Morphling.morphling == p) return true;
            } catch { }
            return false;
        }

        private static void RestoreSize(PlayerControl p) {
            try {
                p.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                var col = p.Collider.CastFast<CircleCollider2D>();
                if (col != null) col.radius = Mini.defaultColliderRadius;
            } catch { }
        }

        // ================================================================ tick (every frame, every client)
        internal static void Tick() {
            try {
                CookieSettings.Tick();
                CookieMenu.Tick();
                if (ColdCaseFrame.Stamp % 300 == 0) WinterDeathCause.Ensure();
                WinterCookiesDiag.Tick();
                if (!ColdCaseFrame.InRound) {
                    if (cookies.Count > 0 || active.Count > 0 || CookieCabinets.Any || CookiePlus.Any) FullReset();
                    return;
                }
                if (!Running()) { if (cookies.Count > 0 || active.Count > 0 || CookieCabinets.Any || CookiePlus.Any) FullReset(); return; }
                if (ColdCaseFrame.Meeting) {
                    wasMeeting = true;
                    CookieFx.Tick(true);
                    CookiePlus.Tick(true);
                    CookieWinter.Tick(true);
                    return;
                }
                if (wasMeeting) {
                    wasMeeting = false;
                    foreach (var kv in active.ToList())
                        foreach (var a in kv.Value.ToList()) if (IsMeetingBound(a.Fx)) End(a, "meeting over");
                    CookiePlus.OnMeetingEnd();
                    if (AmHost()) HostSpawn();
                }
                float dt = ColdCaseFrame.Dt;
                bool died = false, over = false;
                foreach (var kv in active) {
                    if (kv.Value.Count == 0) continue;
                    if (!ColdCaseFrame.Find(kv.Key).Alive) { died = true; continue; }
                    foreach (var a in kv.Value) {
                        if (a.Round) continue;
                        a.Left -= dt;
                        if (a.Left <= 0f) over = true;
                    }
                }
                // ending an effect changes the lists: only then walk over copies
                if (died) foreach (var kv in active.ToList()) if (kv.Value.Count > 0 && !ColdCaseFrame.Find(kv.Key).Alive) EndAll(kv.Key, "eater died");
                if (over) foreach (var kv in active.ToList()) foreach (var a in kv.Value.ToList()) if (!a.Round && a.Left <= 0f) End(a, "time up");
                if (pendingKillDelta != 0f) {
                    var lp = PlayerControl.LocalPlayer;
                    if (Live(lp) && lp.killTimer > 0.05f) { ApplyKillDelta(pendingKillDelta); pendingKillDelta = 0f; }
                }
                RecompleteTick();
                CookieFx.Tick(false);
                CookiePlus.Tick(false);
                CookieWinter.Tick(false);
                CookieUse.Tick();
            } catch (Exception e) {
                if (!tickErrorLogged) { tickErrorLogged = true; ColdCasePlugin.Logger?.LogError($"{LogPrefix} tick failed (logged once): {e}"); }
            }
        }
        private static bool tickErrorLogged;

        /// <summary>Meeting start: timed effects end, whole-round effects count one meeting down, the cookies go.</summary>
        internal static void OnMeetingStart() {
            CookiePlus.OnMeetingStart();
            foreach (var kv in active.ToList())
                foreach (var a in kv.Value.ToList()) {
                    if (IsMeetingBound(a.Fx)) continue;          // ends when the meeting is over
                    if (!a.Round) { End(a, "meeting"); continue; }
                    a.Meetings--;
                    if (a.Meetings <= 0) End(a, "meetings over");
                }
            cookies.Clear();
            CookieCabinets.CancelSearch();
            CookieFx.RebuildCookies();
        }

        internal static void FullReset() {
            foreach (var kv in active.ToList()) EndAll(kv.Key, "reset");
            active.Clear();
            lastCookie.Clear();
            poisoned.Clear();
            cookies.Clear();
            seed = 0;
            phase = 0;
            mappedKey = long.MinValue;
            wasMeeting = false;
            pendingKillDelta = 0f;
            recompleteIds.Clear();
            CookieFx.Clear();
            CookiePlus.Clear();
            CookieWinter.Clear();
            CookieCabinets.Clear();
            CookieUse.Release();
        }

        private static void Scale(Rigidbody2D body, float m) {
            var v = body.velocity;
            body.velocity = Fast.V2(v.x * m, v.y * m);
        }

        // ================================================================ patches
        [HarmonyPatch(typeof(RPCProcedure), nameof(RPCProcedure.resetVariables))]
        static class ResetPatch {
            static bool Prepare() { Boot(); return true; }
            public static void Postfix() {
                try { FullReset(); } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} round reset failed: {e}"); }
            }
        }

        [HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
        static class LobbyResetPatch {
            public static void Postfix() { try { FullReset(); } catch { } }
        }

        [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.OnDestroy))]
        static class IntroEndPatch {
            [HarmonyPriority(Priority.Low)]
            public static void Postfix() {
                try {
                    if (AmHost() && On()) HostSpawn();
                } catch (Exception e) { ColdCasePlugin.Logger?.LogError($"{LogPrefix} intro spawn failed: {e}"); }
            }
        }

        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
        static class MeetingStartPatch {
            public static void Postfix() { try { if (Running()) OnMeetingStart(); } catch { } }
        }

        // ---- speed: velocity multiply on the owner and on the remote prediction (the Giant pattern) ----
        [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.FixedUpdate))]
        static class SpeedOwnerPatch {
            public static void Postfix(PlayerPhysics __instance) {
                try {
                    if (active.Count == 0 && !CookiePlus.AnyStuck && !CookieWinter.AnySlow && !WinterCookiesDiag.On) return;
                    if (!__instance.AmOwner) return;
                    var me = __instance.myPlayer;
                    if (!Live(me)) return;
                    var data = me.Data;
                    if (!Live(data)) return;
                    WinterCookiesDiag.DriveWalk(__instance);
                    byte pid = me.PlayerId;
                    float m = SpeedMult(pid);
                    if (Has(pid, CookieEffect.ReverseGummy)) m = -m;            // the owner's input only
                    if (Mathf.Abs(m - 1f) < 0.0001f || data.IsDead || !me.CanMove) return;
                    Scale(__instance.body, m);
                } catch { }
            }
        }

        [HarmonyPatch(typeof(CustomNetworkTransform), nameof(CustomNetworkTransform.FixedUpdate))]
        static class SpeedRemotePatch {
            public static void Postfix(CustomNetworkTransform __instance) {
                try {
                    if (active.Count == 0 && !CookiePlus.AnyStuck && !CookieWinter.AnySlow) return;
                    var p = __instance.myPlayer;
                    if (!Live(p)) return;
                    float m = SpeedMult(p.PlayerId);
                    if (Mathf.Abs(m - 1f) < 0.0001f || __instance.AmOwner) return;
                    var data = p.Data;
                    if (!Live(data) || data.IsDead) return;
                    Scale(__instance.body, m);
                } catch { }
            }
        }

        // ---- vision: multiplicative, after UC's pipeline ----
        [HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CalculateLightRadius))]
        static class VisionPatch {
            [HarmonyPriority(Priority.LowerThanNormal)]
            public static void Postfix(ref float __result, ShipStatus __instance, [HarmonyArgument(0)] NetworkedPlayerInfo p) {
                try {
                    if (active.Count == 0 || p == null || p.IsDead || __instance == null) return;
                    float m = VisionMult(p.PlayerId, out bool dark);
                    if (m != 1f) __result *= m;
                    if (dark) __result = Mathf.Min(__result, __instance.MinLightRadius * 0.6f);
                } catch { }
            }
        }

        // ---- size: after TOR's per-frame size reset and the Giant ----
        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixedUpdate))]
        static class SizePatch {
            [HarmonyPriority(Priority.Last)]
            public static void Postfix(PlayerControl __instance) {
                try {
                    if (active.Count == 0 || !Live(__instance)) return;
                    float f = SizeFactor(__instance.PlayerId);
                    if (f == 1f) return;
                    if (Camouflager.camouflageTimer > 0f || Helpers.MushroomSabotageActive()) return;
                    if (Mini.mini != null && Mini.mini.PlayerId == __instance.PlayerId) return;
                    float scale = 0.7f * f;
                    __instance.transform.localScale = Fast.V3(scale, scale, 1f);
                    var col = __instance.Collider.CastFast<CircleCollider2D>();
                    if (col != null) col.radius = Mini.defaultColliderRadius * 0.7f / scale;   // the body keeps its vanilla footprint
                } catch { }
            }
        }

        // ---- shields + Butterfingers on the kill check (the Medic's choke point) ----
        [HarmonyPatch(typeof(Helpers), nameof(Helpers.checkMuderAttempt))]
        static class KillCheckPatch {
            public static void Postfix([HarmonyArgument(0)] PlayerControl killer, [HarmonyArgument(1)] PlayerControl target, ref MurderAttemptResult __result) {
                try {
                    if (active.Count == 0 || __result != MurderAttemptResult.PerformKill) return;
                    // the Bomber probes checkMuderAttempt(bomber, bomber) before planting: not a kill (audit M-6)
                    if (killer != null && target != null && killer.PlayerId == target.PlayerId) return;
                    if (KillBlocked(killer)) { __result = MurderAttemptResult.SuppressKill; return; }
                    var a = ShieldFor(killer, target);
                    if (a == null) return;
                    UseShield(killer, target, a);
                    __result = MurderAttemptResult.BlankKill;     // the kill cooldown resets, like a blank
                } catch { }
            }
        }

        // Fallback on the Il2Cpp kill button (tiering can drop the managed detour above, see Copycat).
        [HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
        static class KillButtonPatch {
            [HarmonyPriority(Priority.First)]
            public static void Prefix(KillButton __instance) {
                try {
                    if (active.Count == 0 || __instance == null) return;
                    // a click TOR throws away anyway (handcuffs, cannot move) costs no shield (D03, 2026-12-26)
                    if (!KillGate.ClickCounts(__instance)) return;
                    var lp = PlayerControl.LocalPlayer;
                    var target = __instance.currentTarget;
                    if (KillBlocked(lp)) { __instance.currentTarget = null; return; }
                    var a = ShieldFor(lp, target);
                    if (a == null) return;
                    // the postfix above comes after TOR's own answer: while it is alive this fallback has nothing to do
                    TorKillCheckGuard.Ensure("the cookie shields (kill button)", false);
                    if (TorKillCheckGuard.Alive() != false) return;
                    // Medic, first kill shield, blank ...: TOR stops this kill itself and tells whom it has to
                    if (KillGate.TorStopsKill(lp, target)) return;
                    UseShield(lp, target, a);
                    __instance.currentTarget = null;
                    lp.SetKillTimer(GameOptionsManager.Instance.currentNormalGameOptions.KillCooldown);
                } catch { }
            }
        }

        // ---- Butterfingers: no tasks (crew), no vents (impostor). Postfixes: TOR's prefixes on both would win otherwise ----
        [HarmonyPatch(typeof(Console), nameof(Console.CanUse))]
        static class ConsolePatch {
            public static void Postfix(Console __instance, [HarmonyArgument(0)] NetworkedPlayerInfo pc, ref bool canUse, ref bool couldUse, ref float __result) {
                try {
                    if (active.Count == 0 || pc == null || pc.Object == null || !couldUse) return;
                    var a = Get(pc.PlayerId, CookieEffect.Butterfingers);
                    if (a == null || a.Imp) return;
                    var task = __instance.FindTask(pc.Object);
                    if (task == null || task.TryCast<NormalPlayerTask>() == null) return;      // sabotage fixes stay open
                    canUse = couldUse = false;
                    __result = float.MaxValue;
                } catch { }
            }
        }

        [HarmonyPatch(typeof(Vent), nameof(Vent.CanUse))]
        static class VentPatch {
            public static void Postfix([HarmonyArgument(0)] NetworkedPlayerInfo pc, ref bool canUse, ref bool couldUse, ref float __result) {
                try {
                    if (active.Count == 0 || pc == null || pc.Object == null || pc.Object.inVent) return;    // never lock anyone in
                    var a = Get(pc.PlayerId, CookieEffect.Butterfingers);
                    if (a == null || !a.Imp) return;
                    canUse = couldUse = false;
                    __result = float.MaxValue;
                } catch { }
            }
        }

        // The fake sabotage line in the task list (Nothing?): TOR deletes foreign ImportantTextTasks every frame,
        // so the line goes into the text instead.
        [HarmonyPatch(typeof(TaskPanelBehaviour), nameof(TaskPanelBehaviour.SetTaskText))]
        static class TaskTextPatch {
            public static void Prefix([HarmonyArgument(0)] ref string str) {
                try {
                    string line = CookieFx.FakeTaskLine();
                    if (!string.IsNullOrEmpty(line)) str = line + "\n" + str;
                } catch { }
            }
        }

        // ---- self test hooks ----
        internal static void DiagEat(CookieEffect fx) => HostEat(PlayerControl.LocalPlayer, phase, byte.MaxValue, fx);
        internal static void DiagEatAs(PlayerControl p, CookieEffect fx) => HostEat(p, phase, byte.MaxValue, fx);
        internal static void DiagMeeting() { OnMeetingStart(); wasMeeting = true; }
        internal static string DiagState() => string.Join("; ", active.Where(kv => kv.Value.Count > 0).Select(kv =>
            $"{kv.Key}: " + string.Join(",", kv.Value.Select(a => a.Round ? $"{a.Fx}({a.Meetings}m{(a.Used ? " used" : "")})" : FormattableString.Invariant($"{a.Fx}({a.Left:F0}s)")))));
    }
}
