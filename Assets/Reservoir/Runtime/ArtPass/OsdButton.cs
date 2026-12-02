using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Reservoir
{
    /// <summary>
    /// Body camera OSD menu entry: hovering selects it (mouse and keyboard/pad share one cursor),
    /// the focused entry shows a caret and a faint highlight, idle entries are dimmed, disabled ones fade further.
    /// Only colours and the caret change, so labels other scripts rewrite (settings values) are left alone.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class OsdButton : MonoBehaviour, IPointerEnterHandler
    {
        public TMP_Text label;
        public Graphic caret;
        public Graphic highlight;

        static readonly Color Focus = new Color(.96f, .97f, .95f, 1f);
        static readonly Color Idle = new Color(.93f, .95f, .93f, .62f);
        static readonly Color Off = new Color(.93f, .95f, .93f, .22f);

        Button button;
        float blend;

        bool wasFocused;

        void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(UiSounds.Confirm);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (button != null && button.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        void Update()
        {
            bool enabledEntry = button != null && button.IsInteractable();
            bool focused = enabledEntry && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            if (focused && !wasFocused && Time.timeSinceLevelLoad > .5f) UiSounds.Hover();
            wasFocused = focused;
            blend = Mathf.MoveTowards(blend, focused ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            if (label != null) label.color = enabledEntry ? Color.Lerp(Idle, Focus, blend) : Off;
            if (caret != null)
            {
                caret.enabled = blend > .01f;
                var c = caret.color; c.a = blend * (Mathf.Repeat(Time.unscaledTime, 1f) < .6f ? 1f : .55f); caret.color = c;
            }
            if (highlight != null) { var c = highlight.color; c.a = blend * .05f; highlight.color = c; }
        }
    }
}
