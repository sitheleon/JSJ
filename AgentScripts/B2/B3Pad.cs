using UnityEngine; using Reservoir;
var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include);
var mm = Object.FindAnyObjectByType<MissionManager>();
return $"code '{pad.code}' unlocked {pad.Unlocked} padMission {(pad.mission ? pad.mission.name : "NULL")} same {pad.mission == mm} canEscape {mm.CanEscape} stage {mm.Stage} seq {(pad.sequence ? pad.sequence.name : "NULL")}";
