using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Детали, которые покупают в мастерской сюжета. У каждой четыре ступени, нулевая — заводская.
    public class StoryPart
    {
        public string id, title, about;
        public float price;                          // во сколько раз дороже обычной детали
        public System.Func<CarSpec, string> shows;   // что именно изменится, цифрой
    }

    public static class StoryParts
    {
        public const int Stages = 4;
        private static readonly int[] Prices = { 1200, 3000, 7000, 15000 };

        public static readonly StoryPart[] All =
        {
            new StoryPart { id = "engine", title = "Мотор", about = "Больше мощности. Главное на прямой и в драге", price = 1.3f, shows = s => $"{s.engine.PeakPower(out _):0} л.с." },
            new StoryPart { id = "tires", title = "Шины", about = "Крепче держат на старте, в поворотах и на торможении", price = 1.1f, shows = Rubber },
            new StoryPart { id = "weight", title = "Кузов", about = "Снимаем лишнее. Лёгкая машина лучше разгоняется, тормозит и поворачивает", price = 1f, shows = s => $"{s.body.mass:0} кг" },
            new StoryPart { id = "gearbox", title = "Коробка", about = "Передачи включаются быстрее, сцепление держит сильный мотор", price = 0.8f, shows = s => $"{s.gearbox.shiftTime:0.00} с".Replace('.', ',') },
            new StoryPart { id = "chassis", title = "Подвеска и тормоза", about = "Меньше кренов, крепче тормоза. Нужны на кольце, а не на прямой", price = 0.8f, shows = s => $"{(s.front.springRate + s.rear.springRate) / 2000f:0} Н/мм" },
            new StoryPart { id = "nitro", title = "Закись азота", about = "Добавка мощности на несколько секунд. Держи клавишу на полном газу", price = 0.9f, shows = s => s.nitro.power < 1f ? "нет" : $"+{s.nitro.power:0} л.с." }
        };

        private static string Rubber(CarSpec s)
        {
            string front = TuningCatalog.Compounds[s.front.tire.compound].name, rear = TuningCatalog.Compounds[s.rear.tire.compound].name;
            return (front == rear ? front : $"{front}, сзади {rear.ToLower()}") + $", {s.rear.tire.width * 1000f:0} мм";
        }

        public static int IndexOf(string id) => System.Array.FindIndex(All, part => part.id == id);

        // Дорогой машине и детали нужны дороже.
        public static int Price(int part, int stage, int carPrice)
        {
            float price = Prices[stage - 1] * All[part].price * Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(10000f, 60000f, carPrice));
            return Mathf.RoundToInt(price / 100f) * 100;
        }

        // Значение между ступенями: у соперников ступень бывает дробной.
        private static float At(float stage, params float[] values)
        {
            stage = Mathf.Clamp(stage, 0f, Stages);
            int low = Mathf.Min((int)stage, Stages - 1);
            return Mathf.Lerp(values[low], values[low + 1], stage - low);
        }

        // Рита ставит детали и настраивает машину под вид заезда.
        public static CarSetup Setup(CarInfo info, float[] stages, bool drift, int swap = 0, bool dirt = false)
        {
            swap = EngineSwap.Clean(info, swap);
            CarSpec stock = EngineSwap.Into(info.Stock, swap);
            // Для заноса за основу взят готовый дрифтовый конфиг, но сила, шины и вес в нём зависят от купленных деталей.
            CarSetup setup = drift ? info.Presets[2].Copy("Сюжет") : dirt ? info.Presets[5].Copy("Сюжет") : new CarSetup { name = "Сюжет" };
            if (dirt) setup.Forget("boost");         // от раллийного конфига нужны подвеска и передачи, а не мотор
            EngineSwap.Put(setup, info, swap);
            CarSpec from = setup.Build(info.Stock);
            float engine = stages[0], tires = stages[1], weight = stages[2], gearbox = stages[3], chassis = stages[4], nitro = stages[5];

            float power = drift ? from.engine.powerScale * 100f * 0.85f : 100f;
            power *= EngineScale(engine);
            // Гигантский чужой мотор для заноса Рита придушивает: иначе машину не удержать.
            if (drift && swap > 0) power = Mathf.Min(power, 100f * DriftPower / stock.engine.PeakPower(out _));
            setup.Set("power", power);
            if (engine > 0f) setup.Set("limiter", Mathf.Max(from.engine.limiterRpm, stock.engine.limiterRpm + 100f * engine));

            // Состав меняется ступенями: сначала цепче зад, потом перед, и так два раза. Ширина растёт плавно.
            const int best = 3;                       // полуслики: драг-слики держат только на прямой
            int step = Mathf.FloorToInt(tires);
            float wider = At(tires, 0f, 5f, 15f, 25f, 40f);
            if (drift)
            {
                // Сзади остаётся жёсткая резина: на цепкой машина не поедет боком.
                setup.Set("frontCompound", Mathf.Min(best, 1 + (step + 1) / 2));
                setup.Set("frontWidth", from.front.tire.width * 1000f + wider * 0.6f);
            }
            else
            {
                foreach (string axle in new[] { "front", "rear" })
                {
                    bool rear = axle == "rear";
                    int own = (rear ? stock.rear : stock.front).tire.compound, compound = Mathf.Max(own, Mathf.Min(best, own + (rear ? step + 1 : step) / 2));
                    setup.Set(axle + "Compound", compound);
                    setup.Set(axle + "Pressure", TuningCatalog.Compounds[compound].optimalPressure);
                }
                setup.Set("frontWidth", stock.front.tire.width * 1000f + wider);
                setup.Set("rearWidth", stock.rear.tire.width * 1000f + wider);
            }

            setup.Set("mass", stock.body.mass * At(weight, 1f, 0.97f, 0.94f, 0.91f, 0.88f));
            setup.Set("shift", stock.gearbox.shiftTime * At(gearbox, 1f, 0.8f, 0.62f, 0.45f, 0.32f));
            setup.Set("clutch", Mathf.Max(from.gearbox.clutchCapacity, At(gearbox, 2f, 2.3f, 2.6f, 3f, 3.4f)));

            float stiff = At(chassis, 1f, 1.15f, 1.35f, 1.6f, 1.9f);
            if (dirt)
            {
                // На грунте подвеска остаётся высокой и мягкой, ступени лишь немного её подтягивают.
                float firm = At(chassis, 0.9f, 0.95f, 1f, 1.05f, 1.1f);
                foreach ((string id, float value) in new[]
                {
                    ("frontSpring", from.front.springRate / 1000f), ("rearSpring", from.rear.springRate / 1000f),
                    ("frontBump", from.front.bumpDamping), ("rearBump", from.rear.bumpDamping),
                    ("frontRebound", from.front.reboundDamping), ("rearRebound", from.rear.reboundDamping)
                }) setup.Set(id, value * firm);
            }
            else if (!drift)
            {
                foreach ((string id, float value) in new[]
                {
                    ("frontSpring", stock.front.springRate / 1000f), ("rearSpring", stock.rear.springRate / 1000f),
                    ("frontBar", stock.front.antiRollBar / 1000f), ("rearBar", stock.rear.antiRollBar / 1000f)
                }) setup.Set(id, value * stiff);
                foreach ((string id, float value) in new[]
                {
                    ("frontBump", stock.front.bumpDamping), ("rearBump", stock.rear.bumpDamping),
                    ("frontRebound", stock.front.reboundDamping), ("rearRebound", stock.rear.reboundDamping)
                }) setup.Set(id, value * Mathf.Sqrt(stiff));
                float lower = At(chassis, 0f, -10f, -20f, -30f, -40f);
                setup.Set("frontHeight", stock.front.rideHeightOffset * 1000f + lower);
                setup.Set("rearHeight", stock.rear.rideHeightOffset * 1000f + lower);
            }
            setup.Set("brakes", Mathf.Max(from.brakes.maxTorque, stock.brakes.maxTorque) * At(chassis, 1f, 1.08f, 1.16f, 1.25f, 1.35f));

            setup.Set("nitro", At(nitro, 0f, 25f, 45f, 65f, 90f));
            setup.Set("nitroTime", At(nitro, 5f, 5f, 6f, 7f, 8f));
            return setup;
        }

        // Кольцевой комплект босса входит в приз. У драга и заноса свои настройки.
        // Мощность и боковое сцепление заданы для машины при выдаче, до покупок игрока.
        public static CarSetup Road(CarInfo info, float[] stages, int swap = 0, bool dirt = false)
        {
            CarSetup setup = Setup(info, stages, false, swap, dirt);
            (float power, float grip) = info.id switch
            {
                "s15" => (250f, 1f),
                "m5e34" => (380f, 1.14f),
                "rx7" => (510f, 1.29f),
                "s1" => (680f, 1.35f),
                "gt500" => (880f, 1.85f),
                "gt3" => (1100f, 1.81f),
                "p1" => (1400f, 1.96f),
                "gemera" => (1750f, 2.36f),
                "revuelto" => (2200f, 2.64f),
                "laferrari" => (2750f, 2.85f),
                "zonda" => (3450f, 2.94f),
                _ => (0f, 0f)
            };
            if (power == 0f) return setup;
            int given = (int)(StoryBook.Events.FirstOrDefault(e => e.prize == info.id)?.prizeStage ?? 0f);
            float extra = Mathf.Max(0f, stages[1] - given) + Mathf.Max(0f, stages[4] - given);
            float stockGrip = info.id == "s15" || info.id == "m5e34" ? 1f : 1.28f;
            setup.roadGrip = grip / stockGrip * (1f + 0.035f * extra + (info.id == "s15" ? 0.025f * stages[0] : 0f));
            if (swap == 0) setup.roadPower = power / (info.Stock.engine.PeakPower(out _) * EngineScale(given));
            return setup;
        }

        private static float EngineScale(float stage) => At(stage, 1f, 1.15f, 1.3f, 1.5f, 1.75f);

        private const float DriftPower = 550f;        // л.с.

        public static float[] Even(float stage)
        {
            var stages = new float[All.Length];
            for (int i = 0; i < stages.Length; i++) stages[i] = stage;
            return stages;
        }

        // Мерка силы соперников: машина со всеми деталями такой ступени.
        public static CarSpec Yardstick(float stage, string car = "s15", bool dirt = false)
        {
            CarInfo info = CarLibrary.Find(car);
            return Setup(info, Even(stage), false, 0, dirt).Build(info.Stock);
        }

        // Машина, которую дали всем на заезд: настройка одна и та же.
        public static CarSetup Lent(StoryEvent one) => Setup(CarLibrary.Find(one.loan), Even(one.loanStage), one.Drift, 0, one.Dirt);

        public static CarSpec Yardstick(StoryEvent one)
        {
            if (one.kind != RaceKind.Circuit || one.side) return Yardstick(one.Power, one.mark, one.Dirt);
            if (one.loan != null) return EntryCar(one);
            float[] stages = Even(StoryBook.PrizeBefore(one)?.prizeStage ?? 0f);
            foreach (string part in one.Parts) stages[IndexOf(part)]++;
            CarInfo info = CarLibrary.Find(one.mark);
            return Road(info, stages, 0, one.Dirt).Build(info.Stock);
        }

        // Приз как его отдали, без покупок. На одолженной машине у всех одна настройка.
        public static CarSpec EntryCar(StoryEvent one)
        {
            if (one.loan != null) return Lent(one).Build(CarLibrary.Find(one.loan).Stock);
            StoryEvent gift = StoryBook.PrizeBefore(one);
            CarInfo info = CarLibrary.Find(gift?.prize ?? StoryBook.FirstCar);
            float[] stages = Even(gift?.prizeStage ?? 0f);
            return (one.kind == RaceKind.Circuit ? Road(info, stages, 0, one.Dirt) : Setup(info, stages, one.Drift)).Build(info.Stock);
        }

        // Одно число, чтобы сравнить машины до старта: разгон и сцепление в поворотах.
        public static int Rating(CarSpec car)
        {
            float quarter = DragEstimate.Time(car, 1f);
            float grip = (car.front.tire.gripLat + car.rear.tire.gripLat) * 0.5f;
            return Mathf.RoundToInt(500f * (0.65f * Mathf.Pow(14.7f / quarter, 2f) + 0.35f * grip));
        }
    }
}
