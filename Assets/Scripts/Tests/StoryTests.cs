using System.Collections.Generic;
using System.Globalization;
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
        public void FirstWinCannotBuyPartsAndThreeChaptersCannotBuyPorsche()
        {
            StorySave save = Fresh();
            StoryEvent first = StoryBook.Chapters[0].events[0];
            foreach (StoryEvent one in StoryBook.Chapters.Take(3).SelectMany(c => c.events))
            {
                save.Settle(one, true, out _);
                if (one == first)
                    for (int i = 0; i < StoryParts.All.Length; i++)
                        Assert.Greater(save.NextPrice(i), save.money, StoryParts.All[i].id);
            }
            Assert.Less(save.money, StoryBook.Car("p911").price);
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
                foreach (string id in one.Rivals.Concat(one.soldTo)) Assert.IsNotNull(StoryBook.Person(id), one.id + ": " + id);
                foreach (StoryLine line in one.before.Concat(one.won).Concat(one.lost).Concat(one.taken).Concat(one.refused).Concat(one.soldBefore).Concat(one.soldWon)) Assert.IsNotNull(StoryBook.Person(line.who), one.id + ": " + line.who);
                Assert.LessOrEqual(one.Rivals.Count(), 5, one.id);
                Assert.Less(one.top, one.Rivals.Count() + 1, one.id);
                if (one.prize != null) Assert.IsTrue(StoryBook.Car(one.prize).prize, one.id);
                if (!one.side && one.kind == RaceKind.Circuit) Assert.IsNotNull(one.course, one.id);
                if (one.knockout) Assert.AreEqual(one.Rivals.Count(), one.laps, one.id + ": на последнем круге остаются двое");
                if (one.loan != null) Assert.AreEqual(one.loan, CarLibrary.Find(one.loan).id, one.id);
                if (one.deal > 0) Assert.IsNotNull(one.offer, one.id);
                Assert.IsTrue(one.leaves.Length == 0 || one.leaves.Length == one.others.Length, one.id);
                Assert.IsTrue(one.soldTo.Length == 0 || one.soldTo.Length == one.others.Length, one.id);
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
                    // Полноприводный гиперкар в четверти мили упирается в шины, и его детали видны только на длинной прямой.
                    float mile = DragRace.Lengths[2], quarter = DragEstimate.Time(last, 1f) - DragEstimate.Time(next, 1f);
                    Assert.Greater(quarter, -0.01f, $"{one.id}, четверть мили {stage}");
                    Assert.Greater(Mathf.Max(quarter, DragEstimate.Time(last, 1f, mile) - DragEstimate.Time(next, 1f, mile)), 0.05f, $"{one.id}, прямая {stage}");
                    Assert.GreaterOrEqual(StoryParts.Rating(next), StoryParts.Rating(last), $"{one.id}, рейтинг {stage}");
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
                float distance = DragRace.Lengths[one.length], target = DragEstimate.Time(StoryParts.Yardstick(one), 1.2f, distance) * (1f + one.Lag);
                CarSpec rival = DragEstimate.Match(CarLibrary.Find(one.loan ?? StoryBook.Person(one.rival).car), target, 1.2f, distance);
                Assert.AreEqual(target, DragEstimate.Time(rival, 1.2f, distance), 0.15f, one.id);
            }
        }

        // Оценка соперника обязана меняться от покупок: прокачанная машина не бывает хуже заводской, а каждый соперник кому-то по силам.
        private static System.Collections.Generic.Dictionary<string, RacingLine> Lines()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            var session = Object.FindFirstObjectByType<GameSession>();
            return session.courses.Append(session.CourseNamed(WorldRun.Id)).ToDictionary(c => c.id, c => new RacingLine(c.path));
        }

        private static RacingLine LineOf(System.Collections.Generic.Dictionary<string, RacingLine> lines, StoryEvent one) => one.kind == RaceKind.Circuit ? lines[one.course] : null;

        // План покупок проверяем через настоящие ограничения мастерской и списание денег.
        private static void Buy(StorySave save, StoryEvent one)
        {
            if (one.loan != null) return;
            StoryEvent gift = StoryBook.PrizeBefore(one);
            save.car = gift?.prize ?? StoryBook.FirstCar;
            foreach (var group in one.Parts.GroupBy(id => id))
            {
                int i = StoryParts.IndexOf(group.Key);
                Assert.GreaterOrEqual(i, 0, group.Key);
                while (save.Current.stages[i] < (gift?.prizeStage ?? 0f) + group.Count())
                {
                    int price = save.NextPrice(i), cash = save.money;
                    Assert.That(price, Is.InRange(1, cash), one.id + " " + group.Key);
                    Assert.IsTrue(save.BuyPart(i), one.id);
                    Assert.AreEqual(cash - price, save.money, one.id);
                }
            }
        }

        private static void WithDriving(bool arcade, System.Action run)
        {
            GameOption driving = GameOptions.Find("driving");
            bool was = GameOptions.Arcade;
            driving.apply(arcade ? 0 : 1);
            try { run(); }
            finally { driving.apply(was ? 0 : 1); }
        }

        // Остаток после каждой первой победы, без повторов и подработок.
        private static readonly int[][] Balances =
        {
            new[] { 700, 1700, 800, 1600, 1500, 6300, 1600, 3000 },
            new[] { 4300, 5600, 3400, 5200, 7000, 9600 },
            new[] { 12600, 16100, 13500, 5800, 11500, 4500, 9500 },
            new[] { 13100, 17100, 21400, 25800, 20900, 12100, 17600 },
            new[] { 20100, 22700, 20200, 23200, 22600, 26200, 30300 },
            new[] { 35600, 41100, 47100, 34400, 15500, 24500 },
            new[] { 25700, 27000, 28400, 29900, 31500, 33300, 35500 },
            new[] { 39700, 44100, 48900, 44900, 50100, 30000, 36000 },
            new[] { 40400, 45200, 38300, 44000, 41000, 48000 },
            new[] { 66000, 87000, 94800, 98400, 13400, 28400 },
        };

        [Test]
        public void StoryCanBeFinishedWithoutGrinding([Values(true, false)] bool arcade)
        {
            var lines = Lines();
            WithDriving(arcade, () => WalkThrough(lines, arcade));
        }

        [Test, Explicit]
        public void PrintBaseTable()
        {
            var lines = Lines();
            foreach (bool arcade in new[] { true, false })
                WithDriving(arcade, () => WalkThrough(lines, arcade));
        }

        private static void WalkThrough(Dictionary<string, RacingLine> lines, bool arcade)
        {
            StorySave save = Fresh();
            var random = new System.Random(31337);
            const int samples = 2000;
            int[] retries = new int[samples], extra = new int[samples];
            for (int c = 0; c < StoryBook.Chapters.Length; c++)
            {
                StoryChapter chapter = StoryBook.Chapters[c];
                Assert.AreEqual(Balances[c].Length, chapter.events.Length);
                save.car = StoryBook.PrizeBefore(chapter.events[0])?.prize ?? StoryBook.FirstCar;
                for (int j = 0; j < chapter.events.Length; j++)
                {
                    StoryEvent one = chapter.events[j];
                    Assert.AreSame(one, save.NextIn(c));
                    Assert.IsTrue(save.Open(one), one.id);
                    int cash = save.money;
                    string options = string.Join(", ", StoryParts.All.Where(p =>
                        save.NextPrice(StoryParts.IndexOf(p.id)) is int price && price > 0 && price <= cash).Select(p => p.id));
                    StoryOdds Odds() => StoryOdds.For(save.SpecFor(one, save.car), one, LineOf(lines, one), save.drift);
                    StoryOdds before = Odds();
                    CarSpec previous = save.SpecFor(one, save.car);
                    int[] advised = save.Advise(one, save.car, out int cost);
                    Buy(save, one);
                    if (save.money < cash)
                    {
                        Assert.AreEqual(cash - save.money, cost, one.id);
                        CollectionAssert.AreEqual(save.Current.stages, advised, one.id);
                    }
                    StoryOdds after = Odds();
                    Assert.AreEqual(before.rival, after.rival, 0.0001f, one.id);
                    Assert.LessOrEqual(after.grade, before.grade, one.id);
                    if (one.kind == RaceKind.Circuit && save.money < cash)
                    {
                        Assert.AreEqual(3, before.grade, one.id);
                        Assert.Greater(before.own, before.rival, one.id);
                        // Отдельно проверяем старт с места с передачами и разгоном, как в графике соперника.
                        RacingLine line = LineOf(lines, one);
                        float target = StoryPlayer.Lap(line, StoryParts.Yardstick(one), true) * (1f + one.margin);
                        Assert.Greater(StoryPlayer.Lap(line, previous, true), target, one.id);
                        Assert.Less(StoryPlayer.Lap(line, save.SpecFor(one, save.car), true), target, one.id);
                    }
                    if (one.kind == RaceKind.Drag)
                    {
                        // Точный исход проверяет StoryDragsMatchTheForecast на стенде.
                        Assert.Less(after.own - after.rival, 0.10f, one.id);
                    }
                    else
                    {
                        Assert.IsTrue(after.points ? after.own > after.rival : after.own < after.rival, one.id);
                        if (one.boss) Assert.AreEqual(3, after.grade, one.id);
                        if (one.kind == RaceKind.Circuit && !one.boss) Assert.LessOrEqual(after.grade, 2, one.id);
                    }
                    int wins = 0, winsBefore = 0;
                    for (int i = 0; i < samples; i++)
                    {
                        float Scatter() => (float)(random.NextDouble() + random.NextDouble() - 1);
                        bool Won(StoryOdds odds, float u)
                        {
                            if (one.Drift) return StoryPlayer.Score(one.runs) * (1f + u * StoryPlayer.ScoreSpread) > one.runs * odds.rival;
                            if (one.kind == RaceKind.Drag) return odds.own + u * StoryPlayer.ReactionSpread < odds.rival;
                            return odds.own * (1f + u * StoryPlayer.LapSpread) < odds.rival;
                        }
                        float draw = Scatter();
                        if (Won(before, draw)) winsBefore++;
                        if (Won(after, draw)) wins++;
                        else
                        {
                            int tries = 1;
                            while (!Won(after, Scatter()) && tries < 200) tries++;
                            Assert.Less(tries, 200, one.id);
                            retries[i] += tries;
                            extra[i] += tries * save.RewardFor(one, false);
                        }
                    }
                    Assert.Greater(wins, 0, one.id);
                    Assert.GreaterOrEqual(wins, winsBefore, one.id);
                    if (one.kind == RaceKind.Circuit && save.money < cash) Assert.Greater(wins, winsBefore, one.id);
                    int spent = cash - save.money;
                    int pay = save.Settle(one, true, out bool first);
                    Assert.IsTrue(first, one.id);
                    Assert.AreEqual(one.reward, pay, one.id);
                    Assert.AreEqual(Balances[c][j], save.money, one.id);
                    Debug.Log($"[WAY] {(arcade ? "А" : "Р")} {one.id} {one.kind} {cash}, доступны [{options}], потрачено {spent}, осталось {save.money}, {before.Name} ({before.own:0.00}) → {after.Name} ({after.own:0.00}), цель {after.rival:0.00}, побед {winsBefore} → {wins}/{samples}");
                }
                Assert.IsTrue(save.Finished(c));
                if (c == 2) Assert.Less(save.money + extra.Max(), StoryBook.Car("p911").price);
                Debug.Log($"[CASH] {c + 1} с выплатами за поражения {save.money + extra.Average():0}, максимум {save.money + extra.Max()}");
            }
            Debug.Log($"[RUN] {samples} прохождений, повторов в среднем {retries.Average():0.00}, максимум {retries.Max()}");
        }

        [Test]
        public void EveryPrizeBeatsPreviousCarAtChapterLimit([Values(true, false)] bool arcade)
        {
            RacingLine line = Lines()["track"];
            WithDriving(arcade, () =>
            {
                StorySave save = Fresh();
                foreach (StoryChapter chapter in StoryBook.Chapters)
                {
                    StoryEvent boss = chapter.events.Last();
                    foreach (StoryEvent one in chapter.events.Take(chapter.events.Length - 1)) save.Settle(one, true, out _);
                    // Даже если докупить всё до предела главы, включая детали сверх бюджета.
                    for (int i = 0; i < StoryParts.All.Length; i++) save.Current.stages[i] = save.Limit(save.car, i);
                    CarSpec old = save.SpecOf(save.car, false);
                    save.Settle(boss, true, out _);
                    save.car = boss.prize;
                    CarSpec gift = save.SpecOf(save.car, false);
                    float a = StoryPlayer.Lap(line, old, false), b = StoryPlayer.Lap(line, gift, false);
                    Assert.Greater(gift.engine.PeakPower(out _), old.engine.PeakPower(out _) * 1.05f, boss.id);
                    Assert.Less(b, a * 0.992f, boss.id);
                    Debug.Log($"[PRIZE] {boss.id} {old.engine.PeakPower(out _):0} → {gift.engine.PeakPower(out _):0} л.с., круг {a:0.00} → {b:0.00}");
                }
            });
        }

        [Test]
        public void FirstThreeStartsAndUnderpoweredCars([Values(true, false)] bool arcade)
        {
            var lines = Lines();
            WithDriving(arcade, () =>
            {
                StorySave save = Fresh();
                var town = StoryBook.Chapters[0].events;
                StoryOdds Odds(StoryEvent e) => StoryOdds.For(save.SpecFor(e, save.car), e, LineOf(lines, e));
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual(i + 1, Odds(town[i]).grade, town[i].id);
                    if (i < 2) save.Settle(town[i], true, out _);
                }
                Assert.IsTrue(save.BuyPart(StoryParts.IndexOf("engine")));
                Assert.AreEqual(1, Odds(town[2]).grade);
                StoryEvent forest = StoryBook.Chapters[1].events.Single(e => e.kind == RaceKind.Circuit);
                Assert.Greater(Odds(forest).own, Odds(forest).rival * 1.03f);
                foreach (StoryEvent e in town.Skip(2).Concat(StoryBook.Chapters[1].events)) save.Settle(e, true, out _);
                save.car = "rx7";
                StoryEvent boss = StoryBook.Chapters[2].events.Last();
                Assert.Greater(Odds(boss).own, Odds(boss).rival, "приз без покупок");
                System.Array.Clear(save.Current.stages, 0, save.Current.stages.Length);
                Assert.Greater(Odds(boss).own, Odds(boss).rival, "заводская RX7");
                StoryOdds stock = StoryOdds.For(CarLibrary.Find("rx7").Stock, boss, LineOf(lines, boss));
                Assert.Greater(stock.own, stock.rival, "RX7 без сюжетного комплекта");
            });
        }

        [Test]
        public void RoadKitDoesNotChangeDragCars()
        {
            StorySave save = Fresh();
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                Buy(save, one);
                if (one.kind == RaceKind.Drag && one.loan == null)
                {
                    CarInfo info = CarLibrary.Find(save.car);
                    float[] stages = System.Array.ConvertAll(save.Current.stages, stage => (float)stage);
                    CarSpec expected = StoryParts.Setup(info, stages, false).Build(info.Stock);
                    CarSpec actual = save.SpecFor(one, save.car);
                    Assert.AreEqual(expected.engine.PeakPower(out _), actual.engine.PeakPower(out _), one.id);
                    Assert.AreEqual(expected.front.tire.gripLat, actual.front.tire.gripLat, one.id);
                    Assert.AreEqual(DragEstimate.Time(expected, 1f), DragEstimate.Time(actual, 1f), one.id);
                }
                save.Settle(one, true, out _);
            }
        }

        [Test]
        public void TakingTheDealStillPaysForAllLaterParts()
        {
            StorySave save = Fresh();
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                Assert.IsTrue(save.Open(one), one.id);
                if (one.deal > 0) save.TakeDeal(one);
                else
                {
                    Buy(save, one);
                    save.Settle(one, true, out _);
                }
            }
            Assert.IsTrue(save.Sold);
            Assert.IsTrue(save.Finished(StoryBook.Chapters.Length - 1));
            StoryEvent offer = StoryBook.Events.Single(e => e.deal > 0);
            Assert.AreEqual(Balances.Last().Last() + offer.deal - offer.reward, save.money);
        }

        [Test]
        public void TimeLimitIncludesExactFinishAndRejectsLateOrMissingTime()
        {
            var order = new RaceOrder { limit = 90f };
            Assert.IsFalse(order.InTime(0f));
            Assert.IsTrue(order.InTime(90f));
            Assert.IsFalse(order.InTime(90.001f));
            Assert.GreaterOrEqual(StoryBook.Events.Count(e => e.timed), 5);
            foreach (StoryEvent e in StoryBook.Events.Where(e => e.timed))
            {
                Assert.AreEqual(RaceKind.Circuit, e.kind);
                Assert.AreEqual(1, e.laps);
                Assert.IsFalse(e.side || e.knockout || e.boss);
            }
        }

        [Test]
        public void OneCleanRunCannotBeatTwoAndTwoHitsStillWin()
        {
            int last = 0;
            foreach (StoryEvent e in StoryBook.Events.Where(e => e.Drift && !e.side))
            {
                int target = DriftContest.Target(e, e.top - 1) * e.runs;
                Assert.AreEqual(target, StoryOdds.For(null, e, null).rival * e.runs);
                Assert.Greater(StoryPlayer.Score(e.runs), target, e.id);
                if (e.runs != 2) continue;
                Assert.Greater(target, StoryPlayer.Clean * 1.25f, e.id);
                Assert.Greater(target, last, e.id);
                Assert.Less(StoryPlayer.Score(2), target * 1.06f, e.id);
                last = target;
            }
        }

        [Test]
        public void OldProgressDoesNotLoseChaptersToNewTrials()
        {
            StorySave save = Fresh();
            foreach (var e in StoryBook.Chapters.Take(5).SelectMany(c => c.events).Where(e => !e.timed)) save.Settle(e, true, out _);
            int money = save.money;
            save.Repair();
            Assert.AreEqual(5, save.Chapter);
            Assert.AreEqual(money, save.money);
            Assert.IsFalse(save.Won(StoryBook.Events.Last(e => e.timed)));
        }

        // Каждый драг сюжета проезжается целиком, с физикой: на машине с деталями, купленными на награды, и на той же машине без деталей.
        // Секунды на экране должны сходиться с заездом, кто по ним быстрее, тот и приезжает первым, а с деталями заезд по силам.
        [Test]
        public void StoryDragsMatchTheForecast([Values(true, false)] bool arcade)
        {
            GameOption driving = GameOptions.Find("driving");
            bool was = GameOptions.Arcade;
            driving.apply(arcade ? 0 : 1);
            DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;
            var wrong = new System.Collections.Generic.List<string>();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var bench = new DragBench(scene);
            try
            {
                Assert.AreEqual(arcade, GameOptions.Arcade, "Режим управления не применился");
                StorySave save = Fresh();
                foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
                {
                    Buy(save, one);
                    if (one.kind == RaceKind.Drag)
                    {
                        CarSpec mark = StoryParts.Yardstick(one);
                        CarSpec ready = save.SpecFor(one, save.car);
                        CarSpec bare = StoryParts.EntryCar(one);
                        int[] bought = save.Current.stages;

                        CarInfo other = CarLibrary.Find(one.loan ?? StoryBook.Person(one.rival).car);
                        CarSpec rival = RaceControl.StoryDragCar(other, mark, one);
                        // Стенд считает до заездов: каждый заезд открывает свою сцену.
                        StoryOdds with = StoryOdds.Measured(bench, ready, one, one.rival), without = StoryOdds.Measured(bench, bare, one, one.rival);
                        float release = RaceControl.StoryDragRelease(bench, ready, rival, one, 0f);
                        float bareRelease = one.loan == null ? RaceControl.StoryDragRelease(bench, bare, rival, one, 0f) : 0f;
                        Drive(one, "с деталями " + string.Join("", bought), ready, rival, release, with, wrong);
                        if (one.loan == null) Drive(one, "без деталей", bare, rival, bareRelease, without, wrong);
                    }
                    save.Settle(one, true, out _);
                }
            }
            finally
            {
                bench.Dispose();
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                DragStunt.Forced[0] = DragStunt.Forced[1] = null;
                driving.apply(was ? 0 : 1);
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        // Обычный игрок: трогается через 0,3 с после зелёного, передачи переключает автомат, азот жмёт после 50 км/ч.
        private static void Drive(StoryEvent one, string state, CarSpec mine, CarSpec rival, float release, StoryOdds odds, System.Collections.Generic.List<string> wrong)
        {
            float grip = GameSession.GripBoost;
            using var duel = new DragTests.Duel(mine, rival, StoryPlayer.Reaction, release, 0f, false, one.length, grip, arcade: GameOptions.Arcade);
            duel.driver.FollowOptions = true;
            duel.Run(120f);
            DragRace.Runner me = duel.race.Player, foe = duel.race.Rival;
            float own = me.splits[me.splits.Length - 1], his = foe.splits[foe.splits.Length - 1], ahead = odds.rival - odds.own;
            string line = $"{(GameOptions.Arcade ? "А" : "Р")} {one.id} ({odds.Name}), {state}: расчёт {odds.own:0.00} против {odds.rival:0.00}, вышло {own:0.00} против {his + one.start - StoryPlayer.Reaction:0.00} (игрок {me.reaction:0.00}+{own:0.00}, соперник {foe.reaction:0.00}+{his:0.00}), {(duel.race.PlayerWon ? "победа" : "поражение")}";
            Debug.Log("[DRAGS] " + line);
            if (duel.race.State != DragRace.Phase.Finished) wrong.Add("не доехали: " + line);
            else if (Mathf.Abs(own - odds.own) > 0.15f) wrong.Add("время игрока не сходится: " + line);
            else if (Mathf.Abs(his + one.start - StoryPlayer.Reaction - odds.rival) > 0.15f) wrong.Add("время соперника не сходится: " + line);
            else if (Mathf.Abs(ahead) > 0.15f && duel.race.PlayerWon != ahead > 0f) wrong.Add("победил не тот: " + line);
            // Сотые решают реакцию: в равном заезде проиграть на них можно, заметно отстать — нет.
            else if (state != "без деталей" && me.Total - foe.Total > 0.1f) wrong.Add("с деталями не выиграть: " + line);
        }

        // Подбор под приз прошлого босса. После переноса чисел запустить SolveLag для обоих режимов.
        [Test, Explicit]
        public void SolveLadder() => SolveIn(true, false);

        [Test, Explicit]
        public void SolveLadderReal() => SolveIn(false, false);

        // Второй проход после переноса силы и реакции. У прямой ступень шин даёт скачок времени.
        [Test, Explicit]
        public void SolveLag() => SolveIn(true, true);

        [Test, Explicit]
        public void SolveLagReal() => SolveIn(false, true);

        private static void SolveIn(bool arcade, bool measured)
        {
            WithDriving(arcade, () => Solve(arcade, measured));
        }

        private static void Solve(bool arcade, bool measured)
        {
            foreach (StoryEvent one in StoryBook.Chapters.Skip(1).SelectMany(c => c.events).Where(e => e.kind == RaceKind.Drag))
            {
                bool reaction = one.loan != null;
                if (reaction && !measured && !arcade) continue;
                CarSpec mine = StoryParts.EntryCar(one);
                float Ease() => StoryOdds.Ease(StoryOdds.For(mine, one, null), one.kind);
                string field;
                float low, high, original;
                System.Action<float> set;
                if (measured)
                {
                    (low, high) = (-0.15f, 0.3f);
                    if (arcade) { field = "lag"; original = one.lag; set = v => one.lag = v; }
                    else { field = "realLag"; original = one.realLag; set = v => one.realLag = v; }
                }
                else if (reaction) { field = "start"; original = one.start; set = v => one.start = v; (low, high) = (0.1f, 0.6f); }
                else
                {
                    (low, high) = (0f, StoryParts.Stages);
                    if (!arcade) { field = "real"; original = one.real; set = v => one.real = v; }
                    else { field = "power"; original = one.power; set = v => one.power = v; }
                }
                float before = Ease(), best = original, closest = before;
                try
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float value = (low + high) * 0.5f;
                        set(value);
                        float ease = Ease();
                        if (Mathf.Abs(ease - one.ease) < Mathf.Abs(closest - one.ease)) (best, closest) = (value, ease);
                        if ((ease > one.ease) != (reaction || measured)) low = value; else high = value;
                    }
                    Debug.Log($"[SOLVE] {(arcade ? "А" : "Р")} {one.id} {one.mark}: было {before:+0.00;-0.00}, нужно {one.ease:+0.00;-0.00}, стало {closest:+0.00;-0.00} | {field}={best.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)}");
                }
                finally { set(original); }
            }
        }

        private class HandCurve
        {
            private readonly (float hand, float time, bool estimated)[] points;
            public int Count => points.Length;
            public float Clamp(float hand) => System.Math.Max(points[0].hand, System.Math.Min(hand, points[Count - 1].hand));

            public HandCurve(string samples)
            {
                var raw = samples.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries).Select(token =>
                {
                    string[] pair = token.TrimEnd('~').Split(':');
                    return (hand: float.Parse(pair[0], CultureInfo.InvariantCulture),
                            time: float.Parse(pair[1], CultureInfo.InvariantCulture), estimated: token.EndsWith("~"));
                }).Where(p => p.time > 0 && p.time < float.PositiveInfinity).OrderBy(p => p.hand).ToArray();
                if (raw.Length == 0 || raw.Select(p => p.hand).Distinct().Count() != raw.Length)
                    throw new InvalidDataException(samples);

                // Медиана наклонов устойчива к одному вылету даже на краю кривой.
                if (raw.Length >= 4)
                {
                    float Median(IEnumerable<float> seq)
                    {
                        float[] a = seq.OrderBy(v => v).ToArray();
                        return (a[(a.Length - 1) / 2] + a[a.Length / 2]) / 2;
                    }
                    float slope = System.Math.Min(0, Median(from a in raw from b in raw where a.hand < b.hand
                                                           select (b.time - a.time) / (b.hand - a.hand)));
                    float center = Median(raw.Select(p => p.time - slope * p.hand));
                    float Error(float h, float t) => System.Math.Abs(t - slope * h - center);
                    float limit = System.Math.Max(0.03f * Median(raw.Select(p => p.time)),
                                                  3.5f * Median(raw.Select(p => Error(p.hand, p.time))));
                    // На сильной руке выигрыш убывает. Такой финиш сохраняем.
                    raw = raw.Where((p, i) => Error(p.hand, p.time) <= limit ||
                        i > 0 && p.time <= raw[i - 1].time && p.time >= slope * p.hand + center).ToArray();
                }
                // Оценки только продлевают кривую за пределы настоящих финишей.
                var done = raw.Where(p => !p.estimated).ToArray();
                points = raw.Where(p => !p.estimated || done.Length == 0 ||
                    p.hand < done[0].hand && p.time >= done[0].time ||
                    p.hand > done[done.Length - 1].hand && p.time <= done[done.Length - 1].time).ToArray();
            }

            public (float time, bool estimated) At(float hand)
            {
                for (int i = 0; i < Count; i++)
                {
                    var b = points[i];
                    if (hand == b.hand) return (b.time, b.estimated);
                    if (hand > b.hand || i == 0) continue;
                    var a = points[i - 1];
                    return (a.time + (b.time - a.time) * ((hand - a.hand) / (b.hand - a.hand)), a.estimated || b.estimated);
                }
                throw new System.ArgumentOutOfRangeException(nameof(hand));
            }

            // При нескольких решениях берём ближайшее к прежней руке.
            public float Pick(float target, float old)
            {
                float best = Clamp(old), error = System.Math.Abs(At(best).time - target);
                for (int i = 1; i < Count; i++)
                {
                    var a = points[i - 1];
                    var b = points[i];
                    float k = a.time == b.time ? (old - a.hand) / (b.hand - a.hand) : (target - a.time) / (b.time - a.time);
                    float hand = k <= 0 ? a.hand : k >= 1 ? b.hand : a.hand + (b.hand - a.hand) * k;
                    float diff = System.Math.Abs(At(hand).time - target);
                    if (diff < error || diff == error && System.Math.Abs(hand - old) < System.Math.Abs(best - old))
                        (best, error) = (hand, diff);
                }
                return best;
            }
        }

        [Test]
        public void HandCurveUsesFinishesAndRejectsCrashes()
        {
            var curve = new HandCurve("1.5:90 1.25:95 1:102~ 0.75:105 0.5:110~");
            Assert.AreEqual(1f, curve.Pick(100, 1.2f), 0.0001f);
            Assert.IsFalse(curve.At(1f).estimated);
            Assert.IsTrue(curve.At(0.6f).estimated);
            curve = new HandCurve("1.5:190 1.25:95 1:100 0.75:105~ 0.5:110~");
            Assert.AreEqual(1.25f, curve.Pick(80, 1f));
            Assert.AreEqual(1.1f, curve.Pick(98, 1f), 0.0001f);
            curve = new HandCurve("1.5:90~ 1.25:95~ 1:200~ 0.75:105~ 0.5:110~");
            Assert.AreEqual(0.9f, curve.Pick(102, 1f), 0.0001f);
            Assert.IsTrue(curve.At(0.9f).estimated);
            curve = new HandCurve("1.5:133.81 1.25:138.13 1.05:145.51~ 0.85:153.30~ 0.65:161.69~");
            Assert.AreEqual(1.5f, curve.Pick(133.81f, 1f));
        }

        [Test, Explicit]
        public void FitHands()
        {
            string folder = System.Environment.GetEnvironmentVariable("APEX_HANDS")
                ?? @"C:\Users\SignaInc\AppData\Local\Temp\claude\s\797900951251\scratchpad";
            var lines = Lines();
            var missing = new List<string>();
            foreach (bool arcade in new[] { true, false })
            {
                string mode = arcade ? "А" : "Р";
                string file = Path.Combine(folder, arcade ? "handsA.log" : "handsR.log");
                var runs = new Dictionary<string, (int laps, HandCurve curve)>();
                var pattern = new System.Text.RegularExpressions.Regex(
                    $@"\[HANDS\]\s+{mode}\s+([\w-]+)\s+кругов\s+(\d+)\s+игрок\s+\S+\s+соперник((?:\s+[\d.]+:[\d.]+~?){{5}})(?:\s|$)");
                if (!File.Exists(file))
                {
                    missing.Add(file);
                    Debug.Log($"[FIT-WARN] {mode}: {file} не найден");
                    continue;
                }
                using var reader = new StreamReader(File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                while (reader.ReadLine() is string row)
                {
                    var m = pattern.Match(row);
                    if (m.Success && !m.Groups[1].Value.StartsWith("town-")) runs[m.Groups[1].Value] = (int.Parse(m.Groups[2].Value), new HandCurve(m.Groups[3].Value));
                }
                WithDriving(arcade, () =>
                {
                    foreach (StoryEvent one in StoryBook.Chapters.Skip(1).SelectMany(c => c.events).Where(e => e.kind == RaceKind.Circuit && !e.timed))
                    {
                        if (!runs.TryGetValue(one.id, out var run) || run.laps != one.laps)
                        {
                            missing.Add($"{mode} {one.id}");
                            Debug.Log($"[FIT-WARN] {mode} {one.id}: нет замера на {one.laps} кр.");
                            continue;
                        }
                        FitRace(one, LineOf(lines, one), run.curve, mode);
                    }
                });
            }
            Assert.IsEmpty(missing, "Неполные логи: " + string.Join(", ", missing));
        }

        private static void FitRace(StoryEvent one, RacingLine line, HandCurve curve, string mode)
        {
            float target = StoryPlayer.Lap(line, StoryParts.Yardstick(one), false) * one.laps * (1f + one.margin);
            float hand = curve.Pick(target, 1f);
            var game = curve.At(hand);
            Debug.Log(System.FormattableString.Invariant($"[FIT] {mode} {one.id}: цель {target:F2}, ближайший замер {game.time:F2}, рука {hand:F3}"));
            Assert.Greater(game.time, 0f, one.id);
        }

        // Машина соперника обязана уметь ехать в обещанном темпе.
        [Test]
        public void CircuitRivalsCanBeMatched()
        {
            var lines = Lines();
            var bad = new System.Collections.Generic.List<string>();
            foreach (StoryEvent one in StoryBook.Events.Where(e => e.sharp))
                foreach (string id in one.leaves.Length > 0 ? new[] { one.rival } : one.Rivals)       // кто сворачивает по дороге, вправе отстать
                {
                    CarInfo info = CarLibrary.Find(one.loan ?? StoryBook.Person(id).car);
                    float target = lines[one.course].LapEstimate(StoryParts.Yardstick(one), 1.2f, RacingLine.Usual);
                    CarSpec spec = RaceControl.MatchPace(lines[one.course], info, target, one.Dirt, 1.2f);
                    RaceControl.PrepareCircuitRival(spec, StoryParts.Yardstick(one));
                    float lap = lines[one.course].LapEstimate(spec, 1.2f, RacingLine.Usual);
                    Debug.Log($"[INFO] {one.id} {id} на {info.id}: круг {lap:0.0}, нужно {target:0.0}, {spec.engine.PeakPower(out _):0} л.с. из {info.Stock.engine.PeakPower(out _):0}");
                    // Ограничитель может замедлить соперника, но не ускорить.
                    if (lap > target) bad.Add($"{one.id} {id}: {lap:0.0} вместо {target:0.0}");
                }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        // Для настройки сложности: время мерки на каждой ступени и время машин, на которых может приехать игрок.
        [Test]
        public void PrintPaceTable()
        {
            var lines = Lines();
            foreach (string place in new[] { "drag", "country", "rally", "cityring", "forest", "pass", "city", "track", WorldRun.Id })
                foreach (string id in StoryBook.Chapters.Select(c => c.events.Last().prize).Prepend(StoryBook.FirstCar).Append("r35"))
                {
                    CarInfo info = CarLibrary.Find(id);
                    var times = Enumerable.Range(0, 9).Select(i => StoryParts.Yardstick(i * 0.5f, id, place == "rally"))
                        .Select(s => place == "drag" ? DragEstimate.Time(s, 1.2f) : lines[place].LapEstimate(s, Vehicle.ArcadeSideGrip, RaceControl.Skills[1]));
                    Debug.Log($"[INFO] {place} {id}: {string.Join(" ", times.Select(t => t.ToString("0.00")))}");
                }
        }

        // Расчёт времени, наоборот, обязан замечать каждую деталь.
        [Test]
        public void OddsFollowTheCar()
        {
            var lines = Lines();
            float drift = StoryOdds.FirstDrift;
            foreach (StoryEvent one in StoryBook.Events.Where(e => !e.side))
            {
                RacingLine line = LineOf(lines, one);
                CarInfo info = CarLibrary.Find(one.mark);
                int last = 9;
                string all = "";
                for (int stage = 0; stage <= StoryParts.Stages; stage++)
                {
                    CarSpec car = one.loan == null ? (one.kind == RaceKind.Circuit ? StoryParts.Road(info, StoryParts.Even(stage), 0, one.Dirt) : StoryParts.Setup(info, StoryParts.Even(stage), one.Drift)).Build(info.Stock) : StoryParts.EntryCar(one);
                    StoryOdds odds = StoryOdds.For(car, one, line, drift);
                    Assert.LessOrEqual(odds.grade, last, $"{one.id}, ступень {stage}");
                    last = odds.grade;
                    all += $" {odds.Name} ({odds.own:0.0}/{odds.rival:0.0})";
                }
                Debug.Log($"[INFO] {one.id}:{all}");
                Assert.LessOrEqual(last, one.boss || one.Drift ? 3 : 2, $"{one.id}: с лучшими деталями не труднее обещанного");
            }
        }

        // Кто прошёл пять глав прежней версии, ничего не теряет и сразу видит шестую.
        [Test]
        public void OldFinishedSaveOpensChapterSix()
        {
            StorySave save = Fresh();
            foreach (StoryEvent one in StoryBook.Chapters.Take(5).SelectMany(c => c.events)) save.Settle(one, true, out _);
            save.money = 183200;
            string old = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(save), "\"deal\":\\d+,?", "");
            StringAssert.DoesNotContain("deal", old);
            Directory.CreateDirectory(Path.Combine(SetupStore.Folder, "Story"));
            File.WriteAllText(Path.Combine(SetupStore.Folder, "Story", "progress.json"), old);
            StorySave back = StorySave.Load();
            Assert.AreEqual(183200, back.money);
            Assert.AreEqual(5, back.Chapter);
            Assert.IsTrue(back.ChapterOpen(5) && !back.ChapterOpen(6));
            Assert.AreEqual("center-1", back.NextIn(5).id);
            Assert.AreEqual(0, back.deal);
            foreach (EngineSwap.Donor swap in EngineSwap.All) Assert.IsTrue(back.EngineOpen(swap.number), swap.number + ": мотор, который уже продавался, не пропадает");
        }

        [Test]
        public void MarksMoneyClosesTheRace()
        {
            StoryEvent one = StoryBook.Events.Single(e => e.deal > 0), last = StoryBook.Chapters.Last().events.Last();
            StorySave save = Fresh();
            foreach (StoryEvent before in StoryBook.Chapters.SelectMany(c => c.events).TakeWhile(e => e != one)) save.Settle(before, true, out _);
            int money = save.money;
            save.TakeDeal(one);
            Assert.AreEqual(money + one.deal, save.money);
            Assert.IsTrue(save.Won(one) && save.Sold);
            Assert.AreEqual("center-6", save.NextIn(5).id);
            CollectionAssert.AreEqual(new[] { last.rival }.Concat(last.soldTo), last.RivalsFor(true));
            CollectionAssert.AreEqual(last.Rivals, last.RivalsFor(false));
        }

        // Путь большого заезда собран из готовых дорог: под колёсами везде должен быть асфальт, а на пути ничего не стоять.
        [Test]
        public void WorldRunIsWholeAndClear()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            Physics.SyncTransforms();
            TrackPath path = Object.FindFirstObjectByType<GameSession>().CourseNamed(WorldRun.Id).path;
            var bad = new System.Collections.Generic.List<string>();
            float sharpest = float.MaxValue;
            for (int i = 1; i < path.points.Length - 1; i++)
            {
                Vector3 before = path.points[i] - path.points[i - 1], after = path.points[i + 1] - path.points[i];
                if (Mathf.Abs(before.magnitude - path.spacing) > 0.6f) bad.Add($"{i}: шаг {before.magnitude:0.0}");
                float turn = Vector3.Angle(Vector3.ProjectOnPlane(before, Vector3.up), Vector3.ProjectOnPlane(after, Vector3.up)) * Mathf.Deg2Rad;
                if (turn > 0.01f) sharpest = Mathf.Min(sharpest, path.spacing / turn);
                if (turn > 0.6f) bad.Add($"{i}: излом {turn * Mathf.Rad2Deg:0}° у {path.points[i]}");
                Vector3 side = Vector3.Cross(Vector3.up, path.Direction(i)).normalized;
                foreach (float across in new[] { -0.35f, 0f, 0.35f })
                {
                    Vector3 at = path.Point(i) + side * across * path.width;
                    if (!Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6f)) bad.Add($"{i}: нет дороги у {at}");
                    else if (Mathf.Abs(hit.point.y - at.y) > 0.6f) bad.Add($"{i}: {hit.collider.name} на {hit.point.y - at.y:+0.0;-0.0} м у {at}");
                }
                foreach (Collider thing in Physics.OverlapBox(path.Point(i) + Vector3.up * 1.1f, new Vector3(path.width * 0.35f, 0.4f, path.spacing * 0.5f), Quaternion.LookRotation(path.Direction(i))))
                    if (!thing.isTrigger && thing.GetComponentInParent<Vehicle>() == null) bad.Add($"{i}: на пути {thing.name} у {path.Point(i)}");
            }
            WorldRun.Marks marks = WorldRun.Places;
            Debug.Log($"[INFO] путь {LapCounter.LengthOf(path):0} м, самый крутой поворот {sharpest:0} м, полигон {marks.track:0}, город {marks.city:0}, поля {marks.country:0}, перевал {marks.pass:0}, финиш на высоте {path.Point(path.finish).y:0}");
            foreach (string line in bad.Take(60)) Debug.Log("[INFO] " + line);
            Assert.IsEmpty(bad, $"всего {bad.Count}: " + string.Join("; ", bad.Take(12)));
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
            Assert.IsFalse(save.BuyCar(StoryBook.Car("supra")));
            int price = save.NextPrice(0);
            Assert.IsTrue(save.BuyPart(0));
            Assert.AreEqual(1000000 - price, save.money);
            Assert.AreEqual(0, save.NextPrice(0), "до конца главы только первая ступень");
            Assert.IsFalse(save.BuyPart(0));
            foreach (var e in StoryBook.Chapters[0].events) save.Settle(e, true, out _);
            Assert.Greater(save.NextPrice(0), price);
            Assert.IsTrue(save.BuyPart(0));
            Assert.AreEqual(2, save.Current.stages[0]);
            Assert.IsFalse(save.BuyPart(0));
            foreach (var e in StoryBook.Chapters.Skip(1).Take(2).SelectMany(c => c.events)) save.Settle(e, true, out _);
            for (int i = 0; i < 10; i++) save.BuyPart(0);
            Assert.AreEqual(StoryParts.Stages, save.Current.stages[0]);
            Assert.AreEqual(0, save.NextPrice(0));

            Assert.IsTrue(save.BuyCar(StoryBook.Car("supra")), "Zenith продаётся со второй главы");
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
            save.Settle(StoryBook.Chapters[0].events[1], true, out _);
            Assert.IsTrue(save.BuyPart(0));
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
