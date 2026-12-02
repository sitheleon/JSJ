using UnityEngine;
namespace Reservoir {
[RequireComponent(typeof(BoxCollider),typeof(StableSaveId))]
public sealed class FinalCheckpoint:MonoBehaviour {
 public Vector3 spawn; public MissionStage minimumStage; public float yaw;
 void OnTriggerEnter(Collider other){if(other.GetComponentInParent<PlayerHealth>()!=null)FinalSession.Instance?.ReachCheckpoint(this);}
}
}
