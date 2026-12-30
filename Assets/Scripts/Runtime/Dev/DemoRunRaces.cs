using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Проверка заездов: меню мышью, драг клавишами, круги и гонку за игрока едет компьютер.
    public partial class DemoRun
    {
        private RivalDriver stand;    // едет вместо игрока

        private IEnumerator RaceTest()
        {
            Directory.CreateDirectory(captureFolder);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard.MakeCurrent();
            GameOptions.SetLevel(2);
            RenderTexture ui = UseScreen(1600, 900, null);
            VisualElement root = document.rootVisualElement;
            yield return new WaitForSeconds(1f);

            // Части независимы, поэтому их можно запускать одновременно: cars, drag, trial, race0, race1, race2, city, citytraffic, cityrace.
            string part = Path.GetFileName(captureFolder);
            if (part == "cars") yield return CarsRun(ui, root);
            else if (part == "replay") yield return ReplayTest(ui);
            else if (part.StartsWith("duel")) yield return Duels(part[4] - '0');
            else if (part.StartsWith("contest")) yield return Contest(ui, root, part[7] - '0');
            else if (part.StartsWith("hands")) yield return StoryHands();
            else if (part == "solve") StorySolve();
            else if (part.StartsWith("story")) yield return StoryRun(ui, root, int.Parse(part.Substring(5)));
            else if (part.StartsWith("odds")) yield return StoryDrags(part[4] - '0');
            else if (part == "cones") yield return PushedCones();
            else if (part == "menu") yield return MenuRun(ui, root);
            else if (part == "gates") yield return GatesTest(ui);
            else if (part == "city") yield return CityViews(ui);
            else if (part == "citytraffic") yield return CityTraffic(ui);
            else if (part == "cityrace") yield return CityRace(ui);
            else if (part == "trial") yield return Trial(ui);
            else if (part == "rallyviews") yield return RallyViews(ui);
            else if (part == "rally") yield return RallyTrial(ui);
            else if (part == "rallyrace") yield return RallyRace(ui);
            else if (part == "pass" || part == "forest" || part == "cityring") yield return CourseRun(ui, part);
            else if (part.StartsWith("wheels")) yield return WheelsRun(ui, part[6] - '0');
            else if (part.StartsWith("race")) yield return CircuitRun(ui, part[4] - '0');
            else yield return DragFromMenu(ui, root);
            Debug.Log($"[KEYS] ошибок: {failures}");
            Application.Quit();
        }

        // Все машины по очереди: меню, сзади, на ходу, из салона.
        private IEnumerator CarsRun(RenderTexture ui, VisualElement root)
        {
            var stand = session.car.gameObject.AddComponent<AutoPilot>();
            stand.path = session.path;
            stand.enabled = false;
            foreach (CarInfo info in CarLibrary.All)
            {
                session.OpenMenu();
                yield return new WaitForSecondsRealtime(0.2f);
                if (info != session.Info) yield return Click(root.Q<Button>("car-next"));
                Check($"выбрана {info.title}", session.Info == info && session.car.Spec.displayName == info.Stock.displayName, session.car.Spec.body.mass);
                session.chaseCamera.AutoTurn = 0f;
                yield return Shot(ui, info.id + "_a_menu");
                session.chaseCamera.Orbit(150f, 0f, 0f);
                yield return Shot(ui, info.id + "_b_back");
                session.chaseCamera.Orbit(-150f, 0f, 0f);
                session.menu.Close(true);
                session.GoTo(Area.Ground);
                session.driver.enabled = false;
                stand.enabled = true;
                yield return new WaitForSeconds(4f);
                yield return Shot(ui, info.id + "_c_drive");
                if (info.HasCockpit)
                {
                    for (int i = 0; i < 3; i++) session.chaseCamera.NextView();
                    yield return Shot(ui, info.id + "_d_cockpit");
                    session.chaseCamera.NextView();
                }
                session.dayTime.Choose(2);
                stand.enabled = false;
                session.car.throttle = session.car.steer = 0f;
                session.car.brake = 1f;
                yield return new WaitForSeconds(0.3f);
                yield return Shot(ui, info.id + "_e_night");
                session.dayTime.Choose(0);
                session.driver.enabled = true;
                Check("стоит на колёсах", session.car.GroundedWheels == 4, session.car.GroundedWheels);
            }
            string saved = SetupStore.Folder;
            session.ChooseCar(CarLibrary.Find("supra"));
            session.UsePreset(session.Presets[3]);
            session.ChooseCar(CarLibrary.Find("s15"));
            Check("у Sylph свой конфиг", session.Setup.name == "Заводская", 0f);
            session.ChooseCar(CarLibrary.Find("supra"));
            Check("Zenith помнит свой", session.Setup.name == "Трек" && File.Exists(Path.Combine(saved, "supra", "_last.json")), 0f);
        }

        private IEnumerator DragFromMenu(RenderTexture ui, VisualElement root)
        {
            RaceControl race = session.race;
            session.menu.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "a1_menu");
            yield return Click(ButtonNamed(root, "Одиночная игра"));
            yield return Shot(ui, "a1_single");
            yield return Click(ButtonNamed(root, "Гонка"));
            yield return Shot(ui, "a2_race_panel");
            yield return Click(ButtonNamed(root, "Назад"));
            yield return Click(ButtonNamed(root, "На время"));
            yield return Shot(ui, "a3_trial_panel");
            yield return Click(ButtonNamed(root, "Назад"));
            yield return Click(ButtonNamed(root, "Свободная езда"));
            yield return Shot(ui, "a4_free_panel");
            yield return Click(ButtonNamed(root, "Назад"));
            yield return Click(ButtonNamed(root, "Ралли"));
            yield return Shot(ui, "a6_rally_panel");
            yield return Click(ButtonNamed(root, "Назад"));
            yield return Click(ButtonNamed(root, "Драг"));
            yield return Shot(ui, "a5_drag_panel");
            yield return Click(root.Q<Button>("race-start"));
            // Соперника могут ещё подбирать: тогда кнопка сама запустит заезд, когда он будет готов.
            for (float t = 0f; t < 30f && race.Drag == null; t += Time.unscaledDeltaTime) yield return null;
            Check("драг начался из меню", race.Drag != null && !session.menu.IsOpen && Time.timeScale == 1f, 0f);
            yield return DragRun(ui);
        }

        private IEnumerator DragRun(RenderTexture ui)
        {
            DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;     // обе машины должны доехать
            RaceControl race = session.race;
            Press(Key.W, Key.Space);
            while (race.Drag.State == DragRace.Phase.Staging) yield return null;
            yield return new WaitForSeconds(0.6f);
            yield return Shot(ui, "b1_drag_lights");
            while (race.Drag.Clock < 0.2f) yield return null;
            Press(Key.W);
            Check("на старте стоял", race.Drag.Player.elapsed < 0f && session.car.SpeedKmh < 1f, session.car.SpeedKmh);
            yield return new WaitForSeconds(1.2f);
            yield return Shot(ui, "b2_drag_launch");
            while (race.Drag.State != DragRace.Phase.Finished) yield return null;
            Press(Key.S);
            yield return new WaitForSeconds(0.3f);
            yield return Shot(ui, "b3_drag_result");
            DragRace.Runner player = race.Drag.Player, rival = race.Drag.Rival;
            Debug.Log($"[RACE] драг: ты {player.reaction:0.000} + {player.splits[4]:0.000} с, {player.finishSpeed:0} км/ч; соперник {rival.reaction:0.000} + {rival.splits[4]:0.000} с; победа {race.Drag.PlayerWon}");
            Check("четверть мили как в паспорте", player.splits[4] > 12f && player.splits[4] < 16f, player.splits[4]);
            Check("соперник доехал", rival.Finished && !rival.foul, rival.splits[4]);

            // Фальстарт и победители на разных машинах.
            Press();
            yield return Hold(0.1f, Key.Enter);
            Check("Enter: новый заезд", race.Drag.State == DragRace.Phase.Staging && !race.ShowResults, 0f);
            yield return Hold(2.2f, Key.W);
            Check("рано тронулся: фальстарт", race.Drag.Player.foul, race.Drag.Player.reaction);
            yield return Shot(ui, "b4_drag_foul");
            Press();
            yield return new WaitForSeconds(2.3f);
            Check("после фальстарта старт повторяется", race.Drag != null && !race.Drag.Player.foul && race.Drag.State == DragRace.Phase.Staging && !session.driver.Held, race.Drag.Player.penalty);
            yield return Hold(1.5f, Key.W);
            Press();
            yield return new WaitForSeconds(2.3f);
            Check("второй фальстарт: штраф", Mathf.Approximately(race.Drag.Player.penalty, 0.5f), race.Drag.Player.penalty);
            Time.timeScale = 4f;
            // Разные машины и уровни. На равных силах соперник не должен улететь или безнадёжно отстать.
            int[] cars = { 0, 0, 0, 3, 7, CarLibrary.All.Length, 2, 0 }, levels = { 0, 1, 3, 2, 2, 2, 1, 3 };       // 0 — случайная
            CarInfo before = null;
            for (int i = 0; i < cars.Length; i++)
            {
                race.ForcedRival = cars[i] == 0 ? null : CarLibrary.All[cars[i] - 1];
                session.race.Level.Value = levels[i];
                race.StartDrag();
                CarInfo met = race.InfoOf(race.rivals[0]);
                if (cars[i] == 0) Check($"случайный соперник новый: {met.title}", met != before && met != session.Info, 0f);
                before = met;
                while (race.Drag.State != DragRace.Phase.Finished) yield return null;
                Debug.Log($"[RACE] драг, уровень {levels[i]}, реакция {race.Drag.Rival.reaction:0.00}, соперник «{race.Drag.Rival.name}»: {race.Drag.Rival.splits[4]:0.00} с, {race.Drag.Rival.finishSpeed:0} км/ч");
                Check("соперник финишировал", race.Drag.Rival.Finished, race.Drag.Rival.splits[4]);
            }
            Time.timeScale = 1f;
        }

        // Каждая машина на каждом уровне: соперника готовят под неё, поэтому на «Профи» он обязан быть быстрее даже у гиперкаров.
        private IEnumerator Duels(int part)
        {
            DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;
            RaceControl race = session.race;
            string[][] sets = { new[] { "chiron", "s15", "p911" }, new[] { "gemera", "vaz2107", "p1" }, new[] { "laferrari", "s1", "gt500" } };
            foreach (string id in sets[part])
            {
                session.ChooseCar(CarLibrary.Find(id));
                for (int level = 0; level < 4; level++)
                {
                    race.Level.Value = level;
                    race.StartDrag();
                    Time.timeScale = 1f;
                    Press(Key.W, Key.Space);
                    while (race.Drag.Clock < 0.22f) yield return null;
                    Press(Key.W);
                    Time.timeScale = 3f;
                    while (race.Drag.State != DragRace.Phase.Finished) yield return null;
                    Press();
                    DragRace.Runner player = race.Drag.Player, rival = race.Drag.Rival;
                    float ahead = player.reaction + player.splits[4] - rival.reaction - rival.splits[4];
                    Debug.Log($"[RACE] {id}, уровень {level}: ты {player.reaction:0.00} + {player.splits[4]:0.00}, «{rival.name}» {rival.reaction:0.00} + {rival.splits[4]:0.00}, соперник впереди на {ahead:0.00} с");
                    Check("оба доехали", player.Finished && rival.Finished && !rival.foul, ahead);
                    if (level == 0) Check("на лёгком можно выиграть", ahead < 0f, ahead);
                    if (level == 3) Check("на высшем соперник серьёзный", ahead > -0.1f && ahead < 1.2f, ahead);
                }
            }
            Time.timeScale = 1f;
        }

        // Соревнование по дрифту: за игрока едет тот же водитель, что и за соперников.
        private IEnumerator Contest(RenderTexture ui, VisualElement root, int level)
        {
            RaceControl race = session.race;
            race.Level.Value = level;
            race.DriftMode.Value = 0;
            session.menu.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Click(ButtonNamed(root, "Одиночная игра"));
            yield return Click(ButtonNamed(root, "Дрифт"));
            yield return Shot(ui, "a_panel");
            yield return Click(root.Q<Button>("race-start"));
            Check("соревнование началось", race.Contest != null && race.Contest.racers.Count > 1, race.Contest?.racers.Count ?? 0);
            if (race.Contest == null) yield break;
            session.driver.enabled = false;
            var hands = session.car.gameObject.AddComponent<DriftPilot>();
            hands.path = session.driftCourse.Path;
            hands.enabled = false;
            yield return Shot(ui, "b_grid");
            while (race.Contest.State == DriftContest.Phase.Countdown) yield return null;
            hands.enabled = true;
            yield return new WaitForSeconds(12f);
            yield return Shot(ui, "c_run");
            Time.timeScale = 3f;
            float limit = Time.time + 420f;
            while (race.Contest.State != DriftContest.Phase.Finished && Time.time < limit) yield return null;
            Time.timeScale = 1f;
            Check("соревнование закончилось", race.Contest.State == DriftContest.Phase.Finished, race.Contest.Clock);
            foreach (DriftContest.Racer racer in race.Contest.racers)
                Debug.Log($"[RACE] дрифт, уровень {level}: {racer.place}. {racer.name}, {racer.Points:0} очков, заездов {racer.runs}, лучший {racer.best:0}{(racer.estimated ? ", досчитан" : "")}");
            Check("все набрали очки", System.Linq.Enumerable.All(race.Contest.racers, r => r.Points > 500f), 0f);
            yield return new WaitForSeconds(1f);
            yield return Shot(ui, "d_result");
            hands.enabled = false;
            Destroy(hands);
            session.driver.enabled = true;
            yield return Hold(0.1f, Key.Enter);
            yield return new WaitForSeconds(0.5f);
            Check("Enter: ещё раз", race.Contest != null && race.Contest.State == DriftContest.Phase.Countdown && !race.ShowResults, 0f);
        }

        // Компьютер садится за руль машины игрока.
        private void Substitute(float skill, Vehicle[] others)
        {
            session.driver.enabled = false;
            if (stand == null && !session.car.TryGetComponent(out stand)) stand = session.car.gameObject.AddComponent<RivalDriver>();
            stand.others = others;
            stand.Begin(session.race.LineOf(session.race.Path), skill, 0f, GameOptions.Arcade);
        }

        // Контрольные ворота: объехали одни — круг и место замирают, вернулись — всё идёт дальше. Потом финиш: машина едет сама.
        private IEnumerator GatesTest(RenderTexture ui)
        {
            RaceControl race = session.race;
            race.Laps.Value = 0;
            race.StartCircuit();
            Substitute(0.9f, race.rivals.Where(r => r.gameObject.activeSelf).ToArray());
            race.Circuit.Tick += tick => { if (tick == 0) stand.Go = true; };
            LapCounter laps = race.Circuit.Player.laps;
            Vehicle car = session.car;
            TrackPath path = race.Path;
            float limit = Time.time + 60f;
            while (laps.gates.Next < 2 && Time.time < limit) yield return null;
            Check("первые ворота взяты по ходу гонки", laps.gates.Next == 2 && !laps.gates.Missed, laps.gates.Next);
            while (laps.InLap < laps.gates.Target.distance - 38f && Time.time < limit) yield return null;
            yield return Shot(ui, "gate_ahead");

            // Объезжаем третьи ворота по траве.
            Checkpoints.Gate gate = laps.gates.Target;
            stand.enabled = false;
            car.PlaceRolling(gate.place + gate.along * 4f + gate.side * (gate.half + 4f) + Vector3.up * 0.3f, Quaternion.LookRotation(gate.along, Vector3.up), 14f);
            yield return new WaitForSeconds(1.5f);
            Check("объехал ворота — точка пропущена", laps.gates.Missed && laps.gates.Next == 2, laps.gates.Next);
            float counted = laps.Counted;
            yield return Shot(ui, "gate_missed");
            stand.Begin(race.Line, 0.9f);
            stand.Go = true;
            stand.enabled = true;
            yield return new WaitForSeconds(6f);
            Check("дальше путь не засчитывается", laps.gates.Missed && Mathf.Abs(laps.Counted - counted) < 1f && laps.Progress > counted + 30f, laps.Progress - laps.Counted);
            stand.enabled = false;
            Press();
            yield return null;
            yield return Hold(2f, Controls.Find(Act.Return).Key);
            yield return new WaitForSeconds(0.3f);
            Vector3 to = gate.place - car.transform.position;
            Check("R ставит машину перед воротами", Vector3.Dot(to, gate.along) > 5f && to.magnitude < 45f, to.magnitude);
            Check("после R плашки о пропуске нет", !laps.gates.Missed && laps.gates.Next == 2, laps.gates.Next);
            yield return Shot(ui, "gate_return");
            stand.Begin(race.Line, 0.9f);
            stand.Go = true;
            stand.enabled = true;
            limit = Time.time + 20f;
            while (laps.gates.Next < 3 && Time.time < limit) yield return null;
            Check("проехал ворота — гонка пошла дальше", !laps.gates.Missed && laps.gates.Next == 3, laps.gates.Next);

            Time.timeScale = 3f;
            limit = Time.time + 300f;
            while (race.Circuit.State != CircuitRace.Phase.Finished && Time.time < limit) yield return null;
            Time.timeScale = 1f;
            Check("финиш засчитан", race.Circuit.State == CircuitRace.Phase.Finished && laps.Lap > race.Circuit.Laps, laps.Lap);
            session.driver.enabled = true;           // водителя после финиша игра ставит сама
            yield return new WaitForSeconds(2f);
            Press(Key.S, Key.A);                     // игрок давит тормоз и руль — машина не слушается
            yield return new WaitForSeconds(6f);
            Press();
            Vector3 off = car.transform.position - path.Point(path.NearestIndex(car.transform.position));
            off.y = 0f;
            Check("после финиша машина едет сама по дороге", session.driver.HandsOff && car.SpeedKmh > 20f && off.magnitude < path.width * 0.5f + 1f, car.SpeedKmh);
            yield return Shot(ui, "after_finish");
        }

        // Сбитый конус кладём прямо перед бампером едущей машины: он обязан отстать.
        private IEnumerator PushedCones()
        {
            RaceControl race = session.race;
            race.StartTrial();
            Substitute(0.9f, new Vehicle[0]);
            stand.Go = true;
            yield return new WaitForSeconds(9f);
            LooseProp[] cones = System.Array.FindAll(FindObjectsByType<LooseProp>(FindObjectsSortMode.InstanceID), p => p.Standing && p.name.Contains("Cone"));
            Vehicle car = session.car;
            float[] longest = new float[2];
            int[] stuck = new int[2];
            for (int i = 0; i < 24; i++)
            {
                int mode = i % 2;                     // чётные — по-старому, нечётные — как в игре
                CarImpacts.DropsPushed = mode == 1;
                while (car.ForwardSpeed < 20f) yield return null;
                LooseProp cone = cones[i / 2 % cones.Length];
                LooseProp.PutAllBack();
                Vector3 way = car.Body.linearVelocity.normalized, side = Vector3.Cross(Vector3.up, way);
                cone.MoveTo(car.transform.position + way * 3.2f + side * ((i / 2 % 5 - 2) * 0.3f) + Vector3.up * 0.1f);
                cone.Break(car.Body.linearVelocity * 0.9f, car.transform.position);
                cone.GetComponent<Rigidbody>().linearVelocity = car.Body.linearVelocity * 0.95f;
                float near = 0f;
                for (float t = 0f; t < 5f; t += Time.deltaTime)
                {
                    yield return null;
                    if (Vector3.Distance(cone.transform.position, car.transform.position) < 4.5f) near = t;
                }
                longest[mode] = Mathf.Max(longest[mode], near);
                if (near > 3f) stuck[mode]++;
            }
            CarImpacts.DropsPushed = true;
            Debug.Log($"[KEYS] конус перед бампером: по-старому дольше всего {longest[0]:0.0} с, застрял {stuck[0]} из 12; теперь {longest[1]:0.0} с, застрял {stuck[1]} из 12");
            Check("сбитый конус отстаёт от машины", stuck[1] == 0, longest[1]);
        }

        private IEnumerator Trial(RenderTexture ui)
        {
            RaceControl race = session.race;
            race.StartTrial();
            Substitute(0.9f, new Vehicle[0]);
            stand.Go = true;
            Time.timeScale = 4f;
            float limit = Time.time + 330f;
            while (race.Trial.laps.Lap < 2 && Time.time < limit) yield return null;
            Check("первый круг, рекорд сохранён", race.Trial.Record != null, race.Trial.laps.LastLap);
            Check("рекорд читается с диска", TrackRecords.Load(race.RecordName)?.points.Count > 500, TrackRecords.Load(race.RecordName)?.time ?? 0f);
            stand.Begin(race.LineOf(race.Path), 0.82f);    // второй круг медленнее: призрак уедет вперёд
            stand.Go = true;
            yield return new WaitForSeconds(9f);
            Time.timeScale = 1f;
            yield return Shot(ui, "c1_trial_ghost");
            Time.timeScale = 4f;
            yield return new WaitForSeconds(60f);
            Time.timeScale = 1f;
            yield return Shot(ui, "c2_trial_sectors");
            Check("отстаём от призрака", race.Trial.Difference > 0f, race.Trial.Difference);
            Time.timeScale = 4f;
            while (race.Trial.laps.Lap < 3 && Time.time < limit) yield return null;
            Debug.Log($"[RACE] круги на время: рекорд {race.Trial.Record.time:0.00}, второй {race.Trial.laps.LastLap:0.00}, сектора {string.Join(" ", race.Trial.laps.sectorTimes.Select(s => s.ToString("0.0")))}");
            Time.timeScale = 1f;
            race.Stop();
        }

        // Короткая строка о том, что машина делает прямо сейчас: по ней видно, где теряется время.
        private void Note(CircuitRace.Racer racer)
        {
            RivalDriver brain = racer.car.GetComponent<RivalDriver>();
            TrackPath path = racer.laps.path;
            Debug.Log($"[NOTE] {session.race.Circuit.Clock:0.0} {racer.name} место {racer.place} точка {racer.laps.Index} поперёк {path.Across(racer.car.transform.position, racer.laps.Index):0.0} " +
                $"скорость {racer.car.ForwardSpeed:0} план {brain.Planned:0} пускают {Mathf.Min(99f, brain.Allowed):0} обгон {(brain.Passing == null ? "-" : brain.Passing.name)} занос {racer.car.SlipAngle:0}{(CircuitRace.OffRoad(racer.car) ? " ТРАВА" : "")}");
        }

        private IEnumerator CircuitRun(RenderTexture ui, int level)
        {
            RaceControl race = session.race;
            race.RivalCount.Value = 4;
            race.Laps.Value = level == 1 ? 1 : 0;
            {
                session.race.Level.Value = level;
                race.StartCircuit();
                Substitute(0.93f, race.Circuit.racers.Where(r => !r.IsPlayer).Select(r => r.car).ToArray());
                race.Circuit.Tick += tick => { if (tick == 0) stand.Go = true; };
                if (level == 1)
                {
                    yield return new WaitForSeconds(1.5f);
                    yield return Shot(ui, "d1_grid");
                    yield return new WaitForSeconds(5.5f);
                    yield return Shot(ui, "d2_start");
                    yield return new WaitForSeconds(14f);
                    yield return Shot(ui, "d3_first_corner");
                }
                Time.timeScale = 3f;
                float limit = Time.time + 420f, work = Time.realtimeSinceStartup, from = Time.time;
                bool half = false;
                float nextNote = 0f;
                while (race.Circuit.State != CircuitRace.Phase.Finished && Time.time < limit)
                {
                    yield return null;
                    if (Time.time > nextNote)
                    {
                        nextNote = Time.time + 1.5f;
                        Note(race.Circuit.Player);
                        foreach (CircuitRace.Racer racer in race.Circuit.racers)
                            if (!racer.IsPlayer && (racer.car.ForwardSpeed < racer.brain.Planned - 15f || CircuitRace.OffRoad(racer.car))) Note(racer);
                    }
                    if (level != 1 || half || race.Circuit.Player.laps.Progress < race.Circuit.Player.laps.length * 1.2f) continue;
                    half = true;
                    session.dayTime.Choose(2);
                    Time.timeScale = 1f;
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot(ui, "d4_race_night");
                    session.dayTime.Choose(1);
                    Time.timeScale = 3f;
                }
                Time.timeScale = 1f;
                Debug.Log($"[RACE] гонка, уровень {level}: прошло {Time.time - from:0} с игры за {Time.realtimeSinceStartup - work:0} с");
                foreach (CircuitRace.Racer racer in race.Circuit.racers)
                    Debug.Log($"[RACE]   {racer.place}. {racer.name} {racer.finishTime:0.0}{(racer.estimated ? "~" : "")} лучший {racer.laps.BestLap:0.00}, возвратов {racer.car.GetComponent<RivalDriver>().Returns}");
                Check("гонка закончилась", race.Circuit.State == CircuitRace.Phase.Finished && race.ShowResults, race.Circuit.Player.finishTime);
                Check("за гонку не больше одного возврата на трассу", race.Circuit.racers.Sum(r => r.car.GetComponent<RivalDriver>().Returns) <= 1, race.Circuit.racers.Sum(r => r.car.GetComponent<RivalDriver>().Returns));   // после столкновения разворот возможен и в жизни
                if (level == 1)
                {
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot(ui, "d5_results");
                    ui = UseScreen(1080, 1920, ui);
                    yield return Shot(ui, "d6_results_portrait");
                    ui = UseScreen(1600, 900, ui);
                }
            }
            if (level != 1) yield break;
            race.Restart();
            ui = UseScreen(1080, 1920, ui);
            yield return new WaitForSeconds(1.5f);
            yield return Shot(ui, "d7_grid_portrait");
        }
    }
}
