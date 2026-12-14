using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Soul;

namespace Preview
{
    // The Windows test viewer shares the deck data, not the Unity renderer.
    sealed class Geometry : IScenery
    {
        readonly Dictionary<int, MeshGeometry3D> groups = new Dictionary<int, MeshGeometry3D>();

        public static Point3D Point(V v) { return new Point3D(v.X, v.Y, -v.Z); }

        public void Box(float x, float y, float z, float w, float h, float length, int color, float roll = 0)
        {
            double a = roll * Motor.Radians, c = Math.Cos(a), s = Math.Sin(a);
            Piece(new V(x, y, z), new V(c, s, 0) * (w / 2), new V(-s, c, 0) * (h / 2), V.Ahead * (length / 2), color);
        }

        public void Beam(V a, V b, float width, float height, int color)
        {
            V z = (b - a).Unit;
            V x = (Math.Abs(z.Y) > .99 ? V.Ahead : V.Up).Cross(z).Unit;
            Piece((a + b) * .5, x * (width / 2), z.Cross(x) * (height / 2), (b - a) * .5, color);
        }

        void Piece(V p, V x, V y, V z, int color)
        {
            Face(p - z, y, x, color); Face(p + z, x, y, color);
            Face(p - x, z, y, color); Face(p + x, y, z, color);
            Face(p - y, x, z, color); Face(p + y, z, x, color);
        }

        void Face(V p, V a, V b, int color)
        {
            MeshGeometry3D mesh;
            if (!groups.TryGetValue(color, out mesh)) groups.Add(color, mesh = new MeshGeometry3D());
            int i = mesh.Positions.Count;
            mesh.Positions.Add(Point(p - a - b)); mesh.Positions.Add(Point(p - a + b));
            mesh.Positions.Add(Point(p + a + b)); mesh.Positions.Add(Point(p + a - b));
            mesh.TriangleIndices.Add(i); mesh.TriangleIndices.Add(i + 1); mesh.TriangleIndices.Add(i + 2);
            mesh.TriangleIndices.Add(i); mesh.TriangleIndices.Add(i + 2); mesh.TriangleIndices.Add(i + 3);
        }

        public Model3DGroup Build()
        {
            var model = new Model3DGroup();
            foreach (var pair in groups)
            {
                int c = pair.Key;
                var brush = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c));
                model.Children.Add(new GeometryModel3D(pair.Value, new DiffuseMaterial(brush)));
            }
            model.Freeze();
            return model;
        }
    }

    sealed class Scene : Grid
    {
        readonly PerspectiveCamera camera = new PerspectiveCamera();
        readonly ModelVisual3D avatar = new ModelVisual3D();
        readonly ModelVisual3D shadow = new ModelVisual3D();
        readonly Model3DGroup standing, low, airborne;
        readonly Model3DGroup[] cycle = new Model3DGroup[20];

        public Scene()
        {
            Background = new LinearGradientBrush(Color.FromRgb(71, 162, 232), Color.FromRgb(237, 249, 255),
                new Point(0, 0), new Point(0, .42));
            camera.NearPlaneDistance = .045;
            camera.FarPlaneDistance = 320;
            var view = new Viewport3D { Camera = camera, IsHitTestVisible = false };
            Children.Add(view);
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(178, 190, 213)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(145, 135, 115), new Vector3D(-.8, -1, -.45)));
            view.Children.Add(new ModelVisual3D { Content = lights });
            var blocks = new Geometry();
            foreach (var b in Course.Solids)
                blocks.Box((float)b.Center.X, (float)b.Center.Y, (float)b.Center.Z,
                    (float)b.Size.X, (float)b.Size.Y, (float)b.Size.Z, b.Color);
            DeckLayout.Deck(blocks);
            DeckLayout.Markers(blocks);
            DeckLayout.Skyline(blocks);
            view.Children.Add(new ModelVisual3D { Content = blocks.Build() });
            var shade = new Geometry();
            shade.Box(0, 0, 0, .64f, .002f, .46f, 0x344a63);
            shade.Box(0, 0, 0, .47f, .003f, .64f, 0x344a63);
            shadow.Content = shade.Build();
            view.Children.Add(shadow);
            view.Children.Add(avatar);
            standing = Pose(0, false);
            low = Pose(0, true);
            airborne = Pose(1, false);
            for (int i = 0; i < cycle.Length; i++)
                cycle[i] = Pose((float)Math.Sin(i * Math.PI * 2 / cycle.Length), false);
        }

        static Model3DGroup Pose(float step, bool duck)
        {
            const int blue = 0x224b98, ink = 0x15223b, white = 0xe8f3f7, red = 0xff632b, mint = 0x66fff7;
            var p = new Geometry();
            float hip = duck ? .41f : .9f;
            float shoulder = duck ? .72f : 1.36f;
            float nose = duck ? .29f : 0;
            p.Beam(new V(0, hip, 0), new V(0, shoulder, nose), .40f, .29f, blue);
            p.Box(0, hip, 0, .43f, .15f, .34f, ink);
            p.Box(0, shoulder - .06f, nose, .53f, .22f, .31f, blue);
            p.Box(0, shoulder - .13f, nose - .15f, .23f, .31f, .08f, ink);
            p.Box(0, shoulder - .13f, nose - .205f, .132f, .132f, .032f, white, 45);
            p.Box(0, shoulder - .13f, nose - .224f, .093f, .093f, .018f, ink, 45);
            p.Box(0, shoulder - .13f, nose - .24f, .058f, .058f, .028f, mint, 45);
            p.Box(0, shoulder + .063f, nose, .42f, .112f, .374f, red);
            p.Box(-.22f, shoulder - .055f, nose - .21f, .115f, .37f, .05f, red, -31);
            float head = duck ? .90f : 1.628f;
            p.Box(0, head, nose, .303f, .27f, .326f, ink);
            p.Box(0, head + .089f, nose, .34f, .111f, .36f, white);
            p.Box(0, head + .146f, nose, .259f, .05f, .254f, white);
            p.Box(0, head, nose - .171f, .165f, .031f, .029f, mint);
            foreach (int s in new[] { -1, 1 })
            {
                float phase = step * s;
                p.Box(s * .151f, head, nose, .05f, .145f, .249f, white);
                p.Box(s * .15f, head, nose - .125f, .047f, .07f, .052f, red);
                var thigh = new V(s * .12f, hip, 0);
                var foot = new V(s * .14f, .098 + Math.Max(0, phase) * .21, phase * .34);
                var knee = (thigh + foot) * .5 + V.Ahead * (duck ? .32 : .035 + .12 * Math.Abs(step));
                p.Beam(thigh, knee, .189f, .20f, ink);
                p.Beam(knee, foot, .154f, .155f, ink);
                p.Beam(knee, knee * .44 + foot * .56, .177f, .179f, white);
                p.Box((float)foot.X, (float)foot.Y, (float)foot.Z, .184f, .14f, .29f, ink);
                p.Box((float)foot.X, (float)foot.Y - .06f, (float)foot.Z, .189f, .053f, .30f, white);
                var arm = new V(s * .284, shoulder, nose);
                var elbow = new V(s * .353, shoulder - .315, nose - phase * .18);
                p.Beam(arm, elbow, .15f, .162f, ink);
                p.Beam(arm + V.Up * .041, (arm + elbow) * .5, .21f, .223f, s < 0 ? red : white);
                p.Beam(elbow, elbow + new V(0, -.18, .203 - phase * .14), .14f, .14f, 0x394f73);
            }
            return p.Build();
        }

        public void Show(Motor m)
        {
            V eye = m.CameraPosition(), pos = m.Position;
            camera.Position = Geometry.Point(eye);
            camera.LookDirection = new Vector3D(m.Sight.X, m.Sight.Y, -m.Sight.Z);
            camera.FieldOfView = 2 * Math.Atan(Math.Tan(m.Tune.FieldOfView * Motor.Radians / 2) *
                Math.Max(1, ActualWidth) / Math.Max(1, ActualHeight)) / Motor.Radians;
            int frame = (int)(m.Stride * cycle.Length / (2 * Math.PI)) % cycle.Length;
            avatar.Content = (m.Eye - eye).Length < .5 ? null : m.Low ? low : !m.Grounded ? airborne :
                m.Speed > .1 ? cycle[frame] : standing;
            var transform = Matrix3D.Identity;
            transform.Rotate(new Quaternion(new Vector3D(0, 1, 0), -m.Yaw / Motor.Radians));
            transform.Translate(new Vector3D(pos.X, pos.Y, -pos.Z));
            avatar.Transform = new MatrixTransform3D(transform);
            double floor = 0;
            foreach (var b in Course.Solids)
                if (b.OverlapsXZ(pos, .05) && b.Max.Y <= pos.Y) floor = Math.Max(floor, b.Max.Y);
            shadow.Transform = new TranslateTransform3D(pos.X, floor + .022, -pos.Z);
        }
    }
}
