using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // Static blocks are batched. Each removable panel owns its trim and window mesh.
    sealed class DistrictView
    {
        readonly Transform deck, harbor, city;
        readonly Transform[] panels = new Transform[District.Panels.Length];
        ulong last = ulong.MaxValue;

        public DistrictView(Parts p, Transform parent)
        {
            deck = parent.Find("Flight deck");
            harbor = parent.Find("Distant harbor");
            city = new GameObject("Tide Square").transform;
            city.SetParent(parent, false);
            foreach (var b in District.Streets)
                p.Box(Point(b.Center), Point(b.Size), Quaternion.identity, b.Color);
            Roads(p);
            p.Build("Arcades", city);
            Skyline(p);
            p.Build("Skyline", city);
            for (int i = 0; i < panels.Length; i++)
            {
                var b = District.Panels[i];
                var c = Point(b.Center);
                p.Box(c, Point(b.Size), Quaternion.identity, b.Color);
                if (b.Size.Y < 1)
                {
                    p.Box(c.x,4.01f,c.z,4.91f,.02f,4.91f,0xbeced2);
                    p.Box(c.x,3.69f,c.z,3,.03f,.08f,Cyan);
                    p.Box(c.x,4.03f,c.z,1.1f,.03f,.14f,Snow);
                }
                else if (b.Size.Z > 4)
                {
                    p.Box(c.x,.34f,c.z,.36f,.68f,10,Dark);
                    p.Box(c.x,3.55f,c.z,.55f,.3f,10,Ink);
                    for (int j = -2; j <= 2; j++)
                    {
                        p.Box(c.x,2.1f,c.z+j*1.86f,.35f,1.95f,1.68f,Ink);
                        p.Box(c.x,2.1f,c.z+j*1.86f,.36f,1.7f,1.5f,0x397395);
                        p.Box(c.x,2.6f,c.z+j*1.86f,.37f,.42f,1.5f,0x66a1bc);
                        p.Box(c.x,1.16f,c.z+j*1.86f,.42f,.06f,1.7f,Cyan);
                    }
                }
                else
                {
                    int accent = c.x*c.z > 0 ? Orange : 0x149dc6;
                    p.Box(c.x,.36f,c.z,3.2f,.72f,.36f,Dark);
                    p.Box(c.x,3.36f,c.z,3.2f,.65f,.44f,accent);
                    p.Box(c.x,2.1f,c.z,2.25f,1.17f,.34f,Ink);
                    p.Box(c.x,2.18f,c.z,1.98f,.82f,.36f,0x467b99);
                    p.Box(c.x,2.53f,c.z,2,.08f,.38f,Cyan);
                    for (int j = -1; j <= 1; j++)
                        p.Box(c.x+j*.37f,3.35f,c.z,.18f,.4f,.48f,Snow,-24);
                }
                panels[i] = p.Build("Panel " + i, city);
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
            if (!active || match.Broken == last) return;
            last = match.Broken;
            for (int i = 0; i < panels.Length; i++) panels[i].gameObject.SetActive(!match.Removed(i));
        }

        static void Roads(Parts p)
        {
            p.Box(0,.004f,0,13,.008f,13,0x91a6af);
            for (int i = 0; i < 4; i++)
            {
                var rot = Quaternion.Euler(0,i*90,0);
                void Mark(float x, float z, float w, float h, int color, float y = .014f) =>
                    p.Box(rot * new Vector3(x,y,z), new Vector3(w,.009f,h), rot, color);
                Mark(0,16.9f,6.4f,20.8f,0x33455e);
                Mark(0,26,54,2,Dark);
                for (int j = 0; j < 9; j++) Mark(0,10+1.8f*j,.09f,.89f,0xffb55a,.03f);
                for (int j = -4; j <= 4; j++) Mark(j*.62f,8,.37f,1.65f,Snow,.03f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Mark(s*2.98f,16.9f,.1f,20.8f,Snow,.03f);
                    Mark(s*4.9f,16.9f,3,20.8f,0xa4b7bf);
                    for (int j = 0; j < 12; j++) Mark(s*4.9f,7+j*1.8f,3,.04f,0x74899d,.03f);
                }
                Mark(0,3,5.9f,.12f,Snow);
                Mark(0,2.75f,1.6f,.15f,Orange);
                p.Box(rot*new Vector3(0,3.5f,27.58f), new Vector3(55,.18f,.12f), rot, Cyan);
                for (int j = -3; j <= 3; j++)
                {
                    p.Box(rot*new Vector3(j*8,2,27.56f),new Vector3(.55f,4,.18f),rot,Ink);
                    p.Box(rot*new Vector3(j*8,3.5f,27.48f),new Vector3(.58f,.58f,.12f),rot,Orange);
                }
            }
            p.Box(new Vector3(0,.025f,0),new Vector3(3.3f,.01f,3.3f),Quaternion.Euler(0,45,0),Ink);
            p.Box(new Vector3(0,.039f,0),new Vector3(2.55f,.01f,2.55f),Quaternion.Euler(0,45,0),Cyan);
            p.Box(new Vector3(0,.05f,0),new Vector3(2.13f,.01f,2.13f),Quaternion.Euler(0,45,0),Dark);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    p.Box(4.6f*x,1.22f,4.6f*z,3.03f,.06f,1.43f,Snow);
                    p.Box(4.6f*x,.83f,4.6f*z,3.04f,.12f,1.44f,Ink);
                    p.Box(23*x,1.87f,11*z,2.04f,.12f,5.04f,Orange);
                    for (int j = 0; j < 4; j++)
                    {
                        p.Box(18.45f*x,j+.94f,(7.5f+j*2.5f)*z,2.94f,.13f,2.54f,Orange);
                        for (int k = -1; k <= 1; k++)
                            p.Box(18.45f*x+k*.56f,j+.52f,(6.23f+j*2.5f)*z,.3f,.29f,.04f,Snow,45);
                    }
                }
        }

        static void Skyline(Parts p)
        {
            var rng = new System.Random(74);
            for (int i = 0; i < 4; i++)
            {
                var rot = Quaternion.Euler(0,i*90,0);
                for (int j = -5; j <= 5; j++)
                {
                    float h = rng.Next(9,39), x = j*10, z = rng.Next(39,55);
                    int color = j%2 == 0 ? 0xd6e1df : 0x68869d;
                    p.Box(rot*new Vector3(x,h/2,z), new Vector3(8,h,9), rot,color);
                    p.Box(rot*new Vector3(x,h+.6f,z), new Vector3(6,1.2f,6), rot,Dark);
                    for (float y = h-1.5f; y > 2; y -= 2.65f)
                        p.Box(rot*new Vector3(x,y,z),new Vector3(8.1f,1.45f,9.1f),rot,0x3d6487);
                    p.Box(rot*new Vector3(x-2.85f,h*.5f,z-4.5f),new Vector3(.68f,h,.42f),rot,color);
                    p.Box(rot*new Vector3(x,h+2,z),new Vector3(.2f,5,.2f),rot,Dark);
                    Vector3 tree = rot*new Vector3(j*6,0,30);
                    p.Box(tree+Vector3.up*3, new Vector3(.42f,6,.42f),rot,Ink);
                    for (int t = -1; t <= 1; t++)
                        p.Box(tree+rot*new Vector3(t*1.2f,6-Mathf.Abs(t)+rng.Next(0,2),0),
                            new Vector3(3.1f,3.3f,3), Quaternion.Euler(12,j*26,t*22), t == 0 ? 0x58bba0 : 0x247e74);
                }
                p.Box(rot*new Vector3(0,8.2f,36),new Vector3(73,1.1f,3),rot,0x9bafc5);
                p.Box(rot*new Vector3(0,8.55f,34.46f),new Vector3(73,.32f,.1f),rot,Orange);
                for (int j = -2; j <= 2; j++)
                    p.Box(rot*new Vector3(15*j,4,36),new Vector3(1,8,1),rot,Dark);
            }
        }
    }
}
