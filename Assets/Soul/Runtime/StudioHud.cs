using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        internal const string LookKey = "soul.outfit.v1", TrainingKey = "soul.tutorial.v1";
        internal bool Title, Home, Dressing, CloseUp;
        internal int OutfitDraft;
        internal float Rotation;
        internal bool Studio => trial.Profile.Code == 0 || Home || Dressing;
        internal bool Music = PlayerPrefs.GetInt("soul.music",1) != 0;
        static readonly Rect HomeButton = new(226,64,150,42), LookButton = new(614,546,188,40),
            GuideButton = new(814,546,240,40), StartGame = new(96,481,416,66),
            CancelLook = new(88,584,172,55), SaveStyle = new(272,584,312,55);
        static readonly string[] Categories = { "体型", "髪型", "髪色", "顔", "衣装", "衣装色" };
        static readonly string[][] Options = {
            new[] { "ライト", "アスリート" }, new[] { "ショート", "ボブ", "ポニーテール" }, null,
            new[] { "アクア", "アンバー", "メガネ" }, new[] { "ジャケット", "ベスト", "ロングコート" }, null
        };
        static readonly string[] HomeItems = { "練習コース", "練習  2 対 2", "マルチプレイ", "能力装備", "外見変更", "チュートリアル", "操作設定" };
        static readonly Rect RankMode = new(342,342,234,61);
        static readonly Rect CpuRace = new(342,198,234,61), FullPractice = new(260,270,152,61), CasualMode = new(424,270,152,61);
        static Rect Mode(int i) => i < 3 ? new Rect(96,198+72*i,i==1 ? 152 : 234,61) :
            new Rect(96+(i-3)%2*246,430+(i-3)/2*63,234,51);
        static Rect TurnButton(int i) => new(754+i*130,655,120,43);
        static Rect Arrow(int row,int i) => new(231+304*i,172+65*row,49,47);
        static Rect Swatch(int row,int i) => new(231+60*i,172+65*row,49,47);

        internal void LoadLook()
        {
            int look = PlayerPrefs.GetInt(LookKey);
            trial.Outfit = Costume.Valid(look) ? look : 0;
            trial.TutorialDone = PlayerPrefs.GetInt(TrainingKey) == 1;
        }

        void SaveLook()
        {
            PlayerPrefs.SetInt(LookKey,trial.Outfit);
            PlayerPrefs.SetInt(TrainingKey,trial.TutorialDone ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal void OpenLook()
        {
            if (room.Active) return;
            Home = false;
            Dressing = true;
            CloseUp = false;
            Rotation = 12;
            OutfitDraft = trial.Outfit;
        }

        internal void StudioInput(string key)
        {
            UpdateLayout();
            bool click = key == "Mouse1";
            if (Title)
            {
                if (key == "Enter" || click && StartGame.Contains(mouse)) Title = false;
                if (click && new Rect(96,564,160,44).Contains(mouse)) Quit();
                return;
            }
            if (Home)
            {
                if (key == "Escape") { Home = false; trial.Pause(false); return; }
                if (!click) return;
                if (new Rect(96,584,229,47).Contains(mouse))
                {
                    Music = !Music;
                    PlayerPrefs.SetInt("soul.music",Music ? 1 : 0);
                    PlayerPrefs.Save();
                }
                if (new Rect(342,584,234,47).Contains(mouse)) Quit();
                if (CpuRace.Contains(mouse)) { Home = false; room.Race(); return; }
                if (FullPractice.Contains(mouse)) { Home = false; room.PracticeCity(true); return; }
                if (CasualMode.Contains(mouse)) { Home = false; room.PracticeCity(true,true); return; }
                if (RankMode.Contains(mouse)) { Home = false; OpenRankMenu(); return; }
                for (int i=0; i<HomeItems.Length; i++)
                {
                    if (!Mode(i).Contains(mouse)) continue;
                    Home = false;
                    switch (i)
                    {
                        case 0: trial.Pause(false); break;
                        case 1: room.PracticeCity(); break;
                        case 2: rankMenu = false; rooms = true; break;
                        case 3: OpenEquipment(); break;
                        case 4: OpenLook(); break;
                        case 5: StartGuide(); break;
                    }
                    return;
                }
                return;
            }
            if (key == "Escape" || click && CancelLook.Contains(mouse)) { Dressing = false; Home = true; return; }
            if (key == "Enter" || click && SaveStyle.Contains(mouse))
            {
                trial.Outfit = OutfitDraft;
                SaveLook();
                Dressing = false;
                Home = true;
                return;
            }
            if (key == "Left" || click && TurnButton(0).Contains(mouse)) Rotation -= 45;
            if (key == "Right" || click && TurnButton(2).Contains(mouse)) Rotation += 45;
            if (key == "Space" || click && TurnButton(1).Contains(mouse)) CloseUp = !CloseUp;
            if (!click) return;
            for (int row=0; row<6; row++)
            {
                if (Options[row] == null)
                {
                    for (int i=0; i<6; i++)
                        if (Swatch(row,i).Contains(mouse)) OutfitDraft = Costume.Set(OutfitDraft,row,i);
                }
                else for (int i=0; i<2; i++)
                    if (Arrow(row,i).Contains(mouse)) OutfitDraft = Costume.Cycle(OutfitDraft,row,2*i-1);
            }
        }

        void LobbyPanel()
        {
            RectFill(-left/scale,-top/scale,644+left/scale,Screen.height/scale,Ink,.975f);
            RectFill(642,-top/scale,4,Screen.height/scale,Mint);
            if (Title)
            {
                Text(96,126,442,36,"B A Y    0 7     /     T I D E   S Q U A R E",18,Mint);
                Text(85,155,550,150,"SOUL",118);
                RectFill(96,312,79,8,Orange);
                Text(97,353,462,50,"チーム対戦アクション",28);
                Text(97,406,479,36,"魂適性を診断して、出撃の準備を始めよう。",16,Muted);
                Button(StartGame,"スタート       /       ENTER",true,22);
                Button(new Rect(96,564,160,44),"終了",false,16);
                Text(96,647,471,29,"DEVELOPMENT BUILD     /     08",14,Muted);
                return;
            }
            if (Home)
            {
                Text(96,64,441,31,"BAY   07      /      HOME",16,Mint);
                Text(95,100,350,62,"ホーム",37);
                Text(312,107,264,49,$"{trial.Profile.Maximum}   SOUL",24,Mint,TextAnchor.MiddleRight);
                for (int i=0; i<HomeItems.Length; i++) Button(Mode(i),HomeItems[i],false,i==1 ? 16 : 17);
                Button(CpuRace,"CPU と走る    /    12 人",false,16);
                Button(FullPractice,"練習  12 人",false,16);
                Button(CasualMode,"カジュアル  12 人",true,15);
                Button(RankMode,"ランク戦・アカウント",true,17);
                Button(new Rect(96,584,229,47),Music ? "BGM    ON" : "BGM    OFF",false,16);
                Button(new Rect(342,584,234,47),"ゲームを終了",false,16);
                Text(96,644,506,28,$"12 人戦は CPU で空席を補充できます。市街地では {OrderKey} で指示。",14,Muted);
                return;
            }
            Text(88,54,488,32,"BAY   07      /      STYLE",16,Mint);
            Text(87,89,334,55,"外見変更",35);
            Text(392,94,192,47,$"No.   {OutfitDraft+1:D4}",19,Mint,TextAnchor.MiddleRight);
            for (int row=0; row<6; row++)
            {
                int selected = Costume.Get(OutfitDraft,row);
                Text(88,172+65*row,140,47,Categories[row],19);
                if (Options[row] != null)
                {
                    Button(Arrow(row,0),"＜",false,21);
                    Button(Arrow(row,1),"＞",false,21);
                    Text(282,172+65*row,251,47,Options[row][selected],19,Paper,TextAnchor.MiddleCenter);
                    continue;
                }
                for (int i=0;i<6;i++)
                {
                    var box = Swatch(row,i);
                    RectFill(box.x,box.y,49,47,selected == i ? Mint : box.Contains(mouse) ? Paper : Panel);
                    RectFill(box.x+4,box.y+4,41,39,(row == 2 ? Runner.Hair : Runner.Fabric)[i]);
                }
            }
            Button(CancelLook,"キャンセル",false,16);
            Button(SaveStyle,"保存してホームへ",true,18);
            Button(TurnButton(0),"左へ回転",false,16);
            Button(TurnButton(1),CloseUp ? "全身" : "顔を拡大",true,16);
            Button(TurnButton(2),"右へ回転",false,16);
            Text(88,648,508,32,"外見を変更しても性能と当たり判定は変わりません。",15,Muted);
        }
    }
}
