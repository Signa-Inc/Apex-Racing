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
        private AssistIcon absChip, tractionChip, stabilityChip, nitroChip;
        private Label setupLabel;
        private VisualElement telemetry, pause, pauseBox, gaugeBox, meterBox, root;
        private readonly System.Collections.Generic.List<Label> rpmMarks = new System.Collections.Generic.List<Label>();
        private Label cornerFps;
        private VisualElement assistRow;
        private GameSession session;
        private MiniMap map;
        private int shownThousands;
        private readonly Label[] wheelLabels = new Label[4];
        private float frameTime = 0.016f;
        private float refreshTimer;

        private int shownSpeed, shownGear;
        private VisualElement returnBox, returnFill;
        private Label returnText;

        private void OnEnable()
        {
            shownSpeed = shownGear = int.MinValue;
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
            BuildReturn(root);
        }

        // Пока держат «вернуться на дорогу», снизу по центру заполняется полоска.
        private void BuildReturn(VisualElement parent)
        {
            var row = new VisualElement { name = "return-hold", pickingMode = PickingMode.Ignore };
            Place(row, left: 0f, right: 0f);
            row.style.bottom = Length.Percent(25f);       // выше приборов и карты на узком экране
            row.style.alignItems = Align.Center;
            var card = Card();
            Padding(card, 20f, 12f);
            card.style.width = 420f;
            returnText = Text("", 19f, Paper);
            returnText.style.unityTextAlign = TextAnchor.MiddleCenter;
            returnText.style.whiteSpace = WhiteSpace.Normal;
            card.Add(returnText);
            var track = new VisualElement();
            track.style.height = 8f;
            track.style.marginTop = 10f;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.14f);
            returnFill = new VisualElement();
            returnFill.style.height = 8f;
            returnFill.style.backgroundColor = Accent;
            track.Add(returnFill);
            card.Add(track);
            row.Add(card);
            row.style.display = DisplayStyle.None;
            parent.Add(row);
            returnBox = row;
        }

        // Где кончаются боковые панели: на узком экране сообщения по центру встают под ними.
        public float PanelsBottom => telemetry.resolvedStyle.display == DisplayStyle.None ? 0f : telemetry.layout.yMax;

        private bool drivingVisible = true, hiddenNow;
        private float briefUntil;

        // Приборы прячутся, пока открыт экран настройки.
        public void SetDrivingVisible(bool visible)
        {
            drivingVisible = visible;
            ApplyVisible();
        }

        // Чистый экран: нет вообще ничего, кроме машины и дороги. Итоги заезда показываем: без них не продолжить.
        private bool Hidden => GameOptions.Clean && (session == null || !session.race.ShowResults);

        // Сообщение «как вернуть приборы» остаётся на пару секунд и тоже уходит.
        public void ShowBriefly(float seconds)
        {
            briefUntil = Time.unscaledTime + seconds;
            ApplyVisible();
        }

        // Окна открывают и закрывают себя сами. Новое окно вписать сюда, иначе оно всплывёт на старте заезда.
        private static readonly string[] Windows = { "garage", "menu", "story", "options", "race-panel", "world-map", "replay", "photo", "credits", "gallery", "online", "confirm" };

        private void ApplyVisible()
        {
            hiddenNow = Hidden;
            bool brief = Time.unscaledTime < briefUntil, visible = drivingVisible && !hiddenNow;
            foreach (VisualElement child in root.Children())
                if (child != pause && child != telemetry && child != cornerFps && System.Array.IndexOf(Windows, child.name) < 0)
                    child.style.display = visible || drivingVisible && brief && child.name == "messages" ? DisplayStyle.Flex : DisplayStyle.None;
            telemetry.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
            cornerFps.style.visibility = hiddenNow ? Visibility.Hidden : Visibility.Visible;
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
            row.Add(absChip = new AssistIcon("abs"));
            row.Add(tractionChip = new AssistIcon("traction"));
            row.Add(stabilityChip = new AssistIcon("slide"));
            row.Add(nitroChip = new AssistIcon("nitro"));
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

        // Слева крупно действия, остальное место занимает машина на дороге.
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

            pause.style.display = DisplayStyle.None;
            pause.RegisterCallback<GeometryChangedEvent>(e => ArrangePause(e.newRect.size));
        }

        private void ArrangePause(Vector2 size)
        {
            if (!(size.x > 1f && size.y > 1f)) return;
            bool wide = size.x > size.y;
            pauseBox.style.left = 44f;
            pauseBox.style.top = wide ? Mathf.Max(48f, size.y * 0.5f - 340f) : 120f;
        }

        // Кнопки ставит сессия: только она знает, что они открывают.
        public void BuildPauseButtons(GameSession session)
        {
            this.session = session;
            map = new MiniMap(session);
            root.Insert(0, map);
            root.Insert(0, new PlacePrompt(session));
            // На узком экране подсказки занимают две строки: карта поднимается над ними.
            assistRow.RegisterCallback<GeometryChangedEvent>(e => map.style.bottom = 32f + e.newRect.height + 14f);
            foreach ((string text, System.Action action) in new (string, System.Action)[]
            {
                ("Дальше", () => SetPaused(false)), ("Повтор", session.RestartRace), ("Карта", session.OpenMap), ("Реплей", session.OpenReplay), ("Фоторежим", session.OpenPhoto),
                ("Тюнинг", session.OpenTuning), ("Настройки", session.OpenOptions), ("Главное меню", session.LeaveRace)
            })
            {
                int index = pauseRows.Count;
                var row = new BigRow(text, action, () => ChoosePause(index));
                pauseActions.Add(action);
                pauseRows.Add(row);
                pauseBox.Add(row);
            }
        }

        private const int RestartRow = 1, TuningRow = 5, MenuRow = 7;

        private void ChoosePause(int index)
        {
            int step = index < pauseChosen ? -1 : 1;
            index = (index + pauseRows.Count) % pauseRows.Count;
            // Вне заезда повторять нечего: строки «Повтор» нет.
            if (pauseRows[index].style.display == DisplayStyle.None) index += step;
            pauseChosen = index;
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
                bool story = session.story.Seated;
                pauseRows[RestartRow].style.display = session.race.Kind != RaceKind.None ? DisplayStyle.Flex : DisplayStyle.None;
                pauseRows[TuningRow].Text = story ? "Мастерская" : "Тюнинг";
                pauseRows[MenuRow].Text = story ? "К сюжету" : "Главное меню";
                pause.BringToFront();              // поверх итогов заезда
                ChoosePause(0);
                session.driftHud.Hush();
            }
            pause.style.display = paused ? DisplayStyle.Flex : DisplayStyle.None;
            SetDrivingVisible(!paused);            // под паузой приборы только мешают читать
        }

        // Пока поверх паузы открыто другое окно, её карточка скрыта.
        public void ShowPauseCard(bool on) => pause.style.display = on && Paused ? DisplayStyle.Flex : DisplayStyle.None;

        // Замер разгона стоит в том же углу, что и счёт дрифта: счёт встаёт под ним.
        public float MeterBottom => meterBox.resolvedStyle.display == DisplayStyle.None ? 0f : meterBox.layout.yMax;

        private void LateUpdate()
        {
            frameTime = Mathf.Lerp(frameTime, Time.unscaledDeltaTime, 0.05f);
            float holding = session != null ? session.ReturnProgress : 0f;
            returnBox.style.display = holding > 0.08f && !Paused && !Hidden ? DisplayStyle.Flex : DisplayStyle.None;
            if (holding > 0.08f)
            {
                returnText.text = session.race.Kind == RaceKind.Drag ? "Держи: заезд начнётся заново" : "Держи: вернуться на дорогу";
                returnFill.style.width = Length.Percent(holding * 100f);
            }
            Powertrain powertrain = vehicle.Powertrain;
            EngineSpec engine = vehicle.Spec.engine;
            int thousands = Mathf.CeilToInt((engine.limiterRpm + 400f) / 1000f);
            float redRpm = Mathf.Floor((engine.limiterRpm - 1f) / 500f) * 500f;
            if (thousands * 100000 + (int)redRpm != shownThousands)
            {
                shownThousands = thousands * 100000 + (int)redRpm;
                BuildRpmMarks(thousands, redRpm);
            }
            if (hiddenNow != Hidden || briefUntil > 0f && Time.unscaledTime > briefUntil)
            {
                briefUntil = 0f;
                ApplyVisible();
            }
            if (gaugeBox.resolvedStyle.display == DisplayStyle.None) { ShowCornerFps(); return; }
            map?.Refresh();
            telemetry.style.display = GameOptions.Telemetry ? DisplayStyle.Flex : DisplayStyle.None;
            RaceKind kind = session == null ? RaceKind.None : session.race.Kind;
            // В заезде свои часы: два разных времени рядом только путают.
            meterBox.style.display = GameOptions.ShowTiming && kind == RaceKind.None && (meter.Running || meter.TimeTo100 > 0f) ? DisplayStyle.Flex : DisplayStyle.None;
            gauge.Set(powertrain.Rpm, thousands * 1000f, redRpm, engine.turboShare > 0f ? powertrain.Boost : 0f);

            int speed = Mathf.RoundToInt(vehicle.SpeedKmh), gear = powertrain.Gear;
            if (speed != shownSpeed) speedLabel.text = speed.ToString();
            if (gear != shownGear) gearPlate.Text = gear < 0 ? "R" : gear == 0 ? "N" : gear.ToString();
            shownSpeed = speed;
            shownGear = gear;
            gearPlate.Paper = powertrain.Rpm >= redRpm ? Accent : Paper;     // пора переключать
            modeLabel.text = vehicle.AutoGearbox.enabled ? "Автомат" : "Ручная";

            DriverAssists assists = vehicle.Assists;
            absChip.Show(assists.abs, assists.AbsActive);
            tractionChip.Show(assists.tractionControl, assists.TractionActive);
            stabilityChip.Show(assists.stability, assists.StabilityActive);
            nitroChip.Show(powertrain.NitroLeft > 0f, powertrain.NitroActive, powertrain.NitroLeft, vehicle.Spec.nitro.power > 0f);

            // Цифры в панелях меняем 10 раз в секунду, чтобы их можно было прочитать.
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.1f;

            setupLabel.text = SetupName;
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
