using System;
using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Настройки для новичка: их мало, и каждая двигает сразу несколько настоящих.
    // Соотношение перёд/зад из выбранного конфига при этом сохраняется.
    public static class SimpleTuning
    {
        public static readonly List<TuneItem> Items = new List<TuneItem>();
        public static readonly List<string> Groups = new List<string>();
        private static string group;

        static SimpleTuning()
        {
            Group("Мотор и вес");
            Same("power", "Чем больше, тем быстрее разгон. На заднем приводе лишняя мощность уходит в дым.");
            Same("final", "Больше — резче разгон, меньше — выше максималка.", "Разгон или максималка");
            Same("nitro", "Добавка мощности на несколько секунд. Клавишу смотри в «Параметрах».");
            Same("mass", "Легче — лучше всё: разгон, торможение и повороты.");

            Group("Подвеска");
            Add("simpleStiffness", "Жёсткость подвески", "Н/мм", 16, 120, 2,
                s => (s.front.springRate + s.rear.springRate) / 2000f,
                (setup, s, v) =>
                {
                    float ratio = v * 2000f / (s.front.springRate + s.rear.springRate);
                    Scale(setup, s, ratio, "frontSpring", "rearSpring", "frontBar", "rearBar");
                    Scale(setup, s, Mathf.Sqrt(ratio), "frontBump", "rearBump", "frontRebound", "rearRebound");
                },
                "Мягче — комфорт и сцепление на плохой дороге. Жёстче — меньше кренов и быстрее реакция. Амортизаторы подстроятся сами.",
                "frontSpring", "rearSpring", "frontBar", "rearBar", "frontBump", "rearBump", "frontRebound", "rearRebound");
            Add("simpleHeight", "Высота машины", "мм", -60, 50, 5,
                s => (s.front.rideHeightOffset + s.rear.rideHeightOffset) * 500f,
                (setup, s, v) => Shift(setup, s, v - (s.front.rideHeightOffset + s.rear.rideHeightOffset) * 500f, "frontHeight", "rearHeight"),
                "Ниже — устойчивее в повороте. 0 — как с завода.", "frontHeight", "rearHeight");
            Add("simpleBalance", "Склонность к заносу", "%", 10, 90, 5,
                s => 100f * s.rear.antiRollBar / Mathf.Max(1f, s.front.antiRollBar + s.rear.antiRollBar),
                (setup, s, v) =>
                {
                    float both = Mathf.Max(20f, (s.front.antiRollBar + s.rear.antiRollBar) / 1000f);
                    Put(setup, "frontBar", both * (1f - v / 100f));
                    Put(setup, "rearBar", both * v / 100f);
                },
                "Меньше — машина спокойная и шире проходит поворот. Больше — зад охотнее уходит в занос.", "frontBar", "rearBar");
            Add("simpleAero", "Прижим воздухом", "кг", 0, 300, 10,
                s => Total(s),
                (setup, s, v) =>
                {
                    float now = Total(s);
                    float front = now > 5f ? Mathf.Clamp(Value("aeroFront", s) / now, 0.2f, 0.6f) : 0.4f;
                    Put(setup, "aeroFront", v * front);
                    Put(setup, "aeroRear", v - Mathf.Min(v * front, TuningCatalog.Find("aeroFront").max));
                },
                "Больше — крепче держит в быстрых поворотах, но ниже максималка.", "aeroFront", "aeroRear");

            Group("Шины и тормоза");
            TuneItem compound = TuningCatalog.Find("rearCompound");
            TuneItem tires = Add("simpleTires", "Шины", "", compound.min, compound.max, 1, compound.get,
                (setup, s, v) =>
                {
                    Put(setup, "frontCompound", v);
                    Put(setup, "rearCompound", v);
                    float pressure = TuningCatalog.Compounds[Mathf.RoundToInt(v)].optimalPressure;
                    Put(setup, "frontPressure", pressure);
                    Put(setup, "rearPressure", pressure);
                },
                "Чем правее, тем цепче, но быстрее изнашиваются. Давление подберётся само.", "frontCompound", "rearCompound", "frontPressure", "rearPressure");
            tires.options = compound.options;
            Add("simpleWidth", "Ширина шин", "мм", 175, 305, 5,
                s => (s.front.tire.width + s.rear.tire.width) * 500f,
                (setup, s, v) => Shift(setup, s, v - (s.front.tire.width + s.rear.tire.width) * 500f, "frontWidth", "rearWidth"),
                "Шире — больше сцепления, но колёса тяжелее.", "frontWidth", "rearWidth");
            Same("brakes", "Больше — сильнее тормозит. С ABS колёса не заблокируются.");
            Same("handbrake", "Сильнее — легче сорвать машину в занос Пробелом.");

            Group("Дрифт");
            Same("steer", "Больше — можно держать занос под большим углом.");
            Same("rearWelded", "Заваренный крутит оба задних колеса вместе: занос ровнее, но в обычном повороте машина упирается.");
            Same("counter", "Руль сам держит занос. 100% — проще всего, 0% — всё руками.");

            Group("Помощники");
            Same("abs", "Не даёт колёсам заблокироваться при торможении.");
            Same("traction", "Не даёт буксовать на разгоне. Для дрифта выключи.");
            Same("stability", "Не даёт машине развернуться. Для дрифта выключи.");
            Same("launchControl", "Быстрый старт: держи W и Пробел, потом отпусти Пробел.");
        }

        public static TuneItem Find(string id) => Items.Find(i => i.id == id);

        private static void Group(string name)
        {
            group = name;
            Groups.Add(name);
        }

        // Та же настройка, что у профи, но объяснена проще.
        private static void Same(string id, string hint, string name = null)
        {
            TuneItem source = TuningCatalog.Find(id);
            Items.Add(new TuneItem
            {
                id = id, group = group, name = name ?? source.name, unit = source.unit, hint = hint, min = source.min, max = source.max,
                step = source.step, get = source.get, set = source.set, options = source.options, works = source.works, shift = source.shift
            });
        }

        private static TuneItem Add(string id, string name, string unit, float min, float max, float step,
            Func<CarSpec, float> get, Action<CarSetup, CarSpec, float> change, string hint, params string[] parts)
        {
            var item = new TuneItem
            {
                id = id, group = group, name = name, unit = unit, hint = hint, min = min, max = max, step = step, get = get, change = change, parts = parts
            };
            Items.Add(item);
            return item;
        }

        private static float Value(string id, CarSpec spec) => TuningCatalog.Find(id).get(spec);
        private static float Total(CarSpec spec) => Mathf.Max(0f, Value("aeroFront", spec)) + Mathf.Max(0f, Value("aeroRear", spec));

        private static void Put(CarSetup setup, string id, float value)
        {
            TuneItem item = TuningCatalog.Find(id);
            setup.Set(id, Mathf.Clamp(value, item.min, item.max));
        }

        private static void Scale(CarSetup setup, CarSpec spec, float ratio, params string[] ids)
        {
            foreach (string id in ids) Put(setup, id, Value(id, spec) * ratio);
        }

        private static void Shift(CarSetup setup, CarSpec spec, float amount, params string[] ids)
        {
            foreach (string id in ids) Put(setup, id, Value(id, spec) + amount);
        }
    }
}
