// TorKillCheckGuard.cs - wacht ueber die Umleitung auf TORs Helpers.checkMuderAttempt.
//
// Tiered Compilation uebersetzt verwaltete TOR-Methoden im Hintergrund neu; die Harmony-Umleitung zeigt danach ins Leere und
// alle Postfixe auf der Methode laufen still nicht mehr (gemessen am 11.12.2026 mit zwei Clients: mit Tiering faellt sie bei
// jedem Lobby-Beitritt aus, _rework/winter/berichte/GT.md). An dieser Pruefstelle haengen der Gondel-Schutz
// (GlacierGondolaKillCheckPatch) und Perchtas Schild (WinterSummonSetup.ShieldCheckPatch).
//
// Ein neues Patch() auf die Methode baut den Wrapper neu und setzt die Umleitung wieder. Das ist ein Eingriff auf dem
// Hauptthread, darum nur bei Bedarf: erst eine Probe (Kanarien-Postfix, Aufruf ohne Taeter, TOR bricht dann sofort mit
// SuppressKill ab), und nur wenn sie den Ausfall zeigt, wird neu gesetzt. Ein Fehlschlag wird nach 2 s wiederholt,
// nach fuenf Fehlschlaegen nur noch einmal je Minute.
//
// Alte Umleitung: Beim Neusetzen schreibt MonoMod zuerst die gesicherten Originalbytes an die Adresse der alten Umleitung
// zurueck. Die Laufzeit kann diesen Speicher inzwischen freigegeben haben (gemessen am 11.12.2026: Win32-Fehler 487 in
// NativeDetour.Undo, bis dahin als "IL Compile Error (unknown location)" sichtbar), oder er gehoert laengst etwas anderem.
// Darum vorher nachsehen (ReleaseStale): steht dort nicht mehr unser Sprung, gilt die alte Umleitung als erledigt und
// MonoMod schreibt nichts zurueck.

using System;
using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using MonoMod.RuntimeDetour;
using TheOtherRoles;
using UnityEngine;

namespace UnknownsColdCase;

/// <summary>Zaehlt jeden Lauf des Wrappers. Zuerst in der Kette, damit ein werfender Postfix eines anderen Mods ihn nicht verdeckt.</summary>
[HarmonyPatch(typeof(Helpers), nameof(Helpers.checkMuderAttempt))]
internal static class TorKillCheckCanary
{
    internal static int Seen;

    [HarmonyPriority(Priority.First)]
    public static void Postfix() => Seen++;
}

internal static class TorKillCheckGuard
{
    private const string LogPrefix = "[ColdCase/KillCheck]";

    private static Harmony _heal;
    private static MethodInfo _target;
    private static float _retryAt = -999f, _probeAt = -999f;
    private static int _fails;

    /// <summary>Wie oft die Umleitung in dieser Sitzung neu gesetzt wurde.</summary>
    internal static int Heals { get; private set; }

    /// <summary>Lebt die Umleitung? true ja, false nein, null kein Urteil (kein Spieler, oder TOR wirft schon vor den Postfixen,
    /// etwa in der Lobby). Geprobt wird direkt und per Reflection; nur wenn beide Wege den Wrapper erreichen, gilt sie als lebendig.</summary>
    internal static bool? Alive()
    {
        var lp = PlayerControl.LocalPlayer;
        if (lp == null) return null;
        _target ??= AccessTools.Method(typeof(Helpers), nameof(Helpers.checkMuderAttempt));
        if (_target == null) return null;
        bool threw = false;
        int c0 = TorKillCheckCanary.Seen;
        try { Helpers.checkMuderAttempt(null, lp); } catch { threw = true; }
        int c1 = TorKillCheckCanary.Seen;
        try { _target.Invoke(null, new object[] { null, lp, false, false, false, false }); } catch { threw = true; }
        int c2 = TorKillCheckCanary.Seen;
        if (c1 != c0 && c2 != c1) return true;
        return threw ? null : false;
    }

    /// <summary>Die Umleitung neu setzen, falls die Probe den Ausfall zeigt. always: auch ohne Urteil neu setzen (Kartenbau).
    /// Rueckgabe: true, wenn neu gesetzt wurde.</summary>
    internal static bool Ensure(string who, bool always)
    {
        try
        {
            float now = Time.realtimeSinceStartup;
            if (now < _retryAt) return false;
            bool? alive = Alive();
            if (alive == true || (alive == null && !always)) return false;
            if (_target == null) return false;
            string stale = ReleaseStale(_target);
            try
            {
                _heal ??= new Harmony("unknowns.coldcase.killcheck.heal");
                _heal.Patch(_target);        // ohne eigenen Patch: baut nur den Wrapper neu und setzt die Umleitung
            }
            catch (Exception e)
            {
                _fails++;
                _retryAt = now + (_fails >= 5 ? 60f : 2f);
                ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} refresh for {who} failed (attempt {_fails}): {e}");
                return false;
            }
            Heals++;
            bool? after = Alive();
            if (after == false) { _fails++; _retryAt = now + (_fails >= 5 ? 60f : 2f); }   // hilft nicht: nicht jede Probe neu bauen
            else _fails = 0;
            ColdCasePlugin.Logger?.LogInfo($"{LogPrefix} detour on checkMuderAttempt was {(alive == false ? "dropped" : "unknown")}, " +
                $"set again for {who} (#{Heals}), now {(after == true ? "alive" : after == false ? "still dropped" : "unknown")}; old detour: {stale}");
            return true;
        }
        catch (Exception e)
        {
            ColdCasePlugin.Logger?.LogWarning($"{LogPrefix} check for {who} failed: {e}");
            return false;
        }
    }

    /// <summary>Solange der Schutz gebraucht wird (Fahrgast in der Gondel, Schild steht): hoechstens alle 10 s proben.
    /// Haeufiger nicht, jede Probe ist ein Aufruf der Methode und zaehlt fuer das Tiering mit.</summary>
    internal static bool Watch(string who)
    {
        float now = Time.realtimeSinceStartup;
        if (now - _probeAt < 10f) return false;
        _probeAt = now;
        return Ensure(who, false);
    }

    // ------------------------------------------------------------------ alte Umleitung vor dem Neusetzen pruefen

    [StructLayout(LayoutKind.Sequential)]
    private struct MemInfo
    {
        public IntPtr BaseAddress, AllocationBase;
        public uint AllocationProtect;
        public IntPtr RegionSize;
        public uint State, Protect, Type;
    }

    [DllImport("kernel32.dll")]
    private static extern UIntPtr VirtualQuery(IntPtr address, out MemInfo info, UIntPtr length);

    private const uint MemCommit = 0x1000, PageNoAccess = 0x01, PageGuard = 0x100;

    /// <summary>0 unser Sprung steht noch dort, 1 Speicher freigegeben oder gesperrt, 2 dort stehen fremde Bytes,
    /// 3 dort stehen schon die Originalbytes.</summary>
    private static int Inspect(IntPtr at, IntPtr to, int size, IntPtr backup, out string seen)
    {
        seen = "";
        if (at == IntPtr.Zero || size <= 0 || size > 32) return 1;
        if (VirtualQuery(at, out MemInfo mi, (UIntPtr)(uint)Marshal.SizeOf<MemInfo>()) == UIntPtr.Zero) return 1;
        if (mi.State != MemCommit || (mi.Protect & (PageNoAccess | PageGuard)) != 0 || mi.Protect == 0) return 1;
        long room = mi.BaseAddress.ToInt64() + mi.RegionSize.ToInt64() - at.ToInt64();
        if (room < size) return 1;
        var b = new byte[size];
        Marshal.Copy(at, b, 0, size);
        seen = $"at 0x{at.ToInt64():X} now {BitConverter.ToString(b)}, jump would go to 0x{to.ToInt64():X}";
        long src = at.ToInt64(), dst = to.ToInt64();
        if (size >= 5 && b[0] == 0xE9 && src + 5 + BitConverter.ToInt32(b, 1) == dst) return 0;                     // jmp rel32
        if (size >= 6 && b[0] == 0x68 && b[5] == 0xC3 && BitConverter.ToUInt32(b, 1) == (uint)dst) return 0;          // push imm32, ret
        if (size >= 14 && b[0] == 0xFF && b[1] == 0x25 && BitConverter.ToInt32(b, 2) == 0 && BitConverter.ToInt64(b, 6) == dst) return 0;   // jmp [rip]
        if (backup != IntPtr.Zero)
        {
            var o = new byte[size];
            Marshal.Copy(backup, o, 0, size);
            seen += $", saved original {BitConverter.ToString(o)}";
            bool same = true;
            for (int i = 0; i < size; i++) if (o[i] != b[i]) { same = false; break; }
            if (same) return 3;
        }
        return 2;
    }

    private static bool Same(MethodBase a, MethodBase b)
    {
        if (ReferenceEquals(a, b)) return true;
        try { return a.Module == b.Module && a.MetadataToken == b.MetadataToken && a.DeclaringType == b.DeclaringType; }
        catch { return false; }
    }

    /// <summary>Alte Umleitungen auf der Methode, an deren Adresse nicht mehr unser Sprung steht, als erledigt markieren:
    /// MonoMod schreibt dann beim Neusetzen nichts dorthin zurueck. Alles andere bleibt, wie MonoMod es vorsieht.
    /// Rueckgabe: kurzer Befund fuers Log.</summary>
    private static string ReleaseStale(MethodBase target)
    {
        try
        {
            const BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var mapF = typeof(Detour).GetField("_DetourMap", BindingFlags.Static | BindingFlags.NonPublic);
            var topF = typeof(Detour).GetField("_TopDetour", inst);
            var backF = typeof(NativeDetour).GetField("_BackupNative", inst);
            var setApplied = typeof(NativeDetour).GetProperty("IsApplied", inst)?.GetSetMethod(true);
            if (mapF == null || topF == null || backF == null || setApplied == null) return "not checked (MonoMod internals differ)";
            if (mapF.GetValue(null) is not IDictionary map) return "not checked (no detour map)";
            int live = 0, freed = 0, foreign = 0, original = 0;
            string seen = "";
            foreach (DictionaryEntry e in map)
            {
                if (e.Key is not MethodBase m || !Same(m, target) || e.Value is not IEnumerable list) continue;
                foreach (object d in list)
                {
                    if (d == null || topF.GetValue(d) is not NativeDetour nd || !nd.IsApplied) continue;
                    var data = nd.Data;
                    int st = Inspect(data.Method, data.Target, (int)data.Size, backF.GetValue(nd) is IntPtr p ? p : IntPtr.Zero, out string what);
                    if (st == 0) { live++; continue; }
                    setApplied.Invoke(nd, new object[] { false });
                    if (what.Length > 0) seen = "; " + what;
                    if (st == 1) freed++; else if (st == 2) foreign++; else original++;
                }
            }
            if (freed + foreign + original == 0) return live > 0 ? "jump still in place, undone the normal way" : "none found";
            return $"left alone ({(freed > 0 ? "memory released" : foreign > 0 ? "other bytes there now" : "original bytes already there")}), nothing written back{seen}";
        }
        catch (Exception e)
        {
            return "not checked (" + e.GetType().Name + ": " + e.Message + ")";
        }
    }
}
