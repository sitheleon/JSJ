#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Reservoir.Tests
{
    public class EnvironmentSystemTests
    {
        private ReservoirFirstPersonController player;
        private PlayerHealth playerHealth;
        private CombatHUD hud;
        private EnemyAI[] enemies;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Prototype_FPS.unity", new LoadSceneParameters(LoadSceneMode.Single));
            player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            playerHealth = player.GetComponent<PlayerHealth>();
            hud = Object.FindAnyObjectByType<CombatHUD>();
            enemies = Object.FindObjectsByType<EnemyAI>();
            for (int i = 0; i < 8; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator SceneHasTwoWorkingNavMeshPursuersOnLandAndFloodedGround()
        {
            Assert.That(enemies.Length, Is.EqualTo(2));
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            Assert.That(surface, Is.Not.Null);
            Assert.That(surface.navMeshData, Is.Not.Null);
            Assert.That(NavMesh.CalculateTriangulation().vertices.Length, Is.GreaterThan(0));
            foreach (var enemy in enemies)
            {
                Assert.That(enemy.Agent.enabled, Is.True);
                Assert.That(enemy.Agent.isOnNavMesh, Is.True, enemy.name);
                Assert.That(enemy.State, Is.EqualTo(EnemyState.Idle));
                Assert.That(enemy.LandSpeed, Is.EqualTo(1.5f));
                Assert.That(enemy.WaterSpeed, Is.EqualTo(4f));
            }
            var waterEnemy = System.Array.Find(enemies, enemy => enemy.name.Contains("Water"));
            var landEnemy = System.Array.Find(enemies, enemy => enemy.name.Contains("Land"));
            Assert.That(waterEnemy.IsInWater, Is.True);
            Assert.That(waterEnemy.CurrentSpeed, Is.EqualTo(4f));
            Assert.That(landEnemy.IsInWater, Is.False);
            Assert.That(landEnemy.CurrentSpeed, Is.EqualTo(1.5f));
            Assert.That(player.WalkSpeed, Is.EqualTo(4f));
            Assert.That(player.SprintSpeed, Is.EqualTo(7f));
            Assert.That(player.PlayerCamera.transform.localPosition.y, Is.EqualTo(1.65f).Within(.001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OverlappingWaterZonesKeepMovementSlowUntilTheLastZoneIsLeft()
        {
            var zones = Object.FindObjectsByType<WaterZone>();
            Assert.That(zones.Length, Is.EqualTo(2));
            player.SetWaterZone(zones[0], true);
            player.SetWaterZone(zones[1], true);
            Assert.That(player.MovementMultiplier, Is.EqualTo(.6f));
            Assert.That(player.EffectiveWalkSpeed, Is.EqualTo(2.4f).Within(.001f));
            player.SetWaterZone(zones[0], false);
            Assert.That(player.MovementMultiplier, Is.EqualTo(.6f));
            player.SetWaterZone(zones[1], false);
            Assert.That(player.MovementMultiplier, Is.EqualTo(1f));
            Assert.That(player.EffectiveWalkSpeed, Is.EqualTo(4f));

            enemies[0].SetWaterOccupancy(zones[0], true);
            enemies[0].SetWaterOccupancy(zones[1], true);
            Assert.That(enemies[0].IsInWater, Is.True);
            Assert.That(enemies[0].CurrentSpeed, Is.EqualTo(4f));
            enemies[0].SetWaterOccupancy(zones[0], false);
            Assert.That(enemies[0].CurrentSpeed, Is.EqualTo(4f));
            enemies[0].SetWaterOccupancy(zones[1], false);
            Assert.That(enemies[0].CurrentSpeed, Is.EqualTo(1.5f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PhysicalWaterTriggerSlowsPlayerAndRestoresMovementAfterExit()
        {
            var zone = System.Array.Find(Object.FindObjectsByType<WaterZone>(), item => item.name == "WaterZone_West");
            Assert.That(zone, Is.Not.Null);
            var controller = player.GetComponent<CharacterController>();
            var hydration = player.GetComponent<PlayerHydration>();
            controller.enabled = false;
            player.transform.position = new Vector3(5f, 0f, 6f);
            controller.enabled = true;
            Physics.SyncTransforms();
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(player.MovementMultiplier, Is.EqualTo(.6f));
            Assert.That(player.EffectiveWalkSpeed, Is.EqualTo(2.4f).Within(.001f));
            Assert.That(hydration.IsInWater, Is.True);

            controller.enabled = false;
            player.transform.position = new Vector3(0f, 0f, -11f);
            controller.enabled = true;
            Physics.SyncTransforms();
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            Assert.That(player.MovementMultiplier, Is.EqualTo(1f));
            Assert.That(player.EffectiveWalkSpeed, Is.EqualTo(4f));
            Assert.That(hydration.IsInWater, Is.False);
        }

        [UnityTest]
        public IEnumerator PursuerChasesAttacksAtTenDamageAndReturnsAfterTargetLeaves()
        {
            var enemy = enemies[0];
            Vector3 homePosition = enemy.transform.position;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = enemy.transform.position + new Vector3(0f, 0f, -4.4f);
            controller.enabled = true;
            Physics.SyncTransforms();

            float timeout = Time.time + 2f;
            while (enemy.State == EnemyState.Idle && Time.time < timeout) yield return null;
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Chase));
            yield return new WaitForSeconds(4.2f);
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Attack));
            Assert.That(playerHealth.CurrentHealth, Is.LessThanOrEqualTo(90));
            int healthDuringAttack = playerHealth.CurrentHealth;
            yield return new WaitForSeconds(.3f);
            Assert.That(playerHealth.CurrentHealth, Is.EqualTo(healthDuringAttack), "Attack cadence must not repeat faster than 1.2s.");

            controller.enabled = false;
            player.transform.position = new Vector3(0f, 0f, -11f);
            controller.enabled = true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(3.5f);
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Idle));
            Assert.That(Vector3.Distance(enemy.transform.position, homePosition), Is.LessThan(1.7f));
        }

        [UnityTest]
        public IEnumerator PlayerDamageUpdatesHudAndDeathBlocksMovementAndWeapon()
        {
            Assert.That(playerHealth.CurrentHealth, Is.EqualTo(100));
            Assert.That(hud.HealthLabel, Is.EqualTo("HP: 100 / 100"));
            Assert.That(playerHealth.TakeDamage(10), Is.True);
            Assert.That(playerHealth.CurrentHealth, Is.EqualTo(90));
            Assert.That(hud.HealthLabel, Is.EqualTo("HP: 90 / 100"));
            Assert.That(playerHealth.TakeDamage(90), Is.True);
            Assert.That(playerHealth.IsDead, Is.True);
            Assert.That(player.IsDeathLocked, Is.True);
            Assert.That(hud.DeathVisible, Is.True);
            Assert.That(player.GetComponent<PlayerWeapon>().TryFire(), Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EnemyHeadshotDeathStopsAgentAndDestroysOnlyThatEnemyAfterOneSecond()
        {
            var enemy = enemies[0];
            var health = enemy.GetComponent<EnemyHealth>();
            Assert.That(health.MaxHealth, Is.EqualTo(3));
            Assert.That(health.transform.Find("Body").GetComponent<EnemyHitbox>().Region, Is.EqualTo(HitRegion.Body));
            var head = health.transform.Find("Head").GetComponent<EnemyHitbox>();
            Assert.That(head, Is.Not.Null);
            head.ApplyHit(head.transform.position);
            Assert.That(health.CurrentHealth, Is.Zero);
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Dead));
            Assert.That(enemy.Agent.enabled, Is.False);
            Assert.That(health.gameObject.activeSelf, Is.True);
            yield return new WaitForSeconds(1.15f);
            Assert.That(health == null, Is.True);
            Assert.That(enemies[1] != null, Is.True);
        }

        [UnityTest]
        public IEnumerator LandedChemlightLuresAnIdleEnemyWhichGoesHomeWhenTheLureEnds()
        {
            var enemy = enemies[0];
            Vector3 home = enemy.transform.position;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = new Vector3(0f, 0f, -11f);   // out of the enemies' sight (see the pursuer test)
            controller.enabled = true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.3f);
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Idle));

            // a stick lands 5 m from the enemy, on its NavMesh
            Assert.That(NavMesh.SamplePosition(home + enemy.transform.right * 5f, out NavMeshHit spot, 3f, NavMesh.AllAreas), Is.True);
            var stick = ThrownChemlight.CreateFallback(spot.position + Vector3.up * .3f, Quaternion.identity);
            stick.Launch(Vector3.zero, Vector3.zero, null);
            float timeout = Time.time + 3f;
            while (enemy.State != EnemyState.Lured && Time.time < timeout) yield return null;
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Lured));
            Assert.That(enemy.Lure, Is.SameAs(stick));
            Assert.That(stick.Lured, Is.GreaterThanOrEqualTo(1));

            float before = Vector3.Distance(enemy.transform.position, stick.transform.position);
            yield return new WaitForSeconds(2.5f);
            Assert.That(Vector3.Distance(enemy.transform.position, stick.transform.position), Is.LessThan(before - 1f), "It walks to the light.");
            Assert.That(enemy.IsHunting, Is.False);

            // the same stick is not taken twice; once its lure ends the enemy goes home
            Assert.That(enemy.TryLure(stick), Is.False);
            stick.Expire();
            yield return null; yield return null;
            Assert.That(enemy.State, Is.EqualTo(EnemyState.Idle));
            yield return new WaitForSeconds(6f);
            Assert.That(Vector3.Distance(enemy.transform.position, home), Is.LessThan(1.7f));
        }

        [UnityTest]
        public IEnumerator HuntersAndEnemiesThatJustSawThePlayerIgnoreChemlights()
        {
            var hunter = enemies[0];
            hunter.Hunt();
            yield return null;
            Assert.That(hunter.IsHunting, Is.True);

            Assert.That(NavMesh.SamplePosition(hunter.transform.position + hunter.transform.right * 3f, out NavMeshHit spot, 3f, NavMesh.AllAreas), Is.True);
            var stick = ThrownChemlight.CreateFallback(spot.position + Vector3.up * .3f, Quaternion.identity);
            stick.Launch(Vector3.zero, Vector3.zero, null);
            float timeout = Time.time + 3f;
            while (!stick.Luring && Time.time < timeout) yield return null;
            Assert.That(stick.Luring, Is.True);
            Assert.That(hunter.TryLure(stick), Is.False, "Hold-out hunters never take the lure.");
            Assert.That(hunter.State, Is.Not.EqualTo(EnemyState.Lured));

            var chaser = enemies[1];
            chaser.Alert(Time.time);   // just saw the player
            yield return null;
            if (chaser.State == EnemyState.Chase)
                Assert.That(chaser.TryLure(stick), Is.False, "A chaser that has just seen the player keeps chasing.");
        }
    }
}
#endif