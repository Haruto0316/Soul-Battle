using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // Joint dimensions, animation and the simulation capsule are independent of costume.
    sealed partial class Runner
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

        const int Gold = 0xffcf78;

        public void Dress(int code, int team)
        {
            if (outfit == code && accent == team) return;
            outfit = code;
            accent = team;
            bool broad = Costume.Get(code,0) != 0;
            int style = Costume.Get(code,4), cloth = Fabric[Costume.Get(code,5)];
            int skin = broad ? 0xda946e : 0xffd7bd;
            float shoulders = broad ? .218f : .19f;
            Jacket(style,cloth,skin,shoulders,broad ? .144f : .119f);
            chest = p.Joint("Jacket",root,chest);
            Portrait(skin,Costume.Get(code,1),Hair[Costume.Get(code,2)],Costume.Get(code,3));
            head = p.Joint("Portrait",chest,head);
            head.localPosition = new Vector3(0,.728f,.006f);
            p.Sweep(Vector3.zero,new(-.08f,.048f,-.139f),new(.044f,-.063f,-.27f),
                new(-.075f,.012f,-.46f),Vector3.right,.051f,.01f,accent,Cloth,.48f,14);
            p.Sweep(Vector3.zero,new(.04f,.044f,-.135f),new(-.064f,-.055f,-.21f),
                new(.011f,.009f,-.345f),Vector3.right,.026f,.008f,Gold,Metal,.12f,12);
            tail = p.Joint("Scarf",chest,tail);
            tail.localPosition = new Vector3(-.081f,.531f,-.086f);
            for (int i=0; i<2; i++)
            {
                Arm(i,style,cloth,skin,shoulders);
                Leg(i,style,cloth);
            }
        }

        void Jacket(int style, int cloth, int skin, float shoulder, float waist)
        {
            bool vest = style == 1;
            int panel = vest ? Suit : cloth;
            p.Form(Suit,Cloth,24,new(-.079f,.127f,.086f),new(-.04f,.162f,.114f),
                new(.035f,.158f,.109f),new(.114f,waist,.094f));
            p.Form(panel,Cloth,28,new(.044f,.154f,.112f),new(.092f,waist+.014f,.102f),
                new(.168f,waist,.092f),new(.247f,waist+.012f,.101f),
                new(.343f,shoulder-.026f,.119f,.005f),new(.398f,shoulder-.014f,.118f,.005f),
                new(.45f,shoulder,.104f),new(.49f,shoulder-.031f,.091f),
                new(.524f,.085f,.071f),new(.532f,.059f,.064f));
            p.Form(skin,Skin,20,new(.49f,.074f,.067f),new(.56f,.052f,.053f),
                new(.626f,.051f,.056f),new(.665f,.064f,.067f));
            p.Form(Suit,Cloth,24,new(.031f,.162f,.114f),new(.043f,.166f,.119f),
                new(.083f,.16f,.115f),new(.09f,.154f,.111f));
            p.Form(Gold,Metal,24,new(.078f,.162f,.117f),new(.085f,.161f,.116f));
            if (vest)
                p.Form(cloth,Cloth,24,new(.105f,waist+.018f,.105f),new(.188f,waist+.01f,.103f),
                    new(.212f,waist+.021f,.106f));
            for (int s=-1;s<=1;s+=2)
            {
                p.Sweep(new(s*.083f,.481f,.084f),new(s*.038f,.37f,.182f),
                    new(s*.026f,.208f,.089f),new(s*.02f,.079f,.115f),
                    Vector3.right,.047f,.017f,Suit,Cloth,.49f,14);
                p.Sweep(new(s*.119f,.483f,.081f),new(s*.075f,.38f,.153f),
                    new(s*.061f,.206f,.112f),new(s*.058f,.082f,.103f),
                    Vector3.right,.032f,.013f,vest ? cloth : Snow,Cloth,.12f,14);
                p.Sweep(new(s*.087f,.487f,.1f),new(s*.059f,.36f,.175f),
                    new(s*.035f,.217f,.115f),new(s*.048f,.085f,.119f),
                    Vector3.right,.006f,.006f,Gold,Metal,.54f,14);
                p.Sweep(new(s*.145f,.475f,-.065f),new(s*.103f,.383f,-.126f),
                    new(s*.013f,.302f,-.124f),new(s*.056f,.074f,-.109f),
                    Vector3.right,.035f,.011f,vest ? cloth : Snow,Cloth,.16f,14);
                p.Sweep(new(s*.144f,.089f,-.022f),new(s*.194f,.042f,-.09f),
                    new(s*.177f,-.083f,-.03f),new(s*.177f,-.122f,-.013f),
                    Vector3.forward,.066f,.021f,Trim,Metal,.3f);
                if (style==2)
                {
                    p.Sweep(new(s*.084f,.109f,-.079f),new(s*.086f,-.082f,-.164f),
                        new(s*.129f,-.249f,-.167f),new(s*.16f,-.408f,-.226f),
                        new(1,0,s*.39f),.089f,.018f,cloth,Cloth,1.28f,14);
                    p.Sweep(new(s*.029f,.089f,-.106f),new(s*.03f,-.1f,-.216f),
                        new(s*.056f,-.24f,-.214f),new(s*.066f,-.405f,-.269f),
                        Vector3.right,.012f,.009f,Gold,Metal,.33f,14);
                }
            }
            // Tilt the folded edges of the scarf in opposite directions.
            p.Form(Suit,Cloth,28,new(.482f,.097f,.089f),new(.553f,.067f,.069f),
                new(.585f,.062f,.062f),new(.589f,.048f,.05f));
            p.Form(Tint(accent,.79f),Cloth,32,new(.455f,.077f,.096f,.018f),
                new(.475f,.115f,.114f,.009f,tilt:.018f),new(.51f,.14f,.106f,tilt:.026f),
                new(.524f,.121f,.102f,tilt:.028f),new(.529f,.078f,.072f));
            p.Form(accent,Cloth,32,new(.485f,.093f,.102f,.006f,tilt:-.018f),
                new(.496f,.131f,.119f,.006f,tilt:-.029f),new(.528f,.136f,.117f,tilt:-.024f),
                new(.551f,.113f,.096f,tilt:-.018f),new(.548f,.063f,.064f));
            p.Form(Tint(accent,1.13f),Cloth,32,new(.507f,.126f,.113f,tilt:-.012f),
                new(.536f,.129f,.117f,tilt:.012f),new(.557f,.104f,.092f,tilt:.017f),
                new(.551f,.066f,.065f,tilt:.013f));
            p.Sweep(new(-.101f,.513f,.087f),new(-.031f,.493f,.167f),
                new(.143f,.549f,.124f),new(.111f,.539f,-.007f),Vector3.up,.004f,.005f,Gold,Metal,.63f,16);
            p.Bead(new(-.101f,.513f,.088f),new(.025f,.029f,.012f),Gold,Metal);
            p.Bead(new(-.101f,.513f,.098f),new(.018f,.023f,.009f),Suit,Cloth);
            p.Bead(new(-.101f,.513f,.106f),new(.009f,.016f,.005f),Cyan,Glow);
            Emblem(.393f,.152f,.041f,1);
            Emblem(.342f,-.134f,.069f,-1);
            Emblem(.059f,.122f,.028f,1);
        }

        void Emblem(float y, float z, float size, int front)
        {
            p.Box(0,y,z,size*1.65f,size*1.65f,.014f,Suit,45);
            p.Box(0,y,z+.009f*front,size*1.27f,size*1.27f,.006f,Gold,45);
            p.Box(0,y,z+.014f*front,size,size,.006f,Suit,45);
            p.Bead(new(0,y,z+.018f*front),new(size*.27f,size*.48f,.01f),Cyan,Glow);
        }

        void Arm(int i, int style, int cloth, int skin, float shoulder)
        {
            int s = i*2-1;
            p.Form(style==1 ? skin : style==2 ? Snow : cloth,style==1 ? Skin : Cloth,16,
                new(-.322f,.039f,.045f,.012f),new(-.265f,.05f,.052f),new(-.164f,.054f,.062f),
                new(-.052f,.069f,.077f),new(.01f,.064f,.069f),new(.045f,.041f,.042f),new(.052f,.012f,.012f));
            p.Form(cloth,Cloth,20,new(-.112f,.065f,.075f),new(-.058f,.068f,.079f),
                new(-.006f,.067f,.076f),new(.034f,.053f,.063f),new(.054f,.031f,.036f),new(.059f,.008f,.01f));
            p.Form(i==0 ? accent : Suit,Cloth,20,new(-.14f,.061f,.069f,tilt:s*.016f),new(-.1f,.068f,.08f,tilt:s*.016f));
            p.Form(Gold,Metal,20,new(-.108f,.069f,.081f,tilt:s*.016f),new(-.099f,.07f,.081f,tilt:s*.016f));
            p.Form(Suit,Cloth,16,new(-.49f,.037f,.041f,.104f),new(-.425f,.043f,.047f,.076f),
                new(-.333f,.057f,.058f,.025f),new(-.276f,.054f,.061f),new(-.248f,.043f,.046f));
            p.Form(Trim,Metal,16,new(-.453f,.048f,.049f,.089f),new(-.385f,.054f,.06f,.054f),
                new(-.31f,.063f,.064f,.015f));
            p.Form(Gold,Metal,16,new(-.461f,.047f,.05f,.093f),new(-.447f,.05f,.053f,.086f));
            p.Bead(new(s*.05f,-.379f,.06f),new(.009f,.048f,.016f),Cyan,Glow);
            p.Bead(new(0,-.505f,.115f),new(.039f,.056f,.048f),Suit,Cloth);
            for (int f=0;f<4;f++)
                p.Bead(new(-s*.008f,-.541f,.085f+f*.02f),new(.032f,.024f,.014f),Ink,Cloth,8);
            p.Bead(new(-s*.028f,-.51f,.143f),new(.02f,.035f,.021f),Trim,Cloth);
            arms[i] = p.Joint("Arm",chest,arms[i]);
            arms[i].localPosition = new Vector3(s*shoulder,.438f,0);
        }

        void Leg(int i, int style, int cloth)
        {
            int s = i*2-1;
            p.Form(Suit,Cloth,20,new(-.425f,.036f,.041f),new(-.381f,.056f,.06f),
                new(-.313f,.059f,.069f),new(-.18f,.074f,.086f),new(-.077f,.082f,.098f),
                new(.004f,.078f,.089f),new(.043f,.046f,.051f));
            p.Form(Dark,Cloth,20,new(-.222f,.075f,.087f),new(-.159f,.081f,.094f));
            p.Form(Gold,Metal,20,new(-.169f,.081f,.094f),new(-.161f,.082f,.095f));
            p.Sweep(new(s*.071f,-.158f,.047f),new(s*.063f,-.238f,.059f),
                new(s*.054f,-.31f,.032f),new(s*.051f,-.358f,.009f),
                Vector3.forward,.017f,.007f,Trim,Metal,.2f);
            thighs[i] = p.Joint("Thigh",root,thighs[i]);

            p.Form(Suit,Cloth,18,new(-.41f,.044f,.048f),new(-.29f,.047f,.056f),
                new(-.142f,.065f,.073f,-.012f),new(-.04f,.056f,.061f),
                new(.012f,.054f,.06f),new(.041f,.031f,.034f));
            p.Form(Trim,Metal,18,new(-.105f,.059f,.066f,-.006f),new(-.075f,.066f,.074f,-.002f),
                new(-.017f,.061f,.07f),new(.018f,.059f,.066f,tilt:s*.017f));
            p.Form(Gold,Metal,18,new(.011f,.06f,.067f,tilt:s*.017f),new(.018f,.06f,.067f,tilt:s*.017f));
            p.Form(style==1 ? cloth : Dark,Metal,18,new(-.29f,.05f,.06f),new(-.175f,.066f,.077f,-.011f),
                new(-.115f,.069f,.078f,-.012f),new(-.074f,.065f,.072f,-.006f));
            p.Bead(new(0,-.157f,-.084f),new(.012f,.067f,.01f),Cyan,Glow);
            p.Form(accent,Cloth,18,new(-.348f,.05f,.058f),new(-.303f,.054f,.061f));
            shins[i] = p.Joint("Shin",root,shins[i]);

            p.Form(Snow,Cloth,20,new(-.106f,.057f,.115f,.049f),new(-.096f,.066f,.128f,.05f),
                new(-.077f,.067f,.13f,.051f),new(-.069f,.063f,.127f,.05f));
            p.Form(Suit,Cloth,20,new(-.076f,.067f,.13f,.051f),new(-.05f,.065f,.127f,.05f),
                new(-.032f,.063f,.112f,.039f),new(.005f,.055f,.079f,.011f),
                new(.036f,.053f,.064f),new(.061f,.051f,.057f));
            p.Form(cloth,Cloth,20,new(.011f,.06f,.077f,.008f),new(.037f,.057f,.069f));
            boots[i] = p.Joint("Boot",root,boots[i]);
        }

        public void Hide() => root.gameObject.SetActive(false);
        public void Display(Vector3 origin, float angle)
        {
            root.SetPositionAndRotation(origin,Quaternion.Euler(0,angle,0));
            root.gameObject.SetActive(true);
            head.localRotation = Quaternion.Euler(1,0,0);
            arms[0].localRotation = Quaternion.Euler(7,0,-5);
            arms[1].localRotation = Quaternion.Euler(-5,0,7);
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
                Vector3 hip = chest.localPosition + Vector3.right * (sign * .087f);
                Vector3 ankle = new Vector3(sign * .105f, .106f, 0) + travel * (phase * reach);
                ankle.y += lift * (m.Low ? .065f : .23f);
                if (air) ankle = new Vector3(sign * .105f, .27f + sign * .094f, sign * .26f);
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
