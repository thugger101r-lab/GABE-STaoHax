using System;
using System.Globalization;

namespace GabeTaoHax
{
    internal struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public bool Valid
        {
            get
            {
                if (float.IsNaN(X) || float.IsNaN(Y) || float.IsNaN(Z)) return false;
                if (float.IsInfinity(X) || float.IsInfinity(Y) || float.IsInfinity(Z)) return false;
                return Math.Abs(X) < 200000f && Math.Abs(Y) < 200000f && Math.Abs(Z) < 200000f;
            }
        }

        public float Length2D { get { return (float)Math.Sqrt(X * X + Y * Y); } }
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator *(Vec3 a, float s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }

        public override string ToString()
        {
            return X.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                   Y.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                   Z.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }

    internal struct Vec2
    {
        public float X;
        public float Y;

        public Vec2(float x, float y) { X = x; Y = y; }

        public override string ToString()
        {
            return X.ToString("0.00", CultureInfo.InvariantCulture) + ", " +
                   Y.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}