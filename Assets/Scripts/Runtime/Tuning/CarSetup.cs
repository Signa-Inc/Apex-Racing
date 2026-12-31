using System;
using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Настройка машины: только то, что отличается от заводской, и внешний вид.
    [Serializable]
    public class CarSetup
    {
        [Serializable]
        public struct Value
        {
            public string id;
            public float value;
        }

        public string name = "Заводская";
        public List<Value> values = new List<Value>();
        public int engine;                           // мотор другой машины, номер в EngineSwap; 0 — свой
        public CarLook look = new CarLook();

        // Настройка машины для кольца в сюжете. В свободный гараж и на диск не переносится.
        [NonSerialized] public float roadPower = 1f, roadGrip = 1f;

        public CarSetup Copy(string newName)
        {
            var copy = JsonUtility.FromJson<CarSetup>(JsonUtility.ToJson(this));
            copy.roadPower = roadPower;
            copy.roadGrip = roadGrip;
            copy.name = newName;
            return copy;
        }

        public CarSetup With(string id, float value)
        {
            Set(id, value);
            return this;
        }

        public void Set(string id, float value)
        {
            int index = values.FindIndex(v => v.id == id);
            var entry = new Value { id = id, value = value };
            if (index >= 0) values[index] = entry;
            else values.Add(entry);
        }

        public void Forget(string id) => values.RemoveAll(v => v.id == id);

        // Base — заводская машина с выбранным мотором, от неё считаются остальные настройки.
        // Параметры машины с этой настройкой. Чужие и испорченные значения из файла отбрасываются.
        public CarSpec Base(CarSpec stock) => EngineSwap.Into(stock, engine);

        public CarSpec Build(CarSpec stock)
        {
            stock = Base(stock);
            CarSpec spec = stock.Copy();
            foreach (Value entry in values)
            {
                TuneItem item = TuningCatalog.Find(entry.id);
                if (item == null || float.IsNaN(entry.value) || float.IsInfinity(entry.value)) continue;
                item.set(spec, Mathf.Clamp(entry.value, item.Low(stock), item.High(stock)));
            }
            TuningCatalog.Finish(spec, stock);
            if (roadPower > 0f) spec.engine.powerScale *= roadPower;
            if (roadGrip > 0f)
            {
                spec.front.tire.gripLat *= roadGrip;
                spec.rear.tire.gripLat *= roadGrip;
            }
            spec.steering.stockAngle = Mathf.Approximately(spec.steering.maxAngle, stock.steering.maxAngle) ? 0f : stock.steering.maxAngle;    // 0 — выворот заводской
            return spec;
        }

        public bool SameTuning(CarSetup other, CarSpec stock)
        {
            if (Base(stock) != other.Base(stock)) return false;
            CarSpec mine = Build(stock), theirs = other.Build(stock);
            foreach (TuneItem item in TuningCatalog.Items)
                if (Mathf.Abs(item.get(mine) - item.get(theirs)) > item.step * 0.01f) return false;
            return true;
        }
    }

    // Внешний вид. На физику не влияет.
    [Serializable]
    public class CarLook
    {
        public Color paint = new Color(0f, 0.013f, 0.202f);
        public Color second = new Color(1f, 0.109f, 0.019f);    // второй цвет наклеек
        public int livery = 1;                                  // номер в Liveries
        public int tint;                                        // номер в Tints
        public bool wing = true;
        public int finish = 1;                                  // номер в Finishes
        public Color rims = new Color(0.36f, 0.37f, 0.39f);
        public Color calipers = new Color(0.55f, 0.03f, 0.02f);
        public bool neon;
        public Color neonColor = new Color(0.1f, 0.55f, 1f);

        public static readonly string[] Finishes = { "Глянец", "Металлик", "Матовая" };
        public static readonly string[] Liveries = { "Один цвет", "C-West" };
        public static readonly string[] Tints = { "Нет", "Лёгкая", "Глухая" };

        public CarLook Copy() => JsonUtility.FromJson<CarLook>(JsonUtility.ToJson(this));
    }

    // Готовые конфиги. Каждый проверен замерами в PresetTests.
    public static class SetupLibrary
    {
        public static readonly CarSetup[] Presets = { Stock(), Drag(), Drift(), Track(), City(), Rally() };

        public static CarSetup Stock() => new CarSetup();

        // --- Другие машины ---
        // Рецепты те же, что у Silvia, но пружины, амортизаторы, масса и передачи пересчитаны под машину.

        public static CarSetup[] ForSkyline(CarSpec car) => Fit(car,
            drag => drag.With("power", 170).With("frontShare", 35).With("center", 600).With("frontCompound", 4).With("frontWidth", 255).With("frontPressure", 1.4f).With("launch", 6000),
            drift => drift.With("frontShare", 0).With("power", 120),
            track => track.With("power", 120).With("center", 400),
            city => city);

        public static CarSetup[] ForSupra(CarSpec car) => Fit(car,
            drag => drag.With("power", 165).With("limiter", 7600), drift => drift.With("power", 110).With("limiter", 7200), track => track.With("limiter", 7100), city => city);

        public static CarSetup[] ForM5(CarSpec car) => Fit(car,
            drag => drag.With("power", 170).With("limiter", 7800), drift => drift.With("power", 125).With("limiter", 7600), track => track.With("limiter", 7600), city => city);

        public static CarSetup[] ForPorsche(CarSpec car) => Fit(car,
            drag => drag.With("power", 150).With("frontCompound", 4).With("frontPressure", 1.4f).With("launch", 6000),
            drift => drift.With("frontShare", 0).With("power", 110), track => track.With("power", 115), city => city);

        public static CarSetup[] ForAudi(CarSpec car) => Fit(car,
            drag => drag.With("power", 140).With("limiter", 8400).With("frontCompound", 4).With("frontPressure", 1.4f).With("frontWidth", 225).With("launch", 6000),
            drift => drift.With("frontShare", 0).With("power", 100).With("limiter", 8300), track => track.With("power", 110).With("limiter", 8400),
            city => city, rally => rally.With("power", 105).With("limiter", 8400));

        // Лёгкие машины с маленькими моторами: в драге и дрифте силы добавляем щедро.
        public static CarSetup[] ForStreet(CarSpec car) => Fit(car,
            drag => drag.With("power", 160).With("limiter", car.engine.limiterRpm), drift => drift.With("power", 125).With("limiter", car.engine.limiterRpm),
            track => track.With("power", 115).With("limiter", car.engine.limiterRpm), city => city);

        // Мощные машины последних лет настраиваются как гиперкары.
        public static CarSetup[] ForAllWheel(CarSpec car) => FitHyper(car, true);
        public static CarSetup[] ForRearWheel(CarSpec car) => FitHyper(car, false);

        // Гиперкары и так цепкие и мощные: рецепты добавляют меньше сил, а в дрифте даже убавляют.
        public static CarSetup[] ForChiron(CarSpec car) => FitHyper(car, true);
        public static CarSetup[] ForLaFerrari(CarSpec car) => FitHyper(car, false);
        public static CarSetup[] ForRevuelto(CarSpec car) => FitHyper(car, true);
        public static CarSetup[] ForGemera(CarSpec car) => FitHyper(car, true);
        public static CarSetup[] ForMcLarenP1(CarSpec car) => FitHyper(car, false);
        public static CarSetup[] ForZondaRevolucion(CarSpec car) => FitHyper(car, false);

        private static CarSetup[] FitHyper(CarSpec car, bool allWheels)
        {
            int ownDrift = Mathf.Clamp(Mathf.RoundToInt(55000f / car.engine.PeakPower(out _)) , 70, 100);
            return Fit(car,
                drag => (allWheels ? drag.With("frontCompound", 4).With("frontPressure", 1.4f).With("frontWidth", car.front.tire.width * 1000f) : drag).With("power", 115).With("limiter", car.engine.limiterRpm),
                drift => drift.With("frontShare", 0).With("power", ownDrift).With("limiter", car.engine.limiterRpm),
                track => track.With("power", 105).With("limiter", car.engine.limiterRpm).With("aeroFront", 150).With("aeroRear", 250),
                city => city.With("power", 100));
        }

        private static CarSetup[] Fit(CarSpec car, Func<CarSetup, CarSetup> drag, Func<CarSetup, CarSetup> drift, Func<CarSetup, CarSetup> track, Func<CarSetup, CarSetup> city,
            Func<CarSetup, CarSetup> rally = null) =>
            new[] { Stock(), drag(Fit(Drag(), car)), drift(Fit(Drift(), car)), track(Fit(Track(), car)), city(Fit(City(), car)), rally == null ? Fit(Rally(), car) : rally(Fit(Rally(), car)) };

        // Во сколько раз пружина этой машины жёстче, чем у Silvia, во столько раз жёстче и пружина в конфиге. Масса и колея сдвигаются на разницу.
        private static readonly string[] Scaled = { "Spring", "Bump", "Rebound", "Bar", "gear", "final", "brakes", "handbrake", "flywheel" };
        private static readonly string[] Moved = { "mass", "weightFront", "frontTrack", "rearTrack", "frontWidth", "rearWidth", "limiter", "bias" };

        private static CarSetup Fit(CarSetup recipe, CarSpec car)
        {
            CarSpec silvia = CarLibrary.SilviaS15();
            var setup = new CarSetup { name = recipe.name };
            foreach (CarSetup.Value entry in recipe.values)
            {
                TuneItem item = TuningCatalog.Find(entry.id);
                if (item.id == "boost" && car.engine.turboShare <= 0f) continue;
                float value = entry.value, mine = item.get(car), theirs = item.get(silvia);
                if (Array.Exists(Scaled, item.id.Contains)) value *= mine / theirs;
                else if (Array.IndexOf(Moved, item.id) >= 0) value += mine - theirs;
                setup.Set(item.id, item.Snap(value, car));
            }
            return setup;
        }

        // Быстрый старт и прямая: липкий мягкий зад, узкий лёгкий перед, короткий ряд.
        private static CarSetup Drag() => new CarSetup { name = "Драг" }
            .With("power", 155).With("boost", 1.4f).With("limiter", 8000).With("nitro", 80).With("nitroTime", 8)
            .With("final", 3.7f).With("gear1", 3.1f).With("gear2", 2.05f).With("gear3", 1.5f).With("gear4", 1.18f).With("gear5", 0.95f).With("gear6", 0.76f)
            .With("shift", 0.08f).With("clutch", 3f).With("launch", 5000)
            .With("rearAccel", 80).With("rearDecel", 30).With("rearPreload", 150)
            .With("frontSpring", 24).With("frontBump", 1600).With("frontRebound", 1500).With("frontBar", 6)
            .With("rearSpring", 26).With("rearBump", 2600).With("rearRebound", 3200).With("rearBar", 24)
            .With("frontCamber", 0).With("frontToe", 0.05f).With("rearCamber", -0.2f).With("rearToe", 0.05f)
            .With("frontCompound", 1).With("frontWidth", 185).With("frontPressure", 2.4f)
            .With("rearCompound", 4).With("rearWidth", 285).With("rearPressure", 1.4f)
            .With("mass", 1180).With("weightFront", 52);

        // Долгий управляемый занос: большой выворот, цепкий перед, скользкий зад, заваренный дифференциал.
        private static CarSetup Drift() => new CarSetup { name = "Дрифт" }
            .With("power", 130).With("boost", 1.1f).With("limiter", 7800).With("flywheel", 0.1f)
            .With("final", 4.1f).With("shift", 0.12f).With("clutch", 2.8f)
            .With("rearWelded", 1)
            .With("frontSpring", 60).With("frontBump", 3000).With("frontRebound", 5200).With("frontBar", 22).With("frontHeight", -35)
            .With("rearSpring", 44).With("rearBump", 2500).With("rearRebound", 4400).With("rearBar", 8).With("rearHeight", -30)
            .With("steer", 72).With("ackermann", 20).With("caster", 8)
            .With("frontCamber", -4).With("frontToe", -0.15f).With("frontTrack", 1510).With("rearCamber", -1).With("rearToe", 0.15f)
            .With("frontCompound", 2).With("frontWidth", 225).With("frontPressure", 2.2f)
            .With("rearCompound", 0).With("rearWidth", 225).With("rearPressure", 2.4f)
            .With("handbrake", 4800).With("bias", 64).With("mass", 1240).With("weightFront", 53)
            .With("traction", 0).With("stability", 0).With("counter", 90);

        // Быстрый круг: полуслики, жёсткая низкая подвеска, прижим.
        private static CarSetup Track() => new CarSetup { name = "Трек" }
            .With("power", 125).With("boost", 1f).With("limiter", 7800).With("flywheel", 0.1f)
            .With("final", 3.85f).With("gear1", 3.1f).With("gear2", 2.1f).With("gear3", 1.58f).With("gear4", 1.26f).With("gear5", 1.04f).With("gear6", 0.86f)
            .With("shift", 0.1f).With("clutch", 2.5f)
            .With("rearAccel", 45).With("rearDecel", 30).With("rearPreload", 80)
            .With("frontSpring", 75).With("frontBump", 3600).With("frontRebound", 6400).With("frontBar", 28).With("frontHeight", -45)
            .With("rearSpring", 66).With("rearBump", 3300).With("rearRebound", 5900).With("rearBar", 12).With("rearHeight", -40)
            .With("frontCamber", -3).With("frontToe", -0.05f).With("rearCamber", -2.2f).With("rearToe", 0.15f)
            .With("frontTrack", 1500).With("rearTrack", 1500)
            .With("frontCompound", 3).With("frontWidth", 245).With("frontPressure", 2f)
            .With("rearCompound", 3).With("rearWidth", 265).With("rearPressure", 2f)
            .With("brakes", 7800).With("bias", 63).With("aeroFront", 70).With("aeroRear", 125).With("mass", 1180).With("weightFront", 54);

        // Спокойная быстрая езда: клиренс, мягкий ход, длинные передачи, зад не срывается.
        private static CarSetup City() => new CarSetup { name = "Город" }
            .With("power", 110).With("band", 92).With("final", 3.3f).With("shift", 0.2f)
            .With("rearAccel", 25).With("rearDecel", 25)
            .With("frontSpring", 25).With("frontBump", 1700).With("frontRebound", 3200).With("frontBar", 20).With("frontHeight", 15)
            .With("rearSpring", 23).With("rearBump", 1600).With("rearRebound", 3000).With("rearBar", 7).With("rearHeight", 15)
            .With("rearToe", 0.25f).With("ackermann", 80)
            .With("frontCompound", 2).With("frontWidth", 215).With("rearCompound", 2).With("rearWidth", 235)
            .With("brakes", 5800).With("bias", 67);

        // Грунт и прыжки: высокая посадка с длинным ходом, короткий ряд, блокировки тянут из поворота, тормоза больше назад.
        private static CarSetup Rally() => new CarSetup { name = "Ралли" }
            .With("power", 125).With("boost", 1f).With("limiter", 7600).With("flywheel", 0.1f)
            .With("final", 4f).With("shift", 0.1f).With("clutch", 2.5f)
            .With("rearAccel", 50).With("rearDecel", 30).With("rearPreload", 80)
            .With("frontSpring", 38).With("frontBump", 3200).With("frontRebound", 4600).With("frontBar", 14).With("frontHeight", 55)
            .With("rearSpring", 34).With("rearBump", 3000).With("rearRebound", 4200).With("rearBar", 6).With("rearHeight", 55)
            .With("steer", 52).With("frontCamber", -1.5f).With("rearCamber", -1).With("rearToe", 0.2f)
            .With("frontCompound", 3).With("frontWidth", 215).With("rearCompound", 3).With("rearWidth", 225)
            .With("brakes", 5600).With("bias", 60).With("handbrake", 4200).With("mass", 1210)
            .With("traction", 0).With("stability", 0);
    }
}
