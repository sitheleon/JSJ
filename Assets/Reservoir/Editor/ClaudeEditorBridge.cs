#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    /// <summary>
    /// Dev-only batch entry for STEP 13 checks (writes Logs/ClaudeBridge/out.txt):
    ///   Unity -batchmode -projectPath . -executeMethod Reservoir.Editor.ClaudeEditorBridge.Batch -claudeCmd apply13,dump,shots -quit
    /// Commands: apply13, remove13, dump, shots, ping. Safe to delete this file.
    /// </summary>
    static class ClaudeEditorBridge
    {
        static readonly string Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge"));
        /// <summary>Batch-mode entry: -executeMethod Reservoir.Editor.ClaudeEditorBridge.Batch -claudeCmd apply13,shots</summary>
        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-claudeCmd");
            string cmds = i >= 0 && i + 1 < args.Length ? args[i + 1] : "ping";
            string result = RunAll(cmds);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, "out.txt"), result + "DONE");
        }

        public static string RunAll(string cmds)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in cmds.Split(','))
            {
                try { sb.AppendLine("## " + c).AppendLine(Run(c.Trim())); }
                catch (Exception e) { sb.AppendLine("ERROR " + e); }
            }
            return sb.ToString();
        }

        static string Run(string cmd)
        {
            switch (cmd)
            {
                case "ping": return "pong " + SceneManager.GetActiveScene().path;
                case "nobed": return UserSoundPass.RemoveBed();
                case "dirty": { var s = SceneManager.GetActiveScene(); return s.path + " dirty " + s.isDirty; }
                case "noteplay": return CaseNoteProbe.Start();
                case "exitdump": return ExitTuning.Dump();
                case "exiteasy": return ExitTuning.Ease();
                case "refresh": AssetDatabase.Refresh(); return "refresh requested";
                case "apply13": return SewerEnvironmentPass.Apply();
                case "remove13": return SewerEnvironmentPass.Remove();
                case "shots":
                    if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                        EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
                    return RealisticAssetPass.CaptureReviewShots() + Environment.NewLine + SewerEnvironmentPass.CaptureSewerShots();
                case "dump": return SewerEnvironmentPass.Dump();
                case "apply14": return MonsterEnemyPass.Apply();
                case "apply15": return ClaustrophobiaPass.Apply();
                case "monstershots": return MonsterEnemyPass.CaptureShots();
                case "startdump": return StartPlacePass.Dump();
                case "startraw": return StartPlacePass.RawShots();
                case "startshots": return StartPlacePass.Shots();
                case "startprobe": return StartPlacePass.Probe();
                case "apply16": return BodycamPass.Apply();
                case "bodyshots": return BodycamPass.Shots();
                case "playshots": return BodycamPlayShots.Start();
                case "playshotslow": return BodycamPlayShots.Start(true);
                case "applymenu": return BodycamMenuPass.Apply();
                case "menushots": return BodycamMenuShots.Start();
                case "applybottle": return WaterBottlePass.Apply();
                case "bottleshots": return WaterBottlePass.Shots();
                case "bottleplay": return PlayModeRunner.Start("bottleplayshots");
                case "novita": return RemoveVita500Pass.Apply();
                case "vitabks": return RemoveVita500Pass.PlaceBacchus();
                case "gunprobe": return PistolViewModelPass.Probe();
                case "gunapply": return PistolViewModelPass.Apply();
                case "gunedit": return PistolViewModelPass.EditShots();
                case "gunrenderers": return PistolViewModelPass.CameraRenderers();
                case "gunwhat": return PistolViewModelPass.WhatAt();
                case "gunside": return PistolViewModelPass.SideShots();
                case "fpsgun": return FpsPistolPass.Apply();
                case "valvemodel": return ValveModelPass.Apply();
                case "playtest2": return TorchWallPass.Apply();
                case "b2redesign": return FloorLayoutPass.B2Redesign();
                case "b2shots": return FloorLayoutPass.B2Shots();
                case "b3redesign": return FloorLayoutPass.B3Redesign();
                case "b3shots": return FloorLayoutPass.B3Shots(false) + " / " + FloorLayoutPass.B3Shots(true);
                case "gunplay": return PistolPlayShots.Start();
                case "gunfx": return WeaponFxPass.Apply();
                case "gunfxplay": return WeaponFxPlayShots.Start();
                case "soundprobe": return SoundPass.Probe();
                case "soundapply": return SoundPass.Apply();
                case "enemycheck": return SoundPass.EnemyCheck();
                case "soundplay": return SoundPlayCheck.Start();
                case "deathprobe": return DeathProbe.Run();
                case "boneprobe": return BoneProbe.Run();
                case "ragdoll": return EnemyDeathPass.Apply();
                case "ragdollplay": return RagdollPlayShots.Start();
                case "ragdollhead": return RagdollPlayShots.Start(true);
                case "textprobe": return TextProbe.Run();
                case "signage": return SignagePass.Apply();
                case "signshots": return SignagePass.Shots();
                case "parkingsigns": return FloorLayoutPass.ApplyParkingSigns();
                case "parkingshots": return FloorLayoutPass.ParkingSignShots();
                case "shotprobe": return ShotProbe.Start();
                case "hitfit": return HitboxFitPass.Apply();
                case "exitseq": return FloorLayoutPass.ApplyExitSequence();
                case "exitprobe": return ExitProbe.Start();
                case "debugprobe": return DebugMenuProbe.Start();
                case "water": return WaterRealismPass.Apply();
                case "watershots": return WaterRealismPass.Shots();
                case "fear": return FloorLayoutPass.ApplyFear();
                case "playtests": return BridgeTestRun.Run(null);
                case "playtests_water": return BridgeTestRun.Run("WaterRatesMovement|OverlappingWaterZones");
                case "crosshair": return CrosshairPass.Apply();
                case "crosshairshots": return CrosshairPass.Shots();
                case "bottleplayshots": return WaterBottlePass.PlayShots();
                case "applybks": return BacchusPass.Apply();
                case "bksshots": return BacchusPass.Shots();
                case "layoutdump": return LayoutProbe.Dump();
                case "casenotes": return FloorLayoutPass.ApplyCaseNotes();
                case "apply21": return FloorLayoutPass.Apply();
                case "shots21": return FloorLayoutPass.Shots();
                case "revert21": return FloorLayoutPass.Revert();
                case "strays21": return FloorLayoutPass.Strays();
                case "play21": return PlayModeRunner.Start("play21shots");
                case "play21shots": return FloorLayoutPass.PlayShots();
                case "colaudit": return CollisionAudit.Run();
                case "colfix":
                {
                    string r = CollisionFixPass.Apply();
                    EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                    return r;
                }
                default: return "unknown command: " + cmd;
            }
        }

    }
}
#endif
