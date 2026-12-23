using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    public enum RaceKind { None, Drag, Trial, Circuit }

    // Условия заезда. Запоминаются между запусками.
    public class RaceChoice
    {
        public readonly string id, title, hint;
        public readonly string[] names;
        private int value;

        public RaceChoice(string id, string title, string hint, int standard, params string[] names)
        {
            this.id = id;
            this.title = title;
            this.hint = hint;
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
        public GhostCar ghost;
        public Vector3 startLine = new Vector3(0f, 0f, -15f);

        public RaceKind Kind { get; private set; }
        public DragRace Drag { get; private set; }
        public TimeTrial Trial { get; private set; }
        public CircuitRace Circuit { get; private set; }
        public RacingLine Line { get; private set; }
        public bool ShowResults { get; private set; }
        public event Action Changed;                 // начался, перезапустился или закончился заезд

        public RaceChoice Place { get; private set; }
        public RaceChoice RivalCount { get; private set; }
        public RaceChoice Laps { get; private set; }
        public RaceChoice Level { get; private set; }
        public RaceChoice DragRival { get; private set; }
        public RaceChoice DragPower { get; private set; }
        public RaceChoice DragLevel { get; private set; }

        private static readonly int[] LapCounts = { 1, 2, 3, 5, 10 };
        private static readonly float[] Skills = { 0.76f, 0.86f, 0.94f };
        private static readonly string[] Names = { "Кенджи", "Рин", "Марк", "Лена", "Тору" };
        private static readonly int[] Numbers = { 7, 23, 44, 61, 88 };          // у каждого гонщика свой номер
        public int NumberOf(CircuitRace.Racer racer) => racer.IsPlayer ? InfoOf(racer.car).number : Numbers[Array.IndexOf(Names, racer.name)];
        private static readonly Color[] Paints =
        {
            new Color(0.78f, 0.78f, 0.78f), new Color(0.62f, 0.02f, 0.02f), new Color(0.85f, 0.58f, 0.02f), new Color(0.03f, 0.3f, 0.08f), new Color(0.09f, 0.09f, 0.1f)
        };
        // На чём соперники ездят по кругу. Драг и дрифт для этого не годятся.
        private static readonly int[] CircuitPresets = { 0, 4, 3 };
        private static readonly int[] RallyPresets = { 5 };

        private void Awake()
        {
            Place = new RaceChoice("place", "Трасса", "Полигон быстрый и широкий. В городе узко, восемь поворотов под прямым углом. Ралли — грунт, холмы и трамплины", 0, "Полигон", "Город", "Ралли");
            RivalCount = new RaceChoice("rivals", "Соперники", "Сколько машин на старте кроме тебя", 2, Enumerable.Range(1, rivals.Length).Select(i => i.ToString()).ToArray());
            Laps = new RaceChoice("laps", "Круги", "Круг на полигоне — 3,65 км, в городе — 2 км, в ралли — 6,5 км", 1, LapCounts.Select(l => l.ToString()).ToArray());
            Level = new RaceChoice("level", "Уровень соперников", "Машины у них под стать твоей, меняется мастерство", 1, "Лёгкий", "Средний", "Сильный");
            DragRival = new RaceChoice("dragcar", "Машина соперника", "На чём он выйдет против тебя", 0,
                new[] { "Такая же, как моя" }.Concat(CarLibrary.All.Select(c => c.title)).ToArray());
            DragPower = new RaceChoice("dragpower", "Силы", "Уравнять — мощность соперника подгоняется под твою машину. Завод и драг-конфиг — как есть", 0,
                "Уравнять", "Как с завода", "Драг-конфиг");
            DragLevel = new RaceChoice("draglevel", "Сложность", "Реакция на светофоре и умение тронуться. У профи ошибаться нельзя", 1,
                "Лёгкий", "Средний", "Сложный", "Профи");
            foreach (Vehicle rival in rivals) rival.gameObject.SetActive(false);
            tree.gameObject.SetActive(false);
            ghost.gameObject.SetActive(false);
        }

        // --- Трасса ---

        public bool InCity => Place.Value == 1;
        public bool InRally => Place.Value == 2;
        public TrackPath Path => InCity ? session.city.circuit : InRally ? session.rally.path : session.path;
        public Vector3 CircuitStart => InCity ? session.city.startLine : InRally ? session.rally.StartLine : startLine;
        public string RecordName => session.CarId + (InCity ? "-city" : InRally ? "-rally" : "-track") + (GameOptions.Arcade ? "-arcade" : "");
        private readonly Dictionary<TrackPath, RacingLine> lines = new Dictionary<TrackPath, RacingLine>();

        public RacingLine LineOf(TrackPath path)
        {
            if (!lines.TryGetValue(path, out RacingLine line)) lines[path] = line = new RacingLine(path);
            return line;
        }

        // --- Запуск ---

        // Соперник в драге: во сколько раз дольше едет на равных машинах, реакция и сколько газа даёт на старте.
        private static readonly float[] DragPace = { 1.07f, 1.03f, 1f, 0.985f };
        private static readonly Vector2[] DragReaction = { new Vector2(0.45f, 0.75f), new Vector2(0.28f, 0.48f), new Vector2(0.14f, 0.27f), new Vector2(0.05f, 0.13f) };
        private static readonly float[] DragLaunch = { 0.7f, 0.85f, 1f, 1f };

        // Фальстарт: старт повторяют. Второй подряд и дальше — ещё и штраф ко времени.
        private const float FoulPause = 2f, FoulPenalty = 0.5f;
        private int fouls;
        private float foulTime;

        public void StartDrag() => StartDrag(false);

        private void StartDrag(bool afterFoul)
        {
            session.SuitCar(false);
            Prepare(RaceKind.Drag);
            fouls = afterFoul ? fouls + 1 : 0;
            foulTime = 0f;
            int level = DragLevel.Value;
            CarInfo info = DragRival.Value == 0 ? session.Info : CarLibrary.All[DragRival.Value - 1];
            CarSpec spec;
            if (DragPower.Value == 0)
            {
                float own = DragEstimate.Time(session.car.Spec, GameSession.GripBoost);
                spec = info == session.Info && level == 2 ? session.car.Spec.Copy() : DragEstimate.Match(info, own * DragPace[level], GameSession.GripBoost);
            }
            else spec = info.Presets[DragPower.Value - 1].Build(info.Stock);
            Vehicle rival = Bring(0, info, spec);
            string name = DragRival.Value == 0 ? Names[level] : $"{Names[level]}, {info.title}";
            rival.Assists.launchControl = level > 0;
            OwnLaunch = session.car.Assists.launchControl;
            HoldLaunch();
            Drag = new DragRace(tree, session.car, rival, name, startLine, Vector3.forward,
                UnityEngine.Random.Range(2.6f, 4.4f), UnityEngine.Random.Range(DragReaction[level].x, DragReaction[level].y), DragLaunch[level]);
            Drag.Player.penalty = Mathf.Max(0, fouls - 1) * FoulPenalty;
            Drag.Finished += () => ShowResults = true;
            Ready();
        }

        public void StartTrial()
        {
            session.SuitCar(InRally);
            Prepare(RaceKind.Trial);
            // Выезжаем заранее: линию машина пересекает уже на скорости.
            session.PlaceForRace(Path, Path.NearestIndex(CircuitStart) - 45);
            Trial = new TimeTrial(Path, CircuitStart, session.car, ghost, RecordName, () => session.DisplayName(session.Setup));
            ghost.CopyShape(session.car.GetComponent<CarVisual>());
            Ready();
        }

        public void StartCircuit()
        {
            session.SuitCar(InRally);
            Prepare(RaceKind.Circuit);
            Line = LineOf(Path);
            int count = RivalCount.Value + 1;
            float own = Line.LapEstimate(session.car);
            var cars = new List<Vehicle>();
            // Гиперкары гоняются с гиперкарами.
            CarInfo[] rank = System.Array.FindAll(CarLibrary.All, c => c.hyper == session.Info.hyper);
            for (int i = 0; i < count; i++)
            {
                // Первый соперник на такой же машине, дальше по очереди остальные.
                CarInfo info = rank[(System.Array.IndexOf(rank, session.Info) + i) % rank.Length];
                cars.Add(Bring(i, info, MatchPace(i, info, own)));
            }
            Circuit = new CircuitRace(Path, Line, CircuitStart, session.car, cars, Names, LapCounts[Laps.Value], Skills[Level.Value]);
            session.driver.Held = true;
            Circuit.Tick += tick => { if (tick == 0) session.driver.Held = false; };
            Circuit.Finished += () => ShowResults = true;
            Ready();
        }

        // Ближайший по темпу конфиг и мощность, с которой круг у соперника такой же, как у игрока.
        private CarSpec MatchPace(int index, CarInfo info, float own)
        {
            CarSetup best = null;
            float closest = float.MaxValue, off = 0f;
            foreach (int preset in InRally ? RallyPresets : CircuitPresets)
            {
                float difference = Line.LapEstimate(Bring(index, info, info.Presets[preset].Build(info.Stock))) - own;
                if (Mathf.Abs(difference) >= closest) continue;
                closest = Mathf.Abs(off = difference);
                best = info.Presets[preset];
            }
            CarSetup setup = best.Copy(best.name);
            float power = TuningCatalog.Find("power").get(setup.Build(info.Stock));
            for (int i = 0; i < 5 && Mathf.Abs(off) > 0.25f; i++)
            {
                power = Mathf.Clamp(power * (1f + Mathf.Clamp(off * 0.045f, -0.25f, 0.25f)), 70f, 200f);
                off = Line.LapEstimate(Bring(index, info, setup.With("power", power).Build(info.Stock))) - own;
            }
            return setup.Build(info.Stock);
        }

        // На драге launch control включён всегда: без него на клавиатуре не постоять на старте с газом. Свою настройку игрока помним.
        public bool? OwnLaunch { get; private set; }

        // В настройке launch control переключили: теперь это и есть выбор игрока.
        public float NextPenalty => fouls * FoulPenalty;   // чем кончится фальстарт, который случился сейчас

        public void RememberLaunch(bool on)
        {
            if (Kind == RaceKind.Drag) OwnLaunch = on;
        }

        public void HoldLaunch()
        {
            if (Kind == RaceKind.Drag) session.car.Assists.launchControl = true;
        }

        public void Restart()
        {
            if (Kind == RaceKind.Drag) StartDrag();
            else if (Kind == RaceKind.Trial) StartTrial();
            else if (Kind == RaceKind.Circuit) StartCircuit();
        }

        public void Stop()
        {
            if (Kind == RaceKind.None) return;
            Clear();
            session.drift.enabled = true;
            Changed?.Invoke();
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
            session.city.barriers.SetActive(InCity && kind != RaceKind.Drag);
            LooseProp.PutAllBack();
            session.drift.ResetRun(true);
            session.drift.enabled = false;
        }

        private void Clear()
        {
            Kind = RaceKind.None;
            Drag = null;
            Trial = null;
            Circuit = null;
            ShowResults = false;
            session.driver.Held = false;
            session.car.slipstream = 0f;
            session.city.barriers.SetActive(false);
            if (OwnLaunch.HasValue) session.car.Assists.launchControl = OwnLaunch.Value;
            OwnLaunch = null;
            tree.gameObject.SetActive(false);
            ghost.Hide();
            foreach (Vehicle rival in rivals) rival.gameObject.SetActive(false);
        }

        private void Ready()
        {
            session.car.FreshTires();
            foreach (Vehicle rival in rivals) if (rival.gameObject.activeSelf) rival.FreshTires();
            session.AfterPlacing();
            Changed?.Invoke();
        }

        private readonly CarInfo[] rivalInfos = new CarInfo[5];
        public CarInfo InfoOf(Vehicle car) => car == session.car ? session.Info : rivalInfos[Array.IndexOf(rivals, car)];

        // Имя гонщика за рулём этой машины.
        public string NameOf(Vehicle car)
        {
            if (car == session.car) return "Ты";
            if (Circuit != null) foreach (CircuitRace.Racer racer in Circuit.racers) if (racer.car == car) return racer.name;
            return Drag != null ? Drag.Rival.name.Split(',')[0] : Names[Array.IndexOf(rivals, car)];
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
            var look = new CarLook { paint = Paints[index], livery = index % 2, second = new Color(0.02f, 0.02f, 0.025f), finish = index % 3 == 2 ? 0 : 1, wing = index % 2 == 1, tint = 1 };
            rival.GetComponent<CarVisual>().Apply(look);
            return rival;
        }

        // --- Ход заезда ---

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Drag?.Update(dt);
            if (Drag != null && Drag.Player.foul)
            {
                session.driver.Held = true;
                foulTime += dt;
                if (foulTime > FoulPause) StartDrag(true);
            }
            Trial?.Update(dt);
            Circuit?.Update(dt);
            if (Kind == RaceKind.Circuit) UpdateSlipstream();
        }

        private void LateUpdate() => Trial?.Draw(Time.time - Time.fixedTime);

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
                    if (other != racer) best = Mathf.Max(best, Slipstream(racer.car, other.car));
                racer.car.slipstream = Mathf.Lerp(racer.car.slipstream, best, 0.06f);
            }
        }
    }
}
