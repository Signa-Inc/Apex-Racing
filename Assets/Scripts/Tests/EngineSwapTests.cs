using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Свап: чужой мотор приносит свою мощность и вес, а машина с ним по-прежнему едет.
    public class EngineSwapTests
    {
        [Test]
        public void EveryCarHasItsEngineInTheList()
        {
            CollectionAssert.AreEquivalent(CarLibrary.All.Select(c => c.id), EngineSwap.All.Select(d => d.car));
            foreach (EngineSwap.Donor donor in EngineSwap.All) Assert.That(EngineSwap.Find(donor.number), Is.SameAs(donor));
            // Моторы убранных машин: старый конфиг с ними получает родной мотор, а номера остальных не сдвинулись.
            Assert.That(EngineSwap.Clean(CarLibrary.All[0], 15) + EngineSwap.Clean(CarLibrary.All[0], 16), Is.Zero);
            Assert.That(EngineSwap.Find(17).car, Is.EqualTo("chiron"));
            Assert.That(CarLibrary.Find("vanta"), Is.SameAs(CarLibrary.All[0]));
        }

        // Новые модели прежних машин: стоят в ряду сразу после них, едут и звучат так же.
        [TestCase("f40", "f40new"), TestCase("gt3", "gt3new")]
        public void NewModelIsTheSameCar(string old, string id)
        {
            CarInfo before = CarLibrary.Find(old), now = CarLibrary.Find(id);
            Assert.That(now.id, Is.EqualTo(id));
            Assert.That(System.Array.IndexOf(CarLibrary.Shown, now), Is.EqualTo(System.Array.IndexOf(CarLibrary.Shown, before) + 1));
            Assert.That(CarLibrary.All, Has.No.Member(now));
            Assert.That(JsonUtility.ToJson(now.Stock.body), Is.EqualTo(JsonUtility.ToJson(before.Stock.body)));
            Assert.That(EngineSwap.Voice(now, 0), Is.EqualTo(old));
            Assert.That(EngineSwap.OwnOf(now), Is.Not.Null.And.SameAs(EngineSwap.OwnOf(before)));
            Assert.That(CarLibrary.Shown.Select(c => c.number), Is.Unique);
        }

        [Test]
        public void SwapBringsPowerAndWeight()
        {
            foreach (CarInfo info in CarLibrary.All)
                foreach (EngineSwap.Donor donor in EngineSwap.All)
                {
                    var setup = new CarSetup();
                    EngineSwap.Put(setup, info, donor.number);
                    CarSpec spec = setup.Build(info.Stock);
                    string what = $"{info.id} с мотором {donor.car}";
                    Assert.That(spec.engine.PeakPower(out _), Is.EqualTo(donor.Info.Stock.engine.PeakPower(out _)).Within(0.5f), what);
                    Assert.That(spec.body.mass, Is.InRange(info.Stock.body.mass - 320f, info.Stock.body.mass + 320f), what);
                    Assert.That(spec.body.frontWeight, Is.InRange(0.3f, 0.68f), what);
                    // Передачи не короче и не длиннее: на отсечке та же скорость, что была.
                    float before = info.Stock.engine.limiterRpm / info.Stock.gearbox.finalDrive, after = spec.engine.limiterRpm / spec.gearbox.finalDrive;
                    Assert.That(after, Is.EqualTo(before).Within(before * 0.03f), what);
                    EngineSwap.Put(setup, info, 0);
                    Assert.IsTrue(setup.SameTuning(new CarSetup(), info.Stock), what + ": свой мотор не вернулся");
                }
        }

        [Test]
        public void PresetsKeepWorkingWithAnotherEngine()
        {
            foreach (CarInfo info in CarLibrary.All)
                foreach (CarSetup preset in info.presets(info.Stock))
                {
                    CarSetup setup = preset.Copy(preset.name);
                    EngineSwap.Put(setup, info, EngineSwap.All.First(d => d.car == "chiron").number);
                    CarSpec spec = setup.Build(info.Stock);
                    Assert.That(spec.engine.PeakPower(out _), Is.GreaterThan(500f), $"{info.id}, {preset.name}");
                    Assert.IsTrue(setup.Copy("проба").SameTuning(setup, info.Stock), "копия потеряла мотор");
                }
        }

        // Самые неподходящие пары: слабая машина с сильным мотором и наоборот.
        [TestCase("vaz2107", "chiron"), TestCase("ae86", "gemera"), TestCase("chiron", "vaz2107"), TestCase("p911", "gt500"), TestCase("s15", "supra"), TestCase("f40", "rx7")]
        public void SwappedCarDrives(string id, string donor)
        {
            CarInfo info = CarLibrary.Find(id);
            var setup = new CarSetup();
            EngineSwap.Put(setup, info, EngineSwap.All.First(d => d.car == donor).number);
            using var lab = new CarLab(setup.Build(info.Stock));
            float highest = 0f, hundred = 0f;
            lab.Run(16f, () =>
            {
                lab.car.throttle = 1f;
                if (hundred == 0f && lab.car.SpeedKmh > 100f) hundred = lab.time;
                highest = Mathf.Max(highest, Mathf.Abs(lab.car.transform.position.y));
            });
            Debug.Log($"[INFO] {id} + {donor}: сотня за {hundred:0.0} с, через 16 с {lab.car.SpeedKmh:0} км/ч");
            Assert.That(hundred, Is.InRange(1.5f, 14f));
            Assert.That(highest, Is.LessThan(0.6f));
        }

        [Test]
        public void StoryEngineIsBoughtOnceAndReturnsFree()
        {
            var save = new StorySave { money = 1000000 };
            save.Repair();
            int cheap = EngineSwap.ByPower.First(d => EngineSwap.Clean(CarLibrary.Find(save.car), d.number) != 0 && EngineSwap.Chapter(d.number) == 0).number;
            int huge = EngineSwap.All.First(d => d.car == "chiron").number;
            Assert.IsFalse(save.PutEngine(huge), "самый мощный продаётся сразу");
            int money = save.money;
            Assert.IsTrue(save.PutEngine(cheap));
            Assert.AreEqual(money - EngineSwap.Price(cheap), save.money);
            money = save.money;
            Assert.IsTrue(save.PutEngine(0));
            Assert.IsTrue(save.PutEngine(cheap));
            Assert.AreEqual(money, save.money, "за купленный мотор взяли деньги второй раз");
            StorySave back = JsonUtility.FromJson<StorySave>(JsonUtility.ToJson(save));
            back.Repair();
            Assert.AreEqual(cheap, back.Current.engine);
            Assert.That(back.SpecOf(back.car, false).engine.PeakPower(out _), Is.Not.EqualTo(CarLibrary.Find(back.car).Stock.engine.PeakPower(out _)).Within(1f));
        }
    }
}
