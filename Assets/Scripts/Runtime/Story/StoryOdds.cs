using UnityEngine;

namespace ApexRacing
{
    // Насколько трудно выиграть заезд сюжета на той машине, что стоит сейчас: с её деталями, мотором и настройками.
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
        private const float Start = 0.3f;                      // с: так уходит со старта обычный игрок

        public static StoryOdds Of(StoryMode story, StoryEvent one, RaceControl race, Course course)
        {
            StorySave save = story.Save;
            // Подработку Рита подбирает под машину, и вид заезда заранее не известен.
            if (one.side) return new StoryOdds { grade = 2 };
            return For(save.SpecOf(save.car, one.Drift, one.Dirt), one, one.kind == RaceKind.Circuit ? race.LineOf(course.path) : null, save.drift, save.HabitOf(one.kind));
        }

        public static StoryOdds For(CarSpec mine, StoryEvent one, RacingLine line, float drift = FirstDrift, float habit = 0f)
        {
            float boost = GameSession.GripBoost;
            if (one.Drift) return Drift(drift, one);
            CarSpec mark = StoryParts.Yardstick(one);
            if (one.kind == RaceKind.Drag)
                return Grade(DragEstimate.Time(mine, boost), DragEstimate.Time(mark, boost) + one.start - Start, DragEdge, habit);
            float slow = (1f + 0.01f * (one.top - 1)) * (1f + one.Lag);  // хватает и второго места
            if (one.sharp && boost > 1f)
            {
                boost = Vehicle.ArcadeSideGrip;
                return Grade(line.LapEstimate(mine, boost, Hands), line.LapEstimate(mark, boost, RaceControl.Skills[1] * StoryMode.HandOf(one)) * slow, LapEdge, habit);
            }
            return Grade(line.LapEstimate(mine, boost, Hands), line.LapEstimate(mark, boost, Hands * StoryMode.HandOf(one)) * slow, LapEdge, habit);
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
