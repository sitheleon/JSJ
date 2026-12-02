using System.IO; using UnityEngine; using UnityEngine.Rendering.Universal; using Reservoir;
GameStateManager.Instance.SetState(ReservoirGameState.Playing);
var s = System.Linq.Enumerable.First(Object.FindObjectsByType<ThrownChemlight>(FindObjectsSortMode.None), x => x.name == (System.IO.File.Exists("AgentScripts/Fb/cl_target.txt") ? System.IO.File.ReadAllText("AgentScripts/Fb/cl_target.txt").Trim() : "Chemlight_Thrown")); var main = Object.FindAnyObjectByType<ReservoirFirstPersonController>().PlayerCamera;
main.transform.rotation = Quaternion.LookRotation(s.transform.position - main.transform.position);
var go = new GameObject("CS"){hideFlags=HideFlags.HideAndDontSave}; var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.enabled=false; cam.nearClipPlane=.01f;
var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing=true; d.volumeLayerMask=~0;
var rt = new RenderTexture(1280,720,24); var img = new Texture2D(1280,720,TextureFormat.RGB24,false);
void Shot(Vector3 pos, Vector3 look, float fov, string n){ cam.fieldOfView=fov; cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look-pos)); cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,1280,720),0,0); img.Apply(); RenderTexture.active=null; File.WriteAllBytes($"Screenshots/Chemlight/{n}.png", img.EncodeToPNG()); }
var c = s.transform.position;
Shot(main.transform.position, c, 60, "thrown_pov");
Shot(c + new Vector3(.25f,.18f,-.25f), c, 40, "thrown_close");
Shot(c + new Vector3(-3.5f,1.7f,-3f), c, 60, "thrown_room");
var pk = GameObject.Find("Chemlight_1"); if (pk) { var m = pk.transform.Find("ChemlightModel").position; Shot(m + new Vector3(.35f,.12f,-.35f), m, 40, "pickup_close"); Shot(m + new Vector3(1.6f,.9f,-1.6f), m, 55, "pickup_room"); }
cam.targetTexture=null; Object.DestroyImmediate(go);
return "ok " + c;
