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
                    Assert.LessOrEqual(next.gearbox.shiftTime, last.gearbox.shiftTime, $"{one.id}, коробка {stage}");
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
                float target = DragEstimate.Time(StoryParts.Yardstick(one), 1.2f);
                CarSpec rival = DragEstimate.Match(CarLibrary.Find(StoryBook.Person(one.rival).car), target, 1.2f);
                Assert.AreEqual(target, DragEstimate.Time(rival, 1.2f), 0.15f, one.id);
            }
        }

        // Оценка соперника обязана меняться от покупок: прокачанная машина не бывает хуже заводской, а каждый соперник кому-то по силам.
        private static System.Collections.Generic.Dictionary<string, RacingLine> Lines()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            return Object.FindFirstObjectByType<GameSession>().courses.ToDictionary(c => c.id, c => new RacingLine(c.path));
        }

        private static RacingLine LineOf(System.Collections.Generic.Dictionary<string, RacingLine> lines, StoryEvent one) => one.kind == RaceKind.Circuit ? lines[one.course] : null;

        // Покупает для машины save.car то, что за свои деньги прибавляет больше рейтинга.
        private static void Shop(StorySave save)
        {
            CarInfo info = CarLibrary.Find(save.car);
            while (true)
            {
                int rating = StoryParts.Rating(save.SpecOf(save.car, false)), best = -1;
                float most = 0f;
                float[] stages = System.Array.ConvertAll(save.Current.stages, s => (float)s);
                for (int i = 0; i < stages.Length; i++)
                {
                    int price = save.NextPrice(i);
                    if (price == 0 || price > save.money) continue;
                    stages[i]++;
                    float value = (0.3f + StoryParts.Rating(StoryParts.Setup(info, stages, false, save.Current.engine).Build(info.Stock)) - rating) / price;
                    stages[i]--;
                    if (value <= most) continue;
                    most = value;
                    best = i;
                }
                if (best < 0) return;
                save.BuyPart(best);
            }
        }

        // Проходит сюжет по расчёту на одни награды, без подработки. Путь 0 — только своя Silvia и машины боссов, путь 1 — ещё и покупает новые.
        [Test]
        public void StoryCanBeFinishedWithoutGrinding([Values(true, false)] bool arcade)
        {
            var lines = Lines();
            GameOption driving = GameOptions.Find("driving");
            bool was = GameOptions.Arcade;
            driving.apply(arcade ? 0 : 1);
            try { WalkThrough(lines, arcade); }
            finally { driving.apply(was ? 0 : 1); }
        }

        private static void WalkThrough(System.Collections.Generic.Dictionary<string, RacingLine> lines, bool arcade)
        {
            foreach (int way in new[] { 0, 1 })
            {
                StorySave save = Fresh();
                float skill = StoryOdds.FirstDrift;
                int hard = 0;
                foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
                {
                    StoryOdds With(string id) => StoryOdds.For(save.SpecOf(id, one.Drift, one.Dirt), one, LineOf(lines, one), skill);
                    if (way == 1 && StoryBook.IndexOf(one) >= 2)
                    {
                        StoryCar next = StoryBook.Cars.Where(c => save.ForSale(c) && save.Owned(c.id) == null && c.price <= save.money).OrderByDescending(c => c.price).FirstOrDefault();
                        if (next != null && next.price > save.cars.Max(c => StoryBook.Car(c.id).price)) save.BuyCar(next);
                    }
                    if (!one.Drift) save.car = save.cars.Select(c => c.id).OrderBy(id => With(id).own).First();
                    Shop(save);
                    StoryOdds odds = With(save.car);
                    if (odds.grade > 2) hard++;
                    Debug.Log($"[WAY] {(arcade ? "А" : "Р")}{way} {one.id}: {save.car} {string.Join("", save.Current.stages)}, «{odds.Name}» {odds.own:0.00} против {odds.rival:0.00} ({(odds.points ? odds.own / odds.rival - 1f : odds.rival / odds.own - 1f) * 100f:+0.0;-0.0}%), осталось {save.money}, награда {one.reward}");
                    if (one.Drift) skill = Mathf.Lerp(skill, Mathf.Max(skill, odds.rival * 1.05f), 0.6f);     // дрифту учатся
                    save.Settle(one, true, out _);
                }
                Debug.Log($"[WAY] {way}: в конце {save.money}, машины {string.Join(", ", save.cars.Select(c => c.id + " " + string.Join("", c.stages)))}");
                Assert.LessOrEqual(hard, 6, "слишком много заездов тяжелее, чем на равных");
            }
        }

        // На сколько процентов быстрее соперника должен быть игрок, который тратит награды с умом. Числа идут вниз: сложность растёт.
        private static readonly (string id, float edge)[] Ladder =
        {
            ("town-1", 6.5f), ("town-2", 3.5f), ("town-3", 4.5f), ("town-4", 2.4f), ("town-5", 3.5f), ("town-6", 1.4f), ("town-7", 2.5f), ("drift-3", 2.5f),
            ("village-1", 3f), ("village-2", 2.8f), ("village-3", 1.6f), ("village-4", 2.4f), ("village-5", 2.2f), ("village-6", 1.6f),
            ("strip-1", 1.5f), ("strip-2", 1.2f), ("strip-3", 0.9f), ("strip-4", 0.6f), ("strip-5", 1.8f), ("strip-6", 0.2f), ("strip-7", 1f),
            ("pass-1", 1.2f), ("pass-2", 1f), ("pass-3", 0.8f), ("pass-4", 0.7f), ("pass-5", 0.4f), ("pass-6", 0f)
        };

        // Подбирает силу соперников под лестницу и печатает её. Запускать руками, когда меняются машины, цены или детали.
        [Test, Explicit]
        public void SolveLadder() => SolveIn(true);

        [Test, Explicit]
        public void SolveLadderReal() => SolveIn(false);

        private static void SolveIn(bool arcade)
        {
            var lines = Lines();
            GameOption driving = GameOptions.Find("driving");
            bool was = GameOptions.Arcade;
            driving.apply(arcade ? 0 : 1);
            try { Solve(lines, arcade); }
            finally { driving.apply(was ? 0 : 1); }
        }

        private static void Solve(System.Collections.Generic.Dictionary<string, RacingLine> lines, bool arcade)
        {
            StorySave save = Fresh();
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                if (!one.Drift) save.car = save.cars.Select(c => c.id).OrderBy(id => StoryOdds.For(save.SpecOf(id, false, one.Dirt), one, LineOf(lines, one)).own).First();
                Shop(save);
                if (!one.Drift)
                {
                    CarSpec mine = save.SpecOf(save.car, false, one.Dirt);
                    float goal = Ladder.First(l => l.id == one.id).edge * 0.01f, power = one.power, hand = one.hand, real = one.real;
                    float Edge() => StoryOdds.For(mine, one, LineOf(lines, one)).edge;
                    float before = Edge(), low = one.kind == RaceKind.Drag ? 0f : 0.5f, high = one.kind == RaceKind.Drag ? 4f : 1.6f;
                    for (int i = 0; i < 14; i++)
                    {
                        float middle = (low + high) * 0.5f;
                        if (!arcade) one.real = middle; else if (one.kind == RaceKind.Drag) one.power = middle; else one.hand = middle;
                        if (Edge() > goal) low = middle; else high = middle;
                    }
                    Debug.Log($"[WAY] {one.id}: {save.car} {string.Join("", save.Current.stages)}, было {before * 100f:+0.0;-0.0}%, нужно {goal * 100f:0.0}%, стало {Edge() * 100f:+0.0;-0.0}%: power {one.Power:0.00} hand {one.Hand:0.000}");
                    one.power = power;
                    one.hand = hand;
                    one.real = real;
                }
                save.Settle(one, true, out _);
            }
        }

        // Машина соперника обязана уметь ехать в обещанном темпе.
        [Test]
        public void CircuitRivalsCanBeMatched()
        {
            var lines = Lines();
            var bad = new System.Collections.Generic.List<string>();
            foreach (StoryEvent one in StoryBook.Events.Where(e => e.sharp))
                foreach (string id in one.Rivals)
                {
                    CarInfo info = CarLibrary.Find(StoryBook.Person(id).car);
                    float target = lines[one.course].LapEstimate(StoryParts.Yardstick(one), 1.2f, RacingLine.Usual);
                    CarSpec spec = RaceControl.MatchPace(lines[one.course], info, target, one.Dirt, 1.2f);
                    float lap = lines[one.course].LapEstimate(spec, 1.2f, RacingLine.Usual);
                    Debug.Log($"[INFO] {one.id} {id} на {info.id}: круг {lap:0.0}, нужно {target:0.0}, {spec.engine.PeakPower(out _):0} л.с. из {info.Stock.engine.PeakPower(out _):0}");
                    if (Mathf.Abs(target - lap) > target * 0.02f) bad.Add($"{one.id} {id}: {lap:0.0} вместо {target:0.0}");
                }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        // Для настройки сложности: время мерки на каждой ступени и время машин, на которых может приехать игрок.
        [Test]
        public void PrintPaceTable()
        {
            var lines = Lines();
            foreach (string place in new[] { "drag", "country", "rally", "cityring", "forest", "pass" })
                foreach (string id in new[] { "s15", "rx7", "s1", "gt3", "r35" })
                {
                    CarInfo info = CarLibrary.Find(id);
                    var times = Enumerable.Range(0, 9).Select(i => StoryParts.Yardstick(i * 0.5f, id, place == "rally"))
                        .Select(s => place == "drag" ? DragEstimate.Time(s, 1.2f) : lines[place].LapEstimate(s, Vehicle.ArcadeSideGrip, RaceControl.Skills[1]));
                    Debug.Log($"[INFO] {place} {id}: {string.Join(" ", times.Select(t => t.ToString("0.00")))}");
                }
        }

        // Соперники новых глав сильнее, чем полностью прокачанная Silvia: для них есть машины посильнее.
        private static string Top(StoryEvent one) => new[] { "s15", "s15", "rx7", "r35", "gt3" }[StoryBook.IndexOf(one)];

        [Test]
        public void OddsFollowTheCar()
        {
            var lines = Lines();
            foreach (StoryEvent one in StoryBook.Events.Where(e => !e.side))
            {
                RacingLine line = LineOf(lines, one);
                CarInfo info = CarLibrary.Find(Top(one));
                int last = 9;
                string all = "";
                for (int stage = 0; stage <= StoryParts.Stages; stage++)
                {
                    StoryOdds odds = StoryOdds.For(StoryParts.Setup(info, StoryParts.Even(stage), one.Drift, 0, one.Dirt).Build(info.Stock), one, line, 16500f);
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

            Assert.IsFalse(save.BuyCar(StoryBook.Car("supra")), "Zenith продаётся со второй главы");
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
