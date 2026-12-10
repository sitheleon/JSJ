using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Calmer, more realistic HUD on top of the STEP 16 bodycam OSD (2026-12-10, "HUD 난잡 / 키는 항상 보이게").
    /// Added by BodycamHud at start; only re-lays out and restyles, the OSD components keep driving their own values.
    /// - Bodycam burn-in (REC, unit, clock, battery) stays; the codec line goes, viewfinder corners are dimmed.
    /// - Objective: smaller, the "DISPATCH" tag only while a new directive comes in.
    /// - Status, bottom left: two thin bars (체력 / 수분) that only turn colour when low; no segment blocks, no HR line.
    /// - Key hints, always on: [F] 손전등 on/off, [J] 사건일지 with an unread badge, [R] 재장전 when the magazine runs low.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudLayout : MonoBehaviour
    {
        public static readonly Color Ink = new Color(.93f, .95f, .93f, .92f);
        public static readonly Color Faint = new Color(.93f, .95f, .93f, .16f);
        public static readonly Color Warn = new Color(1f, .72f, .26f, .95f);
        public static readonly Color Danger = new Color(1f, .26f, .2f, .95f);

        BodycamHud hud;
        TMP_FontAsset font; Material fontMat;
        RectTransform root;
        Bar vital, water;
        Hint flash, log, reload;
        PlayerFlashlight torch;

        sealed class Bar { public Image fill; public TMP_Text label, value; public float shown = 1f; }
        sealed class Hint { public RectTransform rect; public Image cap; public TMP_Text key, label, badge; }

        void Start()
        {
            hud = GetComponent<BodycamHud>();
            if (hud == null || hud.objectiveText == null) { enabled = false; return; }
            font = hud.objectiveText.font; fontMat = hud.objectiveText.fontSharedMaterial;
            root = (RectTransform)hud.transform;
            if (hud.movement != null) torch = hud.movement.GetComponent<PlayerFlashlight>();

            Overlay();
            // biometrics: the segment blocks, labels and heart rate make way for two thin bars
            foreach (var g in hud.vitalSegments) if (g != null) g.gameObject.SetActive(false);
            foreach (var g in hud.waterSegments) if (g != null) g.gameObject.SetActive(false);
            foreach (var t in new Component[] { hud.vitalLabel, hud.vitalValue, hud.waterLabel, hud.waterValue, hud.heartText, hud.heartDot })
                if (t != null) t.gameObject.SetActive(false);
            vital = NewBar("Vital", "체력", 118f);
            water = NewBar("Water", "수분", 90f);

            // weapon, bottom right: a little quieter
            if (hud.weaponLabel != null) { hud.weaponLabel.fontSize = 16; hud.weaponLabel.color = Ink * new Color(1, 1, 1, .6f); }
            if (hud.ammoText != null) hud.ammoText.fontSize = 36;

            // objective
            hud.objectiveText.fontSize = 24;
            hud.objectiveText.rectTransform.sizeDelta = new Vector2(720, 64);
            if (hud.objectiveTag != null) hud.objectiveTag.fontSize = 16;
            if (hud.valveText != null) hud.valveText.fontSize = 17;

            float x = 54f;
            flash = NewHint("Flashlight", "F", ref x);
            log = NewHint("CaseLog", "J", ref x);
            reload = NewHint("Reload", "R", ref x);
        }

        void Overlay()
        {
            var overlay = FindAnyObjectByType<BodycamOverlay>();
            if (overlay == null) return;
            foreach (var g in overlay.GetComponentsInChildren<Graphic>(true))
            {
                if (g.name == "Codec") g.gameObject.SetActive(false);
                else if (g.name.StartsWith("Corner")) g.color = new Color(1, 1, 1, .35f);
            }
            if (overlay.unitLabel != null) { overlay.unitLabel.fontSize = 18; overlay.unitLabel.color = Ink * new Color(1, 1, 1, .7f); }
            if (overlay.batteryLabel != null) { overlay.batteryLabel.fontSize = 18; overlay.batteryLabel.color = Ink * new Color(1, 1, 1, .7f); }
            if (overlay.timestamp != null) overlay.timestamp.fontSize = 24;
        }

        // ------------------------------------------------------------------ building

        TMP_Text Text(string name, Transform parent, string s, float size, TextAlignmentOptions align, Vector2 pos, Vector2 box, Vector2 anchor)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = box;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; if (fontMat != null) t.fontSharedMaterial = fontMat;
            t.text = s; t.fontSize = size; t.alignment = align; t.color = Ink; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.characterSpacing = 1f;
            return t;
        }

        static Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Color c, Vector2 anchor)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        Bar NewBar(string name, string label, float y)
        {
            var b = new Bar();
            var bl = Vector2.zero;
            b.label = Text(name + "Label", root, label, 18, TextAlignmentOptions.MidlineLeft, new Vector2(54, y), new Vector2(54, 24), bl);
            var back = Box(name + "Back", root, new Vector2(112, y + 9), new Vector2(200, 6), Faint, bl);
            var shade = Box(name + "Shade", root, new Vector2(111, y + 8), new Vector2(202, 8), new Color(0, 0, 0, .35f), bl); shade.transform.SetSiblingIndex(back.transform.GetSiblingIndex());
            b.fill = Box(name + "Fill", back.transform, Vector2.zero, Vector2.zero, Ink, Vector2.zero);
            var fr = b.fill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(1, 1); fr.offsetMin = fr.offsetMax = Vector2.zero;
            b.value = Text(name + "Value", root, "100", 18, TextAlignmentOptions.MidlineLeft, new Vector2(324, y), new Vector2(160, 24), bl);
            return b;
        }

        Hint NewHint(string name, string key, ref float x)
        {
            var h = new Hint();
            h.rect = new GameObject(name + "Hint", typeof(RectTransform)).GetComponent<RectTransform>(); h.rect.SetParent(root, false);
            h.rect.anchorMin = h.rect.anchorMax = h.rect.pivot = Vector2.zero; h.rect.anchoredPosition = new Vector2(x, 44); h.rect.sizeDelta = new Vector2(10, 28);
            h.cap = Box("Cap", h.rect, Vector2.zero, new Vector2(28, 28), new Color(.93f, .95f, .93f, .14f), Vector2.zero);
            Box("Edge", h.cap.transform, Vector2.zero, new Vector2(28, 2), new Color(.93f, .95f, .93f, .35f), Vector2.zero);
            h.key = Text("Key", h.cap.transform, key, 17, TextAlignmentOptions.Center, Vector2.zero, new Vector2(28, 28), Vector2.zero);
            h.key.fontStyle = FontStyles.Bold;
            h.label = Text("Label", h.rect, "", 17, TextAlignmentOptions.MidlineLeft, new Vector2(36, 0), new Vector2(200, 28), Vector2.zero);
            h.badge = Text("Badge", h.rect, "", 15, TextAlignmentOptions.MidlineLeft, new Vector2(36, 0), new Vector2(160, 28), Vector2.zero);
            h.badge.color = Warn;
            return h;
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (hud == null) return;
            bool blink = Mathf.Repeat(Time.unscaledTime, .9f) < .55f;

            float hp = hud.health != null && hud.health.MaxHealth > 0 ? Mathf.Clamp01((float)hud.health.CurrentHealth / hud.health.MaxHealth) : 1f;
            float h2o = hud.hydration != null && hud.hydration.MaximumHydration > 0 ? Mathf.Clamp01(hud.hydration.CurrentHydration / hud.hydration.MaximumHydration) : 1f;
            Drive(vital, hp, hud.health != null ? hud.health.CurrentHealth : 100, .3f, .55f, blink);
            Drive(water, h2o, hud.hydration != null ? Mathf.CeilToInt(hud.hydration.CurrentHydration) : 100, .2f, .4f, blink);

            // objective: tag only while a new directive is announced
            if (hud.objectiveTag != null)
            {
                bool fresh = hud.objectiveTag.text == "NEW DIRECTIVE";
                hud.objectiveTag.gameObject.SetActive(fresh);
                if (hud.objectiveBar != null) { hud.objectiveBar.rectTransform.anchoredPosition = new Vector2(54, -124); hud.objectiveBar.rectTransform.sizeDelta = new Vector2(3, fresh ? 58 : 30); }
                hud.objectiveTag.rectTransform.anchoredPosition = new Vector2(68, -122);
                hud.objectiveText.rectTransform.anchoredPosition = new Vector2(68, fresh ? -146 : -124);
                if (hud.valveText != null) hud.valveText.rectTransform.anchoredPosition = new Vector2(68, fresh ? -184 : -160);
            }

            float x = 54f;
            // [F] flashlight: always shown, says whether it is on (dim before it is found)
            bool owned = torch != null && torch.Owned, on = owned && torch.torch != null && torch.torch.enabled;
            SetHint(flash, owned ? (on ? "손전등 켜짐" : "손전등 꺼짐") : "손전등 없음", owned ? 1f : .45f, "", ref x);
            // [J] case log, with the number of unread records
            int unread = IncidentLog.Current != null ? IncidentLog.Current.UnreadCount : 0;
            SetHint(log, "사건일지", 1f, unread > 0 ? (blink ? "● 새 기록 " + unread : "  새 기록 " + unread) : "", ref x);
            // [R] reload only when it matters
            var ammo = hud.ammo;
            bool low = ammo != null && !ammo.IsReloading && ammo.Magazine <= Mathf.Max(2, ammo.MagazineCapacity / 4) && ammo.Reserve > 0;
            reload.rect.gameObject.SetActive(low);
            if (low) SetHint(reload, ammo.Magazine == 0 ? "재장전 — 탄창 비었음" : "재장전", 1f, "", ref x);
        }

        void Drive(Bar b, float ratio, int value, float danger, float warn, bool blink)
        {
            b.shown = Mathf.MoveTowards(b.shown, ratio, Time.unscaledDeltaTime * 1.6f);
            b.fill.rectTransform.anchorMax = new Vector2(b.shown, 1f);
            var c = ratio <= danger ? (blink ? Danger : Danger * new Color(1, 1, 1, .5f)) : ratio <= warn ? Warn : Ink;
            b.fill.color = c;
            b.value.text = value.ToString();
            b.value.color = ratio <= warn ? c : Ink * new Color(1, 1, 1, .75f);
            b.label.color = ratio <= danger ? c : Ink * new Color(1, 1, 1, .75f);
        }

        void SetHint(Hint h, string label, float alpha, string badge, ref float x)
        {
            h.rect.anchoredPosition = new Vector2(x, 44);
            h.label.text = label; h.label.alpha = .85f * alpha; h.key.alpha = alpha;
            h.label.ForceMeshUpdate();
            float w = 36 + h.label.preferredWidth;
            h.badge.text = badge;
            if (badge.Length > 0) { h.badge.rectTransform.anchoredPosition = new Vector2(w + 10, 0); h.badge.ForceMeshUpdate(); w += 10 + h.badge.preferredWidth; }
            x += w + 26;
        }
    }
}
