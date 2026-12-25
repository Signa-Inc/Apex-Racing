using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Условия заезда: слева строки, как в меню, справа трасса крупно. RaceKind.None — просто покататься.
    public class RacePanel : VisualElement
    {
        private readonly GameSession session;
        private readonly VisualElement slot, left, right;
        private readonly Label title, about, course, length, record, note = new Label();
        private readonly TrackSketch sketch;
        private readonly PlateButton start;
        private ChoiceList rows;
        private RaceKind kind;
        private bool fromRoad;                      // открыли на метке прямо за рулём, а не из меню
        private RaceChoice format;                  // на метке трассы и в ралли: гонка или на время
        private bool rally;
        private int openedFrame;

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public RacePanel(GameSession session, Font numberFont)
        {
            this.session = session;
            name = "race-panel";
            focusable = true;
            VisualElement sheet = PanelSheet.Create(this);
            left = new VisualElement();
            left.style.flexShrink = 1;
            left.style.minHeight = 0;
            sheet.Add(left);
            title = PanelSheet.Heading(left, "");
            about = Text("", 21, Soft);
            about.style.whiteSpace = WhiteSpace.Normal;
            about.style.marginLeft = PanelSheet.Inset;
            about.style.marginBottom = 28;
            about.style.maxWidth = 640;
            left.Add(about);
            slot = new VisualElement();
            slot.style.flexShrink = 1;
            slot.style.minHeight = 0;
            left.Add(slot);

            VisualElement buttons = PanelSheet.Line(left);
            buttons.style.marginLeft = 12;
            buttons.style.marginTop = 32;
            start = new PlateButton("На старт", Launch, true, 76) { name = "race-start" };
            buttons.Add(start);
            var back = new PlateButton("Назад", Close, false, 76);
            back.style.marginLeft = 4;
            buttons.Add(back);

            // Пока игрок выбирает дистанцию и сложность, соперник для драга уже подбирается.
            schedule.Execute(() =>
            {
                if (!IsOpen || kind != RaceKind.Drag) return;
                session.race.WarmDrag(waiting ? 30f : 8f);
                if (waiting && session.race.DragReady) Launch();
            }).Every(1);

            right = new VisualElement { pickingMode = PickingMode.Ignore };
            Add(right);
            sketch = new TrackSketch();
            sketch.style.flexGrow = 1;
            right.Add(sketch);
            course = Big("", 60, Paper);
            length = Text("", 22, Paper);
            record = Big("", 32, Best);
            record.style.marginTop = 8;
            foreach (Label label in new[] { course, length, record })
            {
                label.style.unityTextAlign = TextAnchor.MiddleRight;
                Ellipsis(label);
                right.Add(label);
            }
            RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.size));
        }

        // Широкий экран: трасса справа. Вертикальный: трасса снизу.
        private void Arrange(Vector2 size)
        {
            if (!(size.x > 1f && size.y > 1f)) return;
            bool wide = size.x > size.y;
            left.style.width = wide ? Mathf.Min(840f, size.x * 0.48f) : size.x - PanelSheet.Edge * 2f;
            right.style.position = Position.Absolute;
            right.style.right = 72;
            right.style.bottom = wide ? 72 : 96;
            right.style.width = wide ? Mathf.Min(760f, size.x * 0.4f) : size.x - 144f;
            right.style.height = wide ? size.y - 200f : size.y * 0.42f;
        }

        private void Navigate(NavigationMoveEvent e) => rows.Navigate(e);

        private void Submit(NavigationSubmitEvent e)
        {
            e.StopPropagation();
            // Enter, открывший окно из меню, не должен тут же запустить гонку.
            if (Time.frameCount != openedFrame) Launch();
        }

        public void Open(RaceKind raceKind, bool road = false, bool dirt = false)
        {
            kind = raceKind;
            fromRoad = road;
            rally = dirt;
            format = rally ? session.race.RallyFormat : road && kind == RaceKind.Circuit ? new RaceChoice("format", "Заезд", 0, "Гонка", "На время") : null;
            if (rally)
            {
                session.race.UseRally();
                kind = format.Value == 0 ? RaceKind.Circuit : RaceKind.Trial;
            }
            else if (!road && (kind == RaceKind.Circuit || kind == RaceKind.Trial)) session.race.UseRoad();
            Fill();
            rows.First();
            ShowTrack();
            BringToFront();
            style.display = DisplayStyle.Flex;
            panel?.visualTree.RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.RegisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            Focus();
        }

        private void Fill()
        {
            openedFrame = Time.frameCount;
            RaceControl race = session.race;
            slot.Clear();
            rows = new ChoiceList(note, true);
            slot.Add(rows);
            waiting = false;
            start.text = kind == RaceKind.None ? "Поехали" : "На старт";
            if (kind == RaceKind.None)
            {
                title.text = "Свободная езда";
                AddChoice(race.FreePlace);
            }
            else if (kind == RaceKind.Drag)
            {
                title.text = "Драг";
                AddChoice(race.DragLength);
            }
            else if (kind == RaceKind.Drift)
            {
                title.text = "Дрифт";
                AddChoice(race.DriftMode, true);
            }
            else
            {
                title.text = rally ? "Ралли" : kind == RaceKind.Circuit ? "Гонка" : "На время";
                if (format != null) AddChoice(format, true);
                if (!fromRoad && !rally) AddChoice(race.Road);
            }
            bool contest = kind == RaceKind.Drift && race.DriftMode.Value == 0;
            if (kind == RaceKind.Circuit || contest) AddChoice(race.RivalCount);
            if (kind == RaceKind.Circuit) AddChoice(race.Laps);
            if (contest) AddChoice(race.Runs);
            if (kind == RaceKind.Circuit || kind == RaceKind.Drag || contest) AddChoice(race.Level);
            if (kind == RaceKind.Circuit) AddGhosts();
            slot.style.height = rows.contentContainer.childCount * 76;
        }

        private static readonly string[] LevelNotes =
        {
            "Соперники осторожничают и часто ошибаются", "Соперники едут ровно, но место уступают", "Соперники едут быстро, ошибаться нельзя", "Соперники едут на пределе"
        };

        private static readonly string[] DragWords = { "Четверть мили", "Половина мили", "Целая миля" }, DragMeters = { "402 метра", "805 метров", "1609 метров" };

        private static readonly string[] DragNotes =
        {
            "Соперник заметно медленнее, можно ошибиться на старте", "Соперник едет почти наравне с тобой", "Соперник чуть быстрее: нужен чистый старт", "Соперник едет как твоя машина в идеальном заезде: решают реакция и передачи"
        };

        private void ShowTrack()
        {
            RaceControl race = session.race;
            record.style.display = DisplayStyle.None;
            if (kind == RaceKind.Drag)
            {
                sketch.Show(null);
                course.text = DragWords[race.DragLength.Value];
                length.text = DragMeters[race.DragLength.Value] + " по прямой";
                RecordEntry fastest = System.Linq.Enumerable.FirstOrDefault(RecordBook.Store.Top(RecordBook.Drag, DragRace.LengthIds[race.DragLength.Value], GameOptions.Arcade, 1));
                record.text = fastest == null ? "Рекорда пока нет" : $"Рекорд  {fastest.value:0.00} с".Replace('.', ',');
                record.style.color = fastest == null ? Soft : Best;
                record.style.display = DisplayStyle.Flex;
                about.text = DragNotes[race.Level.Value] + ". Соперник каждый раз другой, и его машину готовят под твою: мотор, шины, вес";
                return;
            }
            if (kind == RaceKind.Drift)
            {
                TrackPath drift = session.driftCourse.Path;
                sketch.Show(drift);
                course.text = "Дрифт-трасса";
                length.text = $"{drift.points.Length * drift.spacing / 1000f:0.0} км, ширина {drift.width:0} м".Replace('.', ',');
                about.text = race.DriftMode.Value == 0 ? "Все стартуют вместе и проезжают друг друга насквозь. Побеждает тот, у кого больше очков за все заезды. " + LevelNotes[race.Level.Value]
                    : "Без соперников и без времени. Очки за угол и скорость, чем дольше занос, тем больше множитель";
                record.text = session.drift.BestRun > 0f ? $"Рекорд  {DriftHud.Number(session.drift.BestRun)}" : "Рекорда пока нет";
                record.style.color = session.drift.BestRun > 0f ? Best : Soft;
                record.style.display = DisplayStyle.Flex;
                return;
            }
            Course chosen = kind == RaceKind.None ? session.CourseIn(RaceControl.FreeAreas[race.FreePlace.Value]) : race.Course;
            sketch.Show(chosen.path);
            course.text = rally ? "Грунтовое кольцо" : chosen.title;
            length.text = $"{chosen.Length / 1000f:0.0} км, ширина {chosen.path.width:0} м".Replace('.', ',');
            about.text = chosen.about;
            if (kind == RaceKind.None && chosen.InCity)
            {
                // Без гонки в городе открыты все улицы, а не один круг.
                about.text = "Все улицы открыты: поток машин, светофоры, небоскрёбы и поезд над дорогой";
                sketch.Show(session.city.ring);
                length.text = $"{session.city.xs.Length} улиц на {session.city.zs.Length}";
            }
            if (kind == RaceKind.Circuit) about.text += ". Стартуешь последним. " + LevelNotes[race.Level.Value];
            record.style.display = kind == RaceKind.Trial ? DisplayStyle.Flex : DisplayStyle.None;
            if (kind != RaceKind.Trial) return;

            TrackRecord best = TrackRecords.Load(race.RecordName);
            about.text += $". Призрак повторяет твой лучший круг. Круг в счёт, если собраны все контрольные точки";
            record.text = best == null ? "Рекорда пока нет" : $"Рекорд  {RaceHud.Time(best.time)} · {best.setup.TrimEnd('*')}";
            record.style.color = best == null ? Soft : Best;
        }

        public void Close()
        {
            if (!IsOpen) return;
            waiting = false;
            panel?.visualTree.UnregisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.UnregisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            style.display = DisplayStyle.None;
            if (fromRoad) session.LeaveRoadPanel();
            else session.menu.ShowCard(true);
        }

        // Нажали «На старт» раньше, чем соперник подобран: ждём его здесь, а не замираем на старте.
        private bool waiting;

        private void Launch()
        {
            if (!IsOpen) return;
            if (kind == RaceKind.Drag)
            {
                session.SuitSetup(Area.Ground);
                session.race.WarmDrag(0f);
                waiting = !session.race.DragReady;
                if (waiting) start.text = "Готовим соперника";
                if (waiting) return;
            }
            Close();
            if (kind == RaceKind.None)
            {
                session.menu.Drive(RaceControl.FreeAreas[session.race.FreePlace.Value]);
                return;
            }
            if (kind == RaceKind.Drift && session.race.DriftMode.Value == 1)
            {
                session.menu.Drive(Area.Drift);
                return;
            }
            bool track = kind == RaceKind.Trial || kind == RaceKind.Circuit;
            session.SuitSetup(kind == RaceKind.Drift ? Area.Drift : track ? session.race.Course.area : Area.Ground);
            session.menu.Close(true);
            if (kind == RaceKind.Trial) session.race.StartTrial();
            else if (kind == RaceKind.Drag) session.race.StartDrag();
            else if (kind == RaceKind.Drift) session.race.StartDrift();
            else session.race.StartCircuit();
        }

        // Призраки — общий параметр из настроек: здесь он под рукой перед каждым стартом.
        private void AddGhosts()
        {
            GameOption option = GameOptions.Find("ghosts");
            Label value = null;
            value = rows.AddStepper("Столкновения", "", _ =>
            {
                GameOptions.Set(option, 1 - option.Value);
                Show();
            }, option.id).value;
            Show();

            void Show() => value.text = option.Value == 1 ? "Нет, призраки" : "Есть";
        }

        // changes — от этой строки зависит, какие строки стоят ниже.
        private void AddChoice(RaceChoice choice, bool changes = false)
        {
            Label value = null;
            void Turn(int step)
            {
                choice.Value = (choice.Value + step + choice.names.Length) % choice.names.Length;
                value.text = choice.names[choice.Value];
                if (choice == session.race.Road) session.race.UseRoad();
                if (choice == format) kind = format.Value == 0 ? RaceKind.Circuit : RaceKind.Trial;
                if (changes)
                {
                    Fill();
                    rows.First();
                }
                ShowTrack();
            }
            value = rows.AddStepper(choice.title, "", Turn, choice.id).value;
            value.text = choice.names[choice.Value];
        }
    }
}
