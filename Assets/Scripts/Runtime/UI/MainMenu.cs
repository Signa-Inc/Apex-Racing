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

        // Куда можно поехать: крупная строка слева, справа рисунок трассы и пара слов о ней.
        private class Mode
        {
            public string title, about;
            public System.Func<TrackPath> track;   // null — рисунка нет
            public System.Action go;
            public BigRow row;
        }

        private VisualElement flash, screen, card, names, stage, cover, leftShade, bottomShade, topBar, carBox, info;
        private Label carName, carFacts, infoTitle, infoText, infoSize;
        private readonly Label[] figures = new Label[3];
        private Plate bigNumber;
        private TrackSketch sketch;
        private Button[] styles, times;
        private Plate[] numbers;
        private Label pointed;
        private Mode[] modes;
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
        }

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

        private void Drive(Area area)
        {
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
            Label title = Big("Apex Racing", 40f, Paper);
            title.style.marginRight = 32f;
            topBar.Add(title);
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.style.flexGrow = 1f;
            topBar.Add(gap);
            // Своя подложка: за кнопками висит яркая вывеска гаража.
            VisualElement strip = PanelSheet.Line(topBar);
            strip.style.backgroundColor = SolidPanel;
            Padding(strip, 6f, 6f);
            Round(strip, 3f);
            GameOption driving = GameOptions.Find("driving");
            styles = new Button[driving.names.Length];
            for (int i = 0; i < styles.Length; i++)
            {
                int index = i;
                styles[i] = MakeButton(driving.names[i], () => { GameOptions.Set(driving, index); Refresh(); }, "btn--small");
                styles[i].tooltip = driving.hint;
                styles[i].style.marginRight = i < styles.Length - 1 ? 4f : 24f;
                strip.Add(styles[i]);
            }
            times = new Button[session.dayTime.looks.Length];
            for (int i = 0; i < times.Length; i++)
            {
                int index = i;
                times[i] = MakeButton(session.dayTime.looks[i].name, () => { session.dayTime.Choose(index); Refresh(); }, "btn--small");
                times[i].style.marginRight = i < times.Length - 1 ? 4f : 24f;
                strip.Add(times[i]);
            }
            foreach ((string text, System.Action action) in new (string, System.Action)[] { ("Параметры", session.OpenOptions), ("Авторы", session.OpenCredits), ("Выйти", Application.Quit) })
            {
                Button button = MakeButton(text, action, "btn--small");
                button.AddToClassList("btn--quiet");
                strip.Add(button);
            }
        }

        private void BuildModes()
        {
            card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.style.position = Position.Absolute;
            screen.Add(card);
            modes = new[]
            {
                new Mode { title = "Гонка", about = "Против соперников: на автодроме, в городе или на ралли. Круги и уровень выберешь перед стартом", track = () => session.race.Path, go = () => session.OpenRacePanel(RaceKind.Circuit) },
                new Mode { title = "На время", about = "Один на трассе. Рядом едет призрак твоего лучшего круга", track = () => session.race.Path, go = () => session.OpenRacePanel(RaceKind.Trial) },
                new Mode { title = "Ралли", about = "Гравий, холмы и трамплины. По умолчанию — раллийная Audi S1, другую машину выбери стрелками", track = () => session.rally.path, go = () => Drive(Area.Rally) },
                new Mode { title = "Дрифт", about = "Очки за угол и скорость. Чем дольше занос, тем больше множитель", track = () => session.driftCourse.Path, go = () => Drive(Area.Drift) },
                new Mode { title = "Драг", about = "Четверть мили по прямой против соперника. Уехал раньше зелёного — фальстарт", go = () => session.OpenRacePanel(RaceKind.Drag) },
                new Mode { title = "Город", about = "Свободная езда по улицам среди машин", track = () => session.city.circuit, go = () => Drive(Area.City) },
                new Mode { title = "Полигон", about = "Пустой автодром: проверить настройку и замерить разгон", track = () => session.path, go = () => Drive(Area.Ground) },
                new Mode { title = "Настройка машины", about = "Мотор, коробка, подвеска, шины и внешний вид. Испытания считаются сразу", go = session.OpenTuning }
            };
            for (int i = 0; i < modes.Length; i++)
            {
                int index = i;
                Mode mode = modes[i];
                mode.row = new BigRow(mode.title, () => { Choose(index); mode.go(); }, () => Choose(index));
                if (i == modes.Length - 1) mode.row.style.marginTop = 20f;     // настройка — не заезд, стоит отдельно
                card.Add(mode.row);
            }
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
            var row = new VisualElement { pickingMode = PickingMode.Ignore };      // на узком экране номера встают в два-три ряда
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.flexShrink = 1f;
            strip.Add(row);
            numbers = new Plate[CarLibrary.All.Length];
            for (int i = 0; i < numbers.Length; i++)
            {
                CarInfo one = CarLibrary.All[i];
                numbers[i] = new Plate(one.number.ToString(), 56f, 44f, 30f, numberFont);
                var button = new Button(() => { session.ChooseCar(one); Refresh(); }) { name = "car-" + one.id, tooltip = one.title, focusable = false };
                foreach (string old in new System.Collections.Generic.List<string>(button.GetClasses())) button.RemoveFromClassList(old);
                button.AddToClassList("number");
                button.Add(numbers[i]);
                Plate plate = numbers[i];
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
                button.style.marginBottom = 4f;
                row.Add(button);
            }
            strip.Add(CarArrow("›", 1));
            pointed = Text("", 20f, Paper);                 // какая машина под мышкой
            pointed.style.marginLeft = 20f;
            pointed.style.flexShrink = 0f;
            Shade(pointed);
            strip.Add(pointed);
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
            if (index != chosen && index < modes.Length - 1) SuitLater(index);
            chosen = index;
            for (int i = 0; i < modes.Length; i++) modes[i].row.Mark(i == chosen);
            Mode mode = modes[chosen];
            TrackPath track = mode.track?.Invoke();
            bool tuning = chosen == modes.Length - 1;
            sketch.style.display = tuning ? DisplayStyle.None : DisplayStyle.Flex;
            sketch.Show(track);
            infoTitle.text = mode.title;
            infoSize.style.display = tuning ? DisplayStyle.None : DisplayStyle.Flex;
            infoSize.text = track == null ? "402 м" : $"{track.points.Length * track.spacing / 1000f:0.0} км, ширина {track.width:0} м".Replace('.', ',');
            infoText.text = mode.about;
        }

        // Остановились на «Ралли» — в гараже уже стоит раллийная машина. Пробегаем мимо — ничего не меняем.
        private void SuitLater(int index)
        {
            bool rally = modes[index].title == "Ралли";
            if (rally != session.InRallySeat)
                screen.schedule.Execute(() =>
                {
                    if (!IsOpen || chosen != index) return;
                    session.SuitCar(rally);
                    Refresh();
                }).StartingIn(350);
        }

        // Меню слушается и клавиш: вверх-вниз — куда ехать, влево-вправо — на чём.
        private void Update()
        {
            if (IsOpen && flash != null) flash.style.opacity = session.chaseCamera.CutFlash;
            Keyboard keys = Keyboard.current;
            if (!IsOpen || keys == null || modes == null || session.InMenuPanel || cover.style.display == DisplayStyle.Flex) return;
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
                leftShade.style.display = DisplayStyle.Flex;
                leftShade.style.width = Mathf.Min(900f, size.x * 0.5f);
                bottomShade.style.height = 420f;
            }
            else
            {
                card.style.top = StyleKeyword.Auto;
                card.style.bottom = carHeight + 64f;
                info.style.top = StyleKeyword.Auto;
                info.style.bottom = carHeight + 72f;
                leftShade.style.display = DisplayStyle.None;
                bottomShade.style.height = size.y * 0.72f;
            }
            info.style.right = Edge;
            names.style.width = wide ? 640f : size.x - Edge * 2f - 180f;
            pointed.style.display = wide ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (Plate number in numbers) number.style.width = wide ? 62f : 54f;
            session.chaseCamera.SetShowroomArea(wide
                ? Rect.MinMaxRect(Mathf.Min(0.3f, 520f / size.x), 0.1f, 1f - 420f / size.x, 1f - 210f / size.y)
                : new Rect(0.04f, 0.07f, 0.92f, 0.36f));
        }

        // Пока открыты параметры, карточка меню не должна просвечивать под ними.
        public void ShowCard(bool on)
        {
            if (card == null) return;
            foreach (VisualElement part in new[] { card, topBar, carBox, info }) part.style.visibility = on ? Visibility.Visible : Visibility.Hidden;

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
            Choose(chosen);
            for (int i = 0; i < styles.Length; i++) styles[i].EnableInClassList("btn--on", GameOptions.Find("driving").Value == i);
            for (int i = 0; i < times.Length; i++) times[i].EnableInClassList("btn--on", session.dayTime.Current == i);
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0f;
        }
    }
}
