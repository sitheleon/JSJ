using System.Collections;
using UnityEngine;
namespace Reservoir {
[DisallowMultipleComponent]
public sealed class EnemyPresentation : MonoBehaviour {
 public EnemyAI ai; public EnemyHealth health; public Transform visual, torso, head, leftArm,rightArm,leftLeg,rightLeg;
 public ArtAudioCue attackCue, hitCue;
 float gait,attackAt=-100,hitAt=-100; bool dead;
 public float GaitPhase => gait;
 public bool DeathStarted => dead;
 void OnEnable(){ai.AttackPerformed+=Attack;health.HitReceived+=Hit;health.Died+=Die;}
 void OnDisable(){if(ai!=null)ai.AttackPerformed-=Attack;if(health!=null){health.HitReceived-=Hit;health.Died-=Die;}}
 void Attack(){attackAt=Time.time;attackCue?.Play();}
 void Hit(int damage,HitRegion region,Vector3 point){hitAt=Time.time;hitCue?.Play();}
 void Die(){
  if(dead)return;dead=true;
  foreach(var c in GetComponentsInChildren<Collider>())c.enabled=false;
  StartCoroutine(Fall());
 }
 IEnumerator Fall(){var start=visual.localRotation;for(float t=0;t<.8f;t+=Time.deltaTime){visual.localRotation=Quaternion.Slerp(start,Quaternion.Euler(78,0,-12),Mathf.SmoothStep(0,1,t/.8f));yield return null;}visual.localRotation=Quaternion.Euler(78,0,-12);}
 void LateUpdate(){
  if(dead || ai==null || visual==null)return;
  float speed=ai.Agent!=null && ai.Agent.enabled ? ai.Agent.velocity.magnitude : 0;
  gait+=speed*Time.deltaTime*3.1f;
  float stride=Mathf.Sin(gait)*Mathf.Clamp01(speed/1.5f);
  float attack=Mathf.Max(0,1-(Time.time-attackAt)/.35f);
  float flinch=Mathf.Max(0,1-(Time.time-hitAt)/.18f);
  torso.localRotation=Quaternion.Euler(12+attack*24-flinch*12,0,Mathf.Sin(Time.time*1.3f)*1.5f);
  head.localRotation=Quaternion.Euler(-7+Mathf.Sin(Time.time*1.7f)*2,Mathf.Sin(Time.time*.7f)*5,5);
  leftArm.localRotation=Quaternion.Euler(stride*27-attack*65,0,13);
  rightArm.localRotation=Quaternion.Euler(-stride*34-attack*60,0,-8);
  leftLeg.localRotation=Quaternion.Euler(-stride*25,0,2);
  rightLeg.localRotation=Quaternion.Euler(stride*25,0,-3);
 }
}}
