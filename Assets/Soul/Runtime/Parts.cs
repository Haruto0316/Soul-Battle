using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Soul
{
    // Batch flat-shaded pieces per stationary object or animated joint.
    sealed partial class Parts : IScenery
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> indices = new List<int>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Material surface = new Material(Resources.Load<Shader>("CourseSurface"));
        public const int Ink = 0x172942, Snow = 0xf3f6ee, Blue = 0x2761ab, Orange = 0xff632d;
        public const int Cyan = 0x5afffa, Dark = 0x293f59;

        public static Vector3 Point(V p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        public Transform Build(string name, Transform parent, Transform reuse = null)
        {
            Mesh mesh;
            if (reuse == null)
            {
                var go = new GameObject(name);
                reuse = go.transform;
                reuse.SetParent(parent,false);
                mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                meshes.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = surface;
            }
            else
            {
                mesh = reuse.GetComponent<MeshFilter>().sharedMesh;
                mesh.Clear();
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            return reuse;
        }

        public void Dispose()
        {
            foreach (Mesh mesh in meshes) Object.Destroy(mesh);
            Object.Destroy(surface);
            Object.Destroy(avatar);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb)
        {
            int i = vertices.Count;
            var col = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb,
                (byte)(rgb == Cyan ? 0 : 255));
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int k = 0; k < 4; k++) colors.Add(col);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
        }

        public void Box(float x, float y, float z, float width, float height, float depth, int color, float roll = 0)
        {
            Box(new Vector3(x, y, z), new Vector3(width, height, depth), Quaternion.Euler(0, 0, roll), color);
        }

        public void Box(Vector3 p, Vector3 size, Quaternion rotation, int color)
        {
            Vector3 x = rotation * Vector3.right * (size.x * .5f);
            Vector3 y = rotation * Vector3.up * (size.y * .5f);
            Vector3 z = rotation * Vector3.forward * (size.z * .5f);
            Face(p - z, y, x, color);
            Face(p + z, x, y, color);
            Face(p - x, z, y, color);
            Face(p + x, y, z, color);
            Face(p - y, x, z, color);
            Face(p + y, z, x, color);
        }

        void Face(Vector3 center, Vector3 a, Vector3 b, int color)
        {
            Quad(center - a - b, center + a - b, center + a + b, center - a + b, color);
        }

        public void Beam(V a, V b, float width, float height, int color) =>
            Beam(Point(a), Point(b), width, height, color);

        public void Beam(Vector3 a, Vector3 b, float width, float height, int color)
        {
            Vector3 direction = b - a;
            Vector3 up = Mathf.Abs(direction.normalized.y) > .999f ? Vector3.forward : Vector3.up;
            Box((a + b) / 2, new Vector3(width, height, direction.magnitude),
                Quaternion.LookRotation(direction, up), color);
        }

        // Faceted tapered cross-sections for the runner and rooftop structures.
        public void Shell(float y0, float y1, float x0, float z0, float x1, float z1, int color,
            float offset = 0, int sides = 8)
        {
            Vector3 bottom = new Vector3(0, y0, offset);
            Vector3 top = new Vector3(0, y1, offset);
            for (int i = 0; i < sides; i++)
            {
                float a = (i - .5f) * 2 * Mathf.PI / sides, b = a + 2 * Mathf.PI / sides;
                Vector3 lo = bottom + new Vector3(Mathf.Sin(a) * x0, 0, Mathf.Cos(a) * z0);
                Vector3 hi = top + new Vector3(Mathf.Sin(a) * x1, 0, Mathf.Cos(a) * z1);
                Vector3 nextLo = bottom + new Vector3(Mathf.Sin(b) * x0, 0, Mathf.Cos(b) * z0);
                Vector3 nextHi = top + new Vector3(Mathf.Sin(b) * x1, 0, Mathf.Cos(b) * z1);
                Quad(lo, nextLo, nextHi, hi, color);
                Quad(bottom, nextLo, lo, bottom, color);
                Quad(top, hi, nextHi, top, color);
            }
        }
    }
}
