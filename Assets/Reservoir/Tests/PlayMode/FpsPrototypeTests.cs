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
    public class FpsPrototypeTests
    {
        private ReservoirFirstPersonController player;
        private CharacterController controller;
        private Keyboard keyboard;
        private Mouse mouse;
        private Key[] held = new Key[0];
        private Vector2 mouseDelta;
        private bool click;
        private InputSettings.BackgroundBehavior oldBackground;
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("ReservoirTestKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("ReservoirTestMouse");
            InputSystem.onBeforeUpdate += QueueInput;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Prototype_FPS.unity", new LoadSceneParameters(LoadSceneMode.Single));
            player = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            Assert.That(player, Is.Not.Null);
            controller = player.GetComponent<CharacterController>();
            player.SetCursorCaptured(true);
            for (int i = 0; i < 8; i++) yield return null;
        }

        private void QueueInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            var state = new MouseState { delta = mouseDelta };
            if (click) state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
            mouseDelta = Vector2.zero;
            click = false;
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
        public IEnumerator SceneHasCorrectPlayerAndCamera()
        {
            Assert.That(controller.height, Is.EqualTo(1.8f).Within(.001f));
            Assert.That(player.WalkSpeed, Is.EqualTo(4f));
            Assert.That(player.SprintSpeed, Is.EqualTo(7f));
            Assert.That(player.PlayerCamera.transform.localPosition.y, Is.EqualTo(1.65f).Within(.001f));
            Assert.That(player.GetComponent<Rigidbody>(), Is.Null);
            Assert.That(Object.FindObjectsByType<AudioListener>().Length, Is.EqualTo(1));
            Assert.That(controller.isGrounded, Is.True);
            int frame = Time.frameCount;
            yield return null;
            Assert.That(Time.frameCount, Is.GreaterThan(frame), "The player loop must advance.");
        }

        private IEnumerator MeasureMovement(Key[] keys, Vector3 expectedDirection, float expectedSpeed)
        {
            held = keys;
            yield return null; // Apply input before starting the measured interval.
            Vector3 start = player.transform.position;
            float startTime = Time.time;
            while (Time.time - startTime < .4f) yield return null;
            float elapsed = Time.time - startTime;
            Vector3 delta = player.transform.position - start;
            delta.y = 0;
            float measured = delta.magnitude / elapsed;
            TestContext.WriteLine("Keys: " + string.Join(",", keys) + " speed: " + measured.ToString("F3") + " m/s");
            Assert.That(measured, Is.EqualTo(expectedSpeed).Within(.25f), "Measured movement speed.");
            Assert.That(Vector3.Dot(delta.normalized, expectedDirection.normalized), Is.GreaterThan(.98f));
            held = new Key[0];
            yield return null;
        }

        [UnityTest]
        public IEnumerator WasdSprintAndDiagonalUseRequestedSpeeds()
        {
            yield return MeasureMovement(new[] { Key.W }, Vector3.forward, 4f);
            yield return MeasureMovement(new[] { Key.S }, Vector3.back, 4f);
            yield return MeasureMovement(new[] { Key.A }, Vector3.left, 4f);
            yield return MeasureMovement(new[] { Key.D }, Vector3.right, 4f);
            yield return MeasureMovement(new[] { Key.W, Key.LeftShift }, Vector3.forward, 7f);
            yield return MeasureMovement(new[] { Key.W, Key.RightShift }, Vector3.forward, 7f);
            yield return MeasureMovement(new[] { Key.W, Key.D }, new Vector3(1, 0, 1), 4f);
        }

        [UnityTest]
        public IEnumerator SpaceDoesNotJump()
        {
            // Jumping was removed (playtest feedback): Space does nothing, the player stays on the ground.
            float ground = player.transform.position.y;
            held = new[] { Key.Space };
            yield return null;
            yield return null;
            held = new Key[0];
            float peak = ground, startTime = Time.time;
            while (Time.time - startTime < .6f)
            {
                peak = Mathf.Max(peak, player.transform.position.y);
                yield return null;
            }
            Assert.That(peak - ground, Is.LessThan(.02f));
            Assert.That(controller.isGrounded, Is.True);
            Assert.That(player.VerticalSpeed, Is.LessThanOrEqualTo(0f));
        }

        private void Teleport(Vector3 position)
        {
            controller.enabled = false;
            player.transform.position = position;
            player.transform.rotation = Quaternion.identity;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator WallsStepsAndCeilingBlockCorrectly()
        {
            Teleport(new Vector3(0, .05f, 9));
            player.SetCursorCaptured(true);
            for (int i = 0; i < 4; i++) yield return null;
            held = new[] { Key.W };
            float end = Time.time + 1f;
            while (Time.time < end) yield return null;
            Assert.That(player.transform.position.z, Is.InRange(10.3f, 10.6f), "Cannot walk through collision wall.");

            held = new Key[0];
            Teleport(new Vector3(-7, .05f, -.5f));
            yield return null;
            held = new[] { Key.W };
            end = Time.time + 1.35f;
            while (Time.time < end) yield return null;
            held = new Key[0];
            Assert.That(player.transform.position.y, Is.InRange(.94f, 1.08f), "Walk up 0.25m risers.");
            Assert.That(player.transform.position.z, Is.GreaterThan(4.5f));

            Teleport(new Vector3(-7, .05f, -5));
            for (int i = 0; i < 5; i++) yield return null;
            held = new[] { Key.Space };
            yield return null;
            held = new Key[0];
            float peak = player.transform.position.y;
            end = Time.time + .8f;
            while (Time.time < end)
            {
                peak = Mathf.Max(peak, player.transform.position.y);
                yield return null;
            }
            Assert.That(peak, Is.LessThan(.44f), "The head must stop at the low ceiling.");
            Assert.That(controller.isGrounded, Is.True);
        }

        [UnityTest]
        public IEnumerator MouseLookClampsAndEscapeReleasesInput()
        {
            float yawBefore = player.transform.eulerAngles.y;
            mouseDelta = new Vector2(100, 50);
            yield return null;
            Assert.That(Mathf.DeltaAngle(yawBefore, player.transform.eulerAngles.y), Is.EqualTo(9f).Within(.2f));
            Assert.That(player.Pitch, Is.EqualTo(-4.5f).Within(.2f));
            mouseDelta = new Vector2(0, 3000);
            yield return null;
            Assert.That(player.Pitch, Is.EqualTo(-85f).Within(.1f));
            mouseDelta = new Vector2(0, -6000);
            yield return null;
            Assert.That(player.Pitch, Is.EqualTo(85f).Within(.1f));

            held = new[] { Key.Escape };
            yield return null;
            Assert.That(player.InputCaptured, Is.False);
            Vector3 before = player.transform.position;
            held = new[] { Key.W };
            yield return null;
            yield return null;
            Assert.That(Vector3.Distance(before, player.transform.position), Is.LessThan(.01f));
            held = new Key[0];
            click = true;
            yield return null;
            Assert.That(player.InputCaptured, Is.True);
        }
    }
}
#endif
