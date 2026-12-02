using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Reservoir;

public static class SwitchReloadSound
{
    const string AssetPath = "Assets/_Game/Audio/new/Gun Reload Sound Effect-(HD).wav";
    const string ScenePath = "Assets/_Game/Scenes/Level_Reservoir_Final.unity";
    static bool Within(float time,PistolViewModel.Section section) => time >= section.start && time <= section.end;
    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Apply in Edit Mode");
        var driver=UnityEngine.Object.FindObjectsByType<PistolViewModel>(FindObjectsInactive.Include).Single(p=>p.gameObject.scene.path==ScenePath);
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(AssetPath);
        if(clip==null || clip.length<=0 || clip.length>driver.ammo.ReloadDuration)throw new Exception("Reload clip missing or exceeds reload duration");
        clip.LoadAudioData();var data=new float[clip.samples*clip.channels];
        if(!clip.GetData(data,0) || data.All(v=>Mathf.Abs(v)<.0001f))throw new Exception("Reload recording is not decoded");
        string backup=File.ReadAllText("AgentScripts/ReloadReplacementBackup.txt").Trim();
        if(!EditorSceneManager.SaveScene(driver.gameObject.scene,Path.Combine(backup,"Level_Reservoir_Final.before.unity"),true))
            throw new IOException("Scene backup failed");
        File.WriteAllText(Path.Combine(backup,"PistolViewModel.before.json"),JsonUtility.ToJson(driver,true));
        var pairs=new List<KeyValuePair<float,AudioClip>>();
        for(int i=0;i<driver.eventTimes.Length && i<driver.eventClips.Length;i++)
            if(!Within(driver.eventTimes[i],driver.reload) && !Within(driver.eventTimes[i],driver.emptyReload))
                pairs.Add(new KeyValuePair<float,AudioClip>(driver.eventTimes[i],driver.eventClips[i]));
        pairs.Add(new KeyValuePair<float,AudioClip>(driver.reload.start+.001f,clip));
        pairs.Add(new KeyValuePair<float,AudioClip>(driver.emptyReload.start+.001f,clip));
        pairs=pairs.OrderBy(p=>p.Key).ToList();
        Undo.RecordObject(driver,"Replace reload sound");
        driver.eventTimes=pairs.Select(p=>p.Key).ToArray();driver.eventClips=pairs.Select(p=>p.Value).ToArray();
        EditorUtility.SetDirty(driver);
        if(PrefabUtility.IsPartOfPrefabInstance(driver))PrefabUtility.RecordPrefabInstancePropertyModifications(driver);
        if(driver.weapon!=null)
        {
            var weapon=new SerializedObject(driver.weapon);var fallback=weapon.FindProperty("reloadClip");
            if(fallback!=null && fallback.objectReferenceValue!=null)
            {Undo.RecordObject(driver.weapon,"Remove duplicate reload audio");fallback.objectReferenceValue=null;weapon.ApplyModifiedProperties();}
            var presentation=driver.weapon.GetComponent<WeaponPresentation>();
            if(presentation!=null && presentation.reloadCue!=null && presentation.reloadCue.clip!=null)
            {Undo.RecordObject(presentation.reloadCue,"Remove duplicate reload cue");presentation.reloadCue.clip=null;EditorUtility.SetDirty(presentation.reloadCue);}
        }
        foreach(var section in new[]{driver.reload,driver.emptyReload})
            if(pairs.Count(p=>Within(p.Key,section) && p.Value==clip)!=1 ||
               pairs.Any(p=>Within(p.Key,section) && p.Value!=clip))throw new Exception("Reload should have exactly one recording");
        EditorSceneManager.MarkSceneDirty(driver.gameObject.scene);
        if(!EditorSceneManager.SaveScene(driver.gameObject.scene))throw new IOException("Scene save failed");
        AssetDatabase.SaveAssets();
        string result="Applied "+AssetPath+"; length="+clip.length.ToString("F3")+" s; channels="+clip.channels+
            "; normal/empty reload: one recording each; eventVolume="+driver.eventVolume+"; retained other events="+(pairs.Count-2)+"; backup="+backup;
        File.WriteAllText(Path.Combine(backup,"validation.txt"),result);
        return result;
    }
    public static async Task<string> VerifyPlayback()
    {
        if(!EditorApplication.isPlaying)throw new Exception("Play Mode required");
        var p=UnityEngine.Object.FindAnyObjectByType<PistolViewModel>();var ammo=p.ammo;
        int savedMagazine=ammo.Magazine,savedReserve=ammo.Reserve;float savedScale=Time.timeScale;
        string expected=AssetDatabase.LoadAssetAtPath<AudioClip>(AssetPath).name;
        int totalBefore=p.EventsPlayed;bool heard=false;
        try
        {
            Time.timeScale=1;
            for(int pass=0;pass<2;pass++)
            {
                ammo.RestoreSavedAmmo(pass==0?ammo.MagazineCapacity-1:1,Mathf.Max(savedReserve,ammo.MagazineCapacity*2));
                if(pass==1){ammo.TryConsumeRound();p.PreviewShot();await Task.Delay(80);}
                int count=p.EventsPlayed;
                if(!ammo.BeginReload())throw new Exception("Reload could not begin");
                double deadline=EditorApplication.timeSinceStartup+ammo.ReloadDuration+3;
                while(ammo.IsReloading && EditorApplication.timeSinceStartup<deadline)
                {heard|=p.eventSource.isPlaying;await Task.Delay(35);}
                await Task.Delay(80);
                if(ammo.IsReloading || p.EventsPlayed-count!=1 || p.LastEvent!=expected)
                    throw new Exception("Reload playback count or clip mismatch on pass "+pass);
            }
            if(!heard)throw new Exception("AudioSource did not report playback");
            return "PASS: normal reload=1, empty reload=1; selected recording="+expected+
                "; audible source playing=true; total reload events="+(p.EventsPlayed-totalBefore)+"; eventVolume="+p.eventVolume;
        }
        finally{ammo.RestoreSavedAmmo(savedMagazine,savedReserve);Time.timeScale=savedScale;}
    }
}
