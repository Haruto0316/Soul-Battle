using UnityEngine;

namespace Soul
{
    // Closed cross sections in joint space. Adjacent sections share each vertex,
    // including at the seam, so normal interpolation survives a turn through 360°.
    sealed partial class Parts
    {
        readonly Material avatar = new Material(Resources.Load<Shader>("Avatar"));
        // Vertex alpha selects the surface in Avatar.shader without extra submeshes.
        public const byte Cloth = 255, Metal = 160, Locks = 112, Skin = 58, FaceBase = 32, Glow = 0;

        public Transform Joint(string name, Transform parent, Transform reuse)
        {
            var joint = Build(name,parent,reuse);
            if (reuse == null) joint.GetComponent<MeshRenderer>().sharedMaterial = avatar;
            return joint;
        }

        public readonly struct Section
        {
            public readonly float y, xRadius, zRadius, z, x, tilt, ridge;
            public Section(float y, float rx, float rz, float z=0, float x=0, float tilt=0, float ridge=0)
            {
                this.y = y; xRadius = rx; zRadius = rz; this.z = z; this.x = x; this.tilt = tilt; this.ridge = ridge;
            }
        }

        void Triangle(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        void Loop(Vector3 center, Vector3 x, Vector3 z, int sides, int rgb, byte finish, bool first, bool last, float ridge=0)
        {
            var color = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,finish);
            if (first) { vertices.Add(center); colors.Add(color); }
            int start = vertices.Count;
            for (int i=0; i<sides; i++)
            {
                float a = i * (2*Mathf.PI/sides);
                float front = Mathf.Cos(a);
                Vector3 point = center + Mathf.Sin(a)*x + front*z;
                // A small, localised ridge models the bridge and tip of the nose.
                if (ridge>0 && front>.94f) point.z += ridge*Mathf.Pow(front,74);
                vertices.Add(point);
                colors.Add(color);
                int cur = start+i, next = start+(i+1)%sides;
                if (!first)
                {
                    Triangle(cur-sides,next-sides,next);
                    Triangle(cur-sides,next,cur);
                }
                if (first) Triangle(start-1,next,cur);
                if (last) Triangle(start+sides,cur,next);
            }
            if (last) { vertices.Add(center); colors.Add(color); }
        }

        public void Form(int rgb, byte finish, int sides, params Section[] profile)
        {
            for (int i=0;i<profile.Length;i++)
            {
                var r = profile[i];
                Loop(new Vector3(r.x,r.y,r.z),new Vector3(r.xRadius,r.tilt,0),Vector3.forward*r.zRadius,
                    sides,rgb,finish,i==0,i==profile.Length-1,r.ridge);
            }
        }

        // A strip of fabric laid along a tapered chest, from belt to collarbone.
        public void Seam(Section[] torso, int side, bool front, float inner, float outer, int rgb)
        {
            const int columns = 4;
            int facing = front ? 1 : -1;
            Color32 color = new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,Cloth);
            for (int j=1;j<torso.Length;j++)
            {
                Section row = torso[j];
                if (row.y>.512f) break;
                float flare = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.54f,row.y));
                float offset = flare*(front ? .36f : .58f);
                for (int i=0;i<columns;i++)
                {
                    float angle = offset + Mathf.Lerp(inner,outer,i/(columns-1f));
                    float x = Mathf.Sin(angle)*(row.xRadius+.0025f);
                    float z = Mathf.Cos(angle)*(row.zRadius+.0025f);
                    int k = vertices.Count;
                    vertices.Add(new Vector3(side*x,row.y,row.z+facing*z));
                    colors.Add(color);
                    if (i==0 || j==1) continue;
                    int a = k-columns-1, b = k-columns, c = k-1;
                    if (side==facing) { Triangle(a,b,k); Triangle(a,k,c); }
                    else { Triangle(a,k,b); Triangle(a,c,k); }
                }
            }
        }

        // Cubic spine with a flattened elliptical cross-section. Project the
        // previous lateral axis onto the new tangent plane to avoid twists.
        public void Sweep(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 across,
            float width, float depth, int rgb, byte finish, float end=1, int steps=8, int sides=8)
        {
            for (int i=0; i<=steps; i++)
            {
                float t = i/(float)steps, u = 1-t;
                Vector3 center = a*(u*u*u)+b*(3*u*u*t)+c*(3*u*t*t)+d*(t*t*t);
                Vector3 dir = ((b-a)*(u*u)+(c-b)*(2*u*t)+(d-c)*(t*t)).normalized;
                across = Vector3.ProjectOnPlane(across,dir).normalized;
                if (across.sqrMagnitude < .5f)
                    across = Vector3.Cross(dir,Mathf.Abs(dir.y) > .9f ? Vector3.forward : Vector3.up).normalized;
                float r = finish == Locks ? (.72f+.45f*Mathf.Sin(t*Mathf.PI))*(1-.98f*t*t) : Mathf.Lerp(1,end,t);
                Loop(center,across*(width*r),Vector3.Cross(across,dir)*(depth*r),sides,rgb,finish,i==0,i==steps);
            }
        }

        public void Bead(Vector3 center, Vector3 size, int rgb, byte finish, int sides=12)
        {
            const int rings = 7;
            for (int j=0;j<rings;j++)
            {
                float angle = Mathf.Lerp(-1.51f,1.51f,j/(float)(rings-1));
                float k = Mathf.Cos(angle);
                Loop(center+Vector3.up*(size.y*Mathf.Sin(angle)),Vector3.right*(size.x*k),Vector3.forward*(size.z*k),
                     sides,rgb,finish,j==0,j==rings-1);
            }
        }
    }
}
