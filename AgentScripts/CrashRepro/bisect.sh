#!/bin/bash
# usage: bisect.sh "path1" "path2" ...   -> builds level without those, runs, prints CRASH/OK
cd /c/Users/pxvne/JSJ
rm -rf "C:/Users/pxvne/AppData/Local/Temp/claude/cde66bcefd177a44/45fe84c1-01fd-4e8b-be68-d8055db1a48e/scratchpad/LevelOnly"
printf "%s\n" "$@" > AgentScripts/CrashRepro/remove.txt
"/c/Users/pxvne/AppData/Local/Unity/bin/unity.exe" command --project-path C:/Users/pxvne/JSJ --timeout 1200 --result-only script eval --file AgentScripts/CrashRepro/BisectBuild.cs 2>&1 | grep -iE "Succeeded|Failed|removed|error" | head -3
[ -f "C:/Users/pxvne/AppData/Local/Temp/claude/cde66bcefd177a44/45fe84c1-01fd-4e8b-be68-d8055db1a48e/scratchpad/LevelOnly/Reservoir.exe" ] || { echo "RESULT: BUILD FAILED"; exit 1; }
D="C:/Users/pxvne/AppData/Local/Temp/claude/cde66bcefd177a44/45fe84c1-01fd-4e8b-be68-d8055db1a48e/scratchpad/LevelOnly"; L="$D/run.log"; rm -f "$L"
"$D/Reservoir.exe" -logFile "$L" -screen-fullscreen 0 -screen-width 640 -screen-height 360 >/dev/null 2>&1 &
for i in $(seq 1 60); do sleep 1; grep -qE "Crash!!!|RESERVOIR\]|MainMenu state" "$L" 2>/dev/null && break; done
sleep 2; taskkill //F //IM Reservoir.exe >/dev/null 2>&1
if grep -q "Crash!!!" "$L"; then echo "RESULT: CRASH"; grep -m2 -E "corrupted|Position" "$L"; else echo "RESULT: OK"; grep -m3 -E "RESERVOIR|Exception" "$L"; fi
