using System;
using System.Collections.Generic;

namespace Soul
{
    // Grid, structure, visuals and navigation use the same floor plan.
    public sealed class Building
    {
        public readonly double X, Z, Half;
        public readonly int Floors, Style, FirstPanel;
        public double Roof { get { return Floors * District.Storey; } }
        public double StairX(int level) { return X - Half + 1.65 + 2.4 * (level % 2); }
        public int Direction(int level) { return level % 2 == 0 ? 1 : -1; }

        public Building(double x, double z, int floors, int style, int first)
        {
            X = x;
            Z = z;
            Half = floors < 3 ? 7 : (style % 2 == 0 ? 7.5 : 8);
            Floors = floors;
            Style = style;
            FirstPanel = first;
        }

        public void Construct(List<Block> fixedParts, List<Block> panels)
        {
            const double h = District.Storey, height = h - .25;
            double wing = Half - 1.5, mid = (Half + 1.5) * .5;
            int facade = District.Palette[Style];
            for (int level = 0; level < Floors; level++)
            {
                double bottom = level*h, y = bottom + height*.5, top = bottom+h;
                int dir = Direction(level);
                double sx = StairX(level);
                // One flight between each pair of landings. The upper slab leaves a full stairwell.
                for (int i = 0; i < 14; i++)
                    fixedParts.Add(new Block(new V(sx, bottom+.125+i*.25, Z+dir*(-2.6+i*.4)),
                        new V(2.4,.25,.4), District.Tread));
                for (int s = -1; s <= 1; s += 2)
                {
                    fixedParts.Add(new Block(new V(X,top-.125,Z+s*4.9),new V(Half*2,.25,4.2), District.Slab));
                    fixedParts.Add(new Block(new V(X+s*mid,y,Z+6.85),new V(wing,height,.3),facade));
                    fixedParts.Add(new Block(new V(X,bottom+2.95,Z+s*6.85),new V(3,.6,.3),District.Band));
                    if (level > 0)
                        fixedParts.Add(new Block(new V(X,bottom+.45,Z+s*6.85),new V(3,.9,.3),District.Band));
                }
                // Fixed access deck alongside the open flight. Destruction cannot cut off the stairs.
                double left = X - Half;
                double cut = sx - 1.2;
                fixedParts.Add(new Block(new V((cut+left)*.5,top-.125,Z),new V(cut-left,.25,5.6),District.Slab));
                double right = left+5.7;
                fixedParts.Add(new Block(new V((cut+2.4+right)*.5,top-.125,Z),
                    new V(right-cut-2.4,.25,5.6),District.Slab));
                // Each storey has four independently removable wall sections and one floor tile.
                panels.Add(new Block(new V(left+.15,y,Z),new V(.3,height,14),facade));
                panels.Add(new Block(new V(X-mid,y,Z-6.85),new V(wing,height,.3),facade));
                panels.Add(new Block(new V((right+X+Half)*.5,top-.125,Z),new V(X+Half-right,.25,5.6),District.Slab));
                panels.Add(new Block(new V(X+mid,y,Z-6.85),new V(wing,height,.3),facade));
                panels.Add(new Block(new V(X+Half-.15,y,Z),new V(.3,height,14),facade));
                // A short service partition separates the hall from the room on each level.
                fixedParts.Add(new Block(new V(X+Half-2.2,bottom+1.25,Z+3.6),new V(4.4,2.5,.22),District.Partition));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                fixedParts.Add(new Block(new V(X,Roof+.27,Z+6.91*s),new V(Half*2,.54,.18),District.Parapet));
                fixedParts.Add(new Block(new V(X+(Half-.09)*s,Roof+.27,Z),new V(.18,.54,14),District.Parapet));
            }
            fixedParts.Add(new Block(new V(X+Half-2.45,Roof+.65,Z+5.2),new V(3.4,1.3,1.8),District.Vent));
        }
    }

    public static class District
    {
        public const double Edge = 69, Storey = 3.5;
        public const int Pitch = 22, DamageWords = 8;
        public const int Tread = 0x6c8395, Slab = 0xc4cbd0, Parapet = 0x98abb7, Vent = 0x8397a4,
            Band = 0x475b72, Partition = 0x95afb2, Planter = 0x657e83, Pole = 0x50616a, Fence = 0x566c7b;
        public static readonly int[] Palette = { 0xe7dfcc, 0xb8ccd5, 0xdabda6, 0xd4dfd6, 0xe1e4eb, 0xc1c2d4 };
        public static readonly Block[] Streets, Panels;
        public static readonly Building[] Buildings;
        public static readonly V[] Starts, Parks;
        static readonly int[,] Levels = {
            { 2,2,3,0,2,2 }, { 2,0,4,5,3,2 }, { 3,4,3,6,3,2 },
            { 2,3,5,3,4,3 }, { 2,3,4,4,0,2 }, { 2,2,0,3,2,2 }
        };

        static District()
        {
            var blocks = new List<Block>();
            var panels = new List<Block>();
            var lots = new List<Building>();
            var parks = new List<V>();
            var starts = new List<V>();
            blocks.Add(new Block(new V(0,-.5,0),new V(Edge*2,1,Edge*2),0x475368));
            for (int s = -1; s <= 1; s += 2)
            {
                blocks.Add(new Block(new V((Edge-.2)*s,2,0),new V(.4,4,Edge*2),Fence));
                blocks.Add(new Block(new V(0,2,(Edge-.2)*s),new V(Edge*2,4,.4),Fence));
            }
            for (int row = 0; row < 6; row++)
                for (int col = 0; col < 6; col++)
                {
                    int floors = Levels[row,col];
                    double x = (col-2.5)*Pitch, z = (row-2.5)*Pitch;
                    if (floors == 0)
                    {
                        parks.Add(new V(x,0,z));
                        for (int s = -1; s <= 1; s += 2)
                            for (int k = -1; k <= 1; k += 2)
                            {
                                blocks.Add(new Block(new V(x+s*5,.55,z+k*5),new V(3,1.1,3),Planter));
                                blocks.Add(new Block(new V(x+s*5,2.25,z+k*5),new V(.45,2.3,.43),0x654c41));
                            }
                    }
                    else
                    {
                        var lot = new Building(x,z,floors,(row*5+col*3+floors)%Palette.Length,panels.Count);
                        lots.Add(lot);
                        lot.Construct(blocks,panels);
                    }
                    blocks.Add(new Block(new V(x-8.4,3.7,z+8.1),new V(.22,7.4,.22),Pole));
                    if ((row+col)%2 == 0) starts.Add(new V(x,0,z-9.6));
                    else starts.Add(new V(x+9.6,0,z));
                }
            Streets = blocks.ToArray();
            Panels = panels.ToArray();
            Buildings = lots.ToArray();
            Parks = parks.ToArray();
            Starts = starts.FindAll(Free).ToArray();
            if (Panels.Length > DamageWords*64) throw new InvalidOperationException("District exceeds packet budget");
        }

        public static bool Free(V p)
        {
            foreach (var group in new[] { Streets, Panels })
                foreach (var b in group)
                    if (b.Max.Y > p.Y && b.Min.Y < p.Y + Motor.Standing && b.OverlapsXZ(p, Motor.Radius)) return false;
            return Math.Abs(p.X) < Edge && Math.Abs(p.Z) < Edge;
        }
    }
}
