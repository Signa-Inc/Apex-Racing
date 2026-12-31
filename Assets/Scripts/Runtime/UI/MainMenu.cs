using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Главное меню: машина в гараже и выбор, куда поехать.
    [RequireComponent(typeof(UIDocument))]
    public class MainMenu : MonoBehaviour
    {
        public GameSession session;
        public Font numberFont;

        private const float Edge = 72f;

        public bool IsOpen { get; private set; }
        private GameUpdate available;
        private System.Uri feed;
        private UpdateBox update;
        private int dismissed = -1;
        public bool UpdateOpen => update != null || dismissed == Time.frameCount;

        private async void Start()
        {
            if (Application.isEditor || Application.platform != RuntimePlatform.WindowsPlayer) return;
            feed = GameUpdate.Feed(System.Environment.GetCommandLineArgs(), Application.isBatchMode, DemoRun.Active);
            if (feed == null) return;
            string current = Application.version;
            var stop = destroyCancellationToken;
            try { available = await System.Threading.Tasks.Task.Run(() => GameUpdate.Check(feed, current, stop)); }
            catch (System.Exception) { } // Сеть не нужна для запуска игры.
        }

        private void OfferUpdate()
        {
            // Не отбираем мышь во время нажатия кнопки или поворота камеры.
            if (Mouse.current is Mouse mouse && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) return;
            screen.SetEnabled(false);
            update = new UpdateBox(available, feed, destroyCancellationToken, () =>
            {
                dismissed = Time.frameCount;
                update.RemoveFromHierarchy();
                update = null;
                screen.SetEnabled(true);
            });
            available = null;
            screen.parent.Add(update);
        }

        // Куда можно поехать: крупная строка слева, справа рисунок трассы и пара слов о ней.
        private class Mode
        {
            public string title, about, size;      // size — длина, если трассы нет, а сказать о ней есть что
            public System.Func<TrackPath> track;   // null — рисунка нет
            public System.Action go;
            public BigRow row;
        }

        private VisualElement flash, screen, card, names, stage, cover, leftShade, rightShade, bottomShade, topBar, carBox, info;
        private Label carName, carFacts, infoTitle, infoText, infoSize;
        private readonly Label[] figures = new Label[3];
        private Plate bigNumber;
        private TrackSketch sketch;
        private Plate[] numbers;
        private Label pointed;
        private Mode[] modes, top, single;         // modes — список, который сейчас на экране
        private int chosen;

        // Первый показ: физика несколько мгновений ставит машину на колёса, экран в это время тёмный.
        public void OpenAtStart()
        {
            Build();
            StartCoroutine(Settle());
        }

        private IEnumerator Settle()
        {
            IsOpen = true;
            CarAudio.Muted = true;
            session.driver.enabled = false;
            session.hud.SetDrivingVisible(false);
            cover.style.display = DisplayStyle.Flex;
            screen.style.display = DisplayStyle.Flex;
            yield return new WaitForSeconds(0.6f);
            CarAudio.Muted = false;
            session.driver.enabled = true;
            cover.style.display = DisplayStyle.None;
            IsOpen = false;
            Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            if (screen == null) Build();
            IsOpen = true;
            Time.timeScale = 0f;
            screen.style.display = DisplayStyle.Flex;
            session.hud.SetDrivingVisible(false);
            session.ShowGarage(true);
            session.chaseCamera.AutoTurn = 5f;
            Arrange(screen.layout.size);
            Refresh();
            SettleTape();
        }

        // Пока меню скрыто, плавный сдвиг ряда не доигрывается и застревает: при появлении ставим ряд сразу на место.
        private void SettleTape()
        {
            Glide(0f);
            tape.style.translate = new Translate(-firstShown * plateStep - 1f, 0f);
            tape.schedule.Execute(() =>
            {
                ShowChosen();
                tape.schedule.Execute(() => Glide(0.18f)).ExecuteLater(60);
            }).ExecuteLater(30);
        }

        private void Glide(float seconds) => tape.style.transitionDuration = new System.Collections.Generic.List<TimeValue> { new TimeValue(seconds) };

        // Убрать меню. Гараж остаётся, если дальше открывается настройка.
        public void Close(bool drive)
        {
            if (!IsOpen) return;
            IsOpen = false;
            screen.style.display = DisplayStyle.None;
            session.chaseCamera.AutoTurn = 0f;
            if (!drive) return;
            session.ShowGarage(false);
            session.hud.SetDrivingVisible(true);
            Time.timeScale = 1f;
        }

        public void Drive(Area area)
        {
            session.SuitSetup(area);
            Close(true);
            session.GoTo(area);
        }

        private void Build()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = new VisualElement { name = "menu" };
            Stretch(screen);
            screen.style.display = DisplayStyle.None;
            root.Add(screen);

            stage = new VisualElement();
            Stretch(stage);
            stage.RegisterCallback<PointerDownEvent>(e => stage.CapturePointer(e.pointerId));
            stage.RegisterCallback<PointerUpEvent>(e => stage.ReleasePointer(e.pointerId));
            stage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (stage.HasPointerCapture(e.pointerId)) session.chaseCamera.Orbit(e.deltaPosition.x * 0.25f, e.deltaPosition.y * 0.15f, 0f);
            });
            stage.RegisterCallback<WheelEvent>(e => session.chaseCamera.Orbit(0f, 0f, Mathf.Clamp(e.delta.y, -3f, 3f) * 0.04f));
            screen.Add(stage);
            flash = new VisualElement { pickingMode = PickingMode.Ignore };
            Stretch(flash);
            flash.style.backgroundColor = Ink;
            flash.style.opacity = 0f;
            screen.Add(flash);

            leftShade = Scrim(true, false, 0.86f);
            Place(leftShade, left: 0f, top: 0f, bottom: 0f);
            screen.Add(leftShade);
            rightShade = Scrim(true, true, 0.8f);       // под описанием режима: на светлом кузове его не прочесть
            Place(rightShade, right: 0f, top: 0f, bottom: 0f);
            screen.Add(rightShade);
            bottomShade = Scrim(false, false, 0.88f);   // у текстуры первая строка внизу
            Place(bottomShade, left: 0f, right: 0f, bottom: 0f);
            screen.Add(bottomShade);

            VisualElement topShade = Scrim(false, true, 0.94f);
            Place(topShade, left: 0f, right: 0f, top: 0f);
            topShade.style.height = 200f;
            screen.Add(topShade);
            BuildTop();
            BuildModes();
            BuildInfo();
            BuildCar();

            cover = new VisualElement();
            Stretch(cover);
            cover.style.backgroundColor = Color.black;
            cover.style.display = DisplayStyle.None;
            screen.Add(cover);
            screen.RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.size));
        }

        private void BuildTop()
        {
            topBar = new VisualElement();
            Place(topBar, left: Edge, right: Edge, top: 40f);
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.flexWrap = Wrap.Wrap;
            screen.Add(topBar);
            Label title = Big("Full Lock", 40f, Paper);
            title.style.marginRight = 32f;
            topBar.Add(title);
        }

        private void BuildModes()
        {
            card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.style.position = Position.Absolute;
            screen.Add(card);
            top = new[]
            {
                new Mode { title = "Сюжет", go = session.OpenStory },
                new Mode { title = "Одиночная игра", about = "Гонки, ралли, драг, дрифт и свободная езда на любой машине", go = () => ShowList(single, 0) },
                new Mode { title = "Мультиплеер", about = "Твои рекорды. Позже можно будет ездить по карте со всеми", go = session.OpenOnline },
                new Mode { title = "Тюнинг", about = "Мотор, коробка, подвеска, шины и внешний вид. Испытания считаются сразу", go = session.OpenTuning },
                new Mode { title = "Галерея", about = "Твои снимки, видео и сохранённые повторы", go = session.OpenGallery },
                new Mode { title = "Настройки", about = "Графика, управление, клавиши и звук", go = session.OpenOptions },
                new Mode { title = "Авторы", about = "Чьи машины и звуки в игре", go = session.OpenCredits },
                new Mode { title = "Выйти", about = "Всё уже сохранено", go = Application.Quit }
            };
            single = new[]
            {
                new Mode { title = "Гонка", about = "Против соперников. Трассу, число машин и круги выберешь перед стартом", track = () => session.race.RoadCourse.path, go = () => session.OpenRacePanel(RaceKind.Circuit) },
                new Mode { title = "На время", about = "Один на трассе. Рядом едет призрак твоего лучшего круга", track = () => session.race.RoadCourse.path, go = () => session.OpenRacePanel(RaceKind.Trial) },
                new Mode { title = "Ралли", about = "Грунт, холмы и трамплины. Гонка с соперниками или заезд на время, на любой машине", track = () => session.rally.path, go = () => session.OpenRacePanel(RaceKind.Circuit, true) },
                new Mode { title = "Драг", size = "402 м – 1,6 км", about = "Четверть, половина или целая миля по прямой. Соперник каждый раз новый, сложность выберешь перед стартом. Держи газ и ручник, отпусти ручник на зелёный: раньше — фальстарт", go = () => session.OpenRacePanel(RaceKind.Drag) },
                new Mode { title = "Дрифт", about = "Соревнование за очки или спокойная тренировка. Очки дают за угол и скорость, длинный занос их умножает", track = () => session.driftCourse.Path, go = () => session.OpenRacePanel(RaceKind.Drift) },
                new Mode { title = "Свободная езда", about = "Город с пригородом и промзоной, село, горный перевал, лес, ралли или пустой автодром", track = () => session.CourseIn(RaceControl.FreeAreas[session.race.FreePlace.Value]).path, go = () => session.OpenRacePanel(RaceKind.None) },
                new Mode { title = "Карта", about = "Весь мир сверху: выбери место и поезжай прямо туда", go = session.OpenMap },
                new Mode { title = "Назад", about = "В главное меню", go = Back }
            };
            Build(top);
            Build(single);
            ShowList(top, 0);
        }

        private void Build(Mode[] list)
        {
            for (int i = 0; i < list.Length; i++)
            {
                int index = i;
                Mode mode = list[i];
                mode.row = new BigRow(mode.title, () => { Choose(index); mode.go(); }, () => Choose(index));
                if (i == list.Length - 1) mode.row.style.marginTop = 20f;     // выход стоит отдельно
            }
        }

        private void ShowList(Mode[] list, int index)
        {
            modes = list;
            card.Clear();
            foreach (Mode mode in modes) card.Add(mode.row);
            if (sketch != null) Choose(index);
        }

        // Из одиночной игры — в главный список.
        public void Back()
        {
            if (modes == single) ShowList(top, 1);
        }

        private void BuildInfo()
        {
            info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.style.position = Position.Absolute;
            info.style.width = 400f;
            info.style.alignItems = Align.FlexEnd;
            screen.Add(info);
            sketch = new TrackSketch();
            sketch.style.width = 340f;
            sketch.style.height = 240f;
            info.Add(sketch);
            infoTitle = Big("", 40f, Paper);
            infoTitle.style.marginTop = 12f;
            Shade(infoTitle);
            info.Add(infoTitle);
            infoSize = Text("", 20f, Paper);
            Shade(infoSize);
            info.Add(infoSize);
            infoText = Text("", 18f, Soft);
            infoText.style.whiteSpace = WhiteSpace.Normal;
            infoText.style.unityTextAlign = TextAnchor.UpperRight;
            infoText.style.maxWidth = 340f;
            infoText.style.marginTop = 4f;
            Shade(infoText);
            info.Add(infoText);
        }

        private void BuildCar()
        {
            carBox = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(carBox, left: Edge, right: Edge, bottom: 40f);
            screen.Add(carBox);
            carBox.RegisterCallback<GeometryChangedEvent>(e => Arrange(screen.layout.size));   // под ней стоит список заездов

            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.flexWrap = Wrap.Wrap;
            line.style.marginBottom = 16f;
            carBox.Add(line);
            bigNumber = new Plate("", 124f, 88f, 72f, numberFont);
            bigNumber.style.marginRight = 20f;
            line.Add(bigNumber);
            names = new VisualElement { pickingMode = PickingMode.Ignore };
            names.style.marginRight = 32f;
            line.Add(names);
            carName = Big("", 52f, Paper);
            Ellipsis(carName);
            names.Add(carName);
            carFacts = Text("", 19f, Soft);
            Ellipsis(carFacts);
            names.Add(carFacts);
            string[] units = { "л.с.", "Н·м", "кг" };
            for (int i = 0; i < figures.Length; i++)
            {
                var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                cell.style.flexDirection = FlexDirection.Row;
                cell.style.alignItems = Align.FlexEnd;
                cell.style.marginRight = 32f;
                figures[i] = Big("", 52f, Paper);
                cell.Add(figures[i]);
                Label unit = Text(units[i], 19f, Soft);
                unit.style.marginLeft = 6f;
                unit.style.marginBottom = 9f;
                cell.Add(unit);
                line.Add(cell);
            }

            // Вся стоянка: номера машин в ряд.
            var strip = new VisualElement { pickingMode = PickingMode.Ignore };
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.flexWrap = Wrap.NoWrap;
            carBox.Add(strip);
            strip.Add(CarArrow("‹", -1));
            // Видно не больше одиннадцати машин, остальные — дальше по ленте. Колесо мыши листает её, не меняя машину.
            window = new VisualElement();
            window.style.overflow = Overflow.Hidden;
            window.style.flexShrink = 0f;
            window.RegisterCallback<WheelEvent>(e =>
            {
                Scroll(firstShown + (e.delta.y > 0f ? 1 : -1));
                e.StopPropagation();
            });
            strip.Add(window);
            var row = tape = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.transitionProperty = new System.Collections.Generic.List<StylePropertyName> { "translate" };
            row.style.transitionDuration = new System.Collections.Generic.List<TimeValue> { new TimeValue(0.18f) };
            row.style.transitionTimingFunction = new System.Collections.Generic.List<EasingFunction> { EasingMode.EaseOut };
            window.Add(row);
            numbers = new Plate[CarLibrary.All.Length];
            for (int i = 0; i < numbers.Length; i++)
            {
                CarInfo one = CarLibrary.All[i];
                numbers[i] = new Plate(one.number.ToString(), 56f, 44f, 30f, numberFont);
                var button = new Button { name = "car-" + one.id, tooltip = one.title, focusable = false };
                foreach (string old in new System.Collections.Generic.List<string>(button.GetClasses())) button.RemoveFromClassList(old);
                button.AddToClassList("number");
                button.style.flexShrink = 0f;             // лента длиннее окна: лишнее прокручивается, а не сжимается
                button.Add(numbers[i]);
                Plate plate = numbers[i];
                // Берём машину сразу по нажатию: пока лента едет, отпустить кнопку мыши можно уже над другим номером.
                button.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    pickedByMouse = true;                 // номер не должен убегать из-под мыши
                    session.ChooseCar(one);
                    Refresh();
                }, TrickleDown.TrickleDown);
                button.RegisterCallback<PointerEnterEvent>(e =>
                {
                    if (session.Info != one) plate.Paper = new Color(0.3f, 0.3f, 0.31f);
                    pointed.text = one.title;
                });
                button.RegisterCallback<PointerLeaveEvent>(e =>
                {
                    PaintNumber(plate, session.Info == one);
                    pointed.text = "";
                });
                row.Add(button);
            }
            strip.Add(CarArrow("›", 1));
            place = Text("", 19f, Soft);                   // какая по счёту
            place.style.marginLeft = 16f;
            place.style.flexShrink = 0f;
            strip.Add(place);
            pointed = Text("", 20f, Paper);                 // какая машина под мышкой
            pointed.style.marginLeft = 24f;
            pointed.style.flexShrink = 0f;
            Shade(pointed);
            strip.Add(pointed);
        }

        private const int MostShown = 11;
        private VisualElement window, tape;
        private Label place;
        private int firstShown, shown = MostShown;
        private bool pickedByMouse;
        private float plateStep = 66f;

        private void Scroll(int first)
        {
            firstShown = Mathf.Clamp(first, 0, Mathf.Max(0, numbers.Length - shown));
            tape.style.translate = new Translate(-firstShown * plateStep, 0f);
        }

        // Выбранная машина держится посередине ленты: при листании стрелками та едет на один номер.
        // После щелчка по номеру лента стоит на месте, пока выбранный не оказался с краю.
        private void ShowChosen()
        {
            int index = System.Array.IndexOf(CarLibrary.All, session.Info);
            bool left = firstShown > 0 && index < firstShown + 1, right = firstShown + shown < numbers.Length && index > firstShown + shown - 2;
            if (!pickedByMouse || left || right) Scroll(index - shown / 2);
            else Scroll(firstShown);
            pickedByMouse = false;
        }

        private static void PaintNumber(Plate plate, bool on)
        {
            plate.Paper = on ? Paper : new Color(0.15f, 0.155f, 0.165f, 0.92f);
            plate.Ink = on ? Ink : Paper;
        }

        private Button CarArrow(string text, int step)
        {
            Button arrow = MakeButton(text, () => { session.StepCar(step); Refresh(); }, "btn--arrow");
            arrow.name = step < 0 ? "car-previous" : "car-next";
            arrow.focusable = false;
            arrow.style.height = 44f;
            arrow.style.flexShrink = 0f;
            arrow.style.marginRight = step < 0 ? 8f : 0f;
            arrow.style.marginLeft = 0f;
            return arrow;
        }

        private void Choose(int index)
        {
            index = (index + modes.Length) % modes.Length;
            chosen = index;
            for (int i = 0; i < modes.Length; i++) modes[i].row.Mark(i == chosen);
            Mode mode = modes[chosen];
            TrackPath track = mode.track?.Invoke();
            // Там, где нет одной трассы, показывать нечего.
            bool bare = track == null && mode.size == null;
            sketch.style.display = bare ? DisplayStyle.None : DisplayStyle.Flex;
            sketch.Show(track);
            infoTitle.text = mode.title;
            infoSize.style.display = bare ? DisplayStyle.None : DisplayStyle.Flex;
            infoSize.text = track == null ? mode.size : $"{track.points.Length * track.spacing / 1000f:0.0} км".Replace('.', ',');
            infoText.text = mode.about ?? StoryAbout();
        }

        private string StoryAbout()
        {
            StorySave save = session.story.Save;
            StoryEvent next = save.NextIn(save.Chapter);
            string who = next == null ? "Сюжет пройден. Можно ехать на деньги и добирать детали" : $"Следующий соперник: {StoryBook.Person(next.rival).name}";
            return $"Обгоняй соперников района, прокачивай машину и доберись до босса.\n\nГлава {save.Chapter + 1}. {StoryBook.Chapters[save.Chapter].title}\n{who}\nНа счету {StoryMode.Money(save.money)}";
        }

        // Меню слушается и клавиш: вверх-вниз — куда ехать, влево-вправо — на чём.
        private void Update()
        {
            if (IsOpen && flash != null) flash.style.opacity = session.chaseCamera.CutFlash;
            if (!IsOpen || UpdateOpen || modes == null || session.InMenuPanel || cover.style.display == DisplayStyle.Flex) return;
            if (available != null && modes == top)
            {
                OfferUpdate();
                if (UpdateOpen) return;
            }
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) Choose(chosen + 1);
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) Choose(chosen - 1);
            int step = keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame ? 1 : keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame ? -1 : 0;
            if (step != 0)
            {
                session.StepCar(step);
                Refresh();
            }
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) modes[chosen].go();
        }

        // Широкий экран: заезды слева, трасса справа, машина посередине. Вертикальный: машина сверху, остальное под ней.
        private void Arrange(Vector2 size)
        {
            if (!IsOpen || !(size.x > 1f && size.y > 1f)) return; // пока меню скрыто, размеры — «не число»
            bool wide = size.x > size.y;
            float carHeight = carBox.layout.height > 1f ? carBox.layout.height : 260f;
            card.style.left = Edge - 28f;
            if (wide)
            {
                card.style.top = 124f;
                card.style.bottom = StyleKeyword.Auto;
                info.style.top = 128f;
                info.style.bottom = StyleKeyword.Auto;
                leftShade.style.display = rightShade.style.display = DisplayStyle.Flex;
                rightShade.style.width = Mathf.Min(620f, size.x * 0.34f);
                leftShade.style.width = Mathf.Min(900f, size.x * 0.5f);
                bottomShade.style.height = 420f;
            }
            else
            {
                card.style.top = StyleKeyword.Auto;
                card.style.bottom = carHeight + 64f;
                info.style.top = StyleKeyword.Auto;
                info.style.bottom = carHeight + 72f;
                leftShade.style.display = rightShade.style.display = DisplayStyle.None;
                bottomShade.style.height = size.y * 0.72f;
            }
            info.style.right = Edge;
            names.style.width = wide ? 640f : size.x - Edge * 2f - 180f;
            pointed.style.display = wide ? DisplayStyle.Flex : DisplayStyle.None;
            plateStep = 66f;
            shown = Mathf.Clamp(Mathf.FloorToInt((size.x - Edge * 2f - 190f) / plateStep), 3, MostShown);
            window.style.width = shown * plateStep;
            foreach (Plate number in numbers) number.style.width = 62f;
            ShowChosen();
            carArea = wide
                ? Rect.MinMaxRect(Mathf.Min(0.3f, 520f / size.x), 0.1f, 1f - 420f / size.x, 1f - 210f / size.y)
                : new Rect(0.04f, 0.07f, 0.92f, 0.36f);
            PlaceCar();
        }

        // Где на экране стоит машина, когда открыто меню. Другие экраны сдвигают камеру и потом возвращают.
        private Rect carArea = new Rect(0.04f, 0.07f, 0.92f, 0.36f);
        public void PlaceCar() => session.chaseCamera.SetShowroomArea(carArea);

        // Пока открыты параметры, карточка меню не должна просвечивать под ними.
        public void ShowCard(bool on)
        {
            if (card == null) return;
            foreach (VisualElement part in new[] { card, topBar, carBox, info }) part.style.visibility = on ? Visibility.Visible : Visibility.Hidden;
            if (on) SettleTape();

        }

        public void Refresh()
        {
            if (screen == null) return;
            CarSpec spec = session.car.Spec;
            bigNumber.Text = session.Info.number.ToString();
            carName.text = session.Info.title;
            carFacts.text = $"{session.Info.facts}. Конфиг «{session.DisplayName(session.Setup)}»";
            figures[0].text = $"{spec.engine.PeakPower(out _):0}";
            figures[1].text = $"{spec.engine.PeakTorque():0}";
            figures[2].text = $"{spec.body.mass:0}";
            for (int i = 0; i < numbers.Length; i++) PaintNumber(numbers[i], CarLibrary.All[i] == session.Info);
            place.text = $"{System.Array.IndexOf(CarLibrary.All, session.Info) + 1} из {numbers.Length}";
            ShowChosen();
            Choose(chosen);
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0f;
        }
    }
}
