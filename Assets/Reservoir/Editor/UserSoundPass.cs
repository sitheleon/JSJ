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

namespace Reservoir.Editor
{
    /// <summary>
    /// Wires the recorded sounds in Assets/_Game/Sound (2026-12-01) into the game. The raw files stay untouched; the
    /// processed versions go to Assets/_Game/Sound/Processed:
    /// footsteps sliced into single steps (dry + wading), the drink noise-gated, the pickup pitched down, the reload,
    /// breath and death trimmed and levelled. Monster appearance sounds go to alerts / ambushes / scares, the water drips
    /// to the drip ambiences, BGM 1 to the main menu. (No ambient bed since 2026-12-09: see Apply.)
    /// Re-runnable (menu Reservoir/Sound/Apply User Sounds).
    /// </summary>
    public static class UserSoundPass
    {
        const string Src = "Assets/_Game/Sound/", Out = "Assets/_Game/Sound/Processed";
        static readonly StringBuilder log = new StringBuilder();

        [MenuItem("Reservoir/Sound/Apply User Sounds")]
        static void Menu() => Debug.Log(Apply());

        static AudioClip Raw(string file)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Src + file);
            if (c == null) log.AppendLine("MISSING " + file);
            return c;
        }

        /// <summary>Mono mixdown resampled to the synth rate; pitch &lt; 1 plays it slower and lower.</summary>
        static float[] Mono(AudioClip c, float pitch = 1f)
        {
            var d = new float[c.samples * c.channels]; c.GetData(d, 0);
            int ch = c.channels, n = c.samples;
            var m = new float[n]; for (int i = 0; i < n; i++) { float s = 0; for (int k = 0; k < ch; k++) s += d[i * ch + k]; m[i] = s / ch; }
            double step = c.frequency / (double)SR * pitch; int len = (int)((n - 1) / step);
            var o = new float[len];
            for (int i = 0; i < len; i++) { double p = i * step; int a = (int)p; float f = (float)(p - a); o[i] = Mathf.Lerp(m[a], m[Mathf.Min(a + 1, n - 1)], f); }
            return o;
        }

        static float Peak(float[] x) { float p = 0; foreach (var v in x) p = Mathf.Max(p, Mathf.Abs(v)); return p; }
        static float[] Norm(float[] x, float to) { float p = Peak(x); if (p > 1e-5f) for (int i = 0; i < x.Length; i++) x[i] *= to / p; return x; }
        static float[] Fade(float[] x, float inS, float outS)
        {
            int a = Mathf.Min(x.Length, (int)(inS * SR)), b = Mathf.Min(x.Length, (int)(outS * SR));
            for (int i = 0; i < a; i++) x[i] *= i / (float)a;
            for (int i = 0; i < b; i++) x[x.Length - 1 - i] *= i / (float)b;
            return x;
        }
        static float[] Cut(float[] x, int s0, int s1) { s0 = Mathf.Clamp(s0, 0, x.Length); s1 = Mathf.Clamp(s1, s0, x.Length); var o = new float[s1 - s0]; System.Array.Copy(x, s0, o, 0, o.Length); return o; }
        static float[] HighPass(float[] x, float hz) { var f = Biquad.HP(hz); for (int i = 0; i < x.Length; i++) x[i] = f.Run(x[i]); return x; }

        static float[] Envelope(float[] x, float attack, float release)
        {
            var e = new float[x.Length]; float a = Mathf.Exp(-1f / (attack * SR)), r = Mathf.Exp(-1f / (release * SR)), v = 0;
            for (int i = 0; i < x.Length; i++) { float s = Mathf.Abs(x[i]); v = s > v ? a * v + (1 - a) * s : r * v + (1 - r) * s; e[i] = v; }
            return e;
        }

        /// <summary>Single footfalls: onsets where the envelope rises through thr·peak after a quiet gap.</summary>
        static List<float[]> Slice(float[] x, float release, float thr, float minGap, float maxLen, float minLen)
        {
            var env = Envelope(x, .002f, release); float pe = env.Max(), on = thr * pe, off = on * .5f;
            var onsets = new List<int>(); bool high = false; int last = -SR * 10;
            for (int i = 0; i < env.Length; i++)
            {
                if (!high && env[i] > on && i - last > minGap * SR) { high = true; onsets.Add(i); last = i; }
                else if (high && env[i] < off) high = false;
            }
            var res = new List<float[]>();
            for (int k = 0; k < onsets.Count; k++)
            {
                int s0 = onsets[k] - (int)(.015f * SR), s1 = Mathf.Min(k + 1 < onsets.Count ? onsets[k + 1] - (int)(.02f * SR) : x.Length, onsets[k] + (int)(maxLen * SR));
                // end early once the tail has decayed into the room noise
                for (int i = onsets[k] + (int)(minLen * SR); i < s1; i++) if (env[i] < pe * .02f) { s1 = Mathf.Min(s1, i + (int)(.05f * SR)); break; }
                if (s1 - s0 < minLen * SR) continue;
                res.Add(Norm(Fade(Cut(x, s0, s1), .003f, Mathf.Min(.08f, (s1 - s0) / (float)SR * .3f)), .9f));
            }
            return res;
        }

        /// <summary>Noise gate: opens above thr·peak (2 ms attack), holds, closes over ~90 ms.</summary>
        static float[] Gate(float[] x, float thr, float hold)
        {
            var env = Envelope(x, .002f, .03f); float t = thr * env.Max(), g = 0; int held = 0;
            for (int i = 0; i < x.Length; i++)
            {
                if (env[i] > t) held = (int)(hold * SR); else held--;
                float target = held > 0 ? 1f : 0f;
                g += (target - g) * (target > g ? .02f : .00025f);
                x[i] *= g;
            }
            return x;
        }

        static float[] Trim(float[] x, float startThr, float endThr, float tail)
        {
            float p = Peak(x); int a = 0, b = x.Length - 1;
            while (a < x.Length && Mathf.Abs(x[a]) < p * startThr) a++;
            while (b > a && Mathf.Abs(x[b]) < p * endThr) b--;
            return Cut(x, a - (int)(.02f * SR), b + (int)(tail * SR));
        }

        static AudioClip Save(string name, float[] data, bool loop = false) => SoundSynth.Save(Out, name, data, loop);

        static void Import(string file, AudioClipLoadType load, bool mono)
        {
            var imp = AssetImporter.GetAtPath(Src + file) as AudioImporter; if (imp == null) return;
            var st = imp.defaultSampleSettings; if (st.loadType == load && imp.forceToMono == mono) return;
            st.loadType = load; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = .75f;
            imp.defaultSampleSettings = st; imp.forceToMono = mono; imp.loadInBackground = load != AudioClipLoadType.DecompressOnLoad; imp.SaveAndReimport();
        }

        /// <summary>Deletes the looping AmbientBed_Audio under the player (see the 2026-12-09 note in Apply).</summary>
        static string RemoveBedFromOpenScene()
        {
            int removed = 0;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (src != null && (src.gameObject.name == "AmbientBed_Audio" || (src.clip != null && src.clip.name == "ambient_bed")))
                { Object.DestroyImmediate(src.gameObject); removed++; }
            return $"ambient bed: removed {removed} source(s)";
        }

        /// <summary>Bridge "nobed": removes the ambient bed from the final level and deletes its clip. When the final level
        /// is open with unsaved edits it is not saved (that would save those edits too): the removal waits for the user's save.</summary>
        public static string RemoveBed()
        {
            var active = SceneManager.GetActiveScene();
            bool isFinal = active.path == FrontendBuilder.FinalPath;
            if (!isFinal && active.isDirty) return "active scene has unsaved changes; save it first";
            bool hadEdits = isFinal && active.isDirty;
            var scene = isFinal ? active : EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            string result = RemoveBedFromOpenScene();
            EditorSceneManager.MarkSceneDirty(scene);
            if (hadEdits) result += "; NOT saved (the scene already had unsaved edits)";
            else EditorSceneManager.SaveScene(scene);
            const string clip = Out + "/ambient_bed.wav";
            if (AssetDatabase.LoadAssetAtPath<AudioClip>(clip) != null) { AssetDatabase.DeleteAsset(clip); result += "; deleted " + clip; }
            return result;
        }

        public static string Apply()
        {
            log.Clear();
            if (!AssetDatabase.IsValidFolder(Out)) AssetDatabase.CreateFolder("Assets/_Game/Sound", "Processed");
            foreach (var old in AssetDatabase.FindAssets("t:AudioClip", new[] { Out })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(old));

            // ---- process (reads need decompressed data: done before switching the long ones to streaming)
            const string fWalk = "걷는 소리.mp3", fWade = "물에서 걷는 소리.mp3", fDrink = "물 마시는 소리(노이즈게이트해야겟다,,).mp3", fPick = "아이템 먹는 소리(피치낮춰야할듯).mp3",
                fReload = "총장전.mp3", fBreath = "호흡소리.mp3", fDeath = "죽는소리.mp3", fScream = "괴물 등장 소리 후보 1(비명 소리).mp3", fEfx = "괴물 등장 소리 후보 2(efx).mp3",
                fDrip = "물 떨어지는 소리.mp3", fBed = "브금 없이 소리 살짝 깔아도 좋을듯한_.mp3", fBgm = "브금1.mp3";
            foreach (var f in new[] { fWalk, fWade, fDrink, fPick, fReload, fBreath, fDeath, fBed }) Import(f, AudioClipLoadType.DecompressOnLoad, false);

            var walk = Slice(Mono(Raw(fWalk)), .04f, .18f, .22f, .45f, .12f);
            var steps = walk.Select((s, i) => Save("step_concrete_" + i.ToString("00"), s)).ToArray();
            log.AppendLine($"walk: {walk.Count} steps ({string.Join(" ", walk.Select(s => (s.Length / (float)SR).ToString("0.00")))})");
            var wade = Slice(Mono(Raw(fWade)), .12f, .3f, .45f, .95f, .25f).Where(s => s.Length > SR * .6f).ToList();   // the last one runs into the end of the file
            var wadeSteps = wade.Select((s, i) => Save("step_water_" + i.ToString("00"), s)).ToArray();
            log.AppendLine($"wade: {wade.Count} steps ({string.Join(" ", wade.Select(s => (s.Length / (float)SR).ToString("0.00")))})");

            var drinkRaw = Mono(Raw(fDrink));
            var drink = Save("drink_water", Norm(Fade(Trim(Gate(HighPass(drinkRaw, 90), .12f, .06f), .02f, .01f, .1f), .005f, .08f), .85f));
            log.AppendLine($"drink: gated {drinkRaw.Length / (float)SR:0.00}s → {drink.length:0.00}s");
            var pick = Save("pickup_low", Norm(Fade(Trim(Mono(Raw(fPick), .8f), .02f, .01f, .05f), .002f, .05f), .8f));
            var reload = Save("reload", Norm(Fade(Trim(Mono(Raw(fReload)), .04f, .02f, .12f), .003f, .1f), .9f));
            var breath = Save("breath_loop", Norm(Fade(Mono(Raw(fBreath)), .03f, .03f), .85f), true);
            var death = Save("player_death", Norm(Fade(Trim(Mono(Raw(fDeath)), .02f, .01f, .15f), .003f, .2f), .95f));
            log.AppendLine($"pickup {pick.length:0.00}s (pitch .8), reload {reload.length:0.00}s, breath {breath.length:0.00}s, death {death.length:0.00}s");

            Import(fBgm, AudioClipLoadType.Streaming, false);
            Import(fDrip, AudioClipLoadType.CompressedInMemory, true);
            // 2026-12-09: no ambient bed. What was left of the bed recording after the 12-06 rattle cut was ~3 s of near
            // full-scale clicks and then silence; looped under the player it played a click-clack like a pistol reload
            // every 5.5 s. amb_room_tone already carries the level's background.
            AudioClip scream = Raw(fScream), efx = Raw(fEfx), drip = Raw(fDrip), bgm = Raw(fBgm);

            // ---- main menu: BGM 1
            var final = FrontendBuilder.FinalPath;
            var menu = EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var amb = Object.FindObjectsByType<ArtAudioCue>(FindObjectsInactive.Include).FirstOrDefault(c => c.name.StartsWith("MenuAmbience"));
            if (amb != null && bgm != null)
            {
                amb.clip = bgm; amb.loop = true; amb.randomStart = false; amb.source.spatialBlend = 0; amb.source.volume = .45f;
                EditorUtility.SetDirty(amb); EditorUtility.SetDirty(amb.source); log.AppendLine("menu: BGM 1 on MenuAmbience");
            }
            else log.AppendLine("menu: MenuAmbience NOT found");
            EditorSceneManager.SaveScene(menu);

            // ---- final level
            var scene = EditorSceneManager.OpenScene(final, OpenSceneMode.Single);
            int n;
            var foley = Object.FindAnyObjectByType<PlayerFoley>(FindObjectsInactive.Include);
            if (foley != null)
            {
                foley.stepsConcrete = steps; foley.stepsWater = wadeSteps;
                foley.drinkWater = drink; foley.pickupBottle = pick; foley.pickupGlass = pick; foley.death = death;
                if (foley.breathLoop != null) { foley.breathLoop.clip = breath; EditorUtility.SetDirty(foley.breathLoop); }
                EditorUtility.SetDirty(foley); log.AppendLine("foley: steps, wading steps, drink, pickup, breath, death");
            }
            var vm = Object.FindAnyObjectByType<PistolViewModel>(FindObjectsInactive.Include);
            if (vm != null)
            {
                for (int i = 0; i < vm.eventClips.Length; i++) if (vm.eventClips[i] != null && vm.eventClips[i].name.StartsWith("Gun Reload")) vm.eventClips[i] = reload;
                EditorUtility.SetDirty(vm); log.AppendLine("reload: view-model reload events");
            }
            n = 0;
            foreach (var v in Object.FindObjectsByType<EnemyVoice>(FindObjectsInactive.Include)) { v.alert = new[] { scream }; EditorUtility.SetDirty(v); n++; }
            log.AppendLine($"monster scream: alert on {n} residents");
            var ad = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include);
            if (ad != null) { ad.stings = new[] { efx }; ad.screams = new[] { scream }; EditorUtility.SetDirty(ad); log.AppendLine("ambush: efx sting + scream"); }
            var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
            if (seq != null) { seq.roarClip = scream; EditorUtility.SetDirty(seq); }
            foreach (var s in Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include))
            {
                if (s.kind == ScareEvent.Kind.Charge) { s.sting = efx; s.payoff = scream; }
                EditorUtility.SetDirty(s);
            }
            foreach (var j in Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include))
            {
                if (j.phantom != null && j.sting != null && j.sting.name.StartsWith("fb_sting")) { j.sting = efx; EditorUtility.SetDirty(j); log.AppendLine("jump scare " + j.id + ": efx"); }
                if (j.phantom != null) { j.scream = scream; EditorUtility.SetDirty(j); }   // rush: the scream hits when it reaches the camera
            }
            n = 0;
            foreach (var c in Object.FindObjectsByType<ArtAudioCue>(FindObjectsInactive.Include))
                if (c.clip != null && c.clip.name == "amb_water_drops" && drip != null) { c.clip = drip; EditorUtility.SetDirty(c); n++; }
            log.AppendLine($"drips: {n} ambiences");

            log.AppendLine(RemoveBedFromOpenScene());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }
    }
}
#endif
