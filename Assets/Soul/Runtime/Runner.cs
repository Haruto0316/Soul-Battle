using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // Articulated training avatar. Positions are local to the feet, facing +Z.
    sealed class Runner
    {
        readonly Transform root, chest, head, tail;
        readonly Transform[] arms = new Transform[2], thighs = new Transform[2], shins = new Transform[2];
        readonly Transform[] boots = new Transform[2];
        const int Suit = 0x152340, Armor = 0xdce6ea, Trim = 0x45628b;
        int accent = Orange;

        public Runner(Parts p, Transform parent)
        {
            root = new GameObject("Runner").transform;
            root.SetParent(parent, false);
            p.Shell(-.09f, .09f, .213f, .144f, .19f, .13f, Suit);
            p.Shell(.07f, .29f, .165f, .13f, .224f, .151f, Dark);
            p.Shell(.26f, .49f, .235f, .155f, .302f, .184f, Blue);
            p.Shell(.49f, .56f, .302f, .184f, .20f, .142f, Trim);
            p.Shell(.01f, .082f, .221f, .15f, .216f, .15f, Ink);
            p.Box(0, .047f, -.15f, .143f, .056f, .057f, Trim);
            p.Box(0, .36f, -.16f, .216f, .33f, .075f, Suit);
            p.Box(0, .358f, -.207f, .114f, .114f, .034f, Snow, 45);
            p.Box(0, .358f, -.227f, .078f, .078f, .016f, Suit, 45);
            p.Box(0, .358f, -.244f, .042f, .042f, .021f, Cyan, 45);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(s * .159f, .414f, -.153f, .056f, .264f, .043f, Armor, -s * 18);
                p.Box(s * .20f, .094f, -.08f, .08f, .137f, .115f, Trim);
                p.Box(s * .20f, .132f, -.142f, .065f, .023f, .01f, Cyan);
            }
            p.Shell(.524f, .641f, .208f, .178f, .19f, .173f, Orange);
            p.Shell(.56f, .59f, .217f, .182f, .211f, .18f, 0xff9448);
            chest = p.Build("Jacket", root);

            p.Shell(-.142f, -.077f, .107f, .114f, .158f, .164f, Suit);
            p.Shell(-.08f, .058f, .16f, .167f, .178f, .188f, Ink);
            p.Shell(.048f, .115f, .184f, .199f, .155f, .17f, Snow);
            p.Shell(.115f, .156f, .155f, .17f, .10f, .096f, Armor);
            p.Box(0, -.002f, .167f, .211f, .046f, .028f, Cyan);
            p.Box(0, .014f, -.173f, .131f, .04f, .029f, Trim);
            p.Box(0, .015f, -.193f, .093f, .015f, .014f, Cyan);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(s * .158f, -.003f, -.021f, .057f, .165f, .12f, Snow, s * 8);
                p.Box(s * .159f, -.021f, -.089f, .046f, .076f, .022f, Orange);
            }
            head = p.Build("Helmet", chest);
            head.localPosition = new Vector3(0, .753f, .02f);
            p.Box(0, 0, -.19f, .134f, .036f, .38f, Orange);
            p.Box(0, 0, -.31f, .138f, .042f, .049f, Snow);
            tail = p.Build("Scarf", chest);
            tail.localPosition = new Vector3(-.125f, .56f, -.14f);

            for (int i = 0; i < 2; i++)
            {
                int s = i * 2 - 1;
                p.Shell(-.345f, 0, .065f, .073f, .101f, .105f, Suit);
                p.Shell(-.127f, .053f, .117f, .126f, .100f, .107f, i == 0 ? Orange : Armor);
                p.Shell(-.16f, -.132f, .098f, .108f, .106f, .112f, Trim);
                p.Beam(new Vector3(0, -.31f, 0), new Vector3(0, -.485f, .2f), .148f, .145f, Trim);
                p.Box(0, -.49f, .222f, .125f, .135f, .144f, Suit);
                arms[i] = p.Build("Arm", chest);
                arms[i].localPosition = new Vector3(s * .298f, .447f, 0);
                p.Shell(-.394f, .028f, .088f, .096f, .123f, .129f, Suit);
                p.Shell(-.292f, -.129f, .116f, .119f, .123f, .129f, Dark);
                p.Box(s * .092f, -.19f, 0, .047f, .16f, .14f, Trim);
                thighs[i] = p.Build("Thigh", root);
                p.Shell(-.375f, .028f, .064f, .074f, .086f, .094f, Suit);
                p.Shell(-.277f, -.074f, .083f, .095f, .106f, .105f, Armor);
                p.Box(0, -.152f, -.093f, .068f, .163f, .038f, Trim);
                p.Box(0, -.155f, -.116f, .026f, .092f, .014f, Cyan);
                p.Shell(-.344f, -.296f, .086f, .09f, .087f, .092f, Orange);
                shins[i] = p.Build("Shin", root);
                p.Box(0, -.027f, .041f, .166f, .13f, .274f, Suit);
                p.Box(0, -.081f, .05f, .177f, .04f, .294f, Snow);
                boots[i] = p.Build("Boot", root);
            }
        }

        public void Hide() => root.gameObject.SetActive(false);

        // Each runner owns its meshes. Recolour just the scarf and suit accents on team changes.
        public void TeamAccent(int color)
        {
            if (color == accent) return;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                var colors = mesh.colors32;
                for (int i = 0; i < colors.Length; i++)
                {
                    var c = colors[i];
                    if ((c.r << 16 | c.g << 8 | c.b) == accent)
                        colors[i] = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, c.a);
                }
                mesh.colors32 = colors;
            }
            accent = color;
        }

        public void Pose(Motor m, float time, Vector3 camera)
        {
            root.position = Point(m.Position);
            root.rotation = Quaternion.Euler(0, (float)m.Yaw * Mathf.Rad2Deg, 0);
            root.gameObject.SetActive((camera - Point(m.Eye)).sqrMagnitude > .25f);
            float stride = (float)m.Stride;
            float blend = Mathf.Clamp01((float)m.Speed / 4);
            float pace = m.Running ? 1 : .5f;
            bool air = !m.Grounded;
            float hipHeight = m.Low ? .45f : air ? .83f : .883f - blend * (.042f + .025f * Mathf.Cos(2 * stride));
            float lean = m.Low ? 57 : air ? 18 : 4 + blend * 14 * pace;
            chest.localPosition = new Vector3(0, hipHeight, m.Low ? -.19f : 0);
            chest.localRotation = Quaternion.Euler(lean, 7 * Mathf.Sin(stride) * blend, 0);
            head.localRotation = Quaternion.Euler(-lean + Mathf.Clamp((float)m.Pitch * 28, -14, 14), 0, 0);
            tail.localRotation = Quaternion.Euler(-62 + 39 * blend + 7 * Mathf.Sin(time * 7), 31, 4);
            Vector3 travel = Quaternion.Inverse(root.rotation) * Point(m.Velocity);
            travel.y = 0;
            travel.Normalize();
            for (int i = 0; i < 2; i++)
            {
                int sign = i * 2 - 1;
                float phase = Mathf.Sin(stride) * sign * blend;
                float lift = Mathf.Max(0, Mathf.Cos(stride) * sign) * blend;
                float reach = m.Low ? .18f : .23f + pace * .09f;
                Vector3 hip = chest.localPosition + Vector3.right * (sign * .123f);
                Vector3 ankle = new Vector3(sign * .145f, .106f, 0) + travel * (phase * reach);
                ankle.y += lift * (m.Low ? .065f : .23f);
                if (air) ankle = new Vector3(sign * .144f, .27f + sign * .094f, sign * .26f);
                BendLeg(i, hip, ankle);
                arms[i].localRotation = Quaternion.Euler(air ? 28 * sign : phase * 48 + (m.Low ? -20 : 0),
                    sign * 6, sign * (air ? 40 : m.Low ? 23 : 9));
            }
        }

        void BendLeg(int index, Vector3 hip, Vector3 ankle)
        {
            const float length = .395f;
            Vector3 axis = Vector3.ClampMagnitude(ankle - hip, length * 2);
            Vector3 bend = Vector3.ProjectOnPlane(Vector3.forward, axis).normalized;
            Vector3 knee = hip + axis * .5f + bend * Mathf.Sqrt(Mathf.Max(0, length * length - axis.sqrMagnitude * .25f));
            thighs[index].localPosition = hip;
            thighs[index].localRotation = Quaternion.FromToRotation(Vector3.down, knee - hip);
            shins[index].localPosition = knee;
            shins[index].localRotation = Quaternion.FromToRotation(Vector3.down, hip + axis - knee);
            boots[index].localPosition = hip + axis;
        }
    }
}
