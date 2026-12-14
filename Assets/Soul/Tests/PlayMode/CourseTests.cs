using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Keys = UnityEngine.InputSystem.LowLevel.KeyboardState;

namespace Soul.Tests
{
    public class CourseTests
    {
        CourseGame course;

        [UnitySetUp]
        public IEnumerator OpenCourse()
        {
            yield return SceneManager.LoadSceneAsync("Course");
            course = Object.FindFirstObjectByType<CourseGame>();
            Assert.That(course, Is.Not.Null);
            course.Game.Bindings = new Controls();
            course.Game.Reset();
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
    }
}
