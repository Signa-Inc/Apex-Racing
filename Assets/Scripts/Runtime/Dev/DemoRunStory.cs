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
        private const float PlayerSkill = 0.86f;       // руки как у соперника на средней сложности: решает машина

        private IEnumerator StoryRun(RenderTexture ui, VisualElement root, int part)
        {
            if (part >= 5 && part <= 7)
            {
                yield return DriftBench(part == 5 ? 0.6f : part == 6 ? 1.4f : 2.2f);
                yield break;
            }
            // Куски независимы: главу и первый заезд задаёт номер, до него всё считается пройденным.
            (int chapter, int from, int count) = new[] { (0, 0, 3), (0, 3, 2), (0, 5, 2), (1, 0, 3), (1, 3, 3), (1, 0, 0), (1, 0, 0), (1, 0, 0),
                (2, 0, 2), (2, 2, 2), (2, 4, 1), (2, 5, 1), (3, 0, 4), (3, 4, 2), (3, 6, 1), (4, 0, 2), (4, 2, 1), (4, 3, 1), (4, 4, 1), (4, 5, 1) }[part];
            StoryMode story = session.story;
            // -ghosts: соперники не мешают, поэтому видно чистый темп. Обгонять на узкой дороге автопилот не умеет.
            bool alone = Environment.GetCommandLineArgs().Contains("-ghosts");
            if (alone) GameOptions.Set(GameOptions.Find("ghosts"), 1);
            CarInfo freeCar = session.Info;
            string freeName = session.Setup.name;
            for (int c = 0; c <= chapter; c++)
                foreach (StoryEvent one in c < chapter ? StoryBook.Chapters[c].events : StoryBook.Chapters[c].events.Take(from))
                {
                    TakeBest(story, one);
                    while (Shop(story)) { }
                    story.Save.Settle(one, true, out _);
                }

            foreach (StoryEvent one in StoryBook.Chapters[chapter].events.Skip(from).Take(count))
            {
                int tries = 0;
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
                    Debug.Log($"[RACE] {one.id} «{one.title}», попытка {tries}: {(last.victory ? "победа" : "поражение")}, оценка «{odds.Name}» ({odds.own:0.0} против {odds.rival:0.0}), {Margin()}, заплатили {last.pay}, стало {money + last.pay}, детали {string.Join("", story.Save.Current.stages)}");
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
            }
            session.OpenMenu();
            yield return new WaitForSecondsRealtime(0.5f);
            Button number = root.Q<Button>("car-" + session.Info.id);
            Check("своя машина видна в ряду номеров", number.parent.parent.worldBound.Contains(number.worldBound.center), number.worldBound.center.x);
            yield return Shot(ui, "menu");
            Check("после сюжета вернулась своя машина", session.Info == freeCar && session.Setup.name == freeName && !story.Seated, 0f);
            Check("прогресс записан", StorySave.Load().won.Count == story.Save.won.Count, story.Save.won.Count);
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
            float limit = Time.realtimeSinceStartup + 170f;
            if (race.Drag != null)
            {
                Press(Key.W, Key.Space);
                while (race.Drag.Clock < 0.32f) yield return null;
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
                while (!race.ShowResults && Time.realtimeSinceStartup < limit)
                {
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
