#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// Lays out a sign in pixel space (top-left origin) with UGUI + TMP, renders it to a texture, then weathers it
    /// (yellowing, grime, rust drips, scratches, paper folds) so it reads as something that has hung in a basement for years.
    /// </summary>
    public sealed class SignagePainter : IDisposable
    {
        public readonly int W, H;
        readonly GameObject root; readonly RectTransform canvas; readonly Camera cam; readonly RenderTexture rt;
        static TMP_FontAsset font;
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static readonly Color Navy = Hex("1E3A6B"), Green = Hex("0F7A43"), Red = Hex("C4161C"), Yellow = Hex("F5C400"), Black = Hex("1A1A1A"),
            White = Hex("F7F7F2"), Paper = Hex("F3F0E6"), Grey = Hex("6E6E6E"), Blue = Hex("1F5FAF"), Ink = Hex("232323"), Pen = Hex("1D2E6B"), Orange = Hex("E0661B");
        public static Color Hex(string s) { ColorUtility.TryParseHtmlString("#" + s, out var c); return c; }

        public SignagePainter(int width, int height, Color background)
        {
            W = width; H = height;
            if (font == null) font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");
            root = new GameObject("SignPainter") { hideFlags = HideFlags.HideAndDontSave, layer = 5 };
            cam = new GameObject("SignCam") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            cam.transform.SetParent(root.transform, false);
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background; cam.cullingMask = 1 << 5; cam.enabled = false;
            cam.nearClipPlane = .01f; cam.farClipPlane = 10f; cam.transform.position = new Vector3(5000, 5000, -5);
            var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = false;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var cgo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)) { layer = 5 };
            cgo.transform.SetParent(root.transform, false);
            var c = cgo.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1; c.pixelPerfect = false;
            canvas = (RectTransform)cgo.transform;
        }

        RectTransform R(string name, float x, float y, float w, float h, RectTransform parent = null)
        {
            var g = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)g.transform; r.SetParent(parent != null ? parent : canvas, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public Image Box(float x, float y, float w, float h, Color c) { var i = R("Box", x, y, w, h).gameObject.AddComponent<Image>(); i.color = c; return i; }
        public void Frame(float x, float y, float w, float h, float t, Color c) { Box(x, y, w, t, c); Box(x, y + h - t, w, t, c); Box(x, y, t, h, c); Box(x + w - t, y, t, h, c); }
        /// <summary>Hazard stripes clipped to the band.</summary>
        public void Stripes(float x, float y, float w, float h, Color a, Color b)
        {
            var band = R("Stripes", x, y, w, h); band.gameObject.AddComponent<Image>().color = a; band.gameObject.AddComponent<RectMask2D>();
            for (float sx = -h; sx < w + h; sx += h * .9f)
            {
                var st = R("Stripe", 0, 0, h * .42f, h * 2.2f, band); st.pivot = new Vector2(.5f, .5f); st.anchoredPosition = new Vector2(sx, -h / 2); st.localRotation = Quaternion.Euler(0, 0, 40);
                st.gameObject.AddComponent<Image>().color = b;
            }
        }

        public void HLine(float x, float y, float w, float t, Color c) => Box(x, y - t / 2, w, t, c);
        public void VLine(float x, float y, float h, float t, Color c) => Box(x - t / 2, y, t, h, c);

        public TMP_Text Text(float x, float y, float w, float h, string s, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool bold = false, float spacing = 0, float lineSpacing = 0, float rot = 0)
        {
            var r = R("Text", x, y, w, h);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = align; t.characterSpacing = spacing; t.lineSpacing = lineSpacing;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false;
            if (rot != 0) r.localRotation = Quaternion.Euler(0, 0, rot);
            return t;
        }

        /// <summary>Handwriting-ish: ballpoint colour, slight tilt and uneven baseline.</summary>
        public TMP_Text Hand(float x, float y, float w, float h, string s, float size, float rot = -2f, Color? c = null)
        {
            var t = Text(x, y, w, h, s, size, c ?? Pen, TextAlignmentOptions.TopLeft, false, -1, 6, rot);
            t.fontStyle = FontStyles.Italic; return t;
        }

        public Image Pict(string kind, float x, float y, float w, float h, Color c)
        {
            var i = R("Pict", x, y, w, h).gameObject.AddComponent<Image>(); i.sprite = Sprite(kind); i.color = c; i.preserveAspect = true; return i;
        }

        public void Circle(float cx, float cy, float r, Color c) => Pict("disc", cx - r, cy - r, r * 2, r * 2, c);
        public void Ring(float cx, float cy, float r, Color c) => Pict("ringPlain", cx - r, cy - r, r * 2, r * 2, c);
        public void NoSign(float x, float y, float s, Color c) => Pict("ring", x, y, s, s, c);

        /// <summary>Renders, weathers and returns the pixels.</summary>
        public Texture2D Bake(float grime, int seed, bool paper, bool metal)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var t in root.GetComponentsInChildren<TMP_Text>()) t.ForceMeshUpdate();
            BodycamPass.Render(cam, rt);
            var tex = BodycamPass.Read(rt);
            Weather(tex, grime, seed, paper, metal);
            return tex;
        }

        /// <summary>Renders without weathering (for decals that derive alpha from the pixels).</summary>
        public Texture2D BakeRaw()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var t in root.GetComponentsInChildren<TMP_Text>()) t.ForceMeshUpdate();
            BodycamPass.Render(cam, rt);
            return BodycamPass.Read(rt);
        }

        public void Dispose() { cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(root); }

        // ------------------------------------------------------------------ weathering

        static float Fbm(float x, float y, int o = 5) { float s = 0, a = .5f, f = 1; for (int i = 0; i < o; i++) { s += a * Mathf.PerlinNoise(x * f + 31.7f, y * f + 11.3f); a *= .5f; f *= 2.07f; } return s; }

        static void Weather(Texture2D tex, float grime, int seed, bool paper, bool metal)
        {
            var rnd = new System.Random(seed); int w = tex.width, h = tex.height; var px = tex.GetPixels();
            float ox = (float)rnd.NextDouble() * 100, oy = (float)rnd.NextDouble() * 100;
            var aged = paper ? new Color(.92f, .87f, .74f) : new Color(.9f, .86f, .76f);
            // Rust / water drips from the top edge (metal and acrylic plates on damp walls).
            var drips = new List<(float x, float len, float wid)>();
            int nd = metal ? rnd.Next(3, 7) : paper ? 0 : rnd.Next(1, 4);
            for (int i = 0; i < nd; i++) drips.Add(((float)rnd.NextDouble(), .15f + (float)rnd.NextDouble() * .55f, .004f + (float)rnd.NextDouble() * .012f));
            var scratches = new List<(Vector2 a, Vector2 b)>();
            for (int i = 0; i < (metal ? 9 : paper ? 0 : 4); i++) { var a = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble()); scratches.Add((a, a + new Vector2((float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f) * .25f)); }
            float foldY = paper ? .3f + (float)rnd.NextDouble() * .4f : -1, foldX = paper ? .35f + (float)rnd.NextDouble() * .3f : -1;
            float aspect = (float)w / h;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)h; // v: 0 bottom, 1 top
                    var c = px[y * w + x];
                    float lum = c.r * .3f + c.g * .59f + c.b * .11f;
                    // fade & yellowing (stronger on light areas)
                    c = Color.Lerp(c, new Color(lum, lum, lum), grime * .18f);
                    c = Color.Lerp(c, c * aged * 1.06f, grime * .55f * lum);
                    // grime clouds, heavier toward the bottom and edges
                    float n = Fbm(u * 4 * aspect + ox, v * 4 + oy);
                    float edge = Mathf.Clamp01(1 - Mathf.Min(Mathf.Min(u, 1 - u) * aspect, Mathf.Min(v, 1 - v)) * 9f);
                    float dirt = Mathf.Clamp01((n - .42f) * 2.2f) * (.45f + .55f * (1 - v)) + edge * .55f;
                    c = Color.Lerp(c, c * new Color(.55f, .5f, .42f), dirt * grime * .55f);
                    // fine speckle
                    float sp = Mathf.PerlinNoise(u * 180 + ox, v * 180 * (1 / aspect) + oy);
                    if (sp > .78f) c *= 1 - (sp - .78f) * 1.6f * grime;
                    // drips
                    foreach (var d in drips)
                    {
                        float dx = Mathf.Abs(u - d.x - Mathf.Sin(v * 20) * .002f);
                        if (dx < d.wid && v > 1 - d.len) { float k = (1 - dx / d.wid) * Mathf.Clamp01((v - (1 - d.len)) / d.len); c = Color.Lerp(c, metal ? new Color(.45f, .27f, .14f) : new Color(.5f, .45f, .35f), k * .45f * grime); }
                    }
                    // scratches
                    foreach (var s in scratches)
                    {
                        var p = new Vector2(u, v); var ab = s.b - s.a; float t = Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / ab.sqrMagnitude);
                        float dd = (p - (s.a + ab * t)).magnitude * w;
                        if (dd < 1.2f) c = Color.Lerp(c, new Color(.85f, .85f, .82f), .35f * grime);
                    }
                    // paper: fold creases, corner shadows
                    if (paper)
                    {
                        float fy = Mathf.Abs(v - foldY) * h, fx = Mathf.Abs(u - foldX) * w;
                        if (fy < 3) c *= 1 - (3 - fy) / 3 * .12f;
                        if (fx < 2) c *= 1 - (2 - fx) / 2 * .06f;
                    }
                    c.a = 1;
                    px[y * w + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
        }

        // ------------------------------------------------------------------ procedural pictograms (white masks, tinted by Image.color)

        static Sprite Sprite(string kind)
        {
            if (sprites.TryGetValue(kind, out var s) && s != null) return s;
            const int N = 256; var a = new float[N * N];
            void Stroke(float x0, float y0, float x1, float y1, float r) { for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { var p = new Vector2(x + .5f, y + .5f) / N; var A = new Vector2(x0, y0); var B = new Vector2(x1, y1); var ab = B - A; float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - A, ab) / ab.sqrMagnitude) : 0; float d = (p - (A + ab * t)).magnitude; a[y * N + x] = Mathf.Max(a[y * N + x], Mathf.Clamp01((r - d) * N + .5f)); } }
            void Disc(float cx, float cy, float r) => Stroke(cx, cy, cx, cy, r);
            void Poly(params Vector2[] pts) { for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float cov = 0; for (int sy = 0; sy < 3; sy++) for (int sx = 0; sx < 3; sx++) { var p = new Vector2(x + (sx + .5f) / 3, y + (sy + .5f) / 3) / N; bool inside = false; for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++) if ((pts[i].y > p.y) != (pts[j].y > p.y) && p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside; if (inside) cov += 1 / 9f; } a[y * N + x] = Mathf.Max(a[y * N + x], cov); } }
            void Clear(Func<float, float, bool> f) { for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) if (f((x + .5f) / N, (y + .5f) / N)) a[y * N + x] = 0; }
            Vector2 V(float x, float y) => new Vector2(x, y);
            switch (kind)
            {
                case "disc": Disc(.5f, .5f, .48f); break;
                case "ring": for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = (new Vector2(x + .5f, y + .5f) / N - V(.5f, .5f)).magnitude; a[y * N + x] = Mathf.Clamp01((.48f - d) * N) * Mathf.Clamp01((d - .38f) * N); } Stroke(.22f, .78f, .78f, .22f, .05f); break;
                case "ringPlain": for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = (new Vector2(x + .5f, y + .5f) / N - V(.5f, .5f)).magnitude; a[y * N + x] = Mathf.Clamp01((.48f - d) * N) * Mathf.Clamp01((d - .41f) * N); } break;
                case "triangle": Poly(V(.5f, .95f), V(.03f, .1f), V(.97f, .1f)); break;
                case "triangleInner": Poly(V(.5f, .82f), V(.13f, .17f), V(.87f, .17f)); break;
                case "excl": Poly(V(.44f, .72f), V(.56f, .72f), V(.535f, .38f), V(.465f, .38f)); Disc(.5f, .28f, .055f); break;
                case "bolt": Poly(V(.56f, .78f), V(.36f, .44f), V(.5f, .46f), V(.42f, .2f), V(.66f, .54f), V(.52f, .52f), V(.62f, .78f)); break;
                case "runner":
                    Disc(.62f, .82f, .07f);
                    Stroke(.58f, .7f, .48f, .46f, .055f); Stroke(.57f, .66f, .74f, .6f, .04f); Stroke(.74f, .6f, .8f, .7f, .035f);
                    Stroke(.57f, .66f, .4f, .62f, .04f); Stroke(.4f, .62f, .34f, .5f, .035f);
                    Stroke(.48f, .46f, .64f, .32f, .045f); Stroke(.64f, .32f, .6f, .12f, .042f);
                    Stroke(.48f, .46f, .34f, .3f, .045f); Stroke(.34f, .3f, .18f, .26f, .042f); break;
                case "door": Poly(V(.05f, .05f), V(.05f, .95f), V(.4f, .95f), V(.4f, .05f)); Clear((x, y) => x > .1f && x < .35f && y > .1f && y < .9f); break;
                case "cigarette": Poly(V(.18f, .44f), V(.82f, .44f), V(.82f, .56f), V(.18f, .56f)); Stroke(.72f, .6f, .76f, .75f, .02f); break;
                case "cctv": Poly(V(.18f, .55f), V(.68f, .7f), V(.74f, .52f), V(.24f, .37f)); Poly(V(.68f, .7f), V(.82f, .74f), V(.86f, .58f), V(.74f, .52f)); Stroke(.4f, .45f, .4f, .2f, .035f); Stroke(.28f, .2f, .52f, .2f, .04f); break;
                case "extinguisher": Poly(V(.38f, .08f), V(.62f, .08f), V(.62f, .62f), V(.38f, .62f)); Disc(.5f, .62f, .12f); Poly(V(.44f, .7f), V(.56f, .7f), V(.56f, .8f), V(.44f, .8f)); Stroke(.5f, .8f, .74f, .84f, .03f); Stroke(.62f, .55f, .76f, .4f, .025f); Stroke(.76f, .4f, .74f, .22f, .025f); break;
                case "drop": Disc(.5f, .36f, .24f); Poly(V(.5f, .92f), V(.27f, .45f), V(.73f, .45f)); break;
                case "flame": Poly(V(.5f, .92f), V(.3f, .55f), V(.28f, .3f), V(.4f, .12f), V(.6f, .12f), V(.72f, .3f), V(.7f, .5f), V(.6f, .62f), V(.58f, .45f), V(.5f, .62f)); break;
                case "biohazard": for (int k = 0; k < 3; k++) { float ang = Mathf.PI / 2 + k * Mathf.PI * 2 / 3; Disc(.5f + Mathf.Cos(ang) * .2f, .5f + Mathf.Sin(ang) * .2f, .17f); } Clear((x, y) => { for (int k = 0; k < 3; k++) { float ang = Mathf.PI / 2 + k * Mathf.PI * 2 / 3; if ((new Vector2(x, y) - new Vector2(.5f + Mathf.Cos(ang) * .26f, .5f + Mathf.Sin(ang) * .26f)).magnitude < .11f) return true; } return (new Vector2(x, y) - new Vector2(.5f, .5f)).magnitude < .06f; }); break;
                case "tape": for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) a[y * N + x] = .55f + .1f * Mathf.PerlinNoise(x * .08f, y * .08f); break;
                case "arrowR": Poly(V(.08f, .4f), V(.6f, .4f), V(.6f, .2f), V(.95f, .5f), V(.6f, .8f), V(.6f, .6f), V(.08f, .6f)); break;
                case "arrowU": Poly(V(.4f, .05f), V(.4f, .6f), V(.2f, .6f), V(.5f, .95f), V(.8f, .6f), V(.6f, .6f), V(.6f, .05f)); break;
            }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var cols = new Color32[N * N]; for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a[i]) * 255));
            t.SetPixels32(cols); t.Apply();
            s = UnityEngine.Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100); s.hideFlags = HideFlags.HideAndDontSave;
            sprites[kind] = s; return s;
        }
    }
}
#endif
