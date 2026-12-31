using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ApexRacing
{
    public enum RaceKind { None, Drag, Trial, Circuit, Drift }

    // Условия заезда. Запоминаются между запусками.
    public class RaceChoice
    {
        public readonly string id, title;
        public readonly string[] names;
        private int value;

        public RaceChoice(string id, string title, int standard, params string[] names)
        {
            this.id = id;
            this.title = title;
            this.names = names;
            value = Mathf.Clamp(DemoRun.Active ? standard : PlayerPrefs.GetInt("race-" + id, standard), 0, names.Length - 1);
        }

        public int Value
        {
            get => value;
            set
            {
                this.value = Mathf.Clamp(value, 0, names.Length - 1);
                if (!DemoRun.Active) PlayerPrefs.SetInt("race-" + id, this.value);
            }
        }
    }

    // Запускает заезды, расставляет соперников и двигает правила вместе с физикой.
    public class RaceControl : MonoBehaviour
    {
        public GameSession session;
        public Vehicle[] rivals;
        public DragTree tree;
        public GameObject[] dragFinishes;           // арки «Финиш», по одной на дистанцию
        public GhostCar ghost;
        public Vector3 startLine;                   // драг-полоса, линия старта

        public RaceKind Kind { get; private set; }
        public DragRace Drag { get; private set; }
        public TimeTrial Trial { get; private set; }
        public CircuitRace Circuit { get; private set; }
        public DriftContest Contest { get; private set; }
        public RacingLine Line { get; private set; }
        public bool ShowResults { get; private set; }
        public event Action Changed;                 // начался, перезапустился или закончился заезд

        public RaceChoice Place { get; private set; }
        public RaceChoice Road { get; private set; }             // трасса для обычной гонки: ралли выбирают отдельным пунктом меню
        public RaceChoice RallyFormat { get; private set; }      // гонка или на время
        private Course[] roads;
        public RaceChoice RivalCount { get; private set; }
        public RaceChoice Laps { get; private set; }
        public RaceChoice Level { get; private set; }            // сложность: её выбирают перед каждым заездом
        public RaceChoice DriftMode { get; private set; }        // соревнование или тренировка
        public RaceChoice DragLength { get; private set; }       // четверть, половина или целая миля
        public RaceChoice Runs { get; private set; }             // сколько заездов в соревновании
        public RaceChoice FreePlace { get; private set; }        // куда ехать без заезда
        public static readonly Area[] FreeAreas = { Area.City, Area.Country, Area.Pass, Area.Forest, Area.Rally, Area.Ground };

        private static readonly int[] LapCounts = { 1, 2, 3, 5, 10 };
        // Насколько смело соперники проходят повороты. В аркаде они едут на управлении игрока: 0,8 — обычный игрок, 1 — сильный.
        public static readonly float[] Skills = { 0.7f, 0.82f, 0.93f, 1.03f };
        private static readonly float[] RealSkills = { 0.76f, 0.86f, 0.94f, 0.985f };
        // Во сколько раз круг соперника длиннее круга игрока по расчёту машин: на высоких сложностях и машины у них сильнее.
        public static readonly float[] CircuitPace = { 1.03f, 1f, 0.98f, 0.96f };
        // Насколько соперники злые: на лёгкой уступают дорогу, на «Профи» перекрывают её и толкаются.
        public static readonly float[] Tempers = { 0f, 0.3f, 0.7f, 1f };
        private static readonly string[] Names = { "Кенджи", "Рин", "Макс", "Лена", "Тору" };
        private static readonly int[] Numbers = { 7, 23, 44, 61, 88 };          // у каждого гонщика свой номер
        public int NumberOf(CircuitRace.Racer racer) => NumberOf(racer.name, racer.car);
        public int NumberOf(string name, Vehicle car) => Lent && car != session.car ? Numbers[Array.IndexOf(rivals, car)]
            : car == session.car || Order != null ? InfoOf(car).number : Numbers[Array.IndexOf(Names, name)];
        private bool Lent => Order != null && Order.story.loan != null;      // все едут на одинаковых
        private static readonly Color[] Paints =
        {
            new Color(0.78f, 0.78f, 0.78f), new Color(0.62f, 0.02f, 0.02f), new Color(0.85f, 0.58f, 0.02f), new Color(0.03f, 0.3f, 0.08f), new Color(0.09f, 0.09f, 0.1f)
        };
        // На чём соперники ездят по кругу. Драг и дрифт для этого не годятся.
        private static readonly int[] CircuitPresets = { 0, 4, 3 };
        private static readonly int[] RallyPresets = { 5 };

        private void Awake()
        {
            Place = new RaceChoice("place", "Трасса", 0, session.courses.Select(c => c.title).ToArray());
            roads = session.courses.Where(c => !c.Dirt).ToArray();
            Road = new RaceChoice("road", "Трасса", Mathf.Max(0, Array.IndexOf(roads, session.courses[Place.Value])), roads.Select(c => c.title).ToArray());
            RallyFormat = new RaceChoice("rally-format", "Заезд", 0, "Гонка", "На время");
            RivalCount = new RaceChoice("rivals", "Соперники", 2, Enumerable.Range(1, rivals.Length).Select(i => i.ToString()).ToArray());
            Laps = new RaceChoice("laps", "Круги", 1, LapCounts.Select(l => l.ToString()).ToArray());
            Level = new RaceChoice("level", "Сложность", PlayerPrefs.GetInt("option-level", 1), "Лёгкая", "Средняя", "Сложная", "Профи");
            DriftMode = new RaceChoice("drift-mode", "Формат", 0, "Соревнование", "Тренировка");
            DragLength = new RaceChoice("drag-length", "Дистанция", 0, DragRace.LengthNames);
            Runs = new RaceChoice("runs", "Заезды", 1, "1", "2", "3");
            FreePlace = new RaceChoice("free", "Куда", 0, FreeAreas.Select(a => session.CourseIn(a).title).ToArray());
            foreach (Vehicle rival in rivals) rival.gameObject.SetActive(false);
            tree.gameObject.SetActive(false);
            ghost.gameObject.SetActive(false);
        }

        // --- Трасса ---

        public Course RoadCourse => roads[Road.Value];
        public void UseRoad() => Place.Value = Array.IndexOf(session.courses, roads[Road.Value]);
        public void UseRally() => Place.Value = Array.FindIndex(session.courses, c => c.Dirt);

        // Заезд сюжета: условия заданы им, а не строками меню.
        public RaceOrder Order { get; private set; }
        public int LevelNow => Order != null ? StoryMode.Level : Level.Value;

        public void StartOrder(RaceOrder order)
        {
            Order = order;
            dragInfo = null;
            Restart(order.kind);
        }

        public Course Course => Order?.course ?? session.courses[Place.Value];
        public bool InCity => Course.InCity;
        public bool InRally => Course.Dirt;
        public TrackPath Path => Kind == RaceKind.Drift ? session.driftCourse.Path : Kind == RaceKind.Drag ? session.dragway : Course.path;
        public Vector3 CircuitStart => Course.StartLine;
        public string RecordName => RecordOf(Course);
        public string RecordOf(Course course) => session.CarId + "-" + course.id + (GameOptions.Arcade ? "-arcade" : "");
        private readonly Dictionary<TrackPath, RacingLine> lines = new Dictionary<TrackPath, RacingLine>();

        public RacingLine LineOf(TrackPath path)
        {
            if (!lines.TryGetValue(path, out RacingLine line)) lines[path] = line = new RacingLine(path);
            return line;
        }

        // --- Запуск ---

        // Соперник в драге: во сколько раз дольше он едет, чем машина игрока в идеальном заезде, его реакция и сколько газа даёт на старте.
        public static readonly float[] DragPace = { 1.06f, 1.025f, 1.008f, 1.001f };
        public static readonly Vector2[] DragReaction = { new Vector2(0.45f, 0.75f), new Vector2(0.3f, 0.45f), new Vector2(0.2f, 0.28f), new Vector2(0.13f, 0.17f) };
        public static readonly float[] DragLaunch = { 0.7f, 0.85f, 1f, 1f };
        public const float ProfiReaction = 0.15f;     // с: на «Профи» реакция пальцев быстрее этой — победа, медленнее — поражение

        // Фальстарт: старт повторяют. Второй подряд и дальше — ещё и штраф ко времени.
        private const float FoulPause = 2f, FoulPenalty = 0.5f;
        private int fouls, rivalFouls;

        // Соперник тоже иногда не выдерживает и срывается раньше зелёного. Проверкам без игрока это мешает, там ноль.
        public float JumpChance { get; set; } = DemoRun.Active ? 0f : 0.08f;
        private float foulTime;

        public void StartDrag() => StartDrag(false);

        // keep — заезд бросили на полпути и начали снова: соперник тот же, подбирать его второй раз незачем.
        private void StartDrag(bool afterFoul, bool keep = false)
        {
            bool rivalJumped = afterFoul && Drag.Rival.foul;             // кто сорвал прошлый старт
            Prepare(RaceKind.Drag);
            GameObject lens = session.chaseCamera.gameObject;
            if (!lens.TryGetComponent(out DragCamera _)) lens.AddComponent<DragCamera>().session = session;
            WatchFinish();
            int length = Order != null ? Order.story.length : DragLength.Value;
            for (int i = 0; i < dragFinishes.Length; i++) dragFinishes[i].SetActive(i == length);
            fouls = !afterFoul ? 0 : rivalJumped ? fouls : fouls + 1;
            rivalFouls = !afterFoul ? 0 : rivalJumped ? rivalFouls + 1 : rivalFouls;
            foulTime = 0f;
            int level = LevelNow;
            if (Order != null)
            {
                dragInfo = Order.cars[0];
                dragSpec = StoryDragCar(dragInfo, Order.mark, Order.story);
            }
            else if (!afterFoul && !(keep && PickKey(level, length) == pickedFor) || dragInfo == null) PickDragRival(level, length);
            CarInfo info = dragInfo;
            CarSpec spec = dragSpec;
            Vehicle rival = Bring(0, info, spec);
            string name = $"{(Order != null ? Order.names[0] : Names[level])}, {info.title}";
            RivalPower = Mathf.RoundToInt(spec.engine.PeakPower(out _));
            RivalTuned = RivalPower > info.Stock.engine.PeakPower(out _) * 1.08f;
            rival.Assists.launchControl = level > 0;
            OwnLaunch = session.car.Assists.launchControl;
            HoldLaunch();
            // Соперник тоже трогается только после зелёного. Разницу в том, чья машина быстрее сдвигается с места, гасим:
            // в реакции решают пальцы, а машины соперничают на самой прямой.
            float release = Order == null ? Release(UnityEngine.Random.Range(DragReaction[level].x, DragReaction[level].y), ownStart, dragRun.start)
                : StoryDragRelease(StoryBench, session.car.Spec, spec, Order.story, UnityEngine.Random.Range(-0.03f, 0.03f));
            if (UnityEngine.Random.value < JumpChance) release = -UnityEngine.Random.Range(0.6f, 1f);     // тормоз отпущен на жёлтых
            Drag = new DragRace(tree, session.car, rival, name, startLine, Vector3.forward,
                UnityEngine.Random.Range(2.6f, 4.4f), release, Order == null ? DragLaunch[level] : 1f, Order == null, length, session.dragway.points[session.dragway.points.Length - 1].z - startLine.z - DragRace.Lengths[length] - 20f);       // в сюжете случай победителя не решает
            if (Order == null && level == 3) Drag.Neck = ProfiReaction + ownStart;     // на табло в реакции есть и то, за сколько трогается машина
            Drag.Player.penalty = Mathf.Max(0, fouls - 1) * FoulPenalty;
            Drag.Rival.penalty = Mathf.Max(0, rivalFouls - 1) * FoulPenalty;
            Drag.Finished += () => Finish(Drag.PlayerWon ? 1 : 2);
            Drag.Flew += runner => { if (runner == Drag.Player) session.driver.HandsOff = true; };
            // Рулить нельзя, и задеть друг друга машины не могут.
            session.driver.NoSteer = true;
            Vehicle.MakeGhosts(new[] { rival, session.car }, true);
            Ready();
        }

        // Машина соперника сюжета в драге и когда он отпускает тормоз. Этим же пользуются проверки, которые проезжают заезд без экрана.
        public static CarSpec StoryDragCar(CarInfo info, CarSpec mark, StoryEvent one)
        {
            float distance = DragRace.Lengths[one.length];
            return DragEstimate.Match(info, DragEstimate.Time(mark, GameSession.GripBoost, distance) * (1f + one.Lag), GameSession.GripBoost, distance);
        }

        public static float StoryDragRelease(DragBench bench, CarSpec mine, CarSpec rival, StoryEvent one, float jitter) =>
            Release(one.start + jitter, bench.Player(mine, one.length, GameSession.GripBoost, GameOptions.Arcade, KeyboardDriver.AssistsFor(mine)).start,
                bench.Rival(rival, one.length, GameSession.GripBoost).start);

        // press — реакция соперника после зелёного; own и his — за сколько машины игрока и соперника трогаются до метки (замерено стендом).
        public static float Release(float press, float own, float his) => Mathf.Max(0.02f, press + own - his);

        // Кто приедет, заранее не известно: каждый раз другая машина, а силы подогнаны под твою.
        public CarInfo ForcedRival { get; set; }           // проверкам нужна определённая
        public int RivalPower { get; private set; }       // л.с.
        public bool RivalTuned { get; private set; }       // мощнее заводской
        private CarInfo dragInfo;
        private CarSpec dragSpec;

        // Подбор может остановиться посреди прогона. У сюжета своя полоса и свои машины.
        private DragBench bench, storyBench;
        private static DragBench NewBench(string name) => new DragBench(SceneManager.CreateScene(name, new CreateSceneParameters(LocalPhysicsMode.Physics3D)));
        public DragBench Bench => bench ??= NewBench("Drag bench");
        public DragBench StoryBench => storyBench ??= NewBench("Story drag bench");
        private DragBench.Run dragRun;                     // как соперник едет на деле
        private float ownStart;                            // с: за сколько машина игрока сдвигается с места

        // Подбор соперника — это несколько полных заездов в расчёте, секунда-две. Поэтому начинаем его заранее, пока открыто меню или идут итоги.
        private DragBench.Fit nextRival;
        private IEnumerator picking;
        private string pickingFor, pickedFor;
        public bool DragReady => picking == null && nextRival != null;

        private string PickKey(int level, int length) =>
            $"{level} {length} {GameOptions.Arcade} {dragInfo?.id} {ForcedRival?.id} {JsonUtility.ToJson(session.car.Spec)} {session.car.Assists.Choice}";

        // Каждый кадр понемногу, не дольше стольких миллисекунд.
        public void WarmDrag(float milliseconds)
        {
            int level = LevelNow, length = DragLength.Value;
            string key = PickKey(level, length);
            if (key != pickingFor) (pickingFor, picking, nextRival) = (key, Pick(level, length), null);
            if (picking == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (watch.Elapsed.TotalMilliseconds < milliseconds)
                if (!picking.MoveNext()) { picking = null; break; }
        }

        private void PickDragRival(int level, int length)
        {
            string key = PickKey(level, length);
            if (key != pickingFor) (picking, nextRival) = (Pick(level, length), null);
            if (picking != null) DragBench.Rush(picking);
            (dragInfo, dragSpec, dragRun) = (nextRival.info, nextRival.spec, nextRival.real);
            (pickingFor, picking, nextRival) = (null, null, null);
            pickedFor = PickKey(level, length);
        }

        private IEnumerator Pick(int level, int length)
        {
            _ = Bench;
            // Время идеального заезда на машине игрока. Считается один раз на каждую настройку.
            CarSpec mine = session.car.Spec;
            bool arcade = GameOptions.Arcade;
            for (IEnumerator ride = bench.PlayerSteps(mine, length, GameSession.GripBoost, arcade, session.car.Assists); ride.MoveNext();) yield return null;
            DragBench.Run own = bench.Player(mine, length, GameSession.GripBoost, arcade, session.car.Assists);
            ownStart = own.start;
            float target = own.time * DragPace[level];
            CarInfo last = dragInfo;
            var fit = new DragBench.Fit();
            for (int i = 0; i < 3; i++)
            {
                last = ChooseDragCar(target * 1.045f, DragRace.Lengths[length], last);
                for (IEnumerator match = bench.MatchSteps(last, target, length, GameSession.GripBoost, DragLaunch[level], fit); match.MoveNext();) yield return null;
                if (Mathf.Abs(fit.real.time - target) < 0.06f) break;      // не вышло подогнать — пробуем другую машину
            }
            nextRival = fit;
        }

        private CarInfo ChooseDragCar(float target, float distance, CarInfo last)
        {
            var order = CarLibrary.All.Where(c => c != session.Info && c != last).OrderBy(_ => UnityEngine.Random.value).ToList();
            if (ForcedRival != null) order = new List<CarInfo> { ForcedRival };
            float closest = float.MaxValue;
            CarInfo best = null;
            foreach (CarInfo info in order)
            {
                CarSpec spec = DragEstimate.Match(info, target, GameSession.GripBoost, distance);
                float off = Mathf.Abs(DragEstimate.Time(spec, GameSession.GripBoost, distance) - target);
                if (off >= closest) continue;
                closest = off;
                best = info;
                if (off < 0.06f) break;                   // догнать гиперкар может не каждая, даже после тюнинга: берём первую, которой это по силам
            }
            return best;
        }

        public void StartTrial()
        {
            Prepare(RaceKind.Trial);
            // Выезжаем заранее: линию машина пересекает уже на скорости.
            session.PlaceForRace(Path, Path.NearestIndex(CircuitStart) - 45);
            Trial = new TimeTrial(Path, CircuitStart, session.car, ghost, RecordName, () => session.DisplayName(session.Setup));
            ghost.CopyShape(session.car.GetComponent<CarVisual>());
            string place = Course.id;
            Trial.LapDone += (time, best) => { if (best) RecordBook.Submit(RecordBook.Lap, place, session.CarId, session.DisplayName(session.Setup), time); };
            Ready();
        }

        public static void PrepareCircuitRival(CarSpec spec, CarSpec mark)
        {
            // Запас для обгонов и форы. Темп ограничен графиком заезда.
            float grip = Vehicle.CorneringGrip(mark, 30f) / Vehicle.CorneringGrip(spec, 30f);
            foreach (TireSpec tire in new[] { spec.front.tire, spec.rear.tire })
            {
                tire.gripLat *= Mathf.Max(1f, grip) * 1.10f;
                tire.gripLong *= 1.10f;
            }
            spec.engine.powerScale *= Mathf.Max(1.12f, 1.12f * mark.engine.PeakPower(out _) * spec.body.mass
                / (spec.engine.PeakPower(out _) * mark.body.mass));
        }

        public void StartCircuit()
        {
            Prepare(RaceKind.Circuit);
            Line = LineOf(Path);
            int count = Order?.cars.Length ?? RivalCount.Value + 1;
            // Соперник сюжета сравнивается не с игроком, а с меркой: прокачка даёт настоящее преимущество.
            float own = Order != null ? Line.LapEstimate(Order.mark, GameSession.GripBoost, RacingLine.Usual) : Line.LapEstimate(session.car) * CircuitPace[LevelNow];
            var cars = new List<Vehicle>();
            // Гиперкары гоняются с гиперкарами.
            CarInfo[] rank = System.Array.FindAll(CarLibrary.All, c => c.hyper == session.Info.hyper);
            for (int i = 0; i < count; i++)
            {
                // Первый соперник на такой же машине, дальше по очереди остальные.
                CarInfo info = Order?.cars[i] ?? rank[(System.Array.IndexOf(rank, CarLibrary.Find(session.Info.id)) + i) % rank.Length];
                CarSpec spec = MatchPace(Line, info, own, InRally, GameSession.GripBoost);
                if (Order != null && !Order.story.side) PrepareCircuitRival(spec, Order.mark);
                cars.Add(Bring(i, info, spec));
            }

            bool sharp = GameOptions.Arcade && (Order == null || Order.story.sharp);
            float skill = Order == null ? (sharp ? Skills : RealSkills)[Level.Value] : (sharp ? Skills[1] : StoryMode.Skill) * Order.hand;
            if (Order != null && !Order.story.side) skill = StoryPlayer.Skill;
            Circuit = new CircuitRace(Path, Line, CircuitStart, session.car, cars, Order?.names ?? Names, Order?.laps ?? LapCounts[Laps.Value], skill, Order?.temper ?? Tempers[LevelNow], sharp, GameOptions.Ghosts);
            if (Order != null)
            {
                Circuit.Knockout = Order.story.knockout;
                Circuit.Delay = Order.story.delay;
                foreach (CircuitRace.Racer racer in Circuit.racers)
                    if (!racer.IsPlayer && racer.order > 0 && Order.story.leaves.Length >= racer.order) racer.leaveAt = Order.story.LeaveAt(racer.order - 1);
            }
            Circuit.Dropped += racer => { if (!racer.IsPlayer) StartCoroutine(Fade(racer.car)); };
            if (Order == null) Circuit.Keep(Line, session.Info.id, LevelNow, sharp, Course.id == "rally");
            else if (!Order.story.side && !Order.story.timed)
                Circuit.Keep(Line, Order.story.mark, 3, sharp, Course.id == "rally", Order);
            UseGhosts();
            WatchFinish();
            session.driver.Held = true;
            Circuit.Tick += tick => { if (tick == 0) session.driver.Held = false; };
            Circuit.Finished += () => Finish(Circuit.Player.place);
            Ready();
        }

        // Выбывшая машина становится прозрачной, никого не задевает и через пару секунд пропадает.
        private readonly List<Collider> loose = new List<Collider>();
        private IEnumerator Fade(Vehicle car)
        {
            foreach (Collider part in car.GetComponentsInChildren<Collider>())
            {
                if (!part.enabled) continue;
                part.enabled = false;
                loose.Add(part);
            }
            car.GetComponent<CarVisual>().ShowGhost(ghost.material);
            CircuitRace race = Circuit;
            yield return new WaitForSeconds(2.5f);
            if (Circuit != race) yield break;
            car.GetComponent<CarVisual>().ShowGhost(null);
            car.gameObject.SetActive(false);
        }

        // На чём соперники дрифтуют: лёгкие машины с задним приводом.
        public static readonly string[] DriftCars = { "s15", "ae86", "supra", "rx7", "m5e34", "vaz2107" };

        public void StartDrift()
        {
            Prepare(RaceKind.Drift);
            int count = Order?.cars.Length ?? RivalCount.Value + 1;
            var cars = new List<Vehicle>();
            CarInfo[] order = Order?.cars ?? DriftCars.Select(id => CarLibrary.Find(id)).OrderBy(_ => UnityEngine.Random.value).ToArray();
            for (int i = 0; i < count; i++) cars.Add(Bring(i, order[i % order.Length], order[i % order.Length].Presets[2].Build(order[i % order.Length].Stock)));
            Contest = new DriftContest(session.driftCourse, session.car, cars, Order?.names ?? Names, Order?.runs ?? Runs.Value + 1, Order?.skill ?? Level.Value, Order?.story);
            // Светофор стоит у линии старта, сигнал один на всех.
            TrackPath path = session.driftCourse.Path;
            treeHome ??= new Pose(tree.transform.position, tree.transform.rotation);
            tree.transform.SetPositionAndRotation(path.Point(0) - path.Side(0) * (path.width * 0.5f + 0.9f), Quaternion.LookRotation(path.Direction(0), Vector3.up));
            tree.gameObject.SetActive(true);
            ShowTurn(DragTree.Red);
            Contest.Lamp += ShowTurn;
            session.driver.Held = true;
            Contest.Tick += tick => { if (tick == 0) session.driver.Held = false; };
            Contest.Finished += () => Finish(Contest.Player.place);
            Ready();
        }

        private Pose? treeHome;                  // место светофора на драг-полосе

        private void ShowTurn(int lamp)
        {
            tree.Clear();
            for (int lane = 0; lane < 2; lane++)
                if (lamp > DragTree.Amber3) tree.Set(lane, lamp, true);
                else for (int bulb = DragTree.Amber1; bulb <= lamp; bulb++) tree.Set(lane, bulb, true);
        }

        private PhotoFinish photo;

        private void WatchFinish()
        {
            if (!session.chaseCamera.TryGetComponent(out photo)) photo = session.chaseCamera.gameObject.AddComponent<PhotoFinish>();
            photo.session = session;
        }

        // Режим призраков в настройках: столкновений в заезде нет. В дрифте соперники проезжают насквозь всегда.
        private void UseGhosts()
        {
            if (GameOptions.Ghosts) Vehicle.MakeGhosts(rivals.Where(r => r.gameObject.activeSelf).Append(session.car).ToArray(), true);
        }

        // Ближайший по темпу конфиг и мощность, с которой круг у соперника такой же, как у игрока.
        public static CarSpec MatchPace(RacingLine line, CarInfo info, float own, bool dirt, float boost)
        {
            CarSetup best = null;
            float closest = float.MaxValue, off = 0f;
            foreach (int preset in dirt ? RallyPresets : CircuitPresets)
            {
                float difference = line.LapEstimate(info.Presets[preset].Build(info.Stock), boost, RacingLine.Usual) - own;
                if (Mathf.Abs(difference) >= closest) continue;
                closest = Mathf.Abs(off = difference);
                best = info.Presets[preset];
            }
            CarSetup setup = best.Copy(best.name);
            float power = TuningCatalog.Find("power").get(setup.Build(info.Stock));
            for (int i = 0; i < 5 && Mathf.Abs(off) > 0.25f; i++)
            {
                power = Mathf.Clamp(power * (1f + Mathf.Clamp(off * 0.045f, -0.25f, 0.25f)), 70f, 200f);
                off = line.LapEstimate(setup.With("power", power).Build(info.Stock), boost, RacingLine.Usual) - own;
            }
            return setup.Build(info.Stock);
        }

        // На драге launch control включён всегда: без него на клавиатуре не постоять на старте с газом. Свою настройку игрока помним.
        public bool? OwnLaunch { get; private set; }

        // В настройке launch control переключили: теперь это и есть выбор игрока.
        public float NextPenalty => (Drag != null && Drag.Rival.foul ? rivalFouls : fouls) * FoulPenalty;   // чем кончится фальстарт, который случился сейчас

        public void RememberLaunch(bool on)
        {
            if (Kind == RaceKind.Drag) OwnLaunch = on;
        }

        public void HoldLaunch()
        {
            if (Kind == RaceKind.Drag) session.car.Assists.launchControl = true;
        }

        public void Restart() => Restart(Kind);

        private void Restart(RaceKind kind)
        {
            if (kind == RaceKind.Drag) StartDrag(false, Drag != null && !Drag.Player.Finished);
            else if (kind == RaceKind.Trial) StartTrial();
            else if (kind == RaceKind.Circuit) StartCircuit();
            else if (kind == RaceKind.Drift) StartDrift();
        }

        // Сначала сюжет записывает итог, потом его показывают.
        private void Finish(int place)
        {
            if (Order != null) session.story.Finished(place);
            else if (Drag != null && Drag.Player.Finished && !Drag.Player.foul)
                RecordBook.Submit(RecordBook.Drag, DragRace.LengthIds[Drag.length], session.CarId, session.DisplayName(session.Setup), Drag.Player.splits[DragRace.Splits - 1]);
            ShowResults = true;
            RideOn();
        }

        // --- После финиша ---

        public bool RidingOn { get; private set; }
        private RivalDriver chauffeur;

        // Дальше машина игрока едет сама и на всё, что может: интересно посмотреть. Руль вернётся со следующим заездом или в меню.
        private void RideOn()
        {
            if (RidingOn || Kind == RaceKind.None) return;
            RidingOn = true;
            session.driver.HandsOff = true;
            if (Drag != null) return;                 // на полосе машину ведёт сам драг, см. DragRace
            TrackPath road = Path;
            var all = rivals.Where(r => r.gameObject.activeSelf).Append(session.car).ToArray();
            if (chauffeur == null && !session.car.TryGetComponent(out chauffeur)) chauffeur = session.car.gameObject.AddComponent<RivalDriver>();
            Race(chauffeur, road, all);
        }

        private void Race(RivalDriver pilot, TrackPath road, Vehicle[] all)
        {
            Vehicle car = pilot.GetComponent<Vehicle>();
            pilot.others = all;
            pilot.Begin(LineOf(road), (GameOptions.Arcade ? Skills : RealSkills)[3], road.Across(car.transform.position, road.NearestIndex(car.transform.position)), GameOptions.Arcade);
            pilot.Go = true;
        }

        private void TakeWheel()
        {
            if (!RidingOn) return;
            RidingOn = false;
            if (chauffeur != null) chauffeur.enabled = false;
            session.driver.HandsOff = false;
        }

        public void Stop()
        {
            if (Kind == RaceKind.None) return;
            Clear();
            Order = null;
            session.drift.enabled = true;
            Changed?.Invoke();
            session.story.Leave();
        }

        // Игрок вернул машину на трассу клавишей.
        public void PlayerMoved()
        {
            Trial?.laps.Moved(session.car.transform.position);
            Circuit?.Player.laps.Moved(session.car.transform.position);
        }

        private void Prepare(RaceKind kind)
        {
            Clear();
            Kind = kind;
            session.driftHud.Hush();
            foreach (Course course in session.courses) if (course.barriers != null) course.barriers.SetActive(course == Course && kind != RaceKind.Drag && kind != RaceKind.Drift);
            LooseProp.PutAllBack();
            session.drift.ResetRun(true);
            session.drift.enabled = false;
        }

        private void Clear()
        {
            TakeWheel();
            if (Vehicle.GhostRace) Vehicle.MakeGhosts(rivals.Append(session.car).ToArray(), false);
            Kind = RaceKind.None;
            foreach (Collider part in loose) if (part != null) part.enabled = true;
            loose.Clear();
            Drag = null;
            Trial = null;
            Circuit = null;
            Contest?.Leave();
            Contest = null;
            ShowResults = false;
            if (photo != null) photo.Clear();
            session.driver.Held = session.driver.NoSteer = false;
            session.driver.HandsOff = false;
            session.car.slipstream = 0f;
            foreach (Course course in session.courses) if (course.barriers != null) course.barriers.SetActive(false);
            if (OwnLaunch.HasValue) session.car.Assists.launchControl = OwnLaunch.Value;
            OwnLaunch = null;
            if (treeHome.HasValue) tree.transform.SetPositionAndRotation(treeHome.Value.position, treeHome.Value.rotation);
            tree.gameObject.SetActive(false);
            foreach (GameObject finish in dragFinishes) finish.SetActive(false);
            ghost.Hide();
            foreach (Vehicle rival in rivals)
            {
                rival.GetComponent<CarVisual>().ShowGhost(null);
                rival.gameObject.SetActive(false);
            }
        }

        private void Ready()
        {
            session.car.FreshTires();
            foreach (Vehicle rival in rivals) if (rival.gameObject.activeSelf) rival.FreshTires();
            session.AfterPlacing();
            Changed?.Invoke();
        }

        private readonly CarInfo[] rivalInfos = new CarInfo[5];
        private readonly CarLook[] rivalLooks = new CarLook[5];
        public CarLook LookOf(Vehicle car) => rivalLooks[Array.IndexOf(rivals, car)] ?? new CarLook();

        // Соперник из сохранённого повтора.
        public void ShowSaved(int index, CarInfo info, CarLook look)
        {
            Vehicle rival = Bring(index, info, info.Stock);
            rival.GetComponent<CarVisual>().Apply(look);
            rivalLooks[index] = look;
        }

        // Декорации заезда, в котором был записан повтор.
        public void ShowScene(RaceKind kind, int dragLength)
        {
            if (kind == RaceKind.Drag)
            {
                tree.gameObject.SetActive(true);
                dragFinishes[Mathf.Clamp(dragLength, 0, dragFinishes.Length - 1)].SetActive(true);
            }
        }
        public CarInfo InfoOf(Vehicle car) => car == session.car ? session.Info : rivalInfos[Array.IndexOf(rivals, car)];

        // Имя гонщика за рулём этой машины.
        public string NameOf(Vehicle car)
        {
            if (car == session.car) return "Ты";
            if (Circuit != null) foreach (CircuitRace.Racer racer in Circuit.racers) if (racer.car == car) return racer.name;
            if (Contest != null) foreach (DriftContest.Racer racer in Contest.racers) if (racer.car == car) return racer.name;
            return Drag != null ? Drag.Rival.name.Split(',')[0] : (Order?.names ?? Names)[Array.IndexOf(rivals, car)];
        }

        private Vehicle Bring(int index, CarInfo info, CarSpec spec)
        {
            Vehicle rival = rivals[index];
            rival.gameObject.SetActive(true);
            rivalInfos[index] = info;
            rival.GetComponent<CarVisual>().UseModel(info.id);
            rival.GetComponent<CarAudio>().UseVoice(info.id);
            rival.Setup(spec);
            rival.gripBoost = GameSession.GripBoost;
            rival.GetComponent<RivalDriver>().enabled = false;
            if (rival.TryGetComponent(out DriftPilot pilot)) pilot.enabled = false;
            var look = new CarLook { paint = Paints[index], livery = index % 2, second = new Color(0.02f, 0.02f, 0.025f), finish = index % 3 == 2 ? 0 : 1, wing = index % 2 == 1, tint = 1 };
            // У героев сюжета свои машины, какими их и показали в разговоре.
            rivalLooks[index] = Order != null && !Lent ? info.look() : look;
            rival.GetComponent<CarVisual>().Apply(rivalLooks[index]);
            return rival;
        }

        // --- Ход заезда ---

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Drag?.Update(dt);
            if (Drag != null && Drag.Jumped)
            {
                session.driver.Held = true;
                foulTime += dt;
                if (foulTime > FoulPause) StartDrag(true);
            }
            // Финишную черту на прямой проехал — газ уже не нужен, даже если соперник ещё едет.
            if (Drag != null && Drag.Player.Finished) RideOn();
            Trial?.Update(dt);
            Circuit?.Update(dt);
            if (photo != null && (Drag != null || Circuit != null)) photo.Step(dt);
            Contest?.Update(dt);
            if (Kind == RaceKind.Circuit) UpdateSlipstream();
        }

        private void LateUpdate()
        {
            if (Drag != null && Drag.Player.Finished && !Drag.Player.foul && Order == null) WarmDrag(4f);     // следующий соперник готовится, пока едем после финиша
            Trial?.Draw(Time.time - Time.fixedTime);
            if (!Vehicle.GhostRace || Drag != null) return;
            foreach (Vehicle rival in rivals)
            {
                if (!rival.gameObject.activeSelf) continue;
                float apart = (rival.transform.position - session.car.transform.position).sqrMagnitude;
                var visual = rival.GetComponent<CarVisual>();
                if (apart < 6f * 6f) visual.ShowGhost(ghost.material);
                else if (apart > 7.2f * 7.2f) visual.ShowGhost(null);
            }
        }

        public static float Slipstream(Vehicle car, Vehicle front)
        {
            Vector3 local = car.transform.InverseTransformPoint(front.transform.position);
            if (local.z < 3f || local.z > 32f) return 0f;
            return Mathf.InverseLerp(32f, 7f, local.z) * Mathf.InverseLerp(2.4f, 0.8f, Mathf.Abs(local.x)) * Mathf.InverseLerp(15f, 35f, car.ForwardSpeed);
        }

        // За чужой машиной воздух уже разогнан: сопротивление меньше, на прямой легче догнать.
        private void UpdateSlipstream()
        {
            foreach (CircuitRace.Racer racer in Circuit.racers)
            {
                float best = 0f;
                foreach (CircuitRace.Racer other in Circuit.racers)
                    if (other != racer && !other.Out) best = Mathf.Max(best, Slipstream(racer.car, other.car));
                racer.car.slipstream = Mathf.Lerp(racer.car.slipstream, best, 0.06f);
            }
        }
    }
}
