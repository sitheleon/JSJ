#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 11 — fewer enemies early, more late (Level_Reservoir_Final).
    ///  · Start: reservoir 4 → 2, wings 9 → 6 (corridor 5 unchanged, reachable only late)
    ///  · Wave A (both valves closed → StopPump): 4 enemies appear near the reservoir exit / wing doors
    ///  · Wave B (pump stopped → Escape): 9 enemies flood the control room, wings and reservoir and hunt the player
    /// Run after STEP 08 (and STEP 10 if used — clones copy the template's body).
    /// </summary>
    public static class EnemyWaveRebalance
    {
        const string RootName = "EnemyWaves";

        [MenuItem("Reservoir/STEP 11/Rebalance Enemies (early fewer, late waves)")]
        public static void Menu()
        {
            string result;
            try { result = Apply(); }
            catch (Exception e) { result = e.Message; Debug.LogError("[STEP11] " + e); }
            Debug.Log("[STEP11] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 11", result, "OK");
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            if (GameObject.Find(RootName) != null) throw new InvalidOperationException("이미 적용되어 있습니다 (EnemyWaves 존재).");

            var all = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).ToDictionary(e => e.name);
            if (!all.TryGetValue("Reservoir_Enemy_01", out var template))
                throw new InvalidOperationException("Reservoir_Enemy_01 not found.");
            if (!all.ContainsKey("Filtration_Pack_04"))
                throw new InvalidOperationException("STEP 08 (Expand Final Level)을 먼저 실행해 주세요.");
            var mission = Object.FindAnyObjectByType<MissionManager>();
            var subtitles = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
            var root = new GameObject(RootName).transform;

            GameObject Move(string name, Vector3 pos)
            {
                if (!all.TryGetValue(name, out var ai)) return null;
                ai.transform.position = pos;
                Record(ai.transform);
                return ai.gameObject;
            }

            int cloneIndex = 0;
            GameObject Clone(Vector3 pos)
            {
                var g = Object.Instantiate(template.gameObject, template.transform.parent);
                g.name = $"Wave_Enemy_{++cloneIndex:00}";
                g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0));
                var id = g.GetComponent<StableSaveId>();
                if (id == null) id = g.AddComponent<StableSaveId>();
                var so = new SerializedObject(id);
                so.FindProperty("id").stringValue = Guid.NewGuid().ToString("N");
                so.ApplyModifiedPropertiesWithoutUndo();
                return g;
            }

            var waveA = new[]
            {
                Move("Reservoir_Enemy_02", new Vector3(-1.5f, .05f, 40f)),
                Move("Reservoir_Pack_02", new Vector3(1.5f, .05f, 39f)),
                Move("Filtration_Pack_04", new Vector3(-11f, .05f, 47.5f)),
                Move("Gallery_Pack_04", new Vector3(11f, .05f, 50.5f)),
            }.Where(g => g != null).ToArray();

            var waveB = new List<GameObject> { Move("Gallery_Pack_05", new Vector3(-5f, .05f, 57f)) };
            foreach (var p in new[]
                     {
                         new Vector3(5f, .05f, 57f), new Vector3(-20f, .05f, 49f), new Vector3(-23f, .05f, 46f),
                         new Vector3(20f, .05f, 49f), new Vector3(23f, .05f, 52f), new Vector3(0f, .05f, 38.5f),
                         new Vector3(-3f, .05f, 36f), new Vector3(3f, .05f, 35f),
                     })
                waveB.Add(Clone(p));
            waveB.RemoveAll(g => g == null);

            Wave(root, "Wave_A_ValvesClosed", mission, MissionStage.StopPump, waveA, subtitles, "...어디선가 뭔가 끌려오는 소리가 들려.");
            Wave(root, "Wave_B_PumpStopped", mission, MissionStage.Escape, waveB.ToArray(), subtitles, "펌프가 멈추자... 놈들이 몰려온다!");

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            int active = Object.FindObjectsByType<EnemyAI>().Length;
            int total = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Length;
            return $"시작 시 활성 적 {active}기, 웨이브 A(밸브 2개 차단 후) {waveA.Length}기, 웨이브 B(펌프 정지 후) {waveB.Count}기 — 총 {total}기.";
        }

        static void Wave(Transform root, string name, MissionManager mission, MissionStage stage, GameObject[] members,
            StorySubtitles subtitles, string line)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            var wave = g.AddComponent<EnemyWave>();
            wave.mission = mission;
            wave.requiredStage = stage;
            wave.enemies = members;
            wave.alertOnSpawn = true;
            wave.subtitles = subtitles;
            wave.subtitle = line;
            var pack = g.AddComponent<EnemyPack>();
            pack.SetMembers(members.Select(m => m.GetComponent<EnemyAI>()).Where(a => a != null).ToArray());
            EditorUtility.SetDirty(pack);
            EditorUtility.SetDirty(wave);
            foreach (var m in members)
            {
                m.SetActive(false);
                Record(m);
            }
            EditorUtility.SetDirty(g);
        }

        static void Record(Object o)
        {
            EditorUtility.SetDirty(o);
            if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
#endif
