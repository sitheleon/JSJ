using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
namespace Reservoir {
[DefaultExecutionOrder(-400)]
public sealed class FinalSession:MonoBehaviour {
 public static FinalSession Instance{get;private set;}
 public MissionManager mission;public MainPumpController pump;public ReservoirFirstPersonController player;public FinalCheckpoint[] checkpoints;
 readonly HashSet<string> collected=new(),dead=new();
 FinalCheckpoint checkpoint;bool initialized,restoring;
 public bool IsRestoring=>restoring;
 public bool IsEnemyDead(string id)=>!string.IsNullOrEmpty(id)&&dead.Contains(id);
 public string CheckpointId=>checkpoint!=null?checkpoint.GetComponent<StableSaveId>().Id:"";
 void Awake(){Instance=this;}
 void OnDestroy(){if(Instance==this)Instance=null;}
 public IEnumerator Initialize(bool load) {
  restoring=true;checkpoint=checkpoints[0];
  foreach(var item in Object.FindObjectsByType<RecoveryPickup>()){var id=item.GetComponent<StableSaveId>()?.Id;if(!string.IsNullOrEmpty(id))item.Consumed+=()=>collected.Add(id);}
  foreach(var enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include)){var id=enemy.GetComponent<StableSaveId>()?.Id;if(!string.IsNullOrEmpty(id))enemy.Died+=()=>dead.Add(id);}
  foreach(var torch in Object.FindObjectsByType<FlashlightPickup>()){var id=torch.GetComponent<StableSaveId>()?.Id;if(!string.IsNullOrEmpty(id))torch.Consumed+=()=>collected.Add(id);}
  foreach(var box in Object.FindObjectsByType<AmmoPickup>()){var id=box.GetComponent<StableSaveId>()?.Id;if(!string.IsNullOrEmpty(id))box.Consumed+=()=>collected.Add(id);}
  yield return null;
  if(load){if(SaveManager.TryRead(out var data,out var error)){if(!Apply(data,out error))GameStateManager.Instance.UI.Notify(error);}else GameStateManager.Instance.UI.Notify(error);}
  initialized=true;restoring=false;pump.Stopped+=PumpStopped;
  GameSettings.Apply();GameStateManager.Instance.SetState(ReservoirGameState.Playing);
  if(!load)Save(out _);
 }
 void OnDisable(){if(pump!=null)pump.Stopped-=PumpStopped;}
 void PumpStopped(){if(initialized&&!restoring){checkpoint=checkpoints.Last(c=>c.minimumStage<=mission.Stage);Save(out _);}}
 public void ReachCheckpoint(FinalCheckpoint candidate){if(!initialized||restoring||mission.Stage<candidate.minimumStage||candidate==checkpoint)return;if(System.Array.IndexOf(checkpoints,candidate)<System.Array.IndexOf(checkpoints,checkpoint))return;checkpoint=candidate;Save(out _);}
 bool Safe(FinalCheckpoint point) {
  var p=point.spawn;
  foreach(var collider in Physics.OverlapCapsule(p+Vector3.up*.4f,p+Vector3.up*1.45f,.28f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
   if(!collider.transform.IsChildOf(player.transform))return false;
  if(!NavMesh.SamplePosition(p,out var hit,1f,NavMesh.AllAreas)||Vector3.Distance(hit.position,p)>1)return false;
  return Object.FindObjectsByType<EnemyAI>().All(e=>e.State==EnemyState.Dead||Vector3.Distance(e.transform.position,p)>3.5f);
 }
 public bool Save(out string message){
  message="현재 상태에서는 저장할 수 없습니다.";if(!initialized||restoring||player.GetComponent<PlayerHealth>().IsDead||mission.Stage==MissionStage.Complete)return false;
  var choice=checkpoints.Where(c=>c.minimumStage<=mission.Stage&&Safe(c)).OrderByDescending(c=>System.Array.IndexOf(checkpoints,c)).FirstOrDefault();
  if(choice==null){message="안전한 체크포인트를 찾을 수 없습니다.";GameStateManager.Instance.UI.Notify(message);return false;}checkpoint=choice;
  var hp=player.GetComponent<PlayerHealth>();var water=player.GetComponent<PlayerHydration>();var ammo=player.GetComponent<WeaponAmmo>();int[] bagTypes=System.Array.Empty<int>();float[] bagAmounts=System.Array.Empty<float>();var bag=player.GetComponent<PlayerInventory>();if(bag!=null)bag.Capture(out bagTypes,out bagAmounts);
  var data=new ProgressSave{checkpointId=CheckpointId,position=checkpoint.spawn,yaw=checkpoint.yaw,health=hp.CurrentHealth,hydration=water.CurrentHydration,magazine=ammo.Magazine,reserve=ammo.Reserve,inventoryTypes=bagTypes,inventoryAmounts=bagAmounts,mission=(int)mission.Stage,pumpRunning=pump.IsRunning,valves=Object.FindObjectsByType<ValveController>().Select(v=>new ValveSave{id=v.GetComponent<StableSaveId>().Id,closed=v.IsClosed}).ToArray(),collected=collected.ToArray(),deadEnemies=dead.ToArray(),spoken=Object.FindAnyObjectByType<StorySubtitles>().CaptureSpoken(),horror=Object.FindObjectsByType<HorrorEventTrigger>().Where(e=>e.Fired).Select(e=>e.GetComponent<StableSaveId>().Id).ToArray()};
  bool success=SaveManager.Write(data,out message);GameStateManager.Instance.UI.Notify(message);return success;
 }
 public bool Apply(ProgressSave data,out string error){
  if(!SaveManager.Validate(data,out error))return false;
  var point=checkpoints.FirstOrDefault(c=>c.GetComponent<StableSaveId>().Id==data.checkpointId);
  var valves=Object.FindObjectsByType<ValveController>();
  if(point==null||point.minimumStage>(MissionStage)data.mission||Vector3.Distance(point.spawn,data.position)>.1f||valves.Any(v=>!data.valves.Any(s=>s.id==v.GetComponent<StableSaveId>().Id))||!Safe(point)){error="저장된 체크포인트가 현재 레벨과 맞지 않거나 안전하지 않습니다. 처음부터 시작합니다.";return false;}
  collected.Clear();collected.UnionWith(data.collected);dead.Clear();dead.UnionWith(data.deadEnemies);
  foreach(var item in Object.FindObjectsByType<RecoveryPickup>())if(collected.Contains(item.GetComponent<StableSaveId>().Id))item.gameObject.SetActive(false);
  foreach(var torch in Object.FindObjectsByType<FlashlightPickup>())if(collected.Contains(torch.GetComponent<StableSaveId>()?.Id??""))torch.RestoreTaken(player.GetComponent<PlayerFlashlight>());
  foreach(var box in Object.FindObjectsByType<AmmoPickup>())if(collected.Contains(box.GetComponent<StableSaveId>()?.Id??""))box.gameObject.SetActive(false);
  foreach(var enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include))if(dead.Contains(enemy.GetComponent<StableSaveId>().Id))enemy.gameObject.SetActive(false);
  foreach(var valve in valves)valve.RestoreSavedState(data.valves.First(s=>s.id==valve.GetComponent<StableSaveId>().Id).closed);
  pump.RestoreSavedState(data.pumpRunning);Object.FindAnyObjectByType<PumpPresentation>()?.SynchronizeSavedState();Object.FindAnyObjectByType<StorySubtitles>().RestoreSpoken(data.spoken);
  foreach(var e in Object.FindObjectsByType<HorrorEventTrigger>())if(data.horror.Contains(e.GetComponent<StableSaveId>().Id))e.RestoreFired();
  mission.RestoreSavedStage((MissionStage)data.mission);
  player.GetComponent<PlayerHealth>().RestoreSavedHealth(data.health);player.GetComponent<PlayerHydration>().SetHydration(data.hydration);player.GetComponent<WeaponAmmo>().RestoreSavedAmmo(data.magazine,data.reserve);var bag=player.GetComponent<PlayerInventory>();if(bag!=null)bag.Restore(data.inventoryTypes,data.inventoryAmounts);
  var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.SetPositionAndRotation(point.spawn,Quaternion.Euler(0,point.yaw,0));controller.enabled=true;Physics.SyncTransforms();checkpoint=point;error="";return true;
 }
}
}

