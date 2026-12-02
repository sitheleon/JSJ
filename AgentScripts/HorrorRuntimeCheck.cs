using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Reservoir;
using Object=UnityEngine.Object;

public static class HorrorRuntimeCheck
{
    static string Backup=>File.ReadAllText("AgentScripts/HorrorBackup.txt").Trim();
    public static string Prepare()
    {
        string path=SaveManager.FilePath;
        File.WriteAllText(Path.Combine(Backup,"save-file-path.txt"),path);
        bool exists=File.Exists(path);File.WriteAllText(Path.Combine(Backup,"save-existed.txt"),exists.ToString());
        if(exists)File.Copy(path,Path.Combine(Backup,"player-save.before.json"),true);
        return "Playback restore point ready; player save backed up="+exists;
    }
    public static string Restore()
    {
        string expected=Path.GetFullPath(Path.Combine(Application.persistentDataPath,"reservoir-progress.json"));
        string original=Path.GetFullPath(File.ReadAllText(Path.Combine(Backup,"save-file-path.txt")));
        if(!string.Equals(original,expected,StringComparison.OrdinalIgnoreCase))throw new Exception("Unexpected save path; refusing restore");
        if(bool.Parse(File.ReadAllText(Path.Combine(Backup,"save-existed.txt"))))File.Copy(Path.Combine(Backup,"player-save.before.json"),original,true);
        else if(File.Exists(original))File.Delete(original);
        return "Player progress restored to pre-verification state";
    }
    public static async Task<string> Run()
    {
        if(!EditorApplication.isPlaying)throw new Exception("Play Mode required");
        var player=Object.FindAnyObjectByType<ReservoirFirstPersonController>();var camera=player.PlayerCamera;
        var dread=Object.FindAnyObjectByType<BasementDread>();var body=player.GetComponent<CharacterController>();
        var enemies=Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include);
        var states=enemies.Select(e=>e.enabled).ToArray();var position=player.transform.position;var rotation=player.transform.rotation;
        bool movement=player.enabled,collision=body.enabled;float timeScale=Time.timeScale;
        int frame=Time.frameCount;double start=Time.realtimeSinceStartupAsDouble;bool audioPlayed=false;
        try
        {
            Application.runInBackground=true;Time.timeScale=1;
            await Task.Delay(250);if(Time.frameCount==frame)throw new Exception("Player loop is not advancing");
            if(dread==null || dread.beats.Length!=6 || dread.beats.Any(b=>b.source==null||b.clip==null))throw new Exception("Environmental beats not configured");
            foreach(var enemy in enemies)enemy.enabled=false;
            player.enabled=false;body.enabled=false;
            var entrance=dread.beats[0];player.transform.position=new Vector3(entrance.listenerPoint.x,position.y,entrance.listenerPoint.z);Physics.SyncTransforms();
            double deadline=EditorApplication.timeSinceStartup+9;
            while(!entrance.played && EditorApplication.timeSinceStartup<deadline){audioPlayed|=entrance.source.isPlaying;await Task.Delay(40);}
            if(!entrance.played)throw new Exception("Entrance beat did not fire");
            await Task.Delay(100);audioPlayed|=entrance.source.isPlaying;
            int first=dread.CompletedBeats;
            player.transform.position=position;await Task.Delay(250);
            player.transform.position=new Vector3(entrance.listenerPoint.x,position.y,entrance.listenerPoint.z);await Task.Delay(350);
            if(dread.CompletedBeats!=first)throw new Exception("Entrance event repeated on revisiting");
            var corridor=dread.beats[5];player.transform.position=new Vector3(0,position.y,65);Physics.SyncTransforms();
            var lamp=corridor.lamp.GetComponent<Light>();float initial=lamp.intensity,min=initial;
            deadline=EditorApplication.timeSinceStartup+11;
            while(!corridor.played && EditorApplication.timeSinceStartup<deadline){await Task.Delay(35);min=Mathf.Min(min,lamp.intensity);}
            if(!corridor.played)throw new Exception("Corridor beat did not fire");
            for(int i=0;i<12;i++){await Task.Delay(40);min=Mathf.Min(min,lamp.intensity);audioPlayed|=corridor.source.isPlaying;}
            if(min>initial*.8f)throw new Exception("Authored lamp dip did not run");
            if(!audioPlayed)throw new Exception("Environmental AudioSources did not play");
            int invalid=Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include).Count(p=>{var v=p.velocityOverLifetime;return v.enabled&&(v.x.mode!=v.y.mode||v.x.mode!=v.z.mode);});
            if(invalid!=0)throw new Exception("Mixed particle velocity modes remain");
            var occluded=Object.FindObjectsByType<SpatialAudioOcclusion>().Where(o=>o.Obstructed && o.GetComponent<AudioSource>().isPlaying).ToArray();
            if(occluded.Length==0)throw new Exception("No wall-damped playing source observed");
            var profile=GameObject.Find("HorrorRealism").GetComponent<Volume>().sharedProfile;
            if(!profile.TryGet<ColorAdjustments>(out var grade) || !grade.postExposure.overrideState ||
                !camera.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing)throw new Exception("Post-processing not active");
            var reload=Object.FindAnyObjectByType<PistolViewModel>();
            if(reload.eventClips.Count(c=>c!=null&&c.name=="Gun Reload Sound Effect-(HD)")!=2)throw new Exception("Reload recording changed");
            int dust=GameObject.Find("HorrorRealism").GetComponentsInChildren<ParticleSystem>().Sum(p=>p.particleCount);
            if(dust==0)throw new Exception("Ambient motes are not simulating");
            string report="PASS: frames advanced="+(Time.frameCount-frame)+"; observed seconds="+(Time.realtimeSinceStartupAsDouble-start).ToString("F1")+
                "; entry beat once; corridor beat once; lamp min ratio="+(min/initial).ToString("F2")+
                "; audio played; wall-damped sources="+occluded.Length+"; mixed particle modes=0; active dust="+dust+
                "; mild threat breathing="+dread.Unease.ToString("F2")+"; selected reload clip retained.";
            File.WriteAllText(Path.Combine(Backup,"runtime-validation.txt"),report);
            return report;
        }
        finally
        {
            player.transform.SetPositionAndRotation(position,rotation);body.enabled=collision;player.enabled=movement;
            for(int i=0;i<enemies.Length;i++)if(enemies[i]!=null)enemies[i].enabled=states[i];
            Time.timeScale=timeScale;Physics.SyncTransforms();
        }
    }
    public static string Pose(int which)
    {
        var player=Object.FindAnyObjectByType<ReservoirFirstPersonController>();var body=player.GetComponent<CharacterController>();var cam=player.PlayerCamera;
        if(which==0)return "Spawn ready";
        foreach(var enemy in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))enemy.enabled=false;
        player.enabled=false;body.enabled=false;var mount=player.GetComponent<BodycamCamera>();if(mount)mount.enabled=false;
        var go=cam.transform;Vector3 eye=which==1?new Vector3(.1f,1.58f,64):new Vector3(7.6f,1.68f,26);
        Vector3 target=which==1?new Vector3(.5f,1.25f,68):new Vector3(0,1.5f,35);
        player.transform.position=eye-Vector3.up*1.58f;go.position=eye;go.rotation=Quaternion.LookRotation(target-eye);
        if(which==2)
        {
            var ammo=player.GetComponent<WeaponAmmo>();ammo.RestoreSavedAmmo(4,24);ammo.BeginReload();
        }
        Physics.SyncTransforms();return "Runtime photo pose "+which;
    }
}
