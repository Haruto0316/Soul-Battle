using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        internal int Lesson { get; private set; } = -1;
        int originalLayout;
        double yaw, pitch;
        static readonly Rect ContinueGuide = new(544,475,344,57);
        static readonly Rect QuitGuide = new(392,475,140,57);
        static readonly string[] Lessons = {
            "マウスで周りを見よう", "少し歩こう", "走ってみよう", "ジャンプしよう",
            "しゃがんでみよう", "右手の装備を選ぼう", "マシンガンに切り替えよう",
            "マシンガンを撃とう", "弾を補充しよう", "魂を使い切ると脱落", "味方を見分けよう", "チームで得点を競おう"
        };

        internal void StartGuide()
        {
            if (room.Active || trial.Profile.Code == 0 || Lesson >= 0) return;
            Home = false;
            originalLayout = trial.Powers.Layout;
            trial.Equip(Loadout.Initial);
            yaw = trial.Player.Yaw;
            pitch = trial.Player.Pitch;
            Lesson = 0;
        }

        internal void EndGuide(bool completed)
        {
            if (Lesson < 0) return;
            trial.Equip(originalLayout);
            trial.Pause(true);
            Lesson = -1;
            if (completed)
            {
                trial.TutorialDone = true;
                SaveLook();
                Home = true;
            }
        }

        internal void GuideInput(string key)
        {
            UpdateLayout();
            bool click = key == "Mouse1";
            if (key == "Escape" || click && QuitGuide.Contains(mouse)) EndGuide(false);
            else if (key == "Enter" || click && ContinueGuide.Contains(mouse))
            {
                if (Lesson == Lessons.Length-1) EndGuide(true);
                else Lesson++;
            }
        }

        internal bool CheckGuide()
        {
            if (Lesson < 0 || Lesson >= 9 || trial.Paused) return false;
            var m = trial.Player;
            var powers = trial.Powers;
            var gun = powers.Slots[4];
            if (trial.Body.Out) { trial.Reset(); Lesson = 0; return false; }
            switch (Lesson)
            {
                case 0: if (System.Math.Abs(m.Yaw-yaw)+System.Math.Abs(m.Pitch-pitch) > .08) Lesson++; break;
                case 1: if (m.Speed > .5) Lesson++; break;
                case 2: if (m.Running && m.Speed > .5) Lesson++; break;
                case 3: if (!m.Grounded && m.Velocity.Y > 0) Lesson++; break;
                case 4: if (m.Low) Lesson++; break;
                case 5: if (powers.Focus == 1) Lesson++; break;
                case 6: if (powers.Focus != 1) Lesson = 5; else if (powers.Selected(1) == gun) Lesson++; break;
                case 7:
                case 8:
                    if (powers.Focus != 1 || powers.Selected(1) != gun) Lesson = 5;
                    else if (gun.Reloading)
                    {
                        Lesson = 9;
                        trial.Pause(true);
                        return true;
                    }
                    else Lesson = gun.Amount < gun.Def.Capacity ? 8 : 7;
                    break;
            }
            return false;
        }

        void GuidePanel()
        {
            if (Lesson >= 9)
            {
                Shade(.63f);
                RectFill(340,152,600,425,Ink,.985f);
                RectFill(340,152,600,5,Mint);
                Text(392,193,488,34,$"TRAINING     /     {Lesson+1}   OF   12",16,Mint);
                Text(392,234,516,57,Lessons[Lesson],31);
                if (Lesson == 9)
                {
                    Text(392,308,490,43,$"SOUL     {trial.Body.Remaining}  /  {trial.Profile.Maximum}",24,Mint);
                    Text(392,361,500,66,"能力を使うと魂を消費します。試合中は自然回復しません。\n被弾でも減るので、攻撃用の魂を残しておこう。",16);
                }
                else if (Lesson == 10)
                {
                    RectFill(392,314,120,38,Panel);
                    Text(392,314,120,38,"A    P03",18,Mint,TextAnchor.MiddleCenter);
                    Text(392,361,500,66,"頭上にチーム名と番号が出るのが味方です。\n左上には味方の残りの魂量も表示されます。",16);
                }
                else
                {
                    Text(392,308,500,43,"撃破  +1 pt      生存  1 人につき +2 pt",21,Mint);
                    Text(392,361,500,66,"制限時間は 5 分。最後の 1 チームになると早期終了。\n終了時に合計ポイントが一番高いチームが勝利します。",16);
                }
                Button(QuitGuide,"中断",false,16);
                Button(ContinueGuide,Lesson == 11 ? "受講を完了してホームへ" : "次へ    /    Enter",true,17);
                return;
            }
            var c = trial.Bindings;
            string hint = Lesson switch
            {
                0 => "マウスを左右か上下に動かす",
                1 => $"{c.Label(Command.Forward)}   {c.Label(Command.Left)}   {c.Label(Command.Back)}   {c.Label(Command.Right)}  で移動",
                2 => $"移動中に {c.Label(Command.Dash)} を" + (c.ToggleDash ? "押す" : "長押し"),
                3 => $"立った状態で {c.Label(Command.Jump)} を押す",
                4 => $"{c.Label(Command.Crouch)} を" + (c.ToggleCrouch ? "押す" : "長押し"),
                5 => $"{c.Label(Command.Hand)} で選択する手を左から右に変更",
                6 => $"{c.Label(Command.Slot2)} で右手の 2 番を選択",
                7 => $"{c.Label(Command.UseRight)} で射撃。長押しで連射",
                _ => $"{c.Label(Command.Reload)} でリロード"
            };
            RectFill(350,37,580,128,Ink,.96f);
            RectFill(350,37,5,128,Mint);
            Text(376,48,264,28,$"TRAINING    /    {Lesson+1:D2}   OF   12",14,Mint);
            Text(623,48,280,28,$"練習用装備    /    {c.Label(Command.Menu)} で中断",14,Muted,TextAnchor.MiddleRight);
            Text(376,76,526,41,Lessons[Lesson],23);
            Text(376,116,526,34,hint,17);
            for (int i=0; i<12; i++) RectFill(356+i*48,162,45,3,i<=Lesson ? Mint : Panel);
        }
    }
}
