using UnityEngine;

namespace ApexRacing
{
    // Одно мгновение жизни машины: всё, что нужно, чтобы снова показать её со звуком и дымом.
    public struct CarFrame
    {
        public struct WheelFrame
        {
            public float compression, steer, spin, angle, slip, slide, load, grip;
            public bool grounded;
        }

        public bool on;
        public Vector3 position, velocity, angular;
        public Quaternion rotation;
        public float throttle, brake, handbrake, rpm, boost, torque, discHeat;
        public int gear;
        public bool nitro;
        public WheelFrame w0, w1, w2, w3;

        public WheelFrame Wheel(int i) => i == 0 ? w0 : i == 1 ? w1 : i == 2 ? w2 : w3;

        public void SetWheel(int i, WheelFrame wheel)
        {
            if (i == 0) w0 = wheel;
            else if (i == 1) w1 = wheel;
            else if (i == 2) w2 = wheel;
            else w3 = wheel;
        }
    }

    public struct TrafficFrame
    {
        public bool on, loose, braking;
        public Vector3 position;
        public Quaternion rotation;
        public float speed, steer;
    }

    public static class ReplayMath
    {
        // Машину переставили между двумя записями: плавно соединять такие точки нельзя.
        public static bool Jumped(Vector3 a, Vector3 b, float speed, float step) => (b - a).magnitude > speed * step * 1.6f + 1.5f;

        // Плавная кривая через две точки с известными скоростями. part — от 0 до 1.
        public static Vector3 Between(Vector3 a, Vector3 speedA, Vector3 b, Vector3 speedB, float step, float part)
        {
            float t2 = part * part, t3 = t2 * part;
            return a * (2f * t3 - 3f * t2 + 1f) + speedA * (step * (t3 - 2f * t2 + part)) + b * (3f * t2 - 2f * t3) + speedB * (step * (t3 - t2));
        }
    }
}
