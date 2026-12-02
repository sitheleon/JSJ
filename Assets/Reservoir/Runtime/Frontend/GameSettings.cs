using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Reservoir {
public static class GameSettings {
 const string Prefix="Reservoir.Settings.";
 static bool loaded; static readonly Dictionary<AudioSource,float> baseVolumes=new();
 public static float Master{get;private set;}=1;public static float Sfx{get;private set;}=.8f;public static float Sensitivity{get;private set;}=.09f;
 public static bool Fullscreen{get;private set;}=true;public static int Width{get;private set;}=1920;public static int Height{get;private set;}=1080;public static int Quality{get;private set;}
 public static Vector2Int[] Resolutions { get {var values=Screen.resolutions.Select(r=>new Vector2Int(r.width,r.height)).Distinct().OrderBy(r=>r.x*r.y).ToArray();return values.Length>0?values:new[]{new Vector2Int(Screen.currentResolution.width>0?Screen.currentResolution.width:Screen.width,Screen.currentResolution.height>0?Screen.currentResolution.height:Screen.height)};} }
 public static void Load() {
  if(loaded)return;loaded=true;
  Master=Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix+"Master",1));Sfx=Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix+"Sfx",.8f));Sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"Sensitivity",.09f),.02f,.3f);
  Fullscreen=PlayerPrefs.GetInt(Prefix+"Fullscreen",1)==1;Width=PlayerPrefs.GetInt(Prefix+"Width",1920);Height=PlayerPrefs.GetInt(Prefix+"Height",1080);Quality=Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Quality",QualitySettings.GetQualityLevel()),0,Mathf.Max(0,QualitySettings.names.Length-1));
 }
 public static void Apply(bool display=false) {
  Load();AudioListener.volume=Master;if(QualitySettings.GetQualityLevel()!=Quality)QualitySettings.SetQualityLevel(Quality,true);
  foreach(var player in UnityEngine.Object.FindObjectsByType<ReservoirFirstPersonController>())player.MouseSensitivity=Sensitivity;
  foreach(var source in UnityEngine.Object.FindObjectsByType<AudioSource>()) {if(!baseVolumes.TryGetValue(source,out var volume)){volume=source.volume;baseVolumes[source]=volume;}source.volume=volume*Sfx;}
  foreach(var key in baseVolumes.Keys.Where(k=>k==null).ToArray())baseVolumes.Remove(key);
  if(display)ApplyDisplay();
 }
 static void ApplyDisplay() {
  var values=Resolutions;if(!values.Contains(new Vector2Int(Width,Height))){var nearest=values.OrderBy(v=>Mathf.Abs(v.x-Width)+Mathf.Abs(v.y-Height)).First();Width=nearest.x;Height=nearest.y;}
#if !UNITY_EDITOR
  Screen.SetResolution(Width,Height,Fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
#endif
 }
 public static void SetAudio(float master,float sfx){Master=Mathf.Clamp01(master);Sfx=Mathf.Clamp01(sfx);Persist();Apply();}
 public static void SetSensitivity(float value){Sensitivity=Mathf.Clamp(value,.02f,.3f);Persist();Apply();}
 public static void ToggleFullscreen(){Fullscreen=!Fullscreen;ApplyDisplay();Persist();}
 public static void CycleResolution(){var list=Resolutions;int current=Array.IndexOf(list,new Vector2Int(Width,Height));var next=list[(current+1)%list.Length];Width=next.x;Height=next.y;ApplyDisplay();Persist();}
 public static void CycleQuality(){Quality=(Quality+1)%Mathf.Max(1,QualitySettings.names.Length);Persist();Apply();}
 static void Persist(){PlayerPrefs.SetFloat(Prefix+"Master",Master);PlayerPrefs.SetFloat(Prefix+"Sfx",Sfx);PlayerPrefs.SetFloat(Prefix+"Sensitivity",Sensitivity);PlayerPrefs.SetInt(Prefix+"Fullscreen",Fullscreen?1:0);PlayerPrefs.SetInt(Prefix+"Width",Width);PlayerPrefs.SetInt(Prefix+"Height",Height);PlayerPrefs.SetInt(Prefix+"Quality",Quality);PlayerPrefs.Save();}
}
}

