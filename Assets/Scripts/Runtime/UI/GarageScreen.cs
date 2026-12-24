using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;
using Position = UnityEngine.UIElements.Position;

namespace ApexRacing
{
    // Экран настройки: слева конфиги, справа ползунки, внизу замеры настоящей физики и сравнение.
    [RequireComponent(typeof(UIDocument))]
    public class GarageScreen : MonoBehaviour
    {
        private const string LookGroup = "Вид";
        private const double BenchBudgetMs = 7.0;       // сколько времени кадра можно отдать испытаниям
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

        private static readonly Color[] PaintColors =
        {
            new Color(0.02f, 0.13f, 0.55f), new Color(0.62f, 0.02f, 0.02f), new Color(0.85f, 0.2f, 0.01f), new Color(0.85f, 0.58f, 0.02f),
            new Color(0.03f, 0.3f, 0.08f), new Color(0.02f, 0.38f, 0.42f), new Color(0.22f, 0.04f, 0.4f), new Color(0.7f, 0.08f, 0.28f),
            new Color(0.8f, 0.8f, 0.8f), new Color(0.32f, 0.33f, 0.35f), new Color(0.08f, 0.085f, 0.09f), new Color(0.012f, 0.012f, 0.013f)
        };
        private static readonly Color[] RimColors =
        {
            new Color(0.36f, 0.37f, 0.39f), new Color(0.75f, 0.75f, 0.76f), new Color(0.02f, 0.02f, 0.022f), new Color(0.45f, 0.28f, 0.07f),
            new Color(0.75f, 0.72f, 0.65f), new Color(0.5f, 0.03f, 0.02f)
        };
        private static readonly Color[] CaliperColors =
        {
            new Color(0.55f, 0.03f, 0.02f), new Color(0.75f, 0.5f, 0.02f), new Color(0.02f, 0.15f, 0.55f), new Color(0.1f, 0.45f, 0.08f), new Color(0.03f, 0.03f, 0.03f)
        };
        private static readonly Color[] NeonColors =
        {
            new Color(0.1f, 0.55f, 1f), new Color(0.65f, 0.12f, 1f), new Color(1f, 0.1f, 0.25f), new Color(0.15f, 1f, 0.35f), new Color(1f, 0.5f, 0.08f), new Color(0.8f, 0.9f, 1f)
        };

        public GameSession session;
        public Font numberFont;

        public bool IsOpen { get; private set; }
        public bool IsTyping => nameField != null && nameField.focusController?.focusedElement is VisualElement focused
                                && (focused == nameField || nameField.Contains(focused));
        public bool TestsFinished => IsOpen && settleTimer <= 0f && ReportOf(currentSpec).done && ReportOf(compareSpec).done;
        public CarReport CurrentReport => ReportOf(currentSpec);

        // Строка таблицы замеров.
        private class Metric
        {
            public string name, unit, format;
            public bool lowerIsBetter;
            public bool neutral;                       // просто число: больше или меньше – не лучше и не хуже
            public Func<CarReport, float> get;
            public Label mine, other, change;
        }

        private readonly Metric[] metrics =
        {
            new Metric { name = "Мощность", unit = "л.с.", format = "0", get = r => r.power },
            new Metric { name = "Момент", unit = "Н·м", format = "0", get = r => r.torque },
            new Metric { name = "0–100 км/ч", unit = "с", format = "0.00", lowerIsBetter = true, get = r => r.to100 },
            new Metric { name = "402 м", unit = "с", format = "0.00", lowerIsBetter = true, get = r => r.quarterTime },
            new Metric { name = "Максималка", unit = "км/ч", format = "0", get = r => r.topSpeed },
            new Metric { name = "Торможение 100–0", unit = "м", format = "0.0", lowerIsBetter = true, get = r => r.brakeDistance },
            new Metric { name = "Поворот, 72 км/ч", unit = "g", format = "0.00", get = r => r.gripSlow },
            new Metric { name = "Поворот, 162 км/ч", unit = "g", format = "0.00", get = r => r.gripFast },
            new Metric { name = "Масса", unit = "кг", format = "0", neutral = true, get = r => r.mass }
        };

        private Button backButton, selectedSetup;
        private VisualElement screen, stage, leftCard, rightCard, bottomCard, tabs, header, leftShade;
        private Plate plate;
        private ScrollView setupList, rows;
        private TextField nameField;
        private Button saveButton, deleteButton, restoreButton;
        private Label carLabel, setupLabel, noticeLabel, compareLabel, testLabel;
        private PowerChart chart;

        private string openGroup = "Двигатель";
        private readonly List<Action> rowRefresh = new List<Action>();
        private List<CarSetup> mine = new List<CarSetup>();
        private CarSetup compareWith = SetupLibrary.Stock();
        private CarInfo shownCar;
        private CarSetup dropped;                      // правки, которые заменили другим конфигом
        private CarSpec currentSpec, compareSpec;
        private string tuningAtOpen;
        private bool confirmReplace, confirmDelete, droppedOnRoad;
        private string currentKey, compareKey;         // чтобы не собирать описание машины каждый кадр

        private TestBench bench;
        private IEnumerator benchRun;
        private string benchKey;
        private readonly Dictionary<string, CarReport> reports = new Dictionary<string, CarReport>();
        private float settleTimer, tableTimer;

        // --- Открыть и закрыть ---

        public void Open()
        {
            if (IsOpen) return;
            if (screen == null)
                Build();
            IsOpen = true;
            Time.timeScale = 0f;

            if (shownCar != session.Info) // пересели: чужие правки и сравнение сюда не относятся
            {
                shownCar = session.Info;
                carLabel.text = shownCar.title;
                carLabel.style.fontSize = 48f * Mathf.Min(1f, 16f / shownCar.title.Length);      // длинное имя мельче, а не с многоточием
                plate.Text = shownCar.number.ToString();
                compareWith = SetupLibrary.Stock();
                if (droppedCar != shownCar)
                {
                    dropped = null;
                    droppedOnRoad = false;
                }
            }
            ReloadSetups();
            backButton.text = session.InMenu ? "Назад в меню" : "За руль";
            screen.style.display = DisplayStyle.Flex;
            Arrange(screen.layout.size);
            session.hud.SetDrivingVisible(false);
            session.ShowGarage(true);
            tuningAtOpen = JsonUtility.ToJson(session.Setup.Build(session.Stock));
            SetNotice(droppedOnRoad ? $"Правки «{dropped.name}» не сохранены." : "");
            droppedOnRoad = false;
            SetupChanged(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            (screen.focusController?.focusedElement as VisualElement)?.Blur();
            screen.style.display = DisplayStyle.None;
            session.hud.SetupName = session.DisplayName(session.Setup);
            if (tuningAtOpen != JsonUtility.ToJson(currentSpec)) session.meter.ClearResults();
            SetupStore.SaveLast(session.Setup);
            StopBench();
            session.TuningClosed();
        }

        private void OnDestroy() => StopBench();

        // Окно закрыли крестиком прямо из настройки: правки не теряем.
        private void OnApplicationQuit()
        {
            if (IsOpen) SetupStore.SaveLast(session.Setup);
        }

        // --- Построение ---

        private void Build()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = new VisualElement { name = "garage" };
            Fill(screen);
            root.Add(screen);

            // Пустое место между панелями вращает машину.
            stage = new VisualElement();
            Fill(stage);
            stage.RegisterCallback<PointerDownEvent>(e => stage.CapturePointer(e.pointerId));
            stage.RegisterCallback<PointerUpEvent>(e => stage.ReleasePointer(e.pointerId));
            stage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (stage.HasPointerCapture(e.pointerId)) session.chaseCamera.Orbit(e.deltaPosition.x * 0.25f, e.deltaPosition.y * 0.15f, 0f);
            });
            stage.RegisterCallback<WheelEvent>(e => session.chaseCamera.Orbit(0f, 0f, Mathf.Clamp(e.delta.y, -3f, 3f) * 0.04f));
            screen.Add(stage);

            // Буквы WASD не должны переводить фокус с поля имени на кнопки.
            screen.RegisterCallback<NavigationMoveEvent>(e =>
            {
                e.StopPropagation();
                screen.focusController.IgnoreEvent(e);
            }, TrickleDown.TrickleDown);

            BuildSetups();
            BuildSliders();
            BuildMetrics();
            screen.RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.size));
        }

        // Камера получает те же границы, по которым расставлены листы.
        private void Arrange(Vector2 size)
        {
            if (!IsOpen || !(size.x > 1 && size.y > 1)) return;
            const float headerHeight = 128, benchHeight = 320, side = 336, tools = 560;
            bool wide = size.x >= 1500;
            float split = wide ? size.x - tools : Mathf.Min(side, size.x - tools);
            float benchTop = size.y - benchHeight;
            float top = wide ? headerHeight : Mathf.Round(size.y * 0.36f / 4) * 4;
            float workHeight = benchTop - top;
            Box(header, 32, 24, (wide ? split : size.x) - 64, 88);
            // На низком широком экране замерам хватает места справа от списка, и список идёт до низа.
            bool low = size.x >= 1900;
            Box(leftCard, 0, top, wide ? side : split, low ? size.y - top : workHeight);
            Box(rightCard, split, wide ? 0 : top, size.x - split, wide ? size.y : workHeight);
            Box(bottomCard, low ? side : 0, benchTop, wide ? split - (low ? side : 0) : size.x, benchHeight);
            Box(leftShade, 0, 0, 560, low ? size.y : benchTop);
            leftShade.style.display = wide ? DisplayStyle.Flex : DisplayStyle.None;
            leftCard.style.backgroundColor = wide ? Color.clear : SolidPanel;
            float left = wide ? side : 0;
            float right = wide ? split : size.x;
            float bottom = wide ? benchTop : top;
            session.chaseCamera.SetShowroomArea(Rect.MinMaxRect((left + (wide ? 48 : 0)) / size.x, headerHeight / size.y,
                (right - (wide ? 16 : 0)) / size.x, bottom / size.y));
        }

        private static void Box(VisualElement part, float left, float top, float width, float height)
        {
            Place(part, left: left, top: top);
            part.style.width = width;
            part.style.height = height;
        }

        private void BuildSetups()
        {
            leftShade = Scrim(true, false, 1);
            screen.Add(leftShade);
            VisualElement topShade = Scrim(false, true, 0.84f);
            Place(topShade, left: 0, right: 0, top: 0);
            topShade.style.height = 184;
            screen.Add(topShade);

            header = PanelSheet.Line(screen);
            header.pickingMode = PickingMode.Ignore;
            plate = new Plate("", 116, 80, 64, numberFont);
            header.Add(plate);
            var names = new VisualElement { pickingMode = PickingMode.Ignore };
            names.style.marginLeft = 20;
            names.style.flexShrink = 1;
            names.style.flexGrow = 1;                          // ширина от экрана, а не от прошлого имени
            header.Add(names);
            carLabel = Big("", 48, Paper);
            setupLabel = Big("", 28, Soft);
            Ellipsis(carLabel);
            Ellipsis(setupLabel);
            names.Add(carLabel);
            names.Add(setupLabel);

            leftCard = new VisualElement();
            Padding(leftCard, 24, 16);
            screen.Add(leftCard);
            setupList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            setupList.style.flexGrow = 1;
            setupList.style.minHeight = 0;
            setupList.contentContainer.style.paddingRight = 8;
            leftCard.Add(setupList);

            noticeLabel = Text("", 17, Paper);
            noticeLabel.style.whiteSpace = WhiteSpace.Normal;
            noticeLabel.style.marginTop = 8;
            leftCard.Add(noticeLabel);
            restoreButton = MakeButton("Вернуть правки", RestoreDropped, "btn--small");
            restoreButton.style.marginTop = 8;
            leftCard.Add(restoreButton);

            Label caption = Text("Имя конфига", 16, Soft);
            caption.style.marginTop = 12;
            caption.style.marginBottom = 4;
            leftCard.Add(caption);
            nameField = new TextField { maxLength = SetupStore.MaxNameLength };
            nameField.AddToClassList("name-field");
            nameField.RegisterValueChangedCallback(_ => ResetConfirm());
            leftCard.Add(nameField);
            VisualElement row = PanelSheet.Line(leftCard);
            row.style.marginTop = 4;
            saveButton = MakeButton("Сохранить", Save, "btn--quiet");
            deleteButton = MakeButton("Удалить", Delete, "btn--quiet");
            foreach (Button button in new[] { saveButton, deleteButton })
            {
                button.AddToClassList("btn--small");
                button.style.flexGrow = 1;
                button.style.flexBasis = 0;
                row.Add(button);
            }
            backButton = MakeButton("", Close, "btn--main");
            backButton.style.marginTop = 12;
            leftCard.Add(backButton);
            foreach (VisualElement part in leftCard.Children())
                if (part != setupList) part.style.flexShrink = 0;      // сжимается только список: он прокручивается
        }

        private void BuildSliders()
        {
            rightCard = new VisualElement();
            rightCard.style.backgroundColor = SolidPanel;
            Padding(rightCard, 24, 24);
            screen.Add(rightCard);
            tabs = PanelSheet.Line(rightCard);
            tabs.style.flexWrap = Wrap.Wrap;
            FillTabs();
            rows = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 88 };
            rows.style.flexGrow = 1;
            rows.style.minHeight = 0;
            rows.style.marginTop = 8;
            rows.contentContainer.style.paddingRight = 12;
            rightCard.Add(rows);
        }

        private static List<TuneItem> ShownItems => TuningCatalog.Items;

        private void FillTabs()
        {
            tabs.Clear();
            List<string> groups = TuningCatalog.Groups;
            foreach (string group in groups) AddTab(group);
            AddTab(LookGroup);
            if (openGroup != LookGroup && !groups.Contains(openGroup)) openGroup = groups[0];
        }

        private void AddTab(string group)
        {
            Button tab = MakeButton(group, () => ShowGroup(group), "btn--small");
            tab.userData = group;
            tab.AddToClassList("sheet-index");
            tab.AddToClassList("tune-tab");
            tabs.Add(tab);
        }

        private void BuildMetrics()
        {
            bottomCard = new VisualElement();
            bottomCard.style.flexDirection = FlexDirection.Row;
            bottomCard.style.backgroundColor = SolidPanel;
            Padding(bottomCard, 24, 16);
            screen.Add(bottomCard);
            var table = new VisualElement();
            table.style.width = 520;
            table.style.flexShrink = 0;
            bottomCard.Add(table);

            VisualElement head = PanelSheet.Line(table);
            head.style.height = 36;
            testLabel = Big("", 23, Paper);
            testLabel.style.flexGrow = 1;
            Ellipsis(testLabel);
            head.Add(testLabel);
            head.Add(Column(100, Soft, "Сейчас"));
            Button before = MakeButton("‹", () => StepCompare(-1), "btn--arrow");
            before.style.width = 28;
            before.style.marginLeft = 8;            // не прижимаем к слову «Сейчас»
            head.Add(before);
            compareLabel = Text("", 16, Paper);
            compareLabel.style.width = 124;
            compareLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            Ellipsis(compareLabel);
            head.Add(compareLabel);
            head.Add(MakeButton("›", () => StepCompare(1), "btn--arrow"));
            head.Add(Column(72, Soft, "Разница"));

            foreach (Metric metric in metrics)
            {
                VisualElement line = PanelSheet.Line(table);
                line.AddToClassList("bench-line");
                Label name = Text(metric.name, 17, Soft);
                name.style.flexGrow = 1;
                Ellipsis(name);
                line.Add(name);
                line.Add(metric.mine = Column(100, Paper));
                metric.other = Column(160, Soft);
                metric.other.style.marginRight = 36;
                line.Add(metric.other);
                line.Add(metric.change = Column(72, Soft));
            }

            chart = new PowerChart();
            chart.style.flexGrow = 1;
            chart.style.flexBasis = 0;
            chart.style.marginLeft = 28;
            bottomCard.Add(chart);
        }

        // --- Список конфигов ---

        private void FillSetups()
        {
            selectedSetup = null;
            setupList.Clear();
            Caption("Готовые");
            for (int i = 0; i < session.Presets.Length; i++) AddSetup(session.Presets[i], $"F{i + 1}");
            Caption("Мои");
            if (mine.Count == 0)
            {
                Label empty = Text("Сохранённых конфигов пока нет", 16f, Soft);
                empty.style.whiteSpace = WhiteSpace.Normal;
                setupList.Add(empty);
            }
            foreach (CarSetup setup in mine) AddSetup(setup, "");
            if (selectedSetup != null)
                setupList.schedule.Execute(() =>
                {
                    if (IsOpen && selectedSetup != null) setupList.ScrollTo(selectedSetup);
                });

            void Caption(string text)
            {
                Label label = Big(text, 24, Paper);
                label.style.marginTop = 8;
                label.style.marginBottom = 4;
                setupList.Add(label);
            }
        }

        private void AddSetup(CarSetup setup, string key)
        {
            bool selected = setup.name == session.Setup.name;
            Button button = MakeButton(setup.name, () => Pick(setup), "btn--left");
            button.AddToClassList("sheet-index");
            button.AddToClassList("btn--small");
            if (selected)
            {
                selectedSetup = button;
                button.AddToClassList("btn--on");
            }
            button.style.marginBottom = 4;
            Ellipsis(button);
            if (key != "")
            {
                button.style.paddingRight = 44;
                Label hint = Big(key, 18, selected ? Ink : Soft);
                hint.style.position = Position.Absolute;
                hint.style.right = 12;
                hint.style.top = hint.style.bottom = 0f;
                hint.style.unityTextAlign = TextAnchor.MiddleRight;
                button.Add(hint);
            }
            setupList.Add(button);
        }

        private void RefreshSetupName()
        {
            string name = session.Setup.name;
            bool changed = selectedSetup != null && Changed(Original(name), session.Setup);
            setupLabel.text = changed ? name + " · изменён" : name;
            if (selectedSetup != null) selectedSetup.text = changed ? name + " (изменён)" : name;
        }

        // Перечитывает свои конфиги. Настройка для сравнения тоже могла измениться или исчезнуть.
        private void ReloadSetups()
        {
            mine = session.MySetups();
            if (IsPreset(compareWith.name)) return;
            compareWith = mine.Find(s => string.Equals(s.name, compareWith.name, StringComparison.OrdinalIgnoreCase)) ?? SetupLibrary.Stock();
        }

        private bool IsPreset(string name) => Array.Exists(session.Presets, p => p.name == name);
        private CarSetup Original(string name) => Array.Find(session.Presets, p => p.name == name) ?? mine.Find(p => p.name == name);

        public void Pick(CarSetup setup)
        {
            CarSetup before = session.Setup;
            CarSetup original = Original(before.name);
            // Готовый конфиг цвет не меняет, поэтому с ним теряются только правки механики. Свой – меняет и цвет.
            bool repainted = original != null && !IsPreset(setup.name)
                             && JsonUtility.ToJson(IsPreset(before.name) ? setup.look : original.look) != JsonUtility.ToJson(before.look);
            bool edited = original == null || repainted || !original.SameTuning(before, session.Stock);
            dropped = edited ? before.Copy(before.name) : null;
            droppedCar = session.Info;

            CarSetup next = IsPreset(setup.name) ? session.Fresh(setup) : setup.Copy(setup.name);
            session.Use(next);
            SetNotice(edited ? $"Правки «{before.name}» не сохранены." : "");
            SetupChanged(true);
        }

        // У своего конфига сохраняется и цвет, поэтому перекраска – тоже правка. Готовые цвет не хранят.
        private bool Changed(CarSetup original, CarSetup now) =>
            !original.SameTuning(now, session.Stock) || !IsPreset(original.name) && JsonUtility.ToJson(original.look) != JsonUtility.ToJson(now.look);

        private CarInfo droppedCar;      // чьи это правки

        // Конфиг сменили на ходу клавишей: правки ждут здесь.
        public void KeepDropped(CarSetup setup)
        {
            dropped = setup;
            droppedCar = session.Info;
            droppedOnRoad = true;
        }

        private void RestoreDropped()
        {
            session.Use(dropped);
            SetNotice("Правки вернулись.");
            SetupChanged(true);
        }

        private void Save()
        {
            string name = SetupStore.CleanName(nameField.value);
            if (IsPreset(name)) name = SetupStore.CleanName(name + " 2");
            bool replacesOther = mine.Exists(s => string.Equals(s.name, name, StringComparison.OrdinalIgnoreCase)) && session.Setup.name != name;
            if (replacesOther && !confirmReplace)
            {
                ResetConfirm();
                confirmReplace = true;
                saveButton.text = "Заменить?";
                SetNotice($"Конфиг «{name}» уже есть.", true);
                return;
            }

            CarSetup saved = session.Setup.Copy(name);
            if (!SetupStore.Save(saved))
            {
                SetNotice("Не получилось сохранить: проверь место на диске.");
                return;
            }
            session.Use(saved);
            dropped = null;
            ReloadSetups();
            SetNotice($"Сохранено: «{name}».");
            SetupChanged(true);
        }

        private void Delete()
        {
            string name = session.Setup.name;
            if (!confirmDelete)
            {
                ResetConfirm();
                confirmDelete = true;
                deleteButton.text = "Точно?";
                return;
            }
            if (!SetupStore.Delete(name))
            {
                SetNotice("Не получилось удалить конфиг.");
                return;
            }
            ReloadSetups();
            SetNotice($"Конфиг «{name}» удалён. Машина пока на нём.");
            SetupChanged(true);
        }

        private void ResetConfirm()
        {
            confirmReplace = confirmDelete = false;
            saveButton.text = "Сохранить";
            deleteButton.text = "Удалить";
        }

        private void SetNotice(string text, bool keepConfirm = false)
        {
            if (!keepConfirm) ResetConfirm();
            noticeLabel.text = text;
            noticeLabel.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            restoreButton.style.display = dropped != null && text.StartsWith("Правки «") ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // --- Ползунки ---

        public void ShowGroup(string group)
        {
            openGroup = group;
            foreach (VisualElement tab in tabs.Children()) tab.EnableInClassList("btn--on", (string)tab.userData == group);
            rows.Clear();
            rows.scrollOffset = Vector2.zero;
            rowRefresh.Clear();
            if (group == LookGroup) BuildLook();
            else
            {
                if (group == TuningCatalog.Groups[0]) AddSwap();
                foreach (TuneItem item in ShownItems)
                    if (item.group == group) AddItem(item);
                Button reset = MakeButton("Сбросить раздел к заводским", () =>
                {
                    foreach (TuneItem item in ShownItems)
                        if (item.group == openGroup) item.Forget(session.Setup);
                    if (openGroup != TuningCatalog.Groups[0]) { SetupChanged(false); return; }
                    EngineSwap.Put(session.Setup, session.Info, 0);
                    EngineChanged();
                });
                reset.style.marginTop = 12;
                reset.AddToClassList("btn--quiet");
                rows.Add(reset);
            }
            RefreshRows();
        }

        private void EngineChanged()
        {
            SetupChanged(false);
            Vector2 place = rows.scrollOffset;
            ShowGroup(openGroup);                  // у нового мотора свои заводские цифры и пределы
            rows.scrollOffset = place;
        }

        // Мотор другой машины: стрелки листают от слабого к сильному.
        private void AddSwap()
        {
            var row = new VisualElement { name = "swap" };
            row.AddToClassList("row");
            row.AddToClassList("tune-row");
            VisualElement head = PanelSheet.Line(row);
            Label name = Text("Мотор", 19, Paper);
            name.style.flexGrow = 1;
            head.Add(name);
            Button own = MakeButton("Вернуть свой", () => Put(0), "btn--quiet");
            own.AddToClassList("factory-value");
            head.Add(own);
            VisualElement line = PanelSheet.Line(row);
            line.style.marginTop = 4;
            Button before = MakeButton("‹", () => Step(-1), "btn--arrow"), after = MakeButton("›", () => Step(1), "btn--arrow");
            before.name = "swap-back";
            after.name = "swap-next";
            line.Add(before);
            var middle = new VisualElement();
            middle.style.flexGrow = 1;
            middle.style.flexShrink = 1;
            middle.style.marginLeft = middle.style.marginRight = 8;
            line.Add(middle);
            Label engine = Big("", 27, Paper), from = Text("", 16, Soft);
            engine.style.unityTextAlign = from.style.unityTextAlign = TextAnchor.MiddleCenter;
            Ellipsis(engine);
            Ellipsis(from);
            middle.Add(engine);
            middle.Add(from);
            line.Add(after);
            Label hint = Text("", 16, Soft);
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginTop = 4;
            row.Add(hint);
            rows.Add(row);

            EngineSwap.Donor Now() => EngineSwap.Find(session.Setup.engine) ?? EngineSwap.OwnOf(session.Info);
            void Step(int step)
            {
                EngineSwap.Donor[] all = EngineSwap.ByPower;
                Put(all[(Array.IndexOf(all, Now()) + step + all.Length) % all.Length].number);
            }
            void Put(int number)
            {
                EngineSwap.Put(session.Setup, session.Info, number);
                EngineChanged();
            }
            rowRefresh.Add(() =>
            {
                EngineSwap.Donor now = Now();
                bool swapped = session.Setup.engine != 0;
                row.EnableInClassList("tune-row--changed", swapped);
                own.style.display = swapped ? DisplayStyle.Flex : DisplayStyle.None;
                engine.text = now.name;
                from.text = swapped ? now.Info.title : "Свой мотор";
                hint.text = EngineSwap.Facts(session.Info, session.Setup.engine) + ". У каждого мотора свой вес, характер и звук. Доработки прежнего на новый не переходят.";
            });
        }

        private void AddItem(TuneItem item)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            row.AddToClassList("tune-row");
            VisualElement head = PanelSheet.Line(row);
            Label name = Text(item.name, 19, Paper);
            name.style.flexGrow = 1;
            name.style.flexBasis = 0;
            Ellipsis(name);
            head.Add(name);
            CarSpec factorySpec = session.Setup.Base(session.Stock);      // с другим мотором и заводские цифры другие
            float stock = item.get(factorySpec);
            Button factory = MakeButton("Завод: " + item.Show(stock), () =>
            {
                item.Forget(session.Setup);
                SetupChanged(false);
            }, "btn--quiet");
            factory.AddToClassList("factory-value");
            factory.tooltip = "Вернуть заводское значение";
            head.Add(factory);
            Label value = Big("", 25, Paper);
            value.style.flexShrink = 0;
            head.Add(value);
            VisualElement control = PanelSheet.Line(row);
            if (item.options != null) control.style.flexWrap = Wrap.Wrap;
            control.style.marginTop = 4;

            // Простой ползунок двигает несколько настроек и упирается в пределы каждой. Считаем от того, что было до него:
            // тогда соотношение перёд/зад вернётся, если вернуть ползунок.
            CarSpec from = null;
            string result = null;
            void Set(float raw)
            {
                if (from == null || JsonUtility.ToJson(currentSpec) != result) from = currentSpec.Copy();
                item.Apply(session.Setup, from, item.Snap(raw, factorySpec));
                SetupChanged(false);
                result = JsonUtility.ToJson(currentSpec);
            }

            Slider slider = null;
            var choices = new List<Button>();
            if (item.options != null)
            {
                for (int i = 0; i < item.options.Length; i++)
                {
                    int index = i;
                    Button choice = MakeButton(item.options[i], () => Set(index), "btn--small");
                    choice.style.flexGrow = 1f;
                    choice.style.marginRight = i < item.options.Length - 1 ? 4 : 0;
                    choice.style.marginBottom = 4;
                    if (item.options.Length > 3) { choice.style.fontSize = 15f; Padding(choice, 4, 0); }
                    choices.Add(choice);
                    control.Add(choice);
                }
                value.style.display = DisplayStyle.None;
            }
            else
            {
                control.Add(MakeButton("–", () => Set(item.get(currentSpec) - item.step), "btn--arrow"));
                slider = new Slider(item.Low(factorySpec), item.High(factorySpec)) { name = item.id, fill = true };
                slider.style.flexGrow = 1f;
                slider.style.marginLeft = slider.style.marginRight = 12f;
                slider.RegisterValueChangedCallback(e => Set(e.newValue));
                control.Add(slider);
                control.Add(MakeButton("+", () => Set(item.get(currentSpec) + item.step), "btn--arrow"));
            }

            string description = item.hint.Replace('\u2014', '–');
            Label hint = Text(description, 16, Soft);
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginTop = 4;
            row.Add(hint);
            rows.Add(row);

            rowRefresh.Add(() =>
            {
                float now = item.get(currentSpec), compared = item.get(compareSpec);
                bool changed = Mathf.Abs(now - stock) > item.step * 0.05f;
                row.EnableInClassList("tune-row--changed", changed);
                factory.style.display = changed ? DisplayStyle.Flex : DisplayStyle.None;
                value.text = item.Show(now);
                bool compare = Mathf.Abs(compared - stock) > item.step * 0.05f && Mathf.Abs(compared - now) > item.step * 0.05f;
                hint.text = compare ? $"«{compareWith.name}»  {item.Show(compared)} · {description}" : description;
                slider?.SetValueWithoutNotify(now);
                for (int i = 0; i < choices.Count; i++) choices[i].EnableInClassList("btn--on", i == Mathf.RoundToInt(now));
                bool works = item.works == null || item.works(currentSpec);
                row.EnableInClassList("row--off", !works);
                control.SetEnabled(works);
            });
        }

        private void BuildLook()
        {
            CarLook Look() => session.Setup.look;
            AddSwatches("Краска", PaintColors, () => Look().paint, c => Look().paint = c);
            if (session.Info.liveries != null)
            {
                AddChoice("Наклейки", session.Info.liveries, () => Look().livery, i => Look().livery = i);
                AddSwatches("Второй цвет наклеек", PaintColors, () => Look().second, c => Look().second = c);
            }
            AddColorSlider("Оттенок", 0, () => Look().paint, c => Look().paint = c);
            AddColorSlider("Насыщенность", 1, () => Look().paint, c => Look().paint = c);
            AddColorSlider("Яркость", 2, () => Look().paint, c => Look().paint = c);
            AddChoice("Покрытие", CarLook.Finishes, () => Look().finish, i => Look().finish = i);
            // У модели без салона стёкла глухие, и выбирать нечего.
            if (session.Info.HasCockpit) AddChoice("Тонировка", CarLook.Tints, () => Look().tint, i => Look().tint = i);
            if (session.HasWing) AddChoice("Антикрыло", new[] { "Снято", "Стоит" }, () => Look().wing ? 1 : 0, i => Look().wing = i == 1);
            AddSwatches("Диски", RimColors, () => Look().rims, c => Look().rims = c);
            AddSwatches("Суппорты", CaliperColors, () => Look().calipers, c => Look().calipers = c);
            AddChoice("Подсветка днища", new[] { "Выключена", "Включена" }, () => Look().neon ? 1 : 0, i => Look().neon = i == 1);
            AddSwatches("Цвет подсветки", NeonColors, () => Look().neonColor, c => Look().neonColor = c);
        }

        private VisualElement LookRow(string name)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            row.AddToClassList("tune-row");
            row.Add(Text(name, 19, Paper));
            var control = new VisualElement();
            control.style.flexDirection = FlexDirection.Row;
            control.style.flexWrap = Wrap.Wrap;
            control.style.marginTop = 8f;
            row.Add(control);
            rows.Add(row);
            return control;
        }

        private void LookChanged()
        {
            session.RefreshLook();
            RefreshSetupName();
            RefreshRows();
        }

        private void AddSwatches(string name, Color[] colors, Func<Color> get, Action<Color> set)
        {
            VisualElement control = LookRow(name);
            foreach (Color color in colors)
            {
                Button swatch = MakeButton("", () => { set(color); LookChanged(); });
                swatch.RemoveFromClassList("btn");
                swatch.AddToClassList("swatch");
                swatch.AddToClassList("paint-chip");
                swatch.style.backgroundColor = color.gamma; // материал хранит линейный цвет, экран показывает обычный
                control.Add(swatch);
                rowRefresh.Add(() => swatch.EnableInClassList("swatch--on", ((Vector4)(get() - color)).magnitude < 0.02f));
            }
        }

        private void AddColorSlider(string name, int part, Func<Color> get, Action<Color> set)
        {
            VisualElement control = LookRow(name);
            var slider = new Slider(0f, 1f) { fill = true };
            slider.style.flexGrow = 1f;
            slider.RegisterValueChangedCallback(e =>
            {
                Color.RGBToHSV(get().gamma, out float h, out float s, out float v);
                // Совсем серый или чёрный цвет теряет оттенок, поэтому держим маленький запас.
                if (part == 0) { h = Mathf.Min(e.newValue, 0.999f); s = Mathf.Max(s, 0.3f); v = Mathf.Max(v, 0.15f); }
                if (part == 1) s = Mathf.Max(0.01f, e.newValue);
                if (part == 2) v = Mathf.Lerp(0.05f, 0.95f, e.newValue);
                set(Color.HSVToRGB(h, s, v).linear);
                LookChanged();
            });
            control.Add(slider);
            rowRefresh.Add(() =>
            {
                Color.RGBToHSV(get().gamma, out float h, out float s, out float v);
                slider.SetValueWithoutNotify(part == 0 ? h : part == 1 ? s : Mathf.InverseLerp(0.05f, 0.95f, v));
            });
        }

        private void AddChoice(string name, string[] options, Func<int> get, Action<int> set)
        {
            VisualElement control = LookRow(name);
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                Button choice = MakeButton(options[i], () => { set(index); LookChanged(); }, "btn--small");
                choice.style.flexGrow = 1f;
                choice.style.marginRight = i < options.Length - 1 ? 4 : 0;
                choice.style.marginBottom = 4;
                control.Add(choice);
                rowRefresh.Add(() => choice.EnableInClassList("btn--on", get() == index));
            }
        }

        private void RefreshRows()
        {
            foreach (Action refresh in rowRefresh) refresh();
        }

        // --- Замеры ---

        // Настройка изменилась: пересобираем машину, обновляем цифры и перезапускаем испытания.
        private void SetupChanged(bool rebuildRows)
        {
            session.Refresh();
            currentSpec = session.car.Spec;
            compareSpec = compareWith.Build(session.Stock);
            currentKey = JsonUtility.ToJson(currentSpec);
            compareKey = JsonUtility.ToJson(compareSpec);
            if (rebuildRows) FillSetups();
            RefreshSetupName();
            deleteButton.SetEnabled(mine.Exists(s => s.name == session.Setup.name));
            ResetConfirm();
            if (rebuildRows)
            {
                // Только при выборе конфига: пока крутят ползунки, введённое имя не трогаем.
                int free = 2;
                while (mine.Exists(s => s.name == session.Setup.name + " " + free)) free++;
                nameField.SetValueWithoutNotify(IsPreset(session.Setup.name) ? session.Setup.name + " " + free : session.Setup.name);
                ShowGroup(openGroup);
            }
            else RefreshRows();

            chart.Show(currentSpec.engine, compareSpec.engine, compareWith.name);
            compareLabel.text = compareWith.name;
            compareLabel.tooltip = compareWith.name;
            settleTimer = 0.3f; // ждём, пока ползунок остановится
            RefreshTable();
        }

        private void StepCompare(int step)
        {
            var all = new List<CarSetup>(session.Presets);
            all.AddRange(mine);
            int index = all.FindIndex(s => s.name == compareWith.name);
            compareWith = all[(Mathf.Max(0, index) + step + all.Count) % all.Count];
            SetupChanged(false);
        }

        private CarReport ReportOf(CarSpec spec)
        {
            string key = spec == currentSpec ? currentKey : spec == compareSpec ? compareKey : JsonUtility.ToJson(spec);
            if (reports.TryGetValue(key, out CarReport report)) return report;
            if (reports.Count > 60) reports.Clear();
            return reports[key] = new CarReport();
        }

        private void Update()
        {
            if (!IsOpen) return;
            settleTimer -= Time.unscaledDeltaTime;
            if (settleTimer <= 0f) RunBench();
            tableTimer -= Time.unscaledDeltaTime;
            if (tableTimer > 0f) return;
            tableTimer = 0.1f;
            RefreshTable();
        }

        private void RunBench()
        {
            CarSpec wanted = !ReportOf(currentSpec).done ? currentSpec : !ReportOf(compareSpec).done ? compareSpec : null;
            if (wanted == null) return;
            string key = JsonUtility.ToJson(wanted);
            if (benchRun == null || benchKey != key)
            {
                bench ??= new TestBench(SceneManager.CreateScene("Test bench", new CreateSceneParameters(LocalPhysicsMode.Physics3D)));
                benchKey = key;
                reports[key] = new CarReport(); // прерванный замер начинаем заново
                benchRun = bench.Run(wanted.Copy(), reports[key]);
            }

            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalMilliseconds < BenchBudgetMs)
            {
                if (benchRun.MoveNext()) continue;
                benchRun = null;
                break;
            }
        }

        private void StopBench()
        {
            benchRun = null;
            benchKey = null;
            if (bench == null) return;
            Scene scene = bench.car != null ? bench.car.gameObject.scene : default;
            bench.Dispose();
            bench = null;
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        private void RefreshTable()
        {
            CarReport mineReport = ReportOf(currentSpec), otherReport = ReportOf(compareSpec);
            testLabel.text = mineReport.done && otherReport.done ? "Замеры" : "Испытания…";
            foreach (Metric metric in metrics)
            {
                float now = metric.get(mineReport), other = metric.get(otherReport);
                metric.mine.text = Show(metric, now, mineReport.done, true);
                metric.other.text = Show(metric, other, otherReport.done, false);

                // Сравниваем то, что написано в строке: 0,93 и 0,94 — это уже разница.
                int digits = Mathf.Max(0, metric.format.Length - 2);
                now = (float)System.Math.Round(now, digits, System.MidpointRounding.AwayFromZero);
                other = (float)System.Math.Round(other, digits, System.MidpointRounding.AwayFromZero);
                bool known = now > 0f && other > 0f && Mathf.Abs(now - other) > 0.001f;
                metric.change.text = known ? (now > other ? "+" : "−") + Mathf.Abs(now - other).ToString(metric.format, Russian) : "";
                metric.change.style.color = metric.neutral ? Soft : now > other != metric.lowerIsBetter ? Good : Bad;
            }
        }

        private static string Show(Metric metric, float value, bool done, bool withUnit)
        {
            if (value <= 0f) return done ? "нет" : "…";
            string text = value.ToString(metric.format, Russian);
            return withUnit ? text + " " + metric.unit : text;
        }

        // --- Мелочи ---

        private static void Fill(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0f;
        }

        private static Label Column(float width, Color color, string caption = null)
        {
            Label label = caption == null ? Big("", 21, color) : Text(caption, 16, color);
            Ellipsis(label);
            label.style.flexShrink = 0;
            label.style.width = width;
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            return label;
        }
    }
}
