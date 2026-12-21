using UnityEngine;

namespace TopCorner.Game
{
    /// <summary>Converts between the core's System.Numerics vectors and Unity's.</summary>
    public static class Conv
    {
        public static Vector3 ToUnity(this System.Numerics.Vector3 v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }

        public static Vector2 ToUnity(this System.Numerics.Vector2 v)
        {
            return new Vector2(v.X, v.Y);
        }

        public static System.Numerics.Vector3 ToNumerics(this Vector3 v)
        {
            return new System.Numerics.Vector3(v.x, v.y, v.z);
        }

        public static System.Numerics.Vector2 ToNumerics(this Vector2 v)
        {
            return new System.Numerics.Vector2(v.x, v.y);
        }
    }
}
