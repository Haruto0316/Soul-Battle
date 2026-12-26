using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // Joint dimensions, animation and the simulation capsule are independent of costume.
    sealed partial class Runner
    {
        readonly Transform root;
        readonly Parts p;
        Transform pelvis, chest, head, tail;
        readonly Transform[] elbows = new Transform[2], wrists = new Transform[2];
        const float UpperArm = .316f, Forearm = .258f;
        const float Femur = .432f, Tibia = .421f, Sole = .089f;
        float hipWidth;
        readonly Transform[] arms = new Transform[2], thighs = new Transform[2], shins = new Transform[2];
        readonly Transform[] boots = new Transform[2];
        const int Suit = 0x152340, Trim = 0x45628b;
        public static readonly int[] Hair = { 0x263453,0x94483a,0xe4c78a,0xc6d8ed,0x72558e,0x246675 };
        public static readonly int[] Fabric = { 0x275db9,0x1ca796,0xe45257,0x915ad2,0xf49932,0xdce5ec };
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
            int skin = broad ? 0xe2a37d : 0xffd4bb;
            float shoulders = broad ? .206f : .179f;
            hipWidth = broad ? .082f : .088f;
            Hips(style,cloth);
            pelvis = p.Joint("Pelvis",root,pelvis);
            Jacket(style,cloth,skin,shoulders,broad ? .145f : .123f);
            chest = p.Joint("Jacket",root,chest);
            Portrait(skin,Costume.Get(code,1),Hair[Costume.Get(code,2)],Costume.Get(code,3));
            head = p.Joint("Portrait",chest,head);
            head.localPosition = new Vector3(0,.711f,.024f);
            // Portrait features use their own millimetre coordinates in the shader.
            head.localScale = new Vector3(broad ? .732f : .69f,.814f,.805f);
            p.Sweep(Vector3.zero,new(-.08f,.048f,-.139f),new(.044f,-.063f,-.27f),
                new(-.075f,.012f,-.46f),Vector3.right,.051f,.01f,accent,Cloth,.48f,14);
            p.Sweep(Vector3.zero,new(.04f,.044f,-.135f),new(-.064f,-.055f,-.21f),
                new(.011f,.009f,-.345f),Vector3.right,.026f,.008f,Gold,Metal,.12f,12);
            tail = p.Joint("Scarf",chest,tail);
            tail.localPosition = new Vector3(-.072f,.556f,-.097f);
            for (int i=0; i<2; i++)
            {
                Arm(i,style,cloth,skin,shoulders);
                Leg(i,style,cloth,broad);
            }
        }

        void Jacket(int style, int cloth, int skin, float shoulder, float waist)
        {
            bool vest = style == 1;
            int panel = vest ? Suit : cloth;
            // Lower ribs, sternum, clavicle and trapezius. The narrower
            // shoulder cap leaves space for the deltoid when raising an arm.
            Section[] torso = {
                new(.047f,.146f,.108f),new(.088f,waist+.013f,.105f),
                new(.163f,waist,.094f,.004f),new(.222f,waist+.007f,.099f,.008f),
                new(.296f,shoulder-.034f,.112f,.009f),new(.362f,shoulder-.017f,.123f,.009f),
                new(.406f,shoulder-.009f,.122f,.007f),new(.446f,shoulder-.004f,.112f,.001f),
                new(.482f,shoulder,.099f,-.004f),new(.511f,shoulder-.016f,.083f,-.007f),
                new(.526f,shoulder-.047f,.078f,-.007f),new(.554f,.08f,.069f,-.004f),new(.566f,.062f,.06f) };
            p.Form(panel,Cloth,32,torso);
            p.Form(skin,Skin,20,new(.526f,.079f,.073f),new(.588f,.055f,.055f,.001f),
                new(.643f,.049f,.053f,.01f),new(.685f,.06f,.06f,.016f));
            // Follow each rib section so seams stay flush with both body types.
            for (int s=-1;s<=1;s+=2)
            {
                int tape = vest ? cloth : Snow;
                p.Seam(torso,s,true,0,.232f,Suit);
                p.Seam(torso,s,true,.263f,.44f,tape);
                p.Seam(torso,s,true,.232f,.263f,Gold);
                p.Seam(torso,s,false,.16f,.32f,tape);
                p.Seam(torso,s,false,.32f,.35f,Gold);
                p.Seam(torso,s,false,.35f,.39f,Suit);
            }
            // Tilt the folded edges of the scarf in opposite directions.
            p.Form(Suit,Cloth,28,new(.509f,.097f,.089f),new(.580f,.067f,.069f),
                new(.612f,.062f,.062f),new(.616f,.048f,.05f));
            p.Form(Tint(accent,.79f),Cloth,32,new(.482f,.077f,.096f,.018f),
                new(.502f,.115f,.114f,.009f,tilt:.018f),new(.537f,.14f,.106f,tilt:.026f),
                new(.551f,.121f,.102f,tilt:.028f),new(.556f,.078f,.072f));
            p.Form(accent,Cloth,32,new(.512f,.093f,.102f,.006f,tilt:-.018f),
                new(.523f,.131f,.119f,.006f,tilt:-.029f),new(.555f,.136f,.117f,tilt:-.024f),
                new(.578f,.113f,.096f,tilt:-.018f),new(.575f,.063f,.064f));
            p.Form(Tint(accent,1.13f),Cloth,32,new(.534f,.126f,.113f,tilt:-.012f),
                new(.563f,.129f,.117f,tilt:.012f),new(.584f,.104f,.092f,tilt:.017f),
                new(.578f,.066f,.065f,tilt:.013f));
            p.Sweep(new(-.101f,.540f,.087f),new(-.031f,.520f,.167f),
                new(.143f,.576f,.124f),new(.111f,.566f,-.007f),Vector3.up,.004f,.005f,Gold,Metal,.63f,16);
            p.Bead(new(-.101f,.540f,.088f),new(.025f,.029f,.012f),Gold,Metal);
            p.Bead(new(-.101f,.540f,.098f),new(.018f,.023f,.009f),Suit,Cloth);
            p.Bead(new(-.101f,.540f,.106f),new(.009f,.016f,.005f),Cyan,Glow);
            Emblem(.393f,.138f,.04f,1);
            Emblem(.342f,-.119f,.062f,-1);
        }

        void Hips(int style, int cloth)
        {
            p.Form(Suit,Cloth,24,new(-.104f,.073f,.067f,-.014f),new(-.075f,.129f,.097f,-.017f),
                new(-.029f,.164f,.117f,-.016f),new(.022f,.165f,.114f,-.009f),
                new(.07f,.147f,.102f),new(.112f,.112f,.08f));
            p.Form(Ink,Cloth,24,new(.035f,.165f,.119f),new(.039f,.17f,.122f),
                new(.085f,.158f,.116f),new(.091f,.153f,.111f));
            p.Form(Gold,Metal,24,new(.077f,.162f,.118f),new(.081f,.161f,.118f));
            Emblem(.059f,.122f,.026f,1);
            for (int s=-1;s<=1;s+=2)
            {
                p.Sweep(new(s*.152f,.079f,-.014f),new(s*.176f,.061f,-.02f),
                    new(s*.175f,.015f,-.018f),new(s*.172f,-.014f,-.012f),
                    Vector3.forward,.047f,.015f,Trim,Metal,.75f);
                if (style!=2) continue;
                p.Sweep(new(s*.084f,.079f,-.079f),new(s*.086f,-.082f,-.164f),
                    new(s*.129f,-.249f,-.167f),new(s*.16f,-.408f,-.226f),
                    new(1,0,s*.39f),.089f,.018f,cloth,Cloth,1.28f,14);
                p.Sweep(new(s*.029f,.065f,-.106f),new(s*.03f,-.1f,-.216f),
                    new(s*.056f,-.24f,-.214f),new(s*.066f,-.405f,-.269f),
                    Vector3.right,.012f,.009f,Gold,Metal,.33f,14);
            }
        }

        void Emblem(float y, float z, float size, int front)
        {
            p.Box(0,y,z,size*1.65f,size*1.65f,.018f,Suit,45);
            p.Box(0,y,z+.009f*front,size*1.27f,size*1.27f,.006f,Gold,45);
            p.Box(0,y,z+.014f*front,size,size,.006f,Suit,45);
            p.Bead(new(0,y,z+.018f*front),new(size*.27f,size*.48f,.01f),Cyan,Glow);
        }

        void Arm(int i, int style, int cloth, int skin, float shoulder)
        {
            int s = i*2-1;
            int sleeve = style==1 ? skin : style==2 ? Snow : cloth;
            p.Form(sleeve,style==1 ? Skin : Cloth,18,
                new(-.349f,.014f,.018f,-.006f),new(-.328f,.039f,.043f,-.005f),
                new(-.298f,.041f,.044f),new(-.256f,.039f,.047f,.005f),
                new(-.191f,.049f,.061f,.005f),new(-.147f,.052f,.065f),
                new(-.092f,.054f,.061f,-.004f),new(-.042f,.058f,.067f),new(.027f,.039f,.044f));
            p.Form(cloth,Cloth,20,new(-.125f,.055f,.066f),new(-.071f,.064f,.077f),
                new(-.026f,.066f,.075f),new(.012f,.055f,.064f),new(.035f,.036f,.045f),new(.047f,.012f,.014f));
            p.Form(i==0 ? accent : Suit,Cloth,20,new(-.139f,.056f,.067f,tilt:s*.012f),
                new(-.108f,.063f,.073f,tilt:s*.012f));
            p.Form(Gold,Metal,20,new(-.114f,.064f,.074f,tilt:s*.012f),new(-.108f,.064f,.074f,tilt:s*.012f));
            arms[i] = p.Joint("Arm",chest,arms[i]);
            arms[i].localPosition = new Vector3(s*shoulder,.47f,0);

            p.Form(Suit,Cloth,18,new(-.27f,.027f,.034f),new(-.215f,.031f,.037f),
                new(-.135f,.04f,.048f,.005f),new(-.08f,.049f,.055f,.006f),
                new(-.037f,.047f,.052f,.003f),new(.008f,.041f,.043f),new(.03f,.024f,.027f));
            p.Form(Trim,Metal,18,new(-.218f,.034f,.041f),new(-.18f,.039f,.045f),
                new(-.092f,.052f,.058f,.006f),new(-.065f,.053f,.059f,.006f,tilt:s*.014f));
            p.Form(Gold,Metal,18,new(-.226f,.035f,.041f),new(-.216f,.036f,.042f));
            p.Bead(new(s*.046f,-.127f,.005f),new(.006f,.052f,.012f),Cyan,Glow);
            elbows[i] = p.Joint("Elbow",arms[i],elbows[i]);
            elbows[i].localPosition = Vector3.down*UpperArm;

            // The four fingers curl towards the palm. The thumb crosses in front.
            p.Form(Suit,Cloth,16,new(-.099f,.019f,.039f),new(-.082f,.025f,.046f),
                new(-.048f,.025f,.044f),new(-.012f,.022f,.034f),new(.016f,.027f,.035f));
            for (int f=0;f<4;f++)
            {
                float z = -.032f+f*.021f;
                float end = -.117f-.009f*(f==0 ? 0 : f==2 ? 2 : 1);
                p.Sweep(new(s*.006f,-.077f,z),new(s*.012f,end,z),new(-s*.022f,end-.028f,z),
                    new(-s*.046f,end+.017f,z),Vector3.forward,.0104f,.012f,Ink,Cloth,.74f,6);
            }
            p.Sweep(new(0,-.029f,.029f),new(-s*.021f,-.05f,.052f),new(-s*.039f,-.065f,.036f),
                new(-s*.04f,-.092f,.019f),Vector3.right,.015f,.018f,Trim,Cloth,.62f);
            wrists[i] = p.Joint("Wrist",elbows[i],wrists[i]);
            wrists[i].localPosition = Vector3.down*Forearm;
        }

        void Leg(int i, int style, int cloth, bool broad)
        {
            int s = i*2-1;
            float width = broad ? .078f : .084f;
            p.Form(Suit,Cloth,20,new(-.462f,.027f,.032f),new(-.433f,.049f,.051f),
                new(-.398f,.052f,.056f,.002f),new(-.352f,.053f,.063f,.007f),
                new(-.308f,.059f,.071f,.01f),new(-.23f,.068f,.083f,.011f),
                new(-.157f,width-.005f,.092f,.008f),new(-.088f,width,.103f,-.002f),
                new(-.035f,width+.004f,.109f,-.011f),new(.013f,width-.004f,.095f,-.013f),
                new(.056f,.053f,.069f,-.012f));
            p.Form(Dark,Cloth,20,new(-.214f,.073f,.09f,.011f),new(-.174f,width,.096f,.008f));
            p.Form(Gold,Metal,20,new(-.183f,width,.097f,.008f),new(-.178f,width+.001f,.097f,.008f));
            p.Sweep(new(s*.068f,-.197f,.027f),new(s*.065f,-.262f,.03f),
                new(s*.054f,-.336f,.022f),new(s*.05f,-.395f,.01f),
                Vector3.forward,.012f,.006f,Trim,Metal,.2f);
            thighs[i] = p.Joint("Thigh",pelvis,thighs[i]);
            thighs[i].localPosition = Vector3.right*(s*hipWidth);

            p.Form(Suit,Cloth,18,new(-.428f,.032f,.043f),new(-.364f,.033f,.041f,-.003f),
                new(-.274f,.04f,.05f,-.011f),new(-.187f,.052f,.065f,-.014f),
                new(-.127f,.057f,.067f,-.015f),new(-.064f,.049f,.054f,-.008f),
                new(-.02f,.046f,.046f),new(.012f,.047f,.054f),new(.041f,.023f,.029f));
            p.Form(Trim,Metal,18,new(-.061f,.05f,.055f,-.005f),new(-.027f,.054f,.06f,.002f),
                new(.009f,.054f,.061f,.004f),new(.032f,.049f,.055f,.002f,tilt:s*.009f));
            p.Form(Gold,Metal,18,new(.026f,.051f,.056f,.003f,tilt:s*.009f),new(.032f,.05f,.057f,.003f,tilt:s*.009f));
            p.Form(style==1 ? cloth : Dark,Metal,18,new(-.32f,.04f,.05f,-.007f),new(-.177f,.056f,.068f,-.014f),
                new(-.128f,.061f,.07f,-.015f),new(-.088f,.057f,.064f,-.01f));
            p.Bead(new(0,-.16f,-.08f),new(.01f,.058f,.009f),Cyan,Glow);
            p.Form(accent,Cloth,18,new(-.365f,.04f,.049f),new(-.333f,.042f,.051f));
            shins[i] = p.Joint("Shin",thighs[i],shins[i]);
            shins[i].localPosition = Vector3.down*Femur;

            p.Form(Snow,Cloth,20,new(-Sole,.046f,.112f,.057f),new(-.084f,.054f,.13f,.059f),
                new(-.067f,.056f,.132f,.058f),new(-.063f,.054f,.128f,.056f));
            p.Form(Suit,Cloth,20,new(-.067f,.056f,.13f,.058f),new(-.043f,.053f,.127f,.057f),
                new(-.028f,.051f,.113f,.046f),new(-.016f,.048f,.084f,.018f),
                new(.015f,.044f,.061f,.002f),new(.067f,.041f,.05f));
            p.Form(cloth,Cloth,20,new(.03f,.046f,.059f),new(.049f,.045f,.056f));
            for (int k=0;k<3;k++)
            {
                float z = .063f+.022f*k, y = .014f-.016f*k;
                p.Sweep(new(-.039f,y-.025f,z),new(-.02f,y+.008f,z),new(.02f,y+.008f,z),
                    new(.039f,y-.025f,z),Vector3.forward,.006f,.003f,Trim,Cloth,1,5,6);
            }
            boots[i] = p.Joint("Boot",shins[i],boots[i]);
            boots[i].localPosition = Vector3.down*Tibia;
        }
    }
}
