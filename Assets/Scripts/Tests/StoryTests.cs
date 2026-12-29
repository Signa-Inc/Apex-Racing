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

        private static void WithDriving(bool arcade, System.Action run)
        {
            GameOption driving = GameOptions.Find("driving");
            bool was = GameOptions.Arcade;
            driving.apply(arcade ? 0 : 1);
            try { run(); }
            finally { driving.apply(was ? 0 : 1); }
        }

        // Проверяем реальную выдачу приза через Settle, независимо от мерки и подбора соперников.
        [Test]
        public void PreviousPrizeSetsChapterDifficulty([Values(true, false)] bool arcade)
        {
            var lines = Lines();
            WithDriving(arcade, () =>
            {
                StorySave save = Fresh();
                float drift = StoryOdds.FirstDrift;
                var wrong = new System.Collections.Generic.List<string>();
                for (int i = 0; i < StoryBook.Chapters.Length; i++)
                {
                    StoryChapter chapter = StoryBook.Chapters[i];
                    foreach (StoryEvent one in chapter.events)
                    {
                        if (i > 0)
                        {
                            StoryEvent gift = StoryBook.Chapters[i - 1].events.Last();
                            Assert.IsNotNull(save.Owned(gift.prize), one.id);
                            Assert.AreEqual(one.loan ?? gift.prize, one.mark, one.id);
                            StoryOdds odds = StoryOdds.For(save.SpecFor(one, gift.prize), one, LineOf(lines, one), drift);
                            float ease = StoryOdds.Ease(odds, one.kind);
                            string row = $"{one.id} {one.mark}: {ease:0.00} «{odds.Name}», нужно {one.ease:0.00}";
                            if (one == chapter.events[0] && (odds.grade != 1 || Mathf.Abs(ease - 1.5f) > 0.12f)) wrong.Add(row);
                            else if (one.boss && odds.grade < 3) wrong.Add(row);
                            else if (odds.grade != StoryBook.GradeOf(one) || Mathf.Abs(ease - one.ease) > 0.12f) wrong.Add(row);
                        }
                        if (one.Drift) drift *= Practice;
                        save.Settle(one, true, out _);
                    }
                }
                Assert.IsEmpty(wrong, string.Join("\n", wrong));
            });
        }

        // Путь 0: Silvia и приз прошлого босса. Путь 1: покупает машины и выбирает самую быструю.
        [Test]
        public void StoryCanBeFinishedWithoutGrinding([Values(true, false)] bool arcade)
        {
            var lines = Lines();
            WithDriving(arcade, () =>
            {
                WalkThrough(lines, 0);
                WalkThrough(lines, 1);
            });
        }

        [Test, Explicit]
        public void PrintBaseTable()
        {
            var lines = Lines();
            foreach (bool arcade in new[] { true, false })
                WithDriving(arcade, () => WalkThrough(lines, 0, true));
        }

        private static void WalkThrough(System.Collections.Generic.Dictionary<string, RacingLine> lines, int way, bool table = false)
        {
            StorySave save = Fresh();
            float skill = StoryOdds.FirstDrift;
            int hard = 0;
            string mode = GameOptions.Arcade ? "А" : "Р";
            var wrong = new System.Collections.Generic.List<string>();
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                int chapter = StoryBook.IndexOf(one);
                StoryOdds With(string id) => StoryOdds.For(Usual(save, one, id), one, LineOf(lines, one), skill);
                if (way == 1 && chapter >= 2 && one.loan == null)
                {
                    StoryCar next = StoryBook.Cars.Where(c => save.ForSale(c) && save.Owned(c.id) == null && c.price <= save.money).OrderByDescending(c => c.price).FirstOrDefault();
                    if (next != null && next.price > save.cars.Max(c => StoryBook.Car(c.id).price)) save.BuyCar(next);
                }
                if (one.loan == null)
                {
                    if (way == 0) save.car = StoryBook.PrizeBefore(one)?.prize ?? StoryBook.FirstCar;
                    else if (!one.Drift) save.car = save.cars.Select(c => c.id).OrderBy(id => With(id).own).First();
                    Shop(save);
                }
                StoryOdds odds = With(save.car);
                float ease = StoryOdds.Ease(odds, one.kind);
                string stages = one.loan == null ? string.Join("", save.Current.stages) : "одолжена";
                if (table && chapter > 0)
                {
                    StoryOdds bare = StoryOdds.For(StoryParts.EntryCar(one), one, LineOf(lines, one), skill);
                    float stage = one.loan == null ? StoryBook.PrizeBefore(one).prizeStage : one.loanStage;
                    Debug.Log($"[BASE] {mode} {chapter + 1} {one.id} {one.loan ?? save.car} {stage:0} | без покупок {StoryOdds.Ease(bare, one.kind):+0.00;-0.00} «{bare.Name}» | {stages} {ease:+0.00;-0.00} «{odds.Name}» | осталось {save.money}");
                }
                if (!table)
                {
                    if (odds.grade > 2 && !one.boss) hard++;       // боссы и так «Тяжело»
                    if (chapter == 0 && Mathf.Abs(ease - one.ease) > 0.12f) wrong.Add($"{one.id}: запас {ease:0.00} вместо {one.ease:0.00}");
                    // На одолженной машине и в дрифте решает мастерство, покупки не помогут.
                    // Боссу можно остаться «Тяжело» у самой границы: у гиперкаров с третьей ступенью покупки почти ничего не прибавляют.
                    if (way == 0 && chapter > 0 && !one.Drift && one.loan == null && odds.grade > 2 && !(one.boss && ease > -1.1f))
                        wrong.Add($"{one.id}: {save.car} {stages}, даже с покупками «{odds.Name}», запас {ease:0.00}");
                    Debug.Log($"[WAY] {mode}{way} {one.id}: {one.loan ?? save.car} {stages}, «{odds.Name}» {odds.own:0.00} против {odds.rival:0.00}, запас {ease:+0.00;-0.00}, осталось {save.money}, награда {one.reward}");
                }
                if (one.Drift) skill *= Practice;
                save.Settle(one, true, out _);
            }
            if (table) return;
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.LessOrEqual(hard, 7, "слишком много заездов тяжелее, чем на равных");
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
                    if (one.loan == null)
                    {
                        save.car = StoryBook.PrizeBefore(one)?.prize ?? StoryBook.FirstCar;
                        Shop(save);
                    }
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
            using var duel = new DragTests.Duel(mine, rival, 0.3f, release, 0f, false, one.length, grip, arcade: GameOptions.Arcade);
            duel.driver.FollowOptions = true;
            duel.Run(120f);
            DragRace.Runner me = duel.race.Player, foe = duel.race.Rival;
            float own = me.splits[me.splits.Length - 1], his = foe.splits[foe.splits.Length - 1], ahead = odds.rival - odds.own;
            string line = $"{(GameOptions.Arcade ? "А" : "Р")} {one.id} ({StoryOdds.Names[StoryBook.GradeOf(one)]}), {state}: расчёт {odds.own:0.00} против {odds.rival:0.00}, вышло {own:0.00} против {his + one.start - 0.3f:0.00} (игрок {me.reaction:0.00}+{own:0.00}, соперник {foe.reaction:0.00}+{his:0.00}), {(duel.race.PlayerWon ? "победа" : "поражение")}";
            Debug.Log("[DRAGS] " + line);
            if (duel.race.State != DragRace.Phase.Finished) wrong.Add("не доехали: " + line);
            else if (Mathf.Abs(own - odds.own) > 0.15f) wrong.Add("время игрока не сходится: " + line);
            else if (Mathf.Abs(his + one.start - 0.3f - odds.rival) > 0.15f) wrong.Add("время соперника не сходится: " + line);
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
            var lines = Lines();
            WithDriving(arcade, () => Solve(lines, arcade, measured));
        }

        // Машина обычного игрока, см. StorySave.Modest.
        private static CarSpec Usual(StorySave save, StoryEvent one, string id)
        {
            bool was = StorySave.Modest;
            StorySave.Modest = true;
            try { return save.SpecFor(one, id); }
            finally { StorySave.Modest = was; }
        }

        // Обычный игрок дрифтует от заезда к заезду немного лучше.
        private const float Practice = 1.08f;

        private static void Solve(System.Collections.Generic.Dictionary<string, RacingLine> lines, bool arcade, bool measured)
        {
            float drift = StoryOdds.FirstDrift;
            foreach (StoryEvent one in StoryBook.Chapters.Skip(1).SelectMany(c => c.events))
            {
                bool reaction = one.loan != null && one.kind == RaceKind.Drag;
                // Мастерство и реакция общие для обоих режимов.
                if (one.Drift && (measured || !arcade)) continue;
                if (reaction && !measured && !arcade) continue;
                CarSpec mine = StoryParts.EntryCar(one);
                float Ease() => StoryOdds.Ease(StoryOdds.For(mine, one, LineOf(lines, one), drift), one.kind);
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
                else if (one.Drift) { field = "skill"; original = one.skill; set = v => one.skill = v; (low, high) = (0f, 3f); }
                else
                {
                    (low, high) = one.kind == RaceKind.Drag ? (0f, (float)StoryParts.Stages) : (0.5f, 1.6f);
                    if (!arcade) { field = "real"; original = one.real; set = v => one.real = v; }
                    else if (one.kind == RaceKind.Drag) { field = "power"; original = one.power; set = v => one.power = v; }
                    else { field = "hand"; original = one.hand; set = v => one.hand = v; }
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
                if (one.Drift) drift *= Practice;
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
                    foreach (StoryEvent one in StoryBook.Chapters.Skip(1).SelectMany(c => c.events).Where(e => e.kind == RaceKind.Circuit))
                    {
                        if (!runs.TryGetValue(one.id, out var run) || run.laps != one.laps)
                        {
                            missing.Add($"{mode} {one.id}");
                            Debug.Log($"[FIT-WARN] {mode} {one.id}: нет замера на {one.laps} кр.");
                            continue;
                        }
                        FitRace(one, LineOf(lines, one), run.curve, arcade, mode);
                    }
                });
            }
            Assert.IsEmpty(missing, "Неполные логи: " + string.Join(", ", missing));
        }

        private static void FitRace(StoryEvent one, RacingLine line, HandCurve curve, bool arcade, string mode)
        {
            CarSpec mine = StoryParts.EntryCar(one);
            float old = one.Hand, lag = one.Lag;
            string field = arcade ? "hand" : "real", correction = arcade ? "lag" : "realLag";
            void Set(float h, float l)
            {
                if (arcade) (one.hand, one.lag) = (h, l);
                else (one.real, one.realLag) = (h, l);
            }

            // В StoryHands нужен первый финиш. Бонус за место относится только к запасу.
            float place = 1f + 0.01f * (one.top - 1);
            float Total(StoryOdds odds) => (odds.rival * one.laps - one.delay) / place + one.delay;
            StoryOdds Odds() => StoryOdds.For(mine, one, line);
            float saved = arcade ? one.hand : one.real;
            try
            {
                float check = curve.Clamp(old);
                Set(check, lag);
                StoryOdds before = Odds();
                float delta = 100f * (Total(before) / curve.At(check).time - 1f);
                string bound = check == old ? "" : " (край кривой)";
                float own = before.own * one.laps;
                float low = 0, high = 2 * own;
                var trial = new StoryOdds();
                for (int i = 0; i < 24; i++)
                {
                    float time = (low + high) / 2;
                    trial.edge = ((time - one.delay) * place + one.delay) / own - 1f;
                    if (StoryOdds.Ease(trial, one.kind) < one.ease) low = time; else high = time;
                }
                float target = (low + high) / 2;
                float hand = curve.Pick(target, old);
                var game = curve.At(hand);
                Set(hand, 0f);
                float fix = (game.time - one.delay) / (Total(Odds()) - one.delay) - 1f;
                Set(hand, fix);
                StoryOdds after = Odds();
                float ease = StoryOdds.Ease(after, one.kind);
                string tag = $"{mode} {one.id}";
                string approx = game.estimated ? "~" : "";
                if (Mathf.Abs(target - game.time) > 0.001f)
                    Debug.Log(System.FormattableString.Invariant($"[FIT-WARN] {tag}: нужно {target:F3} с, ближайшее {game.time:F3}{approx} с, power оставлена до новых замеров"));
                Debug.Log(System.FormattableString.Invariant($"[FIT] {tag} {one.mark}: до {delta:+0.00;-0.00;0.00}% при {check:F4}{bound}, точек {curve.Count}, игра {game.time:F3}{approx} с, расчёт {Total(after):F3} с, запас {ease:F4}/{one.ease:F4} | {field}={old:F6}->{hand:F6} {correction}={lag:F6}->{fix:F6} power={one.power:F6}"));
                Assert.AreEqual(game.time, Total(after), 0.001f, tag);
                if (Mathf.Abs(target - game.time) <= 0.001f) Assert.AreEqual(one.ease, ease, 0.002f, tag);
            }
            finally { Set(saved, lag); }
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
                    float lap = lines[one.course].LapEstimate(spec, 1.2f, RacingLine.Usual);
                    Debug.Log($"[INFO] {one.id} {id} на {info.id}: круг {lap:0.0}, нужно {target:0.0}, {spec.engine.PeakPower(out _):0} л.с. из {info.Stock.engine.PeakPower(out _):0}");
                    // Соседу на грунте медленнее 155,6 не настроить; его темп в игре проверен замером.
                    if (Mathf.Abs(target - lap) > target * (one.id == "cup-2" ? 0.027f : 0.025f)) bad.Add($"{one.id} {id}: {lap:0.0} вместо {target:0.0}");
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

        // Подпись начинается заново в каждой главе. Следующий босс не легче предыдущего.
        [Test]
        public void ShownDifficultyIsFixedAndOnlyGrows()
        {
            float boss = float.MaxValue;
            foreach (StoryChapter chapter in StoryBook.Chapters)
            {
                int grade = 0;
                float last = float.MaxValue;
                if (chapter != StoryBook.Chapters[0])
                {
                    Assert.AreEqual(1, StoryBook.GradeOf(chapter.events[0]), chapter.title);
                    StoryEvent middle = chapter.events[chapter.events.Length / 2];
                    if (middle.loan == null) Assert.Less(middle.ease, 0f, middle.id);
                }
                StoryEvent drift = chapter.events.FirstOrDefault(e => e.Drift);
                if (drift != null) Assert.AreEqual(1, StoryBook.GradeOf(drift), drift.id);
                foreach (StoryEvent one in chapter.events)
                {
                    Assert.Less(one.ease, last, one.id + ": внутри главы легче не становится");
                    Assert.GreaterOrEqual(StoryBook.GradeOf(one), grade, one.id + ": подпись назад не идёт");
                    Assert.Less(StoryBook.GradeOf(one), StoryOdds.Names.Length - 1, one.id);
                    if (one.boss)
                    {
                        if (chapter != StoryBook.Chapters[0]) Assert.AreEqual(3, StoryBook.GradeOf(one), one.id);
                        Assert.LessOrEqual(one.ease, boss, one.id);
                        boss = one.ease;
                    }
                    grade = StoryBook.GradeOf(one);
                    last = one.ease;
                }
                Assert.AreEqual(2, StoryBook.GradeOf(chapter.side), chapter.side.id);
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
                    CarSpec car = one.loan == null ? StoryParts.Setup(info, StoryParts.Even(stage), one.Drift, 0, one.Dirt).Build(info.Stock) : StoryParts.EntryCar(one);
                    StoryOdds odds = StoryOdds.For(car, one, line, drift);
                    Assert.LessOrEqual(odds.grade, last, $"{one.id}, ступень {stage}");
                    last = odds.grade;
                    all += $" {odds.Name} ({odds.own:0.0}/{odds.rival:0.0})";
                }
                if (one.Drift) drift *= Practice;
                Debug.Log($"[INFO] {one.id}:{all}");
                Assert.LessOrEqual(last, Mathf.Max(2, StoryOdds.GradeOf(one.ease)), $"{one.id}: с лучшими деталями не труднее обещанного");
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
