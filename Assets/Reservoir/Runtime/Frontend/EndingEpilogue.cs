using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// After the news bulletin: instead of a dialog box, the ending panel becomes a black epilogue —
    /// a case-file line, four sentences that fade in one by one, then the title, the incident-log count,
    /// the credit and two quiet text buttons. A low hum and a distant drip play under it.
    /// Runs on unscaled time (the game is paused in Ending). [Space]/[Enter]/[Esc]/click jumps to the end.
    /// Re-lays out SessionUI's own ending panel, so endingMain / endingQuit keep working.
    /// </summary>
    public static class EndingEpilogue
    {
        static readonly string[] Lines =
        {
            "급수 공급은 차단되었다.",
            "출동한 경찰 중 돌아온 사람은 한 명뿐이었다.",
            "실종된 주민 네 명은 끝내 발견되지 않았다.",
            "사흘 뒤, 옆 단지의 수돗물에서도 같은 냄새가 났다.",
        };

        static readonly Color Ink = new Color(.86f, .88f, .87f), Dim = new Color(.55f, .58f, .58f), Accent = new Color(.62f, .14f, .12f);

        public static IEnumerator Run(SessionUI ui)
        {
            var panel = ui.ending.transform;
            var font = ui.endingMain.GetComponentInChildren<TMP_Text>(true).font;
            var card = panel.Find("EndingCard") as RectTransform;

            // black stage, the old card's own pieces hidden; the buttons are kept and restyled
            if (panel.TryGetComponent(out Image bg)) bg.color = Color.black;
            if (card != null)
            {
                if (card.TryGetComponent(out Image ci)) ci.color = Color.clear;
                card.anchorMin = Vector2.zero; card.anchorMax = Vector2.one; card.offsetMin = card.offsetMax = Vector2.zero;
                foreach (Transform c in card)
                    if (c.name == "AccentLine" || c.name == "Heading" || c.name == "Subtitle" || c.name == "EndingText") c.gameObject.SetActive(false);
            }
            var stage = card != null ? card : (RectTransform)panel;
            var old = stage.Find("Epilogue"); if (old != null) Object.Destroy(old.gameObject);
            var root = new GameObject("Epilogue", typeof(RectTransform)).GetComponent<RectTransform>(); root.SetParent(stage, false); Stretch(root);

            ui.endingFade.alpha = 1f; ui.endingFade.interactable = false;

            // case-file header
            var header = Group(root, "Header");
            Text(header, "사건 기록  ·  ○○동 아파트 지하 급수시설", font, 20, Dim, new Vector2(0, 250), new Vector2(1400, 30), 6);
            var bar = new GameObject("Rule", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); bar.SetParent(header.transform, false);
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(.5f, .5f); bar.anchoredPosition = new Vector2(0, 222); bar.sizeDelta = new Vector2(64, 2);
            var barImg = bar.GetComponent<Image>(); barImg.color = Accent; barImg.raycastTarget = false;

            var lines = new List<CanvasGroup>();
            for (int i = 0; i < Lines.Length; i++)
            {
                var g = Group(root, "Line" + i);
                Text(g, Lines[i], font, 32, Ink, new Vector2(0, 130 - i * 74 - (i == Lines.Length - 1 ? 26 : 0)), new Vector2(1500, 48), 1);
                lines.Add(g);
            }

            // title card
            var title = Group(root, "Title");
            var titleText = Text(title, "RESERVOIR", font, 92, Ink, new Vector2(0, 70), new Vector2(1600, 120), 40);
            titleText.fontStyle = FontStyles.Bold;
            var log = IncidentLog.Current;
            string logLine = log != null ? $"확보한 사건 기록  {log.UnlockedCount} / {IncidentLog.Entries.Length}" : "";
            Text(title, logLine, font, 22, Dim, new Vector2(0, -20), new Vector2(1200, 32), 3);
            Text(title, "Videogame by. Lee Si Hyeon", font, 20, Dim, new Vector2(0, -60), new Vector2(1200, 30), 2);

            // buttons: side by side near the bottom, text only until hovered/selected
            var buttons = Group(root, "Buttons");
            Restyle(ui.endingMain, "메인 메뉴", new Vector2(-150, -330));
            Restyle(ui.endingQuit, "게임 종료", new Vector2(150, -330));
            ui.endingMain.transform.SetParent(buttons.transform, true);
            ui.endingQuit.transform.SetParent(buttons.transform, true);

            foreach (var g in lines) g.alpha = 0f;
            header.alpha = title.alpha = buttons.alpha = 0f;

            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.ignoreListenerPause = audio.ignoreListenerVolume = true; audio.spatialBlend = 0f; audio.loop = true;
            audio.clip = HumClip(); audio.volume = 0f; audio.Play();
            float volume = .22f * GameSettings.Master * GameSettings.Sfx;

            bool skipped = false;
            float armed = Time.unscaledTime + .35f;   // the key that skipped the news must not also skip this
            float nextDrip = Time.unscaledTime + 2.5f;
            bool Pressed()
            {
                if (skipped) return true;
                var kb = Keyboard.current; var m = Mouse.current;
                bool p = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) || (m != null && m.leftButton.wasPressedThisFrame);
                if (p && Time.unscaledTime >= armed) skipped = true;
                return skipped;
            }
            void Tick()
            {
                audio.volume = Mathf.MoveTowards(audio.volume, volume, Time.unscaledDeltaTime * .1f);
                if (Time.unscaledTime >= nextDrip) { audio.PlayOneShot(DripClip(), 2.2f); nextDrip = Time.unscaledTime + Random.Range(3.5f, 6.5f); }
            }
            IEnumerator Wait(float s) { for (float t = 0; t < s && !Pressed(); t += Time.unscaledDeltaTime) { Tick(); yield return null; } }
            IEnumerator FadeTo(CanvasGroup g, float to, float s)
            {
                float from = g.alpha;
                for (float t = 0; t < s && !Pressed(); t += Time.unscaledDeltaTime) { Tick(); g.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t / s)); yield return null; }
                if (!skipped) g.alpha = to;
            }

            yield return Wait(1.4f);
            yield return FadeTo(header, 1f, 1.2f);
            yield return Wait(.8f);
            foreach (var g in lines) { yield return FadeTo(g, 1f, 1.4f); yield return Wait(1.9f); }
            yield return Wait(1.6f);
            // the sentences leave together, the title takes their place
            for (float t = 0; t < 1.6f && !Pressed(); t += Time.unscaledDeltaTime)
            {
                Tick(); float a = 1f - t / 1.6f; header.alpha = a; foreach (var g in lines) g.alpha = a; yield return null;
            }
            header.alpha = 0f; foreach (var g in lines) g.alpha = 0f;
            yield return Wait(.9f);
            // the title's letters slowly draw together while it fades in
            for (float t = 0; t < 2.6f && !Pressed(); t += Time.unscaledDeltaTime)
            {
                Tick(); float k = Mathf.SmoothStep(0, 1, t / 2.6f);
                title.alpha = Mathf.Clamp01(t / 2.2f); titleText.characterSpacing = Mathf.Lerp(40, 24, k); yield return null;
            }
            yield return Wait(1.2f);
            yield return FadeTo(buttons, 1f, 1f);

            // final state (also where a skip lands)
            header.alpha = 0f; foreach (var g in lines) g.alpha = 0f;
            title.alpha = 1f; buttons.alpha = 1f; titleText.characterSpacing = 24;
            ui.endingFade.interactable = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(ui.endingMain.gameObject);
            while (root != null) { Tick(); yield return null; }
        }

        static void Restyle(Button b, string label, Vector2 pos)
        {
            var r = (RectTransform)b.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = new Vector2(260, 56);
            // the box stays as the click area but draws nothing; hover/selection shows as a thin underline
            b.image.color = Color.clear;
            var line = r.Find("Underline") as RectTransform;
            if (line == null)
            {
                line = new GameObject("Underline", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); line.SetParent(r, false);
                line.anchorMin = line.anchorMax = line.pivot = new Vector2(.5f, 0f); line.anchoredPosition = new Vector2(0, 8); line.sizeDelta = new Vector2(120, 2);
                line.GetComponent<Image>().raycastTarget = false;
            }
            b.targetGraphic = line.GetComponent<Image>(); b.transition = Selectable.Transition.ColorTint;
            var c = b.colors;
            c.normalColor = new Color(1, 1, 1, 0f); c.highlightedColor = c.selectedColor = new Color(.86f, .88f, .87f, .9f); c.pressedColor = Color.white;
            c.disabledColor = new Color(1, 1, 1, 0f); c.colorMultiplier = 1f; c.fadeDuration = .15f; b.colors = c;
            var t = b.GetComponentInChildren<TMP_Text>(true);
            t.text = label; t.fontSize = 22; t.characterSpacing = 4; t.alignment = TextAlignmentOptions.Center; t.color = Ink;
            var lr = t.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        }

        static CanvasGroup Group(Transform parent, string name)
        {
            var r = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>(); r.SetParent(parent, false); Stretch(r);
            var g = r.GetComponent<CanvasGroup>(); g.blocksRaycasts = name == "Buttons"; return g;
        }

        static TMP_Text Text(Component parent, string s, TMP_FontAsset font, float size, Color c, Vector2 pos, Vector2 box, float spacing)
        {
            var r = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent.transform, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = box;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.text = s; t.fontSize = size; t.color = c;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.characterSpacing = spacing; t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        static AudioClip hum, drip;

        // low room tone: 50 Hz mains hum + soft filtered noise, seamless 4 s loop
        static AudioClip HumClip()
        {
            if (hum != null) return hum;
            int rate = 44100, n = rate * 4; var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp = Mathf.Lerp(lp, Random.Range(-1f, 1f), .02f);
                d[i] = Mathf.Sin(2 * Mathf.PI * 50f * t) * .35f + Mathf.Sin(2 * Mathf.PI * 100f * t) * .12f + lp * 1.6f;
            }
            hum = AudioClip.Create("EpilogueHum", n, 1, rate, false); hum.SetData(d, 0); return hum;
        }

        // one drop into standing water: a falling sine blip with a short tail
        static AudioClip DripClip()
        {
            if (drip != null) return drip;
            int rate = 44100, n = (int)(rate * .5f); var d = new float[n]; float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = 1400f * Mathf.Exp(-t * 18f) + 600f;
                phase += 2 * Mathf.PI * f / rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 22f) * Mathf.Clamp01(t / .002f) * .5f;
            }
            drip = AudioClip.Create("EpilogueDrip", n, 1, rate, false); drip.SetData(d, 0); return drip;
        }
    }
}
