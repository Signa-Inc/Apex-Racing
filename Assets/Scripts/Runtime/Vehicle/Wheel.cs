using UnityEngine;

namespace ApexRacing
{
    // Состояние одного колеса между шагами физики.
    public class Wheel
    {
        public bool isFront;
        public bool isLeft;
        public AxleSpec axle;

        // Подвеска
        public Vector3 topLocal;          // центр колеса при полном сжатии, в координатах кузова
        public float staticCompression;   // м, сжатие на стоянке
        public float travel;              // м, полный ход
        public float compression;         // м, сжатие сейчас
        public float compressionSpeed;    // м/с
        public float terrainSpeed;        // м/с, добавка от неровностей дороги
        public float springForce;         // Н

        // Контакт с дорогой
        public bool grounded;
        public Vector3 contactPoint;
        public Vector3 contactNormal;
        public float surfaceGrip = 1f;
        public float surfaceDrag = 1f;

        // Шина
        public float spinSpeed;           // рад/с
        public float spinAngle;           // градусы, для картинки
        public float steerAngle;          // градусы
        public float camber;              // градусы относительно дороги
        public float slipLong;
        public float slipLat;
        public float slip;                // 1 — предел сцепления
        public float slideSpeed;          // м/с, скорость скольжения протектора
        public float load;                // Н
        public float forceLong;
        public float forceLat;
        public float temperature = 60f;
        public float wear;

        // Тормоз
        public float brakeTorque;
        public float absFactor = 1f;
        public float lastLocking;

        public float Radius => axle.tire.radius;
        public float RestHubLocal => topLocal.y - (travel - staticCompression);   // где колесо у машины, стоящей на ровном полу
        public float HubHeightLocal => topLocal.y - (travel - compression);
    }
}
