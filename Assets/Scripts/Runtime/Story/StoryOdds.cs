using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Сильный игрок: темп близок к лучшему автопилоту, на редких помарках теряет 2%.
    // Два удара за соревнование сжигают по связке, уже записанные очки остаются.
    public static class StoryPlayer
    {
        public const float Reaction = 0.3f, Mistakes = 1.02f;
        public static float Skill => GameOptions.Arcade ? 1.03f : 0.985f;
        public const float LapSpread = 0.02f, ReactionSpread = 0.15f, ScoreSpread = 0.08f;
        public const float DriftLevel = 3f;
        public const int Clean = 30000, Hits = 2, Chain = 2100;
        public static int Score(int runs) => Clean * runs - Hits * Chain;

        public static float Lap(RacingLine line, CarSpec car, bool standing)
        {
            float grip = GameOptions.Arcade ? Vehicle.ArcadeSideGrip : 1f;
            if (!standing) return line.LapEstimate(car, grip, Skill) * Mistakes;
            var times = new float[line.Count + 1];
            line.Perfect(car, GameSession.GripBoost, grip, Skill, 0, true, times, new float[times.Length]);
            return times[line.Count] * Mistakes;
        }
    }

    // Прогноз для текущей машины. Мерка соперника не зависит от игрока.
    public class StoryOdds
    {
        public static readonly string[] Names = { "Легко", "По силам", "Наравне", "Тяжело", "Почти нереально" };

        public int grade;                            // место в Names, чем больше — тем труднее
        public float own, rival;                     // секунды или очки
        public float edge;                           // на сколько игрок быстрее по одному расчёту машин, без его привычек
        public bool points;
        public string Name => Names[grade];

        // На сколько игрок быстрее соперника (доля времени), чтобы заезд попал в эту ступень.
        private static readonly float[] DragEdge = { 0.03f, 0.01f, -0.01f, -0.03f }, LapEdge = { 0.04f, 0.009f, 0.002f, -0.055f };
        // Во сколько раз больше очков набирает.
        private static readonly float[] DriftEdge = { 1.25f, 1.11f, 1.035f, 0.75f };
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
            return Grade(own, bench.Rival(foe, one.length, grip).time + one.start - StoryPlayer.Reaction, DragEdge, habit);
        }

        public static StoryOdds For(CarSpec mine, StoryEvent one, RacingLine line, float drift = FirstDrift, float habit = 0f)
        {
            float boost = GameSession.GripBoost;
            if (one.Drift) return Drift(drift, one);

            if (one.kind == RaceKind.Drag)
            {
                float distance = DragRace.Lengths[one.length];
                return Grade(DragEstimate.Time(mine, boost, distance), DragEstimate.Time(StoryParts.Yardstick(one), boost, distance) * (1f + one.Lag) + one.start - StoryPlayer.Reaction, DragEdge, habit);
            }
            float own = StoryPlayer.Lap(line, mine, one.timed);
            float target = StoryPlayer.Lap(line, StoryParts.Yardstick(one), one.timed) * (1f + one.margin);
            if (one.timed)
            {
                float truth = PaceKeeper.Truth(one.mark, one.Dirt, GameOptions.Arcade);
                own *= truth;
                target = Mathf.Round(target * truth * 100f) / 100f;
            }
            return Grade(own, target, LapEdge, habit);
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

        // Храним обычный результат одного круга с двумя ударами. На длинной дистанции ударов столько же.
        public const float FirstDrift = StoryPlayer.Clean - StoryPlayer.Hits * StoryPlayer.Chain;
        public static float DriftFactor(int runs) => StoryPlayer.Score(runs) / (runs * FirstDrift);

        private static StoryOdds Drift(float own, StoryEvent one)
        {
            float rival = one.score;
            own *= DriftFactor(one.runs);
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
