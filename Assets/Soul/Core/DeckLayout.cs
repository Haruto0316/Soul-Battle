namespace Soul
{
    public interface IScenery
    {
        void Box(float x, float y, float z, float width, float height, float depth, int color, float roll = 0);
        void Beam(V a, V b, float width, float height, int color);
    }

    // Decorative surfaces are drawn separately from the playable blocks.
    public static class DeckLayout
    {
        const int Ink = 0x172942, Snow = 0xf3f6ee, Orange = 0xff632d, Cyan = 0x5afffa, Dark = 0x293f59;

        public static void Deck(IScenery p)
        {
            const int lane = 0x506984;
            p.Box(0, .002f, 19, 9, .004f, 52, lane);
            for (int z = -7; z < 46; z += 3)
            {
                p.Box(0, .005f, z, 28, .002f, .025f, 0x405670);
                for (int s = -1; s <= 1; s += 2)
                {
                    p.Box(s * 3.64f, .009f, z + .5f, .11f, .004f, 1.84f, Snow);
                    p.Box(s * 4.8f, .007f, z + .5f, .31f, .004f, .14f, Ink);
                    p.Box(s * 14.1f, .70f, z, .22f, 1.39f, .24f, Dark);
                    p.Box(s * 14.15f, 1.28f, z, .22f, .17f, .25f, Orange);
                }
            }
            foreach (int s in new[] { -1, 1 })
            {
                p.Box(s * 4.29f, .009f, 19, .19f, .004f, 52, Orange);
                p.Box(s * 4.08f, .009f, 19, .044f, .004f, 52, Snow);
                p.Box(s * 12.7f, .004f, 19, .08f, .004f, 52, Snow);
                p.Box(s * 14.5f, 1.22f, 19, .62f, .05f, 53, Snow);
                for (int j = 0; j < 3; j++)
                {
                    float top = new[] { .66f, 1.5f, 2.5f }[j];
                    p.Box(s * 10, top - .13f, 3.99f + j * 4, 4, .14f, .03f, Orange);
                    p.Box(s * 8, top - .13f, 6 + j * 4, .025f, .14f, 4, Snow);
                }
                for (int i = 0; i < 10; i++)
                    p.Box(s * 7.49f, 1.67f, 23.5f + i, .06f, 2.9f, .8f, 0x486b87);
                p.Box(s * 10, 3.32f, 28, 5.04f, .16f, 10.03f, Orange);
                p.Box(s * 10, 1.87f, 22.99f, 4.36f, 1.5f, .06f, Ink);
                for (int i = 0; i < 5; i++)
                    p.Box(s * 10, 1.32f + i * .27f, 22.91f, 4.32f, .09f, .2f, 0x738ea7);
            }
            for (int i = 0; i < 16; i++)
                p.Box(i * .46f - 3.44f, .014f, 35 + i % 2 * .46f, .46f, .004f, .46f, Snow);
            foreach (float z in new[] { 3.4f, 4.45f, 13.7f, 14.75f, 25, 26.05f, 27.1f, 31 })
                foreach (int s in new[] { -1, 1 })
                    p.Beam(new V(0, .014f, z), new V(s * .95f, .014f, z - .54f), .3f, .004f, Snow);
        }

        public static void Markers(IScenery p)
        {
            foreach (int s in new[] { -1, 1 })
            {
                p.Box(s * 3.7f, .46f, 9, .58f, .94f, .75f, Ink);
                p.Box(s * 3.7f, .78f, 8.61f, .43f, .12f, .04f, Cyan);
                p.Box(s * 3.73f, 1.35f, 17.48f, .47f, 2.7f, .07f, Orange);
                p.Box(s * 3.73f, 1.20f, 17.43f, .39f, .65f, .035f, Snow);
                p.Box(s * 3.48f, 2.72f, 35, .08f, 5.44f, 1.04f, Cyan);
                p.Box(s * 3.8f, 1.16f, 34.38f, .62f, 2.32f, .08f, Orange);
                for (int i = 0; i < 4; i++)
                {
                    p.Box(s * (2.85f - .5f * i), .44f, 8.62f, .24f, .65f, .06f, Snow, -s * 29);
                    p.Box(s * (2.90f - .52f * i), 2, 17.46f, .26f, .77f, .06f, 0x74bfff, s * 29);
                }
                // Up and down chevrons on the jump and crouch obstacles.
                p.Box(s * .27f, .48f, 8.61f, .7f, .16f, .065f, Ink, -s * 31);
                p.Box(s * .31f, 1.97f, 17.44f, .8f, .2f, .065f, Snow, s * 32);
            }
            p.Box(0, .87f, 8.62f, 6.75f, .05f, .08f, Snow);
            p.Box(0, 1.29f, 17.46f, 6.94f, .11f, .09f, Cyan);
            for (int i = 0; i < 4; i++)
                p.Box(0, 1.232f, 18.1f + i * 1.23f, 6.8f, .01f, .09f, Cyan);
            p.Box(0, 5.345f, 34.38f, 4.1f, .54f, .10f, Ink);
            for (int i = 0; i < 13; i++)
                p.Box(i * .28f - 1.68f, 5.48f - i % 2 * .26f, 34.31f, .28f, .26f, .05f, Snow);
        }

        public static void Skyline(IScenery p)
        {
            var rng = new System.Random(316);
            p.Box(0, -19, 0, 480, 2, 480, 0x37b3d0);
            for (int i = 0; i < 135; i++)
            {
                float x = rng.Next(-135, 136), z = rng.Next(-104, 166);
                if (System.Math.Abs(x) < 27 && z > -24 && z < 63) continue;
                float w = rng.Next(6, 15), h = rng.Next(17, 57);
                if (System.Math.Abs(x) < 19 || System.Math.Abs(x) < 45 && z < 50) h *= .55f;
                float top = h - 18;
                int color = i % 3 == 0 ? 0x7897b2 : i % 3 == 1 ? 0xe3ebec : 0xb7cddc;
                p.Box(x, h / 2 - 18, z, w, h, w, color);
                p.Box(x, top + .6f, z, w * .73f, 1.2f, w * .64f, 0x91afbf);
                if (i % 5 == 0) p.Box(x + 1, top + 3, z, .2f, 6, .2f, Dark);
                for (float floor = top - 1.8f; floor > -10; floor -= 2.8f)
                    p.Box(x, floor, z, w + .07f, 1.36f, w + .07f, i % 2 == 0 ? 0x507598 : 0x6494b6);
                for (int s = -1; s <= 1; s += 2)
                    p.Box(x + s * (w / 2 - .34f), top / 2 - 5, z, .56f, top + 10, w + .12f, color);
            }
            // Elevated tracks encircle the deck. Pylons stay outside the playable area.
            for (int i = -8; i <= 8; i++)
                p.Box(i * 12, -7, 62, 1.28f, 19, 2, 0x83a0b3);
            p.Box(0, 2.4f, 62, 206, 1.38f, 4, 0xb3c3ce);
            p.Box(0, 2.53f, 59.9f, 206, .35f, .28f, Orange);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -22 : 35;
                float z = i == 0 ? 47 : 76;
                p.Box(x, 4, z, 1.7f, 45, 1.9f, Orange);
                p.Box(x, 26.5f, z, 1.7f, 2, 1.92f, Snow);
                p.Box(x + 3, 21.5f, z, 27, .97f, 1.26f, Orange);
                p.Beam(new V(x, 27, z), new V(x + 15, 22, z), .14f, .14f, Dark);
                p.Beam(new V(x, 27, z), new V(x - 10, 22, z), .14f, .14f, Dark);
                p.Box(x - 8, 20, z, 4, 2.2f, 2.4f, Dark);
                p.Box(x + 2, 20, z, 2.8f, 2.5f, 2.4f, Snow);
                p.Box(x + 2, 20.2f, z, 2.88f, 1.3f, 2.52f, Dark);
                p.Box(x + 12, 18, z, .08f, 7, .08f, Ink);
                p.Box(x + 12, 14.5f, z, .7f, 1, .7f, Orange);
            }
        }
    }
}
