using System.Collections.Generic;
using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // One dynamic mesh for all energy ribbons, shields, targets and placed walls.
    sealed class EnergyView
    {
        sealed class Flash
        {
            public AbilityRun Run;
            public byte Serial;
            public float Start = -10;
            public Vector3 Origin, End, Axis;
        }

        readonly Flash[] flashes = new Flash[RoomWire.Capacity * 2];
        readonly Mesh mesh = new Mesh { name = "Soul energy" };
        readonly Material material = new Material(Resources.Load<Shader>("Energy"));
        readonly List<Vector3> vertices = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();
        readonly Camera camera;
        readonly AudioSource sound;
        readonly AudioClip[] tones = new AudioClip[7];

        readonly Runner player;
        readonly Runner[] guests;

        public EnergyView(Transform root, Camera view, AbilityBook book, Runner player, Runner[] guests)
        {
            this.player = player;
            this.guests = guests;
            camera = view;
            var go = new GameObject("Soul energy");
            go.transform.SetParent(root, false);
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < flashes.Length; i++) flashes[i] = new Flash();
            if (Application.isBatchMode) return;
            sound = go.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            for (int i = 0; i < tones.Length; i++)
            {
                var def = book[(Ability)i];
                const int rate = 24000;
                float[] samples = new float[(int)(rate * Mathf.Min(.32f, (float)def.Duration))];
                for (int j = 0; j < samples.Length; j++)
                {
                    float t = (float)j / rate, phase = def.Tone * 2 * Mathf.PI * t * (1 - t);
                    samples[j] = (Mathf.Sin(phase) + .25f * Mathf.Sin(phase * 2.01f)) *
                        Mathf.Min(1, t * 250) * Mathf.Pow(1 - (float)j / samples.Length, 3);
                }
                tones[i] = AudioClip.Create(def.Animation, samples.Length, 1, rate, false);
                tones[i].SetData(samples, 0);
            }
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
            foreach (var tone in tones) if (tone != null) Object.Destroy(tone);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color, byte alpha)
        {
            var tint = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, alpha);
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int i = 0; i < 4; i++) colors.Add(tint);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        void Line(Vector3 a, Vector3 b, float width, int color, byte alpha = 245)
        {
            Vector3 s = Vector3.Cross(b-a, camera.transform.position-a).normalized * width * .5f;
            Face(a-s, b-s, b+s, a+s, color, alpha);
        }

        void Ring(Vector3 p, Vector3 u, Vector3 v, float width, int color, float from = 0, float arc = 360, int steps = 28, byte alpha = 245)
        {
            Vector3 last = default;
            for (int i = 0; i <= steps; i++)
            {
                float angle = (from + i * arc / steps) * Mathf.Deg2Rad;
                Vector3 next = p + u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                if (i > 0) Line(last, next, width, color,alpha);
                last = next;
            }
        }

        void Beacon(Vector3 p, float time)
        {
            Vector3 x = camera.transform.right, y = camera.transform.up;
            float a = time * 62;
            Ring(p, x*.52f, y*.52f, .052f, Ink);
            for (int i = 0; i < 3; i++)
                Ring(p, x*.52f, y*.52f, .033f, Cyan, a+120*i, 93, 10);
            float r = .23f + .025f * Mathf.Sin(4*time);
            Face(p+x*r, p+y*r, p-x*r, p-y*r, Orange, 210);
            Ring(p, x*r, y*r, .033f, Snow, 0, 360, 4);
            Ring(p, x*.12f, y*.12f, .032f, Snow, -a, 360, 4);
            Ring(new Vector3(p.x, .035f, p.z), Vector3.right*.4f, Vector3.forward*.4f, .035f, Cyan);
        }

        void Barrier(Block b, int color)
        {
            Vector3 center = Point(b.Center), y = Vector3.up*1.2f;
            Vector3 x = (b.Size.X > 1 ? Vector3.right : Vector3.forward)*1.5f;
            Face(center-x-y, center+x-y, center+x+y, center-x+y, color, 87);
            for (int i = -3; i <= 3; i++)
            {
                Vector3 p = center + x*i/3;
                Line(p-y, p+y, Mathf.Abs(i)==3 ? .075f : .018f, color);
            }
            for (int i = -2; i <= 2; i++)
            {
                Vector3 p = center + y*i/2;
                Line(p-x, p+x, Mathf.Abs(i)==2 ? .075f : .018f, Cyan);
            }
        }

        // Keep the flash at the struck surface as the player turns. Scale within a
        // narrow visual angle so distant hits remain legible and scoped hits stay small.
        const float HitSeconds = .38f;
        void HitBurst(HandState hand, float age)
        {
            if (hand.Hit == ImpactKind.None || age >= HitSeconds) return;
            Vector3 p = Point(hand.HitPoint);
            var view = camera.transform;
            float depth = Vector3.Dot(p-view.position,view.forward);
            if (depth <= camera.nearClipPlane) return;
            int color = CourseHud.ImpactColor(hand.Hit);
            bool kill = hand.Hit == ImpactKind.Elimination;
            float t = age/HitSeconds, fade = 1-t*t;
            float size = depth*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            float scale = Mathf.Clamp(.82f,size*.13f,size*.22f) * (kill ? 1.3f : 1);
            Vector3 x = view.right*scale, y = view.up*scale;
            // Start outside the crosshair even on the first rendered frame.
            float radius = .50f + .60f*t*(2-t);
            int sides = hand.Hit == ImpactKind.Guard ? 6 : 32;
            Ring(p, x*radius, y*radius, scale*.054f*fade, Ink, steps:sides, alpha:(byte)(245*fade));
            Ring(p, x*radius, y*radius, scale*.031f*fade, color, steps:sides, alpha:(byte)(245*fade));
            if (t < .58f)
            {
                float core = .22f*(1-t/.58f);
                Ring(p,x*core,y*core,scale*.095f*fade,color,steps:12,alpha:(byte)(225*fade));
            }
            int count = kill ? 16 : 10;
            for (int i = 0; i < count; i++)
            {
                float angle = (i*360f/count + hand.Serial*31 + i%3*5)*Mathf.Deg2Rad;
                Vector3 dir = x*Mathf.Cos(angle) + y*Mathf.Sin(angle);
                float r = radius*(1.28f + i%3*.3f);
                Vector3 tip = p + dir*r - y*(t*t*.33f);
                Vector3 tail = tip - dir*((.28f + .13f*(i%2))*fade);
                Line(tail,tip,scale*.087f*fade,Ink,(byte)(190*fade));
                Line(tail,tip,scale*.052f*fade,color,(byte)(255*fade));
            }
        }

        public void Draw(Trial local, float time)
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            if (local.Profile.Code != 0)
            {
                if (local.Match == null)
                    foreach (var b in AbilityRun.Beacons) Beacon(Point(b), time);
                for (int i = 0; i < local.Field.Length; i++)
                {
                    var t = local.Field[i];
                    if (t == null || t.Body.Out) continue;
                    Runner rig = t==local ? player : guests[i];
                    for (int h = 0; h < 2; h++) DrawHand(t, h, flashes[2*i+h], time, t == local,rig);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        void DrawHand(Trial t, int index, Flash flash, float time, bool own, Runner rig)
        {
            int side = 2*index - 1;
            var h = t.Powers.Hands[index];
            var m = t.Player;
            Vector3 center = Point(m.Position) + Vector3.up*(float)m.Height*.54f;
            Vector3 right = Point(V.Right.Turn(m.Yaw)), look = Point(m.Sight);
            Vector3 origin = center + right*(side*.41f) + look*.38f + Vector3.up*.21f;
            if (rig!=null) origin = rig.HandOrigin(t.Powers,index,origin);
            var wall = t.Powers.Find(index, Ability.Wall);
            if (wall != null && wall.Active) Barrier(h.Barrier, wall.Def.Color);
            var shield = t.Powers.Find(index, Ability.Shield);
            if (shield != null && shield.Active)
            {
                float r = 1.02f + index*.09f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 axis = Quaternion.Euler(0,time*41+i*45,0)*Vector3.forward;
                    Ring(center, axis*r, Vector3.up*r, .025f, shield.Def.Color, 15, 151);
                }
                Ring(center, Vector3.forward*r, Vector3.right*r, .055f, shield.Def.Color);
            }
            if (t.Powers.DualOrb)
            {
                float r = .11f * t.Powers.Output;
                Ring(origin, right*r, Vector3.up*r, .052f, t.Tune.Abilities[Ability.SoulOrb].Color, time*210, 360, 6);
            }
            var def = t.Tune.Abilities[h.Last];
            if (flash.Run != t.Powers) { flash.Run = t.Powers; flash.Start = -10; flash.Serial = 0; }
            if (flash.Serial != h.Serial)
            {
                flash.Serial = h.Serial;
                flash.Start = time;
                flash.Origin = origin;
                flash.End = own && h.Hit != ImpactKind.None ? Point(h.HitPoint) : Point(t.ViewOrigin) + look*(float)h.Distance;
                flash.Axis = right;
                if (sound != null) sound.PlayOneShot(tones[(int)h.Last], own ? .14f : .03f);
            }
            if (own) HitBurst(h,time-flash.Start);
            float u = (time - flash.Start) / (float)def.Duration;
            if (u >= 1 || def.Durability > 0 || flash.Start < 0) return;
            int color = def.Color;
            Vector3 a = flash.Origin, end = flash.End, axisX = flash.Axis;
            float fade = 1-u;
            if (h.Last == Ability.Blade || (h.Last == Ability.Scorpion && h.Wide))
            {
                Vector3 reach = end-a;
                float span = h.Last == Ability.Blade ? 1.35f : 2.1f;
                Ring(a, reach, axisX*span, .2f*fade, color, -side*65, side*130*Mathf.Min(u*3,1));
                Ring(a, reach*.96f, axisX*span, .055f*fade, Snow, -side*65, side*130*Mathf.Min(u*3,1));
            }
            else
            {
                if (h.Last == Ability.Scorpion)
                {
                    end = Vector3.Lerp(a, end, Mathf.Sin(u*Mathf.PI));
                    Vector3 kink = (a+end)*.5f + axisX*side*.45f;
                    Line(a, kink, .12f, color);
                    Line(kink, end, .09f, color);
                }
                else
                {
                    float width = .065f*h.Power*fade;
                    Line(a, end, width*3, color, 90);
                    Line(a, end, width, Snow);
                }
                if (own) return;
                float size = (.1f + u*.45f)*h.Power;
                Ring(end, axisX*size, Vector3.up*size, .08f*fade, color, time*80, 360, 8);
            }
        }
    }
}
