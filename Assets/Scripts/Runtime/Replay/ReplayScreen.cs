using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Полоса управления повтором внизу экрана.
    public class ReplayScreen : VisualElement
    {
        private readonly Replay replay;
        private readonly VisualElement bar, carBox;
        private readonly Slider line;
        private readonly Label now, whole, speed, camera, car, hidden;
        private readonly Button play;
        private float hintLeft;

        public ReplayScreen(Replay replay, GameSession session)
        {
            this.replay = replay;
            name = "replay";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0f;
            style.display = DisplayStyle.None;

            hidden = Text("Панель вернёт клавиша H", 18f, Paper);
            Padding(hidden, 16f, 9f);
            Round(hidden, 3f);
            hidden.style.backgroundColor = Panel;
            Place(hidden, left: 36f, bottom: 32f);
            Add(hidden);

            bar = Card();
            bar.style.backgroundColor = SolidPanel;
            Padding(bar, 24f, 16f);
            Place(bar, left: 36f, right: 36f, bottom: 32f);
            Add(bar);

            var top = Row(bar);
            now = Text("", 20f, Paper);
            now.style.width = 70f;
            top.Add(now);
            line = new Slider(0f, 1f) { name = "replay-line", fill = true };
            line.style.flexGrow = 1f;
            line.style.marginLeft = line.style.marginRight = 10f;
            line.focusable = false;                    // стрелками управляет сам повтор
            line.RegisterValueChangedCallback(e => replay.Seek(e.newValue));
            top.Add(line);
            whole = Text("", 20f, Soft);
            whole.style.width = 70f;
            whole.style.unityTextAlign = TextAnchor.MiddleRight;
            top.Add(whole);

            var row = Row(bar);
            row.style.marginTop = 10f;
            row.style.flexWrap = Wrap.Wrap;
            play = Key(row, "", () => replay.Play(!replay.Playing), "btn--main");
            play.style.width = 190f;
            Key(row, "−5 с (←)", () => replay.Seek(replay.At - 5f));
            Key(row, "+5 с (→)", () => replay.Seek(replay.At + 5f));
            speed = Choice(row, "Скорость", 120f, step => replay.ChangeSpeed(step), out _);
            camera = Choice(row, "Камера (C)", 120f, step => replay.Shots.Choose(replay.Shots.Index + step), out _);
            car = Choice(row, "Машина (V)", 120f, step => replay.NextCar(step), out carBox);
            var space = new VisualElement();
            space.style.flexGrow = 1f;
            row.Add(space);
            Key(row, "Фото (P)", replay.OpenPhoto);
            Key(row, "Скрыть (H)", ToggleBar);
            Key(row, "Выйти (Esc)", replay.Close).style.marginRight = 0f;

            schedule.Execute(Refresh).Every(50);
        }

        public void Open()
        {
            bar.style.display = DisplayStyle.Flex;
            hintLeft = 0f;
            carBox.style.display = replay.CarCount > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            style.display = DisplayStyle.Flex;
            BringToFront();
            Refresh();
        }

        public void Close() => style.display = DisplayStyle.None;

        public void ToggleBar()
        {
            bool shown = bar.style.display != DisplayStyle.None;
            bar.style.display = shown ? DisplayStyle.None : DisplayStyle.Flex;
            hintLeft = shown ? 2.5f : 0f;
            Refresh();
        }

        private void Refresh()
        {
            if (!replay.IsOpen) return;
            hintLeft -= 0.05f;
            hidden.style.display = hintLeft > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            line.highValue = Mathf.Max(0.1f, replay.Length);
            line.SetValueWithoutNotify(replay.At);
            now.text = Clock(replay.At);
            whole.text = Clock(replay.Length);
            play.text = replay.Playing ? "Пауза (пробел)" : "Играть (пробел)";
            speed.text = replay.Speed.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")) + "×";
            camera.text = replay.Shots.Name;
            car.text = replay.WatchedName;
        }

        private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            return row;
        }

        private static Button Key(VisualElement row, string text, System.Action action, string look = null)
        {
            Button button = MakeButton(text, action, look);
            button.focusable = false;                  // иначе пробел нажмёт её ещё раз
            button.style.marginRight = 8f;
            button.style.marginTop = 6f;
            row.Add(button);
            return button;
        }

        private static Label Choice(VisualElement row, string title, float width, System.Action<int> turn, out VisualElement box)
        {
            box = Row(row);
            box.style.marginRight = 14f;
            box.style.marginTop = 6f;
            box.style.marginLeft = 6f;
            Label caption = Text(title, 17f, Soft);
            caption.style.marginRight = 8f;
            box.Add(caption);
            foreach (int step in new[] { -1, 0, 1 })
            {
                if (step == 0) continue;
                Button arrow = MakeButton(step < 0 ? "‹" : "›", () => turn(step), "btn--arrow");
                arrow.focusable = false;
                box.Add(arrow);
            }
            Label value = Text("", 19f, Paper);
            value.style.width = width;
            value.style.unityTextAlign = TextAnchor.MiddleCenter;
            Ellipsis(value);
            box.Insert(2, value);
            return value;
        }
    }
}
