using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Автопрохождение сюжета: компьютер едет за игрока, получает деньги и покупает детали.
    // Показывает, хватает ли денег и не застревает ли игрок на ком-нибудь.
    public partial class DemoRun
    {
        private bool trace;                            // печатать, как едет соперник
        private float nextTrace;
        private const float PlayerSkill = 0.86f;       // руки как у соперника на средней сложности: решает машина

        private IEnumerator StoryRun(RenderTexture ui, VisualElement root, int part)
        {
            if (part >= 5 && part <= 7)
            {
                yield return DriftBench(part == 5 ? 0.6f : part == 6 ? 1.4f : 2.2f);
                yield break;
            }
            // Куски независимы: главу и первый заезд задаёт номер, до него всё считается пройденным.
            // 20 и дальше — по одному заезду шестой главы и следующих, 99 — все они подряд, 98 — все заезды первых пяти глав. -only center-1,cup-2 оставляет только эти.
            StoryEvent[] late = (part == 98 ? StoryBook.Chapters.Take(5) : StoryBook.Chapters.Skip(5)).SelectMany(c => c.events).ToArray();
            bool whole = part >= 98;
            (int chapter, int from, int count) = whole ? (part == 98 ? 0 : 5, 0, late.Length) : part >= 20 ? (StoryBook.IndexOf(late[part - 20]), Array.IndexOf(StoryBook.Chapters[StoryBook.IndexOf(late[part - 20])].events, late[part - 20]), 1) : new[] { (0, 0, 3), (0, 3, 2), (0, 5, 2), (1, 0, 3), (1, 3, 3), (1, 0, 0), (1, 0, 0), (1, 0, 0),
                (2, 0, 2), (2, 2, 2), (2, 4, 1), (2, 5, 1), (3, 0, 4), (3, 4, 2), (3, 6, 1), (4, 0, 2), (4, 2, 1), (4, 3, 1), (4, 4, 1), (4, 5, 1) }[part];
            StoryMode story = session.story;
            // -ghosts: соперники не мешают, поэтому видно чистый темп. Обгонять на узкой дороге автопилот не умеет.
            bool alone = Environment.GetCommandLineArgs().Contains("-ghosts");
            if (alone) GameOptions.Set(GameOptions.Find("ghosts"), 1);
            string[] args = Environment.GetCommandLineArgs();
            TryValues();
            int filter = Array.IndexOf(args, "-only");
            string[] only = filter >= 0 ? args[filter + 1].Split(',') : null;
            trace = args.Contains("-trace");
            CarInfo freeCar = session.Info;
            string freeName = session.Setup.name;
            for (int c = 0; c <= chapter; c++)
                foreach (StoryEvent one in c < chapter ? StoryBook.Chapters[c].events : StoryBook.Chapters[c].events.Take(from))
                {
                    TakeBest(story, one);
                    while (Shop(story)) { }
                    story.Save.Settle(one, true, out _);
                }

            foreach (StoryEvent one in whole ? late : StoryBook.Chapters[chapter].events.Skip(from).Take(count).ToArray())
            {
                int tries = 0;
                chapter = StoryBook.IndexOf(one);
                if (alone && (one.kind != RaceKind.Circuit || only != null && !only.Contains(one.id)))      // прямые меряет часть odds, дрифт от машины не зависит
                {
                    TakeBest(story, one);
                    while (Shop(story)) { }
                    story.Save.Settle(one, true, out _);
                    continue;
                }
                while (!story.Save.Won(one) && tries < (alone ? 1 : 3))
                {
                    session.OpenMenu();
                    yield return null;
                    session.OpenStory(chapter);
                    TakeBest(story, one);
                    while (Shop(story)) { }
                    StoryOdds odds = story.OddsOf(one);
                    tries++;
                    int money = story.Save.money;
                    session.OpenMenu();
                    story.Begin(one);
                    yield return DriveStory(tries);
                    StoryMode.Outcome last = story.Last;
                    if (last == null)
                    {
                        Check($"{one.id}: заезд закончился", false, tries);
                        yield break;
                    }
                    Debug.Log($"[RACE] {one.id} «{one.title}», попытка {tries}: {(last.victory ? "победа" : "поражение")}, расчёт {odds.edge * 100f:+0.0;-0.0}%, вышло {story.LastEdge * 100f:+0.0;-0.0}%, оценка «{odds.Name}» ({odds.own:0.0} против {odds.rival:0.0}), {Margin()}, заплатили {last.pay}, стало {money + last.pay}, детали {string.Join("", story.Save.Current.stages)}");
                    if (tries == 1) yield return Shot(ui, one.id);
                    if (last.victory)
                    {
                        yield return Hold(0.1f, Key.Enter);
                        yield return new WaitForSecondsRealtime(0.4f);
                        Check("Enter после победы ведёт к следующему сопернику", session.menu.IsOpen && session.InMenuPanel, 0f);
                        yield return Shot(ui, one.id + "_next");
                        yield return Hold(0.1f, Key.Escape);      // дочитать разговор
                        continue;
                    }
                    if (alone) continue;
                    // Проиграл: зарабатываем на стороне, как сделал бы игрок.
                    story.SideKind = RaceKind.Drag;
                    session.OpenMenu();
                    story.Begin(StoryBook.Chapters[chapter].side);
                    yield return DriveStory();
                    Debug.Log($"[RACE] подработка: {(story.Last.victory ? "победа" : "поражение")}, {Margin()}, заплатили {story.Last.pay}");
                    story.SideKind = null;
                }
                if (!alone) Check($"{one.id} пройден", story.Save.Won(one), tries);
                else if (!story.Save.Won(one)) story.Save.Settle(one, true, out _);
            }
            session.OpenMenu();
            yield return new WaitForSecondsRealtime(0.5f);
            Button number = root.Q<Button>("car-" + session.Info.id);
            Check("своя машина видна в ряду номеров", number.parent.parent.worldBound.Contains(number.worldBound.center), number.worldBound.center.x);
            yield return Shot(ui, "menu");
            Check("после сюжета вернулась своя машина", session.Info == freeCar && session.Setup.name == freeName && !story.Seated, 0f);
            if (!alone) Check("прогресс записан", StorySave.Load().won.Count == story.Save.won.Count, story.Save.won.Count);
        }

        // С третьей главы машин несколько: игрок возьмёт ту, на которой легче.
        private static void TakeBest(StoryMode story, StoryEvent one)
        {
            if (one.Drift || StoryBook.IndexOf(one) < 2) return;
            story.Save.car = story.Save.cars.Select(c => c.id).OrderBy(id => { story.Save.car = id; return story.OddsOf(one).own; }).First();
        }

        // Деталь, которая за свои деньги больше всего поднимает рейтинг. Если рейтинг ничто не поднимает — самая дешёвая.
        private static bool Shop(StoryMode story)
        {
            int best = -1;
            float most = 0f;
            CarInfo info = CarLibrary.Find(story.Save.car);
            float[] stages = Array.ConvertAll(story.Save.Current.stages, s => (float)s);
            for (int i = 0; i < StoryParts.All.Length; i++)
            {
                int price = story.Save.NextPrice(i);
                if (price == 0 || price > story.Save.money) continue;
                stages[i]++;
                float value = (0.3f + StoryParts.Rating(StoryParts.Setup(info, stages, false, story.Save.Current.engine).Build(info.Stock)) - story.OwnRating) / price;
                stages[i]--;
                if (value <= most) continue;
                most = value;
                best = i;
            }
            return best >= 0 && story.Save.BuyPart(best);
        }

        // Все прямые сюжета на машинах с разными деталями: сходится ли расчёт с настоящим заездом. Часть 0 — заводская, дальше ступени.
        private IEnumerator StoryDrags(int stage)
        {
            DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;
            StoryMode story = session.story;
            foreach (StoryEvent one in StoryBook.Events.Where(e => e.kind == RaceKind.Drag && !e.side))
            {
                string car = new[] { "s15", "s15", "rx7", "s1", "s1", "r35", "r35", "gemera", "revuelto", "revuelto" }[StoryBook.IndexOf(one)];
                if (story.Save.Owned(car) == null) story.Save.cars.Add(new StorySave.OwnedCar { id = car });
                story.Save.car = car;
                for (int i = 0; i < StoryParts.All.Length; i++) story.Save.Current.stages[i] = stage;
                StoryOdds odds = story.OddsOf(one);
                story.Begin(one);
                yield return DriveStory();
                DragRace.Runner me = session.race.Drag.Player, foe = session.race.Drag.Rival;
                int end = me.splits.Length - 1;
                Debug.Log($"[RACE] {one.id} {car} {stage}: «{odds.Name}», расчёт {odds.own:0.00}/{odds.rival:0.00} ({(odds.rival / odds.own - 1f) * 100f:+0.0;-0.0}%), вышло {me.Total:0.00}/{foe.Total:0.00} ({(foe.Total / me.Total - 1f) * 100f:+0.0;-0.0}%), своё {me.reaction:0.00}+{me.splits[end]:0.00} при чистом расчёте {DragEstimate.Time(session.car.Spec, GameSession.GripBoost, DragRace.Lengths[one.length]):0.00}, соперник {foe.reaction:0.00}+{foe.splits[end]:0.00} при {DragEstimate.Time(foe.car.Spec, GameSession.GripBoost, DragRace.Lengths[one.length]):0.00}, отсечки {string.Join(" ", foe.splits.Select(s => $"{s:0.00}"))}");
            }
        }

        // -try pass-2:hand=1.4,power=3 — примерка силы соперника без новой сборки.
        private static void TryValues()
        {
            string[] args = Environment.GetCommandLineArgs();
            int trial = Array.IndexOf(args, "-try");
            if (trial >= 0)
            {
                foreach (string[] parts in args[trial + 1].Split(';').Select(p => p.Split(':')))
                {
                    StoryEvent tuned = StoryBook.Chapters.SelectMany(c => c.events).First(e => e.id == parts[0]);
                    foreach (string[] pair in parts[1].Split(',').Select(p => p.Split('=')))
                        {
                            System.Reflection.FieldInfo field = typeof(StoryEvent).GetField(pair[0]);
                            field.SetValue(tuned, Convert.ChangeType(float.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture), field.FieldType));
                        }
                }
            }
        }

        // Тот же расчёт, что в тесте StoryCanBeFinishedWithoutGrinding, но в собранной игре: запас каждого заезда и поправка lag (в реализме realLag), с которой он равен заданному.
        private void StorySolve()
        {
            StorySave save = session.story.Save;
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                RacingLine line = one.kind == RaceKind.Circuit ? session.race.LineOf(session.CourseNamed(one.course).path) : null;
                CarSpec Usual(string id)
                {
                    StorySave.Modest = true;
                    CarSpec spec = save.SpecFor(one, id);
                    StorySave.Modest = false;
                    return spec;
                }
                if (line != null)
                {
                    // Дотягивает ли машина соперника до мерки: сколько процентов круга ей не хватает.
                    float mark = line.LapEstimate(StoryParts.Yardstick(one), GameSession.GripBoost, RacingLine.Usual);
                    Debug.Log($"[MATCH] {(GameOptions.Arcade ? "А" : "Р")} {one.id} " + string.Join(" ", one.Rivals.Select(id => FormattableString.Invariant($"{id}:{(line.LapEstimate(RaceControl.MatchPace(line, CarLibrary.Find(one.loan ?? StoryBook.Person(id).car), mark, one.Dirt, GameSession.GripBoost), GameSession.GripBoost, RacingLine.Usual) / mark - 1f) * 100f:+0.0;-0.0}"))));
                }
                if (!one.Drift) save.car = save.cars.Select(c => c.id).OrderBy(id => StoryOdds.For(Usual(id), one, line).own).First();
                while (Shop(session.story)) { }
                if (!one.Drift)
                {
                    CarSpec mine = Usual(save.car);
                    float Ease() => StoryOdds.Ease(StoryOdds.For(mine, one, line), one.kind);
                    float before = Ease(), lag = one.lag, real = one.realLag, low = -0.15f, high = 0.3f;
                    for (int i = 0; i < 18; i++)
                    {
                        float middle = (low + high) * 0.5f;
                        if (GameOptions.Arcade) one.lag = middle; else one.realLag = middle;
                        if (Ease() < one.ease) low = middle; else high = middle;
                    }
                    (one.lag, one.realLag) = (lag, real);
                    Debug.Log(FormattableString.Invariant($"[LAG] {(GameOptions.Arcade ? "А" : "Р")} {one.id} {one.kind} {save.car} {string.Join("", save.Current.stages)} запас {before:0.000} нужно {one.ease:0.00} поправка {low:0.0000}"));
                }
                save.Settle(one, true, out _);
            }
        }

        // Как рука соперника меняет его настоящее время. В одном заезде едут пять копий главного соперника с разной рукой и не мешают друг другу.
        // По строкам [HANDS] подбирают hand и lag (аркада), real и realLag (реализм). -only pass-1,cup-2 оставляет только эти заезды.
        private IEnumerator StoryHands()
        {
            GameOptions.Set(GameOptions.Find("ghosts"), 1);
            TryValues();
            StoryMode story = session.story;
            string[] args = Environment.GetCommandLineArgs();
            int filter = Array.IndexOf(args, "-only");
            string[] only = filter >= 0 ? args[filter + 1].Split(',') : null;
            foreach (StoryEvent one in StoryBook.Chapters.SelectMany(c => c.events))
            {
                TakeBest(story, one);
                while (Shop(story)) { }
                int money = story.Save.money;
                if (one.kind == RaceKind.Circuit && (only == null || only.Contains(one.id)))
                {
                    float[] hands = !GameOptions.Arcade ? new[] { 1.25f, 1.1f, 0.97f, 0.85f, 0.73f } : one.sharp ? new[] { 1.5f, 1.25f, 1.05f, 0.85f, 0.65f } : new[] { 1.2f, 1.03f, 0.87f, 0.73f, 0.6f };
                    string[] others = one.others, leaves = one.leaves;
                    bool knockout = one.knockout;
                    int top = one.top;
                    one.others = Enumerable.Repeat(one.rival, hands.Length - 1).ToArray();
                    one.leaves = new string[0];
                    one.knockout = false;
                    one.top = 1;
                    StorySave.Modest = true;
                    story.Begin(one);
                    StorySave.Modest = false;
                    CircuitRace.Racer[] foes = session.race.Circuit.racers.Where(r => !r.IsPlayer).OrderBy(r => r.order).ToArray();
                    bool sharp = GameOptions.Arcade && one.sharp;
                    for (int i = 0; i < foes.Length; i++)
                    {
                        float side = (i % 2 == 0 ? -1f : 1f) * Mathf.Min(2.8f, session.race.Path.width * 0.25f);
                        foes[i].brain.others = new Vehicle[0];
                        foes[i].brain.Begin(session.race.LineOf(session.race.Path), (sharp ? RaceControl.Skills[1] : StoryMode.Skill) * Mathf.Lerp(hands[i], 1f, 1f / 3f), side, sharp);
                    }
                    yield return DriveStory();
                    // Дождаться всех: после финиша игрока время остальных только прикинуто.
                    CircuitRace race = session.race.Circuit;
                    Debug.Log($"[HANDS] {(GameOptions.Arcade ? "А" : "Р")} {one.id} кругов {one.laps} игрок {race.Player.finishTime:0.00} соперник {string.Join(" ", foes.Select((r, i) => FormattableString.Invariant($"{hands[i]}:{r.finishTime:0.00}{(r.estimated ? "~" : "")}")))}");
                    one.others = others;
                    one.leaves = leaves;
                    one.knockout = knockout;
                    one.top = top;
                    session.OpenMenu();
                    yield return null;
                    story.Save.won.Remove(one.id);
                    story.Save.money = money;             // награду считаем один раз, как в расчёте
                }
                story.Save.Settle(one, true, out _);
            }
        }

        private string Margin()
        {
            RaceControl race = session.race;
            if (race.Drag != null) return $"{race.Drag.Player.Total:0.00} с против {race.Drag.Rival.Total:0.00}";
            if (race.Circuit != null) return $"место {race.Circuit.Player.place}, игрок {race.Circuit.Player.finishTime:0.0} с, соперники {string.Join(" ", race.Circuit.racers.Where(r => !r.IsPlayer).Select(r => $"{r.finishTime:0.0}"))}";
            if (race.Contest != null) return string.Join(", ", race.Contest.racers.Select(r => $"{r.name} {r.Points:0}"));
            return "";
        }

        // Все дрифтеры сюжета на одном мастерстве: сколько набирает каждая машина.
        private IEnumerator DriftBench(float skill)
        {
            StoryMode story = session.story;
            var people = new[] { "yura", "sonya", "mila", "fox" }.Select(StoryBook.Person).ToArray();
            story.Sit(true);
            session.race.StartOrder(new RaceOrder
            {
                story = StoryBook.Chapters[1].side, kind = RaceKind.Drift, runs = 3, skill = skill,
                names = people.Select(p => p.name).ToArray(), cars = people.Select(p => CarLibrary.Find(p.car)).ToArray(), mark = StoryParts.Yardstick(0f)
            });
            TrackPath road = session.driftCourse.Path;
            foreach (DriftContest.Racer r in session.race.Contest.racers)
                r.score.Happened += (what, points) =>
                {
                    if (what != DriftEvent.Lost && what != DriftEvent.RunFinished) return;
                    Vector3 at = r.car.transform.position;
                    int n = road.NearestIndex(at);
                    Debug.Log($"[RACE]   {r.name}: {(what == DriftEvent.Lost ? "потерял связку" : "заезд")} {points}, точка {n} из {road.points.Length}, поперёк {road.Across(at, n):0.0} из {road.width * 0.5f:0.0}, {r.car.SpeedKmh:0} км/ч, угол {-r.car.SlipAngle:0}, задел {(r.score.LastHit == null ? "" : r.score.LastHit.name)}");
                };
            yield return DriveStory();
            foreach (DriftContest.Racer r in session.race.Contest.racers)
                Debug.Log($"[RACE] мастерство {skill}: {r.name}, всего {r.Points:0}, заездов {r.runs}, лучший {r.best:0}, потерял связок {r.lost}");
        }

        private IEnumerator DriveStory(int tries = 1)
        {
            RaceControl race = session.race;
            float limit = Time.realtimeSinceStartup + (race.Path != null && race.Path.Run ? 400f : 170f);
            if (race.Drag != null)
            {
                Press(Key.W, Key.Space);
                while (race.Drag.Clock < 0.18f) yield return null;       // до метки машина катится ещё около 0,12 с, выходит реакция 0,3
                Press(Key.W);
                Time.timeScale = 3f;
                // Азот — на прямой, когда машина уже держится за дорогу.
                while (race.Drag != null && !race.ShowResults && Time.realtimeSinceStartup < limit)
                {
                    if (race.Drag.Clock > 3f) Press(Key.W, Controls.Find(Act.Nitro).Key);
                    yield return null;
                }
                Press();
            }
            else
            {
                MonoBehaviour hands;
                if (race.Contest != null)
                {
                    session.driver.enabled = false;
                    var pilot = session.car.gameObject.AddComponent<DriftPilot>();
                    pilot.path = session.driftCourse.Path;
                    DriftContest.Teach(pilot, 2f + 0.5f * Mathf.Min(2, tries - 1));       // уверенный игрок, который с каждой попыткой едет лучше
                    session.car.gripBoost = DriftContest.PilotGrip;
                    hands = pilot;
                }
                else
                {
                    Substitute(PlayerSkill + 0.07f * Mathf.Min(2, tries - 1), GameOptions.Ghosts ? new Vehicle[0] : race.rivals.Where(r => r.gameObject.activeSelf).ToArray());
                    hands = stand;
                }
                hands.enabled = false;
                while (race.Contest != null ? race.Contest.State == DriftContest.Phase.Countdown : race.Circuit.State == CircuitRace.Phase.Countdown) yield return null;
                hands.enabled = true;
                if (hands == stand) stand.Go = true;
                Time.timeScale = 4f;
                float stuck = 0f;
                TrackPath path = race.Path;
                float[] slow = new float[race.Circuit?.racers.Count() ?? 0];
                while (!race.ShowResults && Time.realtimeSinceStartup < limit)
                {
                    // Соперник встал посреди круга — это ошибка вождения, её надо видеть в журнале.
                    for (int i = 0; i < slow.Length; i++)
                    {
                        CircuitRace.Racer r = race.Circuit.racers[i];
                        slow[i] = !r.IsPlayer && r.finishTime <= 0f && race.Circuit.Clock > 8f && r.car.SpeedKmh < 25f ? slow[i] + Time.deltaTime : 0f;
                        // -trace: где соперник теряет время против своего плана.
                        if (trace && !r.IsPlayer && Time.time > nextTrace && race.Circuit.Clock > 0f && r.finishTime <= 0f)
                        {
                            nextTrace = Time.time + 1f;
                            RivalDriver d = r.car.GetComponent<RivalDriver>();
                            Debug.Log($"[TRACE] {race.Circuit.Clock:0} т{path.NearestIndex(r.car.transform.position)} план {d.Planned * 3.6f:0} едет {r.car.SpeedKmh:0} газ {r.car.throttle:0.0} тормоз {r.car.brake:0.0} занос {r.car.SlipAngle:0} колёс {r.car.GroundedWheels}");
                        }
                        if (slow[i] > 0.6f && slow[i] - Time.deltaTime <= 0.6f) Debug.Log($"[RACE]   {r.name} почти стоит: {race.Circuit.Clock:0.0} с, точка {path.NearestIndex(r.car.transform.position)} из {path.points.Length}");
                    }
                    // Застрял или развернуло: игрок в таком случае жмёт «Вернуться на трассу».
                    stuck = session.car.Body.linearVelocity.magnitude < 2f ? stuck + Time.deltaTime : 0f;
                    if (stuck > 3f)
                    {
                        stuck = 0f;
                        int nearest = path.NearestIndex(session.car.transform.position);
                        session.car.PlaceRolling(path.Point(nearest) + Vector3.up * 0.1f, Quaternion.LookRotation(path.Direction(nearest), Vector3.up), 9f);
                        race.PlayerMoved();
                    }
                    yield return null;
                }
                hands.enabled = false;
                if (hands != stand) Destroy(hands);
                session.car.gripBoost = GameSession.GripBoost;
                session.driver.enabled = true;
            }
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(0.3f);
        }
    }
}
