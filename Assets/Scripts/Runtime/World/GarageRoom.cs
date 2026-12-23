using UnityEngine;

namespace ApexRacing
{
    // Гараж. Машина никуда не переезжает: помещение само встаёт вокруг неё, а трасса на это время не рисуется.
    // Поэтому после настройки едешь дальше с того же места и на той же скорости.
    public class GarageRoom : MonoBehaviour
    {
        // Стена вместе с мебелью у неё. Прячется, когда камера смотрит из-за этой стены.
        [System.Serializable]
        public class Wall
        {
            public GameObject group;
            public Vector3 inward;     // куда смотрит стена, в координатах помещения
            public float distance;     // от центра до стены
            public float margin;       // сколько места у стены занимает мебель
        }

        public Wall[] walls;
        public GameObject lights;
        public Camera view;
        public int garageLayer, carLayer;

        public bool Shown { get; private set; }
        private int worldMask;

        private void Awake()
        {
            worldMask = view.cullingMask & ~(1 << garageLayer);
            view.cullingMask = worldMask;
            lights.SetActive(false);
        }

        public void Show(Vehicle car)
        {
            Shown = true;
            StandUnder(car);
            foreach (Light lamp in lights.GetComponentsInChildren<Light>(true))
                lamp.shadows = GameOptions.Find("shadows").Value > 0 ? LightShadows.Soft : LightShadows.None;
            lights.SetActive(true);
            view.cullingMask = 1 << garageLayer | 1 << carLayer;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.02f, 0.021f, 0.024f);
        }

        // Машину могли застать на склоне, в прыжке или на сжатой подвеске. В гараже она стоит спокойно, а пол кладём ровно под колёса.
        // Вызывается каждый кадр: клиренс и размер колёс меняются прямо здесь.
        public void StandUnder(Vehicle car)
        {
            Vector3 Foot(int i)
            {
                Wheel wheel = car.Wheels[i];
                return car.transform.TransformPoint(new Vector3(wheel.topLocal.x, wheel.RestHubLocal - wheel.Radius, wheel.topLocal.z));
            }
            Vector3 a = Foot(0), b = Foot(1), c = Foot(2), d = Foot(3), up = Vector3.Cross(a - d, b - c).normalized;
            if (Vector3.Dot(up, car.transform.up) < 0f) up = -up;
            Vector3 place = car.transform.position;
            place -= up * Vector3.Dot(place - (a + b + c + d) * 0.25f, up);
            transform.SetPositionAndRotation(place, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.forward, up), up));
        }

        public void Hide()
        {
            Shown = false;
            lights.SetActive(false);
            view.cullingMask = worldMask;
            view.clearFlags = CameraClearFlags.Skybox;
        }

        // Вызывает камера, когда уже встала на место.
        public void HideNearWalls()
        {
            if (!Shown) return;
            Vector3 eye = transform.InverseTransformPoint(view.transform.position);
            foreach (Wall wall in walls)
            {
                bool visible = Vector3.Dot(eye, wall.inward) > -wall.distance + wall.margin;
                if (wall.group.activeSelf != visible) wall.group.SetActive(visible);
            }
        }
    }
}
