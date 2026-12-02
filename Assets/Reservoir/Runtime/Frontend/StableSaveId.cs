using UnityEngine;
namespace Reservoir {
[DisallowMultipleComponent]
public sealed class StableSaveId : MonoBehaviour {
 [SerializeField] string id;
 public string Id => id;
 public void Assign(string value) { id=value; }
}
}
