using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Расчёт заезда сюжета на одной из машин игрока: с её деталями, мотором и настройками. По нему настраивают соперников,
    // а игрок видит из него только время. Сложность, которую показывает экран, у каждого заезда своя и постоянная: StoryBook.GradeOf.
    // Для прямой и круга считаем время обеих машин, для дрифта — очки за заезд.
    public class StoryOdds
    {
        public static readonly string[] Names = { "Легко", "По силам", "На равных", "Тяжело", "Почти нереально" };

        public int grade;                            // место в Names, чем больше — тем труднее
        public float own, rival;                     // секунды или очки
        public float edge;                           // на сколько игрок быстрее по одному расчёту машин, без его привычек
        public bool points;
        public string Name => Names[grade];

        // На сколько игрок быстрее соперника (доля времени), чтобы заезд попал в эту ступень.
        private static readonly float[] DragEdge = { 0.03f, 0.01f, -0.01f, -0.03f }, LapEdge = { 0.05f, 0.015f, -0.015f, -0.04f };
        // Во сколько раз больше очков набирает.
        private static readonly float[] DriftEdge = { 1.8f, 1.2f, 0.85f, 0.6f };
        private const float Hands = StoryMode.Skill;           // игрок на круге едет как соперник средней силы
        private const float Start = 0.3f;                      // с после зелёного: так реагирует обычный игрок

        public static StoryOdds Of(StoryMode story, StoryEvent one, RaceControl race, Course course, string car = null)
        {
            StorySave save = story.Save;
            // Подработку Рита подбирает под машину, и вид заезда заранее не известен.
            if (one.side) return new StoryOdds { grade = 2 };
            CarSpec mine = save.SpecFor(one, car ?? save.car);
            if (one.kind == RaceKind.Drag) return Measured(race.StoryBench, mine, one, one.RivalsFor(save.Sold).First(), save.HabitOf(one.kind));
            return For(mine, one, one.kind == RaceKind.Circuit ? race.LineOf(course.path) : null, save.drift, save.HabitOf(one.kind));
        }

        // Секунды прямой на экране берём из прогона той же физикой: прикидка в аркаде ошибалась почти на секунду, и игрок не понимал, почему проиграл.
        public static StoryOdds Measured(DragBench bench, CarSpec mine, StoryEvent one, string rival, float habit = 0f)
        {
            float grip = GameSession.GripBoost;
            CarSpec foe = RaceControl.StoryDragCar(CarLibrary.Find(one.loan ?? StoryBook.Person(rival).car), StoryParts.Yardstick(one), one);
            float own = bench.Player(mine, one.length, grip, GameOptions.Arcade, KeyboardDriver.AssistsFor(mine)).time;
            return Grade(own, bench.Rival(foe, one.length, grip).time + one.start - Start, DragEdge, habit);
        }

        public static StoryOdds For(CarSpec mine, StoryEvent one, RacingLine line, float drift = FirstDrift, float habit = 0f)
        {
            float boost = GameSession.GripBoost;
            if (one.Drift) return Drift(drift, one);
            CarSpec mark = StoryParts.Yardstick(one);
            if (one.kind == RaceKind.Drag)
            {
                float distance = DragRace.Lengths[one.length];
                return Grade(DragEstimate.Time(mine, boost, distance), DragEstimate.Time(mark, boost, distance) * (1f + one.Lag) + one.start - Start, DragEdge, habit);
            }
            float slow = (1f + 0.01f * (one.top - 1)) * (1f + one.Lag);  // хватает и второго места
            float late = one.delay / one.laps;                           // соперник стартует позже: делим это на все круги
            if (one.sharp && boost > 1f)
            {
                boost = Vehicle.ArcadeSideGrip;
                return Grade(line.LapEstimate(mine, boost, Hands), line.LapEstimate(mark, boost, RaceControl.Skills[1] * StoryMode.HandOf(one)) * slow + late, LapEdge, habit);
            }
            return Grade(line.LapEstimate(mine, boost, Hands), line.LapEstimate(mark, boost, Hands * StoryMode.HandOf(one)) * slow + late, LapEdge, habit);
        }

        // Прямую, круг и дрифт сравнивает одна шкала: 2, 1, −1 и −2 — границы ступеней от «Легко» до «Почти нереально». Чем меньше, тем труднее.
        private static readonly float[] Marks = { 2f, 1f, -1f, -2f };
        public static int GradeOf(float ease) => Step(ease, Marks);
        private static float[] StepsOf(RaceKind kind) => kind == RaceKind.Drift ? DriftEdge : kind == RaceKind.Drag ? DragEdge : LapEdge;

        // Запас игрока в этом расчёте. У дрифта сравниваются очки, а не время.
        public static float Ease(StoryOdds odds, RaceKind kind)
        {
            float edge = odds.points ? odds.own / odds.rival : odds.edge;
            float[] steps = StepsOf(kind);
            int i = Mathf.Clamp(Step(edge, steps) - 1, 0, steps.Length - 2);
            return Mathf.LerpUnclamped(Marks[i], Marks[i + 1], (steps[i] - edge) / (steps[i] - steps[i + 1]));
        }

        private static StoryOdds Grade(float own, float rival, float[] steps, float habit)
        {
            float edge = rival / own - 1f;
            return new StoryOdds { own = own / (1f + habit), rival = rival, edge = edge, grade = Step(edge + habit, steps) };
        }

        // В заносе машина почти ничего не решает: замеры на заводской и на полностью прокачанной дают одни и те же очки.
        // Поэтому сравниваем с тем, как игрок сам дрифтовал в прошлых заездах сюжета.
        public const float FirstDrift = 12000f;      // пока он ещё не ездил
        private static StoryOdds Drift(float own, StoryEvent one)
        {
            float rival = DriftPoints(one.skill) * (one.top > 1 ? 0.85f : 1f);
            return new StoryOdds { own = own, rival = rival, points = true, grade = Step(own / rival, DriftEdge) };
        }

        private static int Step(float edge, float[] steps)
        {
            int grade = 0;
            while (grade < steps.Length && edge < steps[grade]) grade++;
            return grade;
        }

        public static int Tidy(float points) => Mathf.RoundToInt(points / 100f) * 100;

        // Средний заезд дрифтера с таким мастерством: замерено на трассе.
        private static readonly float[] Means = { 1600f, 8100f, 13000f, 23300f };
        public static float DriftPoints(float skill)
        {
            int low = Mathf.Clamp((int)skill, 0, Means.Length - 2);
            return Mathf.Lerp(Means[low], Means[low + 1], skill - low);
        }

        // Наоборот: какое мастерство набирает столько очков.
        public static float DriftSkill(float points)
        {
            int low = 0;
            while (low < Means.Length - 2 && points > Means[low + 1]) low++;
            return low + Mathf.Clamp01(Mathf.InverseLerp(Means[low], Means[low + 1], points));
        }
    }
}
