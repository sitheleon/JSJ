using System.Linq; using UnityEngine; using TMPro; using Reservoir;
var ui = Object.FindAnyObjectByType<SessionUI>(FindObjectsInactive.Include);
var b = ui.endingMain; var cs = ui.ending.GetComponentInParent<UnityEngine.UI.CanvasScaler>(true);
var h = ui.ending.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Heading");
return $"scaler {cs?.referenceResolution} mode {cs?.uiScaleMode} | btn transition {b.transition} colors n{b.colors.normalColor} h{b.colors.highlightedColor} s{b.colors.selectedColor} sprite {(b.image.sprite!=null?b.image.sprite.name:"none")} | label col {b.GetComponentInChildren<TMP_Text>().color} font {b.GetComponentInChildren<TMP_Text>().font.name} | heading font {h.font.name} | btn comps {string.Join(",", b.GetComponents<Component>().Select(c=>c.GetType().Name))}";
