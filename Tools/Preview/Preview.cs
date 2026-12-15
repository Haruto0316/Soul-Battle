using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Soul;

namespace Preview
{
    sealed class Viewer : Window
    {
        readonly Scene scene = new Scene();
        readonly Trial trial;
        readonly TextBlock mission, time, speed, tip, help;
        readonly Canvas hud = new Canvas { Width = 1280, Height = 720 };
        readonly Grid menu = new Grid { Background = Brush("#DE081525"), Visibility = Visibility.Collapsed };
        readonly Stopwatch watch = new Stopwatch();
        readonly string profile;
        const string Ink = "#ED102238", Mint = "#64F6E3", Orange = "#FF7336", White = "#F8FCFF";
        static readonly Command[] actions = { Command.Jump, Command.Crouch, Command.Dash, Command.Menu };
        static readonly string[] prompts = { "バーを跳び越える", "低い通路をくぐる", "ゲートを駆け抜ける", "走行完了" };
        int editing = -1;

        [DllImport("user32.dll")]
        static extern bool SetCursorPos(int x, int y);

        [StructLayout(LayoutKind.Sequential)]
        struct CursorPoint { public int X, Y; }
        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out CursorPoint point);

        public Viewer(bool verify)
        {
            if (!verify) profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SoulCourse", "preview.txt");
            Title = "Soul  |  BAY 07   •   Windows 操作テスト";
            Width = 1296; Height = 759; MinWidth = 800; MinHeight = 510;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Yu Gothic UI");
            Content = scene;
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Movement")))
            using (var powers = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Abilities")))
                trial = new Trial(new Tuning(reader.ReadToEnd(), powers.ReadToEnd()), Controls.Parse(!verify && File.Exists(profile) ? File.ReadAllText(profile) : ""));
            scene.Children.Add(new Viewbox { Child = hud, IsHitTestVisible = false });
            scene.Children.Add(menu);

            Label("", 32, 30, 330, 108, 1, White, Ink);
            Label("", 32, 30, 5, 108, 1, White, Orange);
            Label("BAY   07      /      MOVEMENT", 56, 39, 250, 24, 14, Mint);
            mission = Label("", 55, 66, 300, 37, 23, White);
            Label("", 55, 115, 284, 4, 1, White, "#50667D");
            progress = Label("", 55, 115, 90, 4, 1, White, Orange);
            Label("    TIME", 1016, 30, 232, 65, 14, Mint, Ink);
            time = Label("", 1100, 30, 145, 65, 27, White);
            Label("", 632, 359, 16, 2, 1, White, White);
            Label("", 639, 352, 2, 16, 1, White, White);
            speed = Label("", 32, 622, 226, 66, 18, Mint, Ink, true);
            tip = Label("", 462, 622, 356, 66, 19, White, Ink, true);
            Label("", 462, 622, 5, 66, 1, White, Orange);
            help = Label("", 966, 622, 282, 66, 15, White, Ink, true);

            PreviewKeyDown += (o, e) =>
            {
                if (e.SystemKey == Key.F4) return;
                if (!e.IsRepeat) Down(KeyName(e));
                e.Handled = true;
            };
            PreviewKeyUp += (o, e) => trial.Keyboard.Release(KeyName(e));
            PreviewMouseDown += (o, e) =>
            {
                if (!trial.Paused || editing >= 0) { Down(MouseName(e.ChangedButton)); e.Handled = true; }
            };
            PreviewMouseUp += (o, e) => trial.Keyboard.Release(MouseName(e.ChangedButton));
            Deactivated += (o, e) => Pause(true);
            Loaded += (o, e) =>
            {
                CenterPointer();
                watch.Start();
                CompositionTarget.Rendering += Render;
            };
            Closed += (o, e) => CompositionTarget.Rendering -= Render;
        }

        readonly TextBlock progress;
        static string KeyName(KeyEventArgs e)
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k == Key.Return) return "Enter";
            if (k == Key.Prior) return "PageUp";
            if (k == Key.Next) return "PageDown";
            return k.ToString();
        }

        static string MouseName(MouseButton button)
        {
            return button == MouseButton.Left ? "Mouse1" : button == MouseButton.Right ? "Mouse2" :
                button == MouseButton.Middle ? "Mouse3" : button == MouseButton.XButton1 ? "Mouse4" : "Mouse5";
        }

        static Brush Brush(string code) { return (Brush)new BrushConverter().ConvertFromString(code); }

        TextBlock Label(string text, double x, double y, double w, double h, int size, string fg,
            string bg = "Transparent", bool center = false)
        {
            var label = new TextBlock { Text = text, Width = w, Height = h, FontSize = size,
                FontWeight = FontWeights.Bold, Foreground = Brush(fg), Background = Brush(bg),
                TextAlignment = center ? TextAlignment.Center : TextAlignment.Left,
                Padding = new Thickness(0, Math.Max(0, (h - size * 1.4) / 2), 0, 0) };
            Canvas.SetLeft(label, x); Canvas.SetTop(label, y);
            hud.Children.Add(label);
            return label;
        }

        void Down(string key)
        {
            if (!Controls.Supported(key)) return;
            if (editing >= 0)
            {
                if (key != "Escape" || editing == (int)Command.Menu) trial.Bindings.Bind((Command)editing, key);
                editing = -1;
                Save();
                Settings();
            }
            else if (key == trial.Bindings[Command.Menu]) Pause(!trial.Paused);
            else if (!trial.Paused) trial.Keyboard.Press(key, trial.Bindings);
        }

        void Save()
        {
            if (profile == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            File.WriteAllText(profile, trial.Bindings.Serialize());
        }

        void Pause(bool pause)
        {
            trial.Pause(pause);
            menu.Visibility = pause ? Visibility.Visible : Visibility.Collapsed;
            editing = -1;
            if (pause) Settings();
            else CenterPointer();
        }

        void Settings()
        {
            menu.Children.Clear();
            var panel = new StackPanel { Width = 760, Background = Brush(Ink), Margin = new Thickness(32) };
            var c = trial.Bindings;
            panel.Children.Add(new TextBlock { Text = editing < 0 ? "操作設定     /     BAY  07" : "キーを入力してください",
                Foreground = Brush(Mint), FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(18) });
            var keys = new WrapPanel();
            for (int i = 0; i < 8; i++)
            {
                int index = i;
                keys.Children.Add(Button(Controls.Labels[i] + "     " + (editing == i ? "…" : c.Label((Command)i)),
                    () => { editing = index; Settings(); }, 366));
            }
            panel.Children.Add(keys);
            var modes = new WrapPanel();
            modes.Children.Add(Button("ダッシュ    " + (c.ToggleDash ? "切替" : "長押し"),
                () => { c.ToggleDash = !c.ToggleDash; Save(); Settings(); }, 223));
            modes.Children.Add(Button("しゃがみ    " + (c.ToggleCrouch ? "切替" : "長押し"),
                () => { c.ToggleCrouch = !c.ToggleCrouch; Save(); Settings(); }, 223));
            modes.Children.Add(Button("感度 −   " + (c.Sensitivity * .1).ToString("0.0"),
                () => { c.Sensitivity = Math.Max(1, c.Sensitivity - 1); Save(); Settings(); }, 153));
            modes.Children.Add(Button("＋", () => { c.Sensitivity = Math.Min(30, c.Sensitivity + 1); Save(); Settings(); }, 85));
            panel.Children.Add(modes);
            var actionsRow = new WrapPanel { Margin = new Thickness(0, 24, 0, 10) };
            actionsRow.Children.Add(Button("終了", Close, 150));
            actionsRow.Children.Add(Button("初期設定に戻す", () => { trial.Bindings = new Controls(); Save(); Settings(); }, 184));
            actionsRow.Children.Add(Button("最初から走る", () => { trial.Reset(); Pause(false); }, 190));
            actionsRow.Children.Add(Button("再開", () => Pause(false), 173));
            panel.Children.Add(actionsRow);
            menu.Children.Add(new Viewbox { Child = panel, StretchDirection = StretchDirection.DownOnly });
        }

        static Button Button(string caption, Action action, int width)
        {
            var button = new Button { Content = caption, Width = width, Height = 45, Margin = new Thickness(6),
                Background = Brush("#28425E"), Foreground = Brush(White), BorderThickness = new Thickness(0),
                FontSize = 16, FontWeight = FontWeights.Bold, Focusable = false };
            button.Click += (o, e) => action();
            return button;
        }

        void CenterPointer()
        {
            if (!IsActive || trial.Paused) return;
            Point center = scene.PointToScreen(new Point(scene.ActualWidth / 2, scene.ActualHeight / 2));
            SetCursorPos((int)Math.Round(center.X), (int)Math.Round(center.Y));
        }

        void Render(object sender, EventArgs args)
        {
            double seconds = watch.Elapsed.TotalSeconds;
            watch.Restart();
            Cursor = trial.Paused ? Cursors.Arrow : Cursors.None;
            if (!IsActive || trial.Paused) return;
            // Compare in physical pixels so fractional display scaling cannot rotate an idle camera.
            Point center = scene.PointToScreen(new Point(scene.ActualWidth / 2, scene.ActualHeight / 2));
            CursorPoint pointer;
            if (GetCursorPos(out pointer))
                trial.Player.Look(pointer.X - Math.Round(center.X), pointer.Y - Math.Round(center.Y),
                    trial.Bindings.Sensitivity);
            CenterPointer();
            trial.Advance(seconds);
            Display();
        }

        void Display()
        {
            scene.Show(trial.Player);
            int stage = trial.Stage;
            Controls c = trial.Bindings;
            mission.Text = (trial.Complete ? "OK" : "0" + (stage + 1)) + "   " + prompts[stage];
            progress.Width = trial.Complete ? 284 : 90 + stage * 96;
            time.Text = TimeSpan.FromSeconds(trial.Time).ToString(@"mm\:ss\.ff");
            Motor p = trial.Player;
            string state = p.Low ? "LOW" : !p.Grounded ? "AIR" : p.Speed < .1 ? "IDLE" : p.Running ? "DASH" : "WALK";
            speed.Text = state + "      " + p.Speed.ToString("0.0") + "  m/s";
            tip.Text = "[ " + c.Label(actions[stage]) + " ]     " + new[] { "ジャンプ", "しゃがみ", "ダッシュ", "再挑戦・設定" }[stage];
            help.Text = c.Label(Command.Forward) + " " + c.Label(Command.Left) + " " +
                c.Label(Command.Back) + " " + c.Label(Command.Right) + "    移動     /     " + c.Label(Command.Menu) + "    設定";
        }

        void Snapshot(string path)
        {
            const int w = 1280, h = 720;
            scene.Measure(new Size(w, h));
            scene.Arrange(new Rect(0, 0, w, h));
            Display();
            scene.UpdateLayout();
            var image = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            image.Render(scene);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(path)) encoder.Save(stream);
        }

        void Run(int frames)
        {
            for (int i = 0; i < frames; i++) trial.Advance(Motor.Step);
        }

        int Verify(string directory)
        {
            Snapshot(Path.Combine(directory, "trial.png"));
            Down("W"); Down("LeftShift"); Run(88);
            trial.Keyboard.Release("LeftShift");
            Down("Space"); Run(48);
            if (trial.Stage != 1 || trial.Player.Grounded) return 1;
            Snapshot(Path.Combine(directory, "jump.png"));
            Run(212);
            Down("LeftCtrl"); Run(125);
            if (trial.Stage != 2 || !trial.Player.Low) return 2;
            Snapshot(Path.Combine(directory, "tunnel.png"));
            trial.Keyboard.Release("LeftCtrl"); Run(135);
            Down("LeftShift"); Run(154);
            if (!trial.Complete) return 3;
            Snapshot(Path.Combine(directory, "finish.png"));
            Down("Escape");
            if (!trial.Paused) return 4;
            Snapshot(Path.Combine(directory, "settings.png"));
            var panel = (StackPanel)((Viewbox)menu.Children[0]).Child;
            var keys = (WrapPanel)panel.Children[1];
            ((Button)keys.Children[0]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if (editing != 0) return 5;
            Down("Escape");
            if (editing >= 0 || trial.Bindings[Command.Forward] != "W") return 6;
            trial.Reset();
            return trial.Time == 0 && trial.Stage == 0 && !trial.Paused ? 0 : 7;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            var app = new Application();
            bool verify = args.Length == 2 && args[0] == "--verify";
            var viewer = new Viewer(verify);
            return verify ? viewer.Verify(args[1]) : app.Run(viewer);
        }
    }
}
