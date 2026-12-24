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
        public int laps, runs, level;
        public string[] names;
        public CarInfo[] cars;
        public CarSpec mark;             // соперник едет так, как поехала бы эта машина
        public float skill;              // мастерство в дрифте
        public float hand = 1f;          // уступка на круге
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

        public void Sit(bool drift = false)
        {
            CarInfo info = CarLibrary.Find(Save.car);
            Seated = true;
            session.SitStory(info, Save.SetupOf(info.id, drift));
        }

        public void Leave()
        {
            Order = null;
            if (!Seated) return;
            Seated = false;
            session.LeaveStory();
        }

        // --- Прогноз ---

        // На сколько соперник быстрее мерки на каждой сложности.
        private static readonly float[] Pace = { 1.05f, 1.015f, 0.985f, 0.96f };
        public static float PaceOf(int level) => Pace[level];

        // Рейтинг соперника: для дрифта его нет, там решает рука.
        public int RivalRating(StoryEvent one, int level)
        {
            CarSpec mark = one.side ? Save.SpecOf(Save.car, false) : StoryParts.Yardstick(one.power);
            float pace = Pace[level];
            return Mathf.RoundToInt(StoryParts.Rating(mark) / (pace * pace));
        }

        public int OwnRating => StoryParts.Rating(Save.SpecOf(Save.car, false));

        public string Forecast(StoryEvent one, int level)
        {
            if (one.Drift) return "Рита: здесь важнее руки, чем мотор";
            float edge = OwnRating / (float)RivalRating(one, level);
            if (edge > 1.06f) return "Рита: машина сильнее. Главное – не ошибись";
            if (edge > 0.98f) return "Рита: шансы равные";
            if (edge > 0.92f) return "Рита: будет тяжело, но можно";
            return "Рита: рано. Сначала прокачай машину";
        }

        // --- Заезд ---

        public void Begin(StoryEvent one, int level)
        {
            Save.level = level;
            Last = null;
            RaceKind kind = one.kind;
            string course = one.course;
            string[] rivals = one.Rivals.ToArray();
            float skill = one.skill;
            int day = one.day;
            if (one.side)
            {
                // Подработка: вид заезда и соперник каждый раз другие.
                int chapter = Array.IndexOf(StoryBook.Chapters, StoryBook.ChapterOf(one));
                var kinds = new List<RaceKind> { RaceKind.Drag, RaceKind.Circuit };
                if (chapter > 0) kinds.Add(RaceKind.Drift);
                kind = SideKind ?? kinds[UnityEngine.Random.Range(0, kinds.Count)];
                string[] places = { "track", "city", "forest", "country" };
                course = places[UnityEngine.Random.Range(0, chapter > 0 ? 4 : 2)];
                string[] known = StoryBook.Chapters[chapter].events.SelectMany(e => e.Rivals).Distinct().ToArray();
                rivals = new[] { known[UnityEngine.Random.Range(0, known.Length)] };
                skill = 0.4f + chapter * 0.5f;
                day = UnityEngine.Random.Range(0, 3);
            }
            Sit(kind == RaceKind.Drift);
            Order = new RaceOrder
            {
                story = one, kind = kind, laps = one.laps, runs = one.runs, level = level,
                course = kind == RaceKind.Circuit ? Array.Find(session.courses, c => c.id == course) : null,
                names = rivals.Select(id => StoryBook.Person(id).name).ToArray(),
                cars = rivals.Select(id => CarLibrary.Find(StoryBook.Person(id).car)).ToArray(),
                mark = one.side ? Save.SpecOf(Save.car, false) : StoryParts.Yardstick(one.power),
                hand = Mathf.Lerp(one.hand, 1f, level / 3f),
                // Сложность двигает и мастерство дрифтеров.
                skill = Mathf.Clamp(skill + (level - 1) * 0.5f, 0f, 3f)
            };
            session.HideStory();
            session.dayTime.Choose(day, false);
            if (session.menu.IsOpen) session.menu.Close(true);
            session.race.StartOrder(Order);
        }

        public RaceKind? SideKind { get; set; }          // проверкам нужен определённый вид

        // Зовут правила заезда на финише.
        public void Finished(int place)
        {
            if (Order == null) return;
            StoryEvent one = Order.story;
            bool victory = place <= one.top;
            int pay = Save.Settle(one, victory, Order.level, out bool first);
            Last = new Outcome { story = one, victory = victory, first = first, pay = pay };
            if (!Save.Write()) session.driftHud.Say("Сюжет не удалось записать на диск", UiKit.Bad, null, 6f);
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
