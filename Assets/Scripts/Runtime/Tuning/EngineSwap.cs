using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Свап: мотор другой машины со своей мощностью, массой, характером и звуком.
    public static class EngineSwap
    {
        public class Donor
        {
            public string car, name;                  // с какой машины и как называется
            public float weight;                      // кг, мотор с навесным
            public int number;                        // с единицы: так он записан в конфигах
            public CarInfo Info => CarLibrary.Find(car);
            public int Power => power > 0 ? power : power = Mathf.RoundToInt(Info.Stock.engine.PeakPower(out _));
            private int power;
        }

        // Номера записаны в сохранённые конфиги: новые моторы добавлять только в конец.
        public static readonly Donor[] All =
        {
            New("s15", "Турбо 2.0", 150), New("ae86", "Гоночный 1.6", 130), New("rx7", "Роторный битурбо 1.3", 200), New("r34", "Битурбо 2.6", 255),
            New("supra", "Битурбо 3.0", 230), New("r35", "Битурбо V6 3.8", 276), New("m5e34", "Рядный 3.8", 230), New("m5f90", "Битурбо V8 4.4", 230),
            New("vaz2107", "Турбо 1.8", 140), New("gt500", "Компрессорный V8 5.2", 290), New("p911", "Оппозит 3.8", 200), New("gt3", "Оппозит 4.0", 195),
            New("f40", "Битурбо V8 2.9", 210), New("s1", "Турбо 2.1", 190),
            // Номера 15 и 16 были у убранных машин, их больше не занимать.
            New("chiron", "Четыре турбины W16 8.0", 435, 2), New("laferrari", "Гибрид V12 6.3", 360), New("revuelto", "Гибрид V12 6.5", 370), New("gemera", "Гибрид V8 5.0", 330),
            New("p1", "Гибрид V8 3.8", 300), New("zonda", "V12 6.0", 240), New("turbos", "Оппозит битурбо 3.7", 235)
        };

        // Мотор за водителем: вес ложится на заднюю ось.
        private static readonly string[] Rear = { "p911", "gt3", "turbos", "f40", "chiron", "laferrari", "revuelto", "gemera", "p1", "zonda" };
        // Что из настроек мотора к новому уже не подходит. Главную пару пересчитываем отдельно.
        private static readonly string[] Own = { "power", "boost", "band", "limiter", "flywheel", "launch" };

        private static int count;
        private static Donor New(string car, string name, float weight, int skip = 0) => new Donor { car = car, name = name, weight = weight, number = count += skip + 1 };

        // Все моторы от слабого к сильному: так их листает экран настройки.
        public static readonly Donor[] ByPower = All.OrderBy(d => d.Power).ToArray();

        public static Donor Find(int number) => Array.Find(All, d => d.number == number);
        public static Donor OwnOf(CarInfo info) => Array.Find(All, d => d.car == info.Kin);
        private static Donor OwnOf(CarSpec stock) => Array.Find(All, d => d.Info.Stock.displayName == stock.displayName);

        // Свой мотор машины и «мотора нет» — одно и то же.
        public static int Clean(CarInfo info, int number) => Find(number) == null || Find(number).car == info.Kin ? 0 : number;
        public static string Voice(CarInfo info, int number) => Find(number)?.car ?? info.Kin;

        private static readonly Dictionary<(string, int), CarSpec> ready = new Dictionary<(string, int), CarSpec>();

        // Заводская машина с другим мотором. Общий экземпляр: менять его нельзя.
        public static CarSpec Into(CarSpec stock, int number)
        {
            Donor donor = Find(number), own = OwnOf(stock);
            if (donor == null || donor == own) return stock;
            if (ready.TryGetValue((stock.displayName, number), out CarSpec known)) return known;
            CarSpec spec = stock.Copy(), from = donor.Info.Stock;
            spec.engine = from.Copy().engine;
            // Мотор крутится до других оборотов: главную пару подбираем так, чтобы передачи остались той же длины.
            spec.gearbox.finalDrive *= spec.engine.limiterRpm / stock.engine.limiterRpm;
            spec.gearbox.launchRpm = from.gearbox.launchRpm;
            spec.gearbox.clutchCapacity = Mathf.Max(stock.gearbox.clutchCapacity, from.gearbox.clutchCapacity);

            float extra = donor.weight - (own?.weight ?? 200f), front = Array.IndexOf(Rear, own?.car) >= 0 ? 0.2f : 0.85f;
            float frontWas = stock.body.mass * stock.body.frontWeight, rearWas = stock.body.mass - frontWas;
            float frontNow = frontWas + extra * front, rearNow = rearWas + extra * (1f - front);
            spec.body.mass = frontNow + rearNow;
            spec.body.frontWeight = frontNow / spec.body.mass;
            spec.body.inertia = stock.body.inertia * (spec.body.mass / stock.body.mass);
            Stiffen(spec.front, frontNow / frontWas);
            Stiffen(spec.rear, rearNow / rearWas);
            return ready[(stock.displayName, number)] = spec;
        }

        // Под другой вес — другие пружины: посадка и характер остаются прежними.
        private static void Stiffen(AxleSpec axle, float load)
        {
            axle.springRate *= load;
            axle.antiRollBar *= load;
            axle.bumpDamping *= Mathf.Sqrt(load);
            axle.reboundDamping *= Mathf.Sqrt(load);
        }

        // Ставит мотор в настройку. Доработки прежнего мотора остались на нём, длина передач сохраняется.
        public static void Put(CarSetup setup, CarInfo info, int number)
        {
            number = Clean(info, number);
            if (setup.engine == number) return;
            CarSpec before = setup.Build(info.Stock);
            setup.engine = number;
            foreach (string id in Own) setup.Forget(id);
            if (setup.values.Exists(v => v.id == "final"))
                setup.Set("final", before.gearbox.finalDrive * setup.Base(info.Stock).engine.limiterRpm / before.engine.limiterRpm);
            if (setup.values.Exists(v => v.id == "mass"))
                setup.Set("mass", before.body.mass + setup.Base(info.Stock).body.mass - Into(info.Stock, 0).body.mass);
        }

        // Что изменится в цифрах.
        public static string Facts(CarInfo info, int number)
        {
            CarSpec spec = Into(info.Stock, number);
            float extra = spec.body.mass - info.Stock.body.mass;
            string weight = Mathf.Abs(extra) < 1f ? "масса прежняя" : $"{(extra > 0f ? "+" : "−")}{Mathf.Abs(extra):0} кг";
            return $"{spec.engine.PeakPower(out _):0} л.с., {spec.engine.PeakTorque():0} Н·м, {weight}";
        }

        // --- Сюжет ---

        public static int Price(int number)
        {
            float power = Find(number).Power;
            return Mathf.RoundToInt((9000f + 60f * Mathf.Max(0f, power - 200f) + 40f * Mathf.Max(0f, power - 600f)) / 500f) * 500;
        }

        // Глава, с которой мотор можно купить: сильные приходят вместе с сильными соперниками.
        public static int Chapter(int number)
        {
            int power = Find(number).Power, last = StoryBook.Chapters.Length;
            return power <= 400 ? 0 : power <= 550 ? 1 : power <= 650 ? 2 : power <= 800 ? 3 : last;       // за последней главой — самые мощные
        }
    }
}
