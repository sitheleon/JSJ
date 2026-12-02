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
    public class CombatSystemTests
    {
        private ReservoirFirstPersonController player;
        private PlayerWeapon weapon;
        private WeaponAmmo ammo;
        private CombatHUD hud;
        private EnemyHealth[] targets;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] held = new Key[0];
        private bool fire;
        private InputSettings.BackgroundBehavior oldBackground;
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("CombatTestKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("CombatTestMouse");
            InputSystem.onBeforeUpdate += QueueInput;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Prototype_FPS.unity", new LoadSceneParameters(LoadSceneMode.Single));
            player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            Assert.That(player, Is.Not.Null);
            weapon = player.GetComponent<PlayerWeapon>();
            ammo = player.GetComponent<WeaponAmmo>();
            hud = Object.FindAnyObjectByType<CombatHUD>();
            targets = Object.FindObjectsByType<EnemyHealth>();
            targets = System.Array.FindAll(targets, target => target.transform.parent != null
                && target.transform.parent.name == "CombatTargets");
            Assert.That(weapon, Is.Not.Null);
            Assert.That(hud, Is.Not.Null);
            Assert.That(targets.Length, Is.EqualTo(3));
            player.SetCursorCaptured(true);
            for (int i = 0; i < 8; i++) yield return null;
        }

        private void QueueInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            var state = new MouseState();
            if (fire) state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
            fire = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.onBeforeUpdate -= QueueInput;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            if (player != null) player.SetCursorCaptured(false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PrefabHierarchyAndThreeIndependentTargetsAreConfigured()
        {
            Assert.That(ammo.Magazine, Is.EqualTo(8));
            Assert.That(ammo.Reserve, Is.EqualTo(24));
            Assert.That(hud.AmmoLabel, Is.EqualTo("AMMO: 8 / 24"));
            Assert.That(weapon.Range, Is.EqualTo(50f));
            Assert.That(weapon.FireInterval, Is.EqualTo(.25f));
            Assert.That(player.WalkSpeed, Is.EqualTo(4f));
            Assert.That(player.SprintSpeed, Is.EqualTo(7f));
            Assert.That(player.PlayerCamera.transform.localPosition.y, Is.EqualTo(1.65f).Within(.001f));
            foreach (var target in targets)
            {
                Assert.That(target.MaxHealth, Is.EqualTo(3));
                Assert.That(target.transform.Find("Body").GetComponent<EnemyHitbox>().Region, Is.EqualTo(HitRegion.Body));
                Assert.That(target.transform.Find("Head").GetComponent<EnemyHitbox>().Region, Is.EqualTo(HitRegion.Head));
                Assert.That(target.transform.Find("Body").GetComponent<Collider>().bounds.max.y,
                    Is.LessThan(target.transform.Find("Head").GetComponent<Collider>().bounds.min.y));
            }
            int frame = Time.frameCount;
            yield return null;
            Assert.That(Time.frameCount, Is.GreaterThan(frame));
        }

        [UnityTest]
        public IEnumerator ShotsConsumeAmmoShowFlashAndHonorRateLimit()
        {
            Assert.That(weapon.TryFire(), Is.True);
            Assert.That(ammo.Magazine, Is.EqualTo(7));
            Assert.That(hud.AmmoLabel, Is.EqualTo("AMMO: 7 / 24"));
            Assert.That(weapon.FlashVisible, Is.True);
            Assert.That(weapon.TryFire(), Is.False, "Shots must respect the 0.25 second fire interval.");
            yield return new WaitForSeconds(.3f);
            Assert.That(weapon.TryFire(), Is.True);
            Assert.That(ammo.Magazine, Is.EqualTo(6));
        }

        [UnityTest]
        public IEnumerator EmptyMagazineCannotFireAndReloadTransfersOnlyMissingRounds()
        {
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSeconds(.26f);
                Assert.That(weapon.TryFire(), Is.True);
            }
            Assert.That(ammo.Magazine, Is.Zero);
            Assert.That(hud.AmmoLabel, Is.EqualTo("AMMO: 0 / 24"));
            yield return new WaitForSeconds(.26f);
            Assert.That(weapon.TryFire(), Is.False);
            Assert.That(ammo.BeginReload(), Is.True);
            Assert.That(hud.ReloadLabel, Is.EqualTo("RELOADING"));
            Assert.That(weapon.TryFire(), Is.False, "Cannot fire during reload.");
            yield return new WaitForSeconds(1.55f);
            Assert.That(ammo.IsReloading, Is.False);
            Assert.That(ammo.Magazine, Is.EqualTo(8));
            Assert.That(ammo.Reserve, Is.EqualTo(16));
            Assert.That(hud.AmmoLabel, Is.EqualTo("AMMO: 8 / 16"));
            Assert.That(hud.ReloadLabel, Is.Empty);

            Assert.That(ammo.TryConsumeRound(), Is.True);
            ammo.TryConsumeRound();
            ammo.TryConsumeRound();
            Assert.That(ammo.Magazine, Is.EqualTo(5));
            Assert.That(ammo.BeginReload(), Is.True);
            yield return new WaitForSeconds(1.55f);
            Assert.That(ammo.Magazine, Is.EqualTo(8));
            Assert.That(ammo.Reserve, Is.EqualTo(13), "Only three missing rounds are transferred.");
        }

        private bool AimAndFire(Collider collider)
        {
            Vector3 aimPoint = collider.bounds.center;
            player.PlayerCamera.transform.rotation = Quaternion.LookRotation(
                aimPoint - player.PlayerCamera.transform.position, Vector3.up);
            Physics.SyncTransforms();
            return weapon.TryFire();
        }

        [UnityTest]
        public IEnumerator BodyAndHeadRayHitsApplyDifferentDamageAndRemainIndependent()
        {
            var body = targets[0].transform.Find("Body").GetComponent<Collider>();
            var head = targets[1].transform.Find("Head").GetComponent<Collider>();
            Assert.That(AimAndFire(body), Is.True);
            Assert.That(weapon.LastHitCollider, Is.SameAs(body));
            Assert.That(targets[0].CurrentHealth, Is.EqualTo(2));
            Assert.That(targets[1].CurrentHealth, Is.EqualTo(3));
            Assert.That(targets[0].IsFlashing, Is.True);

            yield return new WaitForSeconds(.26f);
            Assert.That(AimAndFire(head), Is.True);
            Assert.That(weapon.LastHitCollider, Is.SameAs(head));
            Assert.That(targets[1].CurrentHealth, Is.Zero);
            Assert.That(targets[1].IsDead, Is.True);
            Assert.That(targets[1].gameObject.activeSelf, Is.False);
            Assert.That(targets[0].CurrentHealth, Is.EqualTo(2));
            Assert.That(targets[2].CurrentHealth, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator MouseInputFiresAndReloadKeyUsesExistingInputSystem()
        {
            // The click that recaptures the cursor should never also fire the gun.
            player.SetCursorCaptured(false);
            fire = false;
            yield return null;
            yield return null;
            fire = true;
            for (int i = 0; i < 5 && !player.InputCaptured; i++) yield return null;
            Assert.That(player.InputCaptured, Is.True, "Click recaptures the cursor.");
            Assert.That(ammo.Magazine, Is.EqualTo(8), "The recapture click is not a shot.");
            fire = false;
            yield return null;
            fire = true;
            for (int i = 0; i < 5 && ammo.Magazine == 8; i++) yield return null;
            Assert.That(ammo.Magazine, Is.EqualTo(7), "A captured left click fires through the active camera.");
            held = new[] { Key.R };
            for (int i = 0; i < 5 && !ammo.IsReloading; i++) yield return null;
            Assert.That(ammo.IsReloading, Is.True, "R begins reload through the Input System.");
            Assert.That(hud.ReloadLabel, Is.EqualTo("RELOADING"));
        }
    }
}
#endif
