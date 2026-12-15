using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        readonly RoomSession room;
        readonly Camera view;
        bool rooms, relay;
        string entered = "";
        static readonly Rect LocalTab = new(320, 194, 312, 54);
        static readonly Rect RelayTab = new(648, 194, 312, 54);
        static readonly Rect Create = new(320, 305, 640, 54);
        static readonly Rect Join = new(740, 411, 220, 57);
        static readonly Rect Back = new(320, 535, 200, 46);
        static readonly Rect Leave = new(666, 535, 294, 46);

        public void ConnectionChanged()
        {
            CancelBinding();
            Inspecting = false;
            Equipping = false;
            rooms = !room.Ready;
            entered = "";
        }

        public bool RoomInput(string key)
        {
            if (!rooms || key == "Mouse1") return false;
            if (key == "Escape") GoBack();
            else if (!room.Active)
            {
                if (key == "Back" && entered.Length > 0) entered = entered.Substring(0, entered.Length - 1);
                else if (key == "Enter") room.Open(false, relay, entered);
                else if (entered.Length < 12)
                {
                    if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z') entered += key;
                    else if (key.Length == 2 && key[0] == 'D') entered += key[1];
                }
            }
            return true;
        }

        void GoBack()
        {
            if (room.Active && !room.Ready) room.Stop();
            rooms = false;
        }

        void ClickRoom()
        {
            if (Back.Contains(mouse)) GoBack();
            else if (room.Active)
            {
                if (Leave.Contains(mouse)) { room.Stop(); rooms = false; }
            }
            else if (LocalTab.Contains(mouse) || RelayTab.Contains(mouse))
            {
                relay = RelayTab.Contains(mouse);
                entered = "";
                room.Stop();
            }
            else if (Create.Contains(mouse)) room.Open(true, relay);
            else if (Join.Contains(mouse)) room.Open(false, relay, entered);
        }

        void RoomPanel()
        {
            RectFill(-left / scale, -top / scale, Screen.width / scale, Screen.height / scale, 0x061120, .74f);
            RectFill(278, 94, 724, 524, Ink, .98f);
            RectFill(278, 94, 724, 5, Mint);
            Text(320, 118, 540, 51, "マルチプレイ", 29);
            Text(748, 124, 212, 40, "BAY  07   /   ROOM", 14, Mint, TextAnchor.MiddleRight);
            if (!room.Active)
            {
                Button(LocalTab, "ローカル  /  同じ PC", !relay, 18);
                Button(RelayTab, "Relay  /  インターネット", relay, 18);
                Text(320, 251, 640, 44, relay ? "Unity の匿名認証と Relay を使って接続します。" :
                    "同じ PC でゲームをもう一つ起動して参加できます。", 16, Muted);
                Button(Create, "ルームを作成", false, 19);
                Text(320, 367, 610, 38, "参加コードをキーボードで入力   /   半角英数字", 15, Mint);
                RectFill(320, 411, 405, 57, Panel);
                Text(338, 410, 368, 57, entered + "_", 24);
                Button(Join, "参加する", true, 18);
                Text(320, 474, 640, 47, room.Status, 16, Orange);
            }
            else
            {
                string side = room.Host ? "HOST" : "GUEST";
                Text(320, 190, 640, 42, (room.Relay ? "RELAY" : "LOCAL") + "    /    " + side, 19, Mint);
                Text(320, 242, 640, 82, room.Ready ? room.Code : room.Status, 40);
                if (room.Ready)
                {
                    Text(320, 330, 630, 46, $"参加中   {room.Count} / {RoomWire.Capacity} 人     自分   P{room.Self+1:00}", 21);
                    Text(320, 399, 630, 50, room.Host ? "コードを参加者に伝えてください。ホストが退出すると解散します。" :
                        "退出すると一人用コースに戻ります。", 16, Muted);
                    Text(320, 459, 630, 40, $"送信   {room.SentBytes / 1024} KiB      受信   {room.ReceivedBytes / 1024} KiB      更新平均   {room.MeanUpdateMs:F2} ms", 15, Mint);
                }
                Button(Leave, room.Ready ? (room.Host ? "解散して退出" : "退出") : "キャンセル", true, 16);
            }
            Button(Back, "設定に戻る", false, 16);
        }

        void RoomOverlay()
        {
            if (!room.Ready)
            {
                RectFill(32, 143, 256, 32, Ink, .88f);
                Text(48, 143, 224, 32, trial.Bindings.Label(Command.Menu) + "   /   マルチプレイ・設定", 14, Mint);
                return;
            }
            RectFill(409, 30, 462, 51, Ink, .92f);
            string kind = room.Relay ? "RELAY" : "LOCAL";
            Text(421, 30, 438, 51, $"{kind}    {room.Code}     /     P{room.Self+1:00}     /     {room.Count} 人",
                19, Mint, TextAnchor.MiddleCenter);
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                Trial other = room.Player(i);
                if (other == null || other == trial || other.Body.Out) continue;
                Vector3 p = view.WorldToScreenPoint(Parts.Point(other.Player.Eye) + Vector3.up * .48f);
                if (p.z < .1f) continue;
                float x = (p.x - left) / scale, y = (Screen.height - p.y - top) / scale;
                if (y < 98 || y > 593 || x < 40 || x > 1240) continue;
                RectFill(x - 34, y - 13, 68, 26, Ink, .87f);
                Text(x - 34, y - 13, 68, 26, $"P{i+1:00}", 15, Mint, TextAnchor.MiddleCenter);
            }
        }
    }
}
