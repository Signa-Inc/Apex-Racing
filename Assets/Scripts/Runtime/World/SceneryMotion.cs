using UnityEngine;

namespace ApexRacing
{
    // Неспешное движение вдали: крутятся ветряки, покачиваются воздушные шары и лодки.
    public class SceneryMotion : MonoBehaviour
    {
        public Vector3 axis = Vector3.up;
        public float turn;             // градусов в секунду
        public float bob, tilt;        // м и градусы
        public float pace = 0.2f;

        private Vector3 home;
        private Quaternion facing;
        private float phase, angle;

        private void Awake()
        {
            home = transform.localPosition;
            facing = transform.localRotation;
            phase = home.x * 0.37f + home.z * 0.21f;
        }

        private void Update()
        {
            angle += turn * Time.deltaTime;
            float wave = Time.time * pace * Mathf.PI * 2f + phase;
            if (bob > 0f) transform.localPosition = home + Vector3.up * (Mathf.Sin(wave) * bob);
            transform.localRotation = facing * Quaternion.AngleAxis(angle, axis) * Quaternion.Euler(Mathf.Sin(wave * 0.8f) * tilt, 0f, Mathf.Cos(wave) * tilt);
        }
    }
}
