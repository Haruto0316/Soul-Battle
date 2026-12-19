using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // Joint dimensions, animation and the simulation capsule are independent of costume.
    sealed class Runner
    {
        readonly Transform root;
        readonly Parts p;
        Transform chest, head, tail;
        readonly Transform[] arms = new Transform[2], thighs = new Transform[2], shins = new Transform[2];
        readonly Transform[] boots = new Transform[2];
        const int Suit = 0x152340, Trim = 0x45628b;
        public static readonly int[] Hair = { 0x263453,0x94483a,0xe4c78a,0xc6d8ed,0x72558e,0x246675 };
        public static readonly int[] Fabric = { 0x286ee0,0x1ca796,0xe45257,0x915ad2,0xf49932,0xdce5ec };
        int outfit = -1, accent;
        readonly byte[] fired = new byte[2];
        readonly float[] swing = { -1,-1 };
        AbilityRun run;

        public Runner(Parts parts, Transform parent)
        {
            p = parts;
            root = new GameObject("Runner").transform;
            root.SetParent(parent,false);
        }

        static int Tint(int rgb, float scale)
        {
            int Channel(int shift) => Mathf.Min(255,Mathf.RoundToInt(((rgb>>shift)&255)*scale));
            return Channel(16)<<16 | Channel(8)<<8 | Channel(0);
        }

        // A tapered, ridged lock of hair, with a lighter facet on one side.
        void Lock(Vector3 a, Vector3 tip, float width, int color)
        {
            Vector3 d = (tip-a).normalized;
            Vector3 x = Vector3.Cross(d,Mathf.Abs(d.z) > .85f ? Vector3.up : Vector3.forward).normalized*width;
            Vector3 z = Vector3.Cross(d,x)*.72f;
            p.Quad(a+x,a+z,tip,tip,color);
            p.Quad(a+z,a-x,tip,tip,Tint(color,1.25f));
            p.Quad(a-x,a-z,tip,tip,Tint(color,.82f));
            p.Quad(a-z,a+x,tip,tip,color);
        }

        void Portrait(int skin, int style, int hair, int face)
        {
            int line = 0x211e32, iris = face == 1 ? 0x995129 : face == 2 ? 0x6959ba : 0x157982;
            // Keep facial features readable in the shadow of the fringe.
            p.Lighting = 72;
            p.Shell(-.135f,-.108f,.034f,.059f,.084f,.11f,skin,.018f,12);
            p.Shell(-.108f,-.066f,.084f,.11f,.127f,.129f,skin,.014f,12);
            p.Shell(-.066f,.081f,.127f,.129f,.146f,.139f,skin,.014f,12);
            p.Shell(.08f,.151f,.145f,.14f,.083f,.08f,skin,.014f,12);
            for (int i = -1; i <= 1; i+=2)
            {
                float x = i*.057f;
                p.Box(i*.136f,-.024f,.005f,.028f,.065f,.041f,skin);
                p.Box(i*.143f,-.052f,.019f,.023f,.028f,.024f,Cyan,45);
                float h = face == 1 ? .029f : .039f;
                p.Box(x,-.007f,.147f,.055f,h,.009f,Snow);
                p.Box(x,-.005f,.154f,.029f,h+.004f,.006f,line);
                p.Box(x,-.012f,.158f,.022f,h*.58f,.005f,iris);
                p.Box(x-.006f,.001f,.162f,.009f,.009f,.004f,0xffffff);
                p.Box(x,.011f,.16f,.063f,.009f,.006f,line,i*(face == 1 ? 11 : 4));
                p.Box(x,.039f,.151f,.057f,.009f,.007f,Tint(hair,.62f),i*(face == 1 ? 19 : 8));
                p.Box(i*.082f,-.04f,.133f,.032f,.007f,.007f,Tint(skin,.84f),i*7);
                if (face == 2)
                {
                    p.Box(x,-.034f,.166f,.076f,.006f,.005f,Ink);
                    p.Box(i*.094f,-.004f,.166f,.006f,.059f,.005f,Ink);
                    p.Box(i*.019f,-.004f,.166f,.006f,.059f,.005f,Ink);
                }
            }
            if (face == 2) p.Box(0,.024f,.166f,.20f,.007f,.006f,Ink);
            if (face == 1) p.Box(.078f,-.051f,.137f,.043f,.014f,.008f,Snow,-22);
            p.Box(0,-.041f,.146f,.012f,.014f,.014f,Tint(skin,.94f),45);
            p.Box(0,-.078f,.136f,.04f,.005f,.008f,0x914a46);
            p.Box(-.022f,-.076f,.135f,.011f,.005f,.009f,0x914a46,-22);
            p.Lighting = 214;
            p.Shell(.066f,.151f,.165f,.173f,.137f,.148f,hair,-.008f,12);
            p.Shell(.151f,.191f,.137f,.148f,.063f,.065f,Tint(hair,1.14f),-.008f,12);
            p.Shell(-.094f,.099f,.121f,.093f,.166f,.115f,Tint(hair,.86f),-.078f,12);
            for (int i = -3; i <= 3; i++)
            {
                float x = i*.04f;
                float end = i == -1 ? .008f : i == 0 ? .029f : .054f + .016f*(i%2);
                Lock(new Vector3(x,.116f,.124f-.003f*i*i),
                    new Vector3(x+(style == 1 ? .047f : i<1 ? .018f : .033f),end,.181f-.005f*i*i),.044f,hair);
                Lock(new Vector3(x,.043f,-.126f),new Vector3(x*1.14f,
                    (style == 1 ? -.185f : -.10f)+.017f*(i%2),-.14f),.052f,hair);
            }
            for (int s=-1; s<=1; s+=2)
            {
                Lock(new Vector3(.13f*s,.088f,.069f),new Vector3(.134f*s,style == 1 ? -.175f : -.067f,.093f),.05f,hair);
                Lock(new Vector3(.127f*s,.094f,-.032f),new Vector3(.16f*s,style == 1 ? -.164f : -.035f,-.075f),.066f,hair);
            }
            if (style == 0)
            {
                for (int j=-2; j<=2; j++)
                    Lock(new Vector3(j*.05f,.136f,.004f),new Vector3(j*.07f-.044f,.215f-.012f*Mathf.Abs(j),-.09f),.068f,hair);
            }
            if (style == 2)
            {
                p.Box(0,.106f,-.18f,.104f,.102f,.073f,accent,45);
                for (int j=-1; j<=1; j++)
                    Lock(new Vector3(0,.139f,-.196f),new Vector3(.058f*j,-.167f+j*.039f,-.312f),.071f,hair);
            }
        }

        public void Dress(int code, int team)
        {
            if (outfit == code && accent == team) return;
            outfit = code;
            accent = team;
            bool broad = Costume.Get(code,0) != 0;
            int style = Costume.Get(code,4), cloth = Fabric[Costume.Get(code,5)];
            int skin = broad ? 0xcc8764 : 0xffc49d;
            int panel = style == 1 ? Suit : cloth, sleeve = style == 1 ? skin : style == 2 ? Snow : cloth;
            float waist = broad ? .183f : .153f, shoulders = broad ? .249f : .215f;
            p.Shell(-.084f,.084f,.187f,.127f,waist,.115f,Suit);
            p.Shell(.066f,.387f,waist,.113f,shoulders,.147f,panel);
            p.Shell(.385f,.485f,shoulders,.147f,shoulders,.134f,panel);
            p.Shell(.48f,.54f,shoulders,.134f,.118f,.095f,panel);
            p.Shell(.5f,.66f,.07f,.074f,.069f,.071f,skin);
            p.Shell(.008f,.073f,.195f,.14f,.191f,.135f,Ink);
            p.Box(0,.042f,.133f,.106f,.047f,.021f,Trim);
            p.Box(0,.042f,.149f,.067f,.015f,.01f,Cyan);
            p.Beam(new Vector3(0,.074f,.108f),new Vector3(0,.487f,.142f),.018f,.021f,Suit);
            p.Box(0,.36f,-.139f,.153f,.153f,.037f,Suit,45);
            p.Box(0,.36f,-.163f,.10f,.10f,.019f,Snow,45);
            p.Box(0,.36f,-.18f,.071f,.071f,.015f,Suit,45);
            p.Box(0,.36f,-.191f,.043f,.043f,.009f,Cyan,45);
            for (int s=-1; s<=1; s+=2)
            {
                p.Box(s*.172f,.045f,-.062f,.069f,.113f,.122f,Trim);
                p.Box(s*.131f,.408f,-.121f,.028f,.19f,.041f,style==1 ? cloth : Snow,-s*23);
                p.Box(s*.119f,.4f,.117f,.089f,.025f,.037f,style==1 ? cloth : Snow,s*14);
                if (style == 2)
                {
                    p.Box(s*.105f,-.065f,-.143f,.19f,.35f,.038f,cloth,s*9);
                    p.Box(s*.123f,-.183f,-.165f,.186f,.020f,.014f,Snow,s*9);
                    p.Box(s*.116f,-.154f,-.165f,.187f,.008f,.014f,Ink,s*9);
                }
            }
            if (style == 1) p.Shell(.107f,.21f,waist+.018f,.128f,waist+.04f,.14f,cloth);
            p.Shell(.49f,.561f,.146f,.133f,.161f,.15f,accent);
            p.Shell(.549f,.577f,.163f,.149f,.152f,.132f,Tint(accent,1.16f));
            chest = p.Build("Jacket",root,chest);
            Portrait(skin,Costume.Get(code,1),Hair[Costume.Get(code,2)],Costume.Get(code,3));
            p.Lighting = 255;
            head = p.Build("Portrait",chest,head);
            head.localPosition = new Vector3(0,.728f,.006f);
            p.Box(0,0,-.181f,.099f,.025f,.362f,accent);
            p.Box(0,0,-.30f,.102f,.029f,.026f,Snow);
            tail = p.Build("Scarf",chest,tail);
            tail.localPosition = new Vector3(-.10f,.534f,-.115f);
            for (int i=0; i<2; i++)
            {
                int s = i*2-1;
                p.Shell(-.30f,.028f,.054f,.062f,.08f,.086f,sleeve);
                p.Shell(-.129f,.038f,.089f,.094f,.082f,.081f,cloth);
                p.Shell(-.154f,-.113f,.082f,.086f,.09f,.098f,i == 0 ? accent : Suit);
                p.Beam(new Vector3(0,-.279f,0),new Vector3(0,-.487f,.112f),.112f,.122f,Ink);
                p.Box(0,-.407f,.085f,.118f,.032f,.125f,Trim);
                p.Box(0,-.427f,.15f,.068f,.018f,.017f,Cyan);
                p.Box(0,-.509f,.135f,.098f,.114f,.115f,Suit);
                p.Box(-s*.044f,-.508f,.186f,.053f,.07f,.043f,Trim);
                arms[i] = p.Build("Arm",chest,arms[i]);
                arms[i].localPosition = new Vector3(s*(shoulders+.032f),.438f,0);
                p.Shell(-.394f,.028f,.074f,.077f,.102f,.115f,Suit);
                p.Shell(-.245f,-.154f,.094f,.11f,.101f,.111f,Dark);
                p.Box(s*.084f,-.195f,0,.034f,.145f,.099f,Trim);
                thighs[i] = p.Build("Thigh",root,thighs[i]);
                p.Shell(-.375f,.028f,.052f,.064f,.069f,.079f,Suit);
                p.Shell(-.277f,-.074f,.069f,.08f,.085f,.089f,style == 1 ? cloth : Dark);
                p.Box(0,-.153f,-.086f,.042f,.119f,.016f,Trim);
                p.Box(0,-.154f,-.097f,.018f,.076f,.012f,Cyan);
                p.Shell(-.344f,-.292f,.07f,.081f,.073f,.083f,accent);
                shins[i] = p.Build("Shin",root,shins[i]);
                p.Box(0,-.027f,.041f,.144f,.13f,.263f,Suit);
                p.Box(0,-.081f,.05f,.155f,.04f,.28f,Snow);
                p.Box(0,-.045f,.14f,.147f,.026f,.069f,cloth);
                boots[i] = p.Build("Boot",root,boots[i]);
            }
        }

        public void Hide() => root.gameObject.SetActive(false);
        public void Display(Vector3 origin, float angle)
        {
            root.SetPositionAndRotation(origin,Quaternion.Euler(0,angle,0));
            root.gameObject.SetActive(true);
            head.localRotation = Quaternion.Euler(-3,0,0);
        }

        public void Pose(Trial game, float time, Vector3 camera)
        {
            Motor m = game.Player;
            if (run != game.Powers)
            {
                run = game.Powers;
                for (int i=0; i<2; i++) { fired[i] = 0; swing[i] = -1; }
            }
            root.position = Point(m.Position);
            root.rotation = Quaternion.Euler(0, (float)m.Yaw * Mathf.Rad2Deg, 0);
            root.gameObject.SetActive((camera - Point(m.Eye)).sqrMagnitude > .25f);
            float stride = (float)m.Stride;
            float blend = Mathf.Clamp01((float)m.Speed / 4);
            float pace = m.Running ? 1 : .5f;
            bool air = !m.Grounded;
            float hipHeight = m.Low ? .45f : air ? .83f : .883f - blend * (.042f + .025f * Mathf.Cos(2 * stride));
            float lean = m.Low ? 57 : air ? 18 : 3 + blend*14*pace + .7f*Mathf.Sin(time*2.7f);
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
                var h = run.Hands[i];
                if (fired[i] != h.Serial) { fired[i] = h.Serial; swing[i] = time; }
                float action = Mathf.Clamp01(1-(time-swing[i])/.3f);
                float pull = Mathf.Sin(action*Mathf.PI);
                bool blade = h.Last == Ability.Blade || h.Last == Ability.Scorpion;
                float aim = run.Zoomed ? 1 : Mathf.Clamp01(action*3);
                float pitch = air ? 28*sign : phase*48 + (m.Low ? -20 : 0);
                arms[i].localRotation = Quaternion.Euler(
                    Mathf.Lerp(pitch,-77 + (float)m.Pitch*45 - 9*pull,aim),
                    sign*(6 + (blade ? (action-.6f)*132*aim : -12*aim)),
                    sign*(air ? 40 : m.Low ? 23 : 9));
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
