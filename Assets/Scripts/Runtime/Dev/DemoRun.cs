using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Проверка без человека. Параметры запуска игры:
    //   -demo            машину ведёт автопилот
    //   -capture <папка> сохранить кадры и выйти (работает с -batchmode, без окна)
    //   -keytest         нажать клавиши как игрок и записать в лог, как ответила машина
    //   -garagetest <папка>  открыть экран настройки, понажимать мышью, сохранить кадры
    //   -look <папка>    день, закат и ночь со всех камер, гараж, меню и параметры
    //   -laps            автопилот проедет круг на каждом готовом конфиге, время в лог
    //   -drift <папка>   пройти дрифт-трассу в заносе, сохранить кадры и запись звука
    //   -gputest         измерить время кадра на всех уровнях графики (1920x1080, без окна)
    //   -benchmark       минуту ехать автопилотом и записать FPS в файл benchmark.txt рядом с игрой
    //   -script <файл> <папка>  выполнить действия из файла, см. DemoRunScript
    //   -racetest <папка>    драг, круги на время и гонка с соперниками: кадры и время в лог
    public partial class DemoRun : MonoBehaviour
    {
        public GameSession session;
        public UIDocument document;
        public Camera view;

        private string captureFolder;
        private SoundProbe sound;
        public static bool AutoGraphics => Array.IndexOf(Environment.GetCommandLineArgs(), "-auto") >= 0;
        private static readonly string[] Modes = { "-demo", "-capture", "-keytest", "-gputest", "-benchmark", "-garagetest", "-laps", "-drift", "-look", "-menutest", "-racetest", "-script", "-perf" };
        // Идёт проверка без человека: меню не открываем, сохранения игрока не трогаем.
        public static bool Active { get; } = Array.Exists(Environment.GetCommandLineArgs(), arg => Array.IndexOf(Modes, arg) >= 0);
        // Большая часть проверок написана под честную физику, поэтому без -arcade они едут на ней.
        public static bool Realism { get; } = Active && Array.IndexOf(Environment.GetCommandLineArgs(), "-arcade") < 0;
        private static bool quiet;   // проверка идёт в фоне: в колонки ничего не пускаем

        public static string CarId { get; private set; } = "s15";      // -car supra
        public static bool CarGiven { get; private set; }

        // Проверки пишут конфиги в отдельную временную папку, чтобы не испортить сохранения игрока.
        public static void UseSeparateSaves()
        {
            quiet = false;
            string[] all = Environment.GetCommandLineArgs();
            int chosen = Array.IndexOf(all, "-car");
            CarGiven = chosen >= 0;
            CarId = chosen >= 0 && chosen + 1 < all.Length ? all[chosen + 1] : "s15";
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (Array.IndexOf(Modes, arg) < 0) continue;
                quiet = arg != "-demo" && arg != "-benchmark";
                // -saves <папка> — общая папка для двух запусков подряд: так проверяем, что игра помнит после выхода.
                int saves = Array.IndexOf(all, "-saves");
                SetupStore.Folder = saves >= 0 ? all[saves + 1] : Path.Combine(Application.temporaryCachePath, "TestSetups", Guid.NewGuid().ToString("N"));
                return;
            }
        }

        private void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (quiet) sound = view.gameObject.AddComponent<SoundProbe>();
            int drift = Array.IndexOf(args, "-drift");
            if (drift >= 0)
            {
                Application.logMessageReceived += StopOnError;
                captureFolder = args[drift + 1];
                StartCoroutine(DriftRun());
                return;
            }
            if (Array.IndexOf(args, "-keytest") >= 0 || Array.IndexOf(args, "-garagetest") >= 0 || Array.IndexOf(args, "-laps") >= 0)
                Application.logMessageReceived += StopOnError;
            if (Array.IndexOf(args, "-keytest") >= 0) { StartCoroutine(KeyTest()); return; }
            if (Array.IndexOf(args, "-laps") >= 0) { StartCoroutine(Laps()); return; }
            int garageTest = Array.IndexOf(args, "-garagetest");
            if (garageTest >= 0)
            {
                captureFolder = args[garageTest + 1];
                StartCoroutine(GarageTest());
                return;
            }
            int raceTest = Array.IndexOf(args, "-racetest");
            if (raceTest >= 0)
            {
                Application.logMessageReceived += StopOnError;
                captureFolder = args[raceTest + 1];
                StartCoroutine(RaceTest());
                return;
            }
            int perf = Array.IndexOf(args, "-perf");
            if (perf >= 0)
            {
                StartCoroutine(Perf(args[perf + 1], perf + 2 < args.Length && int.TryParse(args[perf + 2], out int level) ? level : 3));
                return;
            }
            int script = Array.IndexOf(args, "-script");
            if (script >= 0)
            {
                Application.logMessageReceived += StopOnError;
                captureFolder = args[script + 2];
                StartCoroutine(PlayScript(args[script + 1]));
                return;
            }
            int look = Array.IndexOf(args, "-look");
            if (look >= 0)
            {
                Application.logMessageReceived += StopOnError;
                captureFolder = args[look + 1];
                StartCoroutine(Look());
                return;
            }
            int capture = Array.IndexOf(args, "-capture");
            bool gpuTest = Array.IndexOf(args, "-gputest") >= 0;
            bool benchmark = Array.IndexOf(args, "-benchmark") >= 0;
            if (capture < 0 && !benchmark && !gpuTest && Array.IndexOf(args, "-demo") < 0) return;

            session.driver.enabled = false;
            var pilot = session.car.gameObject.AddComponent<AutoPilot>();
            pilot.path = session.path;
            if (capture >= 0)
            {
                captureFolder = args[capture + 1];
                StartCoroutine(Capture(pilot));
            }
            else if (gpuTest)
            {
                StartCoroutine(GpuTest());
            }
            else if (benchmark)
            {
                StartCoroutine(Benchmark());
            }
        }

        // Проверка сломалась — закрываемся сразу, а не висим в фоне.
        private static void StopOnError(string message, string trace, LogType type)
        {
            if (type == LogType.Exception) Application.Quit(1);
        }

        private IEnumerator Capture(AutoPilot pilot)
        {
            Directory.CreateDirectory(captureFolder);
            Application.targetFrameRate = 30;
            GameOptions.SetLevel(3);
            var screen = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            document.panelSettings.targetTexture = screen; // сюда рисуются только приборы
            document.panelSettings.clearColor = true;
            document.panelSettings.colorClearValue = Color.clear;

            yield return new WaitForSeconds(2f);
            yield return Shot(screen, "01_start");
            yield return new WaitForSeconds(6f);
            GameOptions.Set(GameOptions.Find("telemetry"), 1);
            yield return new WaitForSeconds(0.3f);
            yield return Shot(screen, "02_straight");
            yield return new WaitForSeconds(22f);
            yield return Shot(screen, "03_corner");
            session.chaseCamera.NextView();
            yield return new WaitForSeconds(9f);
            yield return Shot(screen, "04_far");
            session.chaseCamera.NextView();
            yield return new WaitForSeconds(5f);
            yield return Shot(screen, "05_hood");
            session.chaseCamera.NextView();

            // Полный круг: автопилот не должен слететь с трассы.
            Time.timeScale = 4f; // физика идёт тем же шагом, просто быстрее реального времени
            float worst = 0f, lapTime = 0f;
            int start = session.path.NearestIndex(session.car.transform.position);
            bool leftStart = false;
            while (lapTime < 150f)
            {
                lapTime += Time.deltaTime;
                int now = session.path.NearestIndex(session.car.transform.position);
                worst = Mathf.Max(worst, Vector3.Distance(session.path.Point(now), session.car.transform.position));
                if (Mathf.Abs(now - start) > 50) leftStart = true;
                if (leftStart && now == start) break;
                yield return null;
            }
            Debug.Log($"[DEMO] lap {lapTime:0.0} s, max distance from center line {worst:0.0} m");

            Time.timeScale = 1f;

            // Занос на ручнике и пауза.
            pilot.enabled = false;
            DriverAssists assists = session.car.Assists;
            assists.tractionControl = assists.stability = false;
            session.car.Place(new Vector3(-110f, 0.1f, 0f), Quaternion.identity);
            session.chaseCamera.Snap();
            session.car.throttle = 1f; session.car.brake = 0f; session.car.steer = 0f;
            yield return new WaitForSeconds(3.2f);
            session.car.steer = 22f; session.car.handbrake = 1f;
            yield return new WaitForSeconds(0.45f);
            session.car.handbrake = 0f; session.car.steer = -14f;
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"[DEMO] drift angle {session.car.SlipAngle:0} deg at {session.car.SpeedKmh:0} km/h");
            yield return Shot(screen, "06_drift");
            session.hud.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot(screen, "07_pause");
            Application.Quit();
        }

        // Три времени суток, салон, огонь из выхлопа, стоп-сигналы, гараж, меню и параметры.
        private IEnumerator Look()
        {
            Directory.CreateDirectory(captureFolder);
            Application.targetFrameRate = 60;
            GameOptions.SetLevel(3);
            RenderTexture ui = UseScreen(1600, 900, null);
            yield return null;
            Vehicle car = session.car;
            session.driver.enabled = false;
            var pilot = car.gameObject.AddComponent<AutoPilot>();
            pilot.path = session.path;
            yield return new WaitForSeconds(9f);
            string[] names = { "day", "sunset", "night" };
            for (int i = 0; i < 3; i++)
            {
                session.dayTime.Choose(i);
                yield return new WaitForSeconds(1.5f);
                yield return Shot(ui, $"a{i}_{names[i]}");
            }
            // Ночь: салон, торможение и пламя.
            session.chaseCamera.NextView(); session.chaseCamera.NextView();
            yield return Shot(ui, "b1_night_hood");
            session.chaseCamera.NextView();
            yield return new WaitForSeconds(1f);
            yield return Shot(ui, "b2_night_cockpit");
            session.dayTime.Choose(0);
            yield return Shot(ui, "b3_day_cockpit");
            session.chaseCamera.NextView();
            session.dayTime.Choose(2);
            pilot.enabled = false;
            car.throttle = 0f; car.brake = 1f; car.steer = 0f;
            yield return new WaitForSeconds(0.7f);
            yield return Shot(ui, "b4_brakes");
            car.GetComponent<CarEffects>().Pop(1f);
            yield return Shot(ui, "b5_flame");
            car.brake = 1f;
            yield return new WaitForSeconds(3f);

            session.menu.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "c1_menu");
            session.OpenOptions();
            var options = document.rootVisualElement.Q<OptionsPanel>();
            for (int i = 0; i < 8; i++)
            {
                options.ShowTab(i);
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Shot(ui, "c2_options" + i);
            }
            options.Close();
            session.chaseCamera.Orbit(130f, -4f, 0f);
            yield return Shot(ui, "c3_menu_back");
            session.OpenTuning();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "c4_tuning");
            session.garage.Close();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "c4b_menu_after_tuning");
            ui = UseScreen(1080, 1920, ui);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "c5_menu_portrait");
            session.OpenOptions();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "c6_options_portrait");
            Application.Quit();
        }

        // Без окна камера сама не рисует: просим кадр вручную и накладываем сверху приборы.
        private IEnumerator Shot(RenderTexture ui, string shotName)
        {
            var world = RenderTexture.GetTemporary(ui.width, ui.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            view.aspect = ui.width / (float)ui.height;
            var request = new RenderPipeline.StandardRequest { destination = world };
            // Несколько кадров подряд: размытие в движении сравнивает кадр с предыдущим.
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
                session.chaseCamera.Refresh();
                if (view.TryGetComponent(out DragCamera side) && side.enabled) side.Frame();     // Refresh вернул обычный вид
                RenderPipeline.SubmitRenderRequest(view, request);
            }
            Color32[] picture = Read(world), overlay = Read(ui);
            RenderTexture.ReleaseTemporary(world);
            float bright = Bright(picture), cover = Bright(overlay, true);
            for (int i = 0; i < picture.Length; i++)
            {
                Color32 top = overlay[i];
                float under = 1f - top.a / 255f;
                picture[i] = new Color32((byte)Mathf.Min(255f, top.r + picture[i].r * under),
                    (byte)Mathf.Min(255f, top.g + picture[i].g * under), (byte)Mathf.Min(255f, top.b + picture[i].b * under), 255);
            }
            var result = new Texture2D(ui.width, ui.height, TextureFormat.RGBA32, false);
            result.SetPixels32(picture);
            File.WriteAllBytes(Path.Combine(captureFolder, shotName + ".png"), result.EncodeToPNG());
            Destroy(result);
            Debug.Log($"[DEMO] {shotName}: {session.car.SpeedKmh:0} km/h, gear {session.car.Powertrain.Gear}, camera {session.car.transform.InverseTransformPoint(view.transform.position)}, mask {view.cullingMask}, fov {view.fieldOfView:0.0}, aspect {view.aspect:0.00}, shift {view.projectionMatrix.m02:0.00} {view.projectionMatrix.m12:0.00} scale {view.projectionMatrix.m00:0.00} {view.projectionMatrix.m11:0.00}, world {bright:0.00}, overlay {cover:0.00}");
        }

        // Средняя яркость кадра (или непрозрачность слоя приборов): чёрный кадр виден прямо в логе.
        private static float Bright(Color32[] pixels, bool alpha = false)
        {
            double sum = 0;
            foreach (Color32 pixel in pixels) sum += alpha ? pixel.a : pixel.g;
            return (float)(sum / pixels.Length / 255.0);
        }

        private static Color32[] Read(RenderTexture source)
        {
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = source;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = old;
            Color32[] pixels = copy.GetPixels32();
            Destroy(copy);
            return pixels;
        }

        // Круг на каждом конфиге: трековый должен быть самым быстрым.
        private IEnumerator Laps()
        {
            Application.targetFrameRate = 60;
            session.driver.enabled = false;
            var pilot = session.car.gameObject.AddComponent<AutoPilot>();
            pilot.path = session.path;
            yield return null; // даём сессии запуститься
            foreach (CarSetup preset in SetupLibrary.Presets)
            {
                session.UsePreset(preset);
                session.car.Assists.tractionControl = session.car.Assists.stability = true;
                Time.timeScale = 1f;
                session.car.Place(session.path.Point(0) + Vector3.up * 0.05f, Quaternion.LookRotation(session.path.Direction(0)));
                yield return new WaitForSeconds(0.5f);
                Time.timeScale = 15f;
                float lap = 0f, worst = 0f, top = 0f;
                int half = session.path.points.Length / 2;
                bool passedHalf = false;
                while (lap < 200f)
                {
                    yield return new WaitForFixedUpdate();
                    lap += Time.fixedDeltaTime;
                    int now = session.path.NearestIndex(session.car.transform.position);
                    worst = Mathf.Max(worst, Vector3.Distance(session.path.Point(now), session.car.transform.position));
                    top = Mathf.Max(top, session.car.SpeedKmh);
                    if (Mathf.Abs(now - half) < 10) passedHalf = true;
                    if (passedHalf && now < 5) break;
                }
                Debug.Log($"[LAP] {preset.name}: {lap:0.0} s, max {top:0} km/h, off center {worst:0.0} m");
            }
            Application.Quit();
        }

        // Круг по дрифт-трассе в заносе: очки, клиппинги, дым, следы и звук. Кадры снимаем на втором круге.
        private IEnumerator DriftRun()
        {
            Directory.CreateDirectory(captureFolder);
            Application.targetFrameRate = 60;
            GameOptions.SetLevel(3);
            RenderTexture ui = UseScreen(1600, 900, null);
            yield return null;
            Vehicle car = session.car;
            DriftScore score = session.drift;
            int clips = 0, lost = 0;
            bool finished = false;
            score.Happened += (what, points) =>
            {
                if (what == DriftEvent.Clip) clips++;
                if (what == DriftEvent.Lost) lost++;
                if (what == DriftEvent.RunFinished || what == DriftEvent.NewRecord) finished = true;
                Debug.Log($"[DRIFT] {what} {points}");
            };
            session.UsePreset(session.Presets[2]);
            session.driver.enabled = false;
            var pilot = car.gameObject.AddComponent<DriftPilot>();
            pilot.path = session.driftCourse.Path;
            // Подбор пилота без кадров и звука: -tune угол запас курс линия
            int tune = Array.IndexOf(Environment.GetCommandLineArgs(), "-tune");
            if (tune >= 0)
            {
                string[] args = Environment.GetCommandLineArgs();
                float Number(int i) => float.Parse(args[tune + i], System.Globalization.CultureInfo.InvariantCulture);
                pilot.cornerAngle = Number(1);
                pilot.gripShare = Number(2);
                pilot.pathGain = Number(3);
                pilot.lineGain = Number(4);
                Time.timeScale = 6f;
            }
            session.GoTo(Area.Drift);
            sound.Record();

            float time = 0f, drifting = 0f, far = 0f, log = 0f;
            int shots = 0;
            float nextShot = 12f;
            while (time < 110f && !finished)
            {
                yield return null;
                time += Time.deltaTime;
                if (score.Drifting) drifting += Time.deltaTime;
                int now = pilot.path.NearestIndex(car.transform.position);
                float off = Vector3.Distance(pilot.path.Point(now), car.transform.position);
                far = Mathf.Max(far, off);
                log -= Time.deltaTime;
                if (log <= 0f && tune < 0)
                {
                    log = 1f;
                    Debug.Log($"[DRIFT] t {time:0} at {now * pilot.path.spacing:0} m: {car.SpeedKmh:0} km/h, angle {-car.SlipAngle:0}, off {off:0.0}, gear {car.Powertrain.Gear}, chain {score.Chain:0} x{score.Multiplier:0.0}, smoke {car.GetComponent<TireEffects>().ParticleCount}");
                }
                if (tune < 0 && time > nextShot && shots < 6 && score.Drifting && score.Angle > 25f)
                {
                    shots++;
                    nextShot = time + 4.5f;
                    yield return Shot(ui, "d" + shots);
                }
            }
            float peak = sound.Save(Path.Combine(captureFolder, "drift.wav"));
            Debug.Log($"[DRIFT] run {score.LastRun:0}, {time:0.0} s, sideways {drifting / time * 100f:0}%, clips {clips}, lost {lost}, off center {far:0.0} m, "
                      + $"marks {car.GetComponent<TireMarks>().SegmentCount}, sound peak {peak:0.00}");
            if (tune >= 0) { Application.Quit(); yield break; }
            yield return new WaitForSeconds(0.3f);
            yield return Shot(ui, "d7_result");
            ui = UseScreen(1080, 1920, ui);
            float limit = Time.time + 25f;
            while (Time.time < limit && !(score.Drifting && score.Angle > 25f && score.Chain > 200f)) yield return null;
            yield return Shot(ui, "d8_portrait");

            Application.Quit();
        }

        private Mouse mouse;

        // Экран настройки: настоящие клики мышью и кадры в горизонтальном, вертикальном и почти квадратном окне.
        private IEnumerator GarageTest()
        {
            Directory.CreateDirectory(captureFolder);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            GameOptions.SetLevel(3);
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
            RenderTexture ui = UseScreen(1600, 900, null);
            GarageScreen garage = session.garage;
            VisualElement root = document.rootVisualElement;

            yield return Hold(3f, Key.W);
            Powertrain engine = session.car.Powertrain;
            yield return Hold(0.1f, Key.Tab);
            yield return Hold(0.1f, Key.Tab);
            Check("просмотр экрана не пересобирает машину", !garage.IsOpen && engine == session.car.Powertrain, 0f);
            yield return Hold(0.1f, Key.Tab);
            yield return new WaitForSecondsRealtime(0.3f);
            Check("Tab: экран открыт", garage.IsOpen && Time.timeScale == 0f, 0f);
            yield return WaitForTests(garage);
            yield return Shot(ui, "g1_stock");

            yield return Click(ButtonNamed(root, "Дрифт"));
            Check("клик: выбран дрифт", session.Setup.name == "Дрифт" && session.car.Spec.driveline.rearDiff.welded, 0f);
            yield return Click(ButtonNamed(root, "Геометрия"));
            yield return WaitForTests(garage);
            yield return Shot(ui, "g2_drift");

            yield return Click(ButtonNamed(root, "Подвеска"));
            Slider slider = root.Q<Slider>("frontSpring");
            float before = session.car.Spec.front.springRate;
            yield return Drag(slider, 0.8f);
            Check("ползунок пружин", session.car.Spec.front.springRate > before + 20000f, session.car.Spec.front.springRate / 1000f);
            Check("пометка об изменении", ButtonNamed(root, "Дрифт (изменён)") != null, 0f);

            // Имя вводим буквами, которые в игре — горячие клавиши.
            TextField field = root.Q<TextField>();
            yield return Click(field);
            Check("поле имени в фокусе", garage.IsTyping, 0f);
            yield return Hold(0.1f, Key.Digit5);
            field.value = "wasd";
            yield return Hold(0.1f, Key.W);
            yield return Hold(0.1f, Key.A);
            Check("фокус остался в поле", garage.IsTyping, 0f);
            yield return Click(ButtonNamed(root, "+"));
            Check("ползунок не стёр введённое имя", field.value == "wasd", 0f);
            yield return Click(ButtonNamed(root, "Сохранить"));
            Check("конфиг сохранён", session.Setup.name == "wasd" && SetupStore.LoadAll().Count == 1, SetupStore.LoadAll().Count);

            yield return Click(ButtonNamed(root, "Трек"));
            yield return Click(ButtonNamed(root, "Аэро и вес"));
            yield return WaitForTests(garage);
            yield return Shot(ui, "g3_track");
            yield return Click(ButtonNamed(root, "Шины"));
            yield return Click(ButtonNamed(root, "Драг-слики"));
            Check("выбор состава", session.car.Spec.front.tire.compound == 4, session.car.Spec.front.tire.compound);
            yield return Click(ButtonNamed(root, "wasd"));
            Check("свой конфиг загружен", session.car.Spec.front.springRate > before + 20000f, 0f);
            yield return Shot(ui, "g4_mine");
            yield return Click(ButtonNamed(root, "Удалить"));
            Check("первый клик не удаляет", SetupStore.LoadAll().Count == 1, 0f);
            yield return Click(ButtonNamed(root, "Точно?"));
            Check("второй клик удаляет", SetupStore.LoadAll().Count == 0, 0f);

            yield return Click(ButtonNamed(root, "Вид"));
            yield return Click(root.Query<Button>(className: "swatch").AtIndex(1));
            yield return Click(ButtonNamed(root, "Включена"));
            Check("краска и подсветка", session.Setup.look.paint.r > 0.5f && session.Setup.look.neon, session.Setup.look.paint.r);
            session.chaseCamera.Orbit(100f, -4f, -0.6f);
            yield return Shot(ui, "g5_look");

            ui = UseScreen(1080, 1920, ui);
            yield return Click(null);
            yield return Shot(ui, "g6_portrait");
            ui = UseScreen(1280, 1024, ui);
            yield return Click(null);
            yield return Shot(ui, "g7_square");

            ui = UseScreen(1600, 900, ui);
            // Простой режим спрятан, но код остался: кнопки быть не должно, а все настройки на месте.
            Check("кнопки «Новичок» нет, настройки полные", ButtonNamed(root, "Новичок") == null && ButtonNamed(root, "Геометрия") != null, 0f);
            yield return Click(ButtonNamed(root, "Подвеска"));
            yield return Shot(ui, "g10_suspension");
            ui = UseScreen(1080, 1920, ui);
            yield return Click(null);
            yield return Shot(ui, "g12_suspension_portrait");

            garage.ShowGroup("Коробка");
            session.UsePreset(session.Presets[1]);
            yield return Hold(0.1f, Key.Tab);
            Check("Tab: снова едем", !garage.IsOpen && Time.timeScale == 1f, 0f);
            ui = UseScreen(1080, 1920, ui);
            session.ReturnToTrack();
            yield return Hold(2f, Key.W, Key.Space);
            Check("launch control держит обороты", session.car.Assists.LaunchActive && session.car.SpeedKmh < 1f, session.car.Powertrain.Rpm);
            yield return Hold(2.5f, Key.W, Key.F);
            Check("азот расходуется", session.car.Powertrain.NitroLeft < 0.9f, session.car.Powertrain.NitroLeft * 100f);
            Press(Key.W, Key.F);
            yield return Shot(ui, "g8_drive_portrait");
            session.UsePreset(session.Presets[2]);
            Check("дрифт на ходу", session.Setup.name == "Дрифт", session.car.SpeedKmh);
            session.hud.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "g9_pause_portrait");
            Debug.Log($"[KEYS] ошибок: {failures}");
            Application.Quit();
        }

        private RenderTexture UseScreen(int width, int height, RenderTexture old, bool masks = true)
        {
            // Без трафарета круглые маски интерфейса не работают, как на некоторых видеокартах: видно, что вылезает за край.
            var screen = new RenderTexture(width, height, masks ? 24 : 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            document.panelSettings.targetTexture = screen;
            document.panelSettings.clearColor = true;
            document.panelSettings.colorClearValue = Color.clear;
            // Координаты мыши приходят от верха экрана, а картинка у нас другой высоты.
            document.panelSettings.SetScreenToPanelSpaceFunction(point => new Vector2(point.x, point.y + height - Screen.height));
            if (old != null) old.Release();
            return screen;
        }

        private IEnumerator WaitForTests(GarageScreen garage)
        {
            float start = Time.realtimeSinceStartup;
            while (!garage.TestsFinished && Time.realtimeSinceStartup - start < 25f) yield return null;
            CarReport report = garage.CurrentReport;
            yield return new WaitForSecondsRealtime(0.2f);
            Check($"замеры: 0–100 {report.to100:0.00} с, 402 м {report.quarterTime:0.00} с, {report.gripSlow:0.00} g, готовы за", report.done, Time.realtimeSinceStartup - start);
        }

        private static Button ButtonNamed(VisualElement root, string text)
        {
            // «Назад» есть в нескольких окнах сразу: нужна та кнопка, которая лежит сверху и нажмётся мышью.
            var found = root.Query<Button>().Where(b => b.text == text && Visible(b)).ToList();
            foreach (Button b in found)
                if (root.panel.Pick(b.worldBound.center) is VisualElement top && (top == b || b.Contains(top))) return b;
            return found.Count > 0 ? found[0] : null;
        }

        private static bool Visible(VisualElement one)
        {
            for (; one != null; one = one.parent) if (one.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private IEnumerator Click(VisualElement element)
        {
            yield return null;
            yield return null;
            if (element == null) { yield return new WaitForSecondsRealtime(0.2f); yield break; }
            // Как игрок: сначала прокрутить список, чтобы кнопку было видно.
            var scroll = element.GetFirstAncestorOfType<ScrollView>();
            if (scroll != null)
            {
                scroll.ScrollTo(element);
                yield return null;
                yield return null;
            }
            Vector2 spot = ScreenSpot(element, 0.5f);
            yield return MouseTo(spot, false);
            yield return MouseTo(spot, true);
            yield return MouseTo(spot, false);
        }

        private IEnumerator Drag(Slider slider, float to)
        {
            VisualElement dragger = slider.Q("unity-dragger");
            VisualElement track = slider.Q("unity-tracker");
            Vector2 from = ScreenSpot(dragger, 0.5f), end = ScreenSpot(track, to);
            yield return MouseTo(from, false);
            yield return MouseTo(from, true);
            for (int i = 1; i <= 6; i++) yield return MouseTo(Vector2.Lerp(from, end, i / 6f), true);
            yield return MouseTo(end, false);
        }

        private Vector2 ScreenSpot(VisualElement element, float across)
        {
            Rect box = element.worldBound, whole = document.rootVisualElement.worldBound;
            RenderTexture screen = document.panelSettings.targetTexture;
            float scale = screen.width / whole.width;
            return new Vector2(Mathf.Lerp(box.xMin, box.xMax, across) * scale, screen.height - box.center.y * scale);
        }

        private IEnumerator MouseTo(Vector2 position, bool pressed)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, pressed));
            yield return null;
            yield return null;
        }

        private Keyboard keyboard;
        private int failures;

        private IEnumerator KeyTest()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            Vehicle car = session.car;
            yield return Hold(1f);
            Check("стоит без нажатий", car.SpeedKmh < 0.5f, car.SpeedKmh);

            yield return Hold(4f, Key.W);
            Check("W: разгон", car.SpeedKmh > 55f, car.SpeedKmh);
            yield return Hold(0.7f, Key.W, Key.A);
            Check("A: поворот влево", car.YawRate < -0.1f, car.YawRate * Mathf.Rad2Deg);
            yield return Hold(0.9f, Key.W, Key.D);
            Check("D: поворот вправо", car.YawRate > 0.1f, car.YawRate * Mathf.Rad2Deg);
            yield return Hold(5f, Key.S);
            Check("S: остановка и задний ход", car.ForwardSpeed < -1f && car.Powertrain.Gear == -1, car.ForwardSpeed * 3.6f);
            yield return Hold(3f, Key.W);
            Check("W: снова вперёд", car.ForwardSpeed > 3f && car.Powertrain.Gear >= 1, car.ForwardSpeed * 3.6f);

            // Змейка на скорости с помощниками: машина не должна развернуться.
            session.ReturnToTrack();
            yield return Hold(7f, Key.W);
            float worst = 0f;
            for (int i = 0; i < 6; i++)
            {
                yield return Hold(0.35f, Key.W, i % 2 == 0 ? Key.A : Key.D);
                worst = Mathf.Max(worst, Mathf.Abs(car.SlipAngle));
            }
            Check("змейка на 100+ км/ч, худший угол", worst < 15f, worst);

            // Дрифт: помощники выключены, ручник, потом газ и контрруление.
            car.Place(new Vector3(-150f, 0.1f, 0f), Quaternion.identity);
            session.driver.ResetInput();
            GameOptions.Set(GameOptions.Find("traction"), 2);
            GameOptions.Set(GameOptions.Find("stability"), 2);
            yield return Hold(0.1f);
            Check("настройки: помощники выключены", !car.Assists.tractionControl && !car.Assists.stability, 0f);
            yield return Hold(3.4f, Key.W);
            yield return Hold(0.5f, Key.D, Key.Space);
            float held = 0f, biggest = 0f, chain = 0f;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                bool tooFar = Mathf.Abs(car.SlipAngle) > 32f;
                Press(tooFar ? new[] { Key.A } : new[] { Key.W, Key.D });
                yield return null;
                float angle = Mathf.Abs(car.SlipAngle);
                if (angle > 10f && car.SpeedKmh > 15f) held += Time.deltaTime;
                biggest = Mathf.Max(biggest, angle);
                chain = Mathf.Max(chain, session.drift.Chain);
            }
            Press();
            Check("очки за занос идут", chain > 50f, chain);
            Debug.Log($"[KEYS] дрифт: угол больше 10° держался {held:0.0} с, максимум {biggest:0}°");
            Check("дрифт держится", held > 1.5f, held);

            yield return Hold(0.1f, Key.E);
            Check("E на автомате ничего не меняет", car.AutoGearbox.enabled, car.Powertrain.Gear);
            GameOptions.Set(GameOptions.Find("gearbox"), 1);
            yield return Hold(0.2f);
            Check("настройки: ручная коробка", !car.AutoGearbox.enabled, car.Powertrain.Gear);
            GameOptions.Set(GameOptions.Find("gearbox"), 0);
            yield return Hold(0.2f);
            CarVisual lights = car.GetComponent<CarVisual>();
            bool lit = lights.LightsOn;
            yield return Hold(0.1f, Key.H);
            Check("H: фары переключились", lights.LightsOn != lit, 0f);
            yield return Hold(0.1f, Key.H);
            Check("H: фары как были", lights.LightsOn == lit, 0f);
            Press(Key.G);
            yield return new WaitForSecondsRealtime(0.4f);
            float loud = car.GetComponent<CarAudio>().HornLevel;
            Check("G: сигнал звучит", loud > 0.3f, loud);
            Press();
            yield return new WaitForSecondsRealtime(0.3f);
            Check("G отпустили: тихо", car.GetComponent<CarAudio>().HornLevel < 0.01f, car.GetComponent<CarAudio>().HornLevel);
            yield return Hold(0.1f, Key.R);
            yield return Hold(0.3f);
            Check("R: возврат на трассу", Vector3.Distance(car.transform.position, session.path.Point(session.path.NearestIndex(car.transform.position))) < 3f, car.SpeedKmh);
            session.GoTo(Area.Drift);
            yield return Hold(0.3f);
            Check("дрифт-трасса", session.NearestTrack() == session.driftCourse.Path && car.SpeedKmh < 1f, 0f);
            yield return Hold(2.5f, Key.W);
            Check("разгон на дрифт-трассе", car.SpeedKmh > 15f, car.SpeedKmh);
            session.GoTo(Area.City);
            yield return Hold(0.2f);
            Check("город", session.Place == Area.City && car.GroundedWheels == 4, 0f);
            yield return Hold(2.5f, Key.W);
            Check("в городе едет", car.SpeedKmh > 15f, car.SpeedKmh);
            yield return Hold(0.1f, Key.R);
            yield return Hold(0.3f);
            Check("R в городе: на своей полосе", session.Place == Area.City && car.SpeedKmh < 1f, car.transform.position.z);
            session.GoTo(Area.Rally);
            yield return Hold(0.2f);
            Check("ралли", session.Place == Area.Rally && car.GroundedWheels == 4, car.transform.position.y);
            yield return Hold(3f, Key.W);
            Check("на грунте едет", car.SpeedKmh > 15f, car.SpeedKmh);
            yield return Hold(0.1f, Key.R);
            yield return Hold(0.3f);
            Check("R в ралли: на дороге", session.Place == Area.Rally && car.SpeedKmh < 1f && Vector3.Distance(car.transform.position, session.rally.path.Point(session.rally.path.NearestIndex(car.transform.position))) < 4f, car.transform.position.y);
            session.GoTo(Area.Ground);
            yield return Hold(0.2f);
            Check("снова полигон", session.NearestTrack() == session.path, 0f);
            yield return Hold(0.1f, Key.Escape);
            Check("Esc: пауза", session.hud.Paused && Time.timeScale == 0f, 0f);
            Debug.Log($"[KEYS] ошибок: {failures}");
            Application.Quit();
        }

        private void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        private IEnumerator Hold(float seconds, params Key[] keys)
        {
            Press(keys);
            yield return new WaitForSecondsRealtime(seconds);
            Press();
            yield return null;
        }

        private void Check(string what, bool good, float value)
        {
            if (!good) failures++;
            Debug.Log($"[KEYS] {(good ? "ОК" : "ОШИБКА")} {what} ({value:0.0})");
        }

        // Время кадра без окна: рисуем в текстуру и ждём, пока видеокарта закончит.
        private IEnumerator GpuTest()
        {
            // Иначе AutoQuality может вернуть VSync после Start или при смене уровня.
            GameOptions.Set(GameOptions.Find("vsync"), 0);
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var small = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var request = new RenderPipeline.StandardRequest { destination = target };
            var batches = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            var passes = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            var triangles = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            yield return new WaitForSeconds(6f);
            var pilot = session.car.GetComponent<AutoPilot>();
            foreach (string place in new[] { "полигон, закат", "ралли, день", "город, день", "город, ночь" })
            for (int step = place.StartsWith("полигон") ? 0 : 1; step < GameOptions.LevelNames.Length + (place.StartsWith("город") ? 4 : 0); step++)
            {
                // В городе после обычных уровней — ультра без живых отражений и с ними по очереди: видно, сколько они стоят.
                int level = Mathf.Min(step, GameOptions.LevelNames.Length - 1), extra = step - GameOptions.LevelNames.Length;
                GameOptions.SetLevel(level);
                if (extra >= 0) GameOptions.Set(GameOptions.Find("mirror"), extra % 2 == 0 ? 0 : 2);
                if (!place.StartsWith("полигон") && step == 1)
                {
                    pilot.enabled = false;
                    session.GoTo(place.StartsWith("город") ? Area.City : Area.Rally);
                    if (session.Place == Area.Rally) session.car.PlaceRolling(session.rally.path.Point(420) + Vector3.up * 0.1f, Quaternion.LookRotation(session.rally.path.Direction(420)), 0f);
                    session.car.throttle = 0f;
                    session.car.brake = 1f;
                    session.dayTime.Choose(place.EndsWith("ночь") ? 2 : 0);
                    yield return new WaitForSeconds(2f);
                }
                float start = 0f;
                for (int frame = -20; frame < 120; frame++)
                {
                    if (frame == 0) start = Time.realtimeSinceStartup;
                    RenderPipeline.SubmitRenderRequest(view, request);
                    RenderTexture.active = target;
                    small.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    yield return null;
                }
                float average = (Time.realtimeSinceStartup - start) / 120f;
                Debug.Log($"[GPU] {place}, {GameOptions.LevelNames[level]}{(extra < 0 ? "" : extra % 2 == 0 ? " без отражений" : " с отражениями")}: {average * 1000f:0.0} мс, примерно {1f / average:0} FPS, вызовов {batches.LastValue}, проходов {passes.LastValue}, треугольников {triangles.LastValue / 1000} тыс.");
            }
            Application.Quit();
        }

        private IEnumerator Benchmark()
        {
            GameOptions.Set(GameOptions.Find("vsync"), 0);
            yield return new WaitForSeconds(5f);
            int frames = 0;
            float time = 0f, slowest = 0f;
            while (time < 60f)
            {
                yield return null;
                frames++;
                time += Time.unscaledDeltaTime;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            }
            string report = $"{SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, {GameOptions.LevelName}: "
                            + $"средний FPS {frames / time:0}, самый долгий кадр {slowest * 1000f:0} мс";
            File.AppendAllText(Path.Combine(Application.dataPath, "..", "benchmark.txt"), report + Environment.NewLine);
            Application.Quit();
        }
    }
}
