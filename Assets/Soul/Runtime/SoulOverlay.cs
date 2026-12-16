using System;
using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        internal static bool Visible(Trial observer, Trial subject)
        {
            if (observer.Body.Out || subject.Body.Out) return false;
            Motor m = observer.Player;
            V eye = observer.ViewOrigin, right = V.Right.Turn(m.Yaw), forward = m.Sight;
            V up = forward.Cross(right);
            double slope = Math.Tan(observer.ViewAngle * Motor.Radians * .5);
            // Sample three points on the virtual body in the other camera's frustum.
            for (int i = 1; i <= 3; i++)
            {
                V ray = subject.Player.Position + V.Up * (subject.Player.Height * i * .30) - eye;
                double depth = ray.Dot(forward);
                if (depth < .04 || Math.Abs(ray.Dot(up)) > depth * slope ||
                    Math.Abs(ray.Dot(right)) > depth * slope * observer.Aspect) continue;
                if (observer.InScope)
                {
                    double radius = 2 * Trial.LensRadius * Math.Min(1, observer.Aspect) * depth * slope;
                    if (ray.Dot(right)*ray.Dot(right) + ray.Dot(up)*ray.Dot(up) > radius*radius) continue;
                }
                bool clear = true;
                foreach (Block block in observer.Player.Solids)
                    if (block.CameraFraction(eye, ray) < 1) { clear = false; break; }
                if (clear) return true;
            }
            return false;
        }

        void SoulOverlay()
        {
            VirtualBody b = trial.Body;
            RectFill(32, 518, 226, 88, Ink, .92f);
            Text(48, 521, 76, 33, "SOUL", 14, Mint);
            Text(113, 521, 129, 33, $"{b.Remaining} / {b.Profile.Maximum}", 16, Paper, TextAnchor.MiddleRight);
            RectFill(48, 558, 194, 6, Panel);
            RectFill(48, 558, 194f * b.Remaining / b.Profile.Maximum, 6, Mint);
            for (int i = 0; i < 3; i++)
            {
                float fraction = (float)b.Integrity((Module)i) / b.Rules.Durability((Module)i);
                Text(48 + i*67, 566, 70, 27, PartsLabel[i], 12, fraction == 0 ? Orange : Muted);
                RectFill(48 + i*67, 592, 60, 3, Panel);
                RectFill(48 + i*67, 592, 60*fraction, 3, fraction < 1 ? Orange : Mint);
            }
            if (b.Out)
            {
                RectFill(402, 310, 476, 100, Ink, .97f);
                Text(414, 319, 452, 44, "魂が尽きました", 25, Orange, TextAnchor.MiddleCenter);
                Text(414, 363, 452, 34, trial.Bindings.Label(Command.Menu) + "   /   最初から走る", 16, Paper, TextAnchor.MiddleCenter);
                return;
            }
            if (b.Profile.Ability == Passive.Map) MiniMap();
            if (b.Profile.Ability != Passive.Awareness || !room.Ready) return;
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                var other = room.Player(i);
                if (other == null || other == trial || !Visible(other, trial)) continue;
                RectFill(538, 98, 204, 40, Ink, .94f);
                Text(538, 98, 204, 40, "視線を感知", 18, Orange, TextAnchor.MiddleCenter);
                break;
            }
        }

        void MiniMap()
        {
            RectFill(1100, 102, 148, 215, Ink, .94f);
            Text(1114, 105, 120, 29, "マップ認識", 14, Mint, TextAnchor.MiddleCenter);
            foreach (Block block in Course.Solids)
                RectFill(1174 + (float)block.Min.X*3, 274 - (float)block.Max.Z*3,
                    (float)block.Size.X*3, (float)block.Size.Z*3, block.Max.Y <= 0 ? Panel : 0x57738c);
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                Trial other = room.Player(i);
                if (other != null && other != trial && !other.Body.Out) Marker(other, Orange);
            }
            Marker(trial, Mint);
        }

        static void Marker(Trial player, int color)
        {
            V p = player.Player.Position;
            RectFill(1171 + (float)p.X*3, 271 - (float)p.Z*3, 6, 6, color);
        }
    }
}
