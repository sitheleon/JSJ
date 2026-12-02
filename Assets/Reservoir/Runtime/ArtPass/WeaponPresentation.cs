using UnityEngine;
namespace Reservoir {
[DisallowMultipleComponent]
public sealed class WeaponPresentation : MonoBehaviour {
 public PlayerWeapon weapon;public WeaponAmmo ammo;public Transform reloadPivot;public ParticleSystem casingParticles;
 public ParticleSystem[] impacts;public ArtAudioCue shotCue,reloadCue;public Material casingMaterial;
 int impactIndex;bool reloading;float reloadAt;Vector3 rest;Quaternion restRotation;
 public int ShotEffectsCount{get;private set;} public int ImpactCount{get;private set;}
 void Awake(){rest=reloadPivot.localPosition;restRotation=reloadPivot.localRotation;}
 void OnEnable(){weapon.ShotFired+=Shot;ammo.Changed+=AmmoChanged;}
 void OnDisable(){if(weapon!=null)weapon.ShotFired-=Shot;if(ammo!=null)ammo.Changed-=AmmoChanged;if(reloadPivot!=null){reloadPivot.localPosition=rest;reloadPivot.localRotation=restRotation;}}
 void Shot(){
  ShotEffectsCount++;shotCue?.Play();casingParticles?.Emit(1);
  if(weapon.LastHitCollider==null || impacts==null || impacts.Length==0)return;
  var fx=impacts[impactIndex++%impacts.Length];fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
  fx.transform.position=weapon.LastHitPoint;
  var hit=weapon.LastHitCollider.GetComponent<EnemyHitbox>();
  var main=fx.main;main.startColor=hit==null?new Color(.5f,.38f,.22f):hit.Region==HitRegion.Head?new Color(.7f,.23f,.12f):new Color(.3f,.16f,.13f);
  fx.Emit(hit!=null && hit.Region==HitRegion.Head?12:7);ImpactCount++;
 }
 void AmmoChanged(){if(ammo.IsReloading && !reloading){reloadAt=Time.time;reloadCue?.Play();}reloading=ammo.IsReloading;}
 void LateUpdate(){
  if(reloadPivot==null)return;float a=reloading?Mathf.Sin(Mathf.Clamp01((Time.time-reloadAt)/ammo.ReloadDuration)*Mathf.PI):0;
  reloadPivot.localRotation=restRotation*Quaternion.Euler(a*24,0,-a*18);
  reloadPivot.localPosition=rest+new Vector3(-a*.035f,-a*.09f,0);
 }
}}
