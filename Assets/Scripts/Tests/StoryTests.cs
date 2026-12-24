using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Сюжет: деньги, детали, лестница соперников и сохранение.
    public class StoryTests
    {
        private string oldFolder;

        [SetUp]
        public void OwnFolder()
        {
            oldFolder = SetupStore.Folder;
            SetupStore.Folder = Path.Combine(Path.GetTempPath(), "ApexRacingTests", System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(SetupStore.Folder)) Directory.Delete(SetupStore.Folder, true);
            SetupStore.Folder = oldFolder;
        }

        private static StorySave Fresh()
        {
            var save = new StorySave();
            save.Repair();
            return save;
        }

        [Test]
        public void EveryEventHasPeopleCarsAndPortraits()
        {
            CollectionAssert.AllItemsAreUnique(StoryBook.Events.Select(e => e.id));
            foreach (StoryPerson person in StoryBook.People)
            {
                Assert.AreEqual(person.car, CarLibrary.Find(person.car).id, person.id);
                Assert.IsNotNull(Resources.Load<Texture2D>("Story/" + person.id), "нет портрета: " + person.id);
            }
            foreach (StoryCar car in StoryBook.Cars) Assert.AreEqual(car.id, CarLibrary.Find(car.id).id);
            foreach (StoryEvent one in StoryBook.Events)
            {
                foreach (string id in one.Rivals) Assert.IsNotNull(StoryBook.Person(id), one.id + ": " + id);
                foreach (StoryLine line in one.before.Concat(one.won).Concat(one.lost)) Assert.IsNotNull(StoryBook.Person(line.who), one.id + ": " + line.who);
                Assert.LessOrEqual(one.Rivals.Count(), 5, one.id);
                Assert.Less(one.top, one.Rivals.Count() + 1, one.id);
                if (one.prize != null) Assert.IsTrue(StoryBook.Car(one.prize).prize, one.id);
                if (!one.side && one.kind == RaceKind.Circuit) Assert.IsNotNull(one.course, one.id);
            }
            foreach (StoryChapter chapter in StoryBook.Chapters)
            {
                Assert.IsTrue(chapter.events.Last().boss, chapter.title);
                foreach (StoryLine line in chapter.intro) Assert.IsNotNull(StoryBook.Person(line.who));
            }
        }

        [Test]
        public void EveryStageMakesTheCarBetter()
        {
            foreach (StoryCar one in StoryBook.Cars)
            {
                CarInfo info = CarLibrary.Find(one.id);
                CarSpec last = StoryParts.Setup(info, StoryParts.Even(0f), false).Build(info.Stock);
                Assert.AreEqual(info.Stock.engine.PeakPower(out _), last.engine.PeakPower(out _), 1f, one.id + ": без деталей машина заводская");
                Assert.AreEqual(info.Stock.body.mass, last.body.mass, 1f, one.id);
                for (int stage = 1; stage <= StoryParts.Stages; stage++)
                {
                    CarSpec next = StoryParts.Setup(info, StoryParts.Even(stage), false).Build(info.Stock);
                    Assert.Greater(next.engine.PeakPower(out _), last.engine.PeakPower(out _) * 1.02f, $"{one.id}, мотор {stage}");
                    Assert.Less(next.body.mass, last.body.mass - 5f, $"{one.id}, кузов {stage}");
                    Assert.Less(next.gearbox.shiftTime, last.gearbox.shiftTime, $"{one.id}, коробка {stage}");
                    Assert.Greater(next.brakes.maxTorque, last.brakes.maxTorque, $"{one.id}, тормоза {stage}");
                    Assert.Greater(next.nitro.power, last.nitro.power, $"{one.id}, азот {stage}");
                    Assert.Less(DragEstimate.Time(next, 1f), DragEstimate.Time(last, 1f) - 0.05f, $"{one.id}, четверть мили {stage}");
                    Assert.Greater(StoryParts.Rating(next), StoryParts.Rating(last), $"{one.id}, рейтинг {stage}");
                    last = next;
                }
            }
        }

        // Ни одна купленная деталь не должна выглядеть пустышкой: в дрифте тоже становится сильнее.
        [Test]
        public void DriftSetupAlsoGrows()
        {
            foreach (StoryCar one in StoryBook.Cars)
            {
                CarInfo info = CarLibrary.Find(one.id);
                CarSpec weak = StoryParts.Setup(info, StoryParts.Even(0f), true).Build(info.Stock), strong = StoryParts.Setup(info, StoryParts.Even(4f), true).Build(info.Stock);
                Assert.Greater(strong.engine.PeakPower(out _), weak.engine.PeakPower(out _) * 1.3f, one.id);
                Assert.Less(strong.body.mass, weak.body.mass, one.id);
            }
        }

        [Test]
        public void RivalsGrowAlongTheLadder()
        {
            float last = float.MaxValue;
            for (float stage = 0f; stage <= 4f; stage += 0.25f)
            {
                float time = DragEstimate.Time(StoryParts.Yardstick(stage), 1f);
                Assert.LessOrEqual(time, last + 0.02f, $"ступень {stage}");
                last = time;
            }
        }

        // Соперник в драге обязан ехать так, как обещает расчёт.
        [Test]
        public void DragRivalsCanBeMatched()
        {
            foreach (StoryEvent one in StoryBook.Events.Where(e => e.kind == RaceKind.Drag && !e.side))
            {
                float target = DragEstimate.Time(StoryParts.Yardstick(one.power), 1.2f) * StoryMode.Pace;
                CarSpec rival = DragEstimate.Match(CarLibrary.Find(StoryBook.Person(one.rival).car), target, 1.2f);
                Assert.AreEqual(target, DragEstimate.Time(rival, 1.2f), 0.15f, one.id);
            }
        }

        // Оценка соперника обязана меняться от покупок: прокачанная машина не бывает хуже заводской, а каждый соперник кому-то по силам.
        [Test]
        public void OddsFollowTheCar()
        {
            foreach (StoryEvent one in StoryBook.Events.Where(e => !e.side))
            {
                RacingLine line = null;
                if (one.kind == RaceKind.Circuit)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
                    GameSession game = Object.FindFirstObjectByType<GameSession>();
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    line = new RacingLine(System.Array.Find(game.courses, c => c.id == one.course).path);
                    Debug.Log($"[INFO] {one.course}: линия за {clock.ElapsedMilliseconds} мс");
                }
                CarInfo info = CarLibrary.Find("s15");
                int last = 9;
                string all = "";
                for (int stage = 0; stage <= StoryParts.Stages; stage++)
                {
                    StoryOdds odds = StoryOdds.For(StoryParts.Setup(info, StoryParts.Even(stage), one.Drift).Build(info.Stock), one, line, 16500f);
                    Assert.LessOrEqual(odds.grade, last, $"{one.id}, ступень {stage}");
                    last = odds.grade;
                    all += $" {odds.Name} ({odds.own:0.0}/{odds.rival:0.0})";
                }
                Debug.Log($"[INFO] {one.id}:{all}");
                Assert.LessOrEqual(last, 2, $"{one.id}: с лучшими деталями шансы хотя бы равные");
            }
        }

        [Test]
        public void LadderOpensStepByStep()
        {
            Assert.AreEqual(12000f, StoryOdds.DriftPoints(StoryOdds.DriftSkill(12000f)), 1f);
            StorySave save = Fresh();
            StoryChapter first = StoryBook.Chapters[0], second = StoryBook.Chapters[1];
            Assert.IsTrue(save.Open(first.events[0]));
            Assert.IsFalse(save.Open(first.events[1]));
            Assert.IsFalse(save.ChapterOpen(1));
            Assert.IsTrue(save.Open(first.side), "заработать можно с самого начала");
            Assert.IsFalse(save.Open(second.side));
            foreach (StoryEvent one in first.events)
            {
                Assert.AreEqual(one, save.NextIn(0));
                save.Settle(one, false, out bool lost);
                Assert.IsFalse(lost || save.Won(one), "поражение лестницу не двигает");
                save.Settle(one, true, out bool won);
                Assert.IsTrue(won);
            }
            Assert.IsNull(save.NextIn(0));
            Assert.AreEqual(1, save.Chapter);
            Assert.IsTrue(save.Open(second.events[0]));
            Assert.IsNotNull(save.Owned("m5e34"), "машина Арсена досталась игроку");
        }

        [Test]
        public void MoneyIsPaidOnceInFull()
        {
            StorySave save = Fresh();
            StoryEvent one = StoryBook.Chapters[0].events[0];
            int before = save.money, full = save.RewardFor(one, true);
            Assert.AreEqual(one.reward, full);
            Assert.AreEqual(full, save.Settle(one, true, out bool first));
            Assert.IsTrue(first);
            Assert.AreEqual(before + full, save.money);
            int again = save.Settle(one, true, out first);
            Assert.IsFalse(first);
            Assert.Less(again, full / 3);
            Assert.Greater(save.RewardFor(one, false), 0, "за проигрыш тоже что-то платят");
        }

        [Test]
        public void ShopTakesMoneyAndRefusesWithoutIt()
        {
            StorySave save = Fresh();
            save.money = 0;
            Assert.IsFalse(save.BuyPart(0));
            save.money = 1000000;
            int price = save.NextPrice(0);
            Assert.IsTrue(save.BuyPart(0));
            Assert.AreEqual(1000000 - price, save.money);
            Assert.Greater(save.NextPrice(0), price, "следующая ступень дороже");
            for (int i = 0; i < 10; i++) save.BuyPart(0);
            Assert.AreEqual(StoryParts.Stages, save.Current.stages[0]);
            Assert.AreEqual(0, save.NextPrice(0));

            Assert.IsFalse(save.BuyCar(StoryBook.Car("supra")), "Supra продаётся со второй главы");
            Assert.IsFalse(save.BuyCar(StoryBook.Car("m5e34")), "приз не продаётся");
            Assert.IsTrue(save.BuyCar(StoryBook.Car("ae86")));
            Assert.IsFalse(save.BuyCar(StoryBook.Car("ae86")), "вторая такая же не нужна");
            Assert.AreEqual("ae86", save.car);
            Assert.AreEqual(0, save.Current.stages.Sum(), "новая машина без деталей");
        }

        [Test]
        public void ProgressSurvivesRestart()
        {
            StorySave save = StorySave.Load();
            Assert.AreEqual(StoryBook.FirstMoney, save.money);
            save.Settle(StoryBook.Chapters[0].events[0], true, out _);
            save.BuyPart(0);
            Assert.IsTrue(save.Write());
            Assert.IsTrue(save.Write(), "поверх старого файла тоже пишется");
            StorySave back = StorySave.Load();
            Assert.AreEqual(save.money, back.money);
            CollectionAssert.AreEqual(save.won, back.won);
            CollectionAssert.AreEqual(save.Current.stages, back.Current.stages);
        }

        [Test]
        public void BrokenFileIsKeptAside()
        {
            Assert.IsTrue(Fresh().Write());
            string file = Path.Combine(SetupStore.Folder, "Story", "progress.json");
            File.WriteAllText(file, "{ это не сохранение");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Не удалось прочитать сюжет"));
            StorySave save = StorySave.Load();
            Assert.AreEqual(StoryBook.FirstMoney, save.money);
            Assert.IsTrue(File.Exists(file + ".broken"));
        }

        [Test]
        public void StrangeSaveIsRepaired()
        {
            var save = new StorySave { car = "нет такой", money = -5 };
            save.cars.Add(new StorySave.OwnedCar { id = "нет такой" });
            save.cars.Add(new StorySave.OwnedCar { id = "ae86", stages = new[] { 9, -1 } });
            save.Repair();
            Assert.AreEqual(StoryBook.FirstCar, save.car);
            Assert.AreEqual(0, save.money);
            Assert.AreEqual(2, save.cars.Count);
            Assert.AreEqual(StoryParts.All.Length, save.Owned("ae86").stages.Length);
            Assert.AreEqual(StoryParts.Stages, save.Owned("ae86").stages[0]);
            Assert.AreEqual(0, save.Owned("ae86").stages[1]);
        }
    }
}
