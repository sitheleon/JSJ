using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Escape ending, before the ending card: the player walks out into the light (white-out), the bodycam stops
    /// recording (static, "녹화 종료"), then a TV news bulletin about the case — the last bodycam frame as the
    /// footage, rotating breaking-news headlines, a scrolling ticker — ending on a hook and a glitch.
    /// Built entirely at runtime; runs on unscaled time (the game is paused in the Ending state).
    /// [Space] / [Enter] / [Esc] / click skips.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NewsEnding : MonoBehaviour
    {
        /// <summary>Off: the ending card shows straight away (tests that check the card's timing).</summary>
        public static bool Enabled = true;

        // headline + the navy kicker above it, shown together
        static readonly string[] Headlines =
        {
            "단수·실종 아파트 지하 급수시설… 출동 경찰 1명만 탈출",
            "경찰 \"지하 3층 비상 출입구 봉쇄\"… 시설 진입 전면 통제",
            "보건당국 \"오염수 공급 경로 조사 중\"… 수돗물 음용 자제",
        };
        static readonly string[] Kickers = { "○○동 아파트 급수시설 사고", "현장 통제", "주민 불안 확산" };
        const string Hook = "인근 단지에서도 단수·실종 신고 잇따라 접수";
        const string HookKicker = "추가 신고 접수";
        const string Ticker =
            "실종 주민 4명 행방 여전히 확인 안 돼          탈출한 경찰 \"물 위를 아주 빠르게 지나다니는 사람들을 봤다\" 진술          " +
            "급수시설 관리업체와 연락 두절          주민들 \"며칠 전부터 수돗물 색이 탁하고 냄새가 났다\"          " +
            "당국, 해당 동 전 세대 임시 대피 검토          ";
        static readonly Color Red = new Color(.8f, .06f, .08f), Navy = new Color(.05f, .12f, .3f), FootageTint = new Color(.9f, .91f, .93f);

        public bool Playing { get; private set; }

        GameObject root;
        TMP_FontAsset font, bold;
        AudioSource audioOut, voice;
        float listenerVolume = -1f;
        bool skip;

        public void Stop()
        {
            StopAllCoroutines();
            if (root != null) Destroy(root);
            root = null;
            if (listenerVolume >= 0f) { AudioListener.volume = listenerVolume; listenerVolume = -1f; }
            Playing = false;
        }

        void OnDestroy() => Stop();

        public IEnumerator Play(TMP_FontAsset textFont)
        {
            Stop();
            Playing = true; skip = false; font = textFont;
            bold = Resources.Load<TMP_FontAsset>("NewsBoldSDF"); if (bold == null) bold = font;   // Malgun Gothic Bold: broadcast captions are heavy
            // the last thing the bodycam saw: the light at the end of the hall
            yield return new WaitForEndOfFrame();
            // rendered straight from the camera: no HUD or bodycam OSD in the picture (the news puts its own captions on it)
            Texture frame = NewsFootage.Grab(Camera.main);
            if (frame == null) frame = ScreenCapture.CaptureScreenshotAsTexture();
            // anchor's read of the bulletin (ElevenLabs, Assets/_Game/Narr/Resources); loaded now so it is ready when the news comes up
            var narration = Resources.Load<AudioClip>("NewsNarration");
            if (narration != null && narration.loadState == AudioDataLoadState.Unloaded) narration.LoadAudioData();
            var cuts = new List<Texture> { frame }; foreach (var s in NewsFootage.Shots) cuts.Add(s);
            Texture hookShot = NewsFootage.Best != null ? NewsFootage.Best : frame;

            root = new GameObject("NewsEnding", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            // top-level: a nested canvas would not be sized to the screen
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;   // over the bodycam overlay and the HUD
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            audioOut = root.AddComponent<AudioSource>(); audioOut.spatialBlend = 0f; audioOut.playOnAwake = false; audioOut.ignoreListenerVolume = true; audioOut.ignoreListenerPause = true;
            voice = root.AddComponent<AudioSource>(); voice.spatialBlend = 0f; voice.playOnAwake = false; voice.ignoreListenerVolume = true; voice.ignoreListenerPause = true;
            listenerVolume = AudioListener.volume;
            StartCoroutine(SkipWatch());

            // 1) out into the light ------------------------------------------------------------
            var white = Box(root.transform, "WhiteOut", Color.white, Vector2.zero, Vector2.zero, true); white.color = new Color(1, 1, 1, 0);
            for (float t = 0; t < 1.4f && !skip; t += Time.unscaledDeltaTime)
            {
                float k = t / 1.4f;
                white.color = new Color(1, 1, 1, k * k);
                AudioListener.volume = Mathf.Lerp(listenerVolume, 0f, k);   // the alarm and the hall fall away
                yield return null;
            }
            white.color = Color.white; AudioListener.volume = 0f;
            yield return Wait(.5f);

            // 2) the bodycam stops ---------------------------------------------------------------
            var noise = Noise(root.transform);
            var black = Box(root.transform, "Black", Color.black, Vector2.zero, Vector2.zero, true); black.transform.SetSiblingIndex(0);
            Destroy(white.gameObject);
            Play(StaticClip(1.6f), .32f);
            var rec = Label(root.transform, "●  REC   00:47:12\n녹화 종료", 44, new Color(.9f, .9f, .9f, .9f), new Vector2(0, 0), new Vector2(900, 200), TextAlignmentOptions.Center);
            for (float t = 0; t < 1.7f && !skip; t += Time.unscaledDeltaTime)
            {
                noise.color = new Color(1, 1, 1, Mathf.Lerp(.85f, .25f, t / 1.7f) * (Random.value > .1f ? 1f : .3f));
                rec.alpha = t < .5f ? 0f : ((t * 3f) % 1f < .7f ? 1f : .2f);
                yield return null;
            }
            Destroy(rec.gameObject); noise.color = new Color(1, 1, 1, 0);
            yield return Wait(.6f);

            // 3) the news ------------------------------------------------------------------------
            // Laid out like a Korean 24h news channel: the footage fills the frame, a two-tier lower third
            // (navy kicker over a white headline bar with a red tag), a ticker with the channel and clock.
            var news = new GameObject("Broadcast", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            news.SetParent(root.transform, false); Stretch(news);
            noise.transform.SetAsLastSibling();
            var group = news.GetComponent<CanvasGroup>(); group.alpha = 0f;

            // footage: the last bodycam frame, full screen, slow push-in
            var video = new GameObject("Footage", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            video.rectTransform.SetParent(news, false); Stretch(video.rectTransform);
            video.texture = frame; video.color = FootageTint; video.raycastTarget = false;
            var shade = new GameObject("BottomShade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            At(shade.rectTransform, news, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, 460));
            shade.texture = Ramp(); shade.color = new Color(0, 0, 0, .8f); shade.raycastTarget = false;

            // top left: footage credit, as burned into a news picture
            Shadowed(news, "화면제공 : 관할 경찰서 (출동 경찰관 바디캠)", font, 24, new Vector2(0, 1), new Vector2(56, -50), new Vector2(900, 34), TextAlignmentOptions.TopLeft);

            // top right: LIVE + channel logo
            var logoBox = Panel(news, "Logo", new Color(Navy.r, Navy.g, Navy.b, .92f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-56, -40), new Vector2(136, 50));
            Text(logoBox.transform, "RNN", bold, 36, Color.white, TextAlignmentOptions.Center, -1f);
            var live = Panel(news, "Live", Red, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-192, -40), new Vector2(92, 50));
            Text(live.transform, "LIVE", bold, 24, Color.white, TextAlignmentOptions.Center, 3f);
            var skipHint = Shadowed(news, "[Space] 건너뛰기", font, 18, new Vector2(1, 1), new Vector2(-56, -104), new Vector2(300, 26), TextAlignmentOptions.TopRight);
            skipHint.alpha = .45f;

            // lower third ------------------------------------------------------------------------
            const float marginX = 96f, tickerH = 58f, gap = 22f, barH = 116f, kickerH = 50f, tagW = 170f;
            float barY = tickerH + gap;
            var kicker = Panel(news, "Kicker", Navy, new Vector2(0, 0), new Vector2(0, 0), new Vector2(marginX, barY + barH), new Vector2(420, kickerH));
            var kickerText = Text(kicker.transform, "", bold, 27, Color.white, TextAlignmentOptions.Left, 0f, new Vector2(24, 0));
            var tag = Panel(news, "Tag", Red, new Vector2(0, 0), new Vector2(0, 0), new Vector2(marginX, barY), new Vector2(tagW, barH));
            var tagText = Text(tag.transform, "속보", bold, 48, Color.white, TextAlignmentOptions.Center, 2f);
            var bar = Panel(news, "Headline", new Color(.985f, .985f, .98f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(marginX + tagW, barY), new Vector2(-(marginX * 2 + tagW), barH));
            Panel(bar.transform, "Edge", new Color(0, 0, 0, .12f), new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4));
            var headline = Text(bar.transform, "", bold, 56, new Color(.07f, .08f, .1f), TextAlignmentOptions.Left, -1f, new Vector2(40, 0), new Vector2(40, 0));
            headline.enableAutoSizing = true; headline.fontSizeMin = 38; headline.fontSizeMax = 56; headline.textWrappingMode = TextWrappingModes.NoWrap;

            // ticker: channel block | scrolling text | clock
            var tickerBand = Panel(news, "Ticker", new Color(.04f, .07f, .14f, .96f), new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, tickerH));
            var chan = Panel(tickerBand.transform, "Channel", Color.white, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(196, 0));
            Text(chan.transform, "RNN 속보", bold, 26, Navy, TextAlignmentOptions.Center);
            var clock = Panel(tickerBand.transform, "Clock", new Color(.02f, .035f, .07f), new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, new Vector2(150, 0));
            Text(clock.transform, "06:42", bold, 28, Color.white, TextAlignmentOptions.Center, 1f);
            var scroll = Panel(tickerBand.transform, "Scroll", new Color(0, 0, 0, 0), new Vector2(0, 0), new Vector2(1, 1), new Vector2(196, 0), new Vector2(-196 - 150, 0));
            scroll.rectTransform.pivot = new Vector2(0, 0); scroll.rectTransform.anchoredPosition = new Vector2(196, 0);
            scroll.gameObject.AddComponent<RectMask2D>();
            var ticker = Text(scroll.transform, Ticker + Ticker, font, 28, new Color(.93f, .94f, .96f), TextAlignmentOptions.Left);
            ticker.rectTransform.anchorMin = ticker.rectTransform.anchorMax = new Vector2(0, .5f); ticker.rectTransform.pivot = new Vector2(0, .5f);
            ticker.rectTransform.sizeDelta = new Vector2(9000, tickerH); ticker.textWrappingMode = TextWrappingModes.NoWrap; ticker.overflowMode = TextOverflowModes.Overflow;

            StartCoroutine(Scroll(ticker, scroll.rectTransform));
            StartCoroutine(PushIn(video));
            Play(StingClip(), .5f);
            // the lower third starts folded away and builds in after the picture
            var kickerRt = kicker.rectTransform; var tagRt = tag.rectTransform; var barRt = bar.rectTransform;
            barRt.pivot = new Vector2(0, 0); barRt.anchoredPosition = new Vector2(marginX + tagW, barY);
            kickerRt.localScale = tagRt.localScale = barRt.localScale = new Vector3(0, 1, 1);
            for (float t = 0; t < .6f && !skip; t += Time.unscaledDeltaTime) { group.alpha = t / .6f; yield return null; }
            group.alpha = 1f;
            yield return Unfold(tagRt, .16f);
            yield return Unfold(barRt, .3f);
            yield return SetKicker(kickerRt, kickerText, Kickers[0], true);

            // the anchor reads the bulletin; the headlines and the hook share its length (at least 4.6 s each)
            float segStart = Time.unscaledTime, segLen = 4.6f + .46f;
            if (narration != null && !skip)
            {
                voice.clip = narration; voice.volume = GameSettings.Master; voice.Play();
                segLen = Mathf.Max(segLen, (narration.length + .8f) / (Headlines.Length + 1));
            }

            for (int h = 0; h < Headlines.Length && !skip; h++)
            {
                if (h > 0) StartCoroutine(SetKicker(kickerRt, kickerText, Kickers[h], false));
                if (h > 0) Cut(video, cuts[h % cuts.Count]);
                yield return SwapText(headline, Headlines[h]);
                yield return Wait(segStart + segLen * (h + 1) - Time.unscaledTime);
            }

            // the hook
            if (!skip)
            {
                tagText.text = "긴급";
                Play(BlipClip(), .45f);
                StartCoroutine(SetKicker(kickerRt, kickerText, HookKicker, false));
                Cut(video, hookShot);
                yield return SwapText(headline, Hook);
                float hold = Mathf.Max(4.2f, segStart + segLen * (Headlines.Length + 1) - Time.unscaledTime);
                for (float t = 0; t < hold && !skip; t += Time.unscaledDeltaTime)
                {
                    tag.color = (t * 1.6f) % 1f < .55f ? Red : new Color(.42f, .03f, .04f);
                    yield return null;
                }
                tag.color = Red;
            }

            // signal breaks up
            if (!skip)
            {
                Play(StaticClip(1.2f), .3f);
                for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime)
                {
                    float k = t / 1.2f;
                    news.anchoredPosition = new Vector2(Random.Range(-18f, 18f) * k, Random.Range(-6f, 6f) * k);
                    video.color = Color.Lerp(FootageTint, new Color(.9f, .25f, .22f), k);
                    noise.color = new Color(1, 1, 1, Mathf.Lerp(.05f, .9f, k * k) * (Random.value > .2f ? 1f : .2f));
                    if (voice.isPlaying) voice.volume = GameSettings.Master * (1f - k);   // a last word is cut off by the static
                    yield return null;
                }
            }
            noise.color = new Color(1, 1, 1, 0);
            for (float t = 0; t < .5f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / .5f; yield return null; }
            group.alpha = 0f;
            yield return Wait(.3f);
            if (frame is RenderTexture frt) frt.Release();
            if (frame != null) Destroy(frame);
            NewsFootage.Clear();
            Stop();
        }

        // --------------------------------------------------------------------------------- helpers

        IEnumerator SkipWatch()
        {
            float armed = Time.unscaledTime + .8f;
            while (!skip)
            {
                var kb = Keyboard.current; var m = Mouse.current;
                bool pressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) || (m != null && m.leftButton.wasPressedThisFrame);
                if (pressed && Time.unscaledTime >= armed) skip = true;
                yield return null;
            }
        }

        IEnumerator Wait(float s) { for (float t = 0; t < s && !skip; t += Time.unscaledDeltaTime) yield return null; }

        static float Ease(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k) * (1f - k); }

        /// <summary>A lower-third bar grows out from its left edge.</summary>
        IEnumerator Unfold(RectTransform r, float seconds)
        {
            r.pivot = new Vector2(0, r.pivot.y);
            for (float t = 0; t < seconds && !skip; t += Time.unscaledDeltaTime) { r.localScale = new Vector3(Ease(t / seconds), 1, 1); yield return null; }
            r.localScale = Vector3.one;
        }

        /// <summary>The kicker resizes to its text (with padding) and unfolds again on a change.</summary>
        IEnumerator SetKicker(RectTransform box, TMP_Text text, string s, bool first)
        {
            if (!first) for (float t = 0; t < .14f; t += Time.unscaledDeltaTime) { box.localScale = new Vector3(1f - t / .14f, 1, 1); yield return null; }
            text.text = s; text.ForceMeshUpdate();
            box.sizeDelta = new Vector2(text.preferredWidth + 52f, box.sizeDelta.y);
            yield return Unfold(box, .22f);
        }

        /// <summary>Headline change: the old line slides up and out, the new one rises in.</summary>
        IEnumerator SwapText(TMP_Text text, string s)
        {
            var r = text.rectTransform; var home = Vector2.zero;
            if (!string.IsNullOrEmpty(text.text))
                for (float t = 0; t < .18f; t += Time.unscaledDeltaTime) { float k = t / .18f; text.alpha = 1f - k; r.anchoredPosition = home + new Vector2(0, 26f * k); yield return null; }
            text.text = s; Play(BlipClip(), .2f);
            for (float t = 0; t < .28f; t += Time.unscaledDeltaTime) { float k = Ease(t / .28f); text.alpha = k; r.anchoredPosition = home - new Vector2(0, 30f * (1f - k)); yield return null; }
            text.alpha = 1f; r.anchoredPosition = home;
        }

        IEnumerator Scroll(TMP_Text ticker, RectTransform area)
        {
            ticker.ForceMeshUpdate();
            float half = ticker.preferredWidth * .5f, x = area.rect.width;
            while (ticker != null)
            {
                x -= 165f * Time.unscaledDeltaTime;
                if (x < -half) x += half;
                ticker.rectTransform.anchoredPosition = new Vector2(x, 0);
                yield return null;
            }
        }

        float cutAt;

        /// <summary>Hard cut to another clip; the push-in starts over.</summary>
        void Cut(RawImage img, Texture tex)
        {
            if (tex == null || img.texture == tex) return;
            img.texture = tex; cutAt = Time.unscaledTime;
        }

        /// <summary>Slow push-in on the footage (cropping through uvRect keeps the frame filled); restarts on each cut.</summary>
        IEnumerator PushIn(RawImage img)
        {
            cutAt = Time.unscaledTime;
            while (img != null)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - cutAt) / 9f);
                float z = .02f + .06f * k, drift = .012f * k;
                img.uvRect = new Rect(z * .5f + drift, z * .6f, 1f - z, 1f - z);
                yield return null;
            }
        }

        static Texture2D ramp;
        /// <summary>Vertical alpha ramp, opaque at the bottom: lifts the lower third off bright footage.</summary>
        static Texture2D Ramp()
        {
            if (ramp != null) return ramp;
            ramp = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 64; y++) { float k = 1f - y / 63f; ramp.SetPixel(0, y, new Color(1, 1, 1, k * k * (3f - 2f * k))); }
            ramp.Apply(false);
            return ramp;
        }

        static RectTransform At(RectTransform r, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.SetParent(parent, false); r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        /// <summary>Image on one anchor (a point when both anchors match, a stretch otherwise); pivot follows the anchor.</summary>
        static Image Panel(Transform parent, string name, Color c, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            At(r, parent, anchorMin, anchorMax, anchorMin, pos, size);
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        /// <summary>Text filling its parent, inset by padding (left, right).</summary>
        static TMP_Text Text(Transform parent, string s, TMP_FontAsset f, float size, Color c, TextAlignmentOptions align, float spacing = 0f, Vector2 padLeft = default, Vector2 padRight = default)
        {
            var r = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, .5f);
            r.offsetMin = new Vector2(padLeft.x, 0); r.offsetMax = new Vector2(-padRight.x, 0);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>(); if (f != null) t.font = f;
            t.text = s; t.fontSize = size; t.color = c; t.alignment = align; t.characterSpacing = spacing;
            t.raycastTarget = false; t.richText = true; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>White caption with a soft drop shadow (a dark copy behind it), for text straight on the picture.</summary>
        static TMP_Text Shadowed(Transform parent, string s, TMP_FontAsset f, float size, Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align)
        {
            var holder = new GameObject("Caption", typeof(RectTransform)).GetComponent<RectTransform>();
            At(holder, parent, anchor, anchor, anchor, pos, box);
            var shadow = Text(holder, s, f, size, new Color(0, 0, 0, .55f), align);
            shadow.rectTransform.anchoredPosition = new Vector2(2f, -2f);
            var t = Text(holder, s, f, size, Color.white, align);
            return t;
        }

        RawImage Noise(Transform parent)
        {
            var img = new GameObject("Static", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            img.rectTransform.SetParent(parent, false); Stretch(img.rectTransform); img.raycastTarget = false;
            var tex = new Texture2D(240, 135, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            img.texture = tex;
            StartCoroutine(Snow(img, tex));
            return img;
        }

        IEnumerator Snow(RawImage img, Texture2D tex)
        {
            var px = new Color32[tex.width * tex.height];
            while (img != null)
            {
                if (img.color.a > .01f)
                {
                    for (int i = 0; i < px.Length; i++) { byte v = (byte)Random.Range(0, 256); px[i] = new Color32(v, v, v, 255); }
                    // rolling bands
                    int band = Random.Range(0, tex.height);
                    for (int y = band; y < Mathf.Min(tex.height, band + 6); y++) for (int x = 0; x < tex.width; x++) px[y * tex.width + x] = new Color32(230, 230, 230, 255);
                    tex.SetPixels32(px); tex.Apply(false);
                }
                yield return null;
            }
            Destroy(tex);
        }

        void Play(AudioClip clip, float volume)
        {
            if (audioOut == null || clip == null) return;
            audioOut.PlayOneShot(clip, volume * GameSettings.Master * GameSettings.Sfx);
        }

        static AudioClip staticClip, stingClip, blipClip;

        static AudioClip StaticClip(float seconds)
        {
            if (staticClip != null) return staticClip;
            int rate = 44100, n = (int)(rate * seconds); var d = new float[n]; float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                lp = Mathf.Lerp(lp, Random.Range(-1f, 1f), .55f);
                float env = Mathf.Clamp01(i / (rate * .03f)) * Mathf.Clamp01((n - i) / (rate * .25f));
                d[i] = lp * env * (Random.value > .002f ? 1f : 0f);
            }
            staticClip = AudioClip.Create("NewsStatic", n, 1, rate, false); staticClip.SetData(d, 0);
            return staticClip;
        }

        static AudioClip StingClip()
        {
            if (stingClip != null) return stingClip;
            int rate = 44100, n = (int)(rate * 1.6f); var d = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(rate * .11f * k);
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)rate;
                    float env = Mathf.Exp(-t * (k == notes.Length - 1 ? 2.2f : 5f)) * Mathf.Clamp01(t / .005f);
                    d[i] += (Mathf.Sin(2 * Mathf.PI * notes[k] * t) + .3f * Mathf.Sin(4 * Mathf.PI * notes[k] * t)) * env * .22f;
                }
            }
            stingClip = AudioClip.Create("NewsSting", n, 1, rate, false); stingClip.SetData(d, 0);
            return stingClip;
        }

        static AudioClip BlipClip()
        {
            if (blipClip != null) return blipClip;
            int rate = 44100, n = (int)(rate * .12f); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)rate; d[i] = Mathf.Sin(2 * Mathf.PI * 1320f * t) * Mathf.Exp(-t * 30f) * .5f; }
            blipClip = AudioClip.Create("NewsBlip", n, 1, rate, false); blipClip.SetData(d, 0);
            return blipClip;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        static Image Box(Transform parent, string name, Color c, Vector2 pos, Vector2 size, bool stretch = false)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            if (stretch) Stretch(r); else { r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size; }
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        TMP_Text Label(Transform parent, string s, float size, Color c, Vector2 pos, Vector2 box, TextAlignmentOptions align)
        {
            var r = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = box;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>(); if (font != null) t.font = font;
            t.text = s; t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false; t.richText = true;
            return t;
        }
    }
}
