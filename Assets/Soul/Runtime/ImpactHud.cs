using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        byte seenImpact;
        float timeLeft;
        const float Duration = .23f;

        // Advance once per frame, independent of IMGUI repaints and snapshot frequency.
        internal void TickImpact(float dt)
        {
            timeLeft = Mathf.Max(0,timeLeft-dt);
            if (seenImpact == trial.Impact) return;
            seenImpact = trial.Impact;
            timeLeft = seenImpact == 0 || room.Reconnecting ? 0 : Duration;
        }

        internal static int ImpactColor(ImpactKind kind) =>
            kind == ImpactKind.Elimination ? 0xff5145 : kind == ImpactKind.Guard ? 0x54cbff :
            kind == ImpactKind.Beacon ? Mint : kind == ImpactKind.Structure ? 0xffbf55 : 0xffffff;

        void DrawImpact()
        {
            var kind = (ImpactKind)(seenImpact & 7);
            if (timeLeft <= 0 || kind == ImpactKind.None || trial.Body.Out ||
                (trial.Paused && room.Match?.Finished != true)) return;
            float t = 1 - timeLeft/Duration;
            float gap = 11 + 9*Mathf.Pow(1-t,4);
            float opacity = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1,t));
            bool kill = kind == ImpactKind.Elimination;
            bool guard = kind == ImpactKind.Guard;
            int color = ImpactColor(kind);
            // Keep the centre clear, including at maximum scope zoom.
            for (int i = 0; i < 4; i++)
            {
                float angle = 90*i + (guard ? 0 : 45);
                float length = kill ? 16 : guard ? 8 : 12;
                void Paint()
                {
                    RectFill(640+gap-1.4f,357,length+2.8f,6,0x101425,opacity*.94f);
                    RectFill(640+gap,358.5f,length,3,color,opacity);
                    if (!kill && !guard) return;
                    RectFill(640+gap+length+2,356,6,8,Ink,opacity);
                    RectFill(640+gap+length+3,357,4,6,kill ? Paper : color,opacity);
                }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (previewSurface != null)
                {
                    GL.PushMatrix();
                    var centre = new Vector3(640,360,0);
                    GL.MultMatrix(Matrix4x4.Translate(centre) * Matrix4x4.Rotate(Quaternion.Euler(0,0,angle)) *
                        Matrix4x4.Translate(-centre));
                    Paint();
                    GL.PopMatrix();
                    continue;
                }
#endif
                var prior = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle,new Vector2(640,360));
                Paint();
                GUI.matrix = prior;
            }
        }
    }
}
