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
                float last = float.MaxValue;
                StoryEvent previous = null;
                var means = StoryBook.Chapters.ToDictionary(c => c, c => new System.Collections.Generic.List<float>());
                var wrong = new System.Collections.Generic.List<string>();
                foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
                {
                    StoryOdds With(string id) => StoryOdds.For(Usual(save, one, id), one, LineOf(lines, one), skill);
                    if (way == 1 && StoryBook.IndexOf(one) >= 2)
                    {
                        StoryCar next = StoryBook.Cars.Where(c => save.ForSale(c) && save.Owned(c.id) == null && c.price <= save.money).OrderByDescending(c => c.price).FirstOrDefault();
                        if (next != null && next.price > save.cars.Max(c => StoryBook.Car(c.id).price)) save.BuyCar(next);
                    }
                    if (!one.Drift) save.car = save.cars.Select(c => c.id).OrderBy(id => With(id).own).First();
                    Shop(save);
                    StoryOdds odds = With(save.car);
                    if (odds.grade > 2) hard++;
                    float ease = StoryOdds.Ease(odds, one.kind);
                    means[StoryBook.ChapterOf(one)].Add(ease);
                    Debug.Log($"[EASE] {(arcade ? "А" : "Р")}{way} {one.id} {ease:+0.00;-0.00} (задано {one.ease:+0.00;-0.00}, «{StoryOdds.Names[StoryBook.GradeOf(one)]}»)");
                    // Путь 0 — тот, по которому подобраны соперники: здесь трудность обязана расти на самом деле, а не только на подписи.
                    if (way == 0)
                    {
                        if (Mathf.Abs(ease - one.ease) > 0.12f) wrong.Add($"{one.id}: запас {ease:0.00} вместо {one.ease:0.00}, подпись не соответствует");
                        bool fresh = previous == null || StoryBook.ChapterOf(previous) != StoryBook.ChapterOf(one);
                        if (previous != null && ease > last + (fresh ? 0.3f : 0.05f)) wrong.Add($"{one.id} легче, чем {previous.id}: {ease:0.00} после {last:0.00}");
                        last = ease;
                        previous = one;
                    }
                    Debug.Log($"[WAY] {(arcade ? "А" : "Р")}{way} {one.id}: {save.car} {string.Join("", save.Current.stages)}, «{odds.Name}» {odds.own:0.00} против {odds.rival:0.00} ({(odds.points ? odds.own / odds.rival - 1f : odds.rival / odds.own - 1f) * 100f:+0.0;-0.0}%), осталось {save.money}, награда {one.reward}");
                    if (one.Drift) skill *= Practice;     // дрифту учатся
                    save.Settle(one, true, out _);
                }
                Debug.Log($"[WAY] {way}: в конце {save.money}, машины {string.Join(", ", save.cars.Select(c => c.id + " " + string.Join("", c.stages)))}");
                Assert.IsEmpty(wrong, string.Join("; ", wrong));
                for (int i = 1; i < StoryBook.Chapters.Length; i++)
                    Assert.Less(means[StoryBook.Chapters[i]].Average(), means[StoryBook.Chapters[i - 1]].Average(), $"путь {way}, глава {i + 1} легче предыдущей");
                Assert.LessOrEqual(hard, 7, "слишком много заездов тяжелее, чем на равных");
            }
        }

        // Подбирает силу соперников под лестницу и печатает её. Запускать руками, когда меняются машины, цены или детали.
        [Test, Explicit]
        public void SolveLadder() => SolveIn(true, false);

        [Test, Explicit]
        public void SolveLadderReal() => SolveIn(false, false);

        // Рука уже подобрана по замеру в игре (-racetest <папка>/hands): поправка нужна, чтобы расчёт показывал то же самое.
        [Test, Explicit]
        public void SolveLag() => SolveIn(true, true);

        [Test, Explicit]
        public void SolveLagReal() => SolveIn(false, true);

        private static void SolveIn(bool arcade, bool measured)
        {
            var lines = Lines();
            GameOption driving = GameOptions.Find("driving");
            bool was = GameOptions.Arcade;
            driving.apply(arcade ? 0 : 1);
            try { Solve(lines, arcade, measured); }
            finally { driving.apply(was ? 0 : 1); }
        }

        // Машина обычного игрока, см. StorySave.Modest.
        private static CarSpec Usual(StorySave save, StoryEvent one, string id)
        {
            StorySave.Modest = true;
            try { return save.SpecFor(one, id); }
            finally { StorySave.Modest = false; }
        }

        // Обычный игрок дрифтует от заезда к заезду немного лучше.
        private const float Practice = 1.08f;

        private static void Solve(System.Collections.Generic.Dictionary<string, RacingLine> lines, bool arcade, bool measured)
        {
            StorySave save = Fresh();
            float drift = StoryOdds.FirstDrift;
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                if (!one.Drift) save.car = save.cars.Select(c => c.id).OrderBy(id => StoryOdds.For(Usual(save, one, id), one, LineOf(lines, one)).own).First();
                Shop(save);
                float power = one.power, hand = one.hand, real = one.real, start = one.start, skill = one.skill, lag = one.lag, realLag = one.realLag;
                CarSpec mine = Usual(save, one, save.car);
                float Ease() => StoryOdds.Ease(StoryOdds.For(mine, one, LineOf(lines, one), drift), one.kind);
                // На одинаковых машинах прямую решает реакция, в дрифте — мастерство, в остальном детали и руки.
                bool late = measured && one.kind == RaceKind.Circuit;
                bool reaction = one.loan != null && one.kind == RaceKind.Drag;
                float before = Ease(), low = late ? -0.15f : reaction ? 0.1f : one.Drift || one.kind == RaceKind.Drag ? 0f : 0.5f, high = late ? 0.3f : reaction ? 0.6f : one.Drift ? 3f : one.kind == RaceKind.Drag ? 4f : 1.6f, value = 0f;
                for (int i = 0; i < 16; i++)
                {
                    value = (low + high) * 0.5f;
                    if (late) { if (arcade) one.lag = value; else one.realLag = value; } else if (reaction) one.start = value; else if (one.Drift) one.skill = value; else if (!arcade) one.real = value; else if (one.kind == RaceKind.Drag) one.power = value; else one.hand = value;
                    // Чем больше сила соперника, тем меньше запас. С реакцией и отставанием наоборот.
                    if (Ease() > one.ease != (reaction || late)) low = value; else high = value;
                }
                string field = late ? arcade ? "lag" : "realLag" : reaction ? "start" : one.Drift ? "skill" : !arcade ? "real" : one.kind == RaceKind.Drag ? "power" : "hand";
                Debug.Log($"[SOLVE] {(arcade ? "А" : "Р")} {one.id} {save.car} {string.Join("", save.Current.stages)}: было {before:+0.00;-0.00}, нужно {one.ease:+0.00;-0.00}, стало {Ease():+0.00;-0.00} | {field}={value.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)}");
                (one.power, one.hand, one.real, one.start, one.skill, one.lag, one.realLag) = (power, hand, real, start, skill, lag, realLag);
                if (one.Drift) drift *= Practice;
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
                foreach (string id in one.leaves.Length > 0 ? new[] { one.rival } : one.Rivals)       // кто сворачивает по дороге, вправе отстать
                {
                    CarInfo info = CarLibrary.Find(one.loan ?? StoryBook.Person(id).car);
                    float target = lines[one.course].LapEstimate(StoryParts.Yardstick(one), 1.2f, RacingLine.Usual);
                    CarSpec spec = RaceControl.MatchPace(lines[one.course], info, target, one.Dirt, 1.2f);
                    float lap = lines[one.course].LapEstimate(spec, 1.2f, RacingLine.Usual);
                    Debug.Log($"[INFO] {one.id} {id} на {info.id}: круг {lap:0.0}, нужно {target:0.0}, {spec.engine.PeakPower(out _):0} л.с. из {info.Stock.engine.PeakPower(out _):0}");
                    if (Mathf.Abs(target - lap) > target * 0.025f) bad.Add($"{one.id} {id}: {lap:0.0} вместо {target:0.0}");
                }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        // Для настройки сложности: время мерки на каждой ступени и время машин, на которых может приехать игрок.
        [Test]
        public void PrintPaceTable()
        {
            var lines = Lines();
            foreach (string place in new[] { "drag", "country", "rally", "cityring", "forest", "pass", "city", "track", WorldRun.Id })
                foreach (string id in new[] { "s15", "rx7", "s1", "gt3", "r35", "p1", "gemera", "revuelto", "laferrari", "zonda" })
                {
                    CarInfo info = CarLibrary.Find(id);
                    var times = Enumerable.Range(0, 9).Select(i => StoryParts.Yardstick(i * 0.5f, id, place == "rally"))
                        .Select(s => place == "drag" ? DragEstimate.Time(s, 1.2f) : lines[place].LapEstimate(s, Vehicle.ArcadeSideGrip, RaceControl.Skills[1]));
                    Debug.Log($"[INFO] {place} {id}: {string.Join(" ", times.Select(t => t.ToString("0.00")))}");
                }
        }

        // Соперники новых глав сильнее, чем полностью прокачанная Silvia: для них есть машины посильнее.
        // С восьмой главы призовых гиперкаров несколько, и едут на том, который здесь быстрее.
        private static string Top(StoryEvent one, RacingLine line)
        {
            int chapter = StoryBook.IndexOf(one);
            if (one.loan != null) return one.loan;
            if (chapter < 7) return new[] { "s15", "s15", "rx7", "r35", "gt3", "p1", "p1" }[chapter];
            return new[] { "p1", "gemera", "revuelto", "laferrari" }.Take(chapter - 5).OrderBy(id =>
            {
                CarInfo info = CarLibrary.Find(id);
                return StoryOdds.For(StoryParts.Setup(info, StoryParts.Even(StoryParts.Stages), one.Drift, 0, one.Dirt).Build(info.Stock), one, line).own;
            }).First();
        }

        // Сложность на экране — свойство заезда. Она не меняется от машины, от заезда к заезду только растёт и нигде не доходит до «Почти нереально».
        [Test]
        public void ShownDifficultyIsFixedAndOnlyGrows()
        {
            int grade = 0;
            foreach (StoryChapter chapter in StoryBook.Chapters)
            {
                float last = float.MaxValue;
                foreach (StoryEvent one in chapter.events)
                {
                    Assert.Less(one.ease, last, one.id + ": внутри главы легче не становится");
                    Assert.GreaterOrEqual(StoryBook.GradeOf(one), grade, one.id + ": подпись назад не идёт");
                    Assert.Less(StoryBook.GradeOf(one), StoryOdds.Names.Length - 1, one.id);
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
            foreach (StoryEvent one in StoryBook.Events.Where(e => !e.side))
            {
                RacingLine line = LineOf(lines, one);
                CarInfo info = CarLibrary.Find(Top(one, line));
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
