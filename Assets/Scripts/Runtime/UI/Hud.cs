using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Приборы на экране: тахометр, скорость, передача, помощники, замер разгона, телеметрия и пауза.
    [RequireComponent(typeof(UIDocument))]
    public class Hud : MonoBehaviour
    {
        private static readonly string[] WheelNames = { "Перед Л", "Перед П", "Зад Л", "Зад П" };

        public Vehicle vehicle;
        public PerformanceMeter meter;
        public Font numberFont;
        public Font textFont;

        public bool Paused { get; private set; }
        public string SetupName { get; set; } = "";

        private Gauge gauge;
        private static readonly Vector2 GaugeSize = new Vector2(440f, 212f);

        private Plate gearPlate;
        private readonly System.Collections.Generic.List<BigRow> pauseRows = new System.Collections.Generic.List<BigRow>();
        private readonly System.Collections.Generic.List<System.Action> pauseActions = new System.Collections.Generic.List<System.Action>();
        private int pauseChosen;
        private Label speedLabel, modeLabel, to100Label, quarterLabel, fpsLabel, graphicsLabel, motionLabel;
        private Label absChip, tractionChip, stabilityChip, launchChip, nitroChip, setupLabel;
        private VisualElement telemetry, pause, pauseBox, keyBox, gaugeBox, meterBox, root;
        private readonly System.Collections.Generic.List<Label> rpmMarks = new System.Collections.Generic.List<Label>();
        private Label cornerFps;
        private VisualElement assistRow;
        private Label hint;
        private GameSession session;
        private MiniMap map;
        private int shownThousands;
        private readonly Label[] wheelLabels = new Label[4];
        private float frameTime = 0.016f;
        private float refreshTimer;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.style.flexGrow = 1f;
            Heading = numberFont;
            root.style.unityFontDefinition = FontDefinition.FromFont(textFont);
            root.style.color = Paper;
            root.pickingMode = PickingMode.Ignore;
            BuildGauge(root);
            BuildAssists(root);
            BuildMeter(root);
            BuildTelemetry(root);
            BuildPause(root);
            cornerFps = Text("", 17f, Paper);
            cornerFps.name = "fps";
            Place(cornerFps, right: 8f, top: 4f);
            Padding(cornerFps, 10f, 3f);
            Round(cornerFps, 3f);
            cornerFps.style.backgroundColor = Panel;
            root.Add(cornerFps);
        }

        // Где кончаются боковые панели: на узком экране сообщения по центру встают под ними.
        public float PanelsBottom => telemetry.resolvedStyle.display == DisplayStyle.None ? 0f : telemetry.layout.yMax;

        // Приборы прячутся, пока открыт экран настройки.
        public void SetDrivingVisible(bool visible)
        {
            foreach (VisualElement child in root.Children())
                if (child != pause && child != telemetry && child.name != "garage" && child.name != "menu" && child.name != "options" && child.name != "race-panel" && child.name != "replay" && child.name != "photo" && child.name != "credits" && child != cornerFps)
                    child.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            telemetry.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        private void BuildGauge(VisualElement root)
        {
            var box = new VisualElement();
            Place(box, right: 36f, bottom: 32f);
            box.style.width = GaugeSize.x;
            box.style.height = GaugeSize.y;
            root.Add(box);
            gaugeBox = box;

            gauge = new Gauge();
            Place(gauge, 0f, 0f, 0f, 0f);
            box.Add(gauge);

            gearPlate = new Plate("1", 88f, 84f, 72f, numberFont);
            Place(gearPlate, left: 28f, bottom: 16f);
            box.Add(gearPlate);

            speedLabel = NumberText("0", 104f);
            Place(speedLabel, left: 116f, bottom: 0f);
            speedLabel.style.width = 200f;
            speedLabel.style.height = 112f;
            speedLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            box.Add(speedLabel);

            Label unit = Text("км/ч", 20f, Soft);
            Place(unit, left: 328f, bottom: 22f);
            box.Add(unit);
            modeLabel = Text("Автомат", 17f, Soft);
            Place(modeLabel, left: 328f, bottom: 50f);
            box.Add(modeLabel);
        }

        // Шкала зависит от отсечки: у настроенного мотора она может быть до 10 тысяч.
        private void BuildRpmMarks(int thousands, float redRpm)
        {
            foreach (Label old in rpmMarks) old.RemoveFromHierarchy();
            rpmMarks.Clear();
            for (int i = 1; i <= thousands; i++)
            {
                Label mark = Text(i.ToString(), 16f, i * 1000f >= redRpm ? Accent : Soft);
                mark.style.width = 24f;
                mark.style.unityTextAlign = TextAnchor.MiddleCenter;
                Place(mark, left: Gauge.MarkX(i / (float)thousands, GaugeSize) - 14f, top: Gauge.Top + Gauge.Tall + 9f);
                gaugeBox.Add(mark);
                rpmMarks.Add(mark);
            }
        }

        private void BuildAssists(VisualElement root)
        {
            var row = new VisualElement();
            Place(row, left: 36f, right: 500f, bottom: 32f); // справа место тахометра
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.WrapReverse;
            row.style.alignItems = Align.Center;
            root.Add(row);
            assistRow = row;
            row.Add(absChip = Chip("ABS"));
            row.Add(tractionChip = Chip("Тяга"));
            row.Add(stabilityChip = Chip("Занос"));
            row.Add(launchChip = Chip("Старт"));
            row.Add(nitroChip = Chip("Азот"));
            hint = Text("", 17f, Soft);
            hint.style.alignSelf = Align.Center;
            Padding(hint, 12f, 7f);
            Round(hint, 3f);
            hint.style.backgroundColor = Panel;
            hint.style.marginLeft = 4f;
            hint.style.marginBottom = 8f;
            hint.style.marginTop = 8f;
            row.Add(hint);
        }

        private void BuildMeter(VisualElement root)
        {
            VisualElement box = meterBox = Card();
            Place(box, left: 36f, top: 32f);
            box.style.width = 290f;
            root.Add(box);
            setupLabel = AddLine(box, "Настройка");
            to100Label = AddLine(box, "0–100 км/ч");
            quarterLabel = AddLine(box, "402 м");
        }

        private void BuildTelemetry(VisualElement root)
        {
            telemetry = Card();
            Place(telemetry, right: 36f, top: 32f);
            telemetry.style.width = 390f;
            root.Add(telemetry);
            fpsLabel = AddLine(telemetry, "Кадров в секунду");
            graphicsLabel = AddLine(telemetry, "Графика");
            motionLabel = AddLine(telemetry, "Перегрузка / угол");
            Label header = Text("Шины: температура, прижим, скольжение", 16f, Soft);
            header.style.marginTop = 8f;
            telemetry.Add(header);
            for (int i = 0; i < 4; i++) wheelLabels[i] = AddLine(telemetry, WheelNames[i]);
            telemetry.style.display = DisplayStyle.None;
        }

        // Слева крупно действия, справа клавиши. Машина на дороге видна между ними.
        private void BuildPause(VisualElement root)
        {
            pause = new VisualElement();
            Place(pause, 0f, 0f, 0f, 0f);
            pause.style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.62f);
            root.Add(pause);
            pauseBox = new VisualElement { pickingMode = PickingMode.Ignore };
            pauseBox.style.position = Position.Absolute;
            pause.Add(pauseBox);
            Label title = NumberText("Пауза", 96f);
            title.style.marginLeft = 28f;
            title.style.marginBottom = 16f;
            pauseBox.Add(title);

            keyBox = Card();
            keyBox.style.position = Position.Absolute;
            keyBox.style.width = 600f;
            keyBox.style.maxWidth = Length.Percent(94f);
            keyBox.style.backgroundColor = SolidPanel;
            Padding(keyBox, 28f, 20f);
            pause.Add(keyBox);
            Label caption = NumberText("Клавиши", 36f);
            caption.style.marginBottom = 8f;
            keyBox.Add(caption);
            string[,] keys =
            {
                { "W A S D", "газ, тормоз и руль, можно стрелками" }, { "Пробел", "ручник, с газом на месте — launch control" },
                { "Tab", "настройка машины" }, { "F1–F6", "готовые конфиги" }, { "F", "закись азота" },
                { "C", "сменить камеру" }, { "R", "вернуться на трассу" }, { "N", "полигон, дрифт, город, ралли" }, { "M", "автомат или ручная коробка" },
                { "E Q", "передача выше и ниже" }, { "1 2 3 4", "ABS, тяга, занос, launch control" },
                { "O P", "повтор и фоторежим" }, { "T", "телеметрия и FPS" }, { "G", "качество графики" }, { "L", "день, закат, ночь" }, { "− =", "громкость" }
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = 36f;
                keyBox.Add(row);
                var caps = new VisualElement();
                caps.style.flexDirection = FlexDirection.Row;
                caps.style.width = 152f;
                caps.style.flexShrink = 0f;
                row.Add(caps);
                foreach (string key in keys[i, 0].Split(' ')) caps.Add(KeyCap(key));
                Label what = Text(keys[i, 1], 19f, Paper);
                what.style.flexGrow = 1f;
                what.style.flexBasis = 0f;
                Ellipsis(what);
                row.Add(what);
            }
            pause.style.display = DisplayStyle.None;
            pause.RegisterCallback<GeometryChangedEvent>(e => ArrangePause(e.newRect.size));
        }

        private static Label KeyCap(string key)
        {
            Label cap = Text(key, 17f, Paper);
            cap.style.minWidth = 32f;
            cap.style.height = 28f;
            cap.style.marginRight = 4f;
            cap.style.unityTextAlign = TextAnchor.MiddleCenter;
            cap.style.backgroundColor = Raised;
            Padding(cap, 8f, 0f);
            Round(cap, 3f);
            return cap;
        }

        private void ArrangePause(Vector2 size)
        {
            if (!(size.x > 1f && size.y > 1f)) return;
            bool wide = size.x > size.y;
            pauseBox.style.left = 44f;
            pauseBox.style.top = wide ? Mathf.Max(48f, size.y * 0.5f - 300f) : 120f;
            keyBox.style.right = wide ? 72f : 44f;
            keyBox.style.left = wide ? StyleKeyword.Auto : 72f;
            keyBox.style.width = wide ? 600f : StyleKeyword.Auto;
            keyBox.style.top = wide ? Mathf.Max(24f, size.y * 0.5f - 340f) : StyleKeyword.Auto;
            keyBox.style.bottom = wide ? StyleKeyword.Auto : 72f;
        }

        // Кнопки ставит сессия: только она знает, что они открывают.
        public void BuildPauseButtons(GameSession session)
        {
            this.session = session;
            map = new MiniMap(session);
            root.Insert(0, map);
            // На узком экране подсказки занимают две строки: карта поднимается над ними.
            assistRow.RegisterCallback<GeometryChangedEvent>(e => map.style.bottom = 32f + e.newRect.height + 14f);
            foreach ((string text, System.Action action) in new (string, System.Action)[]
            {
                ("Дальше", () => SetPaused(false)), ("Повтор", session.OpenReplay), ("Фоторежим", session.OpenPhoto),
                ("Настройка машины", session.OpenTuning), ("Параметры", session.OpenOptions), ("Главное меню", session.OpenMenu)
            })
            {
                int index = pauseRows.Count;
                var row = new BigRow(text, action, () => ChoosePause(index));
                pauseActions.Add(action);
                pauseRows.Add(row);
                pauseBox.Add(row);
            }
        }

        private void ChoosePause(int index)
        {
            pauseChosen = (index + pauseRows.Count) % pauseRows.Count;
            for (int i = 0; i < pauseRows.Count; i++) pauseRows[i].Mark(i == pauseChosen);
        }

        // Паузу можно пройти с клавиатуры: стрелки и Enter.
        public bool PauseKeys(Keyboard keys)
        {
            if (keys.downArrowKey.wasPressedThisFrame) ChoosePause(pauseChosen + 1);
            if (keys.upArrowKey.wasPressedThisFrame) ChoosePause(pauseChosen - 1);
            if (!keys.enterKey.wasPressedThisFrame && !keys.numpadEnterKey.wasPressedThisFrame) return false;
            pauseActions[pauseChosen]();
            return true;
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (paused)
            {
                pause.BringToFront();              // поверх итогов заезда
                ChoosePause(0);
                session.driftHud.Hush();
            }
            pause.style.display = paused ? DisplayStyle.Flex : DisplayStyle.None;
            SetDrivingVisible(!paused);            // под паузой приборы только мешают читать
        }

        // Пока поверх паузы открыто другое окно, её карточка скрыта.
        public void ShowPauseCard(bool on) => pause.style.display = on && Paused ? DisplayStyle.Flex : DisplayStyle.None;

        public void ToggleTelemetry() =>
            telemetry.style.display = telemetry.resolvedStyle.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;

        public void ShowTelemetry() => telemetry.style.display = DisplayStyle.Flex;

        private void LateUpdate()
        {
            frameTime = Mathf.Lerp(frameTime, Time.unscaledDeltaTime, 0.05f);
            Powertrain powertrain = vehicle.Powertrain;
            EngineSpec engine = vehicle.Spec.engine;
            int thousands = Mathf.CeilToInt((engine.limiterRpm + 400f) / 1000f);
            float redRpm = Mathf.Floor((engine.limiterRpm - 1f) / 500f) * 500f;
            if (thousands * 100000 + (int)redRpm != shownThousands)
            {
                shownThousands = thousands * 100000 + (int)redRpm;
                BuildRpmMarks(thousands, redRpm);
            }
            if (gaugeBox.resolvedStyle.display == DisplayStyle.None) { ShowCornerFps(); return; }
            map?.Refresh();
            RaceKind kind = session == null ? RaceKind.None : session.race.Kind;
            hint.text = kind == RaceKind.None ? "Tab: настройка    N: сменить место    R: вернуться    Esc: пауза" : kind == RaceKind.Drag ? "R: заново    Esc: пауза" : "R: вернуться на трассу    Esc: пауза";
            // В заезде свои часы: два разных времени рядом только путают.
            meterBox.style.display = kind == RaceKind.None && (meter.Running || meter.TimeTo100 > 0f) ? DisplayStyle.Flex : DisplayStyle.None;
            gauge.Set(powertrain.Rpm, thousands * 1000f, redRpm, engine.turboShare > 0f ? powertrain.Boost : 0f);

            speedLabel.text = Mathf.RoundToInt(vehicle.SpeedKmh).ToString();
            gearPlate.Text = powertrain.Gear < 0 ? "R" : powertrain.Gear == 0 ? "N" : powertrain.Gear.ToString();
            gearPlate.Paper = powertrain.Rpm >= redRpm ? Accent : Paper;     // пора переключать
            modeLabel.text = vehicle.AutoGearbox.enabled ? "Автомат" : "Ручная";

            DriverAssists assists = vehicle.Assists;
            PaintChip(absChip, assists.abs, assists.AbsActive);
            PaintChip(tractionChip, assists.tractionControl, assists.TractionActive);
            PaintChip(stabilityChip, assists.stability, assists.StabilityActive);
            PaintChip(launchChip, assists.launchControl, assists.LaunchActive);
            bool hasNitro = vehicle.Spec.nitro.power > 0f;
            nitroChip.style.display = hasNitro ? DisplayStyle.Flex : DisplayStyle.None;
            PaintChip(nitroChip, powertrain.NitroLeft > 0f, powertrain.NitroActive);

            // Цифры в панелях меняем 10 раз в секунду, чтобы их можно было прочитать.
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.1f;

            setupLabel.text = SetupName;
            nitroChip.text = $"Азот {powertrain.NitroLeft * 100f:0}%";
            to100Label.text = meter.TimeTo100 > 0f ? $"{meter.TimeTo100:0.00} с" : meter.Running ? $"{meter.Elapsed:0.0} с" : "нет замера";
            quarterLabel.text = meter.QuarterTime > 0f ? $"{meter.QuarterTime:0.00} с / {meter.QuarterSpeed:0} км/ч"
                : meter.Running ? $"{meter.Elapsed:0.0} с" : "нет замера";

            ShowCornerFps();
            if (telemetry.style.display == DisplayStyle.None) return;
            fpsLabel.text = Fps.ToString();
            graphicsLabel.text = GameOptions.LevelName;
            motionLabel.text = $"{new Vector2(vehicle.GForce.x, vehicle.GForce.z).magnitude:0.00} g / {vehicle.SlipAngle:0}°";
            for (int i = 0; i < 4; i++)
            {
                Wheel wheel = vehicle.Wheels[i];
                wheelLabels[i].text = $"{wheel.temperature:0} °C   {wheel.load / 9.81f:0} кг   {wheel.slip * 100f:0}%";
                wheelLabels[i].style.color = wheel.slip > 1.05f ? Accent : Paper;
            }
        }

        private int Fps => Mathf.RoundToInt(1f / Mathf.Max(0.0001f, frameTime));

        private void ShowCornerFps()
        {
            cornerFps.style.display = GameOptions.ShowFps ? DisplayStyle.Flex : DisplayStyle.None;
            telemetry.style.top = GameOptions.ShowFps ? 44f : 32f;
            if (GameOptions.ShowFps) cornerFps.text = Fps + " FPS";
        }

        private Label NumberText(string text, float size)
        {
            Label label = Text(text, size, Paper);
            label.style.unityFontDefinition = FontDefinition.FromFont(numberFont);
            return label;
        }
    }
}
