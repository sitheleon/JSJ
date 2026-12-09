#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// The B3 escape's difficulty in one place. Bridge "exitdump" prints what the run throws at the player;
    /// "exiteasy" applies the 2026-12-09 easing (user: "마지막 스테이지가 좀 어렵대서") and saves the final level.
    /// </summary>
    public static class ExitTuning
    {
        static float F(Object o, string field) => new SerializedObject(o).FindProperty(field) is SerializedProperty p ? p.floatValue : float.NaN;
        static int I(Object o, string field) => new SerializedObject(o).FindProperty(field) is SerializedProperty p ? p.intValue : -1;

        static string Enemy(GameObject g)
        {
            var ai = g != null ? g.GetComponent<EnemyAI>() : null; var hp = g != null ? g.GetComponent<EnemyHealth>() : null;
            if (ai == null) return "?";
            return $"land {F(ai, "landSpeed"):0.0} water {F(ai, "waterSpeed"):0.0} dmg {F(ai, "attackDamage"):0} every {F(ai, "attackInterval"):0.00}s hp {(hp != null ? I(hp, "maxHealth") : -1)}";
        }

        static ExitSequence Open()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            return Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
        }

        public static string Dump()
        {
            var seq = Open(); if (seq == null) return "no ExitSequence";
            var sb = new StringBuilder();
            sb.AppendLine($"duration {seq.duration}s floodAt {seq.floodAt} floodTime {seq.floodTime} depth {seq.floodDepth} mul speed {seq.speedMul} dmg {seq.damageMul} interval {seq.attackIntervalMul} +hp {seq.extraHealth}");
            sb.AppendLine($"minWaveGap {seq.minWaveGap} pullForwardAtAlive {seq.pullForwardAtAlive} hideWait {seq.hideWait} maxLead {seq.maxLead}");
            for (int i = 0; i < seq.waves.Length; i++)
            {
                var w = seq.waves[i]; var live = w.enemies.Where(e => e != null).ToArray();
                sb.AppendLine($"wave {i}: at {w.at:0.00} ({w.at * seq.duration:0}s) atZ {w.atZ} gates {w.opensGates} enemies {live.Length}  e.g. {Enemy(live.FirstOrDefault())}");
            }
            sb.AppendLine($"reserve {seq.reserve.Count(e => e != null)}");
            var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include); var door = seq.door;
            if (pad != null && door != null) sb.AppendLine($"keypad {pad.transform.position:F1} → exit {door.transform.position:F1}: {Vector3.Distance(pad.transform.position, door.transform.position):0.0} m");
            // what stands in B3 before the code
            float b3 = pad != null ? pad.transform.position.y : -13.6f;
            var inWaves = seq.waves.SelectMany(w => w.enemies).Concat(seq.reserve).Where(e => e != null).ToHashSet();
            var before = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(a => Mathf.Abs(a.transform.position.y - b3) < 4f && !inWaves.Contains(a.gameObject)).ToArray();
            sb.AppendLine($"B3 residents outside the escape waves: {before.Length}  e.g. {Enemy(before.FirstOrDefault()?.gameObject)}");
            foreach (var z in Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(z => Mathf.Abs(z.transform.position.y - b3) < 4f))
                sb.AppendLine($"  zone wave {z.name}: {z.enemies.Count(e => e != null)}");
            var player = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
            sb.AppendLine($"player hp {(player != null ? player.MaxHealth : -1)}; sprint 7 m/s, in water x0.6 = 4.2 m/s");
            return sb.ToString();
        }

        /// <summary>
        /// 2026-12-09 easing. Before: in the flood the residents waded at 5.2 x 1.15 = 6.0 m/s against the player's 4.2,
        /// hit 25 % harder and 18 % faster with double health, and 12 came in 5 waves 3 s apart plus 4 in reserve.
        /// After: no flood bonus, water speed capped below the player's, slower rise, waves further apart, 4 fewer residents.
        /// The 60 s limit stays (the last note and the announcement both say 1분). Re-runnable: sets values, never stacks.
        /// </summary>
        public static string Ease()
        {
            var seq = Open(); if (seq == null) return "no ExitSequence";
            bool hadEdits = SceneManager.GetActiveScene().isDirty;   // never save someone else's unsaved edits along with these
            Undo.RecordObject(seq, "Ease exit");
            seq.speedMul = 1f; seq.damageMul = 1f; seq.attackIntervalMul = 1f; seq.extraHealth = 0;
            seq.floodWaterSpeedCap = 3.6f;
            seq.floodTime = 40f;
            seq.minWaveGap = 5f; seq.hideWait = 2f; seq.maxLead = 3f;
            // the 5th wave (2 at 37 s) and half the reserve stay caged for good
            const int keepWaves = 4, keepReserve = 2;
            if (seq.waves.Length > keepWaves) seq.waves = seq.waves.Take(keepWaves).ToArray();
            if (seq.reserve.Length > keepReserve) seq.reserve = seq.reserve.Take(keepReserve).ToArray();
            // wave 0 stood up in the W2/E2 niches right at the hall entrance (z ≈ 121) the moment the shutter lifted, so the
            // player walked into two residents (plus any B3 resident left alive) and got pinned; 6 s in, the player is past
            // them and they chase from behind at land speed (2.7 m/s against 7 sprinting)
            if (seq.waves.Length > 0) seq.waves[0].at = .1f;
            EditorUtility.SetDirty(seq);
            EditorSceneManager.MarkSceneDirty(seq.gameObject.scene);
            if (!hadEdits) EditorSceneManager.SaveScene(seq.gameObject.scene);
            return (hadEdits ? "eased, NOT saved (the scene already had unsaved edits)\n" : "eased\n") + Dump();
        }
    }
}
#endif
