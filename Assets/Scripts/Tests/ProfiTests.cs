using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ApexRacing.Tests
{
    // «Профи» в гонке по кругу: очень тяжело, но на любой машине выиграть можно. Идеальный водитель на машине игрока едет круг
    // на пределе шин, рядом — первые соперники, как их готовит игра. Все стартуют вместе и друг друга не касаются.
    public class ProfiTests
    {
        private class Rider
        {
            public string name;
            public bool ace;
            public float skill, time;
            public int returns;
            public string fell, last;
            public Vehicle car;
            public RivalDriver brain;
            public LapCounter laps;
            public PaceKeeper pace;
            public int order;
            public float from, ahead, back;
        }

        private static readonly string[] Places = { "city", "country", "pass", "forest", "rally" };

        private static void Stage(string place, out Course course, out TrackPath path, out RacingLine line, out SimulationMode before)
        {
            before = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            course = Object.FindFirstObjectByType<GameSession>().courses.First(c => c.id == place);
            foreach (Rigidbody body in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None)) body.gameObject.SetActive(false);
            if (course.barriers != null) course.barriers.SetActive(true);
            // Столбики, конусы и ящики в игре отлетают от удара, а в проверке стояли бы как бетонные.
            foreach (LooseProp prop in Object.FindObjectsByType<LooseProp>(FindObjectsInactive.Include, FindObjectsSortMode.None)) prop.gameObject.SetActive(false);
            path = course.path;
            line = new RacingLine(path);
            Random.InitState(5);
        }

        private static Rider Bring(TrackPath path, Course course, RacingLine line, string name, CarSpec spec, float skill, bool ace, bool sharp, float back = 5f)
        {
            int start = path.NearestIndex(course.StartLine) - Mathf.CeilToInt(back / path.spacing);
            var r = new Rider { name = name, ace = ace, skill = skill, car = new GameObject(name, typeof(Rigidbody)).AddComponent<Vehicle>() };
            r.car.Setup(spec);
            r.car.gripBoost = GameSession.GripBoost;
            // Корпус, как в игре: без него машина проезжает отбойник насквозь и падает со склона.
            var body = r.car.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.58f, 0f);
            body.size = new Vector3(1.75f, 0.6f, 4.4f);
            body.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Art/Physics/CarBody.physicMaterial");
            r.car.Place(path.Point(start) + Vector3.up * 0.05f, Quaternion.LookRotation(path.Direction(start), Vector3.up));
            r.brain = r.car.gameObject.AddComponent<RivalDriver>();
            r.brain.others = new Vehicle[0];
            r.brain.Begin(line, skill, 0f, sharp);
            r.laps = new LapCounter(path, course.StartLine);
            r.laps.Reset(r.car.transform.position);
            r.from = r.laps.Progress;
            return r;
        }

        // Все едут один круг с места, друг сквозь друга.
        private static void Ride(List<Rider> riders, float most)
        {
            Vehicle.MakeGhosts(riders.Select(r => r.car).ToArray(), true);
            Physics.SyncTransforms();
            const float dt = CarLab.Dt;
            for (float time = -1f; time < most && riders.Any(r => r.time <= 0f); time += dt)
            {
                foreach (Rider r in riders)
                {
                    if (r.time > 0f) continue;
                    r.brain.Go = time >= 0f;
                    if (r.pace != null && time >= 0f) r.brain.Cap = r.pace.Cap(r.order, r.laps.Progress, r.ahead, time);
                    r.brain.Drive(dt);
                    r.car.Simulate(dt);
                }
                Physics.Simulate(dt);
                foreach (Rider r in riders)
                {
                    if (r.time > 0f || time < 0f) continue;
                    r.laps.Step(dt, r.car.transform.position);
                    Vector3 where = r.car.transform.position, road = r.brain.line.points[r.laps.Index];
                    if (r.fell == null && where.y < road.y - 6f)
                    {
                        r.fell = $"провалился в {time:0} с у {where}, дорога {road}, скорость {r.car.SpeedKmh:0}, путь {r.laps.Progress:0}, перед этим {r.last}";
                        Debug.Log($"[INFO] {r.name}: {r.fell}");
                    }
                    if (Mathf.Repeat(time, 0.5f) < dt) r.last = $"{r.last}{(r.last == null ? "" : " → ")}{where} {r.car.SpeedKmh:0}";
                    if (r.brain.Returns > r.returns)
                    {
                        r.returns = r.brain.Returns;
                        Debug.Log($"[INFO] {r.name}: возврат {r.returns} на {time:0} с, путь {r.laps.Progress:0}, перед этим {r.last}");
                    }
                    if (r.last != null && r.last.Length > 420) r.last = r.last.Substring(r.last.Length - 400);
                    if (r.laps.Lap < 2) continue;
                    r.time = time;
                    r.returns = r.brain.Returns;
                    r.car.gameObject.SetActive(false);
                }
            }
            Vehicle.MakeGhosts(new Vehicle[0], false);
        }

        private static CarSpec Strong(CarInfo info, bool dirt)
        {
            CarSetup setup = info.Presets[dirt ? 5 : 3].Copy("Прокачка");
            return setup.With("power", 99999f).With("mass", 0f).Build(info.Stock);
        }

        // Лучший водитель стартует последним и приезжает первым, но впритык; тот, кто едет чуть хуже, проигрывает.
        // Заводские машины и сильно прокачанные. Соперник стоит на решётке впереди и готовится так же, как в игре.
        [Test, Timeout(900000)]
        public void RaceIsHardButBeatable([ValueSource(nameof(Places))] string place, [Values(true, false)] bool sharp)
        {
            Stage(place, out Course course, out TrackPath path, out RacingLine line, out SimulationMode before);
            var riders = new List<Rider>();
            var pairs = new List<(Rider ace, Rider rival)>();
            foreach (string id in new[] { "vaz2107", "s15", "r35", "gt3", "f40", "s1", "chiron" })
                foreach (bool strong in new[] { false, true })
                {
                    CarInfo info = CarLibrary.Find(id);
                    CarSpec spec = strong ? Strong(info, course.Dirt) : info.Presets[course.Dirt ? 5 : 0].Build(info.Stock);
                    float own = line.LapEstimate(spec, GameSession.GripBoost, RacingLine.Usual) * RaceControl.CircuitPace[3];
                    CarSpec match = RaceControl.MatchPace(line, info, own, course.Dirt, GameSession.GripBoost);
                    string name = id + (strong ? "+" : "");
                    Rider ace = Bring(path, course, line, name, spec, sharp ? 1.09f : 0.985f, true, sharp, 27.5f);
                    Rider rival = Bring(path, course, line, name + " соперник", match, sharp ? RaceControl.Skills[3] : 0.985f, false, sharp);
                    rival.ahead = rival.from - ace.from;
                    rival.pace = new PaceKeeper(line, ace.car, id, 1, -ace.from, 3, sharp, place == "rally");
                    rival.back = -ace.from;
                    riders.Add(ace);
                    riders.Add(rival);
                    pairs.Add((ace, rival));
                }
            Ride(riders, 260f);
            Physics.simulationMode = before;
            var margins = new List<float>();
            var said = new System.Text.StringBuilder();
            foreach ((Rider ace, Rider rival) in pairs)
            {
                bool clean = ace.time > 0f && rival.time > 0f && ace.returns == 0 && rival.returns == 0;
                float margin = rival.time / ace.time - 1f;
                if (clean) margins.Add(margin);
                said.Append($" {ace.name}:{ace.time:0.0}/{rival.time:0.0}={margin:+0.0%;-0.0%}{(clean ? "" : $"!{ace.returns}/{rival.brain.Returns} путь {ace.laps.Progress:0}/{rival.laps.Progress:0} круг {rival.laps.Lap}")}");
            }
            Debug.Log($"[INFO] профи {place} {(sharp ? "аркада" : "реализм")}: запас лучшего {margins.Average():0.0%}, от {margins.Min():0.0%} до {margins.Max():0.0%};{said}");
            Assert.GreaterOrEqual(margins.Count, pairs.Count - 4, "Почти все доезжают без возвратов");
            Assert.Greater(margins.Min(), -0.04f, "Выиграть можно на любой машине");
            Assert.LessOrEqual(margins.Count(m => m < -0.008f), 2, "Лучший водитель проигрывает разве что на паре машин");
            Assert.That(margins.Average(), Is.InRange(0.005f, 0.045f), "Но очень тяжело: чуть хуже лучшего — уже проигрыш");
        }

        // Где за обочиной обрыв, там отбойник: без него машина в реализме уезжала с перевала вниз по склону.
        [Test]
        public void EveryCliffHasRail()
        {
            Stage("pass", out Course course, out TrackPath path, out RacingLine line, out SimulationMode before);
            Physics.SyncTransforms();
            var open = new List<string>();
            for (int i = 0; i < path.points.Length; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 way = path.Side(i) * side, from = path.Point(i) + Vector3.up * 0.7f;
                    float half = path.width * 0.5f;
                    if (Physics.Raycast(from, way, half + 7f)) continue;
                    Vector3 edge = path.Point(i) + way * (half + 7f);
                    float drop = Physics.Raycast(edge + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 60f) ? path.Point(i).y - hit.point.y : 60f;
                    if (drop > 2f) open.Add($"{i * path.spacing:0} {(side < 0f ? "слева" : "справа")} {path.Point(i)} вниз {drop:0.0}");
                }
            Physics.simulationMode = before;
            Debug.Log($"[INFO] обрывы без отбойника: {open.Count} из {path.points.Length * 2}: {string.Join("; ", open.Where((o, i) => i % 3 == 0).Take(60))}");
            Assert.LessOrEqual(open.Count, 0);
        }

        // Твёрдое вплотную к дороге: дерево или камень у самой обочины останавливает машину намертво.
        [Test]
        public void NothingHardAtRoadside([Values("country", "pass", "forest", "rally", "track")] string place)
        {
            Stage(place, out Course course, out TrackPath path, out RacingLine line, out SimulationMode before);
            Physics.SyncTransforms();
            var close = new SortedDictionary<string, string>();
            for (int i = 0; i < path.points.Length; i++)
                foreach (Collider c in Physics.OverlapSphere(path.Point(i) + Vector3.up * 1.2f, path.width * 0.5f + 1.2f))
                {
                    if (c is TerrainCollider || c.isTrigger || c is MeshCollider && (c.name.EndsWith("Road") || c.name.EndsWith("Verge") || c.name.EndsWith("Kerbs") || c.name == "Streets")) continue;
                    if (c.bounds.min.y > path.Point(i).y + 3.5f) continue;      // арка над дорогой: машина проходит под ней
                    string key = $"{c.transform.parent?.name}/{c.name} {c.GetType().Name} {c.bounds.center}";
                    if (!close.ContainsKey(key)) close[key] = $"путь {i * path.spacing:0}, точка {path.Point(i)}, поперёк {path.Across(c.bounds.center, i):0.0} из {path.width * 0.5f:0.0}, размер {c.bounds.size}";
                }
            Physics.simulationMode = before;
            Debug.Log($"[INFO] у дороги {place}: {close.Count}");
            foreach (var one in close.Take(60)) Debug.Log($"[INFO] рядом {one.Key}: {one.Value}");
            Assert.IsEmpty(close.Keys.Where(k => !k.Contains(" Start/")), "Рядом с дорогой стоит твёрдое");
        }

        // Насколько расчётный идеальный круг совпадает с настоящим: по этим числам выставлены поправки в PaceKeeper.
        [Test, Explicit, Timeout(900000)]
        public void MeasurePerfectLaps([ValueSource(nameof(Places))] string place, [Values(true, false)] bool sharp)
        {
            Stage(place, out Course course, out TrackPath path, out RacingLine line, out SimulationMode before);
            var riders = new List<Rider>();
            foreach (CarInfo info in CarLibrary.All)
                foreach (int preset in course.Dirt ? new[] { 5 } : new[] { 0, 4 })
                    riders.Add(Bring(path, course, line, $"{info.id}/{preset}", info.Presets[preset].Build(info.Stock), sharp ? 1.09f : 0.985f, true, sharp));
            Ride(riders, 260f);
            Physics.simulationMode = before;
            var ratios = new List<float>();
            var said = new System.Text.StringBuilder();
            float[] times = new float[line.Count + 1], speeds = new float[line.Count + 1];
            foreach (Rider r in riders)
            {
                line.Perfect(r.car.Spec, GameSession.GripBoost, sharp ? Vehicle.ArcadeSideGrip : GameSession.GripBoost, sharp ? 1.03f : 0.985f, path.NearestIndex(course.StartLine), true, times, speeds);
                float ratio = r.time / times[line.Count];
                if (r.time > 0f && r.returns == 0) ratios.Add(ratio);
                said.Append($" {r.name}:{r.time:0.0}/{times[line.Count]:0.0}={ratio:0.000}{(r.returns > 0 ? "!" + r.returns : "")}");
            }
            Debug.Log($"[INFO] идеал {place} {(sharp ? "аркада" : "реализм")}: среднее {ratios.Average():0.000}, от {ratios.Min():0.000} до {ratios.Max():0.000};{said}");
        }
    }
}
