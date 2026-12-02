#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Reservoir.Editor.SignagePainter;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 21: replaces the floating TMP labels of the final level with baked, weathered signage the way a Korean apartment
    /// complex's basement plant rooms look (wayfinding plates, KOSHA-style warning signs, fire-door stickers, 관리사무소 notices,
    /// inspection logs with handwriting, a supply diagram, valve tags, an evacuation map, CCTV / no-smoking signs...).
    /// Texts that scripts update at runtime (valve / pump / exit status) stay live TMP, set into status-display housings.
    /// </summary>
    public static class SignagePass
    {
        const string Folder = "Assets/_Game/Signage";
        const string Complex = "청솔마을 2단지";
        enum Kind { Acrylic, Metal, Paper, Glow }

        [MenuItem("Reservoir/STEP 21/Apply Apartment Signage")]
        static void Menu() => Debug.Log(Apply());

        // ================================================================== designs

        static void Wayfinding(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, Navy);
            p.Circle(150, 175, 112, White); p.Text(38, 100, 224, 160, "B2", 118, Navy, TextAlignmentOptions.Center, true);
            p.Text(300, 50, 1000, 80, "지하 2층  기계·급수 설비 구역", 60, White, TextAlignmentOptions.TopLeft, true, 2);
            p.Text(302, 128, 1000, 40, "B2  MECHANICAL & WATER SUPPLY AREA", 27, new Color(.78f, .84f, .93f), TextAlignmentOptions.TopLeft, false, 4);
            p.HLine(300, 196, 1240, 3, new Color(1, 1, 1, .6f));
            string[] rows = { "저수조실 (임시 저류실)", "급수 제어실 · 가압펌프실", "전기실 · 비상발전기실" };
            string[] en = { "Water Tank Room", "Pump Control Room", "Electrical Room" };
            for (int i = 0; i < 3; i++)
            {
                float y = 222 + i * 92;
                p.Text(300, y, 800, 60, rows[i], 46, White, TextAlignmentOptions.TopLeft, true);
                p.Text(1000, y + 12, 400, 40, en[i], 26, new Color(.78f, .84f, .93f));
                var ar = p.Pict("arrowR", 1400, y - 4, 120, 64, White); ar.rectTransform.pivot = new Vector2(.5f, .5f); ar.rectTransform.anchoredPosition = new Vector2(1460, -(y + 28)); ar.rectTransform.localRotation = Quaternion.Euler(0, 0, i == 2 ? 180 : 0);
            }
            p.Box(0, p.H - 64, p.W, 64, new Color(.08f, .17f, .33f));
            p.Text(40, p.H - 52, 1500, 40, Complex + " 관리사무소   ·   시설 문의 ☎ 관리실 내선 201   ·   B2-기계실 MR-02", 25, new Color(.85f, .88f, .93f));
        }

        static void Stripes(SignagePainter p, float y, float h, Color a, Color b) => p.Stripes(0, y, p.W, h, a, b);

        static void TankRoom(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White);
            p.Box(0, 0, p.W, 120, Green);
            p.Pict("drop", 34, 18, 84, 84, White);
            p.Text(140, 26, 1200, 80, "상수도 시설   |   저수조실  No.2", 52, White, TextAlignmentOptions.TopLeft, true, 2);
            p.Text(60, 160, 1400, 90, "임시 저류실", 92, Ink, TextAlignmentOptions.TopLeft, true, 6);
            p.Text(64, 262, 900, 40, "TEMPORARY STORAGE  ·  TANK R-02", 28, Grey, TextAlignmentOptions.TopLeft, false, 3);
            p.Text(60, 318, 1450, 100, "· 출입 시 관리사무소 승인 필요       · 위생복 · 위생화 착용\n· 음식물 및 이물질 반입 금지          · 작업 후 출입문 반드시 시정", 30, Ink, TextAlignmentOptions.TopLeft, false, 0, 18);
            Stripes(p, p.H - 120, 120, Yellow, Black);
            p.Box(260, p.H - 104, 1060, 88, Yellow);
            p.Pict("triangle", 280, p.H - 100, 80, 80, Black); p.Pict("triangleInner", 280, p.H - 100, 80, 80, Yellow); p.Pict("excl", 280, p.H - 100, 80, 80, Black);
            p.Text(380, p.H - 92, 940, 80, "현재 오염수 유입  —  수중 접근 · 접촉 주의", 40, Black, TextAlignmentOptions.TopLeft, true);
        }

        static void TankPlate(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, new Color(.72f, .73f, .74f));
            p.Frame(18, 18, p.W - 36, p.H - 36, 4, new Color(.35f, .36f, .37f));
            foreach (var c in new[] { new Vector2(40, 40), new Vector2(p.W - 40, 40), new Vector2(40, p.H - 40), new Vector2(p.W - 40, p.H - 40) }) { p.Circle(c.x, c.y, 13, new Color(.45f, .46f, .47f)); p.Circle(c.x, c.y, 6, new Color(.25f, .26f, .27f)); }
            p.Text(0, 46, p.W, 70, "저 수 조   명 판", 54, Black, TextAlignmentOptions.Top, true, 8);
            string[,] rows = { { "관리번호", "R-02  (저수조 2호)" }, { "용    량", "120 ㎥  (유효 108 ㎥)" }, { "재    질", "SMC 조립식 패널 1.0 × 1.0 m" }, { "설치일자", "2009. 03. 17" }, { "최종청소", "2026. 05. 14   (위생필증 제26-0514호)" }, { "관리책임", Complex + " 관리사무소" } };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = 140 + i * 66;
                p.HLine(60, y + 58, p.W - 120, 2, new Color(.4f, .41f, .42f));
                p.Text(70, y + 8, 230, 50, rows[i, 0], 34, Black, TextAlignmentOptions.TopLeft, true);
                p.Text(310, y + 8, p.W - 360, 50, rows[i, 1], 34, Black);
            }
            p.Ring(p.W - 190, p.H - 150, 92, new Color(.78f, .1f, .1f, .85f));
            p.Text(p.W - 290, p.H - 188, 200, 80, "음용\n금지", 40, new Color(.78f, .1f, .1f, .9f), TextAlignmentOptions.Center, true, 0, -10, 12);
            p.Hand(70, p.H - 108, 700, 70, "11/23  오염수 임시 저장중 — 사용X", 40, -3, new Color(.75f, .08f, .06f));
        }

        static void ControlRoom(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White);
            p.Box(0, 0, p.W, 140, Navy);
            p.Text(40, 22, 160, 100, "03", 92, White, TextAlignmentOptions.TopLeft, true);
            p.Text(210, 26, 1200, 70, "급수 제어실  (가압펌프실)", 60, White, TextAlignmentOptions.TopLeft, true, 2);
            p.Text(212, 96, 1200, 40, "PUMP CONTROL ROOM", 26, new Color(.78f, .84f, .93f), TextAlignmentOptions.TopLeft, false, 5);
            var l = p.Pict("arrowR", 50, 172, 90, 56, Navy); l.rectTransform.pivot = new Vector2(.5f, .5f); l.rectTransform.anchoredPosition = new Vector2(95, -200); l.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            p.Text(160, 172, 760, 60, "밸브 A  ·  여과실 (05)", 44, Ink, TextAlignmentOptions.TopLeft, true); p.Text(840, 180, 680, 50, "Valve A / Filtration Room", 30, Grey);
            p.Pict("arrowR", 50, 252, 90, 56, Navy); p.Text(160, 252, 760, 60, "밸브 B  ·  배관실 (06)", 44, Ink, TextAlignmentOptions.TopLeft, true); p.Text(840, 260, 680, 50, "Valve B / Piping Room", 30, Grey);
            p.Pict("arrowU", 66, 326, 60, 60, Navy); p.Text(160, 332, 760, 60, "메인 가압펌프  P-01", 44, Ink, TextAlignmentOptions.TopLeft, true); p.Text(840, 340, 680, 50, "Main Booster Pump", 30, Grey);
            p.Box(0, p.H - 74, p.W, 74, Yellow);
            p.Text(40, p.H - 62, p.W - 80, 56, "펌프 가동 중 손대지 마십시오   ·   점검 시 반드시 MCC-B2 전원 차단 후 작업", 32, Black, TextAlignmentOptions.TopLeft, true);
        }

        static void Wing(SignagePainter p, string num, string name, string sub, bool left, string warning)
        {
            p.Box(0, 0, p.W, p.H, Navy);
            var a = p.Pict("arrowR", left ? 30 : p.W - 190, 70, 160, 110, White);
            if (left) { a.rectTransform.pivot = new Vector2(.5f, .5f); a.rectTransform.anchoredPosition = new Vector2(110, -125); a.rectTransform.localRotation = Quaternion.Euler(0, 0, 180); }
            float x = left ? 220 : 50;
            p.Text(x, 40, 200, 120, num, 104, White, TextAlignmentOptions.TopLeft, true);
            p.Text(x + 190, 52, 700, 90, name, 78, White, TextAlignmentOptions.TopLeft, true, 4);
            p.Text(x + 4, 170, 900, 50, sub, 34, new Color(.8f, .86f, .95f));
            if (warning != null) { p.Box(0, p.H - 70, p.W, 70, Yellow); p.Text(30, p.H - 60, p.W - 60, 50, warning, 34, Black, TextAlignmentOptions.Center, true); }
        }

        static void ExitPlate(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, new Color(.05f, .62f, .3f));
            p.Box(18, 18, p.W - 36, p.H - 36, new Color(.08f, .7f, .36f));
            p.Box(46, 44, 120, p.H - 88, White); p.Box(62, 60, 88, p.H - 120, new Color(.08f, .7f, .36f));
            p.Pict("runner", 96, 44, p.H - 88, p.H - 88, White);
            p.Text(420, 40, 560, 150, "비상구", 124, White, TextAlignmentOptions.TopLeft, true, 10);
            p.Text(430, 214, 560, 80, "EXIT", 70, White, TextAlignmentOptions.TopLeft, true, 18);
        }

        static void ExitGuide(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, new Color(.08f, .7f, .36f));
            p.Pict("runner", 26, 20, p.H - 40, p.H - 40, White);
            p.Text(p.H, 30, 500, 140, "비상구", 110, White, TextAlignmentOptions.TopLeft, true, 8);
            p.Pict("arrowU", p.W - 200, 26, 150, p.H - 52, White);
        }

        static void FireDoor(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White);
            p.Box(0, 0, p.W, 170, Red);
            p.Pict("flame", 30, 24, 120, 120, White);
            p.Text(160, 30, p.W - 200, 120, "방  화  문", 100, White, TextAlignmentOptions.TopLeft, true, 12);
            p.Text(50, 210, p.W - 100, 260, "이 문은 화재 시 연기와 불길의 확산을 막아주는 방화문입니다.\n<b>항상 닫아 두시고</b>, 문 앞에 물건을 쌓아 두지 마십시오.", 40, Ink, TextAlignmentOptions.TopLeft, false, 0, 22);
            p.HLine(50, 470, p.W - 100, 3, Red);
            p.Text(50, 492, p.W - 100, 120, "※ 「소방시설 설치 및 관리에 관한 법률」에 따라 방화문을 훼손하거나\n   열린 상태로 고정(말발굽 · 끈 등)하는 경우 과태료가 부과됩니다.", 27, Grey, TextAlignmentOptions.TopLeft, false, 0, 14);
            p.Text(50, p.H - 70, p.W - 100, 50, "관할 소방서  ·  " + Complex + " 관리사무소", 28, Red, TextAlignmentOptions.TopRight, true);
        }

        static void Warning(SignagePainter p, string pict, string head, string band, string body, string foot)
        {
            p.Box(0, 0, p.W, p.H, White);
            p.Box(0, 0, p.W, p.H * .52f, Yellow);
            float s = p.H * .36f;
            p.Pict("triangle", (p.W - s) / 2, 24, s, s, Black); p.Pict("triangleInner", (p.W - s) / 2, 24, s, s, Yellow); p.Pict(pict, (p.W - s) / 2, 24, s, s, Black);
            p.Text(0, 30 + s, p.W, 90, head, 72, Black, TextAlignmentOptions.Top, true, 10);
            p.Box(0, p.H * .52f, p.W, 100, Black);
            p.Text(0, p.H * .52f + 16, p.W, 80, band, 60, White, TextAlignmentOptions.Top, true, 18);
            p.Text(40, p.H * .52f + 130, p.W - 80, 220, body, 34, Ink, TextAlignmentOptions.Top, true, 0, 16);
            p.Text(40, p.H - 64, p.W - 80, 50, foot, 26, Grey, TextAlignmentOptions.Top);
        }

        static void InspectionLog(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, Paper);
            p.Text(0, 50, p.W, 70, "저수조 위생점검 기록부", 52, Ink, TextAlignmentOptions.Top, true, 6);
            p.Text(0, 120, p.W, 40, "2026년 11월   ·   " + Complex + " 관리사무소 시설팀", 24, Grey, TextAlignmentOptions.Top);
            // approval boxes
            string[] ap = { "담당", "과장", "소장" };
            for (int i = 0; i < 3; i++) { float x = p.W - 300 + i * 92; p.Frame(x, 170, 92, 110, 2, Ink); p.HLine(x, 206, 92, 2, Ink); p.Text(x, 174, 92, 30, ap[i], 22, Ink, TextAlignmentOptions.Top); }
            p.Ring(p.W - 254, 246, 30, new Color(.8f, .1f, .1f, .85f)); p.Text(p.W - 286, 230, 64, 40, "이", 26, new Color(.8f, .1f, .1f), TextAlignmentOptions.Top, true);
            p.Ring(p.W - 162, 246, 30, new Color(.8f, .1f, .1f, .85f)); p.Text(p.W - 194, 230, 64, 40, "정", 26, new Color(.8f, .1f, .1f), TextAlignmentOptions.Top, true);
            string[] head = { "점검일", "수위(%)", "잔류염소\n(mg/L)", "탁도\n(NTU)", "이상유무", "점검자" };
            float[] cw = { 120, 110, 130, 100, 150, 150 };
            float x0 = 40, y0 = 310, rh = 58; float tw = cw.Sum();
            p.Box(x0, y0, tw, 76, new Color(.86f, .86f, .82f));
            string[][] rows = {
                new[] { "11/02", "82", "0.42", "0.3", "정상", "김○○" }, new[] { "11/09", "80", "0.40", "0.2", "정상", "김○○" },
                new[] { "11/16", "79", "0.38", "0.3", "정상", "이○○" }, new[] { "11/20", "78", "0.35", "0.4", "정상", "이○○" },
                new[] { "11/22", "91", "0.05", "3.8", "이상", "이○○" }, new[] { "11/23", "—", "—", "—", "측정불가", "" },
                new[] { "", "", "", "", "", "" }, new[] { "", "", "", "", "", "" } };
            int nRows = rows.Length;
            p.Frame(x0, y0, tw, 76 + nRows * rh, 3, Ink);
            float cx = x0; for (int c = 0; c < cw.Length; c++) { if (c > 0) p.VLine(cx, y0, 76 + nRows * rh, 2, Ink); p.Text(cx, y0 + 6, cw[c], 70, head[c], 22, Ink, TextAlignmentOptions.Top, true, 0, -12); cx += cw[c]; }
            for (int r = 0; r < nRows; r++)
            {
                float y = y0 + 76 + r * rh; p.HLine(x0, y, tw, 2, Ink); cx = x0;
                for (int c = 0; c < cw.Length; c++) { var txt = rows[r][c]; if (txt.Length > 0) p.Hand(cx + 8, y + 10, cw[c] - 10, rh, txt, 28, UnityEngine.Random.Range(-3f, 2f), r >= 4 && c == 4 ? new Color(.75f, .08f, .06f) : (Color?)null); cx += cw[c]; }
            }
            float ny = y0 + 76 + nRows * rh + 30;
            p.Text(x0, ny, tw, 40, "※ 잔류염소 0.1 mg/L 미만 또는 탁도 0.5 NTU 초과 시 즉시 보고 (먹는물 수질기준)", 20, Grey);
            p.Hand(x0 + 10, ny + 52, tw, 80, "11/22 오후부터 수위 급상승, 물 색 탁하고 냄새남\n→ 업체 연락 요망 !!", 30, -2.5f, new Color(.75f, .08f, .06f));
            p.Hand(x0 + 30, ny + 150, tw, 70, "11/23 23:40  저수조실 안에서 긁는 소리 (경비 박)", 28, 1.5f);
        }

        static void Diagram(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White);
            p.Box(0, 0, p.W, 100, Navy);
            p.Text(40, 22, 1200, 70, "급 수 계 통 도", 54, White, TextAlignmentOptions.TopLeft, true, 10);
            p.Text(560, 36, 900, 50, "WATER SUPPLY DIAGRAM  ·  B2 MR-02", 28, new Color(.78f, .84f, .93f), TextAlignmentOptions.TopLeft, false, 4);
            var line = new Color(.12f, .4f, .8f);
            void Node(float x, float y, float w, float h, string t, string s, Color c) { p.Box(x, y, w, h, c); p.Frame(x, y, w, h, 3, Ink); p.Text(x, y + 14, w, 50, t, 32, Ink, TextAlignmentOptions.Top, true); p.Text(x, y + 58, w, 40, s, 22, Grey, TextAlignmentOptions.Top); }
            void Arrow(float x, float y) => p.Pict("arrowR", x - 30, y - 18, 40, 36, line);
            Node(40, 300, 220, 120, "상수도 인입", "시 수도 Ø100", new Color(.92f, .95f, 1f));
            p.HLine(260, 360, 80, 6, line); Arrow(340, 360);
            Node(345, 180, 230, 110, "저수조 R-01", "120 ㎥", new Color(.92f, .95f, 1f));
            Node(345, 420, 230, 110, "저수조 R-02", "120 ㎥  ※오염", new Color(1f, .9f, .88f));
            p.VLine(300, 235, 250, 6, line); p.HLine(300, 235, 45, 6, line); p.HLine(300, 475, 45, 6, line);
            p.HLine(575, 235, 120, 6, line); p.HLine(575, 475, 120, 6, line);
            Node(700, 160, 250, 120, "여과실  F-1~3", "밸브 A  (V-A)", new Color(.93f, .97f, .93f));
            Node(700, 420, 250, 120, "배관실", "밸브 B  (V-B)", new Color(.93f, .97f, .93f));
            p.HLine(950, 220, 100, 6, line); p.HLine(950, 480, 100, 6, line); p.VLine(1050, 220, 266, 6, line); p.HLine(1050, 350, 70, 6, line); Arrow(1120, 350);
            Node(1125, 290, 230, 120, "가압펌프 P-01", "15 kW · 380 V", new Color(1f, .97f, .88f));
            p.HLine(1355, 350, 90, 6, line); Arrow(1445, 350);
            Node(1450, 270, 120, 160, "각 동\n공급", "", new Color(.92f, .95f, 1f));
            p.Text(1440, 440, 160, 40, "101~108동", 22, Grey, TextAlignmentOptions.Top);
            p.Box(40, p.H - 90, p.W - 80, 2, Grey);
            p.Text(40, p.H - 78, p.W - 80, 60, "▬ 급수관 (청색)     ▲▼ 게이트 밸브     ※ 비상 시: 밸브 A·B 차단 → 펌프 정지 → 비상 출입구 전동잠금 해제", 24, Ink);
        }

        static void ValveTag(SignagePainter p, string id, string sys)
        {
            p.Box(0, 0, p.W, p.H, Yellow);
            p.Frame(10, 10, p.W - 20, p.H - 20, 5, Black);
            p.Circle(60, p.H / 2, 26, new Color(.3f, .3f, .3f)); p.Circle(60, p.H / 2, 14, new Color(.1f, .1f, .1f));
            p.Text(110, 26, 400, 140, id, 130, Black, TextAlignmentOptions.TopLeft, true);
            p.Text(470, 40, p.W - 500, 60, "급수 주밸브", 50, Black, TextAlignmentOptions.TopLeft, true);
            p.Text(470, 104, p.W - 500, 50, sys, 34, Black);
            p.HLine(110, 200, p.W - 140, 4, Black);
            p.Text(110, 218, p.W - 140, 50, "평상시 : 열림 (OPEN)", 38, Black, TextAlignmentOptions.TopLeft, true);
            p.Text(110, 272, p.W - 140, 50, "비상 시 시계방향으로 돌려 잠금", 32, Black);
        }

        /// <summary>Re-bakes only the controls posters (texture files in place; the scene keeps its materials).</summary>
        public static string RebakeControls()
        {
            int seed = 500, n = 0;
            foreach (var s in Specs().Where(q => q.id.StartsWith("controls")))
            {
                int pxW = s.px, pxH = Mathf.RoundToInt(s.px * s.h / s.w);
                Texture2D tex;
                using (var p = new SignagePainter(pxW, pxH, Color.white)) { s.draw(p); tex = p.Bake(.55f, seed++, true, false); }
                string texPath = Folder + "/sign_" + s.id + ".png";
                File.WriteAllBytes(texPath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate); n++;
            }
            return "controls posters rebaked: " + n;
        }

        static void Controls(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, new Color(.97f, .97f, .95f));
            p.Box(0, 0, p.W, 110, Blue);
            p.Text(40, 26, p.W - 80, 70, "시설 점검요원 행동 요령", 50, White, TextAlignmentOptions.TopLeft, true, 4);
            string[] lines = { "WASD   이동          SHIFT   달리기", "마우스   시점          E   조작 · 획득", "좌클릭   사격          R   재장전", "J   사건일지          F   손전등", "ESC   일시정지" };
            for (int i = 0; i < lines.Length; i++) p.Text(60, 150 + i * 66, p.W - 120, 60, lines[i], 38, Ink, TextAlignmentOptions.TopLeft, i < 5);
            p.Box(40, p.H - 130, p.W - 80, 90, new Color(1f, .93f, .8f));
            p.Text(60, p.H - 118, p.W - 120, 80, "※ 바디캠은 점검 종료 시까지 상시 녹화됩니다.\n※ 이상 발견 시 단독 행동 금지, 관리실(내선 201)에 즉시 보고.", 26, Ink, TextAlignmentOptions.TopLeft, false, 0, 10);
        }

        static void StatusHousing(SignagePainter p, string title, string id)
        {
            p.Box(0, 0, p.W, p.H, new Color(.55f, .57f, .58f));
            p.Frame(8, 8, p.W - 16, p.H - 16, 6, new Color(.3f, .31f, .32f));
            p.Text(30, 22, p.W - 60, 50, title, 40, Black, TextAlignmentOptions.TopLeft, true);
            p.Text(30, 22, p.W - 60, 50, id, 36, Black, TextAlignmentOptions.TopRight, true);
            p.Box(40, 90, p.W - 80, p.H - 170, new Color(.03f, .05f, .04f));
            p.Frame(40, 90, p.W - 80, p.H - 170, 6, new Color(.18f, .19f, .2f));
            p.Circle(60, p.H - 42, 14, new Color(.1f, .5f, .15f)); p.Text(84, p.H - 60, 180, 40, "운전", 26, Black);
            p.Circle(260, p.H - 42, 14, new Color(.55f, .1f, .08f)); p.Text(284, p.H - 60, 180, 40, "정지", 26, Black);
            p.Text(p.W - 360, p.H - 60, 330, 40, "MR-02 · 원격감시", 24, new Color(.15f, .15f, .15f), TextAlignmentOptions.TopRight);
        }

        static void Cctv(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White); p.Box(0, 0, p.W, 90, Navy);
            p.Text(0, 18, p.W, 60, "CCTV 녹화 중", 50, White, TextAlignmentOptions.Top, true, 4);
            p.Pict("cctv", 120, 110, p.W - 240, p.W - 240, Navy);
            float y = 110 + p.W - 240;
            p.Text(30, y, p.W - 60, 300, "24시간 녹화 중입니다\n\n· 설치 목적 : 시설 안전 및 범죄 예방\n· 촬영 범위 : 지하 2층 기계실 출입구\n· 관리 책임자 : 관리사무소장\n   ☎ 내선 200", 28, Ink, TextAlignmentOptions.TopLeft, false, 0, 6);
        }

        static void NoSmoking(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White);
            float s = p.W - 160;
            p.Pict("cigarette", 80, 60, s, s, Black); p.NoSign(80, 60, s, Red);
            p.Text(0, 80 + s, p.W, 90, "금연구역", 76, Red, TextAlignmentOptions.Top, true, 10);
            p.Text(30, 190 + s, p.W - 60, 200, "공동주택 지하 시설 전체 금연구역입니다.\n「국민건강증진법」에 따라\n위반 시 과태료가 부과됩니다.", 26, Ink, TextAlignmentOptions.Top, false, 0, 8);
        }

        static void Extinguisher(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, Red);
            p.Pict("extinguisher", 50, 40, p.W - 100, p.W - 100, White);
            p.Text(0, p.W - 40, p.W, 110, "소화기", 96, White, TextAlignmentOptions.Top, true, 12);
            var a = p.Pict("arrowU", p.W / 2 - 70, p.W + 90, 140, 140, White); a.rectTransform.pivot = new Vector2(.5f, .5f); a.rectTransform.anchoredPosition = new Vector2(p.W / 2, -(p.W + 160)); a.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
        }

        static void Panel(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, new Color(.78f, .79f, .8f)); p.Frame(14, 14, p.W - 28, p.H - 28, 4, new Color(.3f, .31f, .32f));
            p.Text(40, 32, p.W - 80, 70, "동력 분전반   MCC-B2", 54, Black, TextAlignmentOptions.TopLeft, true, 2);
            p.Text(40, 110, p.W - 80, 50, "3Φ 4W  380/220 V  60 Hz   ·   주차단기 225 AF", 32, Black);
            p.Text(40, 160, p.W - 80, 50, "부하 : 가압급수펌프 P-01 · 배수펌프 D-1,2 · 환기팬 EF-3", 28, new Color(.2f, .2f, .2f));
            p.Box(0, p.H - 96, p.W, 96, Yellow);
            p.Pict("triangle", 30, p.H - 86, 76, 76, Black); p.Pict("triangleInner", 30, p.H - 86, 76, 76, Yellow); p.Pict("bolt", 30, p.H - 86, 76, 76, Black);
            p.Text(130, p.H - 82, p.W - 160, 70, "감전주의   ·   담당자 외 조작 금지", 44, Black, TextAlignmentOptions.TopLeft, true);
        }

        static void Notice(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, Paper);
            p.Pict("tape", 40, -20, 160, 60, new Color(.9f, .88f, .75f, .7f)); p.Pict("tape", p.W - 200, -20, 160, 60, new Color(.9f, .88f, .75f, .7f));
            p.Text(0, 70, p.W, 90, "알  림", 76, Ink, TextAlignmentOptions.Top, true, 30);
            p.Text(0, 170, p.W, 50, "저수조 청소 및 단수 안내", 40, Ink, TextAlignmentOptions.Top, true);
            p.HLine(60, 236, p.W - 120, 3, Ink);
            p.Text(60, 260, p.W - 120, 160, "입주민 여러분께 알려 드립니다.\n깨끗한 수돗물 공급을 위하여 정기 저수조 청소를\n아래와 같이 실시하오니 협조 부탁드립니다.", 27, Ink, TextAlignmentOptions.TopLeft, false, 0, 10);
            p.Text(60, 410, p.W - 120, 260, "■ 일    시 :  2026년 11월 24일 (화)  09:00 ~ 18:00\n■ 단수세대 :  101동 ~ 108동 전 세대\n■ 작업내용 :  저수조 R-01, R-02 내부 세척 및 소독\n■ 작업업체 :  ○○환경위생 (위생필증 발급업체)", 26, Ink, TextAlignmentOptions.TopLeft, true, 0, 14);
            p.Text(60, 650, p.W - 120, 120, "※ 단수 시간 중에는 수도꼭지를 잠가 두시고,\n   필요한 물은 미리 받아 두시기 바랍니다.", 25, Ink, TextAlignmentOptions.TopLeft, false, 0, 8);
            p.Text(0, p.H - 190, p.W, 50, "2026.  11.  18.", 30, Ink, TextAlignmentOptions.Top, true);
            p.Text(0, p.H - 130, p.W, 60, Complex + " 관리사무소장", 36, Ink, TextAlignmentOptions.Top, true, 4);
            p.Ring(p.W / 2 + 330, p.H - 100, 44, new Color(.8f, .1f, .1f, .8f)); p.Text(p.W / 2 + 286, p.H - 122, 88, 50, "직인", 26, new Color(.8f, .1f, .1f), TextAlignmentOptions.Top, true);
            p.Box(250, 430, 520, 4, new Color(.8f, .07f, .05f, .9f)).rectTransform.localRotation = Quaternion.Euler(0, 0, -1.5f);
            p.Hand(80, 770, p.W - 160, 140, "※ 11/22 저수조 수위 이상으로\n    청소 일정 연기 → 추후 재공지", 40, -4, new Color(.8f, .07f, .05f));
        }

        static void Contacts(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, Paper);
            p.Pict("tape", p.W / 2 - 80, -20, 160, 60, new Color(.9f, .88f, .75f, .7f));
            p.Text(0, 60, p.W, 70, "비 상 연 락 망", 56, Ink, TextAlignmentOptions.Top, true, 10);
            p.Text(0, 132, p.W, 40, Complex + " 관리사무소 · 2026년 11월 기준", 22, Grey, TextAlignmentOptions.Top);
            string[,] r = { { "관리사무소장", "내선 200" }, { "시설과장", "내선 201" }, { "시설기사 (당직)", "내선 205" }, { "경비실 (관리동)", "내선 100" }, { "수도 고장신고", "☎ 121" }, { "화재 · 구조", "☎ 119" }, { "가스 · 전기 안전", "☎ 1544-○○○○" } };
            float y = 200;
            for (int i = 0; i < r.GetLength(0); i++) { p.HLine(60, y + 62, p.W - 120, 2, Ink); p.Text(70, y + 12, 420, 50, r[i, 0], 32, Ink, TextAlignmentOptions.TopLeft, true); p.Text(470, y + 12, p.W - 540, 50, r[i, 1], 32, Ink, TextAlignmentOptions.TopRight); y += 66; }
            p.Hand(70, y + 30, p.W - 140, 140, "11/23~24 야간 당직 : 박○○\n펌프실 소음 계속됨. 아침에 업체 부를것", 30, -2);
        }

        static void PumpRunning(SignagePainter p)
        {
            Stripes(p, 0, p.H, Yellow, Black);
            p.Box(30, 30, p.W - 60, p.H - 60, Yellow); p.Frame(30, 30, p.W - 60, p.H - 60, 6, Black);
            p.Text(30, 60, p.W - 60, 100, "운전 중", 90, Black, TextAlignmentOptions.Top, true, 20);
            p.Text(30, 180, p.W - 60, 120, "손대지 마시오\n자동 기동 주의", 44, Black, TextAlignmentOptions.Top, true, 4, 8);
        }

        static void EvacMap(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, White); p.Box(0, 0, p.W, 90, Green);
            p.Text(30, 18, p.W - 60, 60, "피 난 안 내 도   (지하 2층)", 46, White, TextAlignmentOptions.TopLeft, true, 4);
            var wall = new Color(.2f, .2f, .2f); var room = new Color(.95f, .95f, .92f);
            void Room(float x, float y, float w, float h, string t) { p.Box(x, y, w, h, room); p.Frame(x, y, w, h, 4, wall); p.Text(x, y + h / 2 - 20, w, 40, t, 24, wall, TextAlignmentOptions.Top, true); }
            Room(60, 400, 280, 160, "기계실 입구"); Room(360, 300, 300, 260, "저수조실"); Room(680, 300, 280, 260, "급수 제어실");
            Room(680, 130, 280, 150, "여과실 · 배관실"); Room(980, 300, 260, 260, "배관 복도"); Room(1260, 340, 200, 180, "비상구");
            var route = new Color(.05f, .62f, .3f);
            p.HLine(200, 590, 1180, 10, route); p.VLine(1360, 520, 70, 10, route); p.Pict("arrowR", 1300, 568, 70, 44, route);
            p.Circle(1180, 430, 22, Red); p.Text(1060, 470, 240, 40, "현위치", 28, Red, TextAlignmentOptions.Top, true);
            p.Pict("extinguisher", 640, 470, 40, 40, Red); p.Pict("extinguisher", 1220, 300, 40, 40, Red);
            p.Text(30, p.H - 70, p.W - 60, 50, "● 현위치   ━ 피난 경로   ▮ 소화기   ·   화재 시 엘리베이터 사용 금지, 계단으로 대피", 24, Ink);
        }

        static void StickyNote(SignagePainter p)
        {
            p.Box(0, 0, p.W, p.H, new Color(1f, .93f, .45f));
            p.Box(0, 0, p.W, 40, new Color(.95f, .86f, .35f));
            p.Hand(24, 56, p.W - 40, p.H - 70, "펌프 소음 계속\n→ 내일 업체 호출\n\n저수조 뚜껑\n열려있었음??\n           - 박", 44, -3);
        }

        // ================================================================== specs

        sealed class Spec
        {
            public string id, anchor, anchorParent; public float w, h; public int px; public Kind kind; public Action<SignagePainter> draw; public Color bg = Color.white;
            public Vector2 offset; public float tilt; public bool snapToWall = true; public bool dynamicStatus;
        }

        static List<Spec> Specs()
        {
            var L = new List<Spec>();
            Spec S(string id, string anchor, float w, float h, Kind k, Action<SignagePainter> d, int px = 1600) { var s = new Spec { id = id, anchor = anchor, w = w, h = h, kind = k, draw = d, px = px }; L.Add(s); return s; }
            S("b2_wayfinding", "BasementGuide", 1.6f, .6f, Kind.Acrylic, Wayfinding);
            S("tankroom_02", "ReservoirSign", 1.5f, .6f, Kind.Acrylic, TankRoom);
            S("tank_plate_r02", "TankLabel", .85f, .62f, Kind.Metal, TankPlate, 1200);
            S("control_room", "ControlSign", 1.5f, .52f, Kind.Acrylic, ControlRoom);
            S("wing_05", "WestWingSign", 1.1f, .34f, Kind.Acrylic, p => Wing(p, "05", "여과실", "급수 밸브 A  ·  여과기 F-1 ~ F-3", true, null), 1400);
            S("wing_06", "EastWingSign", 1.1f, .4f, Kind.Acrylic, p => Wing(p, "06", "배관실", "급수 밸브 B  ·  주 배관 / 배수 펌프", false, "바닥 침수 — 미끄럼 주의"), 1400);
            S("exit_sign", "ExitSign", .8f, .3f, Kind.Glow, ExitPlate, 1000);
            S("exit_guide", "ExitGuidance", .6f, .2f, Kind.Glow, ExitGuide, 900);
            S("fire_door", "FireDoorNotice", .5f, .4f, Kind.Acrylic, FireDoor, 1100);
            S("electrical_warning", "ElectricalWarning", .45f, .6f, Kind.Metal, p => Warning(p, "bolt", "고압 위험", "전 기 실", "관계자 외 출입금지\n무단 출입으로 인한 사고의\n책임은 본인에게 있습니다.", Complex + " 관리사무소"), 900);
            S("water_warning", "WaterWarning", .45f, .6f, Kind.Metal, p => Warning(p, "excl", "위험  DANGER", "오 염 수", "수중 접근 및 접촉 금지\n피부 접촉 시 즉시 깨끗한 물로\n씻고 관리실에 알려 주십시오.", "B2 저수조실  ·  2026. 11. 23 임시 게시"), 900);
            S("inspection_log", "InspectionDocument", .36f, .51f, Kind.Paper, InspectionLog, 900);
            S("supply_diagram", "SystemDiagram", 1.5f, .62f, Kind.Acrylic, Diagram, 1600);
            S("valve_tag_a", "Valve_A_ID", .34f, .22f, Kind.Metal, p => ValveTag(p, "V-A", "여과 계통 (F-1~3)"), 900).tilt = 4;
            S("valve_tag_b", "Valve_B_ID", .34f, .22f, Kind.Metal, p => ValveTag(p, "V-B", "배관 계통 (주 배관)"), 900).tilt = -3;
            S("controls_guide", "Controls", .55f, .5f, Kind.Paper, Controls, 1000);
            S("controls_wall", "WallControls", .5f, .45f, Kind.Paper, Controls, 1000).tilt = -1.5f;
            // status housings around live texts
            foreach (var (anchor, title, id) in new[] { ("ValveStatus@Valve_A", "밸브 상태", "V-A"), ("ValveStatus@Valve_B", "밸브 상태", "V-B"), ("PumpStatus", "펌프 운전 상태", "P-01") })
                S("status_" + id.ToLowerInvariant().Replace("-", ""), anchor, .62f, .4f, Kind.Metal, p => StatusHousing(p, title, id), 1000).dynamicStatus = true;
            // extras (placed beside an anchor sign, snapped to the wall)
            Spec X(string id, string anchor, Vector2 off, float w, float h, Kind k, Action<SignagePainter> d, int px = 900, float tilt = 0) { var s = S(id, anchor, w, h, k, d, px); s.id = id; s.offset = off; s.tilt = tilt; return s; }
            X("cctv", "BasementGuide", new Vector2(-1.15f, -.1f), .26f, .42f, Kind.Acrylic, Cctv, 700);
            X("no_smoking", "BasementGuide", new Vector2(1.15f, -.1f), .26f, .38f, Kind.Acrylic, NoSmoking, 700);
            X("extinguisher", "FireDoorNotice", new Vector2(.55f, -.35f), .2f, .34f, Kind.Acrylic, Extinguisher, 600);
            X("panel_mcc", "ElectricalWarning", new Vector2(.62f, .05f), .5f, .3f, Kind.Metal, Panel, 1000);
            X("notice_cleaning", "ReservoirSign", new Vector2(1.25f, -.9f), .36f, .51f, Kind.Paper, Notice, 900, 2.5f);
            X("contacts", "ControlSign", new Vector2(-1.15f, -.8f), .36f, .51f, Kind.Paper, Contacts, 900, -1.5f);
            X("pump_running", "ControlSign", new Vector2(1.1f, -.75f), .36f, .27f, Kind.Metal, PumpRunning, 800);
            X("evac_map", "ExitSign", new Vector2(-1f, -.75f), .6f, .4f, Kind.Acrylic, EvacMap, 1500);
            X("sticky_note", "InspectionDocument", new Vector2(.27f, .16f), .1f, .1f, Kind.Paper, StickyNote, 500, 7f);
            return L;
        }

        // ================================================================== build

        static TMP_Text FindAnchor(string anchor)
        {
            string name = anchor, parent = null; int at = anchor.IndexOf('@'); if (at > 0) { name = anchor.Substring(0, at); parent = anchor.Substring(at + 1); }
            return Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name && (t.canvas == null || t.canvas.renderMode == RenderMode.WorldSpace))
                .FirstOrDefault(t => parent == null || (t.transform.parent != null && t.transform.parent.name == parent));
        }

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "Signage");
            var sb = new StringBuilder();
            var oldRoot = GameObject.Find("ApartmentSignage"); if (oldRoot != null) Object.DestroyImmediate(oldRoot);
            var root = new GameObject("ApartmentSignage").transform;
            var edge = AssetDatabase.FindAssets("M_Metal_Painted t:Material").Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
            var dynamicTexts = new HashSet<TMP_Text>();
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(mb is ValveController || mb is MainPumpController || mb is EscapeDoor)) continue;
                var p = new SerializedObject(mb).FindProperty("statusText"); if (p != null && p.objectReferenceValue is TMP_Text t) dynamicTexts.Add(t);
            }
            int seed = 11, made = 0;
            var hidden = new HashSet<TMP_Text>();
            foreach (var s in Specs())
            {
                var anchor = FindAnchor(s.anchor);
                if (anchor == null) { sb.AppendLine("no anchor " + s.anchor); continue; }
                var at = anchor.transform;
                Vector3 fwd = at.forward, right = at.right, up = Vector3.up;
                Vector3 pos = at.position + right * s.offset.x + up * s.offset.y;
                if (s.dynamicStatus) pos += up * 0f;

                // Texture.
                int pxW = s.px, pxH = Mathf.RoundToInt(s.px * s.h / s.w);
                Texture2D tex;
                using (var p = new SignagePainter(pxW, pxH, Color.white)) { s.draw(p); tex = p.Bake(s.kind == Kind.Glow ? .25f : s.kind == Kind.Metal ? .85f : s.kind == Kind.Paper ? .55f : .6f, seed++, s.kind == Kind.Paper, s.kind == Kind.Metal); }
                string texPath = Folder + "/sign_" + s.id + ".png";
                File.WriteAllBytes(texPath, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(texPath); imp.mipmapEnabled = true; imp.anisoLevel = 4; imp.wrapMode = TextureWrapMode.Clamp; imp.maxTextureSize = 2048; imp.SaveAndReimport();
                var map = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                var mat = Mat(s, map);

                // Snap to the wall behind (along the anchor's forward), else hang in the anchor's plane.
                Quaternion rot = Quaternion.LookRotation(fwd, up);
                if (s.snapToWall && Physics.Raycast(pos - fwd * .35f, fwd, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, -fwd) > .7f)
                { pos = hit.point - fwd * .004f; rot = Quaternion.LookRotation(-hit.normal, up); }
                rot *= Quaternion.Euler(0, 0, s.tilt);

                var g = new GameObject("Sign_" + s.id); g.transform.SetParent(root, false); g.transform.SetPositionAndRotation(pos, rot);
                float depth = s.kind == Kind.Paper ? 0f : s.kind == Kind.Metal ? .004f : .01f;
                if (depth > 0)
                {
                    var back = GameObject.CreatePrimitive(PrimitiveType.Cube); back.name = "Plate"; Object.DestroyImmediate(back.GetComponent<Collider>());
                    back.transform.SetParent(g.transform, false); back.transform.localPosition = new Vector3(0, 0, depth / 2 - .0005f); back.transform.localScale = new Vector3(s.w + .01f, s.h + .01f, depth);
                    if (edge != null) back.GetComponent<Renderer>().sharedMaterial = edge;
                }
                var face = new GameObject("Face", typeof(MeshFilter), typeof(MeshRenderer));
                face.transform.SetParent(g.transform, false); face.transform.localPosition = new Vector3(0, 0, -.0012f);
                face.GetComponent<MeshFilter>().sharedMesh = Quad(s.w, s.h);
                face.GetComponent<MeshRenderer>().sharedMaterial = mat;

                if (s.dynamicStatus || dynamicTexts.Contains(anchor))
                {
                    // Live text sits in the display window, LCD style.
                    if (s.dynamicStatus)
                    {
                        anchor.transform.SetPositionAndRotation(g.transform.TransformPoint(new Vector3(0, .02f, -.006f)), g.transform.rotation);
                        var rt = anchor.rectTransform; rt.sizeDelta = new Vector2(s.w * .8f / Mathf.Max(.0001f, rt.lossyScale.x), s.h * .5f / Mathf.Max(.0001f, rt.lossyScale.y));
                        anchor.alignment = TextAlignmentOptions.Center; anchor.characterSpacing = 3; anchor.textWrappingMode = TextWrappingModes.NoWrap;
                        anchor.enableAutoSizing = true; anchor.fontSizeMax = Mathf.Max(anchor.fontSize, 2f); anchor.fontSizeMin = .1f;
                        if (anchor.color.g < .5f || anchor.color == Color.white) anchor.color = new Color(1f, .55f, .2f);
                    }
                    else
                    {
                        anchor.transform.SetPositionAndRotation(g.transform.TransformPoint(new Vector3(0, -s.h * .5f - .07f, -.006f)), g.transform.rotation);
                        var rt = anchor.rectTransform; rt.sizeDelta = new Vector2(s.w / Mathf.Max(.0001f, rt.lossyScale.x), .1f / Mathf.Max(.0001f, rt.lossyScale.y));
                        anchor.alignment = TextAlignmentOptions.Center; anchor.textWrappingMode = TextWrappingModes.NoWrap; anchor.enableAutoSizing = true; anchor.fontSizeMax = Mathf.Max(anchor.fontSize, 2f); anchor.fontSizeMin = .1f;
                    }
                    EditorUtility.SetDirty(anchor);
                }
                else if (s.offset == Vector2.zero && !hidden.Contains(anchor))
                {
                    hidden.Add(anchor); anchor.gameObject.SetActive(false); EditorUtility.SetDirty(anchor.gameObject);
                    var bk = anchor.transform.parent != null ? anchor.transform.parent.Find(anchor.name + "_Backing") : null;
                    if (bk != null && bk.TryGetComponent<Renderer>(out var br)) { br.enabled = false; EditorUtility.SetDirty(br); }
                }
                made++;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            sb.AppendLine($"signs {made}, old labels hidden {hidden.Count}, live status texts {dynamicTexts.Count}");
            return sb.ToString();
        }

        static Material Mat(Spec s, Texture2D map)
        {
            string path = Folder + "/mat_" + s.id + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", s.kind == Kind.Acrylic ? .55f : s.kind == Kind.Metal ? .32f : s.kind == Kind.Glow ? .5f : .08f);
            m.SetFloat("_Metallic", s.kind == Kind.Metal ? .35f : 0f);
            if (s.kind == Kind.Glow)
            {
                m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", map); m.SetColor("_EmissionColor", new Color(1.3f, 1.3f, 1.3f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            EditorUtility.SetDirty(m); return m;
        }

        static Mesh Quad(float w, float h)
        {
            var m = new Mesh { name = "SignQuad" };
            m.vertices = new[] { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds(); return m;
        }

        /// <summary>Edit-mode close-ups of every sign (no post) → Screenshots/Signage.</summary>
        public static string Shots()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "Signage")); Directory.CreateDirectory(dir);
            var root = GameObject.Find("ApartmentSignage"); if (root == null) return "no signage";
            var go = new GameObject("SignShotCam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 45; cam.nearClipPlane = .02f;
            var l = new GameObject("SignShotLight") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>(); l.type = LightType.Spot; l.range = 8; l.spotAngle = 70; l.intensity = 2.2f; l.color = new Color(1f, .96f, .9f); l.transform.SetParent(go.transform, false);
            var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var sbOut = new StringBuilder();
            try
            {
                foreach (Transform sign in root.transform)
                {
                    var face = sign.Find("Face"); var b = face.GetComponent<Renderer>().bounds;
                    float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    go.transform.position = sign.position - sign.forward * Mathf.Max(.45f, size * 1.25f) + Vector3.up * .05f + sign.right * .08f;
                    go.transform.LookAt(sign.position);
                    BodycamPass.Render(cam, rt); var tex = BodycamPass.Read(rt);
                    File.WriteAllBytes(Path.Combine(dir, sign.name + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                    sbOut.Append(sign.name + " ");
                }
            }
            finally { Object.DestroyImmediate(l.gameObject); Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); }
            return sbOut.ToString();
        }
    }
}
#endif
