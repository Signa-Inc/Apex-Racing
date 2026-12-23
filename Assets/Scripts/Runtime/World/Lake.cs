using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Озеро. Машина в воде вязнет, а если заехала глубоко, игра вернёт её на дорогу.
    public class Lake : MonoBehaviour
    {
        public static readonly List<Lake> All = new List<Lake>();
        public Vector2 half;                     // половины сторон, м

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // Насколько точка ниже поверхности, м. Ноль — сухо.
        public static float DepthAt(Vector3 point)
        {
            foreach (Lake lake in All)
            {
                Vector3 local = point - lake.transform.position;
                if (Mathf.Abs(local.x) < lake.half.x && Mathf.Abs(local.z) < lake.half.y && local.y < 0f) return -local.y;
            }
            return 0f;
        }
    }
}
