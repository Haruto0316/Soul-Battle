using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;

namespace Soul
{
    public sealed class CourseGame : MonoBehaviour
    {
        const string SaveKey = "controls.v1";
        internal static byte LaunchProfile;
        internal static ushort? LocalPortOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewLaunch() => LaunchProfile = 0;
        public Trial Game { get; private set; }
        public Camera View { get; private set; }
        public RoomSession Room { get; private set; }
        readonly Runner[] guests = new Runner[RoomWire.Capacity];
        bool wasReady, background;
        Parts parts;
        DistrictView district;
        CityMatch lastMatch;
        bool showingResults;
        Runner runner;
        Material sky;
        ScopeLens lens;
        CourseHud hud;
        internal CourseHud Hud => hud;
        Showcase display;
        EnergyView energy;
        TeamAudio teamAudio;
        CourseSound sounds;
        float clock;
        bool ignoreDelta;
        bool preview = false;

        void Awake()
        {
            var tune = new Tuning(Resources.Load<TextAsset>("Movement").text, Resources.Load<TextAsset>("Abilities").text);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (CityServer.Launch(this,tune)) return;
#endif
            Game = new Trial(tune, Controls.Parse(PlayerPrefs.GetString(SaveKey, "")), code: LaunchProfile);
            Game.Equip(PlayerPrefs.GetInt(CourseHud.EquipmentKey, Loadout.Initial));
            if (LaunchProfile == 0) Game.Pause(true);
            background = Application.runInBackground;
            Room = new RoomSession(Game, LocalPortOverride);
            parts = new Parts();
            Harbor.Build(parts, transform);
            runner = new Runner(parts, transform);
            SetUpView();
            energy = new EnergyView(transform, View, tune.Abilities, runner, guests);
            hud = new CourseHud(Game, Room, View);
            hud.LoadLook();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            bool teamPreview = Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-teamPreview") >= 0;
            bool leaguePreview = Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-leaguePreview") >= 0;
            bool lookPreview = Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lookPreview") >= 0;
            preview = lookPreview || leaguePreview || teamPreview || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-abilityPreview") >= 0;
#endif
            RefreshView();
            Capture();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (preview) StartCoroutine(lookPreview ? PreviewLook() : leaguePreview ? PreviewLeague() : teamPreview ? PreviewTeam() : PreviewAbilities());
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        void DrawPreview(string captureName, bool showHud = true, int width = 1280, int height = 720)
        {
            var rt = RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.Default,
                RenderTextureReadWrite.Default,Mathf.Max(1,QualitySettings.antiAliasing));
            var resolved = RenderTexture.GetTemporary(rt.width,rt.height,0);
            var prior = RenderTexture.active;
            var pixels = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                View.targetTexture = rt;
                View.Render();
                Graphics.Blit(rt,resolved);
                RenderTexture.active = resolved;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, rt.width, rt.height, 0);
                try { if (showHud) hud.DrawOffscreen(); }
                finally { GL.PopMatrix(); }
                pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes(captureName, pixels.EncodeToPNG());
            }
            finally
            {
                View.targetTexture = null;
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(resolved);
                Destroy(pixels);
            }
        }

        System.Collections.IEnumerator PreviewLook()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../.."));
            Application.runInBackground = background = true;
            Game.Outfit = 0;
            Game.Bindings = new Controls();
            yield return null;
            void Shot(string name)
            {
                RefreshView();
                if (!hud.Studio) energy.Draw(Game,clock);
                DrawPreview(System.IO.Path.Combine(path,name+".png"));
            }
            Shot("title");
            hud.Title = false;
            Shot("quiz");
            BeginCourse(2);
            Game.Equip(Loadout.Initial);
            Game.Pause(true);
            hud.Home = true;
            Shot("home");
            hud.OpenLook();
            Shot("style");
            // Put both builds on the same deck, with identical camera and lighting.
            var second = guests[1] = new Runner(parts,transform);
            int vest = Costume.Set(Costume.Set(Costume.Set(1,3,1),4,1),5,1);
            second.Dress(vest,Parts.Cyan);
            runner.Dress(Costume.Set(Costume.Set(0,1,2),2,1),Parts.Orange);
            Vector3 deck = display.Origin;
            runner.Display(deck+Vector3.right*.34f,-18,clock);
            second.Display(deck-Vector3.right*.34f,24,clock);
            View.fieldOfView = 29;
            View.transform.SetPositionAndRotation(deck+new Vector3(0,1.08f,4.04f),Quaternion.Euler(2.5f,180,0));
            DrawPreview(System.IO.Path.Combine(path,"builds.png"),false,1024,1152);
            second.Hide();
            hud.Rotation = 90;
            Shot("side");
            hud.Rotation = 0;
            hud.CloseUp = true;
            Shot("face");
            hud.OutfitDraft = Costume.Set(Costume.Set(0,1,1),3,2);
            hud.Rotation = -12;
            Shot("glasses");
            hud.Rotation = 45;
            hud.OutfitDraft = Costume.Set(Costume.Set(0,1,2),2,1);
            Shot("portrait");
            hud.OutfitDraft = Costume.Set(Costume.Set(1,2,3),3,1);
            hud.Rotation = 25;
            Shot("amber");
            hud.Rotation = 87;
            Shot("profile");
            hud.OutfitDraft = 1235;
            hud.CloseUp = false;
            hud.Rotation = 147;
            Shot("back");
            hud.Dressing = false;
            hud.StartGuide();
            Shot("training");
            hud.EndGuide(false);
            Game.Pause(false);
            Shot("runner");
            // Check the same articulated rig from the side, clear of the HUD.
            var motor = Game.Player;
            void PoseShot(string name, Vector3 velocity, double step, bool floor, bool low)
            {
                float rise = floor ? 0 : .48f;
                motor.ApplyPose(new V(0,rise,0),new V(velocity.x,0,velocity.z),step,floor,low,true);
                View.fieldOfView = 33;
                Vector3 center = Vector3.up*(.92f+rise);
                Vector3 eye = center + new Vector3(3.5f,.14f,1.24f);
                View.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(center-eye));
                runner.Pose(Game,clock,eye);
                energy.Draw(Game,clock);
                DrawPreview(System.IO.Path.Combine(path,name+".png"),false);
            }
            PoseShot("stride",Vector3.forward*9,1.15,true,false);
            PoseShot("crouch",Vector3.forward*2,.6,true,true);
            PoseShot("airborne",Vector3.forward*7,.6,false,false);
            Game.Reset();
            Room.Race();
            Game.Keyboard.Press("W",Game.Bindings);
            for (int i=0;i<10;i++) Room.Update(.1);
            Game.Keyboard.Release("W");
            Shot("race");
            Room.Stop();
            Room.PracticeCity(true,true);
            Game.Order = 2;
            for (int i=0;i<21;i++) Room.Update(.1);
            Shot("casual");
            Application.Quit();
        }

        System.Collections.IEnumerator PreviewLeague()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../.."));
            Application.runInBackground = background = true;
            BeginCourse(2);
            bool relay = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-cityRelay") >= 0;
            string temp = System.IO.Path.Combine(Application.temporaryCachePath,"Preview-"+System.Guid.NewGuid().ToString("N"));
            Room.LeagueDirectory = temp;
            Room.KeyPath = System.IO.Path.Combine(temp,"host.key");
            Game.Pause(true);
            hud.OpenRankMenu();
            yield return null;
            DrawPreview(System.IO.Path.Combine(path,"league-entry.png"));
            Room.HostLeague(relay);
            bool cpu = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-fillCpu") >= 0;
            bool full = !cpu && (!relay || System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-fullRoster") >= 0);
            var clients = new RoomSession[full ? RoomWire.Capacity : 2];
            clients[0] = Room;
            double until = Time.realtimeSinceStartupAsDouble + 95;
            bool requested = false, queued = false, voted = false;
            int connected = 1;
            double nextJoin = 0;
            try
            {
                while (Room.Active && Time.realtimeSinceStartupAsDouble < until)
                {
                    yield return null;
                    if (!Room.Ready) continue;
                    if (connected < clients.Length && Time.realtimeSinceStartupAsDouble >= nextJoin)
                    {
                        if (connected == 1 && !relay) DrawPreview(System.IO.Path.Combine(path,"league-login.png"));
                        var peer = new RoomSession(new Trial(Game.Tune,new Controls(),code:3));
                        peer.KeyPath = System.IO.Path.Combine(temp,connected+".key");
                        clients[connected++] = peer;
                        if (relay) peer.JoinLeague(Room.Code);
                        else peer.Open(false,false,Room.Code);
                        nextJoin = Time.realtimeSinceStartupAsDouble + (relay ? 1.2 : 0);
                    }
                    bool ready = connected == clients.Length, signedIn = ready, playing = ready;
                    for (int i=0; i<connected; i++)
                    {
                        var c = clients[i];
                        if (i>0) c.Update(Time.unscaledDeltaTime);
                        if (!c.Active) { Debug.LogError("LEAGUE_DISCONNECTED "+c.Status); Application.Quit(1); yield break; }
                        ready &= c.Ready && c.Ranked;
                        signedIn &= c.Card != null;
                        playing &= c.Match != null;
                    }
                    if (ready && !requested)
                    {
                        for (int i=relay ? 0 : 1; i<clients.Length; i++) clients[i].Request(LeagueOp.Login);
                        requested = true;
                    }
                    if (signedIn && !queued)
                    {
                        if (!relay) DrawPreview(System.IO.Path.Combine(path,"league.png"));
                        foreach (var client in clients) client.Request(LeagueOp.Personal);
                        queued = true;
                    }
                    bool waiting = queued && System.Array.TrueForAll(clients,c => c.Card.waiting == clients.Length && c.Card.queue == 1);
                    if (cpu && waiting && !voted)
                    {
                        if (!relay) DrawPreview(System.IO.Path.Combine(path,"league-fill.png"));
                        foreach (var client in clients) client.ToggleFill();
                        voted = true;
                    }
                    if (queued && (full || cpu ? playing : waiting))
                    {
                        if (playing)
                        {
                            int seed = Room.Match.Seed;
                            if (!System.Array.TrueForAll(clients,c => c.Match.Seed == seed && c.Match.Participants == 4095 && c.Match.Teams == 4 && c.CpuCount==12-clients.Length))
                            {
                                Debug.LogError("LEAGUE_ROSTER_MISMATCH");
                                Application.Quit(1);
                                yield break;
                            }
                            DrawPreview(System.IO.Path.Combine(path,cpu ? "league-cpu.png" : "league-match.png"));
                        }
                        Debug.Log($"LEAGUE_PASS relay={relay} accounts={clients.Length} playing={playing} cpu={Room.CpuCount}");
                        Application.Quit();
                        yield break;
                    }
                }
                Debug.LogError("LEAGUE_FAIL "+Room.Status+" "+Room.LeagueStatus+" count="+Room.Count);
                Application.Quit(1);
            }
            finally { foreach (var client in clients) client?.Dispose(); }
        }

        System.Collections.IEnumerator PreviewTeam()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../.."));
            Application.runInBackground = background = true;
            BeginCourse(2);
            Room.Open(true,false);
            var peers = new RoomSession[4];
            try
            {
                double until = Time.realtimeSinceStartupAsDouble + 25;
                for (int i = 0; i < peers.Length; i++)
                {
                    peers[i] = new RoomSession(new Trial(Game.Tune,new Controls(),code:3));
                    peers[i].Open(false,false,Room.Code);
                }
                while (Room.Count < 5 && Time.realtimeSinceStartupAsDouble < until)
                {
                    foreach (var peer in peers) peer.Update(.016);
                    yield return null;
                }
                if (Room.Count != 5) { Application.Quit(1); yield break; }
                Room.StartMatch();
                yield return null;
                yield return null;
                Room.Match.Contact(Room.Player(1),Game,1000,Module.Drive);
                var tower = System.Array.Find(District.Buildings, b => b.Floors == 6);
                Room.Player(2).Player.ApplyPose(new V(tower.X-5.5,tower.Roof,tower.Z+5.8),default,0,true,false,false);
                Room.Player(2).Player.Aim(-.58,.29);
                Game.Player.Aim(-.58,.34);
                RefreshView();
                energy.Draw(Game,clock);
                DrawPreview(System.IO.Path.Combine(path,"spectator.png"));
                Game.Pause(true);
                hud.OpenVoice();
                DrawPreview(System.IO.Path.Combine(path,"team-voice.png"));
            }
            finally
            {
                foreach (var peer in peers) peer?.Dispose();
                Room.Stop();
            }
            Application.Quit();
        }

        System.Collections.IEnumerator PreviewAbilities()
        {
            // Standalone visual check using the real HUD and camera.
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../.."));
            Application.runInBackground = background = true;
            BeginCourse(2);
            Game.Bindings = new Controls();
            Game.Equip(Loadout.Replace(Loadout.Initial, 0, Ability.SoulOrb));
            for (int i = 0; i < 2; i++)
            {
                Game.Keyboard.Press("Mouse2", Game.Bindings);
                Game.Keyboard.Release("Mouse2");
            }
            yield return new WaitForSecondsRealtime(.65f);
            DrawPreview(System.IO.Path.Combine(path, "ability-course.png"));
            int layout = Loadout.Configure(Loadout.Configure(Loadout.Initial, 1, 2), 4, 2);
            Game.Equip(layout);
            V target = AbilityRun.Beacons[1] - Game.Player.Eye;
            Game.Player.Aim(System.Math.Atan2(target.X, target.Z), -System.Math.Asin(target.Y / target.Length));
            Game.Keyboard.Press("D3", Game.Bindings);
            Game.Keyboard.Press("Mouse2", Game.Bindings);
            yield return new WaitForSecondsRealtime(.25f);
            DrawPreview(System.IO.Path.Combine(path, "ability-zoom.png"));
            Game.Keyboard.Press("Mouse1", Game.Bindings);
            yield return new WaitForSecondsRealtime(.06f);
            DrawPreview(System.IO.Path.Combine(path,"hit-scope.png"));
            Game.Keyboard.Release("Mouse1");
            Game.Keyboard.Release("Mouse2");
            Game.Keyboard.Press("D2", Game.Bindings);
            yield return new WaitForSecondsRealtime(.15f);
            Game.Pause(true);
            RefreshView();
            hud.OpenEquipment();
            yield return null;
            DrawPreview(System.IO.Path.Combine(path, "ability-menu.png"));
            Game.Powers.Focus = 1;
            Game.Powers.Hands[1].Selected = 1;
            hud.OpenEquipment();
            DrawPreview(System.IO.Path.Combine(path, "ability-magazine.png"));
            Room.PracticeCity();
            yield return new WaitForSecondsRealtime(.3f);
            Game.Player.ApplyPose(new V(-.9,0,-3), default, 0, true, false, false);
            Game.Player.Aim(.79, -.17);
            RefreshView();
            energy.Draw(Game, clock);
            DrawPreview(System.IO.Path.Combine(path, "city.png"));
            var tower = System.Array.Find(District.Buildings, b => b.Floors == 6);
            Game.Player.ApplyPose(new V(tower.StairX(0)+2.4,0,tower.Z-4.55), default, 0, true, false, false);
            Game.Player.Aim(-.53,.045);
            RefreshView();
            energy.Draw(Game, clock);
            DrawPreview(System.IO.Path.Combine(path, "city-stairs.png"));
            Game.Player.ApplyPose(new V(tower.X-5.5,tower.Roof,tower.Z+5.8), default, 0, true, false, false);
            Game.Player.Aim(-.58,.46);
            RefreshView();
            energy.Draw(Game, clock);
            DrawPreview(System.IO.Path.Combine(path, "city-roof.png"));

            View.transform.position = new Vector3(33,73,-89);
            View.transform.LookAt(new Vector3(0,4,-8));
            DrawPreview(System.IO.Path.Combine(path, "city-aerial.png"), false);
            yield return null;
            // Fire down the open road at a practice NPC with the default right-hand orb.
            Game.Player.ApplyPose(new V(-.62,0,-6), default, 0, true, false, false);
            Room.Player(1).Player.ApplyPose(new V(0,0,2), default, 0, true, false, false);
            Game.Player.Aim(0,.075);
            Game.Keyboard.Press("Mouse2",Game.Bindings);
            yield return null;
            Game.Keyboard.Release("Mouse2");
            yield return new WaitForSecondsRealtime(.08f);
            energy.Draw(Game, clock);
            DrawPreview(System.IO.Path.Combine(path,"hit.png"));
            for (int i = 1; i < 4; i += 2)
                Room.Match.Contact(Game, Room.Player(i), 1000, Module.Drive);
            yield return new WaitForSecondsRealtime(.2f);
            DrawPreview(System.IO.Path.Combine(path, "city-result.png"));
            Application.Quit();
        }
#endif

        void SetUpView()
        {
            View = new GameObject("Shoulder camera").AddComponent<Camera>();
            View.transform.SetParent(transform, false);
            View.tag = "MainCamera";
            if (!Application.isBatchMode)
            {
                View.gameObject.AddComponent<AudioListener>();
                teamAudio = new TeamAudio(View.gameObject, Room);
                sounds = new CourseSound(View.gameObject);
            }
            lens = View.gameObject.AddComponent<ScopeLens>();
            View.fieldOfView = (float)Game.Tune.FieldOfView;
            View.nearClipPlane = .04f;
            View.farClipPlane = 350;
            View.renderingPath = RenderingPath.Forward;
            View.allowHDR = false;
            sky = new Material(Resources.Load<Shader>("HarborSky"));
            RenderSettings.skybox = sky;
            var sun = new GameObject("Daylight").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42, 143, 0);
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = .023f;
            sun.shadowNormalBias = .24f;
            sun.shadowResolution = LightShadowResolution.High;
            RenderSettings.sun = sun;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 68;
            QualitySettings.antiAliasing = 4;
            Application.targetFrameRate = 120;
        }

        void RefreshView()
        {
            if (Game.Match != null && district == null) district = new DistrictView(parts, transform);
            district?.Show(Game.Match);
            runner.Dress(hud.Dressing ? hud.OutfitDraft : Game.Outfit,CourseHud.Accent(Game));
            Motor m = Game.Player;
            Game.Aspect = Mathf.Clamp(View.aspect, .1f, 10);
            lens.enabled = Game.InScope;
            View.fieldOfView = (float)Game.ViewAngle;
            if (hud.Studio)
            {
                display ??= new Showcase(parts,transform);
                display.Draw(View,runner,hud,Game,clock);
                return;
            }
            if (display?.Active == true) display.Hide();
            Trial target = Room.Spectate();
            View.cullingMask = Game.Match != null && Game.Body.Out && target == null ? 0 : ~0;
            if (target == null)
                View.transform.SetPositionAndRotation(Parts.Point(Game.ViewOrigin),
                    Quaternion.LookRotation(Parts.Point(m.Sight)));
            else
            {
                V eye = target.Player.Eye;
                V offset = m.Sight * -Game.Tune.CameraDistance;
                double fraction = 1;
                foreach (var b in target.Player.Solids)
                    fraction = System.Math.Min(fraction,b.CameraFraction(eye,offset));
                View.transform.SetPositionAndRotation(Parts.Point(eye + offset*fraction),
                    Quaternion.LookRotation(Parts.Point(m.Sight)));
            }
            if (Game.Body.Out || Game.InScope) runner.Hide();
            else runner.Pose(Game, clock, View.transform.position);
            for (int id = 0; id < guests.Length; id++)
            {
                Trial guest = Room.Player(id);
                if (guest == null || guest == Game || guest.Body.Out)
                {
                    guests[id]?.Hide();
                    continue;
                }
                guests[id] ??= new Runner(parts, transform);
                guests[id].Dress(guest.Outfit,CourseHud.Accent(guest));
                guests[id].Pose(guest, clock, View.transform.position);
            }
        }

        void Capture()
        {
            if (Application.isBatchMode || preview) return;
            Cursor.lockState = Game.Paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Game.Paused;
            ignoreDelta = true;
        }

        void OnApplicationFocus(bool focus)
        {
            if (Game == null || Application.isBatchMode || preview) return;
            if (!focus)
            {
                if (hud.Lesson >= 0 && hud.Lesson < 9) hud.EndGuide(false);
                Game.Pause(true);
                hud.CancelBinding();
            }
            Capture();
        }

        static void Save(Controls controls)
        {
            PlayerPrefs.SetString(SaveKey, controls.Serialize());
            PlayerPrefs.Save();
        }

        internal void BeginCourse(byte profile)
        {
            hud.Title = false;
            Game.Diagnose(profile);
            LaunchProfile = profile;
            RefreshView();
            Capture();
        }

        void Press(string key)
        {
            if (hud.Studio || hud.Lesson >= 9)
            {
                if (hud.Lesson >= 9) hud.GuideInput(key);
                else if (hud.Title || hud.Home || hud.Dressing) hud.StudioInput(key);
                else
                {
                    byte profile = hud.Answer(key);
                    if (profile != 0)
                    {
                        BeginCourse(profile);
                        if (Game.TutorialDone) { Game.Pause(true); hud.Home = true; }
                        else hud.StartGuide();
                    }
                }
                RefreshView();
                Capture();
                return;
            }
            if (Room.Match?.Finished == true)
            {
                if (key == "Mouse1") hud.ResultInput();
                return;
            }
            if (hud.Equipping)
            {
                hud.EquipmentInput(key);
                RefreshView();
                Capture();
                return;
            }
            if (hud.Inspecting)
            {
                hud.InspectInput(key);
                RefreshView();
                Capture();
                return;
            }
            bool wasPaused = Game.Paused;
            if (Game.Paused && hud.RoomInput(key)) return;
            if (hud.Waiting)
            {
                hud.Rebind(key);
                Save(Game.Bindings);
            }
            else if (Game.Paused && key == "Mouse1")
            {
                // A left-click menu binding must not prevent clicks on the settings.
                hud.Click();
                Save(Game.Bindings);
            }
            else if (key == Game.Bindings[Command.Menu])
            {
                if (hud.Lesson >= 0) hud.EndGuide(false);
                else Game.Pause(!Game.Paused);
            }
            else if (!Game.Paused && Game.Body.Out && Game.Match != null)
            {
                if (key == "Mouse1" || key == "Mouse2") Room.Spectate(key == "Mouse1" ? 1 : -1);
            }
            else if (!Game.Paused && Game.Match!=null && Room.CpuCount>0 &&
                key==hud.OrderKey && Game.Match.HasCpuAlly(Game) && Game.Match.Leader(Game)==Game)
                Game.Order = (byte)((Game.Order+1)%3);
            else if (!Game.Paused)
                Game.Keyboard.Press(key, Game.Bindings);
            if (wasPaused != Game.Paused)
            {
                Capture();
                RefreshView();
            }
        }

        public static string KeyName(Key key)
        {
            switch (key)
            {
                case Key.LeftArrow: return "Left";
                case Key.RightArrow: return "Right";
                case Key.UpArrow: return "Up";
                case Key.DownArrow: return "Down";
                case Key.Backspace: return "Back";
                default:
                    string name = key.ToString();
                    return name.StartsWith("Digit") ? "D" + name.Substring(5) : name;
            }
        }

        void ReadButton(ButtonControl button, string key)
        {
            if (button.wasPressedThisFrame) Press(key);
            if (button.wasReleasedThisFrame) Game.Keyboard.Release(key);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (!preview && keyboard != null)
            {
                foreach (var k in keyboard.allKeys)
                {
                    if (!k.wasPressedThisFrame && !k.wasReleasedThisFrame) continue;
                    string name = KeyName(k.keyCode);
                    if (Controls.Supported(name)) ReadButton(k, name);
                }
            }
            var mouse = Mouse.current;
            if (!preview && mouse != null)
            {
                ReadButton(mouse.leftButton, "Mouse1");
                ReadButton(mouse.rightButton, "Mouse2");
                ReadButton(mouse.middleButton, "Mouse3");
                ReadButton(mouse.backButton, "Mouse4");
                ReadButton(mouse.forwardButton, "Mouse5");
                if (!Game.Paused && (!Game.Body.Out || Room.Watching >= 0) && !ignoreDelta)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    double ratio = Game.InScope ? 1 / Game.Tune.ScopeZoom : 1;
                    Game.Player.Look(delta.x * ratio, -delta.y * ratio, Game.Bindings.Sensitivity);
                }
                ignoreDelta = false;
            }
            if (Application.runInBackground != (background || Room.Active))
                Application.runInBackground = background || Room.Active;
            if (Room.Active) Room.Update(Time.unscaledDeltaTime);
            else if (!Game.Paused) Game.Advance(Time.deltaTime);
            if (hud.CheckGuide()) Capture();
            hud.TickImpact(Time.unscaledDeltaTime);
            teamAudio?.Update(Game.Paused);
            sounds?.Tick(Game,hud.Studio && hud.Music);
            bool results = Room.Match?.Finished == true;
            if (lastMatch != Room.Match || showingResults != results)
            {
                lastMatch = Room.Match;
                showingResults = results;
                hud.MatchChanged();
                if (results || Room.Ready) Game.Pause(results);
                if (Room.Ranked && Room.Match == null) { Game.Pause(true); hud.OpenLeague(); }
                Capture();
                RefreshView();
            }
            if (Room.Ready != wasReady)
            {
                wasReady = Room.Ready;
                hud.ConnectionChanged();
                if (Room.Ranked && Room.Match == null) { Game.Pause(true); hud.OpenLeague(); }
                if (!Application.isBatchMode && !Application.isFocused) Game.Pause(true);
                Capture();
                RefreshView();
            }
            if (!Game.Paused || Room.Ready || hud.Studio || display?.Active == true)
            {
                clock += Time.deltaTime;
                RefreshView();
            }
        }

        void LateUpdate()
        {
            if (!hud.Studio) energy.Draw(Game, clock);
        }

        void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && Game != null)
                hud.Draw();
        }

        void OnDestroy()
        {
            sounds?.Dispose();
            teamAudio?.Dispose();
            Room?.Dispose();
            energy?.Dispose();
            Application.runInBackground = background;
            if (parts != null) parts.Dispose();
            if (sky != null) Destroy(sky);
            if (hud != null) hud.Dispose();
            if (!Application.isBatchMode)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
