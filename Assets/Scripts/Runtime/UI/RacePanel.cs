using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    public class RacePanel : VisualElement
    {
        private readonly GameSession session;
        private readonly VisualElement slot;
        private readonly Label title, about, course, record, help;
        private readonly TrackSketch sketch;
        private ChoiceList rows;
        private RaceKind kind;
        private int openedFrame;

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public RacePanel(GameSession session, Font numberFont)
        {
            this.session = session;
            name = "race-panel";
            focusable = true;
            VisualElement sheet = PanelSheet.Create(this, 1120);
            VisualElement head = PanelSheet.Line(sheet);
            head.style.marginBottom = 24;
            var details = new VisualElement();
            details.style.flexGrow = 1;
            details.style.flexBasis = 0;
            details.style.marginRight = 32;
            head.Add(details);
            title = PanelSheet.Heading(details, "");
            about = Text("", 20, Soft);
            about.style.whiteSpace = WhiteSpace.Normal;
            details.Add(about);
            record = Big("", 28, Best);
            record.style.marginTop = 12;
            Ellipsis(record);
            details.Add(record);

            var map = new VisualElement();
            map.style.width = Length.Percent(34);
            head.Add(map);
            sketch = new TrackSketch();
            sketch.style.height = 192;
            map.Add(sketch);
            course = Big("", 28, Paper);
            course.style.unityTextAlign = TextAnchor.MiddleRight;
            Ellipsis(course);
            map.Add(course);

            slot = new VisualElement();
            slot.style.flexShrink = 1;
            slot.style.minHeight = 0;
            sheet.Add(slot);
            help = Text("", 18, Soft);
            help.style.whiteSpace = WhiteSpace.Normal;
            help.style.marginTop = 16;
            help.style.minHeight = 52;
            help.style.flexShrink = 0;
            sheet.Add(help);

            VisualElement buttons = PanelSheet.Line(sheet);
            buttons.AddToClassList("sheet-footer");
            Button start = MakeButton("На старт", Launch, "btn--main");
            start.name = "race-start";
            start.style.flexGrow = 1;
            start.style.height = 56;
            start.style.fontSize = 24;
            buttons.Add(start);
            Button back = MakeButton("Назад (Esc)", Close, "btn--quiet");
            back.style.width = 224;
            back.style.height = 56;
            back.style.marginLeft = 16;
            buttons.Add(back);
        }

        private void Navigate(NavigationMoveEvent e) => rows.Navigate(e);

        private void Submit(NavigationSubmitEvent e)
        {
            e.StopPropagation();
            // Enter, открывший лист из меню, не должен тут же запустить гонку.
            if (Time.frameCount != openedFrame) Launch();
        }

        public void Open(RaceKind raceKind)
        {
            kind = raceKind;
            openedFrame = Time.frameCount;
            RaceControl race = session.race;
            slot.Clear();
            rows = new ChoiceList(help);
            slot.Add(rows);
            switch (kind)
            {
                case RaceKind.Drag:
                    title.text = "Драг";
                    about.text = $"На старте держи газ и ручник ({Controls.Name(Act.Handbrake)}). На зелёный отпусти ручник. Тронешься раньше, получишь фальстарт. Азот — клавиша {Controls.Name(Act.Nitro)}.";
                    AddChoice(race.DragRival);
                    AddChoice(race.DragPower);
                    AddChoice(race.DragLevel);
                    break;
                case RaceKind.Circuit:
                    title.text = "Гонка";
                    about.text = "Стартуешь последним. На прямой держись за соперником. В его воздушном следе легче набрать скорость для обгона.";
                    AddChoice(race.Place);
                    AddChoice(race.RivalCount);
                    AddChoice(race.Laps);
                    AddChoice(race.Level);
                    break;
                case RaceKind.Trial:
                    title.text = "Круги на время";
                    AddChoice(race.Place);
                    break;
            }
            slot.style.height = rows.contentContainer.childCount * 72;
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
            TrackPath path = kind == RaceKind.Drag ? null : race.Path;
            sketch.Show(path);
            course.text = path == null ? "Четверть мили · 402 м"
                : $"{race.Place.names[race.Place.Value]} · {path.points.Length * path.spacing / 1000f:0.00} км".Replace('.', ',');
            record.style.display = kind == RaceKind.Trial ? DisplayStyle.Flex : DisplayStyle.None;
            if (kind != RaceKind.Trial) return;

            TrackRecord best = TrackRecords.Load(race.RecordName);
            string limit = race.InRally ? "съехать с дороги" : race.InCity ? "заехать на тротуар" : "выехать на траву";
            about.text = $"Призрак повторяет твой лучший круг. Если {limit} всеми колёсами, круг не засчитают.";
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
            session.menu.Close(true);
            if (kind == RaceKind.Drag) session.race.StartDrag();
            else if (kind == RaceKind.Trial) session.race.StartTrial();
            else session.race.StartCircuit();
        }

        private void AddChoice(RaceChoice choice)
        {
            Label value = null;
            void Turn(int step)
            {
                choice.Value = (choice.Value + step + choice.names.Length) % choice.names.Length;
                value.text = choice.names[choice.Value];
                if (choice == session.race.Place) ShowTrack();
            }
            value = rows.AddStepper(choice.title, choice.hint, Turn, choice.id).value;
            value.text = choice.names[choice.Value];
        }
    }
}
