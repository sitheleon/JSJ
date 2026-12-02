using System.IO; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
GameStateManager.Instance.SetState(ReservoirGameState.Playing);
var main = Object.FindAnyObjectByType<ReservoirFirstPersonController>().PlayerCamera;
var go = new GameObject("CS"){hideFlags=HideFlags.HideAndDontSave}; var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.enabled=false; cam.nearClipPlane=.01f;
var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing=true; d.volumeLayerMask=~0;
var rt = new RenderTexture(1280,720,24); var img = new Texture2D(1280,720,TextureFormat.RGB24,false);
void Shot(Vector3 pos, Vector3 look, float fov, string n){ cam.fieldOfView=fov; cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look-pos)); cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,1280,720),0,0); img.Apply(); RenderTexture.active=null; File.WriteAllBytes($"Screenshots/Chemlight/{n}.png", img.EncodeToPNG()); }
var pk = GameObject.Find("Chemlight_0"); var m = pk.transform.Find("ChemlightModel").position;
Shot(m + new Vector3(.5f,.25f,-.5f), m, 40, "pickup_close"); Shot(m + new Vector3(1.4f,1.0f,-1.4f), m, 55, "pickup_room");
cam.targetTexture=null; Object.DestroyImmediate(go); return "ok";
