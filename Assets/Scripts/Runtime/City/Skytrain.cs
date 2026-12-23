using UnityEngine;

namespace ApexRacing
{
    // Поезд на эстакаде: вагоны едут друг за другом по кольцу над улицами.
    public class Skytrain : MonoBehaviour
    {
        public TrackPath path;
        public Transform[] cars;
        public float speed = 15f;         // м/с
        public float gap = 14f;           // м между серединами вагонов

        private float way;

        private void Update()
        {
            way += speed * Time.deltaTime;
            for (int k = 0; k < cars.Length; k++)
            {
                Vector3 front = At(way - k * gap + 4.5f), back = At(way - k * gap - 4.5f);
                cars[k].SetPositionAndRotation((front + back) * 0.5f, Quaternion.LookRotation(front - back));
            }
        }

        private Vector3 At(float meters)
        {
            float place = Mathf.Repeat(meters / path.spacing, path.points.Length);
            int index = (int)place;
            return Vector3.Lerp(path.Point(index), path.Point(index + 1), place - index);
        }
    }
}
