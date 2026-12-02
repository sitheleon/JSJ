#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Reservoir.Editor.SoundSynth;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Reservoir.Editor
{
    public static partial class SoundPass
    {
        const string Folder = "Assets/_Game/Audio";

        [MenuItem("Reservoir/STEP 19/Apply Sound Pass")]
        static void Menu() => Debug.Log(Apply());

        // ============================================================== reload foley (metal / polymer, crisp, small room)

        static float[] Room(float[] x, float rt = .32f, float wet = .12f) { Reverb(x, rt, wet, .45f, .006f); return x; }

        // Close mechanical foley: body, contact, mechanism and short damped room response.
        static float[] FinishReload(float[] x, float peak, float rt = .30f, float wet = .10f)
        {
            Filter(x, Biquad.HP(70));
            var y = Master(Room(x, rt, wet), peak, .86f);
            int fade = Mathf.Min((int)(SR * .005f), y.Length / 2);
            for (int i = 0; i < fade; i++)
            {
                float envelope = .5f - .5f * Mathf.Cos(Mathf.PI * i / fade);
                y[i] *= envelope; y[y.Length - 1 - i] *= envelope;
            }
            return y;
        }

        static float[] MagRelease()
        {
            var x = Buf(.5f);
            // Button detent, hollow magazine body, then the metal rails clearing the grip.
            Burst(x, .005f, .43f, .002f, Biquad.BP(4100, 1.1f), 101);
            Modal(x, .006f, .19f, new[] { 2950f, 4930f, 6810f }, new[] { .013f, .009f, .005f }, new[] { 1f, .55f, .25f }, 102);
            Thump(x, .009f, .25f, 165, .027f, .55f);
            Modal(x, .012f, .18f, new[] { 355f, 690f, 1130f }, new[] { .048f, .032f, .020f }, new[] { 1f, .62f, .3f }, 103);
            Friction(x, .012f, .16f, 820, .75f, .20f, 104, 115);
            Friction(x, .020f, .14f, 2550, 1.4f, .25f, 105, 170);
            Friction(x, .005f, .075f, 1450, .8f, .10f, 106, 250);
            Modal(x, .116f, .20f, new[] { 1180f, 2610f, 4290f }, new[] { .026f, .018f, .010f }, new[] { 1f, .56f, .28f }, 107);
            Burst(x, .135f, .12f, .004f, Biquad.BP(2800, 1f), 108);
            Burst(x, .164f, .065f, .0045f, Biquad.BP(1950, .9f), 109);
            return FinishReload(x, .62f);
        }

        static float[] MagDrop()
        {
            var x = Buf(.6f);
            // Damped hollow body and a diminishing two-bounce metal rattle.
            Thump(x, .005f, .58f, 138, .037f, .7f);
            Burst(x, .005f, .45f, .015f, Biquad.LP(2400), 111);
            Modal(x, .006f, .32f, new[] { 430f, 875f, 1460f, 2470f, 3710f },
                new[] { .063f, .044f, .031f, .020f, .012f }, new[] { 1f, .82f, .55f, .32f, .16f }, 112);
            Friction(x, .012f, .07f, 1750, .8f, .15f, 113, 230);
            foreach (var at in new[] { .027f, .051f, .084f })
                Burst(x, at, .10f * Mathf.Exp(-at * 12), .005f, Biquad.BP(3300, 1.4f), 114 + (int)(at * 1000));
            Thump(x, .086f, .22f, 173, .025f, .5f);
            Modal(x, .086f, .17f, new[] { 625f, 1330f, 2880f }, new[] { .041f, .026f, .014f }, new[] { 1f, .66f, .32f }, 116);
            Burst(x, .088f, .20f, .009f, Biquad.LP(3100), 117);
            Thump(x, .157f, .095f, 190, .017f, .3f);
            Modal(x, .157f, .068f, new[] { 760f, 1680f, 3150f }, new[] { .024f, .016f, .009f }, new[] { 1f, .5f, .2f }, 118);
            return FinishReload(x, .60f, .42f, .14f);
        }

        static float[] MagInsert()
        {
            var x = Buf(.45f);
            // Rail friction leads into a palm-driven body impact and a separate latch.
            Friction(x, 0, .086f, 740, .8f, .22f, 121, 130);
            Friction(x, .005f, .079f, 2150, 1.1f, .26f, 122, 200);
            Friction(x, 0, .062f, 3700, .9f, .075f, 123, 320);
            Thump(x, .075f, .62f, 152, .043f, .75f);
            Burst(x, .075f, .72f, .003f, Biquad.BP(3000, .8f), 124);
            Modal(x, .075f, .36f, new[] { 350f, 670f, 1060f }, new[] { .061f, .043f, .028f }, new[] { 1f, .66f, .33f }, 125);
            Modal(x, .077f, .54f, new[] { 1610f, 2730f, 4090f, 6120f }, new[] { .033f, .025f, .016f, .008f }, new[] { 1f, .73f, .44f, .22f }, 126);
            Burst(x, .096f, .22f, .0025f, Biquad.BP(4800, 1.1f), 127);
            Modal(x, .106f, .13f, new[] { 2370f, 4380f }, new[] { .014f, .008f }, new[] { 1f, .48f }, 128);
            Burst(x, .133f, .085f, .006f, Biquad.BP(1950, .9f), 129);
            Friction(x, .095f, .18f, 980, .9f, .09f, 130, 160);
            return FinishReload(x, .80f, .29f, .10f);
        }

        static float[] SlidePullBack()
        {
            var x = Buf(.4f);
            // Two rail bands, hand contact and a quiet spring chatter underneath the lock.
            Friction(x, 0, .114f, 910, .8f, .23f, 131, 150);
            Friction(x, .003f, .114f, 3550, 1.8f, .32f, 132, 240);
            Friction(x, .005f, .077f, 1700, .85f, .11f, 133, 330);
            Modal(x, .018f, .095f, new[] { 420f, 870f, 1590f }, new[] { .028f, .020f, .011f }, new[] { 1f, .58f, .28f }, 134);
            for (int i = 0; i < 6; i++)
                Burst(x, .024f + i * .014f, .055f + i * .006f, .003f, Biquad.BP(1900 + i * 240, 1.25f), 135 + i);
            Thump(x, .105f, .29f, 245, .026f, .55f);
            Burst(x, .105f, .41f, .002f, Biquad.BP(4400, 1f), 142);
            Modal(x, .107f, .27f, new[] { 1190f, 2180f, 3510f, 5630f }, new[] { .033f, .024f, .015f, .008f }, new[] { .6f, 1f, .6f, .25f }, 143);
            Burst(x, .130f, .08f, .004f, Biquad.BP(2600, 1f), 144);
            return FinishReload(x, .60f, .27f, .09f);
        }

        static float[] SlideSlam()
        {
            var x = Buf(.5f);
            // Release click, full steel return, then short settling contacts.
            Burst(x, .005f, .24f, .0017f, Biquad.BP(5000, 1f), 151);
            Thump(x, .013f, .72f, 205, .035f, .7f);
            Burst(x, .012f, .79f, .0035f, Biquad.BP(3150, .75f), 152);
            Modal(x, .013f, .35f, new[] { 460f, 910f, 1380f }, new[] { .052f, .038f, .025f }, new[] { 1f, .64f, .34f }, 153);
            Modal(x, .013f, .64f, new[] { 1810f, 3220f, 4870f, 7180f }, new[] { .036f, .025f, .016f, .009f }, new[] { 1f, .70f, .43f, .22f }, 154);
            Burst(x, .033f, .18f, .004f, Biquad.BP(2700, 1.1f), 155);
            Modal(x, .046f, .10f, new[] { 1320f, 2850f }, new[] { .019f, .011f }, new[] { 1f, .55f }, 156);
            Burst(x, .067f, .07f, .005f, Biquad.BP(3400, 1.2f), 157);
            Friction(x, .016f, .095f, 1250, .85f, .12f, 158, 220);
            return FinishReload(x, .88f, .31f, .11f);
        }


        // ============================================================== player

        static float[] Step(int seed, bool metal)
        {
            var r = new Random(seed); var x = Buf(.35f);
            float heel = Rf(r, .55f, .8f), toe = Rf(r, .05f, .085f);
            Thump(x, 0, heel * .9f, Rf(r, 78, 110), .028f);
            Burst(x, 0, heel, Rf(r, .014f, .022f), Biquad.LP(Rf(r, 1300, 2000)), seed + 1);
            Burst(x, 0, heel * .3f, .007f, Biquad.BP(3600, 1f), seed + 2);
            Burst(x, toe, heel * .45f, .02f, Biquad.BP(Rf(r, 1900, 2600), 1f), seed + 3);
            for (int g = 0; g < 4; g++) Burst(x, Rf(r, .005f, .12f), .06f, .0015f, Biquad.HP(5000), seed + 10 + g);
            if (metal)
            {
                Modal(x, 0, .3f, new[] { 380f, 1020f, 1890f, 2950f, 4300f }.Select(f => f * Rf(r, .94f, 1.06f)).ToArray(), new[] { .14f, .09f, .055f, .035f, .02f }, new[] { .55f, .45f, .3f, .2f, .12f }, seed + 4);
                Modal(x, toe, .14f, new[] { 1150f, 2600f }, new[] { .05f, .03f }, new[] { 1f, .5f }, seed + 5);
            }
            return Master(Room(x, .3f, .08f), .75f);
        }

        /// <summary>
        /// Wading step in shin-deep water: the leg pushes water forward (swelling low "shwoosh" with a moving resonance),
        /// the foot breaks the surface (bright splash), droplets patter back down, and a low slosh settles. No tonal bloops.
        /// </summary>
        static float[] Splash(int seed)
        {
            var r = new Random(seed); var x = Buf(.75f);
            // 1) Push-through: noise through a resonance sweeping up then down, slow attack.
            var rr = new Random(seed + 1); var lp = Biquad.LP(1400); Biquad bp = Biquad.BP(420, 1.2f);
            float swish = Rf(r, .16f, .24f), lenS = Rf(r, .32f, .42f), from = Rf(r, 320, 420), peak = Rf(r, 800, 1100);
            for (int i = 0; i < (int)(lenS * SR); i++)
            {
                float t = T(i), k = t / lenS;
                if (i % 96 == 0) bp = Biquad.BP(Mathf.Lerp(from, peak, Mathf.Sin(k * Mathf.PI * .8f)), 1.3f);
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Min(1, k * 1.25f) * Mathf.PI)), 1.5f);
                x[i] += (bp.Run(N(rr)) * 1.4f + lp.Run(N(rr)) * .35f) * env * swish;
            }
            // 2) Surface break: bright broadband splash with a fast decay, slightly after the push starts.
            float hit = Rf(r, .07f, .11f);
            Burst(x, hit, Rf(r, .5f, .65f), Rf(r, .045f, .07f), Biquad.HP(1400), seed + 2, .004f);
            Burst(x, hit, .3f, .03f, Biquad.BP(2600, .9f), seed + 3, .002f);
            // 3) Droplet patter: many tiny high clicks, density falling off.
            int drops = r.Next(22, 34);
            for (int d = 0; d < drops; d++)
            {
                float at = hit + .02f + Mathf.Pow((float)r.NextDouble(), 1.8f) * .45f;
                Burst(x, at, Rf(r, .05f, .16f) * (1.2f - (at - hit) * 1.5f), Rf(r, .002f, .005f), Biquad.BP(Rf(r, 2500, 6500), 2.5f), seed + 10 + d, .0003f);
            }
            // 4) Low slosh settling around the leg.
            Burst(x, hit + .02f, .35f, .16f, Biquad.LP(260), seed + 5, .03f);
            return Master(Room(x, .45f, .12f), .72f);
        }

        /// <summary>Continuous wading bed: churning water around the legs, faded by speed in PlayerFoley.</summary>
        static float[] WadeLoop()
        {
            var r = new Random(4242); var x = Buf(7f); var lp = Biquad.LP(900); var bp = Biquad.BP(600, 1.1f); float m = .5f, mt = .5f;
            for (int i = 0; i < x.Length; i++)
            {
                if (i % 3000 == 0) mt = Rf(r, .2f, 1f);
                m += (mt - m) * .0004f;
                float t = T(i), stride = .55f + .45f * Mathf.Sin(t * 2 * Mathf.PI * 1.1f);
                x[i] = (lp.Run(N(r)) * .6f + bp.Run(N(r)) * .9f) * m * stride;
            }
            for (int d = 0; d < 140; d++) Burst(x, Rf(r, .1f, 6.8f), Rf(r, .03f, .09f), Rf(r, .002f, .004f), Biquad.BP(Rf(r, 2500, 6000), 2.5f), 4300 + d, .0003f);
            return Master(Loop(x, .8f), .7f, .9f, false);
        }

        static void Bubble(float[] x, float at, float f, float gain)
        {
            int s0 = (int)(at * SR); float ph = 0;
            for (int i = s0; i < x.Length && i < s0 + SR / 12; i++) { float t = (i - s0) / (float)SR; ph += 2 * Mathf.PI * f * (1 + 1.2f * t / .03f) / SR; x[i] += Mathf.Sin(ph) * Mathf.Exp(-t / .025f) * gain; }
        }

        static float[] Land()
        {
            var x = Buf(.6f);
            Thump(x, 0, 1f, 68, .07f); Burst(x, 0, .8f, .04f, Biquad.LP(900), 30);
            Friction(x, .02f, .2f, 3400, 2.5f, .12f, 31, 300);
            Modal(x, .03f, .1f, new[] { 2900f, 4400f }, new[] { .03f, .02f }, new[] { 1f, .6f }, 32);
            return Master(Room(x), .8f);
        }

        static float[] Hurt()
        {
            var x = Buf(.55f); var r = new Random(40);
            Thump(x, 0, 1f, 58, .09f); Burst(x, 0, .7f, .05f, Biquad.LP(700), 41);
            Friction(x, 0, .22f, 1800, 1f, .3f, 42, 200);
            var hp = Biquad.HP(3000);
            for (int i = 0; i < (int)(.16f * SR); i++) if (r.NextDouble() < .02) { float c = Mathf.Sign(N(r)) * .25f; for (int k = 0; k < 40 && i + k < x.Length; k++) x[i + k] += hp.Run(c * Mathf.Exp(-k / 8f)); }
            return Master(x, .85f);
        }

        static float[] BreathLoop()
        {
            var x = Buf(3.6f);
            for (int c = 0; c < 2; c++)
            {
                float o = c * 1.6f;
                Shaped(x, o, .55f, Biquad.BP(1750, 1.1f), .5f, 50 + c);
                Shaped(x, o, .55f, Biquad.BP(3200, 1.5f), .18f, 52 + c);
                Shaped(x, o + .7f, .75f, Biquad.BP(950, 1f), .62f, 54 + c);
                Shaped(x, o + .7f, .75f, Biquad.BP(2300, 1.4f), .2f, 56 + c);
            }
            return Master(Loop(x, .4f), .7f, .9f, false);
        }

        static void Shaped(float[] x, float at, float len, Biquad f, float gain, int seed)
        {
            var r = new Random(seed); int s0 = (int)(at * SR), n = (int)(len * SR);
            for (int i = 0; i < n && s0 + i < x.Length; i++) { float k = i / (float)n; x[s0 + i] += f.Run(N(r)) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(k * Mathf.PI)), 1.6f) * gain; }
        }

        static float[] HeartLoop()
        {
            float period = 60f / 70f; var x = new float[(int)(period * 4 * SR)];
            for (int b = 0; b < 4; b++)
            {
                float t = b * period + .02f;
                Thump(x, t, 1f, 46, .07f, .5f); Thump(x, t, .35f, 92, .04f, .3f);
                Thump(x, t + .15f, .62f, 56, .06f, .4f);
            }
            Filter(x, Biquad.LP(260));
            return Master(x, .85f, .9f, false);
        }

        static float[] RecBeep() { var x = Buf(.35f); Tone(x, 0, .09f, 1050, .5f); Tone(x, 0, .09f, 3150, .08f); Tone(x, .16f, .09f, 1050, .5f); Tone(x, .16f, .09f, 3150, .08f); return Master(x, .6f); }

        static float[] PickupBottle() { var x = Buf(.4f); Friction(x, 0, .18f, 3200, 1f, .4f, 60, 420); Thump(x, .05f, .3f, 180, .02f); Modal(x, .06f, .2f, new[] { 2400f, 3900f }, new[] { .012f, .007f }, new[] { 1f, .6f }, 61); return Master(Room(x), .6f); }
        static float[] PickupGlass() { var x = Buf(.6f); Friction(x, 0, .12f, 2200, 1f, .2f, 62); Modal(x, .03f, .6f, new[] { 2950f, 4700f, 7150f, 9800f }, new[] { .12f, .08f, .05f, .03f }, new[] { 1f, .6f, .4f, .2f }, 63); Modal(x, .15f, .25f, new[] { 3010f, 4790f }, new[] { .08f, .05f }, new[] { 1f, .6f }, 64); return Master(Room(x), .6f); }

        static void Gulp(float[] x, float at, int seed)
        {
            Thump(x, at, .55f, 110, .05f, .3f);
            Burst(x, at, .55f, .06f, Biquad.BP(380, 5f), seed, .006f);
            Burst(x, at + .02f, .3f, .03f, Biquad.BP(900, 4f), seed + 1, .004f);
        }

        static float[] DrinkWater()
        {
            var x = Buf(2f);
            for (int c = 0; c < 9; c++) Modal(x, .02f + c * .028f, .12f, new[] { 3400f, 5200f }, new[] { .004f, .003f }, new[] { 1f, .5f }, 70 + c);
            Burst(x, .32f, .25f, .02f, Biquad.BP(1500, 1f), 80);
            Friction(x, .45f, .6f, 3000, 1f, .2f, 81, 400);
            Gulp(x, .65f, 82); Gulp(x, 1.02f, 84); Gulp(x, 1.38f, 86);
            Shaped(x, 1.62f, .35f, Biquad.BP(1000, 1f), .25f, 88);
            return Master(Room(x), .7f);
        }

        static float[] DrinkBacchus()
        {
            var x = Buf(1.6f);
            Modal(x, .02f, .4f, new[] { 3800f, 6100f }, new[] { .012f, .007f }, new[] { 1f, .6f }, 90);
            Burst(x, .02f, .35f, .01f, Biquad.HP(2500), 91);
            Modal(x, .25f, .2f, new[] { 2950f, 4700f, 7150f }, new[] { .08f, .05f, .03f }, new[] { 1f, .6f, .3f }, 92);
            Gulp(x, .45f, 93); Gulp(x, .8f, 95);
            Shaped(x, 1.08f, .32f, Biquad.BP(1000, 1f), .25f, 97);
            return Master(Room(x), .7f);
        }

        static float[] FlashClick() { var x = Buf(.15f); Modal(x, 0, .6f, new[] { 2600f, 4100f, 6400f }, new[] { .006f, .004f, .003f }, new[] { 1f, .6f, .3f }, 100); Burst(x, 0, .3f, .002f, Biquad.BP(3000, 1f), 101); Modal(x, .04f, .3f, new[] { 2300f, 3700f }, new[] { .005f, .003f }, new[] { 1f, .5f }, 102); return Master(x, .55f); }
        static float[] UiHover() { var x = Buf(.06f); Tone(x, 0, .03f, 2200, .4f, .002f, .01f); Burst(x, 0, .2f, .003f, Biquad.BP(4000, 1f), 103); return Master(x, .4f); }
        static float[] UiConfirm() { var x = Buf(.2f); Tone(x, 0, .06f, 1300, .4f); Tone(x, .075f, .08f, 1950, .4f); return Master(x, .5f); }

        // ============================================================== ambience loops

        static float[] Vent()
        {
            var r = new Random(200); var x = Buf(9f); var lp = Biquad.LP(480); var bp = Biquad.BP(220, .8f);
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), w = N(r), wob = 1 + .15f * Mathf.Sin(t * 2 * Mathf.PI * .23f);
                x[i] = lp.Run(w) * 1.6f + bp.Run(w) * .5f;
                for (int h = 1; h <= 4; h++) x[i] += Mathf.Sin(2 * Mathf.PI * 47.3f * h * t) * .05f / h * wob;
                x[i] += Mathf.Sin(2 * Mathf.PI * 11.8f * t) > .97f ? N(r) * .05f : 0;
            }
            return Master(Loop(x, 1f), .7f, .95f, false);
        }

        static float[] Hum()
        {
            var r = new Random(210); var x = Buf(5.5f); var bp = Biquad.BP(2400, 1.2f);
            float[] h = { 60, 120, 180, 240, 360, 480 }; float[] a = { .2f, 1f, .5f, .35f, .15f, .08f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), v = 0;
                for (int k = 0; k < h.Length; k++) v += Mathf.Sin(2 * Mathf.PI * h[k] * t) * a[k];
                v += bp.Run(N(r)) * (.25f + .25f * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 120 * t)));
                if (r.NextDouble() < .6 / SR) for (int k = 0; k < 300 && i + k < x.Length; k++) x[i + k] += N(r) * Mathf.Exp(-k / 60f) * .8f;
                x[i] += v * .3f;
            }
            return Master(Loop(x, .5f), .6f, .95f, false);
        }

        static float[] Drips(int seed, float gapMin, float gapMax, float rt, float metalChance)
        {
            var r = new Random(seed); var x = Buf(13f);
            for (float t = Rf(r, .2f, 1f); t < 12f; t += Rf(r, gapMin, gapMax))
            {
                float f = Rf(r, 650, 1300) * (r.NextDouble() < metalChance ? 2.1f : 1f), g = Rf(r, .3f, 1f);
                int s0 = (int)(t * SR); float ph = 0;
                for (int i = s0; i < x.Length && i < s0 + SR / 6; i++) { float s = (i - s0) / (float)SR; ph += 2 * Mathf.PI * f * (1 + .45f * Mathf.Min(1, s / .02f)) / SR; x[i] += Mathf.Sin(ph) * Mathf.Exp(-s / Rf(r, .04f, .08f)) * g; }
                Burst(x, t, g * .25f, .006f, Biquad.BP(2600, 1f), seed + (int)(t * 100));
            }
            var tr = Biquad.LP(900); var r2 = new Random(seed + 1);
            for (int i = 0; i < x.Length; i++) x[i] += tr.Run(N(r2)) * .03f;
            Reverb(x, rt, .55f, .3f, .02f);
            return Master(Loop(x, 1f), .65f, .9f, false);
        }

        static float[] PipeFlow()
        {
            var r = new Random(230); var x = Buf(11f); var lp = Biquad.LP(320); var lp2 = Biquad.LP(80); float m = .5f;
            for (int i = 0; i < x.Length; i++)
            {
                if (i % 2000 == 0) m = Mathf.Clamp01(m + Rf(r, -.15f, .15f));
                float t = T(i);
                x[i] = lp.Run(N(r)) * (1.2f + m) + lp2.Run(N(r)) * 1.5f + Mathf.Sin(2 * Mathf.PI * 34 * t) * .04f;
            }
            for (int g = 0; g < 26; g++) Burst(x, Rf(r, .1f, 10.5f), Rf(r, .2f, .5f), Rf(r, .03f, .09f), Biquad.BP(Rf(r, 200, 600), 8f), 240 + g, .01f);
            return Master(Loop(x, 1f), .65f, .95f, false);
        }

        static float[] PumpHum()
        {
            var r = new Random(250); var x = Buf(6.4f); var hiss = Biquad.HP(2500);
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), v = 0;
                for (int k = 1; k <= 10; k++) v += Mathf.Sin(2 * Mathf.PI * 29.5f * k * t + k) / Mathf.Pow(k, .8f);
                v += Mathf.Sin(2 * Mathf.PI * 120 * t) * .35f + hiss.Run(N(r)) * .08f;
                x[i] = v * .22f;
            }
            for (float t = 0; t < 6.3f; t += .4f) { Thump(x, t, .45f, 52, .06f, .4f); Burst(x, t + .01f, .12f, .02f, Biquad.BP(800, 2f), 260 + (int)(t * 10)); }
            return Master(Loop(x, .4f), .7f, .95f, false);
        }

        static float[] RoomTone()
        {
            var r = new Random(270); var x = Buf(13f); var lp = Biquad.LP(120); var air = Biquad.BP(5000, .7f);
            for (int i = 0; i < x.Length; i++) x[i] = lp.Run(N(r)) * 2.2f + air.Run(N(r)) * .02f + Mathf.Sin(2 * Mathf.PI * 50 * T(i)) * .01f;
            return Master(Loop(x, 1f), .5f, .95f, false);
        }

        static float[] MenuDrone()
        {
            var r = new Random(280); var x = Buf(16f); var hiss = Biquad.HP(5000);
            float[] f = { 49f, 49.3f, 73.6f, 98.3f, 147.1f }; float[] a = { 1, .8f, .6f, .35f, .15f };
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), wow = 1 + .003f * Mathf.Sin(2 * Mathf.PI * .55f * t), v = 0;
                for (int k = 0; k < f.Length; k++) v += Mathf.Sin(2 * Mathf.PI * f[k] * wow * t + k) * a[k] * (.7f + .3f * Mathf.Sin(t * .37f + k));
                x[i] = v * .25f + hiss.Run(N(r)) * .05f;
            }
            for (float t = 2f; t < 14f; t += Rf(r, 3f, 5f)) Modal(x, t, .05f, new[] { 1900f, 3100f }, new[] { .3f, .2f }, new[] { 1f, .5f }, 290 + (int)t);
            Reverb(x, 2.5f, .35f);
            return Master(Loop(x, 2f), .6f, .95f, false);
        }

        // ============================================================== world one-shots

        static float[] ValveTurn()
        {
            var r = new Random(300); var x = Buf(2.4f); var creak = Biquad.BP(620, 3f); float ph = 0, slip = 0;
            Modal(x, 0, .5f, new[] { 260f, 710f, 1350f }, new[] { .14f, .09f, .05f }, new[] { 1f, .6f, .3f }, 301);
            for (int i = (int)(.12f * SR); i < (int)(1.95f * SR); i++)
            {
                float t = T(i), k = (t - .12f) / 1.83f;
                if (r.NextDouble() < 15.0 / SR) slip = 1; slip *= .9985f;
                ph += 2 * Mathf.PI * (880 + 220 * Mathf.Sin(2 * Mathf.PI * .6f * t) + N(r) * 30) / SR;
                float env = Mathf.Sin(k * Mathf.PI) * slip;
                x[i] += (Mathf.Sin(ph) * .35f + Mathf.Sin(ph * 2.01f) * .12f) * env + creak.Run(N(r)) * env * .6f;
            }
            Modal(x, 2f, .7f, new[] { 240f, 680f, 1420f, 2600f }, new[] { .18f, .1f, .06f, .03f }, new[] { 1f, .6f, .35f, .15f }, 302);
            Thump(x, 2f, .4f, 90, .06f);
            Reverb(x, 1.1f, .3f);
            return Master(x, .85f);
        }

        static float[] PumpSwitch()
        {
            var x = Buf(1.5f);
            Modal(x, 0, .8f, new[] { 190f, 470f, 1040f, 2100f }, new[] { .22f, .13f, .07f, .04f }, new[] { 1f, .7f, .45f, .25f }, 310);
            Thump(x, 0, 1f, 70, .08f); Burst(x, 0, .6f, .01f, Biquad.BP(2000, .8f), 311);
            Modal(x, .16f, .4f, new[] { 3300f, 5100f }, new[] { .01f, .006f }, new[] { 1f, .6f }, 312);
            Reverb(x, 1.2f, .3f);
            return Master(x, .9f);
        }

        static float[] PumpStop()
        {
            var r = new Random(320); var x = Buf(5.5f); var hiss = Biquad.HP(3000); float ph = 0, pw = 0;
            for (int i = 0; i < (int)(3.9f * SR); i++)
            {
                float t = T(i), k = Mathf.Pow(Mathf.Max(0, 1 - t / 3.9f), 1.5f);
                ph += 2 * Mathf.PI * 29.5f * k / SR; pw += 2 * Mathf.PI * 420 * k / SR;
                float v = 0; for (int h = 1; h <= 8; h++) v += Mathf.Sin(ph * h + h) / h;
                x[i] = v * .3f * Mathf.Min(1, k * 3) + Mathf.Sin(pw) * .08f * k;
            }
            Modal(x, 3.9f, .9f, new[] { 72f, 198f, 389f, 643f, 960f }, new[] { 1.2f, .9f, .6f, .45f, .3f }, new[] { 1f, .7f, .5f, .35f, .2f }, 321);
            Thump(x, 3.9f, .8f, 60, .1f);
            for (int i = (int)(3.92f * SR); i < x.Length; i++) x[i] += hiss.Run(N(r)) * .25f * Mathf.Exp(-(T(i) - 3.92f) / .5f);
            Reverb(x, 1.8f, .3f);
            return Master(x, .9f);
        }

        static float[] PipeImpact()
        {
            var x = Buf(4.2f);
            Burst(x, 0, 1f, .03f, Biquad.LP(2200), 330);
            Modal(x, 0, 1f, new[] { 72f, 198f, 389f, 643f, 960f, 1340f, 1785f, 2410f }, new[] { 2.4f, 1.8f, 1.3f, 1f, .75f, .55f, .4f, .3f }, new[] { 1f, .8f, .6f, .5f, .4f, .3f, .2f, .15f }, 331);
            Thump(x, 0, .8f, 55, .3f);
            Reverb(x, 2.4f, .5f);
            return Master(x, .95f);
        }

        static float[] FlickerBuzz()
        {
            var r = new Random(340); var x = Buf(1.8f); var hp = Biquad.HP(2500);
            float t0 = 0; var gates = new List<(float, float)>();
            for (int j = 0; j < 8; j++) { float d = .07f + j * .007f; if (j % 2 == 0) gates.Add((t0, t0 + d)); t0 += d; }
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i); bool on = gates.Any(g => t >= g.Item1 && t < g.Item2);
                float v = 0; for (int k = 1; k <= 7; k++) v += Mathf.Sin(2 * Mathf.PI * 120 * k * t) / k;
                x[i] = on ? v * .3f + hp.Run(N(r)) * .5f : hp.Run(N(r)) * .02f;
            }
            Thump(x, .55f, .5f, 50, .2f);
            Reverb(x, 1.2f, .3f);
            return Master(x, .8f);
        }

        static float[] Stinger()
        {
            var r = new Random(350); var x = Buf(3.4f);
            Thump(x, 0, 1f, 44, .45f, .4f);
            float[] f = { 110f, 116.5f, 164.8f, 174.6f, 233.1f };
            for (int i = 0; i < x.Length; i++) { float t = T(i), v = 0; foreach (var q in f) v += Mathf.Sin(2 * Mathf.PI * q * t); x[i] += v * .1f * Mathf.Exp(-t / 1.1f) * (1 - Mathf.Exp(-t / .02f)); }
            var bp = Biquad.BP(5000, 4f); var lpS = Biquad.LP(6000);
            for (int i = 0; i < (int)(1.4f * SR); i++)
            {
                float t = T(i);
                if (i % 64 == 0) bp = Biquad.BP(Mathf.Lerp(5200, 1900, t / 1.4f), 5f);
                x[i] += lpS.Run(bp.Run(N(r))) * .6f * Mathf.Exp(-t / .5f);
            }
            Reverb(x, 2.6f, .5f);
            return Master(x, .95f);
        }

        static float[] Groan()
        {
            var r = new Random(360); var x = Buf(4.2f); float ph = 0, ph2 = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), env = Mathf.Min(1, t / .4f) * Mathf.Exp(-Mathf.Max(0, t - 2.4f) / .6f);
                ph += 2 * Mathf.PI * (58 - 14 * t / 4.2f) / SR; ph2 += 2 * Mathf.PI * (41 - 9 * t / 4.2f) / SR;
                x[i] = (Mathf.Sin(ph) + .7f * Mathf.Sin(ph2) + .3f * Mathf.Sin(ph * 3.1f)) * env * .3f;
            }
            Friction(x, .3f, 3.2f, 320, 3f, .5f, 361, 40);
            Reverb(x, 2.6f, .45f);
            return Master(x, .9f);
        }

        static float[] Zap()
        {
            var r = new Random(370); var x = Buf(1.5f); var hp = Biquad.HP(2800); float ph = 0;
            for (int i = 0; i < (int)(.25f * SR); i++) { float t = T(i); ph += 2 * Mathf.PI * (900 - 2400 * t) / SR; x[i] += (hp.Run(N(r)) * .8f + Mathf.Sin(ph) * .3f) * Mathf.Exp(-t / .08f); }
            for (int i = (int)(.25f * SR); i < (int)(1.1f * SR); i++) { float t = T(i); float v = 0; for (int k = 1; k <= 5; k++) v += Mathf.Sin(2 * Mathf.PI * 120 * k * t) / k; x[i] += v * .2f * (Mathf.Sin(t * 47) > 0 ? 1 : .2f) * Mathf.Exp(-(t - .25f) / .5f); }
            Modal(x, .3f, .2f, new[] { 4300f, 6900f }, new[] { .04f, .025f }, new[] { 1f, .5f }, 371);
            Reverb(x, 1.2f, .3f);
            return Master(x, .85f);
        }

        // ============================================================== enemies

        static float[] EnemyIdle(int seed) { var r = new Random(seed); var x = Buf(2.8f); Growl(x, .05f, Rf(r, 1.5f, 2.4f), Rf(r, 55, 66), Rf(r, 44, 52), 1f, seed, .9f, .75f, 450, 800, 2300, .35f, .6f); Burst(x, Rf(r, .4f, 1.4f), .15f, .01f, Biquad.BP(1800, 3f), seed + 5); Reverb(x, .9f, .2f); return Master(x, .85f); }
        static float[] EnemyAlert(int seed) { var r = new Random(seed); var x = Buf(1.4f); Growl(x, 0, Rf(r, .8f, 1.05f), Rf(r, 92, 105), Rf(r, 66, 75), 1f, seed, .45f, .85f, 700, 1150, 2600, .04f, .3f); Thump(x, 0, .4f, 70, .1f); Reverb(x, 1f, .25f); return Master(x, .92f); }
        static float[] EnemyAttack(int seed) { var r = new Random(seed); var x = Buf(1f); Growl(x, 0, Rf(r, .55f, .75f), Rf(r, 115, 130), Rf(r, 80, 92), 1f, seed, .35f, .8f, 760, 1250, 2700, .02f, .2f); Burst(x, 0, .5f, .1f, Biquad.BP(900, .7f), seed + 3, .12f); Reverb(x, .9f, .2f); return Master(x, .92f); }
        static float[] EnemyHit(int seed) { var r = new Random(seed); var x = Buf(.7f); Thump(x, 0, .9f, 88, .05f); Burst(x, 0, .7f, .05f, Biquad.BP(700, 2f), seed); Burst(x, .005f, .35f, .02f, Biquad.BP(2400, 2f), seed + 1); Growl(x, .03f, .35f, Rf(r, 135, 150), 100, .7f, seed + 2, .4f, .9f, 650, 1100, 2500, .01f, .15f); return Master(x, .9f); }
        static float[] EnemyDeath() { var x = Buf(2.6f); var r = new Random(400); Growl(x, 0, 1.8f, 85, 36, 1f, 400, .7f, .95f, 500, 900, 2300, .05f, .7f); for (int g = 0; g < 10; g++) Burst(x, Rf(r, .6f, 1.6f), .3f, .03f, Biquad.BP(Rf(r, 300, 500), 10f), 410 + g, .005f); Reverb(x, 1.1f, .25f); return Master(x, .92f); }
        /// <summary>Body hitting concrete: heavy low thud, flesh slap, limbs settling, a faint crack.</summary>
        static float[] BodyFall(int seed) { var r = new Random(seed); var x = Buf(1f); Thump(x, 0, 1f, Rf(r, 52, 64), .11f, .9f); Burst(x, 0, .8f, .05f, Biquad.LP(700), seed); Burst(x, .004f, .45f, .025f, Biquad.BP(1500, 1.2f), seed + 1); Thump(x, Rf(r, .12f, .2f), .45f, 75, .06f); Burst(x, Rf(r, .12f, .2f), .3f, .03f, Biquad.LP(1200), seed + 2); Thump(x, Rf(r, .3f, .42f), .22f, 90, .04f); Modal(x, .01f, .06f, new[] { 1900f, 3100f }, new[] { .01f, .006f }, new[] { 1f, .5f }, seed + 3); Reverb(x, .9f, .22f); return Master(x, .9f); }
        static float[] EnemyStep(int seed) { var r = new Random(seed); var x = Buf(.4f); Thump(x, 0, .7f, Rf(r, 68, 82), .04f); Burst(x, 0, .6f, .03f, Biquad.LP(900), seed); Friction(x, .04f, .2f, 1200, 1f, .2f, seed + 1, 80); Burst(x, .01f, .2f, .02f, Biquad.BP(1800, 3f), seed + 2); return Master(x, .8f); }
    }
}
#endif
