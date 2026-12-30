using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    // Повтор последних минут. Пока едем, пишет состояние машин 25 раз в секунду, а потом показывает его с любой камеры.
    // Во время показа физика и правила заезда стоят, и после выхода игра продолжается ровно с того же места.
    [DefaultExecutionOrder(-60)]
    public class Replay : MonoBehaviour
    {
        public GameSession session;

        public const float Step = 0.04f;                     // секунд между записями
        private const int Start5 = 7500, Most = 45000;       // сначала пять минут, дальше растёт до получаса
        private int capacity = Start5;
        private static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 1f, 2f, 4f };

        public bool IsOpen { get; private set; }
        public bool Playing { get; private set; }
        public float At { get; private set; }                // секунд от начала записи
        public float Length => Mathf.Max(0, count - 1) * Step;
        // Отмеченный фрагмент: его и сохраняют. Без отметок это весь повтор.
        private float cutFrom, cutTo = float.MaxValue;
        public float CutFrom => Mathf.Min(cutFrom, Length);
        public float CutTo => Mathf.Min(cutTo, Length);
        public bool Cutting => cutFrom > 0f || cutTo < Length;
        public void MarkStart()
        {
            cutFrom = Mathf.Min(At, Mathf.Max(0f, Length - 1f));
            if (cutTo < cutFrom + 1f) cutTo = float.MaxValue;
        }
        public void MarkEnd()
        {
            cutTo = Mathf.Max(At, 1f);
            if (cutFrom > cutTo - 1f) cutFrom = 0f;
        }
        public void ClearCut() { cutFrom = 0f; cutTo = float.MaxValue; }
        public float Speed => Speeds[speed];
        public ReplayCamera Shots { get; private set; }
        public Vehicle Watched => cars[watched];
        public string WatchedName => session.race.NameOf(cars[watched]);
        public int CarCount { get; private set; }
        public bool HasRecord => count > 25;

        private Vehicle[] cars;                              // первая — игрок
        private CarFrame[][] frames;
        private TrafficFrame[][] traffic;
        private float[] clocks;                              // часы светофоров
        private int[] lamps;                                 // лампы драг-светофора
        private int written;                                 // сколько записей сделано всего
        private int first, count, speed = 3, watched;        // кольцо: самая старая запись и сколько их всего
        private float timer;
        private ReplayScreen screen;

        // Как всё было до повтора.
        private CarFrame[] liveCars;
        private TrafficFrame[] liveTraffic;
        private Vector3[] liveVelocity, liveAngular;
        private float liveClock;
        private int liveLamps;
        private readonly List<Behaviour> stopped = new List<Behaviour>();
        private int liveView, shownFrame;
        private bool fromPause, ghostShown;
        private Action closed;                               // что вернуть после просмотра сохранённого повтора
        private VideoExport video;

        public VideoExport Video
        {
            get
            {
                if (video == null)
                {
                    video = gameObject.AddComponent<VideoExport>();
                    video.session = session;
                }
                return video;
            }
        }
        public bool Recording => video != null && video.Active;

        private void Awake() => Shots = new ReplayCamera(this);

        private void Start() => session.race.Changed += Clear;

        // Старая запись больше не годится: другая машина или новый заезд.
        public void Clear()
        {
            first = count = written = 0;
            LooseProp.ForgetAll();
        }

        // --- Запись ---

        private void FixedUpdate()
        {
            if (IsOpen || session.menu.IsOpen || session.garage.IsOpen) return;
            timer += Time.fixedDeltaTime;
            if (timer < Step - 0.0001f) return;
            timer -= Step;
            if (frames == null) Reserve();
            int slot;
            if (count == capacity && capacity < Most) Grow(count + 1);
            if (count < capacity) slot = (first + count++) % capacity;
            else
            {
                slot = first;
                first = (first + 1) % capacity;
            }
            for (int i = 0; i < cars.Length; i++)
                if (cars[i].gameObject.activeSelf) frames[i][slot] = cars[i].Record();
                else frames[i][slot].on = false;
            TrafficCar[] others = session.city.traffic.cars;
            for (int i = 0; i < others.Length; i++)
                if (others[i].gameObject.activeSelf)
                {
                    traffic[i] ??= new TrafficFrame[capacity];
                    traffic[i][slot] = others[i].Record();
                }
                else if (traffic[i] != null) traffic[i][slot].on = false;
            clocks[slot] = session.city.traffic.lights.Clock;
            lamps[slot] = session.race.tree.Mask;
            LooseProp.RecordAll(written++, Most);
        }

        // Места не хватает: удваиваем. До Most кольцо ещё не замыкалось, поэтому записи лежат по порядку с нуля.
        private void Grow(int wanted)
        {
            int next = capacity;
            while (next < wanted && next < Most) next = Mathf.Min(Most, next * 2);
            if (next == capacity) return;
            capacity = next;
            for (int i = 0; i < cars.Length; i++) Array.Resize(ref frames[i], capacity);
            for (int i = 0; i < traffic.Length; i++)
                if (traffic[i] != null) Array.Resize(ref traffic[i], capacity);
            Array.Resize(ref clocks, capacity);
            Array.Resize(ref lamps, capacity);
        }

        private void Reserve()
        {
            cars = new Vehicle[session.race.rivals.Length + 1];
            cars[0] = session.car;
            session.race.rivals.CopyTo(cars, 1);
            frames = new CarFrame[cars.Length][];
            for (int i = 0; i < cars.Length; i++) frames[i] = new CarFrame[capacity];
            traffic = new TrafficFrame[session.city.traffic.cars.Length][];
            clocks = new float[capacity];
            lamps = new int[capacity];
        }

        private int Slot(int index) => (first + Mathf.Clamp(index, 0, count - 1)) % capacity;

        // --- Сохранение в игре ---

        public ReplayFile Snapshot()
        {
            int from = Mathf.FloorToInt(CutFrom / Step + 0.001f), total = Mathf.Min(count - from, Mathf.CeilToInt((CutTo - CutFrom) / Step - 0.001f) + 1);
            var file = new ReplayFile { clocks = new float[total], lamps = new int[total] };
            ReplayFile.Head head = file.head;
            head.frames = total;
            head.seconds = Mathf.Max(0, total - 1) * Step;
            head.area = (int)session.Place;
            head.day = session.dayTime.Current;
            head.race = (int)session.race.Kind;
            head.dragLength = session.race.Drag?.length ?? session.race.DragLength.Value;
            head.place = session.PlaceName;
            var recorded = new List<CarFrame[]>();
            for (int i = 0; i < cars.Length; i++)
            {
                if (!cars[i].gameObject.activeSelf) continue;
                var one = new CarFrame[total];
                for (int f = 0; f < total; f++) one[f] = frames[i][Slot(from + f)];
                recorded.Add(one);
                head.cars.Add(new ReplayFile.Who
                {
                    slot = i, car = session.race.InfoOf(cars[i]).id, name = session.race.NameOf(cars[i]),
                    setup = i == 0 ? JsonUtility.ToJson(session.Setup) : "",
                    look = JsonUtility.ToJson(i == 0 ? session.Setup.look : session.race.LookOf(cars[i]))
                });
            }
            file.cars = recorded.ToArray();
            file.traffic = new TrafficFrame[traffic.Length][];
            for (int i = 0; i < traffic.Length; i++)
            {
                file.traffic[i] = new TrafficFrame[total];
                if (traffic[i] == null) continue;
                for (int f = 0; f < total; f++) file.traffic[i][f] = traffic[i][Slot(from + f)];
            }
            for (int f = 0; f < total; f++)
            {
                file.clocks[f] = clocks[Slot(from + f)];
                file.lamps[f] = lamps[Slot(from + f)];
            }
            return file;
        }

        // Показать сохранённое. Машины и место уже расставлены (GameSession.WatchSaved).
        public bool OpenSaved(ReplayFile file, Action onClose)
        {
            if (IsOpen) return false;
            if (frames == null) Reserve();
            LooseProp.ForgetAll();
            first = 0;
            Grow(file.head.frames);
            count = written = Mathf.Min(file.head.frames, capacity);
            for (int i = 0; i < cars.Length; i++) Array.Clear(frames[i], 0, capacity);
            for (int i = 0; i < file.cars.Length; i++) Array.Copy(file.cars[i], frames[file.head.cars[i].slot], count);
            for (int i = 0; i < traffic.Length; i++)
            {
                if (traffic[i] != null) Array.Clear(traffic[i], 0, capacity);
                if (i >= file.traffic.Length || !Array.Exists(file.traffic[i], frame => frame.on)) continue;
                traffic[i] ??= new TrafficFrame[capacity];
                Array.Copy(file.traffic[i], traffic[i], count);
            }
            Array.Copy(file.clocks, clocks, count);
            Array.Copy(file.lamps, lamps, count);
            closed = onClose;
            return Open();
        }

        public void Restart()
        {
            speed = 3;
            Seek(CutFrom);
            Play(true);
        }

        // Где машина будет в этот момент: камере у дороги надо знать заранее.
        public Vector3 PositionAt(float time, out Vector3 velocity)
        {
            float place = Mathf.Clamp(time, 0f, Length) / Step;
            int index = Mathf.Min((int)place, count - 2);
            CarFrame a = frames[watched][Slot(index)], b = frames[watched][Slot(index + 1)];
            velocity = a.velocity;
            return ReplayMath.Jumped(a.position, b.position, a.velocity.magnitude, Step) ? a.position : Vector3.Lerp(a.position, b.position, place - index);
        }

        // --- Показ ---

        public bool Open()
        {
            if (IsOpen || !HasRecord) return false;
            ClearCut();
            fromPause = session.hud.Paused;
            if (fromPause) session.hud.SetPaused(false);
            IsOpen = true;
            Remember();
            CarCount = 1;
            for (int i = 1; i < cars.Length; i++) if (cars[i].gameObject.activeSelf) CarCount++;
            watched = 0;
            speed = 3;
            liveView = session.chaseCamera.ViewIndex;
            session.chaseCamera.Locked = true;
            session.chaseCamera.Grab = () => Shots.Held;
            CarVisual.Frozen = true;
            session.hud.SetDrivingVisible(false);
            if (screen == null)
            {
                screen = new ReplayScreen(this, session);
                session.document.rootVisualElement.Add(screen);
            }
            screen.Open();
            At = 0f;
            Shots.Choose(0);
            Play(true);
            Show();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (Recording) video.Cancel();
            IsOpen = false;
            screen.Close();
            Shots.Stop();
            session.chaseCamera.Locked = false;
            session.chaseCamera.Grab = null;
            session.chaseCamera.Watch(session.car, session.Info, liveView);
            CarVisual.Frozen = false;
            GiveBack();
            session.hud.SetDrivingVisible(true);
            Time.timeScale = 1f;
            session.chaseCamera.Snap();
            if (fromPause) session.hud.SetPaused(true);
            Action after = closed;
            closed = null;
            if (after != null)
            {
                Clear();
                after();
            }
        }

        private void Remember()
        {
            liveCars = new CarFrame[cars.Length];
            stopped.Clear();
            Stop(session.driver);
            Stop(session.meter);
            Stop(session.drift);
            Stop(session.race);
            ghostShown = session.race.ghost.gameObject.activeSelf;
            session.race.ghost.Hide();
            for (int i = 0; i < cars.Length; i++)
            {
                if (!cars[i].gameObject.activeSelf) continue;
                liveCars[i] = cars[i].Record();
                Stop(cars[i].GetComponent<RivalDriver>());
                Stop(cars[i].GetComponent<TireMarks>());
                cars[i].SetPuppet(true);
                cars[i].GetComponent<CarAudio>().ResetSound();
            }
            Traffic flow = session.city.traffic;
            flow.Puppet = flow.lights.Puppet = true;
            liveClock = flow.lights.Clock;
            liveLamps = session.race.tree.Mask;
            LooseProp.Freeze();
            liveTraffic = new TrafficFrame[flow.cars.Length];
            liveVelocity = new Vector3[flow.cars.Length];
            liveAngular = new Vector3[flow.cars.Length];
            for (int i = 0; i < flow.cars.Length; i++)
            {
                TrafficCar car = flow.cars[i];
                if (car.gameObject.activeSelf) liveTraffic[i] = car.Record();
                if (car.Body == null) continue;              // ещё ни разу не выезжала
                liveVelocity[i] = car.Body.linearVelocity;
                liveAngular[i] = car.Body.angularVelocity;
                car.SetPuppet(true);
            }
        }

        private void Stop(Behaviour part)
        {
            if (part == null || !part.enabled) return;
            part.enabled = false;
            stopped.Add(part);
        }

        private void GiveBack()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                if (!liveCars[i].on) continue;
                cars[i].SetPuppet(false);
                cars[i].Show(liveCars[i]);
                cars[i].GetComponent<CarAudio>().ResetSound();
                cars[i].GetComponent<CarAudio>().Loudness = 1f;
                cars[i].GetComponent<TireEffects>().Clear();
            }
            Traffic flow = session.city.traffic;
            for (int i = 0; i < flow.cars.Length; i++)
            {
                TrafficCar car = flow.cars[i];
                if (car.Body == null) continue;
                car.Show(liveTraffic[i], liveTraffic[i], 0f, Step);
                car.SetPuppet(false);
                if (liveTraffic[i].on) car.Resume(liveVelocity[i], liveAngular[i]);
            }
            flow.lights.Clock = liveClock;
            session.race.tree.Mask = liveLamps;
            LooseProp.Unfreeze();
            flow.Puppet = flow.lights.Puppet = false;
            foreach (Behaviour part in stopped) part.enabled = true;
            if (ghostShown) session.race.ghost.gameObject.SetActive(true);
        }

        public void Play(bool on)
        {
            if (on && At >= Length - 0.01f) Seek(0f);
            Playing = on;
            Time.timeScale = on ? Speed : 0f;
        }

        public void ChangeSpeed(int step)
        {
            speed = Mathf.Clamp(speed + step, 0, Speeds.Length - 1);
            if (Playing) Time.timeScale = Speed;
        }

        public void Seek(float time)
        {
            At = Mathf.Clamp(time, 0f, Length);
            foreach (Vehicle car in cars) if (car.gameObject.activeSelf) car.GetComponent<TireEffects>().Clear();
            Show();
            // Скачок по записи — не переключение передачи и не сброс газа.
            foreach (Vehicle car in cars) if (car.gameObject.activeSelf) car.GetComponent<CarAudio>().ResetSound();
            Shots.Cut();
        }

        public void NextCar(int step)
        {
            do watched = (watched + step + cars.Length) % cars.Length;
            while (!cars[watched].gameObject.activeSelf);
            Shots.Choose(Shots.Index);
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Playing)
            {
                At += Time.deltaTime;
                float end = Recording ? CutTo : Length;
                if (At >= end)
                {
                    At = end;
                    Play(false);
                }
            }
            Show();
        }

        private void Show()
        {
            float place = At / Step;
            int index = Mathf.Min((int)place, count - 2), a = Slot(index), b = Slot(index + 1);
            float part = Mathf.Clamp01(place - index);
            for (int i = 0; i < cars.Length; i++)
                if (cars[i].gameObject.activeSelf && frames[i][a].on) cars[i].Show(frames[i][a], frames[i][b], part, Step);
            CarFrame from = frames[watched][a], to = frames[watched][b];
            if (a != shownFrame && ReplayMath.Jumped(from.position, to.position, from.velocity.magnitude, Step)) Shots.Cut();
            shownFrame = a;
            TrafficCar[] others = session.city.traffic.cars;
            for (int i = 0; i < others.Length; i++)
                if (others[i].Body != null)
                {
                    var history = traffic[i];
                    if (history == null) others[i].Show(default, default, part, Step);
                    else others[i].Show(history[a], history[b], part, Step);
                }
            session.city.traffic.lights.Clock = clocks[a];
            session.race.tree.Mask = lamps[a];
            LooseProp.ShowAll(written - count + index, part);
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            // При записи видео камера идёт тем же ровным шагом, что и кадры.
            if (!session.photo.IsOpen) Shots.Follow(Recording ? 1f / VideoExport.Fps : Time.unscaledDeltaTime);
            // Своя машина звучит из салона, поэтому расстояние до камеры учитываем сами.
            float far = Vector3.Distance(session.chaseCamera.transform.position, session.car.transform.position);
            session.car.GetComponent<CarAudio>().Loudness = Mathf.Clamp(9f / Mathf.Max(9f, far), 0.05f, 1f);
        }

        public void Keys(Keyboard keys)
        {
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (screen.Choosing) screen.ShowChoice(false);
                else if (Recording) video.Cancel();
                else Close();
                return;
            }
            if (screen.Choosing || Recording && !video.Live) return;     // пока видео пишется само, клавиши ждут
            if (keys.spaceKey.wasPressedThisFrame) Play(!Playing);
            if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) Seek(At - 5f);
            if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) Seek(At + 5f);
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) ChangeSpeed(1);
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) ChangeSpeed(-1);
            if (keys.cKey.wasPressedThisFrame) Shots.Choose(Shots.Index + 1);
            if (keys.vKey.wasPressedThisFrame && CarCount > 1) NextCar(1);
            if (keys.hKey.wasPressedThisFrame) screen.ToggleBar();
            if (keys.pKey.wasPressedThisFrame && !Recording) OpenPhoto();
            if (keys.iKey.wasPressedThisFrame && !Recording) MarkStart();
            if (keys.oKey.wasPressedThisFrame && !Recording) MarkEnd();
        }

        public bool OnPanel(Vector2 mouse) => screen.Covers(mouse);

        public void OpenPhoto()
        {
            Play(false);
            screen.style.display = UnityEngine.UIElements.DisplayStyle.None;
            session.photo.Open(() => screen.style.display = UnityEngine.UIElements.DisplayStyle.Flex);
        }
    }
}
