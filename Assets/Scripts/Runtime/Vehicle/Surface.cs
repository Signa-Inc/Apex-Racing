using UnityEngine;

namespace ApexRacing
{
    // Вешается на дорогу или землю. Без этого компонента покрытие считается сухим асфальтом.
    public class Surface : MonoBehaviour
    {
        public float grip = 1f;          // множитель сцепления
        public float rollingDrag = 1f;   // множитель сопротивления качению
    }
}
