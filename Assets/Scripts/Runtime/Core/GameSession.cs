using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    public enum Area { Ground, Drift, City, Rally, Pass, Forest, Country }

    [System.Serializable]
    public class District
    {
        public string title;
        public Vector3 place;
    }

    // Общие клавиши и текущая настройка машины.
    public class GameSession : MonoBehaviour
    {
        public Vehicle car;
        public KeyboardDriver driver;
        public TrackPath path;
        public ChaseCamera chaseCamera;
        public PerformanceMeter meter;
        public Hud hud;
        public GarageScreen garage;
        public DriftCourse driftCourse;
        public DriftScore drift;
        public DriftHud driftHud;
        public DayTime dayTime;
        public GarageRoom room;
        public MainMenu menu;
        public RaceControl race;
        public City city;
        public Rally rally;
        public Course[] courses;       // всё, где можно ехать на время и гоняться
        public TrackPath[] links;      // дороги, которые соединяют места между собой
        public TrackPath dragway;                    // прямая для драга
        public District[] districts;   // подписи на карте
        public Replay replay;
        public PhotoMode photo;
        public Font numberFont;
        public UnityEngine.UIElements.UIDocument document;

        public CarInfo Info { get; private set; }
        public CarSpec Stock => Info.Stock;
        public CarSetup[] Presets => Info.Presets;
        public CarSetup Setup { get; private set; }
        public string CarId => Info.id;

        private const string VolumeKey = "volume";
        private CarVisual visual;
        private OptionsPanel options;
        private RacePanel racePanel;
        private CreditsPanel credits;
        private OnlinePanel online;
        private WorldMap map;

        public StoryMode story { get; private set; }
        public MapPlace[] Places { get; private set; }     // метки на карте и на дорогах
        public MapPlace Target { get; set; }               // куда игрок собрался: видно на миникарте
        public PlaceMarkers markers { get; private set; }
        public bool InGarageMenu => menu.IsOpen;
        private string specBeforeTuning;
        private Vector2[] tiresBeforeTuning;

        // Настройку открыли из главного меню: после неё вернёмся туда, а не за руль.
        public bool InMenu { get; private set; }

        // Игрок за рулём: ничего поверх дороги не открыто.
        public bool Driving => !(replay.IsOpen || photo.IsOpen || race.ShowResults || hud.Paused || garage.IsOpen || menu.IsOpen || OptionsOpen || PanelOnRoad);

        // Карта или условия заезда открыты прямо поверх дороги.
        private bool MapOpen => map != null && map.IsOpen;
        private bool PanelOnRoad => MapOpen || racePanel != null && racePanel.IsOpen;

        private void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            GameOptions.Load(chaseCamera.GetComponent<Camera>(), dayTime.volume, dayTime.sun);
            CarAudio.LoadVolumes();
            DemoRun.UseSeparateSaves(); // проверки не должны трогать конфиги игрока
            Info = CarLibrary.Find(DemoRun.Active ? DemoRun.CarId : PlayerPrefs.GetString("car", ""));
            SetupStore.Car = Info.id;
            visual = car.GetComponent<CarVisual>();
            story = new StoryMode(this);
        }

        private void Start()
        {
            TakeCar(Info);
            UseDriving();
            GameOptions.Changed += UseDriving;
            driver.FollowOptions = true;
            driftHud.Session = this;
            drift.NewBest += points => RecordBook.Submit(RecordBook.Drift, "drift", CarId, DisplayName(Setup), points);
            Places = MapPlace.Collect(this);
            markers = new GameObject("Place Markers").AddComponent<PlaceMarkers>();
            markers.session = this;
            hud.BuildPauseButtons(this);
            gameObject.AddComponent<AutoQuality>().session = this;
            var mirror = new GameObject("Car Mirror");
            mirror.SetActive(false);
            mirror.AddComponent<CarMirror>().session = this;
            mirror.SetActive(true);
            if (!DemoRun.Active) menu.OpenAtStart();
        }

        // В аркаде у всех больше сцепления, поэтому гонка остаётся честной.
        public static float GripBoost => GameOptions.Arcade ? 1.3f : 1f;

        private void UseDriving()
        {
            bool changed = driver.Arcade != GameOptions.Arcade;
            driver.Arcade = GameOptions.Arcade;
            car.gripBoost = GripBoost;
            if (!GameOptions.Arcade) car.arcade = false;
            if (changed && race.Kind != RaceKind.None) race.Restart();     // посреди заезда правила менять нечестно
        }

        private void OnDestroy()
        {
            GameOptions.Changed -= UseDriving;
            SaveLoadingLook();
        }

        // Цвета своей машины для гонки на экране загрузки: запускающий файл читает их до того, как поднимется игра.
        private void SaveLoadingLook()
        {
            CarLook look = (freeSetup ?? Setup)?.look;
            if (DemoRun.Active || look == null) return;
            float[] numbers = { look.paint.r, look.paint.g, look.paint.b, look.second.r, look.second.g, look.second.b,
                look.rims.r, look.rims.g, look.rims.b, look.livery > 0 ? 1f : 0f, look.wing ? 1f : 0f };
            string line = string.Join(" ", System.Array.ConvertAll(numbers, n => n.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "loading.txt"), line); }
            catch (System.IO.IOException) { }       // загрузка покажет заводские цвета
        }

        // Поверх меню открыто окно: стрелки и Enter — для него.
        public bool InMenuPanel => OptionsOpen || MapOpen || gallery != null && gallery.IsOpen || credits != null && credits.IsOpen || online != null && online.IsOpen || storyScreen != null && storyScreen.IsOpen || racePanel != null && racePanel.IsOpen;

        private bool OptionsOpen => options != null && options.IsOpen;

        // Пересесть в другую машину. У каждой свои конфиги, а последний остаётся в ней до следующего раза.
        public void ChooseCar(CarInfo next)
        {
            story.Leave();
            if (next == Info) return;
            SetupStore.SaveLast(Setup);
            race.Stop();
            Info = next;
            SetupStore.Car = next.id;
            if (!DemoRun.Active) PlayerPrefs.SetString("car", next.id);
            TakeCar(next);
            // В гараже ставим ровно: прежняя машина могла замереть на торможении, носом вниз.
            if (room.Shown) car.Place(room.transform.position, room.transform.rotation);
            else car.Place(car.transform.position, Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f));
            AfterPlacing();
        }

        // --- Машина сюжета. Свободный режим про неё не знает: его машина и конфиг возвращаются как были ---

        private CarInfo freeCar;
        private CarSetup freeSetup;

        public void SitStory(CarInfo info, CarSetup setup)
        {
            if (freeCar == null)
            {
                freeCar = Info;
                freeSetup = Setup;
            }
            // Цвет берём из свободного режима: там его и меняют.
            SetupStore.Car = info.id;
            CarSetup last = info == freeCar ? freeSetup : SetupStore.LoadLast();
            setup.look = (last ?? info.FreshSetup()).look.Copy();
            SetupStore.Car = freeCar.id;
            Seat(info, setup);
        }

        public void LeaveStory()
        {
            if (freeCar == null) return;
            CarInfo info = freeCar;
            CarSetup setup = freeSetup;
            freeCar = null;
            freeSetup = null;
            Seat(info, setup);
            dayTime.Choose(GameOptions.DayPart, false);
        }

        private void Seat(CarInfo info, CarSetup setup)
        {
            bool other = info != Info;
            Info = info;
            if (other)
            {
                visual.UseModel(info.id);
                chaseCamera.Info = info;
            }
            replay.Clear();
            Use(setup, false);
            if (!other) return;
            if (room.Shown) car.Place(room.transform.position, room.transform.rotation);
            AfterPlacing();
        }

        public void StepCar(int step) =>
            ChooseCar(CarLibrary.All[(System.Array.IndexOf(CarLibrary.All, Info) + step + CarLibrary.All.Length) % CarLibrary.All.Length]);

        private void TakeCar(CarInfo info)
        {
            visual.UseModel(info.id);
            replay.Clear();
            chaseCamera.Info = info;
            Use(SetupStore.LoadLast() ?? info.FreshSetup(), false);
        }

        private void Update()
        {
            Cursor.visible = replay.IsOpen || photo.IsOpen || race.ShowResults || hud.Paused || garage.IsOpen || menu.IsOpen || OptionsOpen || PanelOnRoad;
            // За рулём указатель спрятан и закреплён: камеру можно крутить сколько угодно, он не уйдёт за край окна.
            Cursor.lockState = Cursor.visible || DemoRun.Active ? CursorLockMode.None : CursorLockMode.Locked;
            Keyboard keys = Keyboard.current;
            if (keys == null || keys.altKey.isPressed) return; // Alt+Tab и Alt+F4 — не для игры

            if (photo.IsOpen)
            {
                photo.Keys(keys);
                return;
            }
            if (replay.IsOpen)
            {
                replay.Keys(keys);
                return;
            }
            if (gallery != null && gallery.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) gallery.Back();
                return;
            }
            if (credits != null && credits.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) credits.Close();
                return;
            }
            if (online != null && online.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) online.Close();
                return;
            }
            if (OptionsOpen)
            {
                if (options.Listening) { options.ReadKey(keys); return; }
                if (keys.escapeKey.wasPressedThisFrame) options.Back();
                return;
            }
            if (MapOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame || Controls.Pressed(Act.Map)) map.Close();
                return;
            }
            if (storyScreen != null && storyScreen.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) storyScreen.Back();
                return;
            }
            if (racePanel != null && racePanel.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) racePanel.Close();
                return;
            }
            if (menu.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) menu.Back();
                if (Controls.Pressed(Act.Tuning) && Time.timeScale == 0f) OpenTuning();
                else if (Controls.Pressed(Act.Map) && Time.timeScale == 0f) OpenMap();
                return;
            }

            if (garage.IsOpen)
            {
                bool close = keys.escapeKey.wasPressedThisFrame || Controls.Pressed(Act.Tuning) && !garage.IsTyping;
                if (close) garage.Close();
                return;
            }

            if (Controls.Pressed(Act.Tuning))
            {
                OpenTuning();
                return;
            }
            if (Controls.Pressed(Act.Photo))
            {
                OpenPhoto();
                return;
            }
            if (Controls.Pressed(Act.Replay))
            {
                OpenReplay();
                return;
            }
            if (Controls.Pressed(Act.Map) && !race.ShowResults)
            {
                OpenMap();
                return;
            }
            if (hud.Paused && hud.PauseKeys(keys)) return;
            if (keys.escapeKey.wasPressedThisFrame) hud.SetPaused(!hud.Paused);
            if (hud.Paused) return;
            bool enter = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
            if (enter && chaseCamera.TryGetComponent(out PhotoFinish shot) && shot.Showing) shot.Skip();    // сначала закрываем снимок
            else if (race.ShowResults && enter)
            {
                if (race.Order != null && story.Last != null && story.Last.victory) BackToStory();
                else race.Restart();
                return;
            }
            if (Controls.Pressed(Act.Gearbox))
            {
                GameOptions.Switch("gearbox");
                driftHud.Say(GameOptions.ManualGearbox ? $"Коробка: ручная. {Controls.Name(Act.ShiftUp)} выше, {Controls.Name(Act.ShiftDown)} ниже" : "Коробка: автомат", UiKit.Paper, null, 2.5f);
            }
            if (markers.Here != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
            {
                OpenPlace(markers.Here);
                return;
            }
            // Упёрся в стену и жмёт газ: подсказываем, как выбраться.
            bool pushing = Controls.Held(Act.Gas) && !Controls.Held(Act.Handbrake) && race.Kind == RaceKind.None && car.Body.linearVelocity.magnitude < 0.7f;
            blocked = pushing ? blocked + Time.deltaTime : 0f;
            if (blocked > 1.5f)
            {
                blocked = -4f;
                driftHud.Say($"{Controls.Name(Act.Stop)}: сдать назад    {(HoldToReturn ? "держи " : "")}{Controls.Name(Act.Return)}: вернуться на дорогу", UiKit.Paper, null, 3f);
            }
            HoldReturn(Time.deltaTime);
            if (car.transform.position.y < -4f) ReturnToTrack();
            Swim();
        }

        // Возврат на дорогу — одним нажатием. Вариант с удержанием (случайным нажатием или вместо руля им не воспользуешься)
        // готов и выключен: включается здесь.
        public static readonly bool HoldToReturn = false;
        private const float HoldDriving = 1.7f, HoldStuck = 1f, ReturnPause = 3f;
        private float held, returnWait;
        private bool returned;                       // пока клавишу не отпустят, второй раз не сработает
        public float ReturnProgress { get; private set; }    // 0..1, для полоски на экране

        private void HoldReturn(float dt)
        {
            if (!HoldToReturn)
            {
                if (Controls.Pressed(Act.Return) && !driver.HandsOff) ReturnToTrack();
                return;
            }
            returnWait -= dt;
            bool down = Controls.Held(Act.Return) && !driver.HandsOff;
            if (!down) returned = false;
            if (!down || returned || returnWait > 0f)
            {
                held = ReturnProgress = 0f;
                return;
            }
            bool stuck = car.Body.linearVelocity.sqrMagnitude < 2f * 2f || Vector3.Angle(car.transform.up, Vector3.up) > 60f;
            float need = stuck || race.Kind == RaceKind.Drag ? HoldStuck : HoldDriving;
            held += dt;
            ReturnProgress = Mathf.Clamp01(held / need);
            if (held < need) return;
            held = ReturnProgress = 0f;
            returned = true;
            returnWait = race.Kind == RaceKind.Drag ? 1f : ReturnPause;
            ReturnToTrack();
        }

        // В воде машина вязнет. Заехала глубоко — возвращаем на дорогу.
        private float drowned;
        private void Swim()
        {
            float depth = Lake.DepthAt(car.transform.position);
            if (depth > 0.15f) car.Body.linearVelocity *= Mathf.Exp(-Time.deltaTime * Mathf.Min(depth, 1.2f) * 2.6f);
            drowned = depth > 0.8f ? drowned + Time.deltaTime : 0f;
            if (drowned < 1.1f) return;
            drowned = 0f;
            driftHud.Say("Глубоко. Машина снова на дороге", UiKit.Paper, null, 2f);
            ReturnToTrack();
        }

        private float blocked;
        // Окно свернули на ходу: ставим паузу, иначе машина поедет, как только оно вернётся.
        private void OnApplicationFocus(bool focus)
        {
            if (!focus && !race.ShowResults && !replay.IsOpen && !photo.IsOpen && !DemoRun.Active && Time.timeScale > 0f && !hud.Paused && !menu.IsOpen && !garage.IsOpen) hud.SetPaused(true);
        }

        // --- Экраны ---

        public void ShowGarage(bool on)
        {
            car.GetComponent<CarEffects>().Extinguish();
            visual.Parked = on;
            if (on) room.Show(car);
            else room.Hide();
            dayTime.SetGarage(on);
            chaseCamera.SetShowroom(on);
            if (!on) dayTime.LightCars();
        }

        public void OpenTuning()
        {
            if (story.Seated)
            {
                if (hud.Paused)
                {
                    OpenMenu();
                    OpenStory();
                    storyScreen.ShowParts();
                    return;
                }
                driftHud.Say("В сюжете детали ставит Рита. Пауза, потом «Мастерская»", UiKit.Paper, null, 4f);
                return;
            }
            InMenu = menu.IsOpen;
            if (InMenu) menu.Close(false);
            if (hud.Paused) hud.SetPaused(false);
            tiresBeforeTuning = car.TireState();
            garage.Open();
            specBeforeTuning = JsonUtility.ToJson(car.Spec);
        }

        public void TuningClosed()
        {
            if (InMenu)
            {
                InMenu = false;
                menu.Open();
                return;
            }
            ShowGarage(false);
            hud.SetDrivingVisible(true);
            Time.timeScale = 1f;
            race.RememberLaunch(Setup.Build(Stock).assists.launchControl);
            // Машина стала другой — заезд начинается заново.
            if (specBeforeTuning != JsonUtility.ToJson(car.Spec)) race.Restart();
            else
            {
                car.SetTireState(tiresBeforeTuning);
                race.HoldLaunch();
            }
        }

        public void OpenMenu()
        {
            if (hud.Paused) hud.SetPaused(false);
            race.Stop();
            HideStory();
            story.Leave();
            menu.ShowCard(true);        // под экраном сюжета пункты меню были спрятаны
            menu.Open();
        }

        // --- Карта и метки ---

        private bool pausedUnderMap;

        public void OpenMap()
        {
            if (map == null)
            {
                map = new WorldMap(this);
                document.rootVisualElement.Add(map);
            }
            pausedUnderMap = hud.Paused;
            if (menu.IsOpen) menu.ShowCard(false);
            else
            {
                if (hud.Paused) hud.ShowPauseCard(false);
                Freeze(true);
            }
            map.Open();
        }

        public void MapClosed()
        {
            if (menu.IsOpen) menu.ShowCard(true);
            else if (pausedUnderMap) hud.SetPaused(true);
            else Freeze(false);
        }

        private void Freeze(bool on)
        {
            Time.timeScale = on ? 0f : 1f;
            hud.SetDrivingVisible(!on);
            driftHud.Hush();
        }

        // Перенестись к метке. Ставим чуть раньше неё: до метки ещё надо доехать.
        public void JumpTo(MapPlace place)
        {
            if (place.story >= 0 && menu.IsOpen)      // в меню до сюжета ехать не надо
            {
                OpenStory(place.story);
                return;
            }
            if (hud.Paused) hud.SetPaused(false);
            Area area = place.course != null ? place.course.area : place.kind == RaceKind.Drift ? Area.Drift : place.kind == RaceKind.Drag || !city.Contains(place.position) ? Area.Ground : Area.City;
            if (menu.IsOpen)
            {
                SuitSetup(area);
                menu.Close(true);
            }
            race.Stop();
            replay.Clear();
            driftHud.Hush();
            Target = null;
            Vector3 spot = place.position - place.facing * Vector3.forward * 24f;
            Quaternion facing = place.facing;
            TrackPath path = place.course != null ? place.course.path : place.kind == RaceKind.Drift ? driftCourse.Path : null;
            if (path != null)
            {
                int index = path.NearestIndex(place.position) - Mathf.RoundToInt(24f / path.spacing);
                spot = path.Point(index);
                facing = Quaternion.LookRotation(path.Direction(index), Vector3.up);
            }
            if (area == Area.City) city.NearestLane(spot, facing * Vector3.forward, out spot, out facing);
            PlaceAt(spot, facing, true);
            driftHud.Say(place.title, UiKit.Paper);
        }

        // Наехал на метку и нажал Enter.
        public void OpenPlace(MapPlace place)
        {
            if (place.story >= 0)
            {
                OpenMenu();
                OpenStory(place.story);
                return;
            }
            if (place.kind == RaceKind.None)
            {
                OpenTuning();
                return;
            }
            if (place.course != null) race.Place.Value = System.Array.IndexOf(courses, place.course);
            Freeze(true);
            MakeRacePanel();
            racePanel.Open(place.kind, true, place.course != null && place.course.Dirt);
        }

        // --- Сюжет ---

        private StoryScreen storyScreen;

        public void OpenStory() => OpenStory(-1);

        public void OpenStory(int chapter)
        {
            if (storyScreen == null)
            {
                storyScreen = new StoryScreen(this, numberFont);
                document.rootVisualElement.Add(storyScreen);
            }
            menu.ShowCard(false);
            storyScreen.Open(chapter);
        }

        public void HideStory() => storyScreen?.Hide();

        // После заезда сюжета: обратно в гараж, к разговору и следующему сопернику.
        public void BackToStory()
        {
            StoryMode.Outcome last = story.Last;
            int chapter = last != null ? StoryBook.IndexOf(last.story) : race.Order != null ? StoryBook.IndexOf(race.Order.story) : -1;
            OpenMenu();
            story.Last = last;
            OpenStory(chapter);
        }

        // «Меню» во время сюжета возвращает туда, откуда пришли: к списку соперников. Разговор после победы не теряется.
        public void LeaveRace()
        {
            if (!story.Seated)
            {
                OpenMenu();
                return;
            }
            if (story.Last != null && !story.Last.victory)
            {
                int chapter = StoryBook.IndexOf(story.Last.story);
                OpenMenu();
                OpenStory(chapter);
                return;
            }
            BackToStory();
        }

        // Весь заезд с самого начала.
        public void RestartRace()
        {
            if (hud.Paused) hud.SetPaused(false);
            race.Restart();
        }

        public void LeaveRoadPanel() => Freeze(false);

        public void OpenReplay()
        {
            if (!replay.Open()) driftHud.Say("Показывать пока нечего: сначала проедь хотя бы пару секунд", UiKit.Paper, null, 3f);
        }

        // Снимок с дороги: время замирает, после выхода возвращаемся туда же, откуда пришли.
        public void OpenPhoto()
        {
            bool paused = hud.Paused;
            if (paused) hud.SetPaused(false);
            hud.SetDrivingVisible(false);
            photo.Open(() =>
            {
                hud.SetDrivingVisible(true);
                Time.timeScale = 1f;
                chaseCamera.Snap();
                if (paused) hud.SetPaused(true);
            });
        }

        private GalleryPanel gallery;

        public void OpenGallery()
        {
            if (gallery == null)
            {
                gallery = new GalleryPanel(this);
                document.rootVisualElement.Add(gallery);
            }
            gallery.Open();
        }

        public string PlaceName => Place == Area.City ? "Город" : Place == Area.Rally ? "Ралли" : Place == Area.Drift ? "Дрифт-трасса"
            : Place == Area.Pass || Place == Area.Forest || Place == Area.Country ? CourseIn(Place).title : "Полигон";

        // Сохранённый повтор: переезжаем на то место, пересаживаемся в те же машины, а после выхода всё возвращаем.
        public void WatchSaved(ReplayFile file)
        {
            ReplayFile.Head head = file.head;
            if (replay.IsOpen) replay.Close();
            gallery.Hide();
            menu.Close(true);
            CarInfo mine = Info;
            CarSetup own = Setup;
            Area back = Place;
            race.Stop();
            GoTo((Area)head.area);
            foreach (ReplayFile.Who who in head.cars)
            {
                CarInfo info = CarLibrary.Find(who.car);
                var look = JsonUtility.FromJson<CarLook>(who.look);
                if (who.slot == 0)
                {
                    CarSetup setup = JsonUtility.FromJson<CarSetup>(who.setup);
                    setup.look = look;
                    Seat(info, setup);
                }
                else race.ShowSaved(who.slot - 1, info, look);
            }
            race.ShowScene((RaceKind)head.race, head.dragLength);
            dayTime.Choose(head.day, false);
            bool opened = replay.OpenSaved(file, () =>
            {
                race.Stop();
                Seat(mine, own);
                GoTo(back);
                dayTime.Choose(GameOptions.DayPart, false);
                OpenMenu();
                OpenGallery();
            });
            if (!opened) OpenMenu();
        }

        public void OpenCredits()
        {
            if (credits == null)
            {
                credits = new CreditsPanel(this, numberFont);
                document.rootVisualElement.Add(credits);
            }
            credits.Open();
        }

        public void OpenOnline()
        {
            if (online == null)
            {
                online = new OnlinePanel(this);
                document.rootVisualElement.Add(online);
            }
            online.Open();
        }

        public void OpenOptions()
        {
            if (options == null)
            {
                options = new OptionsPanel(this, numberFont);
                options.Closed += () =>
                {
                    hud.ShowPauseCard(true);
                    menu.ShowCard(true);
                    menu.Refresh();
                };
                document.rootVisualElement.Add(options);
            }
            menu.ShowCard(false);
            hud.ShowPauseCard(false);       // иначе её текст просвечивает
            options.Open();
        }

        // Готовый конфиг меняет механику, а цвет машины остаётся прежним.
        public void UsePreset(CarSetup preset)
        {
            CarSetup original = Original(Setup.name);
            if (original == null || !original.SameTuning(Setup, Stock))
            {
                garage.KeepDropped(Setup.Copy(Setup.name));
                driftHud.Say("Правки не потеряны: вернуть можно в настройке", UiKit.Paper, null, 4f);
            }
            else driftHud.Say($"Конфиг «{preset.name}»", UiKit.Paper, null, 3f);
            CarSetup setup = Fresh(preset);
            Use(setup);
            race.RememberLaunch(setup.Build(Stock).assists.launchControl);
            race.Restart();
        }

        // Готовый конфиг на эту машину: цвет и мотор остаются те, что выбраны.
        public CarSetup Fresh(CarSetup preset)
        {
            CarSetup setup = preset.Copy(preset.name);
            setup.look = Setup.look.Copy();
            EngineSwap.Put(setup, Info, Setup.engine);
            return setup;
        }

        public void Use(CarSetup setup, bool remember = true)
        {
            Setup = setup;
            Refresh();
            hud.SetupName = DisplayName(setup);
            meter.ClearResults();
            if (remember) SetupStore.SaveLast(setup);
        }

        // Ползунок двигают каждый кадр, поэтому файл здесь не пишем: его сохранит закрытие экрана.
        public void Refresh()
        {
            // Механика не изменилась — машину не трогаем: иначе сбились бы переключение передачи и занос.
            CarSpec next = Setup.Build(Stock);
            if (JsonUtility.ToJson(next) != JsonUtility.ToJson(car.Spec))
            {
                car.Setup(next);
                replay.Clear();       // записана была другая машина
            }
            else car.Assists.Use(next.assists);
            visual.Apply(Setup.look);
            car.GetComponent<CarAudio>().UseVoice(EngineSwap.Voice(Info, Setup.engine));
        }

        public bool HasWing => visual.Model.wing != null;
        public void RefreshLook() => visual.Apply(Setup.look);

        private bool IsPreset(string name) => System.Array.Exists(Presets, p => p.name == name);
        private CarSetup Original(string name) =>
            System.Array.Find(Presets, p => p.name == name) ?? MySetups().Find(p => p.name == name);

        public string DisplayName(CarSetup setup)
        {
            CarSetup original = Original(setup.name);
            // Свой конфиг хранит и цвет, поэтому перекраска — тоже правка.
            bool repainted = original != null && !IsPreset(setup.name) && JsonUtility.ToJson(original.look) != JsonUtility.ToJson(setup.look);
            return original != null && (repainted || !original.SameTuning(setup, Stock)) ? setup.name + "*" : setup.name;
        }

        public List<CarSetup> MySetups() => SetupStore.LoadAll();

        public void SetVolume(float value)
        {
            AudioListener.volume = Mathf.Clamp01(value);
            if (DemoRun.Active) return;
            PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
        }

        private TrackPath[] tracks;
        private TrackPath[] Tracks => tracks ??= courses.Where(c => c.area != Area.City).Select(c => c.path).Append(driftCourse.Path).Append(dragway).Concat(links).ToArray();
        // Трасса по имени. Путь через весь мир собирается, только когда до него дошло дело.
        private Course wholeWorld;
        public Course CourseNamed(string id) => id == WorldRun.Id ? wholeWorld ??= WorldRun.Make(this) : System.Array.Find(courses, c => c.id == id);
        public Course CourseIn(Area area) => System.Array.Find(courses, c => c.area == area);

        // Трасса, которая сейчас ближе к машине.
        public TrackPath NearestTrack()
        {
            Vector3 position = car.transform.position;
            TrackPath best = path;
            float nearest = Vector3.Distance(best.Point(best.NearestIndex(position)), position);
            foreach (TrackPath other in Tracks)
            {
                if (other == best) continue;
                float distance = Vector3.Distance(other.Point(other.NearestIndex(position)), position);
                if (distance < nearest) { nearest = distance; best = other; }
            }
            return best;
        }

        // Где машина сейчас.
        public Area Place
        {
            get
            {
                if (city.Contains(car.transform.position)) return Area.City;
                TrackPath near = NearestTrack();
                foreach (Course course in courses)
                    if (course.path == near) return course.area;
                return near == driftCourse.Path ? Area.Drift : Area.Ground;
            }
        }

        // Переезд по всем местам по кругу.
        public void GoToOtherTrack() => GoTo((Area)(((int)Place + 1) % 7));

        public void GoTo(Area area)
        {
            race.Stop();
            driftHud.Hush();
            replay.Clear();        // реплей — про поездку здесь, а не про прежнее место
            if (area == Area.City)
            {
                city.NearestLane(city.Node(1, 7) + new Vector3(-62f, 0f, 0f), Vector3.right, out Vector3 place, out Quaternion rotation);
                PlaceAt(place, rotation, true);
                driftHud.Say("Город", UiKit.Paper);
                return;
            }
            if (area == Area.Rally)
            {
                PlaceOnTrack(rally.path, 0);
                driftHud.Say("Ралли", UiKit.Paper);
                return;
            }
            if (area == Area.Pass || area == Area.Forest || area == Area.Country)
            {
                Course course = CourseIn(area);
                PlaceOnTrack(course.path, course.path.NearestIndex(course.StartLine) - 6);
                driftHud.Say(course.title, UiKit.Paper);
                return;
            }
            bool toDrift = area == Area.Drift;
            if (toDrift) PlaceOnTrack(driftCourse.Path, -5);
            // У стыка кольца полотно чуть изгибается: ставим машину носом вдоль всей прямой, а не по ближайшим точкам.
            else PlaceAt(path.Point(3), Quaternion.LookRotation(path.Point(50) - path.Point(3), Vector3.up), true);
            driftHud.Say(toDrift ? "Дрифт-трасса" : "Полигон", UiKit.Paper);
        }

        // Из меню едут сразу на подходящем конфиге: на дрифт — с дрифтовым, на грунт — с раллийным, дальше возвращается прежний.
        // Свою настройку игрока не трогаем: сменить её может только он сам.
        private string presetBefore, presetGiven;
        public void SuitSetup(Area area)
        {
            string wanted = area == Area.Drift ? Presets[2].name : area == Area.Rally && Info.id != CarLibrary.RallyCar ? Presets[5].name : null;
            CarSetup now = System.Array.Find(Presets, p => p.name == Setup.name);
            if (now == null || !now.SameTuning(Setup, Stock)) return;
            if (wanted == null)
            {
                if (presetBefore != null && Setup.name == presetGiven) Give(presetBefore);
                presetBefore = null;
                return;
            }
            if (Setup.name == wanted) return;
            presetBefore = Setup.name == presetGiven && presetBefore != null ? presetBefore : Setup.name;
            presetGiven = wanted;
            Give(wanted);

            void Give(string name)
            {
                Use(Fresh(System.Array.Find(Presets, p => p.name == name)));
            }
        }

        public void ReturnToTrack()
        {
            if (race.Kind == RaceKind.Drag)
            {
                race.Restart();
                return;
            }
            if (race.Kind == RaceKind.None && Place == Area.City)
            {
                city.NearestLane(car.transform.position, car.transform.forward, out Vector3 place, out Quaternion rotation);
                // На этом месте может стоять чужая машина: тогда ищем свободное рядом.
                Vector3 along = rotation * Vector3.forward, first = place;
                for (int i = 1; i <= 12 && !city.traffic.IsFree(place, along); i++)
                    city.NearestLane(first + along * ((i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 5f), along, out place, out rotation);
                PlaceAt(place, rotation, true);
                return;
            }
            TrackPath track = race.Kind == RaceKind.None ? NearestTrack() : race.Path;
            float nitro = car.Powertrain.NitroLeft;
            // Проскочил контрольные ворота — ставим перед ними, а не там, где стоишь.
            Checkpoints gates = GateFlags.Current(race);
            bool missed = gates != null && gates.Missed;
            int index = missed ? track.NearestIndex(gates.Target.place) - Mathf.CeilToInt(25f / track.spacing) : track.NearestIndex(car.transform.position), back = 0;
            // Рядом стоит соперник — встаём чуть раньше, а не внутрь него.
            bool Taken() => System.Array.Exists(race.rivals, r => r.gameObject.activeSelf && Vector3.Distance(r.transform.position, track.Point(index - back)) < 5.5f);
            while (back < 12 && Taken()) back++;
            PlaceOnTrack(track, index - back);
            if (race.Kind == RaceKind.Circuit) car.Powertrain.SetNitro(nitro);
            race.PlayerMoved();
        }

        // Заезд ставит машину сам и сам считает круги.
        public void PlaceForRace(TrackPath track, int index) => PlaceOnTrack(track, index);

        // Машину переставили: звук, приборы и камера начинают с чистого листа.
        public void AfterPlacing()
        {
            driver.ResetInput();
            car.GetComponent<CarAudio>().ResetSound();
            meter.ResetRun();
            chaseCamera.Snap();
        }

        public void OpenRacePanel(RaceKind kind, bool rally = false)
        {
            MakeRacePanel();
            menu.ShowCard(false);
            racePanel.Open(kind, false, rally);
        }

        private void MakeRacePanel()
        {
            if (racePanel != null) return;
            racePanel = new RacePanel(this, numberFont);
            document.rootVisualElement.Add(racePanel);
        }

        private void PlaceOnTrack(TrackPath track, int index)
        {
            PlaceAt(track.Point(index), Quaternion.LookRotation(track.Direction(index), Vector3.up), track != driftCourse.Path);
        }

        private void PlaceAt(Vector3 place, Quaternion rotation, bool forgetRun)
        {
            car.Place(place + Vector3.up * 0.05f, rotation);
            drift.ResetRun(forgetRun);
            LooseProp.PutAllBack();
            AfterPlacing();
        }
    }
}
