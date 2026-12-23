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

        public void Open(RaceKind raceKind)
        {
            kind = raceKind;
            openedFrame = Time.frameCount;
            RaceControl race = session.race;
            slot.Clear();
            rows = new ChoiceList(note, true);
            slot.Add(rows);
            start.text = kind == RaceKind.None ? "Поехали" : "На старт";
            if (kind == RaceKind.None)
            {
                title.text = "Свободная езда";
                AddChoice(race.FreePlace);
            }
            else
            {
                title.text = kind == RaceKind.Circuit ? "Гонка" : "На время";
                AddChoice(race.Place);
            }
            if (kind == RaceKind.Circuit)
            {
                AddChoice(race.RivalCount);
                AddChoice(race.Laps);
            }
            slot.style.height = rows.contentContainer.childCount * 76;
            rows.First();
            ShowTrack();
            BringToFront();
            style.display = DisplayStyle.Flex;
            panel?.visualTree.RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.RegisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            Focus();
        }

        private void ShowTrack()
        {
            RaceControl race = session.race;
            Course chosen = kind == RaceKind.None ? session.CourseIn(RaceControl.FreeAreas[race.FreePlace.Value]) : race.Course;
            sketch.Show(chosen.path);
            course.text = chosen.title;
            length.text = $"{chosen.Length / 1000f:0.0} км, ширина {chosen.path.width:0} м".Replace('.', ',');
            about.text = chosen.about;
            if (kind == RaceKind.None && chosen.InCity)
            {
                // Без гонки в городе открыты все улицы, а не один круг.
                about.text = "Все улицы открыты: поток машин, светофоры, небоскрёбы и поезд над дорогой";
                sketch.Show(session.city.ring);
                length.text = $"{session.city.xs.Length} улиц на {session.city.zs.Length}";
            }
            if (kind == RaceKind.Circuit) about.text += $". Стартуешь последним. Сложность: {GameOptions.Find("level").ValueName.ToLower()}, меняется в настройках";
            record.style.display = kind == RaceKind.Trial ? DisplayStyle.Flex : DisplayStyle.None;
            if (kind != RaceKind.Trial) return;

            TrackRecord best = TrackRecords.Load(race.RecordName);
            about.text += $". Призрак повторяет твой лучший круг. Если {chosen.outside} всеми колёсами, круг не засчитают";
            record.text = best == null ? "Рекорда пока нет" : $"Рекорд  {RaceHud.Time(best.time)} · {best.setup.TrimEnd('*')}";
            record.style.color = best == null ? Soft : Best;
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel?.visualTree.UnregisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.UnregisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            style.display = DisplayStyle.None;
            session.menu.ShowCard(true);
        }

        private void Launch()
        {
            if (!IsOpen) return;
            Close();
            if (kind == RaceKind.None)
            {
                session.menu.Drive(RaceControl.FreeAreas[session.race.FreePlace.Value]);
                return;
            }
            session.SuitCar(session.race.InRally);
            session.SuitSetup(session.race.Course.area);
            session.menu.Close(true);
            if (kind == RaceKind.Trial) session.race.StartTrial();
            else session.race.StartCircuit();
        }

        private void AddChoice(RaceChoice choice)
        {
            Label value = null;
            void Turn(int step)
            {
                choice.Value = (choice.Value + step + choice.names.Length) % choice.names.Length;
                value.text = choice.names[choice.Value];
                ShowTrack();
            }
            value = rows.AddStepper(choice.title, "", Turn, choice.id).value;
            value.text = choice.names[choice.Value];
        }
    }
}
