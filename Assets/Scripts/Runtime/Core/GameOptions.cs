using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexRacing
{
    // Один параметр игры: варианты, значения для уровней графики и то, что он меняет.
    public class GameOption
    {
        public string id, group, title, hint;
        public string[] names;
        public int[] levels;            // вариант для «Низко, Средне, Высоко, Ультра». Нет — параметр от уровня не зависит
        public int standard;            // вариант при первом запуске, если от уровня не зависит
        public Action<int> apply;
        public Func<bool> works;        // при других настройках параметр может ни на что не влиять

        public int Value { get; internal set; }
        public string ValueName => names[Value];

        // Раньше эти эффекты настраивались отдельно. Уровень задаёт только их начальное значение.
        internal bool Personal => id == "blur" || id == "bloom";
        internal bool Chosen { get; set; }
        internal bool FollowsLevel => levels != null && !Chosen;
    }

    // Все параметры графики и экрана. Экран параметров строится по этому списку сам.
    public static class GameOptions
    {
        public const string Game = "Игра", Picture = "Графика", Effects = "Тени и эффекты", Display = "Экран", Panels = "Приборы", Control = "Управление";
        public static readonly string[] LevelNames = { "Низко", "Средне", "Высоко", "Ультра" };

        // Уровень, которому соответствуют все параметры сразу. −1 — игрок подобрал своё.
        public static int Level
        {
            get
            {
                for (int level = 0; level < LevelNames.Length; level++)
                    if (All.All(o => !o.FollowsLevel || o.Value == o.levels[level])) return level;
                return -1;
            }
        }
        public static string LevelName => Auto ? "Авто" : Level < 0 ? "Своя" : LevelNames[Level];

        // Качество подбирает AutoQuality. Стоит само, пока игрок не выберет своё.
        public static bool Auto { get; private set; }
        public static int DeviceLevel { get; private set; }

        // Готовые числа для тех, кто рисует: дым, фонари, камера.
        public static float SmokeRate { get; private set; } = 1f;
        public static float LampReach { get; private set; } = 230f;
        public static float TrafficLightReach { get; private set; } = 85f;
        public static bool ClearCoat { get; private set; } = true;
        public static float FieldOfView { get; private set; }
        public static float Brightness { get; private set; }
        public static float SteeringSpeed { get; private set; } = 1f;
        public static float SteeringHelp { get; private set; } = 1.25f;
        public static float DriftSteering { get; private set; } = 1f;
        public static bool Arcade { get; private set; }
        public static int DayPart { get; private set; } = 1;          // день, закат, ночь
        public static bool ManualGearbox { get; private set; }
        public static bool Ghosts { get; private set; }             // соперники проезжают насквозь
        public static bool StartHelp { get; private set; } = true;    // без пробуксовки с места
        public static int AbsMode { get; private set; }               // 0 — как в настройке машины, 1 — включено, 2 — выключено
        public static int TractionMode { get; private set; }
        public static int StabilityMode { get; private set; }
        public static bool Telemetry { get; private set; }
        private static readonly string[] OwnOnOff = { "Как у машины", "Включено", "Выключено" };
        public const int DetailLayer = 10;                  // мелочь, которую вдали не рисуем
        public const int PoleLayer = 11;                    // фонари и светофоры: видны издалека, но тоже сбиваются
        public const int PropMask = 1 << DetailLayer | 1 << PoleLayer;
        public static float DetailReach { get; private set; } = 350f;
        public static bool HeadlightShadows { get; private set; }
        public static bool ShowFps { get; private set; }
        public static int Mirror { get; private set; } = 2;     // отражения домов на кузове: 0 — нет, 1 — изредка, 2 — всё время
        private static bool blurOn, blurHeld;
        public static bool ShowMap { get; private set; } = true;
        public static bool DragCamera { get; private set; } = true;     // в драге камера следит за соперником
        public static bool PhotoFinish { get; private set; } = true;    // снимок с линии после плотного финиша
        public static bool ShowTiming { get; private set; }     // замер разгона слева вверху
        public static int DriftPoints { get; private set; } = 1; // 0 — никогда, 1 — на дрифт-трассе и с конфигом для дрифта, 2 — всегда
        public static int AssistIcons { get; private set; } = 2; // 0 — нет, 1 — только когда помогают, 2 — всегда
        public static bool Clean { get; private set; }          // на экране только машина и дорога
        public static int TrafficCount { get; private set; }
        public static float TrafficReach { get; private set; } = 230f;   // м: чем плотнее поток, тем ближе он держится
        public static int RoadMirror { get; private set; } = 2;      // 0 — сухая дорога
        public static event Action Changed;

        private const string LevelKey = "graphics-level", AutoKey = "graphics-auto", Prefix = "option-";
        // Снимок при выходе из «Авто» не должен превращаться в личный выбор эффекта.
        private static string LevelOptionKey(GameOption option) => (option.Personal ? "graphics-snapshot-" : Prefix) + option.id;
        private static UniversalRenderPipelineAsset pipeline;
        private static UniversalAdditionalCameraData cameraData;
        private static Volume volume;
        private static Light sun;
        private static Camera view;

        private static readonly float[] Scales = { 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f, 1.25f, 1.5f };
        private static readonly int[] Limits = { -1, 30, 60, 75, 90, 120, 144, 165, 240 };

        public static readonly GameOption[] All =
        {
            new GameOption { id = "driving", group = Game, title = "Вождение", hint = "Аркада — машина цепкая и послушная, дрифт лёгкий и долгий. Реализм — настоящие шины, ошибок не прощает",
                names = new[] { "Аркада", "Реализм" }, standard = DemoRun.Realism ? 1 : 0, apply = i => Arcade = i == 0 },
            new GameOption { id = "time", group = Game, title = "Время суток", hint = "Ночью и на закате горят фонари, витрины и фары",
                names = new[] { "День", "Закат", "Ночь" }, standard = 1, apply = i => DayPart = i },
            new GameOption { id = "gearbox", group = Game, title = "Коробка передач", hint = "С ручной передачи переключаешь сам. На ходу коробку меняет клавиша из раздела «Клавиши»",
                names = new[] { "Автомат", "Ручная" }, apply = i => ManualGearbox = i == 1 },
            new GameOption { id = "ghosts", group = Game, title = "Соперники-призраки", hint = "Машины проезжают друг сквозь друга, столкновений нет. Работает во всех заездах и в сюжете, в дрифте включено всегда",
                names = new[] { "Нет", "Да" }, apply = i => Ghosts = i == 1 },
            new GameOption { id = "traffic", group = Game, title = "Машины в городе", hint = "Сколько машин ездит вокруг. Нагружает и процессор, и видеокарту",
                names = new[] { "Нет", "Мало", "Обычно", "Много" }, standard = 2, apply = i => { TrafficCount = new[] { 0, 12, 28, 72 }[i]; TrafficReach = new[] { 230f, 230f, 210f, 175f }[i]; } },

            new GameOption { id = "dragCamera", group = Game, title = "Камера в драге", hint = "Пока соперник рядом, камера отходит вбок так, чтобы видеть обе машины",
                names = new[] { "Обычная", "За соперником" }, standard = 1, apply = i => DragCamera = i == 1 },
            new GameOption { id = "photoFinish", group = Game, title = "Фотофиниш", hint = "Если машины пересекли черту вплотную, перед итогами показан снимок с линии финиша",
                names = new[] { "Нет", "Есть" }, standard = 1, apply = i => PhotoFinish = i == 1 },

            new GameOption { id = "start", group = Control, title = "Старт без пробуксовки", hint = "Есть — машина сама дозирует газ на старте. Нет — колёса срываются с места, дымят и теряют время",
                names = new[] { "Нет", "Есть" }, standard = 1, apply = i => StartHelp = i == 1 },
            new GameOption { id = "abs", group = Control, title = "ABS", hint = "Не даёт колёсам заблокироваться на торможении", names = OwnOnOff, apply = i => AbsMode = i },
            new GameOption { id = "traction", group = Control, title = "Контроль тяги (TCS)", hint = "Убирает газ, когда ведущие колёса буксуют на ходу", names = OwnOnOff, apply = i => TractionMode = i },
            new GameOption { id = "stability", group = Control, title = "Стабилизация (ESP)", hint = "Подтормаживает колесо, когда машину начинает разворачивать", names = OwnOnOff, apply = i => StabilityMode = i },
            new GameOption { id = "scale", group = Picture, title = "Чёткость изображения", hint = "Сильнее всего влияет на FPS: меньше 100% быстрее, больше 100% чётче, чем экран",
                names = Scales.Select(s => $"{s * 100f:0}%").ToArray(), levels = new[] { 1, 3, 5, 5 }, apply = _ => ApplyScale() },
            new GameOption { id = "upscale", group = Picture, title = "Улучшение при низкой чёткости", hint = "Работает, когда чёткость меньше 100%. FSR быстрее, STP аккуратнее и сам сглаживает края",
                names = new[] { "Простое", "FSR", "STP" }, levels = new[] { 1, 1, 0, 0 }, works = () => Scales[Get("scale")] < 1f,
                apply = _ => ApplyEdges() },
            new GameOption { id = "edges", group = Picture, title = "Сглаживание краёв", hint = "TAA мягче всех, SMAA чётче, FXAA самое быстрое",
                names = new[] { "Нет", "FXAA", "SMAA", "TAA" }, levels = new[] { 1, 1, 2, 2 }, works = () => !Stp, apply = _ => ApplyEdges() },
            new GameOption { id = "msaa", group = Picture, title = "Сглаживание машин и оград (MSAA)", hint = "Ровные края машины и ограждений. С TAA и STP не нужно",
                names = new[] { "Нет", "2×", "4×", "8×" }, levels = new[] { 0, 0, 2, 2 }, works = () => !Temporal, apply = _ => ApplyEdges() },
            new GameOption { id = "coat", group = Picture, title = "Лак на кузове", hint = "Дополнительный блик на краске игрока и соперников. Базовые отражения остаются и без лака",
                names = new[] { "Нет", "Есть" }, levels = new[] { 0, 0, 1, 1 }, apply = i => ClearCoat = i == 1 },
            new GameOption { id = "textures", group = Picture, title = "Качество текстур", hint = "Меньше — экономит память видеокарты",
                names = new[] { "Низкое", "Среднее", "Полное" }, levels = new[] { 1, 2, 2, 2 }, apply = i => QualitySettings.globalTextureMipmapLimit = 2 - i },
            new GameOption { id = "aniso", group = Picture, title = "Чёткость дороги вдали", hint = "Анизотропная фильтрация. Почти ничего не стоит",
                names = new[] { "Нет", "4×", "8×", "16×" }, levels = new[] { 1, 2, 3, 3 }, apply = ApplyAniso },
            new GameOption { id = "detail", group = Picture, title = "Детализация вдали", hint = "Как далеко видны мелкие предметы, подробные модели деревьев и других машин",
                names = new[] { "Мало", "Средне", "Много", "Все" }, levels = new[] { 0, 1, 2, 3 },
                apply = i =>
                {
                    DetailReach = new[] { 120f, 200f, 350f, 600f }[i];
                    // При штатном PC-значении 2 даже небольшие на экране машины получают ближнюю сетку.
                    QualitySettings.lodBias = new[] { 1f, 1.35f, 2f, 2f }[i];
                    var distances = new float[32]; // ноль — до самого горизонта
                    distances[DetailLayer] = new[] { 90f, 140f, 220f, 320f }[i];
                    distances[PoleLayer] = new[] { 260f, 380f, 520f, 700f }[i];
                    view.layerCullDistances = distances;
                    // Тень урны за сто метров не разглядеть, а рисовать её приходится заново в каждом слое теней.
                    if (RenderSettings.sun != null)
                    {
                        var shadows = new float[32];
                        shadows[DetailLayer] = new[] { 25f, 35f, 50f, 70f }[i];
                        shadows[PoleLayer] = new[] { 45f, 70f, 100f, 140f }[i];
                        RenderSettings.sun.layerShadowCullDistances = shadows;
                    }
                } },

            new GameOption { id = "shadows", group = Effects, title = "Качество теней", hint = "Чёткость теней от солнца и ламп",
                names = new[] { "Без теней", "Низкое", "Среднее", "Высокое", "Ультра" }, levels = new[] { 1, 2, 3, 4 }, apply = ApplyShadows },
            new GameOption { id = "shadowDistance", group = Effects, title = "Дальность теней", hint = "До какого расстояния видны тени",
                names = new[] { "45 м", "80 м", "140 м", "220 м", "320 м" }, levels = new[] { 0, 1, 2, 3 }, works = () => Get("shadows") > 0,
                apply = i => pipeline.shadowDistance = new[] { 45f, 80f, 140f, 220f, 320f }[i] },
            new GameOption { id = "headlightShadows", group = Effects, title = "Тени от фар", hint = "Видны ночью: конусы и столбы отбрасывают тень",
                names = new[] { "Нет", "Есть" }, levels = new[] { 0, 0, 1, 1 }, works = () => Get("shadows") > 0, apply = i => HeadlightShadows = i == 1 && Get("shadows") > 0 },
            new GameOption { id = "occlusion", group = Effects, title = "Мягкие тени в углах (SSAO)", hint = "Мягкая тень под машиной и в стыках",
                names = new[] { "Нет", "Простое", "Полное" }, levels = new[] { 0, 0, 1, 2 }, apply = ApplyOcclusion },
            new GameOption { id = "smoke", group = Effects, title = "Дым из-под шин", hint = "Больше клубов из-под шин. Заметно нагружает в дрифте",
                names = new[] { "Мало", "Средне", "Много", "Очень много" }, levels = new[] { 0, 1, 2, 3 },
                apply = i => SmokeRate = new[] { 0.4f, 0.7f, 1f, 1.25f }[i] },
            new GameOption { id = "lamps", group = Effects, title = "Свет фонарей вдали", hint = "Дальность фонарей вдоль трассы. На низких уровнях фары машин потока освещают дорогу только вблизи",
                names = new[] { "90 м", "150 м", "230 м", "320 м" }, levels = new[] { 0, 1, 2, 3 },
                apply = i =>
                {
                    LampReach = new[] { 90f, 150f, 230f, 320f }[i];
                    TrafficLightReach = new[] { 40f, 60f, 85f, 85f }[i];
                } },
            new GameOption { id = "blur", group = Effects, title = "Размытие на скорости", hint = "Смазывает дорогу, машина остаётся резкой",
                names = new[] { "Нет", "Слабое", "Сильное" }, levels = new[] { 0, 0, 1, 1 },
                apply = i => Effect<MotionBlur>(e => { blurOn = i > 0; e.active = blurOn && !blurHeld; e.intensity.Override(i == 2 ? 0.34f : 0.18f); e.clamp.Override(0.03f); }) },
            new GameOption { id = "bloom", group = Effects, title = "Сияние огней", hint = "Ореол вокруг фар, солнца и огня",
                names = new[] { "Нет", "Есть", "Сильное" }, levels = new[] { 0, 1, 1, 1 },
                apply = i => Effect<Bloom>(e => { e.active = i > 0; e.intensity.Override(i == 2 ? 0.8f : 0.35f); }) },
            new GameOption { id = "vignette", group = Effects, title = "Тёмные края кадра", hint = "Как в кино. Выключи, если мешает",
                names = new[] { "Нет", "Есть" }, standard = 1, apply = i => Effect<Vignette>(e => e.active = i == 1) },

            new GameOption { id = "mirror", group = Effects, title = "Отражения города на машине", hint = "В городе лак отражает улицу вокруг, а не только небо",
                names = new[] { "Нет", "Раз в секунду", "Всегда" }, levels = new[] { 0, 0, 2, 2 }, apply = i => Mirror = i },
            new GameOption { id = "wet", group = Effects, title = "Отражения на дороге", hint = "Ночью дорога чуть влажная, в ней видны огни, витрины и машины",
                names = new[] { "Нет", "Простые", "Чёткие", "Ультра" }, levels = new[] { 0, 1, 2, 3 }, apply = i => RoadMirror = i },

            new GameOption { id = "vsync", group = Display, title = "Вертикальная синхронизация", hint = "Кадр не рвётся, но FPS не выше частоты монитора",
                names = new[] { "Выключена", "Включена", "Через кадр" }, standard = 1, apply = i => QualitySettings.vSyncCount = i },
            new GameOption { id = "limit", group = Display, title = "Ограничение FPS", hint = "Работает, когда вертикальная синхронизация выключена",
                names = Limits.Select(l => l < 0 ? "Без предела" : l.ToString()).ToArray(), works = () => Get("vsync") == 0,
                apply = i => Application.targetFrameRate = Limits[i] },
            new GameOption { id = "map", group = Panels, title = "Миникарта", hint = "Дорога вокруг, соперники и поток",
                names = new[] { "Скрыта", "Показана" }, standard = 1, apply = i => ShowMap = i == 1 },
            new GameOption { id = "clean", group = Panels, title = "Чистый экран", hint = "Прячет всё: спидометр, карту, счёт и подсказки. Остаются машина и дорога, удобно для видео",
                names = new[] { "Нет", "Да" }, apply = i => Clean = i == 1 },
            new GameOption { id = "timing", group = Panels, title = "Замер разгона", hint = "Панель слева вверху: конфиг, время до 100 км/ч и на 402 метрах",
                names = new[] { "Скрыт", "Показан" }, apply = i => ShowTiming = i == 1 },
            new GameOption { id = "driftPoints", group = Panels, title = "Очки дрифта", hint = "«На дрифте» — на дрифт-трассе или когда выбран конфиг для дрифта",
                names = new[] { "Скрыты", "На дрифте", "Везде" }, standard = 1, apply = i => DriftPoints = i },
            new GameOption { id = "assists", group = Panels, title = "Значки помощников", hint = "ABS, тяга, занос и азот внизу слева",
                names = new[] { "Скрыты", "В работе", "Всегда" }, standard = 2, apply = i => AssistIcons = i },
            new GameOption { id = "telemetry", group = Panels, title = "Телеметрия", hint = "Температура и прижим каждой шины, перегрузка и угол заноса",
                names = new[] { "Скрыта", "Показана" }, apply = i => Telemetry = i == 1 },
            new GameOption { id = "fps", group = Panels, title = "Счётчик FPS", hint = "Цифры в углу экрана",
                names = new[] { "Скрыт", "Показан" }, apply = i => ShowFps = i == 1 },
            new GameOption { id = "view", group = Display, title = "Угол обзора камеры", hint = "Шире — больше видно и сильнее чувство скорости",
                names = new[] { "−10°", "−5°", "Обычный", "+5°", "+10°", "+15°", "+20°" }, standard = 2, apply = i => FieldOfView = (i - 2) * 5f },
            new GameOption { id = "brightness", group = Display, title = "Яркость", hint = "Если ночь слишком тёмная или день слепит",
                names = new[] { "−3", "−2", "−1", "0", "+1", "+2", "+3" }, standard = 3, apply = i => Brightness = (i - 3) * 0.2f },

            new GameOption { id = "help", group = Control, title = "Помощь рулём", hint = "Полная — машина сама ловит занос и держит угол. Без помощи клавиша просто крутит колёса",
                names = new[] { "Нет", "Половина", "Полная" }, standard = 2, works = () => Get("driving") == 1, apply = i => SteeringHelp = new[] { 0f, 0.6f, 1.25f }[i] },
            new GameOption { id = "steering", group = Control, title = "Скорость руля", hint = "Как быстро поворачиваются колёса, когда держишь клавишу",
                names = new[] { "60%", "80%", "100%", "120%", "140%" }, standard = 2, apply = i => SteeringSpeed = 0.6f + i * 0.2f },
            new GameOption { id = "driftSteering", group = Control, title = "Скорость руля в заносе", hint = "Меньше — плавнее меняется угол. Больше — резче перекладки",
                names = new[] { "60%", "80%", "100%", "130%", "160%", "200%" }, standard = 2,
                apply = i => DriftSteering = new[] { 0.6f, 0.8f, 1f, 1.3f, 1.6f, 2f }[i] }
        };

        private static int Get(string id) => Find(id).Value;
        public static GameOption Find(string id) => Array.Find(All, o => o.id == id);
        private static bool Stp => Get("upscale") == 2 && Scales[Get("scale")] < 1f;
        private static bool Temporal => Stp || Get("edges") == 3;

        // Проверки без человека берут стандартные значения и ничего не сохраняют.
        public static void Load(Camera camera, Volume sceneVolume, Light sceneSun)
        {
            pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            view = camera;
            cameraData = camera.GetUniversalAdditionalCameraData();
            volume = sceneVolume;
            sun = sceneSun;
            squeeze = 1f;
            DeviceLevel = DefaultLevel();
            // Раньше «Авто» не было. Кто настраивал графику по одному параметру, у того она останется своей.
            Auto = DemoRun.Active ? DemoRun.AutoGraphics : PlayerPrefs.GetInt(AutoKey,
                All.Any(o => o.levels != null && !o.Personal && PlayerPrefs.HasKey(Prefix + o.id)) ? 0 : 1) == 1;
            int level = Mathf.Clamp(DemoRun.Active ? DeviceLevel : PlayerPrefs.GetInt(LevelKey, DeviceLevel), 0, LevelNames.Length - 1);
            foreach (GameOption option in All)
            {
                option.Chosen = option.Personal && !DemoRun.Active && PlayerPrefs.HasKey(Prefix + option.id);
                int value = option.levels != null ? option.levels[level] : option.standard;
                if (!DemoRun.Active && (!Auto || !option.FollowsLevel))
                    value = PlayerPrefs.GetInt(option.FollowsLevel ? LevelOptionKey(option) : Prefix + option.id, value);
                option.Value = Mathf.Clamp(value, 0, option.names.Length - 1);
            }
            ApplyAll();
        }

        public static void Set(GameOption option, int value)
        {
            if (option.Personal) option.Chosen = true;
            if (Auto && option.FollowsLevel) LeaveAuto();
            option.Value = Mathf.Clamp(value, 0, option.names.Length - 1);
            ApplyAll(); // параметры зависят друг от друга, а применяются мгновенно
            if (DemoRun.Active) return;
            PlayerPrefs.SetInt(Prefix + option.id, option.Value);
            PlayerPrefs.Save();
        }

        // Следующее значение одного параметра прямо на ходу: остальные не трогаем, чтобы кадр не споткнулся.
        public static void Switch(string id)
        {
            GameOption option = Find(id);
            int next = (option.Value + 1) % option.names.Length;
            if (option.levels != null) { Set(option, next); return; }
            option.Value = next;
            option.apply(option.Value);
            Changed?.Invoke();
            if (DemoRun.Active) return;
            PlayerPrefs.SetInt(Prefix + id, option.Value);
            PlayerPrefs.Save();
        }

        // Игрок взялся за параметр сам: дальше всё остаётся таким, как сейчас на экране.
        private static void LeaveAuto()
        {
            Auto = false;
            squeeze = 1f;
            if (DemoRun.Active) return;
            PlayerPrefs.SetInt(AutoKey, 0);
            foreach (GameOption option in All)
                if (option.FollowsLevel) PlayerPrefs.SetInt(LevelOptionKey(option), option.Value);
        }

        public static void SetAuto()
        {
            Auto = true;
            Changed?.Invoke();
            if (DemoRun.Active) return;
            PlayerPrefs.SetInt(AutoKey, 1);
            PlayerPrefs.Save();
        }

        // «Авто»: от «Ультра» вниз на включённые шаги. Применяем только то, что изменилось, чтобы кадр не споткнулся.
        public static void Tune(bool[] steps)
        {
            var before = Array.ConvertAll(All, o => o.Value);
            foreach (GameOption option in All)
                if (option.FollowsLevel) option.Value = option.levels[LevelNames.Length - 1];
            for (int i = 0; i < steps.Length; i++)
                if (steps[i])
                    foreach ((string id, int value) in AutoQuality.Steps[i].sets)
                    {
                        GameOption option = Find(id);
                        if (!option.FollowsLevel) continue;
                        // Чёткость ниже полной: тогда и растягивать её надо как следует.
                        option.Value = id == "upscale" ? value : Mathf.Min(option.Value, value);
                    }
            bool changed = false;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Value != before[i]) { All[i].apply(All[i].Value); changed = true; }
            if (!changed) return;
            ApplyEdges();
            Find("headlightShadows").apply(Get("headlightShadows"));
            Changed?.Invoke();
        }

        public static void SetLevel(int level)
        {
            Auto = false;
            squeeze = 1f;
            foreach (GameOption option in All)
                if (option.FollowsLevel) option.Value = option.levels[level];
            foreach (GameOption option in All)
                if (option.FollowsLevel) option.apply(option.Value);
            Changed?.Invoke();
            if (DemoRun.Active) return;
            PlayerPrefs.SetInt(AutoKey, 0);
            PlayerPrefs.SetInt(LevelKey, level);
            foreach (GameOption option in All)
                if (option.FollowsLevel) PlayerPrefs.DeleteKey(LevelOptionKey(option));
            PlayerPrefs.Save();
        }

        private static void ApplyAll()
        {
            foreach (GameOption option in All) option.apply(option.Value);
            Changed?.Invoke();
        }

        // --- Что именно меняется ---

        // «Авто» временно поджимает чёткость поверх настройки, когда кадры начинают проседать.
        private static float squeeze = 1f;
        public static float Squeeze
        {
            get => squeeze;
            set
            {
                if (Mathf.Approximately(squeeze, value)) return;
                squeeze = value;
                ApplyScale();
            }
        }

        private static void ApplyScale() => pipeline.renderScale = Mathf.Max(0.5f, Scales[Get("scale")] * squeeze);

        // STP и TAA собирают картинку из нескольких кадров, поэтому MSAA при них выключаем.
        private static void ApplyEdges()
        {
            pipeline.upscalingFilter = new[] { UpscalingFilterSelection.Auto, UpscalingFilterSelection.FSR, UpscalingFilterSelection.STP }[Get("upscale")];
            if (Get("upscale") == 2 && !Stp) pipeline.upscalingFilter = UpscalingFilterSelection.Auto;
            pipeline.msaaSampleCount = Temporal ? 1 : 1 << Get("msaa");
            cameraData.antialiasing = Temporal ? AntialiasingMode.TemporalAntiAliasing
                : new[] { AntialiasingMode.None, AntialiasingMode.FastApproximateAntialiasing, AntialiasingMode.SubpixelMorphologicalAntiAliasing }[Get("edges")];
        }

        private static void ApplyAniso(int value)
        {
            QualitySettings.anisotropicFiltering = value == 0 ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
            int samples = new[] { 1, 4, 8, 16 }[value];
            Texture.SetGlobalAnisotropicFilteringLimits(samples, samples);
        }

        private static void ApplyShadows(int value)
        {
            int[] size = { 1024, 1024, 2048, 2048, 4096 };
            pipeline.mainLightShadowmapResolution = size[value];
            pipeline.additionalLightsShadowmapResolution = Mathf.Max(2048, size[value]);
            // Четвёртый слой заставляет ещё раз рисовать весь город, а на вид ничего не меняет.
            pipeline.shadowCascadeCount = value <= 1 ? 1 : value == 2 ? 2 : 3;
            pipeline.cascade3Split = new Vector2(0.075f, 0.28f);
            sun.shadows = value == 0 ? LightShadows.None : value == 1 ? LightShadows.Hard : LightShadows.Soft;
            sun.GetUniversalAdditionalLightData().softShadowQuality = value >= 3 ? SoftShadowQuality.Medium : SoftShadowQuality.Low;     // самое мягкое стоит десятую часть кадра
        }

        // Качество затенения URP наружу не отдаёт, поэтому поля меняем через отражение.
        private static void ApplyOcclusion(int value)
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (ScriptableRendererData data in pipeline.rendererDataList)
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                {
                    feature.SetActive(value > 0);
                    object settings = feature.GetType().GetField("m_Settings", hidden)?.GetValue(feature);
                    settings?.GetType().GetField("Downsample", hidden)?.SetValue(settings, value == 1);
                }
        }

        // Кадр сменился скачком: размытие приняло бы его за огромную скорость.
        public static void HoldBlur(bool hold)
        {
            blurHeld = hold;
            if (volume != null) Effect<MotionBlur>(e => e.active = blurOn && !hold);
        }

        private static void Effect<T>(Action<T> change) where T : VolumeComponent
        {
            if (volume.profile.TryGet(out T effect)) change(effect);
        }

        private static int DefaultLevel()
        {
            string gpu = SystemInfo.graphicsDeviceName;
            bool integrated = gpu.Contains("Intel") && !gpu.Contains("Arc") || gpu.Contains("Radeon") && !gpu.Contains("RX") && !gpu.Contains("Pro");
            if (integrated) return 0;
            return SystemInfo.graphicsMemorySize < 3500 ? 1 : SystemInfo.graphicsMemorySize < 5500 ? 2 : 3;
        }
    }
}
