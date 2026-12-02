using System.Collections;
using UnityEngine;
namespace Reservoir {
public enum HorrorEventKind { Approach, ReservoirEntry, EnemyDiscovery, PumpStop, CorridorEntry }
public sealed class HorrorEventTrigger:MonoBehaviour {
 public HorrorEventKind kind;public Light[] lights;public ArtAudioCue cue;
 public MissionManager mission;public MainPumpController pump;public PlayerWeapon weapon;
 public bool Fired{get;private set;} public int FiredCount{get;private set;}
 void OnEnable(){if(mission!=null)mission.StageChanged+=StageChanged;if(pump!=null)pump.Stopped+=PumpStopped;}
 void Start(){if(kind==HorrorEventKind.EnemyDiscovery)StartCoroutine(Discover());}
 void OnDisable(){if(mission!=null)mission.StageChanged-=StageChanged;if(pump!=null)pump.Stopped-=PumpStopped;}
 void StageChanged(MissionStage stage){if(kind==HorrorEventKind.ReservoirEntry && stage==MissionStage.CrossReservoir)Fire();}
 void PumpStopped(){if(kind==HorrorEventKind.PumpStop)Fire();}
 void OnTriggerEnter(Collider other){if((kind==HorrorEventKind.Approach||kind==HorrorEventKind.CorridorEntry)&&other.GetComponentInParent<PlayerHealth>()!=null)Fire();}
 IEnumerator Discover(){
  var wait=new WaitForSeconds(.2f);var camera=weapon.GetComponent<ReservoirFirstPersonController>().PlayerCamera;
  while(!Fired){
   foreach(var e in Object.FindObjectsByType<EnemyAI>()){
    if(e.State==EnemyState.Dead)continue;var point=e.transform.position+Vector3.up*1.4f;var v=camera.WorldToViewportPoint(point);
    if(v.z<=0||v.z>14||v.x<0||v.x>1||v.y<0||v.y>1)continue;
    if(Physics.Raycast(camera.transform.position,point-camera.transform.position,out var hit,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider.GetComponentInParent<EnemyAI>()==e){Fire();yield break;}
   }yield return wait;
  }
 }
 public void RestoreFired(){Fired=true;FiredCount=1;}
 public void Fire(){if(Fired)return;Fired=true;FiredCount++;cue?.Play();if(lights!=null&&lights.Length>0)StartCoroutine(Pulse());}
 IEnumerator Pulse(){
  var intensity=new float[lights.Length];
  for(int i=0;i<lights.Length;i++)if(lights[i]!=null){
   intensity[i]=lights[i].intensity;
   var ballast=lights[i].GetComponent<LightFlicker>();if(ballast!=null)ballast.Dip(1.1f,.48f);
  }
  for(float t=0;t<1.1f;t+=Time.deltaTime){
   float k=t<.1f?Mathf.Lerp(1,.48f,t/.1f):Mathf.SmoothStep(.48f,1,(t-.1f));
   for(int i=0;i<lights.Length;i++)if(lights[i]!=null && lights[i].GetComponent<LightFlicker>()==null)lights[i].intensity=intensity[i]*k;
   yield return null;
  }
  for(int i=0;i<lights.Length;i++)if(lights[i]!=null && lights[i].GetComponent<LightFlicker>()==null)lights[i].intensity=intensity[i];
 }
}}

