using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Keys = UnityEngine.InputSystem.LowLevel.KeyboardState;
using PointerState = UnityEngine.InputSystem.LowLevel.MouseState;

namespace Soul.Tests
{
    public class CourseTests
    {
        CourseGame course;
        InputSettings originalInput, testInput;

        [UnitySetUp]
        public IEnumerator OpenCourse()
        {
            // Batch mode has no focused Game view. Route virtual devices to play mode only for this test.
            originalInput = InputSystem.settings;
            testInput = Object.Instantiate(originalInput);
            testInput.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            testInput.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = testInput;
            yield return SceneManager.LoadSceneAsync("Course");
            course = Object.FindFirstObjectByType<CourseGame>();
            Assert.That(course, Is.Not.Null);
            course.Game.Bindings = new Controls();
            course.Game.Reset();
        }

        [TearDown]
        public void RestoreInputSettings()
        {
            InputSystem.settings = originalInput;
            Object.Destroy(testInput);
        }

        [UnityTest]
        public IEnumerator CameraTracksMotorAndCourseRenders()
        {
            Assert.That(course.View.fieldOfView, Is.EqualTo(course.Game.Tune.FieldOfView).Within(.01));
            Assert.That(course.transform.Find("Flight deck").GetComponent<MeshFilter>().sharedMesh.vertexCount,
                Is.GreaterThan(1000));
            Assert.That(course.transform.Find("Runner"), Is.Not.Null);
            Assert.That(RenderSettings.skybox.shader.isSupported, Is.True);
            Assert.That(course.transform.Find("Flight deck").GetComponent<Renderer>().sharedMaterial.shader.isSupported,
                Is.True);
            course.Game.Player.Look(750, 0, 10);
            yield return null;
            Assert.That(course.View.transform.forward.x, Is.GreaterThan(.9f));
            Assert.That(course.View.transform.position.x, Is.LessThan(-1));
        }

        [UnityTest]
        public IEnumerator InputSystemMovesAndPausesPlayer()
        {
            Keyboard device = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(device, new Keys(Key.W, Key.LeftShift));
                yield return null;
                yield return null;
                course.Game.Advance(.05);
                Assert.That(course.Game.Player.Position.Z, Is.GreaterThan(0));
                Assert.That(course.Game.Player.Running, Is.True);
                InputSystem.QueueStateEvent(device, new Keys(Key.Escape));
                yield return null;
                yield return null;
                Assert.That(course.Game.Paused, Is.True);
                double stopped = course.Game.Player.Position.Z;
                course.Game.Advance(.1);
                Assert.That(course.Game.Player.Position.Z, Is.EqualTo(stopped));
            }
            finally { InputSystem.RemoveDevice(device); }
        }

        [Test]
        public void BindingsUseSharedKeyNames()
        {
            Assert.AreEqual("D1", CourseGame.KeyName(Key.Digit1));
            Assert.AreEqual("LeftShift", CourseGame.KeyName(Key.LeftShift));
            Assert.AreEqual("LeftCtrl", CourseGame.KeyName(Key.LeftCtrl));
            Assert.AreEqual("Up", CourseGame.KeyName(Key.UpArrow));
        }

        [UnityTest]
        public IEnumerator MouseMotionTurnsTheCamera()
        {
            Mouse device = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return null;
                double before = course.Game.Player.Yaw;
                InputSystem.QueueDeltaStateEvent(device.delta, new Vector2(150, 0));
                yield return null;
                yield return null;
                Assert.That(course.Game.Player.Yaw - before, Is.EqualTo(18 * Motor.Radians).Within(0.001));
                Assert.That(course.View.transform.forward.x, Is.GreaterThan(.2f));
            }
            finally { InputSystem.RemoveDevice(device); }
        }

        [UnityTest]
        public IEnumerator MenuSavesAndRestoresControls()
        {
            const string pref = "controls.v1";
            bool hadProfile = PlayerPrefs.HasKey(pref);
            string saved = PlayerPrefs.GetString(pref);
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new Keys(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new Keys());
                yield return null;
                Assert.IsTrue(course.Game.Paused);
                yield return Click(mouse, 515, 344); // Jump
                InputSystem.QueueStateEvent(keyboard, new Keys(Key.J));
                yield return null;
                yield return null;
                Assert.AreEqual("J", course.Game.Bindings[Command.Jump]);
                yield return Click(mouse, 475, 516); // Sensitivity +
                yield return Click(mouse, 650, 516); // Dash toggle
                yield return Click(mouse, 905, 516); // Crouch toggle
                yield return Click(mouse, 910, 620); // Resume
                Assert.IsFalse(course.Game.Paused);
                yield return SceneManager.LoadSceneAsync("Course");
                Controls restored = Object.FindFirstObjectByType<CourseGame>().Game.Bindings;
                Assert.AreEqual("J", restored[Command.Jump]);
                Assert.AreEqual(11, restored.Sensitivity);
                Assert.IsTrue(restored.ToggleDash && restored.ToggleCrouch);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                if (hadProfile) PlayerPrefs.SetString(pref, saved);
                else PlayerPrefs.DeleteKey(pref);
                PlayerPrefs.Save();
            }
        }

        static IEnumerator Click(Mouse mouse, float x, float y)
        {
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            var p = new Vector2(Screen.width * .5f + (x - 640) * scale, Screen.height * .5f - (y - 360) * scale);
            InputSystem.QueueStateEvent(mouse, new PointerState { position = p, buttons = 1 });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new PointerState { position = p });
            yield return null;
        }

        static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new Keys(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new Keys());
            yield return null;
        }

        [UnityTest]
        public IEnumerator JoinFromMenuAndSeeHostLeave()
        {
            using var host = new RoomSession(new Trial(course.Game.Tune, new Controls()));
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            const string pref = "controls.v1";
            bool hadProfile = PlayerPrefs.HasKey(pref);
            string saved = PlayerPrefs.GetString(pref);
            try
            {
                host.Open(true, false);
                Assert.IsTrue(host.Ready, host.Status);
                yield return Tap(keyboard, Key.Escape);
                yield return Click(mouse, 920, 82);
                yield return Tap(keyboard, Key.A);
                yield return Tap(keyboard, Key.Backspace);
                foreach (char c in host.Code)
                    yield return Tap(keyboard, (Key)System.Enum.Parse(typeof(Key), "Digit" + c));
                yield return Tap(keyboard, Key.Enter);
                double until = Time.realtimeSinceStartupAsDouble + 8;
                while (!course.Room.Ready && Time.realtimeSinceStartupAsDouble < until)
                {
                    host.Update(.016);
                    yield return null;
                }
                Assert.IsTrue(course.Room.Ready, course.Room.Status);
                Assert.IsFalse(course.Game.Paused);
                Assert.AreEqual(2, ActiveRunners());
                host.Stop();
                until = Time.realtimeSinceStartupAsDouble + 4;
                while (course.Room.Active && Time.realtimeSinceStartupAsDouble < until) yield return null;
                Assert.IsTrue(course.Game.Paused);
                Assert.AreEqual(1, ActiveRunners());
                yield return Click(mouse, 360, 556);
                yield return Click(mouse, 920, 82);
                yield return Click(mouse, 540, 332);
                Assert.IsTrue(course.Room.Host && course.Room.Ready, course.Room.Status);
                yield return Tap(keyboard, Key.Escape);
                yield return Click(mouse, 920, 82);
                yield return Click(mouse, 795, 550);
                Assert.IsFalse(course.Room.Active);
            }
            finally
            {
                course.Room.Stop();
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                if (hadProfile) PlayerPrefs.SetString(pref, saved);
                else PlayerPrefs.DeleteKey(pref);
                PlayerPrefs.Save();
            }
        }

        int ActiveRunners()
        {
            int count = 0;
            foreach (Transform child in course.transform)
                if (child.name == "Runner" && child.gameObject.activeSelf) count++;
            return count;
        }

        [UnityTest]
        public IEnumerator RunTheCourseWithRemappedJump()
        {
            Keyboard device = InputSystem.AddDevice<Keyboard>();
            float oldStep = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 30;
                Trial game = course.Game;
                game.Bindings.Bind(Command.Jump, "J");
                InputSystem.QueueStateEvent(device, new Keys(Key.W, Key.LeftShift));
                yield return Reach(6.8);
                InputSystem.QueueStateEvent(device, new Keys(Key.W, Key.J));
                yield return Reach(9.5);
                Assert.That(game.Stage, Is.EqualTo(1));
                Assert.That(game.Player.Grounded, Is.False);
                yield return Reach(16.5);
                InputSystem.QueueStateEvent(device, new Keys(Key.W, Key.LeftCtrl));
                yield return Reach(19);
                InputSystem.QueueStateEvent(device, new Keys(Key.W));
                yield return Reach(20.5);
                Assert.That(game.Stage, Is.EqualTo(2));
                Assert.That(game.Player.Low, Is.True);
                Assert.That(course.View.transform.position.y, Is.LessThan(1.24f));
                yield return Reach(24);
                Assert.That(game.Player.Low, Is.False);
                InputSystem.QueueStateEvent(device, new Keys(Key.W, Key.LeftShift));
                yield return Reach(36);
                Assert.That(game.Complete, Is.True);
                double result = game.Time;
                yield return null;
                Assert.That(game.Time, Is.EqualTo(result));
            }
            finally
            {
                Time.captureDeltaTime = oldStep;
                InputSystem.RemoveDevice(device);
            }
        }

        IEnumerator Reach(double targetZ)
        {
            for (int frame = 0; frame < 120 && course.Game.Player.Position.Z < targetZ; frame++)
                yield return null;
            Assert.That(course.Game.Player.Position.Z, Is.GreaterThanOrEqualTo(targetZ),
                "The runner did not reach the next checkpoint.");
        }
    }
}
