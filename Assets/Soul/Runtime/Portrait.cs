using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    sealed partial class Runner
    {
        // The portrait shader paints the features in this joint's local XY plane.
        // Keep the cheek and forehead loops continuous across the centre line.
        void Portrait(int skin, int style, int hair, int face)
        {
            // Jaw angle, chin, lips, cheeks and the recessed eye line.
            p.Form(skin,(byte)(FaceBase+face),64,
                new(-.13f,.017f,.018f,.068f),new(-.125f,.039f,.035f,.055f),
                new(-.11f,.065f,.058f,.037f),new(-.094f,.081f,.079f,.017f),
                new(-.082f,.089f,.089f,.014f),new(-.074f,.092f,.093f,.013f),
                new(-.066f,.095f,.094f,.012f),new(-.056f,.098f,.096f,.009f,ridge:.004f),
                new(-.049f,.101f,.099f,.007f,ridge:.014f),new(-.043f,.103f,.101f,.006f,ridge:.023f),
                new(-.036f,.106f,.104f,.004f,ridge:.022f),new(-.021f,.11f,.108f,.002f,ridge:.011f),
                new(-.006f,.111f,.106f,.001f,ridge:.008f),new(.013f,.112f,.109f,.001f,ridge:.005f),
                new(.027f,.113f,.114f,.001f,ridge:.002f),new(.055f,.114f,.115f),
                new(.085f,.106f,.108f),new(.118f,.08f,.082f),new(.135f,.034f,.045f));
            for (int s=-1;s<=1;s+=2)
            {
                p.Bead(new(s*.111f,-.033f,-.002f),new(.019f,.032f,.018f),skin,Skin);
                p.Bead(new(s*.124f,-.054f,.009f),new(.008f,.008f,.008f),Gold,Metal);
                p.Form(Gold,Metal,8,new(-.117f,.001f,.001f,.01f,s*.124f),
                    new(-.092f,.009f,.008f,.01f,s*.124f),new(-.057f,.002f,.002f,.01f,s*.124f));
                p.Bead(new(s*.124f,-.091f,.016f),new(.004f,.01f,.004f),Cyan,Glow);
            }
            int shade = Tint(hair,.74f);
            p.Form(shade,Locks,32,new(-.116f,.05f,.054f,-.053f),new(-.07f,.104f,.073f,-.06f),
                new(-.01f,.128f,.093f,-.055f),new(.073f,.126f,.107f,-.035f),
                new(.123f,.094f,.079f,-.026f),new(.15f,.03f,.03f,-.015f));
            p.Form(hair,Locks,36,new(.054f,.12f,.122f),new(.068f,.131f,.135f,-.006f),
                new(.099f,.12f,.127f,-.01f),new(.133f,.092f,.096f,-.012f),
                new(.154f,.055f,.06f,-.013f),new(.163f,.009f,.012f,-.012f));

            // Stagger the back layers so the silhouette also reads in chase view.
            bool bob = style == 1;
            for (int k=-7;k<=7;k++)
            {
                float a = k*.219f;
                Vector3 radial = new(Mathf.Sin(a),0,-Mathf.Cos(a));
                Vector3 side = new(Mathf.Cos(a),0,Mathf.Sin(a));
                float end = (bob ? -.185f : -.116f) + .018f*Mathf.Cos(k*2.6f);
                float flare = bob ? .125f : .15f + .022f*Mathf.Sin(5*k);
                p.Sweep(Vector3.up*.14f+radial*.055f,Vector3.up*.095f+radial*.192f,
                    Vector3.up*(end*.72f)+radial*(bob ? .172f : .128f)-side*.024f,
                    radial*flare+Vector3.up*end+side*.016f,side,.04f,.019f,
                    Tint(hair,.91f+.08f*Mathf.Sin(2*k)),Locks,steps:12);
                p.Sweep(Vector3.up*.158f+radial*.022f,Vector3.up*.137f+radial*.145f+side*.052f,
                    radial*.157f+side*.025f,radial*(bob ? .154f : .179f)+Vector3.up*(end*.51f)-side*.013f,
                    side,.032f,.016f,Tint(hair,1.06f+.08f*Mathf.Cos(k*3)),Locks,steps:12);
            }
            for (int s=-1;s<=1;s+=2)
            {
                p.Sweep(new(.01f,.146f,.021f),new(s*.131f,.128f,.088f),new(s*.123f,.025f,.041f),
                    new(s*.153f,bob ? -.178f : -.084f,.065f),Vector3.forward,.047f,.022f,hair,Locks,steps:14);
                p.Sweep(new(s*.054f,.126f,.083f),new(s*.118f,.057f,.096f),new(s*.091f,-.027f,.065f),
                    new(s*.113f,style==0 ? -.067f : -.141f,.091f),new(.55f,0,-s),.023f,.013f,
                    Tint(hair,1.1f),Locks,steps:14);
            }
            // Swept fringe. Shorter tips above the irises keep all three faces readable.
            void Fringe(float x, float y, float z, float curl, float width, float value)
            {
                p.Sweep(new(-.023f,.147f,.05f),new(x*.85f+curl,.131f,.136f),
                    new(x+curl,.053f,z+.021f),new(x,y,z),Vector3.right,width,.014f,
                    Tint(hair,value),Locks,steps:14, sides:10);
            }
            Fringe(-.108f,-.007f,.073f,-.009f,.034f,.98f);
            Fringe(-.064f,.029f,.114f,-.012f,.031f,1.12f);
            Fringe(-.031f,.017f,.126f,-.025f,.021f,1.03f);
            Fringe(.115f,-.006f,.085f,-.007f,.036f,1.02f);
            Fringe(.081f,.023f,.111f,-.018f,.035f,1.14f);
            Fringe(.049f,.039f,.138f,-.041f,.036f,1.06f);
            Fringe(.009f,-.001f,.132f,-.031f,.023f,1.17f);
            Fringe(-.016f,.025f,.144f,-.025f,.013f,1.25f);
            // Thin flyaways break up the larger locks around the temples.
            p.Sweep(new(-.024f,.147f,.046f),new(-.084f,.122f,.135f),
                new(-.085f,.054f,.118f),new(-.044f,.026f,.123f),Vector3.right,.006f,.004f,
                Tint(hair,1.34f),Locks,steps:14);
            p.Sweep(new(-.016f,.153f,.05f),new(.038f,.116f,.148f),
                new(.081f,.062f,.142f),new(.094f,.013f,.1f),Vector3.right,.006f,.004f,
                Tint(hair,1.23f),Locks,steps:14);
            for (int s=-1;s<=1;s+=2)
                p.Sweep(new(s*.053f,.118f,.078f),new(s*.153f,.085f,.061f),
                    new(s*.092f,-.04f,.094f),new(s*.136f,-.096f,.043f),
                    Vector3.forward,.006f,.004f,Tint(hair,1.28f),Locks,steps:16);
            if (style==2)
            {
                p.Bead(new(0,.114f,-.132f),new(.049f,.046f,.053f),Gold,Metal);
                for (int k=-3;k<=3;k++)
                {
                    float x = .018f*k;
                    p.Sweep(new(0,.123f,-.152f),new(x,.225f,-.287f),
                        new(x*2,-.206f,-.206f),new(x-.053f,-.309f+.012f*k*k,-.344f+.022f*k),
                        Vector3.right,.04f,.038f,Tint(hair,1+.07f*k),Locks,steps:18);
                }
            }
            if (style==0)
                p.Sweep(new(-.044f,.141f,.012f),new(.022f,.213f,-.009f),new(.079f,.19f,-.016f),
                    new(.088f,.157f,.011f),Vector3.forward,.014f,.006f,hair,Locks,steps:12);

            // Compass pin on the character's left temple.
            Vector3 pin = new(-.108f,.062f,.105f);
            for (int s=-1;s<=1;s+=2)
            {
                Vector3 tip = pin + new Vector3(.012f*s,.029f*s,0);
                p.Sweep(pin,Vector3.Lerp(pin,tip,.3f),Vector3.Lerp(pin,tip,.7f),tip,Vector3.right,.009f,.006f,Gold,Metal,.05f,3);
                tip = pin + new Vector3(.019f*s,-.008f*s,-.011f*s);
                p.Sweep(pin,Vector3.Lerp(pin,tip,.3f),Vector3.Lerp(pin,tip,.7f),tip,Vector3.up,.007f,.005f,Gold,Metal,.05f,3);
            }
            p.Bead(pin+Vector3.forward*.006f,new(.005f,.006f,.004f),Cyan,Glow);
        }
    }
}
