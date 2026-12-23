using System;
using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Одна настройка: где лежит в параметрах машины, в каких пределах меняется и что делает.
    public class TuneItem
    {
        public string id, group, name, unit, hint;
        public float min, max, step;
        public Func<CarSpec, float> get;
        public Action<CarSpec, float> set;
        public string[] options;                    // если задано, это выбор из списка, а не ползунок
        public Func<CarSpec, float> shift;          // на сколько сдвинуты пределы у этой машины: у тяжёлой свои масса и колея
        public Func<CarSpec, bool> works;           // null — работает всегда

        public Action<CarSetup, CarSpec, float> change; // простая настройка: двигает сразу несколько настоящих
        public string[] parts;                          // какие именно

        public void Apply(CarSetup setup, CarSpec now, float value)
        {
            if (change != null) change(setup, now, value);
            else setup.Set(id, value);
        }

        public void Forget(CarSetup setup)
        {
            if (parts == null) setup.Forget(id);
            else foreach (string part in parts) setup.Forget(part);
        }

        private float Shift(CarSpec stock) => shift == null || stock == null ? 0f : Mathf.Round(shift(stock) / step) * step;
        // У гиперкаров заводские шины шире, а пружины жёстче обычных пределов: ползунок растягивается под машину.
        public float Low(CarSpec stock) => stock == null || get == null ? min : Mathf.Min(min + Shift(stock), Mathf.Floor(get(stock) / step + 0.001f) * step);
        public float High(CarSpec stock)
        {
            if (stock == null || get == null) return max;
            float room = Array.Exists(Growing, id.Contains) ? 1.5f : 1f;
            return Mathf.Max(max + Shift(stock), Mathf.Ceil(get(stock) * room / step - 0.001f) * step);
        }

        private static readonly string[] Growing = { "Spring", "Bump", "Rebound", "Bar", "brakes", "handbrake" };

        public float Snap(float value, CarSpec stock = null) =>
            Mathf.Clamp(Mathf.Round(value / step) * step, Low(stock), High(stock));

        public string Show(float value)
        {
            if (options != null) return options[Mathf.Clamp(Mathf.RoundToInt(value), 0, options.Length - 1)];
            string digits = step >= 1f ? "0" : step >= 0.1f ? "0.0" : "0.00";
            string text = value.ToString(digits, System.Globalization.CultureInfo.GetCultureInfo("ru-RU")).Replace('-', '−');
            return unit == "" ? text : unit == "°" || unit == "%" ? text + unit : text + " " + unit;
        }
    }

    // Состав резины: числа подобраны по типичным значениям для таких шин.
    public struct Compound
    {
        public string name;
        public float gripLong, gripLat, peakSlipRatio, peakSlipAngle, slideShape;
        public float optimalTemperature, temperatureWindow, optimalPressure, rollingResistance, wearEnergy;
    }

    // Все настройки машины. Экран настройки строится по этому списку сам.
    public static class TuningCatalog
    {
        public static readonly Compound[] Compounds =
        {
            new Compound { name = "Жёсткие", gripLong = 0.98f, gripLat = 0.88f, peakSlipRatio = 0.12f, peakSlipAngle = 9f, slideShape = 1.32f,
                optimalTemperature = 90f, temperatureWindow = 130f, optimalPressure = 2.3f, rollingResistance = 0.011f, wearEnergy = 8e8f },
            new Compound { name = "Дорожные", gripLong = 1.10f, gripLat = 1.00f, peakSlipRatio = 0.11f, peakSlipAngle = 8f, slideShape = 1.45f,
                optimalTemperature = 80f, temperatureWindow = 90f, optimalPressure = 2.2f, rollingResistance = 0.013f, wearEnergy = 4e8f },
            new Compound { name = "Спортивные", gripLong = 1.21f, gripLat = 1.12f, peakSlipRatio = 0.10f, peakSlipAngle = 7.4f, slideShape = 1.47f,
                optimalTemperature = 80f, temperatureWindow = 80f, optimalPressure = 2.2f, rollingResistance = 0.014f, wearEnergy = 3e8f },
            new Compound { name = "Полуслики", gripLong = 1.36f, gripLat = 1.28f, peakSlipRatio = 0.095f, peakSlipAngle = 6.8f, slideShape = 1.5f,
                optimalTemperature = 85f, temperatureWindow = 65f, optimalPressure = 2.0f, rollingResistance = 0.016f, wearEnergy = 2e8f },
            new Compound { name = "Драг-слики", gripLong = 1.75f, gripLat = 1.02f, peakSlipRatio = 0.15f, peakSlipAngle = 9f, slideShape = 1.42f,
                optimalTemperature = 75f, temperatureWindow = 70f, optimalPressure = 1.4f, rollingResistance = 0.020f, wearEnergy = 1.2e8f }
        };

        // Прижим показываем в килограммах на 200 км/ч: так понятнее, чем площадь.
        private const float KgAt200 = 0.5f * 1.2f * (200f / 3.6f) * (200f / 3.6f) / 9.81f;
        private const float DragPerDownforce = 0.22f;

        public static readonly List<TuneItem> Items = new List<TuneItem>();
        public static readonly List<string> Groups = new List<string>();
        private static readonly Dictionary<string, TuneItem> ById = new Dictionary<string, TuneItem>();
        private static string group;

        public static TuneItem Find(string id) => ById.TryGetValue(id, out TuneItem item) ? item : null;

        static TuningCatalog()
        {
            Func<CarSpec, bool> hasFront = s => s.driveline.frontShare > 0f;
            Func<CarSpec, bool> hasRear = s => s.driveline.frontShare < 1f;

            Group("Двигатель");
            Add("power", "Доработка мотора", "%", 70, 200, 5, s => s.engine.powerScale * 100f, (s, v) => s.engine.powerScale = v / 100f,
                "Момент на всех оборотах. 100% — заводской мотор.");
            Add("boost", "Давление турбины", "бар", 0.4f, 2f, 0.05f, s => s.engine.boostBar, (s, v) => s.engine.boostBar = v,
                "Больше давление — больше момент, но турбина дольше раскручивается. У атмосферного мотора её нет.", s => s.engine.turboShare > 0f);
            Add("band", "Характер мотора", "%", 85, 120, 1, s => s.engine.powerBand * 100f, (s, v) => s.engine.powerBand = v / 100f,
                "Меньше 100% — тянет с низов. Больше — просыпается ближе к отсечке.");
            Add("limiter", "Отсечка", "об/мин", 6500, 9500, 100, s => s.engine.limiterRpm, (s, v) => s.engine.limiterRpm = v,
                "До каких оборотов крутится мотор. Дальше пика мощности крутить без толку.");
            Add("flywheel", "Инерция маховика", "кг·м²", 0.06f, 0.2f, 0.01f, s => s.engine.inertia, (s, v) => s.engine.inertia = v,
                "Лёгкий маховик быстрее набирает и сбрасывает обороты.");
            Add("nitro", "Закись азота", "л.с.", 0, 200, 5, s => s.nitro.power, (s, v) => s.nitro.power = v,
                "Добавка мощности, пока держишь F на полном газу. Баллон заправляется при возврате на трассу (R).");
            Add("nitroTime", "Баллон закиси", "с", 3, 20, 1, s => s.nitro.seconds, (s, v) => s.nitro.seconds = v,
                "На сколько секунд хватает полного баллона.", s => s.nitro.power > 0f);

            Group("Коробка");
            Add("final", "Главная пара", "", 2.6f, 5.2f, 0.05f, s => s.gearbox.finalDrive, (s, v) => s.gearbox.finalDrive = v,
                "Больше число — резче разгон и ниже максимальная скорость.");
            float[] low = { 2.4f, 1.6f, 1.15f, 0.9f, 0.7f, 0.5f }, high = { 4.4f, 3f, 2.2f, 1.7f, 1.4f, 1.15f };
            for (int i = 0; i < 6; i++)
            {
                int gear = i;
                Add("gear" + (i + 1), (i + 1) + "-я передача", "", low[i], high[i], 0.01f, s => s.gearbox.forwardRatios[gear],
                    (s, v) => s.gearbox.forwardRatios[gear] = v,
                    gear == 0 ? "Большое число помогает стартовать, но шины легче сорвать в пробуксовку."
                        : "Чем ближе к соседним передачам, тем меньше падают обороты при переключении.");
            }
            Add("shift", "Время переключения", "с", 0.05f, 0.5f, 0.01f, s => s.gearbox.shiftTime, (s, v) => s.gearbox.shiftTime = v,
                "Пока передача включается, машина не разгоняется.");
            Add("clutch", "Запас сцепления", "×", 1.1f, 4f, 0.1f, s => s.gearbox.clutchCapacity, (s, v) => s.gearbox.clutchCapacity = v,
                "Во сколько раз сцепление крепче мотора. Слабое пробуксовывает мягче.");
            Add("launch", "Обороты старта", "об/мин", 2000, 7500, 100, s => s.gearbox.launchRpm, (s, v) => s.gearbox.launchRpm = v,
                "Какие обороты держать при старте с места. Много — буксуют колёса, мало — мотор вялый.");

            Group("Привод");
            Add("frontShare", "Тяга на переднюю ось", "%", 0, 100, 5, s => s.driveline.frontShare * 100f, (s, v) => s.driveline.frontShare = v / 100f,
                "0% — задний привод, 100% — передний, между ними — полный.");
            Add("center", "Межосевая блокировка", "Н·м", 0, 1000, 25, s => s.driveline.centerLock, (s, v) => s.driveline.centerLock = v,
                "Связывает оси, чтобы буксующая не забирала всю тягу.", s => s.driveline.frontShare > 0f && s.driveline.frontShare < 1f);
            Add("rearWelded", "Задний дифференциал", "", 0, 1, 1, s => s.driveline.rearDiff.welded ? 1f : 0f, (s, v) => s.driveline.rearDiff.welded = v > 0.5f,
                "Заваренный крутит оба колеса вместе: ровный занос, но машина упирается в медленных поворотах.", hasRear, "С блокировкой", "Заваренный");
            Func<CarSpec, bool> rearLsd = s => s.driveline.frontShare < 1f && !s.driveline.rearDiff.welded;
            Add("rearAccel", "Блокировка сзади под газом", "%", 0, 100, 5, s => s.driveline.rearDiff.accelLock * 100f, (s, v) => s.driveline.rearDiff.accelLock = v / 100f,
                "Больше — лучше тяга на выходе из поворота и легче занос газом.", rearLsd);
            Add("rearDecel", "Блокировка сзади на сбросе", "%", 0, 100, 5, s => s.driveline.rearDiff.decelLock * 100f, (s, v) => s.driveline.rearDiff.decelLock = v / 100f,
                "Больше — спокойнее на торможении, но хуже заходит в поворот.", rearLsd);
            Add("rearPreload", "Преднатяг сзади", "Н·м", 0, 300, 10, s => s.driveline.rearDiff.preload, (s, v) => s.driveline.rearDiff.preload = v,
                "Блокировка, которая есть всегда, даже без газа.", rearLsd);
            Add("frontAccel", "Блокировка спереди под газом", "%", 0, 100, 5, s => s.driveline.frontDiff.accelLock * 100f, (s, v) => s.driveline.frontDiff.accelLock = v / 100f,
                "Помогает передним колёсам цепляться на выходе из поворота.", hasFront);

            Group("Подвеска");
            Axle("front", " спереди", s => s.front);
            Axle("rear", " сзади", s => s.rear);

            Group("Геометрия");
            Add("steer", "Выворот руля", "°", 28, 62, 1, s => s.steering.maxAngle, (s, v) => s.steering.maxAngle = v,
                "Чем больше, тем глубже занос, который можно удержать.");
            Add("ackermann", "Аккерман", "%", 0, 100, 5, s => s.steering.ackermann * 100f, (s, v) => s.steering.ackermann = v / 100f,
                "Насколько внутреннее колесо повёрнуто сильнее внешнего. Для дрифта меньше, для города больше.");
            Add("caster", "Кастер", "°", 0, 12, 0.5f, s => s.front.caster, (s, v) => s.front.caster = v,
                "Наклоняет колёса в сторону поворота, когда крутишь руль.");
            Wheels("front", " спереди", s => s.front);
            Wheels("rear", " сзади", s => s.rear);

            Group("Шины");
            Tires("front", " спереди", s => s.front.tire);
            Tires("rear", " сзади", s => s.rear.tire);

            Group("Тормоза");
            Add("brakes", "Сила тормозов", "Н·м", 3000, 10000, 100, s => s.brakes.maxTorque, (s, v) => s.brakes.maxTorque = v,
                "Если шины и так блокируются, большая сила не сократит тормозной путь.");
            Add("bias", "Баланс вперёд", "%", 45, 80, 1, s => s.brakes.frontBias * 100f, (s, v) => s.brakes.frontBias = v / 100f,
                "Больше назад — острее вход в поворот, но зад может сорваться.");
            Add("handbrake", "Сила ручника", "Н·м", 1000, 6000, 100, s => s.brakes.handbrakeTorque, (s, v) => s.brakes.handbrakeTorque = v,
                "Сильный ручник быстрее срывает зад в занос.");

            Group("Аэро и вес");
            Add("aeroFront", "Прижим спереди на 200 км/ч", "кг", 0, 150, 5, s => s.aero.frontDownforceArea * KgAt200, (s, v) => s.aero.frontDownforceArea = v / KgAt200,
                "Прижимает передние колёса на скорости. Добавляет сопротивление воздуха.");
            Add("aeroRear", "Прижим сзади на 200 км/ч", "кг", 0, 250, 5, s => s.aero.rearDownforceArea * KgAt200, (s, v) => s.aero.rearDownforceArea = v / KgAt200,
                "Держит зад в быстрых поворотах. Добавляет сопротивление воздуха.");
            Add("mass", "Масса с водителем", "кг", 1000, 1500, 5, s => s.body.mass, (s, v) => s.body.mass = v,
                "Легче машина — лучше разгон, торможение и повороты.").shift = stock => stock.body.mass - 1335f;
            Add("weightFront", "Вес на передней оси", "%", 45, 62, 0.5f, s => s.body.frontWeight * 100f, (s, v) => s.body.frontWeight = v / 100f,
                "Больше сзади — лучше старт. Больше спереди — спокойнее в поворотах.").shift = stock => stock.body.frontWeight * 100f - 55f;

            Group("Помощники");
            Toggle("abs", "ABS", s => s.assists.abs, (s, v) => s.assists.abs = v, "Не даёт колёсам заблокироваться при торможении. Клавиша 1.");
            Toggle("traction", "Контроль тяги", s => s.assists.tractionControl, (s, v) => s.assists.tractionControl = v, "Убирает газ, когда колёса буксуют. Для дрифта выключи. Клавиша 2.");
            Toggle("stability", "Контроль заноса", s => s.assists.stability, (s, v) => s.assists.stability = v, "Подтормаживает колесо, чтобы машину не развернуло. Для дрифта выключи. Клавиша 3.");
            Toggle("launchControl", "Launch control", s => s.assists.launchControl, (s, v) => s.assists.launchControl = v, "Держи W и Пробел на месте, потом отпусти Пробел. Клавиша 4.");
            Add("counter", "Помощь в заносе", "%", 0, 100, 5, s => s.assists.counterSteer * 100f, (s, v) => s.assists.counterSteer = v / 100f,
                "Насколько сильно руль сам поворачивается в сторону заноса.");
        }

        private static void Axle(string id, string where, Func<CarSpec, AxleSpec> axle)
        {
            Add(id + "Spring", "Пружины" + where, "Н/мм", 12, 140, 1, s => axle(s).springRate / 1000f, (s, v) => axle(s).springRate = v * 1000f,
                "Жёстче — меньше кренов и острее реакция, но хуже сцепление на неровностях.");
            Add(id + "Bump", "Сжатие" + where, "Н·с/м", 600, 8000, 100, s => axle(s).bumpDamping, (s, v) => axle(s).bumpDamping = v,
                "Как амортизатор сопротивляется, когда колесо идёт вверх.");
            Add(id + "Rebound", "Отбой" + where, "Н·с/м", 800, 12000, 100, s => axle(s).reboundDamping, (s, v) => axle(s).reboundDamping = v,
                "Как быстро подвеска распрямляется. Обычно в 1,5–2 раза больше сжатия.");
            Add(id + "Bar", "Стабилизатор" + where, "Н/мм", 0, 60, 1, s => axle(s).antiRollBar / 1000f, (s, v) => axle(s).antiRollBar = v * 1000f,
                id == "front" ? "Жёстче спереди — машина спокойнее и шире проходит поворот." : "Жёстче сзади — машина охотнее поворачивает и срывается в занос.");
            Add(id + "Height", "Клиренс" + where, "мм", -70, 60, 5, s => axle(s).rideHeightOffset * 1000f, (s, v) => axle(s).rideHeightOffset = v / 1000f,
                "0 — заводская высота. Ниже — меньше кренов, но короче ход подвески.");
        }

        private static void Wheels(string id, string where, Func<CarSpec, AxleSpec> axle)
        {
            Add(id + "Camber", "Развал" + where, "°", -7, 1, 0.1f, s => axle(s).camber, (s, v) => axle(s).camber = v,
                "Минус наклоняет верх колеса внутрь: лучше держит в повороте, хуже на прямой.");
            Add(id + "Toe", "Схождение" + where, "°", -1, 1, 0.05f, s => axle(s).toe, (s, v) => axle(s).toe = v,
                id == "front" ? "Плюс — устойчивее на прямой. Минус — острее вход в поворот." : "Плюс — зад стабильнее. Минус — зад подвижнее.");
            Add(id + "Track", "Колея" + where, "мм", 1440, 1560, 5, s => axle(s).track * 1000f, (s, v) => axle(s).track = v / 1000f,
                id == "front" ? "Шире — меньше кренов, а нос чуть спокойнее в повороте." : "Шире — меньше кренов, а зад чуть цепче в повороте.").shift = stock => axle(stock).track * 1000f - (id == "front" ? 1470f : 1460f);
        }

        private static void Tires(string id, string where, Func<CarSpec, TireSpec> tire)
        {
            var names = new string[Compounds.Length];
            for (int i = 0; i < names.Length; i++) names[i] = Compounds[i].name;
            Add(id + "Compound", "Состав" + where, "", 0, names.Length - 1, 1, s => tire(s).compound, (s, v) => tire(s).compound = Mathf.RoundToInt(v),
                "Мягкие шины цепче, но быстрее изнашиваются и любят прогрев.", null, names);
            Add(id + "Width", "Ширина" + where, "мм", 165, 315, 5, s => tire(s).width * 1000f, (s, v) => tire(s).width = v / 1000f,
                "Шире — больше сцепления под нагрузкой, но колесо тяжелее и катится хуже.");
            Add(id + "Pressure", "Давление" + where, "бар", 1f, 3.4f, 0.1f, s => tire(s).pressure, (s, v) => tire(s).pressure = v,
                "Лучшее давление зависит от состава: у драг-сликов 1,4, у полусликов 2,0, у дорожных 2,2.");
        }

        private static void Group(string name)
        {
            group = name;
            Groups.Add(name);
        }

        private static void Toggle(string id, string name, Func<CarSpec, bool> get, Action<CarSpec, bool> set, string hint) =>
            Add(id, name, "", 0, 1, 1, s => get(s) ? 1f : 0f, (s, v) => set(s, v > 0.5f), hint, null, "Выключен", "Включён");

        private static TuneItem Add(string id, string name, string unit, float min, float max, float step,
            Func<CarSpec, float> get, Action<CarSpec, float> set, string hint, Func<CarSpec, bool> works = null, params string[] options)
        {
            var item = new TuneItem
            {
                id = id, group = group, name = name, unit = unit, hint = hint, min = min, max = max, step = step,
                get = get, set = set, works = works, options = options.Length > 0 ? options : null
            };
            Items.Add(item);
            ById.Add(id, item);
            return item;
        }

        // Параметры, которые зависят от нескольких настроек сразу. Вызывается после всех set.
        public static void Finish(CarSpec spec, CarSpec stock)
        {
            float massRatio = spec.body.mass / stock.body.mass;
            spec.body.inertia = stock.body.inertia * massRatio;

            float lag = Mathf.Pow(spec.engine.boostBar / stock.engine.boostBar, 0.8f);
            spec.engine.turboLagLow = stock.engine.turboLagLow * lag;
            spec.engine.turboLagHigh = stock.engine.turboLagHigh * lag;

            // Заводской прижим уже учтён в сопротивлении самой машины, платим только за добавку.
            spec.aero.dragArea = stock.aero.dragArea + DragPerDownforce * (spec.aero.frontDownforceArea + spec.aero.rearDownforceArea - stock.aero.frontDownforceArea - stock.aero.rearDownforceArea);

            // Каждая следующая передача длиннее предыдущей.
            float[] ratios = spec.gearbox.forwardRatios;
            for (int i = 1; i < ratios.Length; i++) ratios[i] = Mathf.Min(ratios[i], ratios[i - 1] * 0.95f);
            spec.gearbox.launchRpm = Mathf.Min(spec.gearbox.launchRpm, spec.engine.limiterRpm - 500f);

            FinishAxle(spec.front, stock.front);
            FinishAxle(spec.rear, stock.rear);
        }

        private static void FinishAxle(AxleSpec axle, AxleSpec stock)
        {
            // Занизил машину — до отбойников осталось меньше хода.
            axle.bumpTravel = Mathf.Max(0.03f, stock.bumpTravel + (axle.rideHeightOffset - stock.rideHeightOffset) * 0.7f);

            TireSpec tire = axle.tire;
            Compound compound = Compounds[Mathf.Clamp(tire.compound, 0, Compounds.Length - 1)];
            float wider = tire.width / stock.tire.width - 1f;
            tire.gripLong = compound.gripLong;
            tire.gripLat = compound.gripLat;
            tire.peakSlipRatio = compound.peakSlipRatio;
            tire.peakSlipAngle = compound.peakSlipAngle;
            tire.slideShape = compound.slideShape;
            tire.optimalTemperature = compound.optimalTemperature;
            tire.temperatureWindow = compound.temperatureWindow;
            tire.optimalPressure = compound.optimalPressure;
            tire.wearEnergy = compound.wearEnergy * (1f + wider);
            tire.rollingResistance = compound.rollingResistance * (1f + 0.3f * wider);
            tire.inertia = stock.tire.inertia * (1f + 0.6f * wider);
        }
    }
}
