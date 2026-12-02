using UnityEngine;
namespace Reservoir {
public sealed class ValvePresentation:MonoBehaviour{
 public ValveController valve; public ArtAudioCue cue;
 bool active;
 void Update(){if(valve.IsTurning && !active){active=true;cue?.Play();}if(!valve.IsTurning)active=false;}
}}
