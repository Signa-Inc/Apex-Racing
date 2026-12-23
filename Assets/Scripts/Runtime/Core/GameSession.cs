using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    public enum Area { Ground, Drift, City, Rally }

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
        public Replay replay;
        public PhotoMode photo;
        public Font numberFont;
        public UnityEngine.UIElements.UIDocument document;

        public CarInfo Info { get; private set; }
        public CarSpec Stock => Info.Stock;
        public CarSetup[] Presets => Info.Presets;
        public CarSetup Setup { get; private set; }
        public string CarId => Info.id;

        private static readonly Key[] PresetKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6 };
        private const string VolumeKey = "volume";
        private CarVisual visual;
        private OptionsPanel options;
        private RacePanel racePanel;
        private CreditsPanel credits;
        private string specBeforeTuning;
        private Vector2[] tiresBeforeTuning;

        // Настройку открыли из главного меню: после неё вернёмся туда, а не за руль.
        public bool InMenu { get; private set; }

        // Игрок за рулём: ничего поверх дороги не открыто.
        public bool Driving => !(replay.IsOpen || photo.IsOpen || race.ShowResults || hud.Paused || garage.IsOpen || menu.IsOpen || OptionsOpen);

        private void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            GameOptions.Load(chaseCamera.GetComponent<Camera>(), dayTime.volume, dayTime.sun);
            CarAudio.LoadVolumes();
            DemoRun.UseSeparateSaves(); // проверки не должны трогать конфиги игрока
            Info = CarLibrary.Find(DemoRun.Active ? DemoRun.CarId : PlayerPrefs.GetString("car", ""));
            SetupStore.Car = Info.id;
            visual = car.GetComponent<CarVisual>();
        }

        private void Start()
        {
            TakeCar(Info);
            UseDriving();
            GameOptions.Changed += UseDriving;
            driftHud.Session = this;
            hud.BuildPauseButtons(this);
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

        private void OnDestroy() => GameOptions.Changed -= UseDriving;

        // Поверх меню открыто окно: стрелки и Enter — для него.
        public bool InMenuPanel => OptionsOpen || credits != null && credits.IsOpen || racePanel != null && racePanel.IsOpen;

        private bool OptionsOpen => options != null && options.IsOpen;

        // На ралли своя машина: по умолчанию Audi S1, а выберешь другую — запомнится она. На остальных трассах едет обычная.
        public bool InRallySeat { get; private set; }
        private readonly string[] seats = new string[2];

        public void SuitCar(bool rally)
        {
            if (rally == InRallySeat || DemoRun.Active && DemoRun.CarGiven) return;
            seats[InRallySeat ? 1 : 0] = Info.id;
            InRallySeat = rally;
            string last = seats[rally ? 1 : 0] ?? (DemoRun.Active ? "" : PlayerPrefs.GetString(rally ? "rally-car" : "car", ""));
            ChooseCar(CarLibrary.Find(rally && last == "" ? CarLibrary.RallyCar : last));
        }

        // Пересесть в другую машину. У каждой свои конфиги, а последний остаётся в ней до следующего раза.
        public void ChooseCar(CarInfo next)
        {
            if (next == Info) return;
            SetupStore.SaveLast(Setup);
            race.Stop();
            Info = next;
            SetupStore.Car = next.id;
            seats[InRallySeat ? 1 : 0] = next.id;
            if (!DemoRun.Active) PlayerPrefs.SetString(InRallySeat ? "rally-car" : "car", next.id);
            TakeCar(next);
            // В гараже ставим ровно: прежняя машина могла замереть на торможении, носом вниз.
            if (room.Shown) car.Place(room.transform.position, room.transform.rotation);
            else car.Place(car.transform.position, Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f));
            AfterPlacing();
        }

        public void StepCar(int step) =>
            ChooseCar(CarLibrary.All[(System.Array.IndexOf(CarLibrary.All, Info) + step + CarLibrary.All.Length) % CarLibrary.All.Length]);

        private void TakeCar(CarInfo info)
        {
            visual.UseModel(info.id);
            replay.Clear();
            car.GetComponent<CarAudio>().UseVoice(info.id);
            chaseCamera.Info = info;
            Use(SetupStore.LoadLast() ?? info.FreshSetup(), false);
        }

        private void Update()
        {
            Cursor.visible = replay.IsOpen || photo.IsOpen || race.ShowResults || hud.Paused || garage.IsOpen || menu.IsOpen || OptionsOpen;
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
            if (credits != null && credits.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) credits.Close();
                return;
            }
            if (OptionsOpen)
            {
                if (options.Listening) { options.ReadKey(keys); return; }
                if (keys.escapeKey.wasPressedThisFrame) options.Close();
                return;
            }
            if (racePanel != null && racePanel.IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) racePanel.Close();
                return;
            }
            if (menu.IsOpen)
            {
                if (Controls.Pressed(Act.Tuning) && Time.timeScale == 0f) OpenTuning();
                return;
            }

            if (garage.IsOpen)
            {
                bool close = keys.escapeKey.wasPressedThisFrame || Controls.Pressed(Act.Tuning) && !garage.IsTyping;
                if (close) garage.Close();
                for (int i = 0; i < PresetKeys.Length && garage.IsOpen && !garage.IsTyping; i++)
                    if (keys[PresetKeys[i]].wasPressedThisFrame) garage.Pick(Presets[i]);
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
            if (hud.Paused && hud.PauseKeys(keys)) return;
            if (keys.escapeKey.wasPressedThisFrame) hud.SetPaused(!hud.Paused);
            if (Controls.Pressed(Act.Graphics))
                driftHud.Say(GameOptions.NextLevel() ? $"Графика: {GameOptions.LevelName}" : "Графика своя, меняется в параметрах", UiKit.Paper);
            if (Controls.Pressed(Act.Telemetry)) hud.ToggleTelemetry();
            if (Controls.Pressed(Act.Quieter)) ChangeVolume(-0.1f);
            if (Controls.Pressed(Act.Louder)) ChangeVolume(0.1f);
            if (Controls.Pressed(Act.Clean))
            {
                GameOption clean = GameOptions.Find("clean");
                GameOptions.Set(clean, 1 - clean.Value);
                driftHud.Hush();
                if (GameOptions.Clean) hud.ShowBriefly(1.8f);
                driftHud.Say(GameOptions.Clean ? $"Чистый экран. Вернуть: {Controls.Name(Act.Clean)}" : "Приборы на месте", UiKit.Paper, null, 1.7f);
            }
            if (hud.Paused) return;
            for (int i = 0; i < PresetKeys.Length; i++)
                if (keys[PresetKeys[i]].wasPressedThisFrame && Sure(PresetKeys[i], "С другим конфигом заезд начнётся заново")) UsePreset(Presets[i]);
            if (race.ShowResults && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
            {
                race.Restart();
                return;
            }
            // Упёрся в стену и жмёт газ: подсказываем, как выбраться.
            bool pushing = Controls.Held(Act.Gas) && !Controls.Held(Act.Handbrake) && race.Kind == RaceKind.None && car.Body.linearVelocity.magnitude < 0.7f;
            blocked = pushing ? blocked + Time.deltaTime : 0f;
            if (blocked > 1.5f)
            {
                blocked = -4f;
                driftHud.Say($"{Controls.Name(Act.Stop)}: сдать назад    {Controls.Name(Act.Return)}: вернуться на дорогу", UiKit.Paper, null, 3f);
            }
            if (Controls.Pressed(Act.Place) && Sure(Controls.Find(Act.Place).Key, "Заезд прервётся")) GoToOtherTrack();
            if (Controls.Pressed(Act.DayTime))
            {
                dayTime.Choose(dayTime.Current + 1);
                driftHud.Say(dayTime.CurrentName, UiKit.Paper);
            }
            if (Controls.Pressed(Act.Return) || car.transform.position.y < -4f) ReturnToTrack();
            Swim();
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
        private Key asked;
        private float askedAt = -10f;

        // Случайная клавиша не должна стоить гонки: посреди заезда просим нажать её ещё раз.
        private bool Sure(Key key, string warning)
        {
            if (race.Kind == RaceKind.None || race.ShowResults) return true;
            if (asked == key && Time.unscaledTime - askedAt < 3f) return true;
            asked = key;
            askedAt = Time.unscaledTime;
            driftHud.Say($"{warning}. Подтверди: нажми ещё раз", UiKit.Paper, null, 3f);
            return false;
        }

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
        }

        public void OpenTuning()
        {
            InMenu = menu.IsOpen;
            if (InMenu) menu.Close(false);
            if (hud.Paused) hud.SetPaused(false);
            tiresBeforeTuning = car.TireState();
            garage.Open();
            specBeforeTuning = JsonUtility.ToJson(car.Spec); // после открытия: туда уже записаны помощники, включённые клавишами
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
            menu.Open();
        }

        public void OpenReplay()
        {
            if (!replay.Open()) driftHud.Say("Повторять пока нечего: сначала проедь хотя бы пару секунд", UiKit.Paper, null, 3f);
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

        public void OpenCredits()
        {
            if (credits == null)
            {
                credits = new CreditsPanel(this, numberFont);
                document.rootVisualElement.Add(credits);
            }
            credits.Open();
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
            CarSetup setup = preset.Copy(preset.name);
            setup.look = Setup.look.Copy();
            Use(setup);
            race.RememberLaunch(setup.Build(Stock).assists.launchControl);
            race.Restart();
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

        private void ChangeVolume(float step)
        {
            SetVolume(Mathf.Round((AudioListener.volume + step) * 10f) / 10f);
            driftHud.Say($"Громкость {AudioListener.volume * 100f:0}%", UiKit.Paper);
        }

        // Трасса, которая сейчас ближе к машине.
        public TrackPath NearestTrack()
        {
            Vector3 position = car.transform.position;
            TrackPath best = path;
            foreach (TrackPath other in new[] { driftCourse.Path, rally.path })
                if (Vector3.Distance(other.Point(other.NearestIndex(position)), position) < Vector3.Distance(best.Point(best.NearestIndex(position)), position)) best = other;
            return best;
        }

        // Где машина сейчас.
        public Area Place
        {
            get
            {
                if (city.Contains(car.transform.position)) return Area.City;
                TrackPath near = NearestTrack();
                return near == path ? Area.Ground : near == rally.path ? Area.Rally : Area.Drift;
            }
        }

        // Переезд по кругу: полигон, дрифт-трасса, город, ралли.
        public void GoToOtherTrack() => GoTo((Area)(((int)Place + 1) % 4));

        public void GoTo(Area area)
        {
            race.Stop();
            driftHud.Hush();
            replay.Clear();        // повтор — про поездку здесь, а не про прежнее место
            SuitCar(area == Area.Rally);
            if (area == Area.City)
            {
                city.NearestLane(city.Node(1, 2) + new Vector3(-62f, 0f, 0f), Vector3.right, out Vector3 place, out Quaternion rotation);
                PlaceAt(place, rotation, true);
                driftHud.Say("Город", UiKit.Paper);
                return;
            }
            if (area == Area.Rally)
            {
                PlaceOnTrack(rally.path, 0);
                driftHud.Say(Info.id == CarLibrary.RallyCar || Setup.name == Presets[5].name ? "Ралли" : "Ралли. Конфиг для грунта — F6", UiKit.Paper, null, 5f);
                return;
            }
            bool toDrift = area == Area.Drift;
            if (toDrift) PlaceOnTrack(driftCourse.Path, -5);
            // У стыка кольца полотно чуть изгибается: ставим машину носом вдоль всей прямой, а не по ближайшим точкам.
            else PlaceAt(path.Point(3), Quaternion.LookRotation(path.Point(50) - path.Point(3), Vector3.up), true);
            if (!toDrift) driftHud.Say("Полигон", UiKit.Paper);
            else if (Setup.name == Presets[2].name) driftHud.Say("Дрифт-трасса", UiKit.Paper);
            else driftHud.Say("Дрифт-трасса. Конфиг для дрифта — F3", UiKit.Paper, null, 5f);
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
            int index = track.NearestIndex(car.transform.position), back = 0;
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

        public void OpenRacePanel(RaceKind kind)
        {
            if (racePanel == null)
            {
                racePanel = new RacePanel(this, numberFont);
                document.rootVisualElement.Add(racePanel);
            }
            menu.ShowCard(false);
            racePanel.Open(kind);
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
