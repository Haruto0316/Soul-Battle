using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    sealed class DistrictView
    {
        readonly Transform deck, harbor, city;
        readonly Transform[] panels = new Transform[District.Panels.Length];
        static readonly int[] Accents = { 0x198c88, 0x306bb2, 0xc75136, 0x528555, 0x1c799d, 0xb86a3b };
        CityMatch last;
        int revision;

        public DistrictView(Parts p, Transform parent)
        {
            deck = parent.Find("Flight deck");
            harbor = parent.Find("Distant harbor");
            city = new GameObject("Tide Square").transform;
            city.SetParent(parent, false);
            foreach (var b in District.Streets)
                p.Box(Point(b.Center), Point(b.Size), Quaternion.identity, b.Color);
            Roads(p);
            p.Build("Streets", city);
            foreach (var lot in District.Buildings)
            {
                Interior(p, lot);
                p.Build("Building " + lot.FirstPanel, city);
                for (int floor = 0; floor < lot.Floors; floor++)
                for (int part = 0; part < 5; part++)
                {
                    int i = lot.FirstPanel + floor*5 + part;
                    var b = District.Panels[i];
                    var c = Point(b.Center);
                    p.Box(c, Point(b.Size), Quaternion.identity, b.Color);
                    if (part == 2)
                    {
                        p.Box(c.x,c.y-.14f,c.z,2.2f,.04f,.18f,Snow);
                        for (int j = -1; j <= 1; j++)
                            p.Box(c.x,c.y+.127f,c.z+1.55f*j,(float)b.Size.X,.005f,.024f,0x99aeb9);
                    }
                    else
                    {
                        bool side = part == 0 || part == 4;
                        Facade(p, lot, floor, c, side ? (part == 0 ? -90 : 90) : 180,
                            (float)(side ? b.Size.Z : b.Size.X));
                    }
                    panels[i] = p.Build("Panel " + i, city);
                }
            }
            city.gameObject.SetActive(false);
        }

        public void Show(CityMatch match)
        {
            bool active = match != null;
            if (active != city.gameObject.activeSelf)
            {
                deck.gameObject.SetActive(!active);
                harbor.gameObject.SetActive(!active);
                city.gameObject.SetActive(active);
            }
            if (!active || (match == last && revision == match.Revision)) return;
            last = match;
            revision = match.Revision;
            for (int i = 0; i < panels.Length; i++) panels[i].gameObject.SetActive(!match.Removed(i));
        }

        // Details belong to the same mesh as the wall, so openings never leave floating panes.
        static void Facade(Parts p, Building lot, int floor, Vector3 center, int yaw, float width)
        {
            Quaternion rot = Quaternion.Euler(0,yaw,0);
            Vector3 At(float x, float y, float z) => center + rot * new Vector3(x,y-1.625f,z);
            void Bar(float x, float y, float z, float w, float h, float d, int color) =>
                p.Box(At(x,y,z),new Vector3(w,h,d),rot,color);
            bool shop = floor == 0 && lot.Floors > 2;
            bool office = lot.Floors >= 4;
            int accent = Accents[lot.Style];
            int count = width > 8 ? 5 : 2;
            float spacing = (width-.7f)/count;
            float w = spacing - (office ? .11f : .51f), h = shop ? 2.05f : office ? 1.6f : 1.37f;
            float y = shop ? 1.37f : 1.77f;
            Bar(0,.17f,.01f,width,.34f,.34f,0x718191);
            Bar(0,3.07f,0,width,.34f,.39f,shop ? accent : 0x82929e);
            if (shop)
            {
                Bar(0,2.8f,.36f,width,.23f,.86f,accent);
                Bar(0,2.68f,.76f,width,.08f,.06f,Snow);
                for (int j = -1; j <= 1; j++) Bar(j*.32f,2.84f,.8f,.21f,.13f,.03f,Snow);
            }
            for (int i = 0; i < count; i++)
            {
                float x = (i-(count-1)*.5f)*spacing;
                Bar(x,y,.01f,w+.12f,h+.14f,.37f,Dark);
                Bar(x,y,.014f,w,h,.38f,office ? 0x386286 : 0x457795);
                Bar(x,y+h*.29f,.018f,w,h*.42f,.39f,office ? 0x6aa9c6 : 0x92c8d7);
                Bar(x,y,.021f,.055f,h,.41f,0xc2d1d6);
                Bar(x,y-h*.5f-.08f,.23f,w+.25f,.09f,.28f,Snow);
                if (office || shop) continue;
                Bar(x,y-.18f,.32f,w+.19f,.068f,.06f,Dark);
                for (int j = -1; j <= 1; j++) Bar(x+j*w*.43f,y-.44f,.32f,.05f,.54f,.05f,Dark);
            }
        }

        static void Interior(Parts p, Building b)
        {
            float x = (float)b.X, z = (float)b.Z, half = (float)b.Half, roof = (float)b.Roof;
            int accent = Accents[b.Style];
            for (int f = 0; f < b.Floors; f++)
            {
                float y = (float)(f*District.Storey), sx = (float)b.StairX(f);
                int dir = b.Direction(f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Facade(p,b,f,new Vector3(x+s*(half+1.5f)*.5f,y+1.625f,z+6.85f),0,half-1.5f);
                    p.Box(x+s*1.45f,y+1.33f,z+dir*6.85f,.11f,2.66f,.36f,Dark);
                    p.Box(x,y+2.93f,z+s*7.015f,2.96f,.46f,.06f,f == 0 ? Orange : accent);
                    if (f == 0)
                    {
                        p.Box(x,2.65f,z+s*7.25f,3.18f,.12f,.9f,Dark);
                        p.Box(x,2.58f,z+s*7.55f,2.62f,.035f,.09f,Snow);
                        for (int j = -1; j <= 1; j++) p.Box(x+j*.31f,2.94f,z+s*7.06f,.16f,.31f,.04f,Snow,-24);
                    }
                    p.Box(x,y+3.21f,z+s*4.8f,1.9f,.08f,.24f,Snow);
                    p.Box(x+half-2.2f,y+1.9f,z+3.6f+s*.12f,4.4f,.24f,.04f,accent);
                    p.Box(x+half-2.2f,y+1.25f,z+3.6f+s*.13f,1.7f,.74f,.04f,Dark);
                }
                // Recessed lane with amber stair noses and a painted chevron on each landing.
                for (int i = 0; i < 14; i++)
                {
                    float tread = y+(i+1)*.25f, tz = z+dir*(-2.6f+i*.4f);
                    p.Box(sx,tread,tz-dir*.16f,2.36f,.018f,.079f,0xffb341);
                    for (int s = -1; s <= 1; s += 2)
                        p.Box(sx+s*1.09f,tread-.12f,tz,.16f,.259f,.414f,0xff9931);
                }
                float entry = z-dir*4.45f;
                p.Box(sx,y+.013f,entry,1.75f,.017f,2.08f,0xd96a29);
                for (int j = 0; j < 2; j++)
                    for (int s = -1; s <= 1; s += 2)
                        p.Beam(new Vector3(sx+s*.57f,y+.03f,entry+dir*(j*.65f-.59f)),
                            new Vector3(sx,y+.03f,entry+dir*(j*.65f-.22f)),.16f,.013f,Snow);
                p.Box((x+sx)*.5f,y+.012f,entry,x-sx,.012f,.13f,0xfc9a38);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                p.Box(x,roof+.55f,z+s*6.91f,half*2,.082f,.28f,Snow);
                p.Box(x+s*(half-.09f),roof+.55f,z,.28f,.082f,14,Snow);
            }
            // Outline the exit on all four sides so the opening is easy to find from above.
            float hole = (float)b.StairX(b.Floors-1);
            for (int s = -1; s <= 1; s += 2)
            {
                p.Box(hole+s*1.29f,roof+.01f,z,.17f,.017f,5.94f,Orange);
                p.Box(hole,roof+.01f,z+s*2.89f,2.4f,.017f,.17f,Orange);
            }
            float vent = x+half-2.45f;
            p.Box(vent,roof+1.3f,z+5.2f,3.51f,.1f,1.93f,0xd9e2dd);
            for (int s = -1; s <= 1; s += 2)
            {
                p.Box(vent+s*.78f,roof+1.36f,z+5.2f,1.17f,.027f,1.16f,Dark);
                for (int j = -2; j <= 2; j++)
                    p.Box(vent+s*.78f,roof+1.38f,z+5.2f+j*.21f,1.18f,.03f,.067f,0x91a0af);
            }
            for (int i = 0; i < 6; i++) p.Box(vent,roof+.29f+i*.142f,z+4.29f,2.97f,.077f,.045f,Dark);
        }

        static void Roads(Parts p)
        {
            const int pitch = District.Pitch;
            for (int axis = 0; axis < 2; axis++)
            {
                Quaternion rot = Quaternion.Euler(0,90*axis,0);
                void Paint(float x, float z, float w, float d, int color) =>
                    p.Box(rot*new Vector3(x,.009f,z),new Vector3(w,.01f,d),rot,color);
                for (int i = -3; i <= 3; i++)
                for (int j = -3; j < 3; j++)
                {
                    float x = i*pitch, z = (j+.5f)*pitch;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Paint(x+2.13f*s,z,.097f,15.9f,0xe6ede6);
                        Paint(x,z+s*6.12f,4.25f,.16f,Snow);
                        for (int k = -3; k <= 3; k++) Paint(x+k*.55f,z+s*7.2f,.32f,1.28f,Snow);
                    }
                    for (int k = -1; k <= 1; k++) Paint(x,z+k*3.6f,.11f,1.98f,i == 0 ? 0xf6b744 : Snow);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    p.Box(rot*new Vector3(0,3.53f,side*68.58f),new Vector3(137,.15f,.12f),rot,Cyan);
                    for (int i = -8; i <= 8; i++)
                        p.Box(rot*new Vector3(i*8,2,side*68.57f),new Vector3(.38f,4,.14f),rot,Dark);
                }
            }
            for (int i = -3; i < 3; i++)
            for (int j = -3; j < 3; j++)
            {
                float x = (i+.5f)*pitch, z = (j+.5f)*pitch;
                p.Box(x,.002f,z,17,.01f,17,0xc0c7c8);
                p.Box(x,.007f,z,16.62f,.009f,16.62f,0x9ca7ae);
                float pole = x-8.4f;
                p.Box(pole,6.85f,z+8.1f,1.75f,.13f,.16f,Dark);
                p.Box(pole,5.2f,z+8.1f,.61f,.81f,.54f,0x879197);
                for (int k = 0; k < 4; k++) p.Box(pole,.54f+k*.25f,z+8.1f,.24f,.12f,.24f,0xfbbc35);
                if (j == 2) continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 Line(int k) => new(pole+s*.69f,7-.76f*Mathf.Sin(k*Mathf.PI/6),z+8.1f+k*pitch/6f);
                    for (int k = 0; k < 6; k++) p.Beam(Line(k),Line(k+1),.034f,.035f,Ink);
                }
            }
            foreach (var park in District.Parks)
            {
                Vector3 c = Point(park);
                p.Box(c.x,.016f,c.z,15,.009f,15,0x77ae72);
                p.Box(c.x,.021f,c.z,15,.01f,2.5f,0xd2c7ae);
                p.Box(c.x,.023f,c.z,2.5f,.012f,15,0xd2c7ae);
                for (int s = -1; s <= 1; s += 2)
                for (int t = -1; t <= 1; t += 2)
                {
                    Vector3 trunk = c + new Vector3(s*5,0,t*5);
                    p.Box(trunk.x,1.09f,trunk.z,3.06f,.1f,3.06f,Snow);
                    for (int a = -1; a <= 1; a++)
                        p.Box(trunk+new Vector3(a,4.5f-Mathf.Abs(a),.44f*a*t),new Vector3(2.7f,2.9f,2.6f),
                            Quaternion.Euler(a*16,33*s,a*22),a == 0 ? 0x85c45f : 0x369367);
                }
            }
            // Continuous ridges beyond the fence, with one shared edge per pair of segments.
            p.Box(0,-1.6f,0,440,.5f,440,0x57896b);
            const int segments = 120;
            for (int ring = 0; ring < 3; ring++)
            {
                Vector3 Ridge(int i, bool summit)
                {
                    float angle = (i % segments)*Mathf.PI*2/segments;
                    float h = 9 + 9*ring + 4*Mathf.Sin(5*angle+2*ring) + 3*Mathf.Cos(9*angle-ring)
                        + 1.5f*Mathf.Sin(18*angle) + .9f*Mathf.Cos(37*angle+ring);
                    float radius = 100 + ring*46 + (summit ? 35 : 0);
                    return new Vector3(radius*Mathf.Sin(angle),summit ? h : -2,radius*Mathf.Cos(angle));
                }
                for (int i = 0; i < segments; i++)
                    p.Quad(Ridge(i,false),Ridge(i,true),Ridge(i+1,true),Ridge(i+1,false),
                        ring == 0 ? 0x418464 : ring == 1 ? 0x347479 : 0x3b6582);
            }
        }
    }
}
