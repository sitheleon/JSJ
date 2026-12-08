# args: floodTime speedMul damageMul attackIntervalMul runs
cd /c/Users/pxvne/JSJ
sed "s|var seq = Object.FindAnyObjectByType<ExitSequence>(); var pad|var seq = Object.FindAnyObjectByType<ExitSequence>(); seq.floodTime = $1f; seq.floodAt = ${FA:-0}f; seq.speedMul = $2f; seq.damageMul = $3f; seq.attackIntervalMul = $4f; var pad|" AgentScripts/B2/B3Play.cs > AgentScripts/Flood2/Tune.cs; echo 'return await B3Real.Run();' >> AgentScripts/Flood2/Tune.cs
for n in $(seq 1 $5); do unity command editor.playmode stop >/dev/null 2>&1; sleep 3; unity command editor.playmode start >/dev/null 2>&1
for i in $(seq 1 20); do r=$(unity command script eval --code 'return UnityEditor.EditorApplication.isPlaying && UnityEngine.Time.frameCount > 60;' 2>&1 | grep result); echo "$r" | grep -q True && break; sleep 3; done
echo "[ft $1 sp $2 dm $3 ai $4] $(unity command script eval --file AgentScripts/Flood2/Tune.cs --timeout 150 2>&1 | grep 'result: stage')"; done
unity command editor.playmode stop >/dev/null 2>&1
