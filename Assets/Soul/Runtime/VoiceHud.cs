using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        bool voicePanel;
        internal void OpenVoice() => voicePanel = trial.Match != null && !room.Solo;
        static readonly string[] Modes = { "マイク OFF", "V を押して話す", "常時 ON" };
        static readonly Rect VoiceBack = new(810,530,220,45);
        static Rect ModeArea(int i) => new(250+i*265,190,250,48);
        static Rect VoiceAction(int row, int col) => new(426+col*122,330+row*62,112,44);

        void ClickVoice()
        {
            if (VoiceBack.Contains(mouse)) { voicePanel = false; return; }
            for (int i = 0; i < Modes.Length; i++)
                if (ModeArea(i).Contains(mouse))
                {
                    room.MicrophoneMode = (RoomSession.Mic)i;
                    room.VoiceStatus = "";
                    return;
                }
            int row = 0;
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                if (!room.Allies(room.Self,i) || room.Player(i).Cpu) continue;
                if (VoiceAction(row,0).Contains(mouse)) room.Volume[i] = Mathf.Max(0,room.Volume[i]-10);
                if (VoiceAction(row,1).Contains(mouse)) room.Volume[i] = Mathf.Min(100,room.Volume[i]+10);
                if (VoiceAction(row,2).Contains(mouse)) room.Muted[i] = !room.Muted[i];
                if (VoiceAction(row,3).Contains(mouse)) room.Moderate(i,false);
                if (VoiceAction(row,4).Contains(mouse)) room.Moderate(i,true);
                row++;
            }
        }

        void VoicePanel()
        {
            Shade(.78f);
            RectFill(207,96,866,520,Ink,.98f);
            RectFill(207,96,866,5,Mint);
            Text(250,115,580,44,"チーム音声",26);
            Text(658,115,370,44,"味方限定   /   この試合のみ",16,Mint,TextAnchor.MiddleRight);
            for (int i = 0; i < Modes.Length; i++)
                Button(ModeArea(i),Modes[i],(int)room.MicrophoneMode == i,17);
            Text(250,244,780,39,"設定を閉じて復帰すると送信できます。脱落後も利用できます。",15,Muted);
            Text(250,286,780,32,"味方の受信音量       /       ブロックすると双方向の音声を遮断します。",15,Mint);
            int row = 0;
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                if (!room.Allies(room.Self,i) || room.Player(i).Cpu) continue;
                Text(250,330+row*62,171,44,$"P{i+1:00}     {room.Volume[i]} %",18);
                Button(VoiceAction(row,0),"− 10",false,15);
                Button(VoiceAction(row,1),"+ 10",false,15);
                Button(VoiceAction(row,2),room.Muted[i] ? "消音解除" : "ミュート",room.Muted[i],14);
                Button(VoiceAction(row,3),room.Blocked(i) ? "解除" : "ブロック",room.Blocked(i),14);
                Button(VoiceAction(row,4),room.Reported(i) ? "通報済み" : "通報",room.Reported(i),14);
                row++;
            }
            if (row == 0) Text(250,334,780,42,"通話できる味方がいません。マイクの送信は停止します。",16,Muted);
            Text(250,463,780,32,"通報時は試合と双方の席番号をサーバーログに記録します。音声は保存しません。",14,Muted);
            Text(250,513,535,66,room.VoiceStatus,14,Orange);
            Button(VoiceBack,"設定に戻る",true,16);
        }
    }
}
