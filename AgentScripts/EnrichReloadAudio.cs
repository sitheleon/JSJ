using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Reservoir.Editor;

public static class EnrichReloadAudio
{
    static readonly string[] Names = { "reload_mag_release", "reload_mag_drop", "reload_mag_insert", "reload_slide_pull", "reload_slide_release" };
    static readonly string[] Methods = { "MagRelease", "MagDrop", "MagInsert", "SlidePullBack", "SlideSlam" };
    static string Hash(string path) { using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))); }
    static float[] Read(string path)
    {
        using (var reader = new BinaryReader(File.OpenRead(path)))
        {
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF") throw new Exception("Expected PCM WAV");
            reader.BaseStream.Position = 20;
            if (reader.ReadInt16() != 1 || reader.ReadInt16() != 1 || reader.ReadInt32() != SoundSynth.SR) throw new Exception("Expected 44.1 kHz mono PCM");
            reader.BaseStream.Position = 40; int bytes = reader.ReadInt32();
            var result = new float[bytes / 2]; for (int i=0;i<result.Length;i++) result[i] = reader.ReadInt16() / 32768f;
            return result;
        }
    }
    static float Peak(float[] x) => x.Max(v=>Mathf.Abs(v));
    static double Rms(float[] x) => Math.Sqrt(x.Sum(v=>(double)v*v)/x.Length);
    static void Wave(string path,float[] samples)
    {
        using (var writer=new BinaryWriter(File.Create(path)))
        {
            int bytes=samples.Length*2;writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+bytes);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(SoundSynth.SR);writer.Write(SoundSynth.SR*2);writer.Write((short)2);writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(bytes);
            foreach(var s in samples)writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(s*32767),-32768,32767));
        }
    }
    public static string Apply()
    {
        string backup=File.ReadAllText("AgentScripts/ReloadRichnessBackup.txt").Trim();
        var protectedFiles=Directory.GetFiles("Assets/_Game/Scenes","*.unity").ToDictionary(p=>p,Hash);
        var originals=new Dictionary<string,float[]>();var updated=new Dictionary<string,float[]>();
        var guids=Names.ToDictionary(n=>n,n=>AssetDatabase.AssetPathToGUID("Assets/_Game/Audio/"+n+".wav"));
        var lines=new List<string>();
        for(int i=0;i<Names.Length;i++)
        {
            string name=Names[i];var original=Read(Path.Combine(backup,name+".wav"));
            var method=typeof(SoundPass).GetMethod(Methods[i],BindingFlags.Static|BindingFlags.NonPublic);
            if(method==null)throw new Exception("Missing synth method: "+Methods[i]);
            var data=(float[])method.Invoke(null,null);
            if(data.Length!=original.Length || data.Any(v=>float.IsNaN(v)||float.IsInfinity(v)) || Peak(data)>.95f || Rms(data)<.01)
                throw new Exception("Invalid audio data: "+name);
            if(Mathf.Abs(data[0])>1e-6f || Mathf.Abs(data[data.Length-1])>1e-6f)throw new Exception("Unfaded audio edge: "+name);
            originals[name]=original;updated[name]=data;
            lines.Add(name+": "+data.Length+" samples; peak="+Peak(data).ToString("F3")+"; RMS "+Rms(original).ToString("F4")+" -> "+Rms(data).ToString("F4")+"; finite/no clipping/fades PASS");
        }
        foreach(var name in Names)
        {
            var clip=SoundSynth.Save("Assets/_Game/Audio",name,updated[name]);
            if(AssetDatabase.AssetPathToGUID("Assets/_Game/Audio/"+name+".wav")!=guids[name])throw new Exception("Clip GUID changed");
            clip.LoadAudioData();var decoded=new float[clip.samples*clip.channels];
            if(!clip.GetData(decoded,0) || clip.channels!=1 || Peak(decoded)<.1f || Peak(decoded)>1f)
                throw new Exception("Imported clip verification failed: "+name);
        }
        var driver=UnityEngine.Object.FindObjectsByType<Reservoir.PistolViewModel>(FindObjectsInactive.Include).FirstOrDefault();
        float duration=driver!=null && driver.ammo!=null ? driver.ammo.ReloadDuration : 1.5f;
        float speed=2.25f/Mathf.Max(duration,.1f);
        var before=new float[(int)((duration+.75f)*SoundSynth.SR)];var after=new float[before.Length];
        var sequence=new[]{"reload_slide_pull","reload_mag_release","reload_mag_insert","reload_slide_release"};
        var offsets=new[]{.12f,.25f,1.19f,1.59f};
        for(int e=0;e<sequence.Length;e++)
        {
            int start=(int)(offsets[e]/speed*SoundSynth.SR);
            for(int i=0;i<updated[sequence[e]].Length && start+i<after.Length;i++)
            { before[start+i]+=originals[sequence[e]][i];after[start+i]+=updated[sequence[e]][i]; }
        }
        float gain=Mathf.Min(1,.94f/Mathf.Max(Peak(before),Peak(after)));
        for(int i=0;i<before.Length;i++){before[i]*=gain;after[i]*=gain;}
        Directory.CreateDirectory("AudioPreviews");
        Wave("AudioPreviews/reload_before.wav",before);Wave("AudioPreviews/reload_richer.wav",after);
        foreach(var entry in protectedFiles)if(Hash(entry.Key)!=entry.Value)throw new Exception("Scene changed during audio rebuild: "+entry.Key);
        lines.Add("Five original AudioClip GUIDs preserved; decoded mono samples loaded successfully.");
        lines.Add("All scene file hashes unchanged during audio regeneration.");
        lines.Add("Existing reload event times and eventVolume=1 retained; only five WAV assets regenerated.");
        lines.Add("References: craft-game-floors/references/game-audio.md; Unity 6000.6 AudioClip.GetData and AudioSource.PlayOneShot.");
        File.WriteAllLines(Path.Combine(backup,"validation.txt"),lines);
        AssetDatabase.SaveAssets();
        return string.Join("\n",lines)+"\nBackup="+backup+"\nPreview=AudioPreviews/reload_richer.wav";
    }
}
