using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    sealed partial class Runner
    {
        public void Hide() => root.gameObject.SetActive(false);

        // Only the drawn trail starts at the glove. The simulation still
        // determines the line of fire, impact point and damage.
        public Vector3 HandOrigin(AbilityRun powers, int i, Vector3 fallback)
        {
            if (run!=powers || !root.gameObject.activeSelf) return fallback;
            return wrists[i].TransformPoint(new Vector3(0,-.114f,.016f));
        }

        // Rotate the ribcage about the lumbar spine, independently of the belt.
        void Spine(Vector3 hip, Quaternion belt, Quaternion torso, Quaternion gaze)
        {
            pelvis.SetLocalPositionAndRotation(hip,belt);
            Vector3 lumbar = Vector3.up*.09f;
            chest.SetLocalPositionAndRotation(hip + belt*lumbar - torso*lumbar,torso);
            head.localRotation = Quaternion.Inverse(torso)*gaze;
        }

        void BendArm(int i, Quaternion upper, float curl, float twist)
        {
            arms[i].localRotation = Quaternion.Inverse(chest.localRotation)*upper;
            elbows[i].localRotation = Quaternion.Euler(-curl,0,0);
            wrists[i].localRotation = Quaternion.Euler(5,twist,0);
        }

        public void Display(Vector3 origin, float angle, float time)
        {
            root.SetPositionAndRotation(origin,Quaternion.Euler(0,angle,0));
            root.gameObject.SetActive(true);
            float breath = Mathf.Sin(time*2.3f);
            Spine(new Vector3(-.028f,.931f,-.014f),Quaternion.Euler(0,-6,-3),
                Quaternion.Euler(1.3f+.38f*breath,4,2),Quaternion.Euler(4,-2,-2));
            BendLeg(0,new Vector3(-.111f,Sole,-.053f),-9,0,0);
            BendLeg(1,new Vector3(.141f,Sole,.087f),13,0,0);
            BendArm(0,Quaternion.Euler(10,8,-9),19,13);
            BendArm(1,Quaternion.Euler(9,-12,8),25,-18);
            tail.localRotation = Quaternion.Euler(-60+3*breath,25,4);
        }

        public void Pose(Trial game, float time, Vector3 camera)
        {
            Motor m = game.Player;
            if (run != game.Powers)
            {
                run = game.Powers;
                for (int i=0;i<2;i++) { fired[i] = 0; swing[i] = -1; }
            }
            root.position = Point(m.Position);
            root.rotation = Quaternion.Euler(0,(float)m.Yaw*Mathf.Rad2Deg,0);
            root.gameObject.SetActive((camera-Point(m.Eye)).sqrMagnitude>.25f);
            float stride = (float)m.Stride;
            float blend = Mathf.Clamp01((float)m.Speed/4);
            bool air = !m.Grounded;
            float sprint = m.Running ? blend : 0;
            float cycle = Mathf.Sin(stride)*blend;
            float shift = Mathf.Cos(stride)*blend;
            Vector3 travel = Quaternion.Inverse(root.rotation)*Point(m.Velocity);
            travel.y = 0;
            travel.Normalize();

            float forward = travel.z;
            float hipY = m.Low ? .429f : air ? .819f :
                .935f - blend*(.022f+.048f*cycle*cycle) - .029f*sprint;
            float lean = m.Low ? 59 : air ? 18 : 2+blend*6+10*sprint+.6f*Mathf.Sin(time*2.7f);
            float turn = air ? 7 : cycle*forward*(6+5*sprint);
            Vector3 hip = new(air ? 0 : -.022f*shift,hipY,m.Low ? -.18f : -.017f-.043f*blend);
            Spine(hip,Quaternion.Euler(m.Low ? 19 : 3,-turn*.74f,shift*2.3f),
                Quaternion.Euler(lean,turn,-shift*2.8f),
                Quaternion.Euler(Mathf.Clamp((float)m.Pitch*32,-21,29),turn*.14f,0));
            tail.localRotation = Quaternion.Euler(-62+39*blend+7*Mathf.Sin(time*7),31,4);

            for (int i=0;i<2;i++)
            {
                int s = i*2-1;
                float phase = s*cycle, lift = Mathf.Max(0,s*shift);
                float reach = m.Low ? .17f : .275f+.07f*sprint;
                // Strafe with a wider stance and a shorter lateral step.
                Vector3 step = new(travel.x*.46f,0,forward);
                float trail = Mathf.Max(0,-phase*forward)*sprint;
                float footPitch = lift*((13+24*sprint)*forward-phase*25) + 16*trail;
                Vector3 ankle = new Vector3(s*(m.Low ? .158f : .111f),Sole,0) + step*(phase*reach);
                ankle.z -= .096f*trail;
                ankle.y += lift*(m.Low ? .058f : .118f+.134f*sprint) + .054f*trail;
                if (air)
                {
                    ankle = new Vector3(s*.126f,.25f+s*.078f,s*.254f);
                    footPitch = s<0 ? 39 : 6;
                }
                BendLeg(i,ankle,s*(m.Low ? 16 : 8-5*blend),footPitch,m.Low ? .38f : .05f);

                var h = run.Hands[i];
                if (fired[i] != h.Serial) { fired[i] = h.Serial; swing[i] = time; }
                float action = Mathf.Clamp01(1-(time-swing[i])/.3f);
                bool blade = h.Last==Ability.Blade || h.Last==Ability.Scorpion;
                float aim = run.Zoomed ? 1 : Mathf.Clamp01(action*3);
                float pump = phase*forward;
                float curl = air ? 58 : m.Low ? 74 : 15+23*blend+50*sprint-9*pump;
                float pitch = air ? 31*s+8 : m.Low ? 4+pump*21 : 6+16*blend+6*sprint+pump*(27+14*sprint);
                float outward = air ? 39 : m.Low ? 24 : 10+3*blend;
                var relaxed = Quaternion.Euler(pitch,-s*9,s*outward);
                var attack = Quaternion.Euler(-75+(float)m.Pitch*48-8*Mathf.Sin(action*Mathf.PI),
                    s*(blade ? (action-.54f)*132 : -9),s*8);
                BendArm(i,Quaternion.Slerp(relaxed,attack,aim),Mathf.Lerp(curl,blade ? 24 : 13,aim),-s*(13+aim*38));
            }
        }

        // Analytic two-link IK in runner space. The knee pole controls the
        // direction of flexion. The shin and shoe inherit fixed bone lengths.
        void BendLeg(int i, Vector3 ankle, float toeOut, float pitch, float spread)
        {
            Quaternion belt = pelvis.localRotation;
            Vector3 hip = pelvis.localPosition + belt*thighs[i].localPosition;
            Vector3 axis = ankle-hip;
            float d = Mathf.Clamp(axis.magnitude,Mathf.Abs(Femur-Tibia)+.0001f,Femur+Tibia-.0001f);
            axis.Normalize();
            Vector3 pole = Vector3.forward + Vector3.right*((i*2-1)*spread);
            Vector3 bend = Vector3.ProjectOnPlane(pole,axis).normalized;
            float along = (Femur*Femur - Tibia*Tibia + d*d)/(2*d);
            Vector3 thigh = axis*along + bend*Mathf.Sqrt(Mathf.Max(0,Femur*Femur-along*along));
            Quaternion upper = Quaternion.FromToRotation(Vector3.down,thigh);
            Quaternion lower = Quaternion.FromToRotation(Vector3.down,axis*d-thigh);
            thighs[i].localRotation = Quaternion.Inverse(belt)*upper;
            shins[i].localRotation = Quaternion.Inverse(upper)*lower;
            boots[i].localRotation = Quaternion.Inverse(lower)*Quaternion.Euler(pitch,toeOut,0);
        }
    }
}
