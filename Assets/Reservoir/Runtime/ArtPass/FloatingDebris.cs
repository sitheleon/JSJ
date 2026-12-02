using UnityEngine;
namespace Reservoir {
public sealed class FloatingDebris:MonoBehaviour{
 Vector3 rest;float phase;
 void Awake(){rest=transform.localPosition;phase=rest.x*2+rest.z;}
 void Update(){transform.localPosition=rest+Vector3.up*(Mathf.Sin(Time.time*.7f+phase)*.018f);transform.localRotation=Quaternion.Euler(Mathf.Sin(Time.time*.5f+phase)*3,phase*13,Mathf.Sin(Time.time+phase)*2);}
}}
