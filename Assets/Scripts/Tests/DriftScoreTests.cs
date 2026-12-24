using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Правила начисления очков. Машина здесь настоящая, а занос задаём скоростью вбок.
    public class DriftScoreTests
    {
        private CarLab lab;
        private DriftScore score;
        private int banked, lost, clips;

        [SetUp]
        public void Prepare()
        {
            lab = new CarLab(SetupLibrary.Presets[2].Build(CarLibrary.SilviaS15()));
            score = lab.car.gameObject.AddComponent<DriftScore>();
            banked = lost = clips = 0;
            score.Happened += (what, points) =>
            {
                if (what == DriftEvent.Banked) banked += points;
                if (what == DriftEvent.Lost) lost += points;
                if (what == DriftEvent.Clip) clips++;
            };
        }

        [TearDown]
        public void Finish() => lab.Dispose();

        // Держит машину в заносе: каждый шаг возвращает нужную скорость и угол.
        private void Slide(float seconds, float angle, float speedKmh)
        {
            Vehicle car = lab.car;
            Quaternion heading = car.transform.rotation;
            for (float t = 0f; t < seconds; t += CarLab.Dt)
            {
                car.Body.linearVelocity = heading * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (speedKmh / 3.6f);
                car.Body.angularVelocity = Vector3.zero;
                lab.Tick();
                score.Sample(CarLab.Dt);
            }
        }

        [Test]
        public void BiggerAngleAndSpeedGiveMore()
        {
            Assert.That(DriftScore.PointsPerSecond(45f, 60f, false), Is.EqualTo(100f).Within(0.1f));
            Assert.That(DriftScore.PointsPerSecond(45f, 90f, false), Is.EqualTo(150f).Within(0.1f));
            Assert.That(DriftScore.PointsPerSecond(20f, 60f, false), Is.LessThan(50f));
            Assert.That(DriftScore.PointsPerSecond(45f, 60f, true), Is.EqualTo(200f).Within(0.1f));
        }

        [Test]
        public void StraightDrivingGivesNothing()
        {
            Slide(3f, 0f, 120f);
            Assert.That(score.Chain, Is.EqualTo(0f));
            Slide(2f, 40f, 15f);
            Assert.That(score.Chain, Is.EqualTo(0f), "медленно вертеться на месте — не дрифт");
        }

        [Test]
        public void ChainSurvivesShortPauseAndThenGoesToTotal()
        {
            Slide(4f, 40f, 60f);
            float first = score.Chain;
            Assert.That(first, Is.InRange(250f, 450f));
            Assert.That(score.Multiplier, Is.EqualTo(1.5f));
            Slide(1f, 0f, 60f);     // перекладка
            Slide(1f, -40f, 60f);
            Assert.That(score.Chain, Is.GreaterThan(first));
            Assert.That(banked, Is.EqualTo(0));
            Slide(2f, 0f, 60f);
            Assert.That(score.Chain, Is.EqualTo(0f));
            Assert.That(banked, Is.GreaterThan(first * 1.4f));
            Assert.That(score.Total, Is.EqualTo(banked).Within(1f));
        }

        [Test]
        public void BackwardIsStillDrift()
        {
            Slide(3f, 40f, 60f);
            float before = score.Chain;
            Slide(1f, 120f, 60f);
            Assert.That(score.Angle, Is.EqualTo(120f).Within(3f));
            Assert.That(score.Chain, Is.GreaterThan(before + 100f));
            Slide(0.5f, 40f, 60f);
            Assert.That(lost, Is.EqualTo(0));
            Assert.That(banked, Is.EqualTo(0));
        }

        // На траве очки не идут, но связка ждёт, сколько бы машина ни скользила.
        [Test]
        public void GrassKeepsChain()
        {
            Slide(3f, 40f, 60f);
            var grass = GameObject.Find("Cube").AddComponent<Surface>();
            grass.grip = 0.5f;
            Slide(0.1f, 40f, 60f);
            float chain = score.Chain;
            Slide(3f, 40f, 60f);
            Assert.That(score.Chain, Is.EqualTo(chain).Within(1f));
            grass.grip = 1f;
            Slide(1f, 40f, 60f);
            Assert.That(score.Chain, Is.GreaterThan(chain + 50f));
            Assert.That(lost + banked, Is.EqualTo(0));
        }

        [Test]
        public void ClipCountsOnceWhenPassedSideways()
        {
            var holder = new GameObject("Course", typeof(TrackPath), typeof(DriftCourse));
            var path = holder.GetComponent<TrackPath>();
            Vector3 start = lab.car.transform.position;
            path.points = new Vector3[400];
            for (int i = 0; i < 400; i++) path.points[i] = start + new Vector3(0f, 0f, i * 4f - 200f);
            var course = holder.GetComponent<DriftCourse>();
            // Машина едет вправо-вперёд под 40°: стойка стоит чуть в стороне от её пути.
            course.clips = new[] { start + Quaternion.Euler(0f, 40f, 0f) * new Vector3(2.8f, 0f, 9f) };
            course.zones = new DriftCourse.Zone[0];
            score.course = course;
            path.width = 60f;
            Slide(2f, 40f, 60f);
            Assert.That(clips, Is.EqualTo(1));
            Assert.That(score.Multiplier, Is.EqualTo(1.5f));
        }

        // Прямая «трасса» вдоль пути машины, линия старта в двух метрах впереди.
        private void MakeCourse(int points)
        {
            var path = new GameObject("Course", typeof(TrackPath), typeof(DriftCourse)).GetComponent<TrackPath>();
            Vector3 start = lab.car.transform.position + new Vector3(0f, 0f, 2f);
            path.points = new Vector3[points];
            // Вытянутый овал: вперёд по прямой, обратно далеко сбоку.
            for (int i = 0; i < points; i++)
                path.points[i] = start + (i < points / 2 ? new Vector3(0f, 0f, i * 4f)
                    : i >= points - 10 ? new Vector3(0f, 0f, (i - points) * 4f) : new Vector3(-400f, 0f, (points - i) * 4f));
            var course = path.GetComponent<DriftCourse>();
            course.clips = new Vector3[0];
            course.zones = new DriftCourse.Zone[0];
            path.width = 60f;
            score.course = course;
        }

        [Test]
        public void SameRoadGivesPointsOnlyOnceInRun()
        {
            MakeCourse(400);
            Vehicle car = lab.car;
            Slide(0.5f, 0f, 60f);
            Assert.That(score.RunActive);
            Slide(2f, 40f, 60f);
            float first = score.Chain;
            Assert.That(first, Is.GreaterThan(100f));
            Vector3 back = car.transform.position - new Vector3(0f, 0f, 18f); // вернулись на 18 м и едем то же место снова
            car.transform.position = back;
            car.Body.position = back;
            Slide(1f, 40f, 60f);
            Assert.That(score.Chain, Is.EqualTo(first).Within(8f));
        }

        [Test]
        public void LongTripAwayEndsRunButKeepsPoints()
        {
            MakeCourse(400);
            Slide(0.5f, 0f, 60f);
            Slide(3f, 40f, 60f);
            Assert.That(score.RunActive);
            lab.car.transform.position += new Vector3(120f, 0f, 0f);
            lab.car.Body.position = lab.car.transform.position;
            Slide(1f, 40f, 60f);
            Assert.That(score.RunActive);
            Slide(6f, 40f, 60f);
            Assert.That(score.RunActive, Is.False);
            Assert.That(lost, Is.EqualTo(0));
            Assert.That(score.Total, Is.GreaterThan(100f));
        }

        // Игрок доехал первым: сопернику досчитываем очки вместе со связкой, а не почти ноль, как раньше.
        [Test]
        public void UnfinishedRivalKeepsTheChain()
        {
            Assert.That(DriftContest.Expected(18000f, 0.9f, 1, 2f), Is.EqualTo(20000f).Within(1f));
            Assert.That(DriftContest.Expected(0f, 0f, 1, 3f), Is.GreaterThan(20000f));
            Assert.That(DriftContest.Expected(21000f, 1f, 1, 3f), Is.EqualTo(21000f));
            Assert.That(DriftContest.Expected(25000f, 1f, 2, 3f), Is.EqualTo(50000f).Within(1f));
        }

        [Test]
        public void EngineLayersBlendByRpm()
        {
            float[] layers = { 1000f, 2000f, 4000f };
            Assert.That(CarAudio.LayerPlace(layers, 500f), Is.EqualTo(0f));
            Assert.That(CarAudio.LayerPlace(layers, 2000f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(CarAudio.LayerPlace(layers, 2828.4f), Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(CarAudio.LayerPlace(layers, 9000f), Is.EqualTo(2f));
        }
    }
}
