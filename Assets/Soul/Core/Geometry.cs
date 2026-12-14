using System;

namespace Soul
{
    public struct V
    {
        public readonly double X, Y, Z;
        public V(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static readonly V Up = new V(0, 1, 0);
        public static readonly V Right = new V(1, 0, 0);
        public static readonly V Ahead = new V(0, 0, 1);
        public static V operator +(V a, V b) { return new V(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V operator -(V a, V b) { return new V(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V operator *(V a, double k) { return new V(a.X * k, a.Y * k, a.Z * k); }
        public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public V Unit { get { double n = Length; return n == 0 ? this : this * (1 / n); } }
        public V Cross(V a) { return new V(Y * a.Z - Z * a.Y, Z * a.X - X * a.Z, X * a.Y - Y * a.X); }
        public double Dot(V a) { return X * a.X + Y * a.Y + Z * a.Z; }
        public V Turn(double radians)
        {
            double s = Math.Sin(radians), c = Math.Cos(radians);
            return new V(X * c + Z * s, Y, Z * c - X * s);
        }
    }

    // Axis-aligned pieces are shared by the course, movement and camera.
    public struct Block
    {
        public readonly V Center, Size, Min, Max;
        public readonly int Color;
        public Block(V center, V size, int color)
        {
            Center = center;
            Size = size;
            Min = center - size * 0.5;
            Max = center + size * 0.5;
            Color = color;
        }
        public bool OverlapsXZ(V p, double r)
        {
            return p.X + r > Min.X && p.X - r < Max.X && p.Z + r > Min.Z && p.Z - r < Max.Z;
        }

        // Intersect a segment against the box expanded by the camera's safety margin.
        public double CameraFraction(V eye, V offset)
        {
            double first = 0, last = 1;
            return Slab(eye.X, offset.X, Min.X, Max.X, ref first, ref last) &&
                   Slab(eye.Y, offset.Y, Min.Y, Max.Y, ref first, ref last) &&
                   Slab(eye.Z, offset.Z, Min.Z, Max.Z, ref first, ref last) ? first : 1;
        }

        static bool Slab(double origin, double delta, double min, double max, ref double first, ref double last)
        {
            const double margin = 0.14;
            min -= margin;
            max += margin;
            if (Math.Abs(delta) < 1e-8) return origin >= min && origin <= max;
            double a = (min - origin) / delta, b = (max - origin) / delta;
            first = Math.Max(first, Math.Min(a, b));
            last = Math.Min(last, Math.Max(a, b));
            return first <= last;
        }
    }
}
