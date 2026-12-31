using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Условия заезда, которые задал сюжет, а не игрок.
    public class RaceOrder
    {
        public StoryEvent story;
        public Course course;
        public RaceKind kind;
        public int laps, runs;
        public string[] names;
        public CarInfo[] cars;
        public CarSpec mark;             // соперник едет так, как поехала бы эта машина
        public float limit;
        public bool InTime(float seconds) => seconds > 0f && seconds <= limit;
        public float skill;              // мастерство в дрифте
        public float temper;             // характер на круге
        public float hand = 1f;          // уступка на круге
        public float edge;               // на сколько игрок должен выиграть по расчёту, доля времени
    }

    // Сюжет: пересаживает игрока в машину истории, запускает заезды и записывает итоги.
    public class StoryMode
    {
        private readonly GameSession session;
        public StorySave Save { get; private set; }
        public RaceOrder Order { get; private set; }
        public bool Seated { get; private set; }         // игрок сидит в машине сюжета

        // Итог последнего заезда: его показывают на экране результатов и в разговоре после него.
        public class Outcome
        {
            public StoryEvent story;
            public bool victory, first;
            public int pay;
        }
        public Outcome Last { get; set; }

        public StoryMode(GameSession session)
        {
            this.session = session;
            Save = StorySave.Load();
        }

        // --- Машина ---

        public void Sit(bool drift = false, bool dirt = false) => Sit(CarLibrary.Find(Save.car), Save.SetupOf(Save.car, drift, dirt));

        private void Sit(CarInfo info, CarSetup setup)
        {
            Seated = true;
            session.SitStory(info, setup);
        }

        // Поставить в гараж любую машину сюжета, чтобы рассмотреть. Save.car не меняется.
        public void Look(string car) => Sit(CarLibrary.Find(car), Save.SetupOf(car, false));

        public void Leave()
        {
            Order = null;
            if (!Seated) return;
            Seated = false;
            session.LeaveStory();
        }

        // --- Прогноз ---

        // Сложность в сюжете не выбирают: у каждого соперника своя сила, свои руки и свой характер.
        public const int Level = 1;                      // помощники соперников — как на средней сложности
        public const float Skill = 0.86f;                // запас по скорости на круге, его ещё умножают на hand
        public static float HandOf(StoryEvent one) => Mathf.Lerp(one.Hand, 1f, 1f / 3f);

        public int OwnRating => StoryParts.Rating(Save.SpecOf(Save.car, false));

        public StoryOdds OddsOf(StoryEvent one, string car = null) =>
            StoryOdds.Of(this, one, session.race, one.kind == RaceKind.Circuit ? session.CourseNamed(one.course) : null, car);

        // --- Заезд ---

        public void Begin(StoryEvent one)
        {
            Last = null;
            RaceKind kind = one.kind;
            string course = one.course;
            string[] rivals = one.timed ? System.Array.Empty<string>() : one.RivalsFor(Save.Sold).ToArray();
            float skill = one.skill;
            int day = one.day;
            if (one.side)
            {
                // Подработка: вид заезда и соперник каждый раз другие.
                int chapter = Array.IndexOf(StoryBook.Chapters, StoryBook.ChapterOf(one));
                var kinds = new List<RaceKind> { RaceKind.Drag, RaceKind.Circuit };
                if (chapter == 1) kinds.Add(RaceKind.Drift);
                kind = SideKind ?? kinds[UnityEngine.Random.Range(0, kinds.Count)];
                string[] places = SidePlaces[chapter];
                course = places[UnityEngine.Random.Range(0, places.Length)];
                string[] known = StoryBook.Chapters[chapter].events.SelectMany(e => e.Rivals).Distinct().ToArray();
                rivals = new[] { known[UnityEngine.Random.Range(0, known.Length)] };
                skill = StoryOdds.DriftSkill(Save.drift * 0.95f);     // соперник дрифтует почти как ты сам
                day = UnityEngine.Random.Range(0, 3);
            }
            bool dirt = kind == RaceKind.Circuit && course == "rally";
            if (one.loan != null) Sit(CarLibrary.Find(one.loan), StoryParts.Lent(one));
            else Sit(CarLibrary.Find(Save.car), Save.SetupOf(Save.car, kind == RaceKind.Drift, dirt, kind == RaceKind.Drag));
            StoryOdds odds = one.side || one.Drift ? null : OddsOf(one);
            Order = new RaceOrder
            {
                story = one, kind = kind, laps = one.laps, runs = one.runs, temper = Save.Sold && one.soldTo.Length > 0 ? 0.8f : one.temper,
                course = kind == RaceKind.Circuit ? session.CourseNamed(course) : null,
                names = rivals.Select(id => StoryBook.Person(id).name).ToArray(),
                cars = rivals.Select(id => CarLibrary.Find(one.loan ?? StoryBook.Person(id).car)).ToArray(),
                mark = one.side ? Save.SetupOf(Save.car, false, dirt, kind == RaceKind.Drag).Build(CarLibrary.Find(Save.car).Stock) : StoryParts.Yardstick(one),
                hand = HandOf(one),
                skill = skill,
                edge = odds?.edge ?? 0f, limit = one.timed ? odds.rival : 0f
            };
            session.HideStory();
            session.dayTime.Choose(day, false);
            if (session.menu.IsOpen) session.menu.Close(true);
            session.race.StartOrder(Order);
        }

        // Где бывает подработка: каждая глава гоняется в своих местах.
        private static readonly string[][] SidePlaces =
        {
            new[] { "track", "city" }, new[] { "track", "city", "forest", "country" }, new[] { "country", "rally" }, new[] { "city", "cityring" }, new[] { "forest", "pass" },
            new[] { "city", "cityring" }, new[] { "track", "forest" }, new[] { "track", "cityring" }, new[] { "country", "forest", "rally" }, new[] { "pass", "forest", "cityring" }
        };

        public RaceKind? SideKind { get; set; }          // проверкам нужен определённый вид

        // Зовут правила заезда на финише.
        public void Finished(int place)
        {
            if (Order == null) return;
            StoryEvent one = Order.story;
            bool victory = place <= one.top && !(session.race.Circuit?.Player.Out ?? false);
            if (one.timed) victory = Order.InTime(session.race.Circuit.Player.finishTime);
            DriftContest contest = session.race.Contest;
            if (contest != null) Save.drift = Mathf.Lerp(Save.drift, Mathf.Max(500f, contest.Player.Points / contest.Runs / StoryOdds.DriftFactor(contest.Runs)), 0.6f);
            LastEdge = RealEdge(one) ?? 0f;
            if (!one.side && LastEdge != 0f) Save.Learn(one.kind, LastEdge - Order.edge);
            int pay = Save.Settle(one, victory, out bool first);
            Last = new Outcome { story = one, victory = victory, first = first, pay = pay };
            if (!Save.Write()) session.driftHud.Say("Сюжет не удалось записать на диск", UiKit.Bad, null, 6f);
        }

        public float LastEdge { get; private set; }  // отрыв в последнем заезде, 0 — сравнивать не с чем

        // На сколько игрок на самом деле опередил того, кого надо было обогнать. Кто-то не доехал — сравнивать не с чем.
        private float? RealEdge(StoryEvent one)
        {
            RaceControl race = session.race;
            if (race.Drag != null)
            {
                DragRace.Runner me = race.Drag.Player, foe = race.Drag.Rival;
                return me.foul || foe.foul || !me.Finished || !foe.Finished ? null : (foe.Total - foe.penalty + me.penalty) / me.Total - 1f;
            }
            if (race.Circuit == null || race.Circuit.Player.finishTime <= 0f) return null;
            if (one.timed) return Order.limit / race.Circuit.Player.finishTime - 1f;
            float[] foes = race.Circuit.racers.Where(r => !r.IsPlayer && r.finishTime > 0f).Select(r => r.finishTime).OrderBy(t => t).ToArray();
            return foes.Length < one.top ? null : foes[one.top - 1] / race.Circuit.Player.finishTime - 1f;
        }

        // Начать сюжет заново. Зовут только после подтверждения.
        public void Reset()
        {
            Save = new StorySave();
            Save.Repair();
            Save.Write();
            Last = null;
        }

        public static string Money(int amount) => DriftHud.Number(amount) + " кр.";
    }
}
