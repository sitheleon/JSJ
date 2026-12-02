#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Reservoir.Editor
{
    /// <summary>
    /// Small offline DSP kit for the procedural sound pass: noise, RBJ biquads, modal (damped partial) metal / polymer
    /// impacts, friction, glottal growls through formants, Schroeder reverb, seamless loop crossfade, limiter, WAV export.
    /// </summary>
    public static class SoundSynth
    {
        public const int SR = 44100;

        public sealed class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            Biquad(float B0, float B1, float B2, float A0, float A1, float A2) { b0 = B0 / A0; b1 = B1 / A0; b2 = B2 / A0; a1 = A1 / A0; a2 = A2 / A0; }
            static void W(float f, float q, out float cs, out float al) { float w = 2 * Mathf.PI * Mathf.Clamp(f, 10, SR * .45f) / SR; cs = Mathf.Cos(w); al = Mathf.Sin(w) / (2 * q); }
            public static Biquad LP(float f, float q = .707f) { W(f, q, out var c, out var a); return new Biquad((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a); }
            public static Biquad HP(float f, float q = .707f) { W(f, q, out var c, out var a); return new Biquad((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a); }
            public static Biquad BP(float f, float q = 1f) { W(f, q, out var c, out var a); return new Biquad(a, 0, -a, 1 + a, -2 * c, 1 - a); }
            public float Run(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
        }

        public static float[] Buf(float seconds) => new float[Mathf.Max(1, (int)(seconds * SR))];
        public static float T(int i) => i / (float)SR;
        public static float N(Random r) => (float)r.NextDouble() * 2f - 1f;
        public static float Rf(Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>Filtered noise burst with exponential decay (and optional attack).</summary>
        public static void Burst(float[] x, float at, float gain, float decay, Biquad f, int seed, float attack = .0005f, float len = -1)
        {
            var r = new Random(seed); int s0 = (int)(at * SR), end = len > 0 ? Mathf.Min(x.Length, s0 + (int)(len * SR)) : x.Length;
            for (int i = Mathf.Max(0, s0); i < end; i++) { float t = (i - s0) / (float)SR; float e = Mathf.Exp(-t / decay) * (attack > 0 ? 1 - Mathf.Exp(-t / attack) : 1); if (e < 1e-4f && t > attack * 5) break; x[i] += f.Run(N(r)) * e * gain; }
        }

        /// <summary>Damped partials (struck metal / polymer). freqs Hz, decays s, amps.</summary>
        public static void Modal(float[] x, float at, float gain, float[] freqs, float[] decays, float[] amps, int seed, float detune = .01f)
        {
            var r = new Random(seed); int s0 = (int)(at * SR);
            for (int k = 0; k < freqs.Length; k++)
            {
                float f = freqs[k] * (1 + Rf(r, -detune, detune)), ph = Rf(r, 0, 6.28f), d = decays[Mathf.Min(k, decays.Length - 1)], a = amps[Mathf.Min(k, amps.Length - 1)];
                int end = Mathf.Min(x.Length, s0 + (int)(d * 7 * SR));
                for (int i = Mathf.Max(0, s0); i < end; i++) { float t = (i - s0) / (float)SR; x[i] += Mathf.Sin(2 * Mathf.PI * f * t + ph) * Mathf.Exp(-t / d) * (1 - Mathf.Exp(-t / .0004f)) * a * gain; }
            }
        }

        /// <summary>Rough sliding contact: band-passed noise with grainy amplitude.</summary>
        public static void Friction(float[] x, float from, float to, float centre, float q, float gain, int seed, float grain = 60f)
        {
            var r = new Random(seed); var f = Biquad.BP(centre, q); float g = 0; int s0 = (int)(from * SR), s1 = Mathf.Min(x.Length, (int)(to * SR));
            for (int i = s0; i < s1; i++)
            {
                float k = (i - s0) / (float)Mathf.Max(1, s1 - s0);
                if (r.NextDouble() < grain / SR) g = Rf(r, .3f, 1f); g *= .9993f;
                x[i] += f.Run(N(r)) * Mathf.Sin(k * Mathf.PI) * (.4f + g) * gain;
            }
        }

        /// <summary>Low thump (sine with fast pitch drop) for bodies, feet, heavy objects.</summary>
        public static void Thump(float[] x, float at, float gain, float f0, float decay, float drop = 1.6f)
        {
            int s0 = (int)(at * SR); float ph = 0;
            for (int i = Mathf.Max(0, s0); i < x.Length; i++) { float t = (i - s0) / (float)SR; if (t > decay * 7) break; ph += 2 * Mathf.PI * f0 * (1 + drop * Mathf.Exp(-t / .012f)) / SR; x[i] += Mathf.Sin(ph) * Mathf.Exp(-t / decay) * (1 - Mathf.Exp(-t / .001f)) * gain; }
        }

        public static void Tone(float[] x, float at, float len, float freq, float gain, float attack = .004f, float release = .01f)
        {
            int s0 = (int)(at * SR), s1 = Mathf.Min(x.Length, s0 + (int)(len * SR));
            for (int i = s0; i < s1; i++) { float t = (i - s0) / (float)SR, e = Mathf.Min(1, t / attack) * Mathf.Min(1, (len - t) / release); x[i] += Mathf.Sin(2 * Mathf.PI * freq * t) * e * gain; }
        }

        /// <summary>Creature voice: jittered glottal pulses + breath noise through three formants, with sub-harmonic roughness.</summary>
        public static void Growl(float[] x, float at, float len, float f0Start, float f0End, float gain, int seed, float breath = .5f, float rough = .6f, float f1 = 520, float f2 = 950, float f3 = 2300, float attack = .12f, float release = .3f)
        {
            var r = new Random(seed); var F1 = Biquad.BP(f1, 4); var F2 = Biquad.BP(f2, 5); var F3 = Biquad.BP(f3, 6); var lp = Biquad.LP(3200);
            int s0 = (int)(at * SR), s1 = Mathf.Min(x.Length, s0 + (int)(len * SR)); float ph = 0, jit = 0, sub = 0;
            for (int i = s0; i < s1; i++)
            {
                float t = (i - s0) / (float)SR, k = t / len;
                if (r.NextDouble() < 30.0 / SR) jit = Rf(r, -.09f, .09f);
                float f0 = Mathf.Lerp(f0Start, f0End, k) * (1 + jit);
                ph += f0 / SR; if (ph >= 1) { ph -= 1; sub = r.NextDouble() < rough ? Rf(r, .4f, 1f) : 1f; }
                float pulse = (ph < .12f ? Mathf.Sin(ph / .12f * Mathf.PI) : 0) * sub;
                float src = pulse * 1.4f + N(r) * breath * .5f;
                float v = F1.Run(src) * 1.2f + F2.Run(src) * .8f + F3.Run(src) * .35f;
                float env = Mathf.Min(1, t / attack) * Mathf.Min(1, (len - t) / release) * (.75f + .25f * Mathf.Sin(t * 7.3f + seed));
                x[i] += lp.Run((float)Math.Tanh(v * 3f)) * env * gain;
            }
        }

        /// <summary>Schroeder reverb added in place (wet only). rt60 seconds.</summary>
        public static void Reverb(float[] x, float rt60, float wet, float damp = .35f, float preDelay = .012f)
        {
            float[] combMs = { 29.7f, 37.1f, 41.1f, 43.7f, 31.3f, 47.9f }; float[] apMs = { 5f, 1.7f };
            var outp = new float[x.Length]; int pre = (int)(preDelay * SR);
            foreach (var ms in combMs)
            {
                int d = (int)(ms * SR / 1000); var buf = new float[d]; int p = 0; float g = Mathf.Pow(10, -3 * (ms / 1000f) / rt60), lp = 0;
                for (int i = 0; i < x.Length; i++) { float input = i >= pre ? x[i - pre] : 0; float y = buf[p]; lp = y * (1 - damp) + lp * damp; buf[p] = input + lp * g; p = (p + 1) % d; outp[i] += y / combMs.Length; }
            }
            foreach (var ms in apMs)
            {
                int d = (int)(ms * SR / 1000); var buf = new float[d]; int p = 0; const float g = .7f;
                for (int i = 0; i < x.Length; i++) { float b = buf[p]; float y = -g * outp[i] + b; buf[p] = outp[i] + g * y; p = (p + 1) % d; outp[i] = y; }
            }
            for (int i = 0; i < x.Length; i++) x[i] += outp[i] * wet;
        }

        public static float[] Filter(float[] x, Biquad f) { for (int i = 0; i < x.Length; i++) x[i] = f.Run(x[i]); return x; }

        /// <summary>Crossfades the last `fade` seconds into the start so the clip loops without a seam; returns the shortened loop.</summary>
        public static float[] Loop(float[] x, float fade)
        {
            int f = (int)(fade * SR), n = x.Length - f; var y = new float[n];
            Array.Copy(x, y, n);
            for (int i = 0; i < f; i++) { float k = i / (float)f; y[i] = x[n + i] * Mathf.Cos(k * Mathf.PI / 2) + x[i] * Mathf.Sin(k * Mathf.PI / 2); }
            return y;
        }

        /// <summary>Peak normalise with a soft knee limiter (no audible saturation below the knee), short fade-out.</summary>
        public static float[] Master(float[] x, float peak = .9f, float knee = .8f, bool fadeOut = true)
        {
            float m = 0; foreach (var v in x) m = Mathf.Max(m, Mathf.Abs(v)); if (m < 1e-7f) return x;
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i] / m, a = Mathf.Abs(v);
                if (a > knee) v = Mathf.Sign(v) * (knee + (1 - knee) * (float)Math.Tanh((a - knee) / (1 - knee)));
                x[i] = v * peak;
            }
            if (fadeOut) { int f = Mathf.Min(x.Length / 5, SR / 40); for (int i = 0; i < f; i++) x[x.Length - 1 - i] *= i / (float)f; }
            int fi = Mathf.Min(x.Length / 10, 32); for (int i = 0; i < fi; i++) x[i] *= i / (float)fi;
            return x;
        }

        public static AudioClip Save(string folder, string name, float[] data, bool loop = false)
        {
            string path = folder + "/" + name + ".wav";
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var s in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (AudioImporter)AssetImporter.GetAtPath(path);
            var st = imp.defaultSampleSettings;
            st.loadType = loop || data.Length > SR * 4 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = .7f;
            imp.defaultSampleSettings = st; imp.forceToMono = true; imp.loadInBackground = loop;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
#endif
