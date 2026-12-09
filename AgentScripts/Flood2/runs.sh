# args: label runs  — B3Real.Run with the scene's own values
cd /c/Users/pxvne/JSJ
for n in $(seq 1 $2); do unity command editor.playmode stop >/dev/null 2>&1; sleep 3; unity command editor.playmode start >/dev/null 2>&1
for i in $(seq 1 20); do r=$(unity command script eval --code 'return UnityEditor.EditorApplication.isPlaying && UnityEngine.Time.frameCount > 60;' 2>&1 | grep result); echo "$r" | grep -q True && break; sleep 3; done
echo "[$1] $(unity command script eval --file AgentScripts/Flood2/Plain.cs --timeout 150 2>&1 | grep 'result: stage')"; done
unity command editor.playmode stop >/dev/null 2>&1
