#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Reservoir.Editor.SoundSynth;
using Random = System.Random;

namespace Reservoir.Editor
{
    /// <summary>
    /// Feedback round sounds (Assets/_Game/Audio/Feedback): booted footsteps on gritty concrete with heel / roll / toe
    /// and a basement tail, duty-belt rattle, sole scuffs, scare stings, a metal door slam, a pipe burst and a resident shriek.
    /// </summary>
    public static class FeedbackSounds
    {
        public const string Dir = "Assets/_Game/Audio/Feedback";

        public static AudioClip Get(string name, Func<float[]> make, bool loop = false)
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Game/Audio", "Feedback");
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Dir + "/" + name + ".wav");
            return c != null ? c : Save(Dir, name, make(), loop);
        }

        public static AudioClip[] Steps() => Enumerable.Range(0, 8).Select(i => Get("fb_step_concrete_" + i, () => BootStep(4100 + i * 37))).ToArray();
        public static AudioClip[] Gear() => Enumerable.Range(0, 5).Select(i => Get("fb_gear_" + i, () => GearRattle(4400 + i * 29))).ToArray();
        public static AudioClip[] Scuffs() => Enumerable.Range(0, 3).Select(i => Get("fb_scuff_" + i, () => Scuff(4600 + i * 31))).ToArray();
        public static AudioClip[] Stings() => Enumerable.Range(0, 3).Select(i => Get("fb_sting_" + i, () => Sting(4800 + i * 41))).ToArray();
        public static AudioClip[] Shrieks() => Enumerable.Range(0, 2).Select(i => Get("fb_shriek_" + i, () => Shriek(5000 + i * 43))).ToArray();
        public static AudioClip Slam() => Get("fb_door_slam", DoorSlam);
        public static AudioClip PipeBurst() => Get("fb_pipe_burst", PipeBurstSound);
        public static AudioClip DistantScream() => Get("fb_distant_scream", () => Distant(5200));

        static float[] Room(float[] x, float rt, float wet) { Reverb(x, rt, wet, .45f, .018f); return x; }

        /// <summary>Rubber-soled duty boot: heel strike (low thud + click), sole roll, toe slap, grit under the sole.</summary>
        static float[] BootStep(int seed)
        {
            var r = new Random(seed); var x = Buf(.6f);
            float g = Rf(r, .8f, 1f), toe = Rf(r, .075f, .11f);
            Thump(x, 0, g * .75f, Rf(r, 62, 88), Rf(r, .028f, .04f), 1.2f);
            Burst(x, 0, g * .8f, Rf(r, .012f, .02f), Biquad.LP(Rf(r, 850, 1300)), seed + 1);
            Burst(x, .001f, g * .32f, .005f, Biquad.BP(Rf(r, 2600, 3400), 1.4f), seed + 2);
            Friction(x, .012f, toe, Rf(r, 1500, 2100), .8f, g * .07f, seed + 3, 140f);
            Burst(x, toe, g * Rf(r, .3f, .45f), .011f, Biquad.LP(Rf(r, 1800, 2500)), seed + 4);
            Thump(x, toe, g * .2f, Rf(r, 110, 140), .014f);
            int grains = r.Next(6, 15);
            for (int k = 0; k < grains; k++) Burst(x, Rf(r, 0f, toe + .05f), Rf(r, .025f, .08f), Rf(r, .0006f, .0016f), Biquad.HP(Rf(r, 3500, 6500)), seed + 20 + k);
            return Master(Room(x, 1.1f, .2f), .78f);
        }

        /// <summary>Keys / cuffs / radio clip knocking on the belt, plus a leather creak.</summary>
        static float[] GearRattle(int seed)
        {
            var r = new Random(seed); var x = Buf(.3f);
            int hits = r.Next(2, 5);
            for (int k = 0; k < hits; k++)
            {
                float at = Rf(r, 0f, .07f);
                Modal(x, at, Rf(r, .12f, .25f), new[] { Rf(r, 2800, 3400), Rf(r, 4100, 4700), Rf(r, 5600, 6400), Rf(r, 7200, 8100) }, new[] { .05f, .035f, .025f, .018f }, new[] { 1f, .7f, .45f, .3f }, seed + k, .02f);
            }
            Friction(x, 0f, Rf(r, .08f, .14f), Rf(r, 480, 700), 3f, .06f, seed + 9, 90f);
            return Master(Room(x, .8f, .12f), .5f);
        }

        static float[] Scuff(int seed)
        {
            var r = new Random(seed); var x = Buf(.35f);
            Friction(x, 0f, Rf(r, .12f, .2f), Rf(r, 1100, 1600), .7f, .35f, seed, 220f);
            for (int k = 0; k < 10; k++) Burst(x, Rf(r, 0, .16f), Rf(r, .02f, .06f), .001f, Biquad.HP(4500), seed + 10 + k);
            Thump(x, Rf(r, .1f, .16f), .25f, 80, .025f);
            return Master(Room(x, 1f, .18f), .6f);
        }

        /// <summary>Scare sting: a violent dissonant string stab (detuned saw cluster, tremolo) over a sub hit and a noise slash.</summary>
        static float[] Sting(int seed)
        {
            var r = new Random(seed); var x = Buf(2.6f);
            float[] cluster = { Rf(r, 830, 870), Rf(r, 880, 905), Rf(r, 930, 960), Rf(r, 1240, 1300), Rf(r, 1750, 1850) };
            var lp = Biquad.LP(5200);
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), env = Mathf.Min(1f, t / .012f) * Mathf.Exp(-t / .55f), trem = .75f + .25f * Mathf.Sin(2 * Mathf.PI * 13f * t);
                float v = 0;
                foreach (var f in cluster) { float ph = (f * (1 + .012f * t)) * t; v += (ph - Mathf.Floor(ph)) * 2 - 1; }
                x[i] += lp.Run(v / cluster.Length) * env * trem * .8f;
            }
            Thump(x, 0, 1f, 46, .5f, 2.2f);
            Burst(x, 0, .6f, .14f, Biquad.BP(2400, .6f), seed + 3);
            Burst(x, 0, .35f, .5f, Biquad.LP(400), seed + 4);
            return Master(Room(x, 2.2f, .35f), .95f);
        }

        static float[] Shriek(int seed)
        {
            var r = new Random(seed); var x = Buf(1.6f);
            Growl(x, 0f, Rf(r, 1f, 1.25f), Rf(r, 360, 420), Rf(r, 190, 230), 1f, seed, .7f, .85f, 700, 1500, 3100, .03f, .35f);
            Growl(x, .02f, Rf(r, .9f, 1.1f), Rf(r, 520, 600), Rf(r, 300, 340), .5f, seed + 1, .9f, .9f, 900, 2100, 3600, .03f, .3f);
            return Master(Room(x, 1.8f, .3f), .9f);
        }

        static float[] DoorSlam()
        {
            var x = Buf(3.2f);
            Thump(x, 0, 1f, 55, .2f, 1.8f);
            Burst(x, 0, .9f, .05f, Biquad.LP(1500), 61);
            Modal(x, 0, .55f, new[] { 140f, 233f, 377f, 612f, 951f, 1480f }, new[] { .9f, .7f, .5f, .35f, .22f, .14f }, new[] { 1f, .8f, .6f, .45f, .3f, .2f }, 62);
            Modal(x, .09f, .2f, new[] { 410f, 990f }, new[] { .3f, .2f }, new[] { 1f, .6f }, 63);   // latch rattle
            return Master(Room(x, 3f, .55f), .95f);
        }

        static float[] PipeBurstSound()
        {
            var x = Buf(3.5f);
            Thump(x, 0, .9f, 70, .12f);
            Burst(x, 0, 1f, .04f, Biquad.LP(2500), 71);
            var r = new Random(72); var hp = Biquad.HP(1800); var lp = Biquad.LP(7000);
            for (int i = 0; i < x.Length; i++)
            {
                float t = T(i), env = Mathf.Min(1, t / .05f) * Mathf.Exp(-t / 1.6f) * (.8f + .2f * Mathf.PerlinNoise(t * 9f, 1f));
                x[i] += lp.Run(hp.Run(N(r))) * env * .45f;   // spray hiss
            }
            Modal(x, .02f, .25f, new[] { 180f, 460f, 870f }, new[] { .6f, .4f, .25f }, new[] { 1f, .6f, .4f }, 73);
            return Master(Room(x, 2.5f, .4f), .9f);
        }

        public static AudioClip CloseBreath() => Get("fb_breath_close", BreathClose);
        public static AudioClip HeavySplash() => Get("fb_heavy_splash", Splash);

        /// <summary>Something large breathing a hand's width from your ear: slow wet inhale, rattling exhale, a low growl under it. Nearly dry.</summary>
        static float[] BreathClose()
        {
            var x = Buf(4.2f); var r = new Random(5400);
            float[] at = { 0f, 1.35f, 2.55f };
            for (int b = 0; b < at.Length; b++)
            {
                float t0 = at[b];
                // inhale: rising airy noise through the nose/throat
                var bp = Biquad.BP(Rf(r, 700, 900), .9f); int s0 = (int)(t0 * SR), n = (int)(.55f * SR);
                for (int i = 0; i < n && s0 + i < x.Length; i++) { float k = i / (float)n; x[s0 + i] += bp.Run(N(r)) * Mathf.Sin(k * Mathf.PI) * k * .35f; }
                // exhale: wet, voiced, rattling
                Growl(x, t0 + .6f, .7f, Rf(r, 95, 110), Rf(r, 70, 80), .75f, 5410 + b, .92f, .75f, 380, 760, 1700, .05f, .35f);
                Burst(x, t0 + .6f, .3f, .35f, Biquad.LP(1300), 5420 + b, .06f, .7f);
                for (int c = 0; c < 9; c++) Burst(x, t0 + .62f + Rf(r, 0, .5f), Rf(r, .04f, .1f), .006f, Biquad.BP(Rf(r, 1400, 2600), 3), 5430 + b * 10 + c);   // saliva clicks
            }
            return Master(Room(x, .5f, .08f), .9f);
        }

        /// <summary>A body-sized weight dropping into knee-deep water: slap, plunge, spray falling back, bubbles.</summary>
        static float[] Splash()
        {
            var x = Buf(3f); var r = new Random(5500);
            Thump(x, 0, 1f, 48, .18f, 1.4f);
            Burst(x, 0, 1f, .06f, Biquad.LP(2600), 5501);
            Burst(x, .01f, .6f, .35f, Biquad.BP(1200, .7f), 5502, .01f);
            for (int c = 0; c < 70; c++) Burst(x, Rf(r, .25f, 1.6f) , Rf(r, .02f, .09f) * (1.2f - c / 70f), Rf(r, .003f, .012f), Biquad.BP(Rf(r, 1500, 5000), 2), 5510 + c);   // drops falling back
            Modal(x, .15f, .12f, new[] { 310f, 470f, 650f, 820f }, new[] { .08f, .06f, .05f, .05f }, new[] { 1f, .8f, .6f, .5f }, 5590, .05f);   // bubbles
            return Master(Room(x, 2.6f, .45f), .95f);
        }

        static float[] Distant(int seed)
        {
            var x = Buf(3f);
            Growl(x, .1f, 1.6f, 330, 200, 1f, seed, .8f, .7f, 650, 1300, 2800, .2f, .6f);
            Filter(x, Biquad.LP(1100));
            return Master(Room(x, 3.5f, .9f), .55f);
        }
    }
}
#endif
