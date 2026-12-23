using UnityEngine;

namespace ApexRacing
{
    // Сила шины по скольжению. Продольное и поперечное сцепление делят один запас:
    // чем сильнее колесо буксует, тем меньше остаётся на удержание в повороте.
    public static class TireModel
    {
        public struct Input
        {
            public float load;          // Н, прижим колеса к дороге
            public float slipLong;      // (скорость протектора − скорость машины) / скорость машины
            public float slipLat;       // тангенс угла увода, знак совпадает со знаком силы
            public float camber;        // градусы относительно дороги
            public bool isLeft;
            public float temperature;   // °C
            public float wear;          // 0..1
            public float surfaceGrip;   // 1 — сухой асфальт
        }

        public struct Output
        {
            public float forceLong;     // Н
            public float forceLat;      // Н, плюс — вправо
            public float slip;          // 1 — пик сцепления, больше — колесо скользит
            public float limitLong;     // Н, предел сцепления вдоль
            public float limitLat;      // и поперёк
        }

        // Кривая: быстро растёт до 1 при slip = 1, потом плавно падает.
        public static float GripCurve(float slip, float shape)
        {
            float stiffness = Mathf.Tan(Mathf.PI / (2f * shape));
            return Mathf.Sin(shape * Mathf.Atan(stiffness * slip));
        }

        // Общий множитель сцепления от нагрузки, температуры, давления и износа.
        public static float ConditionGrip(TireSpec tire, float load, float temperature, float wear)
        {
            float nominalLoad = tire.nominalLoad * (tire.width / 0.205f);
            float loadFactor = Mathf.Clamp(1f - tire.loadSensitivity * (load / nominalLoad - 1f), 0.55f, 1.12f);

            float heat = (temperature - tire.optimalTemperature) / tire.temperatureWindow;
            float heatFactor = Mathf.Max(0.6f, 1f - 0.25f * heat * heat);

            float pressure = (tire.pressure - tire.optimalPressure) / 0.7f;
            float pressureFactor = Mathf.Max(0.8f, 1f - 0.06f * pressure * pressure);

            return loadFactor * heatFactor * pressureFactor * (1f - 0.2f * wear);
        }

        public static Output Evaluate(TireSpec tire, in Input input)
        {
            var output = new Output();
            if (input.load <= 1f) return output;

            // Мягкая (спущенная) шина мягче на увод.
            float softness = Mathf.Pow(tire.optimalPressure / Mathf.Max(0.8f, tire.pressure), 0.3f);
            float peakLong = tire.peakSlipRatio * softness;
            float peakLat = Mathf.Tan(tire.peakSlipAngle * Mathf.Deg2Rad) * softness;

            float normLong = input.slipLong / peakLong;
            float normLat = input.slipLat / peakLat;
            float slip = Mathf.Sqrt(normLong * normLong + normLat * normLat);
            output.slip = slip;

            float grip = ConditionGrip(tire, input.load, input.temperature, input.wear) * input.surfaceGrip;

            // Лучше всего шина держит, когда слегка наклонена внутрь поворота.
            float turnSide = Mathf.Clamp(normLat, -1f, 1f);
            float lean = turnSide * (input.isLeft ? -input.camber : input.camber);
            float camberLat = Mathf.Max(0.7f, 1f - 0.0025f * (lean - 2.5f) * (lean - 2.5f));
            float camberLong = Mathf.Max(0.7f, 1f - 0.0015f * input.camber * input.camber);

            float limitLong = tire.gripLong * grip * camberLong * input.load;
            float limitLat = tire.gripLat * grip * camberLat * input.load;

            output.limitLong = limitLong;
            output.limitLat = limitLat;
            if (slip < 1e-5f) return output;

            float curve = GripCurve(slip, tire.slideShape);
            float directionLong = normLong / slip;
            float directionLat = normLat / slip;
            output.forceLong = limitLong * curve * directionLong;
            output.forceLat = limitLat * curve * directionLat;
            return output;
        }
    }
}
