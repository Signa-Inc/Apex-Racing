using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Всё, что видно во время заезда: светофор, отсчёт, время, места, а после финиша — итоги.
    [RequireComponent(typeof(UIDocument))]
    public class RaceHud : MonoBehaviour
    {
        public GameSession session;
        public Font numberFont;
        public AudioClip tickSound, goSound, foulSound;

        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        private static readonly Color Dim = new Color(0.925f, 0.914f, 0.886f, 0.14f);

        private VisualElement headLine, sectorRow, tower;
        private Label headValue, headNote;
        private readonly Plate[] sectors = new Plate[LapCounter.Sectors];
        private readonly List<TowerRow> towerRows = new List<TowerRow>();
        private float towerTimer;
        private VisualElement info, center, bulbRow, results, resultRows;
        private Label big, resultTitle, resultNote;
        private readonly VisualElement[] bulbs = new VisualElement[5];
        private readonly List<(Label name, Label value)> lines = new List<(Label, Label)>();
        private AudioSource sounds;
        private float bigLeft;
        private readonly float[] gaps = new float[6];
        private RaceControl race;

        public static string Time(float seconds)
        {
            if (seconds <= 0f) return "–:––";
            int minutes = (int)(seconds / 60f);
            return minutes + ":" + (seconds - minutes * 60f).ToString("00.000", Russian);
        }

        private static string Seconds(float value, string format = "0.000") => value.ToString(format, Russian) + " с";
        private static string Signed(float value) => (value < 0f ? "−" : "+") + Mathf.Abs(value).ToString("0.00", Russian);

        public float PanelsBottom => info.resolvedStyle.visibility == Visibility.Hidden ? 0f : info.layout.yMax;
        public void PlaceCenter(float top) => center.style.top = top;

        private void Start()
        {
            race = session.race;
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.playOnAwake = false;
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;

            info = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(info, left: 36f, top: 32f);
            info.style.width = 330f;
            root.Insert(0, info);
            // Сверху крупно главное: место или время круга.
            VisualElement head = Card();
            info.Add(head);
            headLine = new VisualElement();
            headLine.style.flexDirection = FlexDirection.Row;
            headLine.style.alignItems = Align.FlexEnd;
            head.Add(headLine);
            headValue = Big("", 64f, Paper);
            headLine.Add(headValue);
            headNote = Text("", 20f, Soft);
            headNote.style.marginLeft = 10f;
            headNote.style.marginBottom = 13f;
            headLine.Add(headNote);
            sectorRow = new VisualElement();
            sectorRow.style.flexDirection = FlexDirection.Row;
            sectorRow.style.marginBottom = 8f;
            head.Add(sectorRow);
            for (int i = 0; i < sectors.Length; i++)
            {
                sectors[i] = new Plate("", 94f, 30f, 20f, numberFont);
                sectorRow.Add(sectors[i]);
            }
            for (int i = 0; i < 8; i++)
            {
                Label value = AddLine(head, "");
                lines.Add(((Label)value.parent[0], value));
            }
            tower = new VisualElement();
            tower.style.marginTop = 4f;
            info.Add(tower);

            center = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(center, left: 0f, right: 0f, top: 190f);
            center.style.alignItems = Align.Center;
            root.Insert(0, center);
            bulbRow = Card();
            bulbRow.style.flexDirection = FlexDirection.Row;
            bulbRow.pickingMode = PickingMode.Ignore;
            center.Add(bulbRow);
            for (int i = 0; i < bulbs.Length; i++)
            {
                bulbs[i] = new VisualElement();
                bulbs[i].style.width = bulbs[i].style.height = 44f;
                bulbs[i].style.marginLeft = bulbs[i].style.marginRight = 7f;
                Round(bulbs[i], 22f);
                bulbRow.Add(bulbs[i]);
            }
            turnLabel = Big("", 44f, Paper);
            turnLabel.style.marginTop = 14f;
            turnLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            turnLabel.style.whiteSpace = WhiteSpace.Normal;
            Shade(turnLabel);
            center.Add(turnLabel);
            big = Big("", 148f, Paper);
            big.style.unityTextAlign = TextAnchor.MiddleCenter;
            Shade(big);
            center.Add(big);

            BuildResults(root);
            BuildPhoto(root);
            race.Changed += Watch;
            Watch();
        }

        private void BuildResults(VisualElement root)
        {
            results = new VisualElement { name = "race-results", pickingMode = PickingMode.Ignore };
            Place(results, left: 0f, right: 0f, top: 0f, bottom: 0f);
            results.style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.7f);
            results.style.justifyContent = Justify.Center;
            root.Insert(root.childCount - 1, results);
            // Как пауза: без рамки, слева, дорога видна за таблицей.
            var box = new VisualElement();
            box.style.width = 920f;
            box.style.maxWidth = Length.Percent(92f);
            Padding(box, 72f, 0f);
            results.Add(box);
            resultTitle = Big("", 96f, Paper);
            box.Add(resultTitle);
            resultNote = Text("", 19f, Soft);
            resultNote.style.whiteSpace = WhiteSpace.Normal;
            resultNote.style.marginTop = 4f;
            resultNote.style.marginBottom = 14f;
            box.Add(resultNote);
            resultRows = new VisualElement();
            box.Add(resultRows);
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.marginTop = 28f;
            buttons.style.marginLeft = -12f;
            box.Add(buttons);
            void Add(string text, Action action, bool main = false) => buttons.Add(new PlateButton(text, action, main));
            Add("Повтор", session.RestartRace, true);
            Add("Реплей", session.OpenReplay);
            Add("Тюнинг", session.OpenTuning);
            Add("Меню", session.LeaveRace);
            freeButtons = buttons;

            // После заезда сюжета — деньги и дорога к следующему сопернику.
            storyPay = Text("", 26f, Best);
            storyPay.style.whiteSpace = WhiteSpace.Normal;
            storyPay.style.marginTop = 20f;
            box.Insert(box.IndexOf(buttons), storyPay);
            storyButtons = new VisualElement();
            storyButtons.style.flexDirection = FlexDirection.Row;
            storyButtons.style.marginTop = 28f;
            storyButtons.style.marginLeft = -12f;
            box.Add(storyButtons);
            storyButtons.Add(storyOn = new PlateButton("Дальше", session.BackToStory, true));
            storyButtons.Add(new PlateButton("Повтор", session.RestartRace, false));
            storyButtons.Add(new PlateButton("Реплей", session.OpenReplay, false));
            storyButtons.Add(new PlateButton("К сюжету", session.LeaveRace, false));
        }

        private VisualElement photoShade, photoFrame, photoLine;
        private Image photoImage;
        private Label photoCaption;

        private void BuildPhoto(VisualElement root)
        {
            photoShade = new VisualElement { name = "photo-finish", pickingMode = PickingMode.Ignore };
            Place(photoShade, left: 0f, right: 0f, top: 0f, bottom: 0f);
            photoShade.style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.94f);
            photoShade.style.alignItems = Align.Center;
            photoShade.style.justifyContent = Justify.Center;
            photoShade.style.visibility = Visibility.Hidden;
            root.Insert(root.childCount - 1, photoShade);

            photoShade.Add(Big("Фотофиниш", 72f, Paper));
            photoFrame = new VisualElement();
            photoFrame.style.width = Length.Percent(72f);
            photoFrame.style.maxWidth = 1280f;
            photoFrame.style.marginTop = 16f;
            photoFrame.style.overflow = Overflow.Hidden;
            photoShade.Add(photoFrame);
            photoImage = new Image { scaleMode = ScaleMode.StretchToFill };
            Place(photoImage, left: 0f, right: 0f, top: 0f, bottom: 0f);
            photoFrame.Add(photoImage);
            photoLine = new VisualElement();
            Place(photoLine, top: 0f, bottom: 0f);
            photoLine.style.width = 2f;
            photoLine.style.backgroundColor = Accent;
            photoFrame.Add(photoLine);
            // Снимок всегда 16:9, какой бы ширины ни вышла рамка.
            photoFrame.RegisterCallback<GeometryChangedEvent>(change =>
            {
                float height = change.newRect.width * 9f / 16f;
                if (Mathf.Abs(change.newRect.height - height) > 0.5f) photoFrame.style.height = height;
            });
            photoCaption = Big("", 48f, Paper);
            photoCaption.style.marginTop = 16f;
            photoCaption.style.whiteSpace = WhiteSpace.Normal;
            photoCaption.style.unityTextAlign = TextAnchor.MiddleCenter;
            photoCaption.style.maxWidth = Length.Percent(92f);
            photoShade.Add(photoCaption);
        }

        private void ShowPhoto(PhotoFinish shot)
        {
            photoShade.style.visibility = shot != null ? Visibility.Visible : Visibility.Hidden;
            if (shot == null) return;
            photoImage.image = shot.Picture;
            photoImage.MarkDirtyRepaint();
            photoLine.style.left = Length.Percent(shot.LineAt * 100f);
            photoCaption.text = shot.Caption;
        }

        private Label turnLabel;                // подсказка перед стартом в дрифте
        private VisualElement freeButtons, storyButtons;
        private PlateButton storyOn;
        private Label storyPay;

        private void FillStory()
        {
            StoryMode.Outcome last = race.Order == null ? null : session.story.Last;
            freeButtons.style.display = last == null ? DisplayStyle.Flex : DisplayStyle.None;
            storyButtons.style.display = last != null ? DisplayStyle.Flex : DisplayStyle.None;
            storyPay.style.display = last != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (last == null) return;
            string prize = last.first && last.story.prize != null ? $"    Приз: {CarLibrary.Find(last.story.prize).title}" : "";
            storyPay.text = $"{(last.victory ? "Награда" : "За участие")} {StoryMode.Money(last.pay)}{prize}";
            storyPay.style.color = last.victory ? Best : Soft;
            storyOn.text = last.victory ? "Дальше" : "В мастерскую";
            // На общей машине свои детали не помогут: в мастерскую не зовём.
            storyOn.style.display = last.victory || last.story.loan == null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Начался новый заезд: подписываемся на его события.
        private void Watch()
        {
            bigLeft = 0f;
            foreach (VisualElement bulb in bulbs) bulb.style.backgroundColor = Dim;
            if (race.Drag != null)
            {
                race.Drag.LampOn += lamp =>
                {
                    if (lamp == DragTree.Red)
                    {
                        bool his = race.Drag.Rival.foul;
                        Flash(his ? "Фальстарт соперника" : "Фальстарт", his ? Good : Bad, 2f, foulSound);
                        string again = his ? "Старт повторяем" : "Старт повторяем. Дождись зелёного";
                        session.driftHud.Say(race.NextPenalty > 0f ? $"Старт повторяем. Штраф {(his ? "сопернику" : "ко времени")} {Seconds(race.NextPenalty, "0.0")}" : again, Paper, null, 3f);
                    }
                    else sounds.PlayOneShot(lamp == DragTree.Green ? goSound : tickSound, 0.6f);
                };
                race.Drag.NoseUp += () => Flash("Отпусти газ", Bad, 0.9f, foulSound);
                race.Drag.Flew += runner => session.driftHud.Say(runner == race.Drag.Player ? "Машину оторвало от земли" : "Соперника оторвало от земли", Paper, null, 3f);
                race.Drag.Finished += FillDrag;
            }
            if (race.Circuit != null)
            {
                race.Circuit.Tick += tick => Flash(tick == 0 ? "Старт" : tick.ToString(), tick == 0 ? Good : Paper, tick == 0 ? 1.2f : 1.05f, tick == 0 ? goSound : tickSound);
                race.Circuit.Player.laps.LapDone += time =>
                {
                    if (race.Circuit.Player.laps.Lap < race.Circuit.Laps) session.driftHud.Say($"Круг {Time(time)}", Paper, null, 3f);
                };
                race.Circuit.Finished += FillCircuit;
                if (race.Circuit.Delay > 0f)
                {
                    float delay = race.Circuit.Delay;
                    race.Circuit.Tick += tick => { if (tick == 0) session.driftHud.Say($"Фора {delay:0} с. Уезжай!", Best, null, 3f); };
                    race.Circuit.Chase += () => session.driftHud.Say("Погоня началась", Bad, tickSound, 3f);
                }
                race.Circuit.Dropped += racer =>
                {
                    if (racer.IsPlayer) return;
                    if (racer.left) session.driftHud.Say(race.Order.story.Farewell(racer.order - 1, racer.name), Paper, null, 5f);
                    else session.driftHud.Say($"{racer.name} выбывает", Good, tickSound, 3f);
                };
            }
            Checkpoints gates = GateFlags.Current(race);
            if (gates != null)
            {
                gates.Skipped += _ => sounds.PlayOneShot(foulSound, 0.6f);
            }
            if (race.Contest != null)
            {
                race.Contest.Tick += tick => Flash(tick == 0 ? "Старт" : tick.ToString(), tick == 0 ? Good : Paper, tick == 0 ? 1.2f : 1.05f, tick == 0 ? goSound : tickSound);
                race.Contest.Finished += FillDrift;
            }
            if (race.Trial != null)
                race.Trial.LapDone += (time, best) =>
                {
                    if (best && !race.Trial.Saved) session.driftHud.Say($"Рекорд {Time(time)}, но записать его на диск не вышло", Bad, goSound, 6f);
                    else if (best) session.driftHud.Say($"Рекорд круга {Time(time)}", Best, goSound, 5f);
                    else session.driftHud.Say($"Круг {Time(time)}", Paper, tickSound, 5f);
                };
        }

        private void Flash(string text, Color color, float seconds, AudioClip sound)
        {
            big.text = text;
            big.style.color = color;
            bigLeft = seconds;
            if (sound != null) sounds.PlayOneShot(sound, 0.6f);
        }

        private bool told;                  // итог уже выведен

        private void LateUpdate()
        {
            bigLeft -= UnityEngine.Time.deltaTime;
            bool active = race.Kind != RaceKind.None;
            bool wrongWay = race.Trial != null && race.Trial.laps.WrongWay || race.Circuit != null && race.Circuit.Player.laps.WrongWay;
            if (wrongWay && bigLeft <= 0f) Flash("Не туда", Bad, 0.3f, null);
            big.style.display = active && bigLeft > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            bulbRow.style.display = race.Drag != null && race.Drag.Clock < 2.5f || race.Contest != null && race.Contest.LightsOn ? DisplayStyle.Flex : DisplayStyle.None;
            bool turn = race.Contest != null && race.Contest.LightsOn;
            if (turn)
            {
                turnLabel.style.color = Paper;
                Back(false);
            }
            turnLabel.style.display = (turn || ShowMissed()) && bigLeft <= 0f ? DisplayStyle.Flex : DisplayStyle.None;
            info.style.visibility = active && !race.ShowResults ? Visibility.Visible : Visibility.Hidden;
            // Снимок фотофиниша идёт первым, таблица с кнопками — после него.
            bool photo = session.chaseCamera.TryGetComponent(out PhotoFinish shot) && shot.Showing;
            results.style.visibility = race.ShowResults && !session.hud.Paused && !photo ? Visibility.Visible : Visibility.Hidden;
            ShowPhoto(photo && !session.hud.Paused ? shot : null);
            if (!active) return;
            if (race.ShowResults && !told) FillStory();
            told = race.ShowResults;

            int row = 0;
            if (race.Drag != null) row = ShowDrag(row);
            else if (race.Trial != null) row = ShowTrial(row);
            else if (race.Circuit != null) row = ShowCircuit(row);
            else if (race.Contest != null) row = ShowDrift(row);
            for (; row < lines.Count; row++) lines[row].name.parent.style.display = DisplayStyle.None;
            sectorRow.style.display = race.Trial != null && race.Trial.laps.Lap > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            tower.style.display = race.Circuit != null && race.Order?.story.timed != true || race.Contest != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Head(string value, string note, Color? color = null)
        {
            headLine.style.display = DisplayStyle.Flex;
            headValue.text = value;
            headValue.style.color = color ?? Paper;
            headNote.text = note;
        }

        private int Line(int row, string name, string value, Color? color = null)
        {
            (Label title, Label number) = lines[row];
            title.parent.style.display = DisplayStyle.Flex;
            title.text = name;
            number.text = value;
            number.style.color = color ?? Paper;
            return row + 1;
        }

        // Четыре лампы слева направо и последняя — красная.
        private void LightBulbs(int lane)
        {
            for (int i = 0; i < bulbs.Length; i++)
            {
                int bulb = i + 1;
                bool on = race.tree.lit[lane + bulb];
                bulbs[i].style.backgroundColor = !on ? Dim : bulb == DragTree.Green ? new Color(0.2f, 1f, 0.35f) : bulb == DragTree.Red ? new Color(1f, 0.15f, 0.12f) : new Color(1f, 0.75f, 0.1f);
            }
        }

        private int ShowDrag(int row)
        {
            headLine.style.display = DisplayStyle.None;
            DragRace drag = race.Drag;
            int lane = drag.Player.lane * DragTree.Bulbs;
            LightBulbs(lane);
            DragRace.Runner player = drag.Player;
            row = Line(row, "Соперник", session.race.InfoOf(drag.Rival.car).title);
            row = Line(row, race.RivalTuned ? "Его мотор, тюнинг" : "Его мотор", $"{race.RivalPower} л.с.");
            row = Line(row, "Реакция", player.elapsed <= 0f && !player.foul ? (drag.Clock > 0f ? "жми газ" : "жди зелёный") : player.foul ? "фальстарт" : Seconds(player.reaction), player.foul ? Bad : Paper);
            row = Line(row, "18 м", player.splits[0] > 0f ? Seconds(player.splits[0]) : "");
            row = Line(row, $"{drag.Marks[2]:0} м", player.splits[2] > 0f ? Seconds(player.splits[2]) : "");
            row = Line(row, $"{drag.Marks[4]:0} м", player.splits[4] > 0f ? Seconds(player.splits[4]) : player.elapsed > 0f && !player.foul ? Seconds(player.elapsed, "0.0") : "");
            float penalty = player.foul ? race.NextPenalty : player.penalty;
            if (penalty > 0f) row = Line(row, "Штраф", "+" + Seconds(penalty, "0.0"), Bad);
            return row;
        }

        private int ShowTrial(int row)
        {
            TimeTrial trial = race.Trial;
            LapCounter laps = trial.laps;
            bool started = laps.Lap > 0;
            Head(started ? Time(laps.LapTime) : "0:00,000", started ? "круг " + laps.Lap : "до линии");
            row = Line(row, "Рекорд", Time(trial.Record?.time ?? 0f), trial.Record != null ? Best : Paper);
            if (trial.HasDifference) row = Line(row, "К рекорду", Signed(trial.Difference), trial.Difference <= 0f ? Good : Bad);
            row = Line(row, "Прошлый круг", Time(laps.LastLap));
            for (int i = 0; i < sectors.Length; i++)
            {
                // Пока круг не дошёл до сектора, показываем время с прошлого круга, приглушённо.
                float time = laps.sectorTimes[i], best = trial.Record?.sectors[i] ?? 0f;
                bool fresh = i < laps.Sector;
                sectors[i].Text = time > 0f ? time.ToString("0.00", Russian) : (i + 1).ToString();
                sectors[i].Paper = !fresh ? Raised : best > 0f && time > best ? Bad : Good;
                sectors[i].Ink = fresh ? Ink : Soft;
            }
            return row;
        }

        // Пропустил ворота: надпись висит, пока не вернёшься.
        private bool ShowMissed()
        {
            Checkpoints gates = race.Kind == RaceKind.None || race.ShowResults ? null : GateFlags.Current(race);
            if (gates == null || !gates.Missed) return false;
            Vector3 to = gates.Target.place - session.car.transform.position;
            to.y = 0f;
            turnLabel.text = $"Контрольная точка пропущена\n<size=26>Вернись к красным флагам: {to.magnitude:0} м, или {(GameSession.HoldToReturn ? "держи" : "нажми")} {Controls.Name(Controls.Find(Act.Return).Key)}</size>";
            turnLabel.style.color = Paper;
            Back(true);
            return true;
        }

        private void Back(bool on)
        {
            turnLabel.style.backgroundColor = on ? Panel : Color.clear;
            turnLabel.style.paddingLeft = turnLabel.style.paddingRight = on ? 28f : 0f;
            turnLabel.style.paddingTop = turnLabel.style.paddingBottom = on ? 12f : 0f;
        }

        private (int place, int count, int lap, int laps) lastHead;
        private string positionText, lapText;

        private int ShowCircuit(int row)
        {
            CircuitRace circuit = race.Circuit;
            CircuitRace.Racer player = circuit.Player;
            if (race.Order?.story.timed == true)
            {
                Head("1", "круг на время");
                row = Line(row, "Лимит", Time(race.Order.limit), Best);
                return Line(row, "Время с места", Time(Mathf.Max(0f, circuit.Clock)), circuit.Clock > race.Order.limit ? Bad : Paper);
            }
            int left = 0;
            foreach (CircuitRace.Racer racer in circuit.racers) if (!racer.Out) left++;
            // На пути в один конец вместо круга показываем, сколько осталось, в сотнях метров. Строки собираем, только когда числа меняются.
            bool run = race.Path.Run;
            int lap = run ? Mathf.RoundToInt(Mathf.Max(0f, player.laps.length - player.laps.Progress) / 100f) : Mathf.Clamp(player.laps.Lap, 1, circuit.Laps);
            var key = (player.place, left, lap, run ? -1 : circuit.Laps);
            if (lastHead != key || lapText == null)
            {
                lastHead = key;
                positionText = player.place.ToString();
                lapText = run ? $"из {left}   до финиша {lap / 10},{lap % 10} км" : $"из {left}   круг {lap} из {circuit.Laps}";
            }
            Head(positionText, lapText);
            row = Line(row, run ? "Время" : "Время круга", player.laps.Lap == 0 ? "до линии" : Time(player.laps.LapTime));
            if (circuit.Knockout) row = circuit.Laps == player.laps.Lap ? Line(row, "Последний круг", "решает финиш", Best) : Line(row, "На вылет", player.place == left ? "ты последний" : "держишься", player.place == left ? Bad : Good);
            else if (!run) row = Line(row, "Лучший", Time(player.laps.BestLap));
            ShowTower(circuit);
            return row;
        }

        // Таблица гонки: место, номер машины, имя и отставание от игрока.
        private void ShowTower(CircuitRace circuit)
        {
            FitTower(circuit.racers.Count);
            towerTimer -= UnityEngine.Time.deltaTime;
            if (towerTimer > 0f) return;           // десять раз в секунду, иначе цифры не прочитать
            towerTimer = 0.1f;
            bool started = circuit.State != CircuitRace.Phase.Countdown;
            // Каждое отставание измерено в своей точке трассы, поэтому после обгона порядок мог бы нарушиться:
            // чем дальше место от игрока, тем не меньше и разница.
            int mine = circuit.racers.IndexOf(circuit.Player);
            for (int i = 0; i < gaps.Length; i++) gaps[i] = i < circuit.racers.Count ? circuit.Gap(circuit.racers[i]) : 0f;
            for (int i = mine - 2; i >= 0; i--) gaps[i] = Mathf.Max(gaps[i], gaps[i + 1]);
            for (int i = mine + 2; i < circuit.racers.Count; i++) gaps[i] = Mathf.Min(gaps[i], gaps[i - 1]);
            for (int i = 0; i < towerRows.Count; i++)
            {
                CircuitRace.Racer racer = circuit.racers[i];
                towerRows[i].Show(i + 1, race.NumberOf(racer), racer.name, racer.Out ? racer.left ? "свернул" : "выбыл" : racer.IsPlayer || !started ? "" : Signed(-gaps[i]), racer.IsPlayer);
            }
        }

        private void FitTower(int count)
        {
            if (towerRows.Count == count) return;
            tower.Clear();
            towerRows.Clear();
            for (int i = 0; i < count; i++) towerRows.Add(new TowerRow(tower, numberFont));
        }

        private int ShowDrift(int row)
        {
            DriftContest contest = race.Contest;
            DriftContest.Racer player = contest.Player;
            if (contest.LightsOn)
            {
                LightBulbs(0);
                turnLabel.text = "Приготовься";
            }
            Head(DriftHud.Number(player.Points), $"очков   заезд {Mathf.Min(player.runs + 1, contest.Runs)} из {contest.Runs}");
            row = Line(row, "Место", $"{player.place} из {contest.racers.Count}");
            if (player.runs > 0) row = Line(row, "Лучший заезд", DriftHud.Number(player.best));
            FitTower(contest.racers.Count);
            towerTimer -= UnityEngine.Time.deltaTime;
            if (towerTimer > 0f) return row;
            towerTimer = 0.1f;
            for (int i = 0; i < towerRows.Count; i++)
            {
                DriftContest.Racer racer = contest.racers[i];
                towerRows[i].Show(i + 1, race.NumberOf(racer.name, racer.car), racer.name, DriftHud.Number(racer.Points), racer.IsPlayer);
            }
            return row;
        }

        private class TowerRow
        {
            private readonly VisualElement row = new VisualElement();
            private readonly Plate number;
            private readonly Label place, name, gap;

            public TowerRow(VisualElement tower, Font font)
            {
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = 36f;
                row.style.marginBottom = 2f;
                Padding(row, 12f, 0f);
                Round(row, 3f);
                tower.Add(row);
                place = Big("", 28f, Paper);
                place.style.width = 24f;
                number = new Plate("", 48f, 26f, 21f, font);
                number.style.marginRight = 12f;
                name = Text("", 19f, Paper);
                name.style.flexGrow = 1f;
                name.style.flexShrink = 1f;
                Ellipsis(name);
                gap = Text("", 18f, Paper);
                foreach (VisualElement part in new VisualElement[] { place, number, name, gap }) row.Add(part);
            }

            public void Show(int position, int carNumber, string who, string difference, bool me)
            {
                row.style.backgroundColor = me ? Paper : Panel;
                place.text = position.ToString();
                name.text = who;
                gap.text = difference;
                number.Text = carNumber.ToString();
                number.Paper = me ? Ink : Raised;
                number.Ink = Paper;
                place.style.color = name.style.color = gap.style.color = me ? Ink : Paper;
            }
        }

        // --- Итоги ---

        private void FillDrag()
        {
            DragRace drag = race.Drag;
            DragRace.Runner player = drag.Player, rival = drag.Rival;
            resultTitle.text = drag.PlayerWon ? "Победа" : "Поражение";
            resultTitle.style.color = drag.PlayerWon ? Good : Bad;
            float margin = Mathf.Abs(player.Total - rival.Total);
            resultNote.text = player.Crashed ? "Машину оторвало от земли. Когда нос идёт вверх, отпусти газ, и он опустится."
                : rival.Crashed ? "Соперника оторвало от земли, до финиша он не доехал."
                : player.Finished && rival.Finished ? $"Разница на финише {Seconds(margin)}. Побеждает тот, кто первым пересёк линию, поэтому реакция тоже важна." : "Один из вас не доехал до финиша.";
            resultRows.Clear();
            Row(true, "", player.name, race.InfoOf(race.rivals[0]).title);
            Row(false, "Реакция", player.elapsed < 0f ? "–" : Seconds(player.reaction), rival.elapsed < 0f ? "–" : Seconds(rival.reaction));
            for (int i = 0; i < DragRace.Splits; i++)
                Row(false, drag.MarkNames[i], player.splits[i] > 0f ? Seconds(player.splits[i]) : "–", rival.splits[i] > 0f ? Seconds(rival.splits[i]) : "–");
            if (player.penalty > 0f || rival.penalty > 0f)
                Row(false, "Штраф за фальстарты", player.penalty > 0f ? "+" + Seconds(player.penalty) : "–", rival.penalty > 0f ? "+" + Seconds(rival.penalty) : "–");
            Row(false, $"Скорость на {drag.Marks[2]:0} м", $"{player.halfSpeed:0} км/ч", $"{rival.halfSpeed:0} км/ч");
            Row(false, "Скорость на финише", $"{player.finishSpeed:0} км/ч", $"{rival.finishSpeed:0} км/ч");
        }

        // В сюжете засчитывают и второе место, если так договорились.
        private void TitlePlace(int place)
        {
            bool good = place <= (race.Order?.story.top ?? 1);
            resultTitle.text = place == 1 ? "Победа" : $"{place}-е место";
            resultTitle.style.color = good ? Good : race.Order != null ? Bad : Paper;
        }

        private void FillDrift()
        {
            DriftContest contest = race.Contest;
            int place = contest.Player.place;
            TitlePlace(place);
            resultNote.text = $"Дрифт-трасса, заездов: {contest.Runs}{LevelNote}";
            resultRows.Clear();
            Row(true, "Гонщик", "Очки", "Лучший заезд");
            foreach (DriftContest.Racer racer in contest.racers)
                Row(false, $"{racer.place}. {racer.name}, {race.InfoOf(racer.car).title}", DriftHud.Number(racer.Points), racer.best > 0f ? DriftHud.Number(racer.best) : "–", racer.IsPlayer);
        }

        // В сюжете сложность не выбирают, и писать о ней нечего.
        private string LevelNote => race.Order != null ? "" : ". Сложность: " + race.Level.names[race.LevelNow].ToLower();

        private void FillCircuit()
        {
            CircuitRace circuit = race.Circuit;
            if (race.Order?.story.timed == true)
            {
                float elapsed = circuit.Player.finishTime;
                bool won = race.Order.InTime(elapsed);
                resultTitle.text = won ? "Победа" : "Время вышло";
                resultTitle.style.color = won ? Good : Bad;
                resultNote.text = race.Course.title;
                resultRows.Clear();
                Row(true, "Заезд", "Время", "Лимит");
                Row(false, "С места", Time(elapsed), Time(race.Order.limit), true);
                return;
            }
            int place = circuit.Player.place;
            TitlePlace(place);
            resultNote.text = $"{race.Course.title}{LevelNote}";
            resultRows.Clear();
            Row(true, "Гонщик", "Время", "Лучший круг");
            float first = circuit.racers[0].finishTime;
            foreach (CircuitRace.Racer racer in circuit.racers)
            {
                string time = racer.Out ? racer.left ? "свернул" : $"выбыл, круг {racer.outAt}" : racer.finishTime <= 0f ? "едет дальше" : racer.place == 1 ? Time(racer.finishTime) : "+" + Seconds(racer.finishTime - first, "0.0");
                Row(false, $"{racer.place}. {racer.name}", time, Time(racer.bestLap), racer.IsPlayer);
            }
        }

        private void Row(bool header, string name, string first, string second, bool marked = false)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            Padding(row, 12f, 7f);
            Round(row, 3f);
            if (marked) row.style.backgroundColor = Paper;
            resultRows.Add(row);
            foreach ((string text, float share, TextAnchor side) in new[] { (name, 1.3f, TextAnchor.MiddleLeft), (first, 1f, TextAnchor.MiddleRight), (second, 1f, TextAnchor.MiddleRight) })
            {
                Label cell = Text(text, header ? 17f : 20f, marked ? Ink : header || text == name ? Soft : Paper);
                cell.style.flexGrow = share;
                cell.style.flexBasis = 0f;
                cell.style.unityTextAlign = side;
                Ellipsis(cell);
                row.Add(cell);
            }
        }
    }
}
