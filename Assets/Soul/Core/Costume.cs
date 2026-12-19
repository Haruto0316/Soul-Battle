using System;

namespace Soul
{
    // Mixed radix. Existing accounts deserialize as the first preset.
    public static class Costume
    {
        public const int Count = 2*3*6*3*3*6;
        static readonly int[] Sizes = { 2,3,6,3,3,6 };
        static readonly int[] Steps = { 1,2,6,36,108,324 };

        public static bool Valid(int code) { return code >= 0 && code < Count; }
        public static int Get(int code, int row) { return code / Steps[row] % Sizes[row]; }
        public static int Set(int code, int row, int value)
        {
            if (!Valid(code) || value < 0 || value >= Sizes[row]) throw new ArgumentOutOfRangeException();
            return code + (value-Get(code,row))*Steps[row];
        }
        public static int Cycle(int code, int row, int direction)
        {
            return Set(code,row,(Get(code,row)+direction+Sizes[row])%Sizes[row]);
        }
    }
}
