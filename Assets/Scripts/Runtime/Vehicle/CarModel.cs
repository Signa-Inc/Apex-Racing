using UnityEngine;

namespace ApexRacing
{
    // Одна модель машины внутри общего объекта. Физика у всех одна, меняются характеристики и эта картинка.
    public class CarModel : MonoBehaviour
    {
        public string id;
        public Transform[] hubs;       // порядок как в Vehicle.Wheels
        public Transform[] rims;       // вращающаяся часть внутри ступицы
        public Transform steering;     // может не быть: не у каждой модели руль отделён
        public Vector3 steeringAxis;
        public GameObject wing;        // тоже может не быть
        public Light[] headlights;
        public Texture2D liveryMask;   // R — основной цвет, G — второй, B — белое
        public float tireWidth = 0.235f, wheelRadius = 0.316f; // размеры колеса в модели
        public bool twinExhaust;       // вторая такая же труба с другой стороны
        public Vector3 exhaust;        // срез трубы в координатах кузова
    }
}
