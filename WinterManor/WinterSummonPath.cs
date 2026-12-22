// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummonPath - Wegsuche der Winterwesen (Krampus, Yule Cat) durch Hollowmere im Winter: sie gehen durch Tueren und
// Flure statt durch Waende. Raster 0,25 m ueber die ganze Karte; die Wandringe aus WinterManorData.Walls sperren ihre
// Zellen, dazu ein Rand von einer Zelle, damit niemand an der Wand klebt. Der Host rechnet ein Entfernungsfeld vom Ziel
// aus (Breitensuche, vier Nachbarn) und laeuft darin bergab, so weit es geradeaus geht. Tueren der Karte zaehlen als offen,
// Moebel als begehbar. Ist eine Stelle nicht erreichbar, geht das Wesen geradeaus (wie das alte Krampus-Ereignis).

using UnityEngine;

namespace UnknownsColdCase;

internal static class WinterSummonPath
{
    private const float Cell = 0.25f;
    private static int _w, _h;
    private static float _x0, _y0;
    private static bool[] _block;
    private static int[] _dist, _queue;
    private static int _fieldCell = -1;
    private static float _fieldAt;

    internal static void Ensure()
    {
        if (_block != null) return;
        try
        {
            _x0 = WinterManorData.MinX - 1f; _y0 = WinterManorData.MinY - 1f;
            _w = Mathf.CeilToInt((WinterManorData.MaxX - WinterManorData.MinX + 2f) / Cell);
            _h = Mathf.CeilToInt((WinterManorData.MaxY - WinterManorData.MinY + 2f) / Cell);
            var core = new bool[_w * _h];
            foreach (var ring in WinterManorData.Walls)
            {
                if (ring == null || ring.Length < 2) continue;
                for (int i = 0; i < ring.Length; i++)
                {
                    Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Fast.Dist(a, b) / (Cell * 0.3f)));
                    for (int s = 0; s <= steps; s++)
                    {
                        float k = s / (float)steps;
                        int c = CellOf(Fast.V2(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k));
                        if (c >= 0) core[c] = true;
                    }
                }
            }
            _block = new bool[_w * _h];
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    if (!core[y * _w + x]) continue;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < _w && ny < _h) _block[ny * _w + nx] = true;
                        }
                }
            _dist = new int[_w * _h];
            _queue = new int[_w * _h];
            _fieldCell = -1;
        }
        catch (System.Exception e)
        {
            ColdCasePlugin.Logger?.LogWarning($"[ColdCase/Summon] path grid failed, beings walk straight: {e.Message}");
            _block = null;
        }
    }

    private static int CellOf(Vector2 p)
    {
        int x = Mathf.FloorToInt((p.x - _x0) / Cell), y = Mathf.FloorToInt((p.y - _y0) / Cell);
        if (x < 0 || y < 0 || x >= _w || y >= _h) return -1;
        return y * _w + x;
    }

    private static Vector2 CenterOf(int c) => Fast.V2(_x0 + (c % _w + 0.5f) * Cell, _y0 + (c / _w + 0.5f) * Cell);

    /// <summary>Naechste freie Zelle um c (Spirale bis 2 m), -1 ohne.</summary>
    private static int NearestFree(int c, bool needReach)
    {
        if (c < 0) return -1;
        if (!_block[c] && (!needReach || _dist[c] >= 0)) return c;
        int cx = c % _w, cy = c / _w;
        for (int r = 1; r <= 8; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= _w || ny >= _h) continue;
                    int n = ny * _w + nx;
                    if (!_block[n] && (!needReach || _dist[n] >= 0)) return n;
                }
        return -1;
    }

    private static void Field(int target)
    {
        if (target == _fieldCell && Time.time - _fieldAt < 2f) return;
        _fieldCell = target;
        _fieldAt = Time.time;
        for (int i = 0; i < _dist.Length; i++) _dist[i] = -1;
        int head = 0, tail = 0;
        _dist[target] = 0;
        _queue[tail++] = target;
        while (head < tail)
        {
            int c = _queue[head++];
            int x = c % _w, y = c / _w, d = _dist[c] + 1;
            if (x > 0) Visit(c - 1, d, ref tail);
            if (x < _w - 1) Visit(c + 1, d, ref tail);
            if (y > 0) Visit(c - _w, d, ref tail);
            if (y < _h - 1) Visit(c + _w, d, ref tail);
        }
    }

    private static void Visit(int n, int d, ref int tail)
    {
        if (_block[n] || _dist[n] >= 0) return;
        _dist[n] = d;
        _queue[tail++] = n;
    }

    private static bool Clear(Vector2 a, Vector2 b)
    {
        int steps = Mathf.CeilToInt(Fast.Dist(a, b) / (Cell * 0.2f));
        for (int s = 1; s <= steps; s++)
        {
            float k = s / (float)steps;
            int c = CellOf(Fast.V2(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k));
            if (c < 0 || _block[c]) return false;
        }
        return true;
    }

    /// <summary>Ein Schritt von from Richtung target um hoechstens maxStep, um die Waende herum.</summary>
    internal static Vector2 Step(Vector2 from, Vector2 target, float maxStep)
    {
        var r = StepRaw(from, target, maxStep);
        if (_block == null) return r;
        // Schutz gegen Pendeln: nie aus einer erreichbaren Zelle in eine gesperrte treten (die Sichtpruefung tastet nur ab
        // und kann eine Ecke uebersehen). Stattdessen zur Mitte der naechstbesseren Nachbarzelle: die Linie dorthin bleibt
        // in derselben Zeile oder Spalte, ist also immer frei, und der Abstand zum Ziel sinkt bei jedem solchen Schritt.
        int c = CellOf(from), rc = CellOf(r);
        if (c < 0 || rc < 0 || _dist[c] < 0 || !_block[rc]) return r;
        int n = Lower(c);
        return n >= 0 ? WinterSummon.Toward(from, CenterOf(n), maxStep) : WinterSummon.Toward(from, CenterOf(c), maxStep);
    }

    private static Vector2 StepRaw(Vector2 from, Vector2 target, float maxStep)
    {
        if (_block == null) return WinterSummon.Toward(from, target, maxStep);
        int t = NearestFree(CellOf(target), false);
        if (t < 0) return WinterSummon.Toward(from, target, maxStep);
        Field(t);
        int c = CellOf(from);
        if (c < 0) return WinterSummon.Toward(from, target, maxStep);
        if (_dist[c] < 0)
        {
            int n = NearestFree(c, true);
            return WinterSummon.Toward(from, n >= 0 ? CenterOf(n) : target, maxStep);
        }
        if (_dist[c] <= 1 || Clear(from, target)) return WinterSummon.Toward(from, target, maxStep);
        // bergab im Feld, so weit die gerade Linie frei bleibt
        int cur = c, aim = -1;
        for (int k = 0; k < 14; k++)
        {
            int next = Lower(cur);
            if (next < 0) break;
            cur = next;
            if (Clear(from, CenterOf(cur))) aim = cur;
            else if (aim < 0) return WinterSummon.Toward(from, CenterOf(c), maxStep);   // erst in die Zellmitte: sonst schneidet
            else break;                                                                  // die Linie eine gesperrte Ecke (Pendeln)
            if (_dist[cur] == 0) break;
        }
        return WinterSummon.Toward(from, aim >= 0 ? CenterOf(aim) : target, maxStep);
    }

    private static int Lower(int c)
    {
        int x = c % _w, y = c / _w, best = -1, bd = _dist[c];
        void Try(int n) { if (_dist[n] >= 0 && _dist[n] < bd) { bd = _dist[n]; best = n; } }
        if (x > 0) Try(c - 1);
        if (x < _w - 1) Try(c + 1);
        if (y > 0) Try(c - _w);
        if (y < _h - 1) Try(c + _w);
        return best;
    }

    /// <summary>Selbsttest: Weglaenge in Metern (Feldabstand), -1 ohne Weg.</summary>
    internal static float PathLength(Vector2 from, Vector2 to)
    {
        if (_block == null) return -1f;
        int t = NearestFree(CellOf(to), false), c = NearestFree(CellOf(from), false);
        if (t < 0 || c < 0) return -1f;
        _fieldCell = -1;
        Field(t);
        return _dist[c] < 0 ? -1f : _dist[c] * Cell;
    }
}
