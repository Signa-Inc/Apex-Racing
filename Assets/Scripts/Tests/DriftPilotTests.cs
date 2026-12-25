using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ApexRacing.Tests
{
    // Соперники по дрифту на настоящей трассе: чем выше сложность, тем больше очков. Все едут сразу, друг сквозь друга.
    public class DriftPilotTests
    {
        private const int Laps = 1;

        private class Rider
        {
            public string car;
            public int level, laps, saved;
            public float points, slide, angle, speed, stuck, time, first = -1f, slow, after, way;
            public Vehicle vehicle;
            public DriftScore score;
            public DriftPilot pilot;
            public float Lap => laps > 0 ? points / laps : 0f;
        }

        private List<Rider> riders;

        [OneTimeSetUp]
        public void RideEverybody()
        {
            SimulationMode before = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            foreach (Rigidbody body in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None)) body.gameObject.SetActive(false);
            DriftCourse course = Object.FindFirstObjectByType<GameSession>().driftCourse;
            TrackPath path = course.Path;
            Random.InitState(5);
            riders = new List<Rider>();
            foreach (string car in new[] { "s15", "rx7", "m5e34", "supra" })
                for (int level = 0; level < 4; level++)
                {
                    CarInfo info = CarLibrary.Find(car);
                    var r = new Rider { car = car, level = level, vehicle = new GameObject("Drifter", typeof(Rigidbody)).AddComponent<Vehicle>() };
                    r.vehicle.Setup(info.Presets[2].Build(info.Stock));
                    r.vehicle.gripBoost = DriftContest.PilotGrip;
                    r.vehicle.Place(path.Point(-3) + Vector3.up * 0.05f, Quaternion.LookRotation(path.Direction(-3), Vector3.up));
                    r.score = r.vehicle.gameObject.AddComponent<DriftScore>();
                    r.score.course = course;
                    r.score.BeginContest(false);
                    r.pilot = r.vehicle.gameObject.AddComponent<DriftPilot>();
                    r.pilot.path = path;
                    DriftContest.Teach(r.pilot, level);
                    r.score.Happened += (what, p) => { if (what == DriftEvent.RunFinished) { r.points += p; r.laps++; } };
                    riders.Add(r);
                }
            Vehicle.MakeGhosts(riders.Select(r => r.vehicle).ToArray(), true);
            Physics.SyncTransforms();
            const float dt = CarLab.Dt;
            for (float time = 0f; time < 150f && riders.Any(r => r.laps < Laps); time += dt)
            {
                foreach (Rider r in riders)
                {
                    if (r.laps >= Laps) continue;
                    r.pilot.Step(dt);
                    r.vehicle.Simulate(dt);
                }
                Physics.Simulate(dt);
                foreach (Rider r in riders)
                {
                    if (r.laps >= Laps) { r.vehicle.gameObject.SetActive(false); continue; }
                    r.score.Sample(dt);
                    r.time = time;
                    Vector3 place = r.vehicle.transform.position;
                    int nearest = path.NearestIndex(place);
                    if (r.score.Drifting) { r.slide += dt; r.angle += r.score.Angle * dt; r.speed += r.vehicle.SpeedKmh * dt; }
                    // Боком на малом ходу: сразу после возврата на трассу не считаем.
                    bool sideways = Mathf.Abs(r.vehicle.SlipAngle) > 14f && r.vehicle.SpeedKmh > 4f;
                    if (r.first < 0f) r.way += r.vehicle.SpeedKmh / 3.6f * dt;
                    if (sideways && r.first < 0f) { r.first = r.vehicle.SpeedKmh; r.after = time; }
                    if (sideways && !r.pilot.Rolling && r.vehicle.SpeedKmh > 40f) r.slow += dt;      // тише сорока — это конец разворота, а не занос
                    r.stuck = r.vehicle.SpeedKmh < 6f || !course.IsOnCourse(place, nearest) ? r.stuck + dt : 0f;
                    if (r.stuck < 2.5f) continue;
                    r.stuck = 0f;
                    r.saved++;
                    r.score.LoseChain();
                    r.pilot.Settle();
                    r.vehicle.PlaceRolling(path.Point(nearest) + Vector3.up * 0.1f, Quaternion.LookRotation(path.Direction(nearest), Vector3.up), 9f);
                }
            }
            Vehicle.MakeGhosts(new Vehicle[0], false);
            Physics.simulationMode = before;
            foreach (Rider r in riders)
                Debug.Log($"[INFO] уровень {r.level}, {r.car}: {r.Lap:0} за круг, кругов {r.laps} за {r.time:0} с, боком {r.slide / r.time:P0}, угол {r.angle / Mathf.Max(0.1f, r.slide):0}°, {r.speed / Mathf.Max(0.1f, r.slide):0} км/ч, возвратов {r.saved}, в занос с {r.first:0} км/ч через {r.after:0.0} с и {r.way:0} м, боком без хода {r.slow:0.0} с");
        }

        private float Mean(int level) => riders.Where(r => r.level == level).Average(r => r.Lap);

        [Test]
        public void EveryDrifterFinishesLaps() => Assert.IsEmpty(riders.Where(r => r.laps < Laps).Select(r => $"{r.car} {r.level}"));

        // Со старта едут ровно: боком — только когда набрали сотню. К самому срыву скорость чуть падает.
        [Test]
        public void NobodyDriftsBeforeSpeedIsUp()
        {
            foreach (Rider r in riders)
            {
                Assert.That(r.first, Is.GreaterThan(90f), $"{r.car} {r.level}");
                Assert.That(r.slow, Is.LessThan(1.5f), $"{r.car} {r.level}");
            }
        }

        // Живой игрок набирал на круге около шестнадцати с половиной тысяч: «Профи» должен быть заметно сильнее.
        [Test]
        public void ProfiBeatsGoodPlayer() => Assert.That(Mean(3), Is.GreaterThan(19000f));

        [Test]
        public void HigherLevelScoresMore()
        {
            string all = string.Join(" ", Enumerable.Range(0, 4).Select(l => Mean(l).ToString("0")));
            for (int level = 1; level < 4; level++) Assert.That(Mean(level), Is.GreaterThan(Mean(level - 1) * 1.2f), all);
        }
    }
}
