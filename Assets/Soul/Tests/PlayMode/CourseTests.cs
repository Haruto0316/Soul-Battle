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
            CourseGame.LaunchProfile = 0;
            CourseGame.LocalPortOverride = 17993;
            yield return SceneManager.LoadSceneAsync("Course");
            course = Object.FindFirstObjectByType<CourseGame>();
            Assert.That(course, Is.Not.Null);
            course.Game.Bindings = new Controls();
            if (course.Game.Profile.Code == 0) course.BeginCourse(2);
            course.Game.Reset();
        }

        [TearDown]
        public void RestoreInputSettings()
        {
            CourseGame.LocalPortOverride = null;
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
                yield return Click(mouse, 905, 455); // Zoom toggle
                yield return Click(mouse, 910, 620); // Resume
                Assert.IsFalse(course.Game.Paused);
                yield return SceneManager.LoadSceneAsync("Course");
                Controls restored = Object.FindFirstObjectByType<CourseGame>().Game.Bindings;
                Assert.AreEqual("J", restored[Command.Jump]);
                Assert.AreEqual(11, restored.Sensitivity);
                Assert.IsTrue(restored.ToggleDash && restored.ToggleCrouch);
                Assert.IsTrue(restored.ToggleZoom);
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

        [UnityTest]
        public IEnumerator PairedScopeUsesRightForZoomAndLeftForActivation()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var game = course.Game;
                game.Equip(Loadout.Initial);
                yield return Tap(keyboard, Key.Digit3);
                InputSystem.QueueStateEvent(mouse, new PointerState { buttons = 2 });
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(course.View.fieldOfView, Is.EqualTo(game.Body.ViewAngle / game.Tune.ScopeZoom).Within(.01));
                Assert.IsTrue(Resources.Load<Shader>("ScopeLens").isSupported);
                Assert.That(Vector3.Distance(course.View.transform.position, Parts.Point(game.Player.Eye)), Is.LessThan(.001f));
                Assert.IsFalse(course.transform.Find("Runner").gameObject.activeSelf);
                Assert.AreEqual(game.Profile.Maximum, game.Body.Remaining);
                InputSystem.QueueStateEvent(mouse, new PointerState { buttons = 3 });
                yield return new WaitForSecondsRealtime(.08f);
                Assert.AreEqual(2, game.Powers.Selected(1).Amount);
                InputSystem.QueueStateEvent(mouse, new PointerState());
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(course.View.fieldOfView, Is.EqualTo(game.Body.ViewAngle).Within(.01));
                Assert.IsTrue(course.transform.Find("Runner").gameObject.activeSelf);
                Assert.That(Vector3.Distance(course.View.transform.position, Parts.Point(game.Player.Eye)), Is.GreaterThan(1f));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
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

        [Test]
        public void AvatarReusesJointMeshesAndHasValidNormals()
        {
            var geometry = new Parts();
            var parent = new GameObject("OutfitTest");
            try
            {
                var runner = new Runner(geometry,parent.transform);
                runner.Dress(0,Parts.Blue);
                var joints = parent.GetComponentsInChildren<MeshFilter>();
                var material = joints[0].GetComponent<MeshRenderer>().sharedMaterial;
                Assert.AreEqual("Soul/Avatar",material.shader.name);
                Assert.IsTrue(material.shader.isSupported);
                var meshes = System.Array.ConvertAll(joints,j => j.sharedMesh);
                for (int style=0;style<3;style++)
                {
                    int code = Costume.Set(Costume.Set(style%2,1,style),3,style);
                    runner.Dress(Costume.Set(code,4,style),Parts.Orange);
                    int vertices = 0;
                    for (int k=0;k<joints.Length;k++)
                    {
                        Mesh mesh = joints[k].sharedMesh;
                        Assert.AreSame(meshes[k],mesh);
                        Assert.AreSame(material,joints[k].GetComponent<MeshRenderer>().sharedMaterial);
                        Assert.Greater(mesh.vertexCount,0);
                        vertices += mesh.vertexCount;
                        foreach (Vector3 n in mesh.normals)
                            if (!(n.sqrMagnitude>.98f && n.sqrMagnitude<1.02f))
                                Assert.Fail($"Invalid normal in {mesh.name} ({style})");
                    }
                    Assert.Less(vertices,20000);
                }
            }
            finally
            {
                Object.Destroy(parent);
                geometry.Dispose();
            }
        }

        [Test]
        public void RigKeepsBoneLengthsAndPlantsFeetAcrossPoses()
        {
            var parts = new Parts();
            var parent = new GameObject("RigTest");
            try
            {
                var runner = new Runner(parts,parent.transform);
                var game = new Trial(course.Game.Tune,new Controls(),code:2);
                var view = Vector3.back*4;
                for (int body=0; body<2; body++)
                {
                    runner.Dress(body,Parts.Orange);
                    var root = parent.transform.Find("Runner");
                    var head = root.Find("Jacket/Portrait");
                    var thigh = root.Find("Pelvis/Thigh");
                    var knee = thigh.Find("Shin");
                    var ankle = knee.Find("Boot");
                    var shoulder = root.Find("Jacket/Arm");
                    var elbow = shoulder.Find("Elbow");
                    var wrist = elbow.Find("Wrist");
                    void Length(Transform joint, float metres)
                    {
                        float actual = Vector3.Distance(joint.parent.position,joint.position);
                        Assert.That(actual,Is.EqualTo(metres).Within(.0001f),joint.name);
                    }
                    runner.Display(Vector3.zero,0,0);
                    Assert.That(ankle.GetComponent<Renderer>().bounds.min.y,Is.EqualTo(0).Within(.002f));
                    Assert.That(head.position.y,Is.InRange(1.60f,1.68f));
                    Assert.Less(wrist.position.y,thigh.position.y);
                    runner.Hide();
                    Assert.AreEqual(view,runner.HandOrigin(game.Powers,0,view));
                    for (int pose=0;pose<4;pose++)
                    for (int frame=0;frame<16;frame++)
                    {
                        bool low = pose==2, grounded = pose!=3;
                        var velocity = pose==0 ? default(V) : new V(0,0,low ? 2 : 9);
                        game.Player.ApplyPose(default(V),velocity,frame*Mathf.PI/8,grounded,low,pose==1);
                        runner.Pose(game,frame*.02f,view);
                        Length(knee,.432f);
                        Length(ankle,.421f);
                        Length(elbow,.316f);
                        Length(wrist,.258f);
                        Vector3 palm = runner.HandOrigin(game.Powers,0,view);
                        Assert.That(Vector3.Distance(palm,wrist.position),Is.InRange(.11f,.12f));
                        Assert.That(Vector3.Distance(palm,wrist.TransformPoint(new Vector3(0,-.114f,.016f))),Is.LessThan(.001f));
                        Assert.Greater(knee.position.z,(thigh.position.z+ankle.position.z)*.5f-.01f);
                        if (grounded) Assert.Greater(ankle.position.y,.088f);
                        if (low) Assert.Less(head.position.y+.14f,Motor.Ducking);
                        if (pose==1)
                            Assert.Greater(Quaternion.Angle(elbow.localRotation,Quaternion.identity),60);
                    }
                }
            }
            finally
            {
                Object.Destroy(parent);
                parts.Dispose();
            }
        }

        [Test]
        public void EveryCostumeRoundTripsAndOnlyChangesAppearance()
        {
            var game = course.Game;
            int max = game.Body.Remaining;
            double speed = game.Body.SpeedFactor, height = game.Player.Height;
            for (int code=0; code<Costume.Count; code++)
            {
                game.Outfit = code;
                int rebuilt = 0;
                for (int row=0; row<6; row++)
                    rebuilt = Costume.Set(rebuilt,row,Costume.Get(code,row));
                Assert.AreEqual(code,rebuilt);
                Assert.AreEqual(max,game.Body.Remaining);
                Assert.AreEqual(speed,game.Body.SpeedFactor);
                Assert.AreEqual(height,game.Player.Height);
            }
            Assert.IsFalse(Costume.Valid(-1));
            Assert.IsFalse(Costume.Valid(Costume.Count));
        }

        [Test]
        public void ThemeHasAudioAndHeadroom()
        {
            var samples = CourseSound.Theme();
            float peak = 0;
            foreach (float value in samples) peak = Mathf.Max(peak,Mathf.Abs(value));
            Assert.That(peak,Is.InRange(.1f,.999f));
        }

        [UnityTest]
        public IEnumerator CostumePreviewSaveCancelAndTrainingReplay()
        {
            string look = CourseHud.LookKey, taught = CourseHud.TrainingKey;
            int oldLook = PlayerPrefs.GetInt(look,-1), oldGuide = PlayerPrefs.GetInt(taught,-1);
            string oldKeys = PlayerPrefs.GetString("controls.v1");
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                var game = course.Game;
                var hud = course.Hud;
                game.Outfit = 0;
                game.TutorialDone = false;
                yield return Tap(keyboard,Key.Escape);
                yield return Click(mouse,680,566);
                Assert.IsTrue(hud.Dressing);
                var head = course.transform.Find("Runner/Jacket/Portrait").GetComponent<MeshFilter>();
                var original = head.sharedMesh;
                yield return Click(mouse,550,254);
                yield return Click(mouse,311,324);
                Assert.AreEqual(8,hud.OutfitDraft);
                Assert.AreEqual(0,game.Outfit);
                Assert.AreSame(original,head.sharedMesh);
                yield return Tap(keyboard,Key.Space);
                Assert.IsTrue(hud.CloseUp);
                yield return Tap(keyboard,Key.Escape);
                Assert.AreEqual(0,game.Outfit);
                Assert.IsTrue(hud.Home);
                yield return Click(mouse,425,448);
                yield return Click(mouse,550,254);
                yield return Click(mouse,440,602);
                Assert.AreEqual(2,game.Outfit);
                game.Outfit = 0;
                hud.LoadLook();
                Assert.AreEqual(2,game.Outfit);
                int layout = Loadout.Configure(Loadout.Initial,4,3);
                game.Equip(layout);
                game.Pause(true);
                yield return Click(mouse,211,517);
                Assert.AreEqual(0,hud.Lesson);
                Assert.AreEqual(Loadout.Initial,game.Powers.Layout);
                game.Player.Aim(.2,.1);
                hud.CheckGuide();
                void Step(InputFrame input)
                {
                    game.Advance(Motor.Step,input);
                    hud.CheckGuide();
                }
                Step(new InputFrame { Forward=1 });
                Step(new InputFrame { Forward=1, Dash=true });
                Step(new InputFrame { Jump=true });
                Step(new InputFrame { Crouch=true });
                Step(new InputFrame { Actions=8 });
                Step(new InputFrame { Actions=2 });
                Step(new InputFrame { Actions=32 });
                Step(new InputFrame { Actions=64 });
                Assert.AreEqual(9,hud.Lesson);
                Assert.IsTrue(game.Paused);
                for (int i=0; i<3; i++) yield return Tap(keyboard,Key.Enter);
                Assert.IsTrue(hud.Home);
                Assert.IsTrue(game.TutorialDone);
                Assert.AreEqual(1,PlayerPrefs.GetInt(taught));
                Assert.AreEqual(layout,game.Powers.Layout);
                yield return Click(mouse,211,517);
                Assert.AreEqual(0,hud.Lesson);
                yield return Tap(keyboard,Key.Escape);
                Assert.AreEqual(-1,hud.Lesson);
                Assert.AreEqual(layout,game.Powers.Layout);
                Assert.IsTrue(game.TutorialDone);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                if (oldLook < 0) PlayerPrefs.DeleteKey(look); else PlayerPrefs.SetInt(look,oldLook);
                if (oldGuide < 0) PlayerPrefs.DeleteKey(taught); else PlayerPrefs.SetInt(taught,oldGuide);
                if (oldKeys == "") PlayerPrefs.DeleteKey("controls.v1"); else PlayerPrefs.SetString("controls.v1",oldKeys);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator AnswerAtLaunchInspectAndReload()
        {
            const string hint = "soul.hints", pref = "controls.v1";
            bool hadHints = PlayerPrefs.HasKey(hint), hadControls = PlayerPrefs.HasKey(pref);
            int savedHints = PlayerPrefs.GetInt(hint, 1);
            string savedControls = PlayerPrefs.GetString(pref);
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                CourseGame.LaunchProfile = 0;
                yield return SceneManager.LoadSceneAsync("Course");
                course = Object.FindFirstObjectByType<CourseGame>();
                Trial game = course.Game;
                game.Bindings = new Controls();
                Assert.IsTrue(game.Paused);
                yield return Tap(keyboard, Key.Escape);
                Assert.IsTrue(game.Paused);
                Assert.IsTrue(course.Hud.Title);
                yield return Tap(keyboard,Key.Enter);
                yield return Click(mouse, 546, 110);
                Assert.AreEqual(1 - savedHints, PlayerPrefs.GetInt(hint));
                game.TutorialDone = false;
                yield return Click(mouse, 298, 376);
                yield return Tap(keyboard, Key.Digit2);
                yield return Tap(keyboard, Key.Digit1);
                yield return Tap(keyboard, Key.Digit1);
                yield return Tap(keyboard, Key.Digit3);
                Assert.IsTrue(game.Paused);
                yield return Tap(keyboard, Key.Enter);
                Assert.IsFalse(game.Paused);
                Assert.AreEqual(Passive.Awareness, game.Profile.Ability);
                Assert.Greater(course.View.fieldOfView, game.Tune.FieldOfView);
                Assert.Less(game.Body.Remaining, 1000);
                yield return Tap(keyboard, Key.Escape);
                yield return Click(mouse, 700, 84);
                yield return Click(mouse, 850, 419);
                yield return Click(mouse, 850, 419);
                Assert.Less(course.View.fieldOfView, game.Tune.FieldOfView);
                yield return Click(mouse, 792, 486);
                Assert.IsTrue(game.Body.Out);
                yield return Click(mouse, 792, 569);
                Assert.IsFalse(game.Body.Out);
                Assert.AreEqual(game.Profile.Maximum, game.Body.Remaining);
                yield return SceneManager.LoadSceneAsync("Course");
                var restored = Object.FindFirstObjectByType<CourseGame>();
                Assert.AreEqual(game.Profile.Code, restored.Game.Profile.Code);
                Assert.IsFalse(restored.Game.Paused);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                if (hadHints) PlayerPrefs.SetInt(hint, savedHints);
                else PlayerPrefs.DeleteKey(hint);
                if (hadControls) PlayerPrefs.SetString(pref, savedControls);
                else PlayerPrefs.DeleteKey(pref);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void ScopeAwarenessExcludesSubjectsOutsideTheLens()
        {
            var observer = course.Game;
            observer.Equip(Loadout.Initial);
            observer.Aspect = 16.0 / 9;
            observer.Player.Aim(0, 0);
            observer.Advance(Motor.Step, new InputFrame { Actions = 4, Held = 2 });
            Assert.IsTrue(observer.InScope);
            var centre = new Trial(observer.Tune, new Controls(), new V(0, 0, 5), 3);
            var edge = new Trial(observer.Tune, new Controls(), new V(1.5, 0, 5), 3);
            Assert.IsTrue(CourseHud.Visible(observer, centre));
            Assert.IsFalse(CourseHud.Visible(observer, edge));
            observer.Advance(Motor.Step, new InputFrame());
            Assert.IsTrue(CourseHud.Visible(observer, edge));
        }

        [Test]
        public void AwarenessChecksDirectionAndCover()
        {
            var observer = course.Game;
            var target = new Trial(observer.Tune, new Controls(), new V(0, 0, 5), 3);
            Assert.IsTrue(CourseHud.Visible(observer, target));
            observer.Player.Aim(System.Math.PI, 0);
            Assert.IsFalse(CourseHud.Visible(observer, target));
            observer.Player.Aim(0, 0);
            var behindWall = new Trial(observer.Tune, new Controls(), new V(9, 0, 36), 3);
            observer.Player.Aim(.32, 0);
            Assert.IsFalse(CourseHud.Visible(observer, behindWall));
        }

        [UnityTest]
        public IEnumerator EquipmentOptionsSurviveApplyAndReload()
        {
            const string key = CourseHud.EquipmentKey;
            bool hadLayout = PlayerPrefs.HasKey(key);
            int prior = PlayerPrefs.GetInt(key);
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                course.Game.Equip(Loadout.Initial);
                yield return Tap(keyboard, Key.Escape);
                yield return Click(mouse, 475, 83);
                yield return Click(mouse, 250, 345);
                yield return Click(mouse, 1050, 533);
                yield return Click(mouse, 425, 345);
                yield return Click(mouse, 902, 533);
                yield return Click(mouse, 839, 607);
                Assert.AreEqual(7, course.Game.Powers.Slots[1].Def.Cost);
                Assert.AreEqual(60, course.Game.Powers.Slots[4].Amount);
                yield return SceneManager.LoadSceneAsync("Course");
                course = Object.FindFirstObjectByType<CourseGame>();
                Assert.AreEqual(7, course.Game.Powers.Slots[1].Def.Range);
                Assert.AreEqual(60, course.Game.Powers.Slots[4].Amount);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                if (hadLayout) PlayerPrefs.SetInt(key, prior);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator EquipSaveReloadAndCastWithBothHands()
        {
            const string key = CourseHud.EquipmentKey, bindings = "controls.v1";
            bool hadLayout = PlayerPrefs.HasKey(key), hadControls = PlayerPrefs.HasKey(bindings);
            int prior = PlayerPrefs.GetInt(key);
            string old = PlayerPrefs.GetString(bindings);
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                course.Game.Equip(Loadout.Initial);
                yield return Tap(keyboard, Key.Escape);
                yield return Click(mouse, 475, 83);
                yield return Click(mouse, 675, 380);
                yield return Click(mouse, 839, 607);
                int expected = Loadout.Replace(Loadout.Initial, 0, Ability.Scorpion);
                Assert.AreEqual(expected, course.Game.Powers.Layout);
                yield return SceneManager.LoadSceneAsync("Course");
                course = Object.FindFirstObjectByType<CourseGame>();
                var game = course.Game;
                Assert.AreEqual(expected, game.Powers.Layout);
                yield return Tap(keyboard, Key.E);
                yield return Tap(keyboard, Key.Digit2);
                Assert.AreEqual(Ability.MachineGun, game.Powers.Selected(1).Def.Id);
                Assert.AreEqual(game.Profile.Maximum, game.Body.Remaining);
                InputSystem.QueueStateEvent(mouse, new PointerState { buttons = 3 });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new PointerState());
                yield return null;
                yield return null;
                Assert.IsTrue(game.Powers.Hands[0].Wide);
                Assert.Less(game.Powers.Selected(1).Amount, 20);
                Assert.Greater(game.Powers.Score, 16);
                Assert.IsTrue(Resources.Load<Shader>("Energy").isSupported);
                Assert.Greater(course.transform.Find("Soul energy").GetComponent<MeshFilter>().sharedMesh.vertexCount, 200);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                if (hadLayout) PlayerPrefs.SetInt(key, prior);
                else PlayerPrefs.DeleteKey(key);
                if (hadControls) PlayerPrefs.SetString(bindings, old);
                else PlayerPrefs.DeleteKey(bindings);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator PracticeHitsCreateShortLivedBurstsAtTheTarget()
        {
            var game = course.Game;
            game.Equip(Loadout.Initial);
            yield return null;
            var mesh = course.transform.Find("Soul energy").GetComponent<MeshFilter>().sharedMesh;
            int idle = mesh.vertexCount;
            var orb = new InputFrame { Actions = 32 };
            game.Advance(Motor.Step,orb);
            var hand = game.Powers.Hands[1];
            Assert.AreEqual(ImpactKind.Beacon,hand.Hit);
            Assert.AreEqual(AbilityRun.Beacons[0],hand.HitPoint);
            yield return null;
            int lit = mesh.vertexCount;
            Assert.Greater(lit,idle);
            yield return new WaitForSecondsRealtime(.75f);
            yield return null;
            Assert.AreEqual(idle,mesh.vertexCount);

            game.Player.Aim(0,-.65);
            game.Advance(Motor.Step,orb);
            Assert.AreEqual(ImpactKind.None,hand.Hit);
            yield return null;
            Assert.Less(mesh.vertexCount,lit);

            course.Room.PracticeCity();
            game.Player.ApplyPose(new V(-.62,0,-6),default,0,true,false,false);
            var npc = course.Room.Player(1);
            npc.Player.ApplyPose(new V(0,0,2),default,0,true,false,false);
            game.Player.Aim(0,.075);
            game.Advance(Motor.Step,orb);
            hand = game.Powers.Hands[1];
            Assert.AreEqual(ImpactKind.Body,hand.Hit);
            Assert.Less((hand.HitPoint - new V(0,1,2)).Length,.4);
            Assert.Zero(npc.Impact);
            V contact = hand.HitPoint;
            game.Player.Aim(.4,0);
            yield return null;
            Assert.AreEqual(contact,hand.HitPoint);
            Assert.GreaterOrEqual(mesh.vertexCount,lit-idle);
            course.Room.Stop();
            Assert.AreEqual(ImpactKind.None,game.Powers.Hands[1].Hit);
        }

        [UnityTest]
        public IEnumerator PracticeCityMenuDestructionAndResults()
        {
            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            const string pref = "controls.v1";
            string old = PlayerPrefs.GetString(pref);
            bool saved = PlayerPrefs.HasKey(pref);
            try
            {
                yield return Tap(keys, Key.Escape);
                yield return Click(mouse, 493, 567);
                yield return null;
                var room = course.Room;
                Assert.IsTrue(room.Solo);
                Assert.AreEqual(4, room.Count);
                Assert.IsTrue(course.transform.Find("Tide Square").gameObject.activeSelf);
                Assert.IsFalse(course.transform.Find("Flight deck").gameObject.activeSelf);
                room.Match.Break(0);
                room.Match.Break(2);
                yield return null;
                yield return null;
                Assert.IsFalse(course.transform.Find("Tide Square/Panel 0").gameObject.activeSelf);
                Assert.IsFalse(course.transform.Find("Tide Square/Panel 2").gameObject.activeSelf);
                Assert.IsTrue(course.transform.Find("Tide Square/Panel 4").gameObject.activeSelf);
                yield return Tap(keys, Key.Escape);
                int paused = room.Match.Remaining;
                yield return null;
                Assert.AreEqual(paused, room.Match.Remaining);
                yield return Tap(keys, Key.Escape);
                room.Match.Contact(course.Game, room.Player(1), 500, Module.Drive);
                room.Match.Contact(course.Game, room.Player(3), 500, Module.Drive);
                yield return new WaitForSecondsRealtime(.1f);
                Assert.IsTrue(room.Match.Finished);
                Assert.AreEqual(6, room.Match.Score(0));
                Assert.IsTrue(course.Game.Paused);
                yield return Click(mouse, 650, 576);
                Assert.IsFalse(room.Active);
                Assert.IsTrue(course.transform.Find("Flight deck").gameObject.activeSelf);
                Assert.AreEqual(course.Game.Profile.Maximum, course.Game.Body.Remaining);
            }
            finally
            {
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(mouse);
                if (saved) PlayerPrefs.SetString(pref, old);
                else PlayerPrefs.DeleteKey(pref);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator HomeFullPracticeCyclesOrdersAndReplaysSameStarts()
        {
            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var room = course.Room;
            try
            {
                course.Game.Pause(true);
                course.Hud.Home = true;
                yield return Click(mouse,328,304);
                Assert.IsTrue(room.Solo && !room.Casual);
                Assert.AreEqual(11,room.CpuCount);
                var first = room.Match;
                for (int i=1;i<=3;i++)
                {
                    yield return Tap(keys,Key.G);
                    Assert.AreEqual(i%3,course.Game.Order);
                }
                first.Break(0);
                for (int i=1;i<12;i++)
                    if (first.Team(i)!=first.Team(0)) room.Player(i).Body.Spend(room.Player(i).Body.Remaining);
                yield return new WaitForSecondsRealtime(.1f);
                Assert.IsTrue(first.Finished);
                yield return Click(mouse,814,576);
                Assert.AreNotSame(first,room.Match);
                Assert.IsFalse(room.Match.Finished || room.Match.Removed(0) || course.Game.Paused);
                for (int i=0;i<12;i++) Assert.AreEqual(first.Spawn(i),room.Match.Spawn(i));
                room.Stop();
                course.Hud.Home = true;
                yield return Click(mouse,494,303);
                Assert.IsTrue(room.Casual);
                Assert.AreEqual(11,room.CpuCount);
                room.Stop();
                course.Hud.Home = true;
                yield return Click(mouse,494,231);
                Assert.IsTrue(room.CourseRace);
                Assert.AreEqual(11,room.CpuCount);
            }
            finally
            {
                room.Stop();
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator HomeAccountCreatesAndReopensWithSameId()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var room = course.Room;
            var temp = System.IO.Path.Combine(Application.temporaryCachePath,"Account-"+System.Guid.NewGuid().ToString("N"));
            room.LeagueDirectory = temp;
            room.KeyPath = System.IO.Path.Combine(temp,"test.key");
            const string pref = "controls.v1";
            bool saved = PlayerPrefs.HasKey(pref);
            string previous = PlayerPrefs.GetString(pref);
            try
            {
                yield return Tap(keyboard,Key.Escape);
                yield return Click(mouse,290,84);
                Assert.IsTrue(course.Hud.Home);
                yield return Click(mouse,436,365);
                Assert.IsFalse(course.Hud.Home);
                int id = 0;
                for (int i=0;i<2;i++)
                {
                    yield return Click(mouse,492,232);
                    double until = Time.realtimeSinceStartupAsDouble+15;
                    while (room.Active && room.Card == null && Time.realtimeSinceStartupAsDouble<until)
                        yield return null;
                    Assert.NotNull(room.Card,room.Status+" "+room.LeagueStatus);
                    Assert.IsTrue(course.Hud.LeagueOpen && room.Ranked && room.HostingLeague);
                    Assert.IsTrue(course.Game.Paused);
                    if (i==0) id = room.Card.id;
                    Assert.AreEqual(id,room.Card.id);
                    Assert.IsTrue(System.IO.File.Exists(room.KeyPath));
                    if (i==1)
                    {
                        yield return Click(mouse,1007,209);
                        while (room.Card?.queue!=1 && Time.realtimeSinceStartupAsDouble<until) yield return null;
                        Assert.AreEqual(1,room.Card.queue);
                        yield return Click(mouse,1007,313);
                        while (room.Match==null && Time.realtimeSinceStartupAsDouble<until) yield return null;
                        Assert.AreEqual(11,room.CpuCount,room.LeagueStatus);
                        Assert.IsFalse(course.Game.Paused || course.Hud.LeagueOpen);
                        break;
                    }
                    yield return Click(mouse,1030,600);
                    Assert.IsFalse(room.Active || room.HostingLeague);
                }
            }
            finally
            {
                room.Stop();
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                if (saved) PlayerPrefs.SetString(pref,previous);
                else PlayerPrefs.DeleteKey(pref);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator JoinFromMenuAndSeeHostLeave()
        {
            using var host = new RoomSession(new Trial(course.Game.Tune, new Controls(), code: 3), CourseGame.LocalPortOverride);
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
                host.Open(false, false, course.Room.Code);
                until = Time.realtimeSinceStartupAsDouble + 8;
                while (!host.Ready && Time.realtimeSinceStartupAsDouble < until)
                {
                    host.Update(.016);
                    yield return null;
                }
                Assert.IsTrue(host.Ready);
                yield return Tap(keyboard, Key.Escape);
                yield return Click(mouse, 920, 82);
                yield return Click(mouse, 600, 414);
                Assert.IsNotNull(course.Room.Match);
                Assert.IsFalse(course.Game.Paused);
                until = Time.realtimeSinceStartupAsDouble + 5;
                while (host.Match == null && Time.realtimeSinceStartupAsDouble < until)
                {
                    host.Update(.016);
                    yield return null;
                }
                Assert.IsNotNull(host.Match);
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

        [UnityTest]
        public IEnumerator LimitedSpectatorCameraAndVoiceMenu()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var clients = new RoomSession[4];
            var room = course.Room;
            const string pref = "controls.v1";
            bool had = PlayerPrefs.HasKey(pref);
            string saved = PlayerPrefs.GetString(pref);
            try
            {
                room.Open(true,false);
                for (int i = 0; i < clients.Length; i++)
                {
                    clients[i] = new RoomSession(new Trial(course.Game.Tune,new Controls(),code:3),CourseGame.LocalPortOverride);
                    clients[i].Open(false,false,room.Code);
                }
                double limit = Time.realtimeSinceStartupAsDouble+8;
                while (room.Count < 5 && Time.realtimeSinceStartupAsDouble < limit)
                {
                    foreach (var client in clients) client.Update(.016);
                    yield return null;
                }
                Assert.AreEqual(5,room.Count);
                room.StartMatch();
                yield return null;
                room.Match.Contact(room.Player(1),course.Game,1000,Module.Drive);
                yield return null;
                yield return null;
                Assert.AreEqual(2,room.Watching);
                yield return Click(mouse,640,360);
                Assert.AreEqual(4,room.Watching);
                var target = room.Player(4).Player;
                var originalYaw = target.Yaw;
                course.Game.Player.Aim(1.2,.45);
                yield return null;
                var eye = new Vector3((float)target.Eye.X,(float)target.Eye.Y,(float)target.Eye.Z);
                Assert.LessOrEqual(Vector3.Distance(eye,course.View.transform.position),course.Game.Tune.CameraDistance+.001);
                Assert.AreEqual(originalYaw,target.Yaw);
                Assert.Greater(course.View.transform.forward.x,.7f);
                yield return Tap(keyboard,Key.Escape);
                yield return Click(mouse,480,565);
                yield return Click(mouse,630,212);
                Assert.AreEqual(RoomSession.Mic.Push,room.MicrophoneMode);
                yield return Click(mouse,470,350);
                yield return Click(mouse,723,352);
                Assert.AreEqual(90,room.Volume[2]);
                Assert.IsTrue(room.Muted[2]);
                yield return Click(mouse,846,352);
                Assert.IsTrue(room.Blocked(2));
                yield return Click(mouse,370,215);
                Assert.AreEqual(RoomSession.Mic.Off,room.MicrophoneMode);
                yield return Tap(keyboard,Key.Escape);
                Assert.IsTrue(course.Game.Paused);
                yield return Tap(keyboard,Key.Escape);
                Assert.IsFalse(course.Game.Paused);
                room.Match.Contact(room.Player(1),room.Player(4),1000,Module.Drive);
                yield return null;
                yield return null;
                Assert.AreEqual(2,room.Watching);
            }
            finally
            {
                foreach (var client in clients) client?.Dispose();
                room.Stop();
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                if (had) PlayerPrefs.SetString(pref,saved);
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
