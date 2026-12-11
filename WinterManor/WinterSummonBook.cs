// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// WinterSummonBook - die zwei Fenster des Winter-Beschwoerungskreises (WinterSummon.cs), beide mit WinterUI (sperrende
// Canvas: solange eines offen ist, steht der Spieler still und die Knoepfe dahinter ruhen):
//   - Buchseite "The Book of Long Nights": links der Kerzenkreis wie im Seance Parlour (oben = oben) mit der Schrittzahl an
//     jeder Kerze, rechts die vier Wesen mit Bild, Name und ihrer Regel in zwei Zeilen. Eine Seite, kein Blaettern.
//   - Auswahl "Call a winter spirit": vier Bildknoepfe; ein Klick ruft das Wesen (Anfrage an den Host).
// Schliessen mit X, Esc, Klick daneben; ein Meeting, der Tod oder zu viel Abstand schliessen es auch.

using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UnknownsColdCase;

internal static partial class WinterSummon
{
    private static GameObject _bookRoot, _chooserRoot;
    internal static bool BookOpen => _bookRoot != null;
    internal static bool ChooserOpen => _chooserRoot != null;

    private static readonly Color Paper = new(0.95f, 0.93f, 0.86f);
    private static readonly Color InkUi = new(0.16f, 0.2f, 0.3f);
    private static readonly Color Rule = new(0.42f, 0.55f, 0.7f);

    private static readonly string[] RuleText =
    {
        "Walks the house with heavy steps and bells.\nSacks up to two who come close, idlers first.",
        "Did you do half your tasks? She shields the crew once.\nIf not, she takes the laziest one near her.",
        "A blizzard for everyone, and he hunts the lonely.\nStand in pairs and he passes you by.",
        "Prowls one lap through the house.\nShe eats anyone she meets without a hat.",
    };

    private static readonly string[] BeingTitle = { "KRAMPUS", "FRAU PERCHTA", "WENDIGO", "YULE CAT" };

    // ------------------------------------------------------------------ Buch

    private static void OpenBook(int[] order)
    {
        CloseBook();
        CloseChooser();
        if (!HudManager.InstanceExists || order == null) return;
        const float W = 1500f, H = 860f;
        _bookRoot = WinterUI.Canvas("ColdCase_SummonBook", 9400, true);
        WinterUI.Backdrop(_bookRoot, CloseBook);
        var panel = WinterUI.CenterPanel(_bookRoot, new Vector2(W, H));
        var paper = Box(panel, Paper, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(26f, 26f), new Vector2(-26f, -26f));
        var fold = Box(paper, new Color(0.8f, 0.78f, 0.7f), new Vector2(0.44f, 0f), new Vector2(0.44f, 1f), new Vector2(-2f, 14f), new Vector2(2f, -14f));
        fold.GetComponent<Image>().raycastTarget = false;

        var title = WinterUI.Label(paper, "THE BOOK OF LONG NIGHTS", 46f, InkUi, new Vector2(0f, 1f), new Vector2(0.44f, 1f), new Vector2(0.5f, 1f),
                                   new Vector2(0f, -24f), new Vector2(-40f, 64f), TMPro.TextAlignmentOptions.Center);
        WinterUI.Heading(title);

        // Kerzenkreis: Ellipse wie im Raum, an jeder Kerze die Schrittzahl
        var ring = new GameObject("Ring");
        ring.transform.SetParent(paper.transform, false);
        var rrt = WinterUI.Rect(ring, new Vector2(0.22f, 0.52f), new Vector2(0.22f, 0.52f), new Vector2(0.5f, 0.5f));
        rrt.sizeDelta = new Vector2(600f, 400f);                         // Bild 1,79:1, also 600 x 335 sichtbar
        var rimg = ring.AddComponent<Image>();
        rimg.sprite = CircleSprite();
        rimg.preserveAspect = true;
        rimg.raycastTarget = false;
        rimg.color = new Color(0.55f, 0.7f, 0.9f);
        var step = new int[5];
        for (int i = 0; i < 5; i++) step[order[i]] = i + 1;
        for (int k = 0; k < 5; k++)
        {
            float a = (90f - 72f * k) * Mathf.Deg2Rad;
            var at = new Vector2(Mathf.Cos(a) * 238f, Mathf.Sin(a) * 127f);   // die Sternspitzen wie in der Welt (RingRx/RingRy)
            var candle = new GameObject($"Candle{k}");
            candle.transform.SetParent(ring.transform, false);
            var crt = WinterUI.Rect(candle, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.1f));
            crt.sizeDelta = new Vector2(46f, 80f);
            crt.anchoredPosition = at;
            var cimg = candle.AddComponent<Image>();
            cimg.sprite = CandleSprite(false);
            cimg.preserveAspect = true;
            cimg.raycastTarget = false;
            Vector2 np = at + new Vector2((k == 0 ? 1f : Mathf.Sign(Mathf.Cos(a))) * 48f, 44f);
            var disc = new GameObject($"Step{k}");                        // Papierscheibe: die Zahl bleibt auf den Runen lesbar
            disc.transform.SetParent(ring.transform, false);
            var drt = WinterUI.Rect(disc, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            drt.sizeDelta = new Vector2(62f, 62f);
            drt.anchoredPosition = np;
            var dimg = disc.AddComponent<Image>();
            dimg.sprite = Dot();
            dimg.color = Paper;
            dimg.raycastTarget = false;
            var num = WinterUI.Label(ring, step[k].ToString(), 60f, new Color(0.75f, 0.12f, 0.12f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                     new Vector2(0.5f, 0.5f), np, new Vector2(70f, 70f), TMPro.TextAlignmentOptions.Center);
            WinterUI.Heading(num);
        }
        var how = WinterUI.Label(paper, "Light the five candles in this order,\nthen call one of the four.", 32f, InkUi, new Vector2(0f, 0f), new Vector2(0.44f, 0f),
                                 new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(-60f, 110f), TMPro.TextAlignmentOptions.Center);
        how.raycastTarget = false;

        // die vier Wesen, je Bild, Name, zwei Zeilen
        for (int b = 0; b < 4; b++)
        {
            float y0 = 1f - b * 0.25f;
            var row = new GameObject($"Being{b}");
            row.transform.SetParent(paper.transform, false);
            var brt = WinterUI.Rect(row, new Vector2(0.46f, y0 - 0.25f), new Vector2(1f, y0), new Vector2(0.5f, 0.5f));
            brt.offsetMin = new Vector2(10f, 6f); brt.offsetMax = new Vector2(-24f, -6f);
            var pic = new GameObject("Pic");
            pic.transform.SetParent(row.transform, false);
            var prt = WinterUI.Rect(pic, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
            prt.sizeDelta = new Vector2(170f, 0f);
            var pimg = pic.AddComponent<Image>();
            pimg.sprite = Portrait((WinterBeing)b);
            pimg.preserveAspect = true;
            pimg.raycastTarget = false;
            var name = WinterUI.Label(row, BeingTitle[b], 36f, InkUi, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                                      new Vector2(190f, -6f), new Vector2(-190f, 46f), TMPro.TextAlignmentOptions.Left);
            WinterUI.Heading(name);
            var txt = WinterUI.Label(row, RuleText[b], 26f, new Color(0.2f, 0.22f, 0.28f), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                                     new Vector2(190f, -54f), new Vector2(-190f, -54f), TMPro.TextAlignmentOptions.TopLeft);
            txt.raycastTarget = false;
            if (b < 3)
            {
                var line = Box(row, Rule, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, -6f), new Vector2(0f, -4f));
                line.GetComponent<Image>().raycastTarget = false;
            }
        }
        WinterUI.CloseButton(panel, "", CloseBook);
        Sfx("whoosh", BookSpot, 0.4f, 6f);
        Log("book opened");
    }

    private static GameObject Box(GameObject parent, Color color, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
    {
        var go = new GameObject("Box");
        go.transform.SetParent(parent.transform, false);
        var rt = WinterUI.Rect(go, aMin, aMax, new Vector2(0.5f, 0.5f));
        rt.offsetMin = offMin; rt.offsetMax = offMax;
        var img = go.AddComponent<Image>();
        img.sprite = WinterUI.Solid();
        img.color = color;
        return go;
    }

    internal static void CloseBook()
    {
        if (_bookRoot == null) return;
        Object.Destroy(_bookRoot);
        _bookRoot = null;
    }

    // ------------------------------------------------------------------ Auswahl der Wesen

    private static void OpenChooser()
    {
        CloseChooser();
        CloseBook();
        if (!HudManager.InstanceExists || _litMask != 31 || _cold) return;
        _chooserRoot = WinterUI.Canvas("ColdCase_SummonChooser", 9400, true);
        WinterUI.Backdrop(_chooserRoot, CloseChooser);
        var panel = WinterUI.CenterPanel(_chooserRoot, new Vector2(1240f, 520f));
        var title = WinterUI.Label(panel, "CALL A WINTER SPIRIT", 44f, Color.white, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                                   new Vector2(0f, -22f), new Vector2(-40f, 60f), TMPro.TextAlignmentOptions.Center);
        WinterUI.Heading(title);
        for (int b = 0; b < 4; b++)
        {
            var being = (WinterBeing)b;
            float x = -450f + b * 300f;
            var btn = WinterUI.Button(panel, "", new Vector2(x, 60f), new Vector2(270f, 360f), WinterUI.Grey, () => RequestCall(being));
            var pic = new GameObject("Pic");
            pic.transform.SetParent(btn.transform, false);
            var prt = WinterUI.Rect(pic, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f));
            prt.offsetMin = new Vector2(14f, 70f); prt.offsetMax = new Vector2(-14f, -14f);
            var img = pic.AddComponent<Image>();
            img.sprite = Portrait(being);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var name = WinterUI.Label(btn, BeingTitle[b], 30f, Color.white, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                                      new Vector2(0f, 14f), new Vector2(-16f, 48f), TMPro.TextAlignmentOptions.Center);
            WinterUI.Heading(name);
        }
        WinterUI.CloseButton(panel, "", CloseChooser);
        Sfx("chime", Center, 0.3f, 6f);
    }

    internal static void CloseChooser()
    {
        if (_chooserRoot == null) return;
        Object.Destroy(_chooserRoot);
        _chooserRoot = null;
    }

    // ------------------------------------------------------------------ Takt der Fenster

    private static void UiTick(float now)
    {
        ToastTick(now);
        var lp = PlayerControl.LocalPlayer;
        bool dead = !LocalAlive();
        if (_bookRoot != null)
        {
            bool far = lp == null || Vector2.Distance(lp.GetTruePosition(), BookSpot) > BookReach + 1.2f;
            if (Input.GetKeyDown(KeyCode.Escape) || dead || _meeting || far) CloseBook();
        }
        if (_chooserRoot != null)
        {
            bool far = lp == null || Vector2.Distance(lp.GetTruePosition(), Center) > CallReach + 1.2f;
            if (Input.GetKeyDown(KeyCode.Escape) || dead || _meeting || far || _litMask != 31 || _cold) CloseChooser();
        }
    }
}
