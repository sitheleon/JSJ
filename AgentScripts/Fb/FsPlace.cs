using UnityEngine; using Reservoir; using System.Reflection; using System.Linq;
var tag = System.IO.File.ReadAllText("AgentScripts/Fb/fs_spot.txt").Trim().Split(' ');
var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
var anchor = GameObject.Find(tag[0]).transform.position;
var pos = anchor + new Vector3(float.Parse(tag[1]), 0, float.Parse(tag[2]));
if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point + Vector3.up * .05f;
var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, float.Parse(tag[3]), 0)); cc.enabled = true;
typeof(ReservoirFirstPersonController).GetField("pitch", BindingFlags.NonPublic|BindingFlags.Instance).SetValue(p, float.Parse(tag[4]));
var f = p.GetComponent<PlayerFlashlight>(); if (f != null) { f.Grant(false); if (f.torch) f.torch.enabled = true; }
foreach (var e in Object.FindObjectsByType<EnemyAI>()) e.enabled = false;
p.GetComponent<PlayerHealth>().RestoreSavedHealth(100);
return "at " + p.transform.position;
