using System;
using UnityEngine;

namespace ApexRacing
{
    // Все параметры машины. Обычные данные без логики: их легко копировать, сохранять и менять на экране настройки.
    [Serializable]
    public class CarSpec
    {
        public string displayName = "Car";
        public BodySpec body = new BodySpec();
        public EngineSpec engine = new EngineSpec();
        public GearboxSpec gearbox = new GearboxSpec();
        public DrivelineSpec driveline = new DrivelineSpec();
        public AxleSpec front = new AxleSpec();
        public AxleSpec rear = new AxleSpec();
        public BrakeSpec brakes = new BrakeSpec();
        public AeroSpec aero = new AeroSpec();
        public SteeringSpec steering = new SteeringSpec();
        public NitroSpec nitro = new NitroSpec();
        public AssistSpec assists = new AssistSpec();

        public CarSpec Copy() => JsonUtility.FromJson<CarSpec>(JsonUtility.ToJson(this));
    }

    [Serializable]
    public class BodySpec
    {
        public float mass = 1300f;                 // кг, вместе с водителем
        [Range(0.3f, 0.7f)] public float frontWeight = 0.55f; // доля веса на передней оси
        public float centerOfMassHeight = 0.48f;   // м от земли
        public float wheelbase = 2.5f;             // м между осями
        public Vector3 inertia = new Vector3(1800f, 2000f, 450f); // кг·м²: тангаж, рыскание, крен
    }

    [Serializable]
    public class EngineSpec
    {
        public float[] curveRpm = { 1000f, 7000f };      // точки кривой момента
        public float[] curveTorque = { 200f, 200f };     // Н·м на полном газу и полном наддуве
        public float powerScale = 1f;                    // множитель для тюнинга
        public float powerBand = 1f;                     // сдвиг кривой: больше 1 — мотор «верховой», меньше — «низовой»
        public float boostBar = 0.8f;                    // бар, давление турбины сейчас
        public float stockBoostBar = 0.8f;               // и заводское, при котором снята кривая
        public float idleRpm = 900f;
        public float limiterRpm = 7200f;
        public float inertia = 0.16f;                    // кг·м², двигатель с маховиком
        public float frictionBase = 15f;                 // Н·м, торможение двигателем
        public float frictionPerRpm = 0.006f;
        [Range(0f, 0.8f)] public float turboShare = 0f;  // доля момента, которую даёт турбина
        public float turboLagLow = 0.9f;                 // с, раскрутка на низких оборотах
        public float turboLagHigh = 0.25f;               // с, раскрутка на высоких

        // Полный момент складывается из атмосферной части и части турбины, которая растёт вместе с давлением.
        private float BoostScale => 1f - turboShare + turboShare * boostBar / stockBoostBar;

        // Какая доля момента пропадает, пока турбина не раскрутилась.
        public float TurboPart => turboShare > 0f ? turboShare * boostBar / stockBoostBar / BoostScale : 0f;

        // Н·м на полном газу и полном наддуве. Сдвиг кривой меняет обороты, но не максимальную мощность.
        public float TorqueAt(float rpm) =>
            CurveTorque(rpm / powerBand) * powerScale * BoostScale / powerBand;

        private float CurveTorque(float rpm)
        {
            int last = curveRpm.Length - 1;
            if (rpm <= curveRpm[0]) return curveTorque[0] * Mathf.Clamp01(rpm / curveRpm[0]);
            for (int i = 1; i <= last; i++)
            {
                if (rpm > curveRpm[i]) continue;
                float t = (rpm - curveRpm[i - 1]) / (curveRpm[i] - curveRpm[i - 1]);
                return Mathf.Lerp(curveTorque[i - 1], curveTorque[i], t);
            }
            // Выше последней точки мотору не хватает воздуха: момент продолжает падать.
            float slope = last > 0 ? (curveTorque[last] - curveTorque[last - 1]) / (curveRpm[last] - curveRpm[last - 1]) : 0f;
            return Mathf.Max(0f, curveTorque[last] + Mathf.Min(0f, slope) * (rpm - curveRpm[last]));
        }

        public float PeakTorque()
        {
            float peak = 0f;
            foreach (float torque in curveTorque) peak = Mathf.Max(peak, torque);
            return peak * powerScale * BoostScale / powerBand;
        }

        // Максимум в лошадиных силах и обороты, на которых он достигается.
        public float PeakPower(out float atRpm)
        {
            float best = atRpm = 0f;
            for (float rpm = idleRpm; rpm <= limiterRpm; rpm += 50f)
            {
                float power = PowerAt(rpm);
                if (power > best) { best = power; atRpm = rpm; }
            }
            return best;
        }

        public float PowerAt(float rpm) => TorqueAt(rpm) * rpm * Mathf.PI / 30f / 735.5f;
    }

    [Serializable]
    public class GearboxSpec
    {
        public float[] forwardRatios = { 3.6f, 2.2f, 1.5f, 1.2f, 1f };
        public float reverseRatio = 3.4f;
        public float finalDrive = 3.7f;
        public float shiftTime = 0.3f;             // с, пока сцепление выжато
        public float clutchCapacity = 2f;          // во сколько раз сцепление крепче пикового момента
        public float launchRpm = 4000f;            // обороты, при которых сцепление схвачено полностью
        [Range(0.7f, 1f)] public float efficiency = 0.88f; // остальное теряется в трансмиссии
    }

    [Serializable]
    public class DrivelineSpec
    {
        [Range(0f, 1f)] public float frontShare = 0f;  // 0 — задний привод, 1 — передний
        public float centerLock = 0f;                  // Н·м, межосевая блокировка
        public DifferentialSpec frontDiff = new DifferentialSpec();
        public DifferentialSpec rearDiff = new DifferentialSpec();
    }

    [Serializable]
    public class DifferentialSpec
    {
        public float preload = 0f;                       // Н·м, блокировка без нагрузки
        [Range(0f, 1f)] public float accelLock = 0f;     // блокировка под газом
        [Range(0f, 1f)] public float decelLock = 0f;     // блокировка на сбросе
        public bool welded = false;                      // заварен: колёса всегда крутятся вместе
    }

    [Serializable]
    public class AxleSpec
    {
        public float track = 1.47f;                // м между колёсами оси
        public float springRate = 30000f;          // Н/м, приведено к колесу
        public float bumpDamping = 2200f;          // Н·с/м на сжатии
        public float reboundDamping = 3600f;       // Н·с/м на отбое
        public float antiRollBar = 12000f;         // Н/м разницы хода левого и правого колеса
        public float bumpTravel = 0.08f;           // м от посадки до отбойника
        public float rideHeightOffset = 0f;        // м, выше или ниже заводской посадки
        public float rollCenterHeight = 0.08f;     // м
        public float camber = -1f;                 // градусы, минус — верх колеса внутрь
        public float camberGain = -18f;            // градусы на метр сжатия
        public float toe = 0f;                     // градусы, плюс — схождение
        public float caster = 0f;                  // градусы, работает только при повороте колеса
        public TireSpec tire = new TireSpec();
    }

    [Serializable]
    public class TireSpec
    {
        public float radius = 0.316f;              // м
        public int compound = 1;                   // номер состава в TuningCatalog.Compounds
        public float width = 0.205f;               // м
        public float inertia = 1.1f;               // кг·м², колесо с диском
        public float gripLong = 1.10f;             // пиковый коэффициент сцепления вдоль
        public float gripLat = 1.0f;               // и поперёк, при номинальной нагрузке
        public float nominalLoad = 3300f;          // Н
        public float loadSensitivity = 0.12f;      // насколько падает сцепление при удвоении нагрузки
        public float peakSlipRatio = 0.11f;        // проскальзывание, где сцепление максимальное
        public float peakSlipAngle = 8f;           // градусы, то же для увода
        public float slideShape = 1.45f;            // чем больше, тем сильнее падает сцепление в скольжении
        public float relaxLong = 0.15f;            // м, с каким запаздыванием шина набирает силу
        public float relaxLat = 0.45f;
        public float rollingResistance = 0.013f;
        public float optimalTemperature = 80f;     // °C
        public float temperatureWindow = 90f;      // чем шире, тем шина терпимее к холоду и перегреву
        public float pressure = 2.2f;              // бар
        public float optimalPressure = 2.2f;
        public float wearEnergy = 4e8f;            // Дж трения до полного износа
    }

    [Serializable]
    public class BrakeSpec
    {
        public float maxTorque = 5200f;            // Н·м на всю машину при полном нажатии
        [Range(0.4f, 0.8f)] public float frontBias = 0.66f;
        public float handbrakeTorque = 2800f;      // Н·м на заднюю ось
    }

    [Serializable]
    public class AeroSpec
    {
        public float dragArea = 0.66f;             // Cx · площадь, м²
        public float frontDownforceArea = 0f;      // м², минус — подъёмная сила
        public float rearDownforceArea = 0f;
    }

    [Serializable]
    public class SteeringSpec
    {
        public float maxAngle = 52f;               // градусы
        public float stockAngle;                   // заводской выворот: аркада сравнивает с ним ползунок «Выворот руля»
        [Range(0f, 1f)] public float ackermann = 0.6f;
    }

    [Serializable]
    public class NitroSpec
    {
        public float power = 0f;                   // л.с., 0 — закиси нет
        public float seconds = 8f;                 // на сколько хватает полного баллона
    }

    // Какие помощники включены вместе с этой настройкой. На ходу их можно переключать клавишами.
    [Serializable]
    public class AssistSpec
    {
        public bool abs = true;
        public bool tractionControl = true;
        public bool stability = true;
        public bool launchControl = true;
        [Range(0f, 1f)] public float counterSteer = 0.8f; // помощь с контррулением в заносе
    }
}
