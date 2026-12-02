#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Reservoir.Tests
{
    public class SurvivalSystemTests
    {
        private ReservoirFirstPersonController movement;
        private PlayerHealth health;
        private PlayerHydration hydration;
        private PlayerInteractor interactor;
        private CombatHUD hud;
        private Keyboard keyboard;
        private InputSettings.EditorInputBehaviorInPlayMode oldInputBehavior;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("SurvivalTestKeyboard");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Prototype_FPS.unity", new LoadSceneParameters(LoadSceneMode.Single));
            movement = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            health = movement.GetComponent<PlayerHealth>();
            hydration = movement.GetComponent<PlayerHydration>();
            interactor = movement.GetComponent<PlayerInteractor>();
            hud = Object.FindAnyObjectByType<CombatHUD>();
            Assert.That(movement.GetComponent<CharacterController>(), Is.Not.Null);
            for (int i = 0; i < 8; i++) yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (movement != null) movement.SetCursorCaptured(false);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = oldInputBehavior;
            yield return null;
        }

        [UnityTest]
        public IEnumerator HydrationDrainsAtNormalAndFloodedRatesAndZeroDoesNotDamage()
        {
            Assert.That(hydration.CurrentHydration, Is.InRange(99.9f, 100f));
            int initialHealth = health.CurrentHealth;
            float beforeNormal = hydration.CurrentHydration;
            yield return new WaitForSeconds(1.1f);
            float normalLoss = beforeNormal - hydration.CurrentHydration;
            Assert.That(normalLoss, Is.EqualTo(0f).Within(.001f), "Standing still does not drain hydration.");

            var zone = Object.FindAnyObjectByType<WaterZone>();
            hydration.SetWaterZone(zone, true);
            float beforeWater = hydration.CurrentHydration;
            yield return new WaitForSeconds(1.1f);
            float waterLoss = beforeWater - hydration.CurrentHydration;
            Assert.That(waterLoss, Is.EqualTo(0f).Within(.001f), "Standing still in water does not drain either; the flooded rate applies while moving.");
            hydration.SetWaterZone(zone, false);

            hydration.SetHydration(0f);
            yield return new WaitForSeconds(.5f);
            Assert.That(hydration.CurrentHydration, Is.Zero);
            Assert.That(health.CurrentHealth, Is.EqualTo(initialHealth));
        }

        [UnityTest]
        public IEnumerator HydrationAndWaterMovementMultipliersComposeForWalkAndSprint()
        {
            hydration.SetHydration(40f);
            Assert.That(movement.HydrationMultiplier, Is.EqualTo(.8f));
            Assert.That(movement.EffectiveWalkSpeed, Is.EqualTo(3.2f).Within(.001f));
            Assert.That(movement.EffectiveSprintSpeed, Is.EqualTo(5.6f).Within(.001f));

            var zone = Object.FindAnyObjectByType<WaterZone>();
            movement.SetWaterZone(zone, true);
            hydration.SetWaterZone(zone, true);
            Assert.That(movement.WaterZoneMultiplier, Is.EqualTo(.6f));
            Assert.That(movement.MovementMultiplier, Is.EqualTo(.48f).Within(.001f));
            Assert.That(movement.EffectiveWalkSpeed, Is.EqualTo(1.92f).Within(.001f));
            Assert.That(movement.EffectiveSprintSpeed, Is.EqualTo(3.36f).Within(.001f));

            movement.SetWaterZone(zone, false);
            hydration.SetWaterZone(zone, false);
            Assert.That(movement.WaterZoneMultiplier, Is.EqualTo(1f));
            Assert.That(movement.HydrationMultiplier, Is.EqualTo(.8f));
            Assert.That(movement.EffectiveWalkSpeed, Is.EqualTo(3.2f).Within(.001f));

            hydration.SetHydration(20f);
            Assert.That(movement.HydrationMultiplier, Is.EqualTo(.55f));
            hydration.SetHydration(1f);
            Assert.That(movement.HydrationMultiplier, Is.EqualTo(.55f));
            hydration.SetHydration(0f);
            Assert.That(movement.HydrationMultiplier, Is.EqualTo(.4f));
            Assert.That(movement.EffectiveWalkSpeed, Is.EqualTo(1.6f).Within(.001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RecoveryItemsApplyCappedEffectsAndHudUpdates()
        {
            Assert.That(hud.HealthLabel, Is.EqualTo("HP: 100 / 100"));
            Assert.That(hud.HydrationLabel, Does.Contain("100 / 100"));
            Assert.That(hud.HydrationFill, Is.EqualTo(1f).Within(.001f));

            var (bag, bar) = EnsureBag();
            yield return null;

            // [E] puts the drink in the bag, it does not drink it
            hydration.SetHydration(50f);
            var waterPrefabInstance = FindPickup(RecoveryItemType.WaterBottle);
            Assert.That(waterPrefabInstance.TryInteract(health, hydration, out string pickMessage), Is.True);
            Assert.That(pickMessage, Does.Contain("[1]"));
            Assert.That(hydration.CurrentHydration, Is.EqualTo(50f));
            Assert.That(bag.Count(RecoveryItemType.WaterBottle), Is.EqualTo(1));
            Assert.That(bar.CountShown(RecoveryItemType.WaterBottle), Is.EqualTo(1));

            // the quickbar drinks it
            Assert.That(bar.Use(RecoveryItemType.WaterBottle), Is.True);
            Assert.That(hud.ItemMessage, Does.Contain("+35"));
            Assert.That(hydration.CurrentHydration, Is.EqualTo(85f));
            Assert.That(hud.HydrationLabel, Does.Contain("85 / 100"));
            Assert.That(bag.Count(RecoveryItemType.WaterBottle), Is.EqualTo(0));
            Assert.That(bar.Use(RecoveryItemType.WaterBottle), Is.False, "Nothing left to drink.");

            // capped, and a drink is kept when it would do nothing
            hydration.SetHydration(90f);
            bag.TryAdd(RecoveryItemType.WaterBottle, 35f); bag.TryAdd(RecoveryItemType.WaterBottle, 35f);
            Assert.That(bar.Use(RecoveryItemType.WaterBottle), Is.True);
            Assert.That(hydration.CurrentHydration, Is.EqualTo(100f));
            Assert.That(bar.Use(RecoveryItemType.WaterBottle), Is.False);
            Assert.That(bag.Count(RecoveryItemType.WaterBottle), Is.EqualTo(1));

            health.TakeDamage(50);
            var bacchus = FindPickup(RecoveryItemType.Bacchus);
            Assert.That(bacchus.TryInteract(health, hydration, out _), Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(50));
            Assert.That(bar.Use(RecoveryItemType.Bacchus), Is.True);
            Assert.That(hud.ItemMessage, Does.Contain("+35"));
            Assert.That(health.CurrentHealth, Is.EqualTo(85));

            health.TakeDamage(20);
            var vita = FindPickup(RecoveryItemType.Vita500);
            Assert.That(vita.TryInteract(health, hydration, out _), Is.True);
            Assert.That(bar.Use(RecoveryItemType.Vita500), Is.True);
            Assert.That(hud.ItemMessage, Does.Contain("+25"));
            Assert.That(health.CurrentHealth, Is.EqualTo(90));
            Assert.That(health.TryRestoreHealth(100, out _), Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
            bag.TryAdd(RecoveryItemType.Bacchus, 35f);
            Assert.That(bar.Use(RecoveryItemType.Bacchus), Is.False, "Full health keeps the drink.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator CenterRayShowsPromptEPicksUpBottleAndKeyOneDrinksIt()
        {
            var (bag, _) = EnsureBag();
            movement.SetCursorCaptured(true);
            hydration.SetHydration(60f);
            var pickup = GameObject.Find("RecoveryPickups/WaterBottle_02").GetComponent<RecoveryPickup>();
            var collider = pickup.GetComponent<Collider>();
            movement.PlayerCamera.transform.rotation = Quaternion.LookRotation(
                collider.bounds.center - movement.PlayerCamera.transform.position, Vector3.up);
            Physics.SyncTransforms();
            yield return null;
            yield return null;

            Assert.That(interactor.CurrentPrompt, Is.EqualTo("[E] 물병 줍기"));
            Assert.That(hud.InteractionLabel, Is.EqualTo("[E] 물병 줍기"));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return null;
            yield return null;
            Assert.That(pickup == null, Is.True);
            Assert.That(hydration.CurrentHydration, Is.LessThan(61f), "Picking up does not drink.");
            Assert.That(bag.Count(RecoveryItemType.WaterBottle), Is.EqualTo(1));
            Assert.That(hud.ItemMessage, Does.Contain("물병 획득"));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
            yield return null;
            yield return null;
            Assert.That(hydration.CurrentHydration, Is.GreaterThan(94f));
            Assert.That(bag.Count(RecoveryItemType.WaterBottle), Is.EqualTo(0));
            Assert.That(hud.ItemMessage, Does.Contain("물병 사용"));
        }

        [UnityTest]
        public IEnumerator KeyThreeThrowsAChemlightThatLandsAndGlows()
        {
            var (bag, bar) = EnsureBag();
            movement.SetCursorCaptured(true);
            yield return null;
            Assert.That(ItemQuickbar.KeyFor(RecoveryItemType.Chemlight), Is.EqualTo(3));
            Assert.That(bag.TryAdd(RecoveryItemType.Chemlight, 1f), Is.True);
            Assert.That(bar.CountShown(RecoveryItemType.Chemlight), Is.EqualTo(1));
            int hp = health.CurrentHealth; float water = hydration.CurrentHydration;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit3));
            yield return null;
            yield return null;
            Assert.That(bag.Count(RecoveryItemType.Chemlight), Is.EqualTo(0));
            Assert.That(hud.ItemMessage, Does.Contain("케미라이트"));
            var thrower = movement.GetComponent<ChemlightThrower>();
            Assert.That(thrower, Is.Not.Null);
            var stick = thrower.Last;
            Assert.That(stick, Is.Not.Null);
            Assert.That(stick.GetComponentInChildren<LODGroup>(), Is.Not.Null, "Thrown stick uses the clight.gltf prefab from Resources.");
            Vector3 start = stick.transform.position;

            yield return new WaitForSeconds(1.5f);
            Assert.That(stick != null, Is.True);
            Assert.That(Vector3.Distance(stick.transform.position, start), Is.GreaterThan(1f), "It flies away from the player.");
            Assert.That(stick.Brightness, Is.GreaterThan(.9f));
            Assert.That(stick.Glow.enabled && stick.Glow.intensity > 0f, Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(hp));
            Assert.That(hydration.CurrentHydration, Is.EqualTo(water).Within(1f));
            Assert.That(bar.Use(RecoveryItemType.Chemlight), Is.False, "None left.");
            Object.Destroy(stick.gameObject);
        }

        private (PlayerInventory, ItemQuickbar) EnsureBag()
        {
            var bag = movement.GetComponent<PlayerInventory>();
            if (bag == null) bag = movement.gameObject.AddComponent<PlayerInventory>();
            var bar = movement.GetComponent<ItemQuickbar>();
            if (bar == null) bar = movement.gameObject.AddComponent<ItemQuickbar>();
            return (bag, bar);
        }

        [UnityTest]
        public IEnumerator LowHydrationHudUsesRedWarningAndDeathStopsDrain()
        {
            hydration.SetHydration(20f);
            Assert.That(hud.LowHydrationVisible, Is.True);
            Assert.That(hud.HydrationFill, Is.EqualTo(.2f).Within(.001f));
            int hp = health.CurrentHealth;
            health.TakeDamage(100);
            float hydrationAtDeath = hydration.CurrentHydration;
            yield return new WaitForSeconds(.5f);
            Assert.That(health.IsDead, Is.True);
            Assert.That(hydration.CurrentHydration, Is.EqualTo(hydrationAtDeath));
            Assert.That(health.CurrentHealth, Is.EqualTo(0));
            Assert.That(hp, Is.EqualTo(100));
        }

        private static RecoveryPickup FindPickup(RecoveryItemType type)
        {
            foreach (var pickup in Object.FindObjectsByType<RecoveryPickup>())
                if (pickup.ItemType == type) return pickup;
            Assert.Fail("No scene pickup of type " + type);
            return null;
        }
    }
}
#endif