using UnityEngine;
namespace Reservoir {
public sealed class PumpPresentation:MonoBehaviour {
 public MainPumpController pump;public Transform rotor;public ArtAudioCue[] machineAudio;public ArtAudioCue stopCue;
 public bool IsRotating=>pump!=null && pump.IsRunning;
 void OnEnable(){pump.Stopped+=Stop;}
 void OnDisable(){if(pump!=null)pump.Stopped-=Stop;}
 void Stop(){foreach(var a in machineAudio)if(a!=null)a.Stop();stopCue?.Play();}
 public void SynchronizeSavedState(){if(pump!=null&&!pump.IsRunning)foreach(var cue in machineAudio)if(cue!=null)cue.Stop();}
 void Update(){if(IsRotating && rotor!=null)rotor.Rotate(0,0,Time.deltaTime*210,Space.Self);}
}}

