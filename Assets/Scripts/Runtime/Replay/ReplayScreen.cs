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
        private readonly GameSession session;
        private readonly VisualElement choice, recording;
        private readonly Button save, uncut;
        private readonly Label cut;
        private readonly Label recorded, note;
        private readonly VisualElement saving, done;        // штора на время записи и полоса готовности
        private readonly Label saved;
        private readonly Button stop;
        private float noteLeft;

        public bool Choosing => choice.style.display == DisplayStyle.Flex;

        public ReplayScreen(Replay replay, GameSession session)
        {
            this.replay = replay;
            this.session = session;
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

            var marks = Row(bar);
            marks.style.flexWrap = Wrap.Wrap;
            Key(marks, "Начало фрагмента (I)", replay.MarkStart).name = "replay-from";
            Key(marks, "Конец фрагмента (O)", replay.MarkEnd).name = "replay-to";
            uncut = Key(marks, "Весь повтор", replay.ClearCut);
            cut = Text("", 19f, Paper);
            cut.style.marginLeft = 8f;
            cut.style.marginTop = 6f;
            marks.Add(cut);

            var row = Row(bar);
            row.style.marginTop = 4f;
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
            save = Key(row, "Сохранить", () => ShowChoice(true), "btn--main");
            save.name = "replay-save";
            Key(row, "Фото (P)", replay.OpenPhoto);
            Key(row, "Скрыть (H)", ToggleBar);
            Key(row, "Выйти (Esc)", replay.Close).style.marginRight = 0f;

            // Идёт запись видео: маленькая плашка сверху, в само видео она не попадает.
            recording = Card();
            recording.style.backgroundColor = SolidPanel;
            recording.style.flexDirection = FlexDirection.Row;
            recording.style.alignItems = Align.Center;
            Padding(recording, 18f, 10f);
            Place(recording, left: 36f, top: 32f);
            recorded = Text("", 20f, Paper);
            recorded.style.marginRight = 18f;
            recording.Add(recorded);
            stop = Key(recording, "Стоп и сохранить", () => replay.Video.Finish(), "btn--main");
            stop.name = "video-stop";
            Key(recording, "Отмена", () => replay.Video.Cancel()).style.marginRight = 0f;
            recording.style.display = DisplayStyle.None;
            Add(recording);

            // Видео с выбранной камеры пишется за шторой: саму запись не показываем, только сколько готово.
            saving = new VisualElement { name = "video-saving" };
            Place(saving, 0f, 0f, 0f, 0f);
            saving.style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 1f);
            saving.style.justifyContent = Justify.Center;
            saving.style.alignItems = Align.Center;
            Label heading = Big("Сохраняю видео", 56f, Paper);
            saving.Add(heading);
            var track = new VisualElement();
            track.style.width = 560f;
            track.style.maxWidth = Length.Percent(80f);
            track.style.height = 10f;
            track.style.marginTop = 24f;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.14f);
            done = new VisualElement();
            done.style.height = Length.Percent(100f);
            done.style.backgroundColor = Paper;
            track.Add(done);
            saving.Add(track);
            saved = Text("", 20f, Soft);
            saved.style.marginTop = 14f;
            saving.Add(saved);
            var quit = MakeButton("Отмена", () => replay.Video.Cancel());
            quit.name = "video-cancel";
            quit.focusable = false;
            quit.style.marginTop = 28f;
            saving.Add(quit);
            saving.style.display = DisplayStyle.None;
            Add(saving);

            note = Text("", 20f, Paper);
            Padding(note, 16f, 10f);
            Round(note, 3f);
            note.style.backgroundColor = SolidPanel;
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.maxWidth = Length.Percent(80f);
            Place(note, left: 36f, top: 32f);
            note.style.display = DisplayStyle.None;
            Add(note);

            // Три способа сохранить.
            choice = new VisualElement { name = "replay-choice" };
            Place(choice, 0f, 0f, 0f, 0f);
            choice.style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.9f);
            choice.style.justifyContent = Justify.Center;
            choice.style.alignItems = Align.Center;
            var box = new VisualElement();
            box.style.width = 860f;
            box.style.maxWidth = Length.Percent(90f);
            choice.Add(box);
            Label title = Big("Сохранить повтор", 64f, Paper);
            title.style.whiteSpace = WhiteSpace.Normal;
            box.Add(title);
            Way(box, "save-video", "Видео с этой камеры", "Повтор (или отмеченный фрагмент) сохранится в MP4 с той камерой и машиной, что выбраны сейчас. Смотреть запись не нужно", () => StartVideo(false));
            Way(box, "save-live", "Видео, камеру меняю сам", "Повтор пойдёт с начала фрагмента: переключай камеры (C), машины (V) и скорость, всё это попадёт в видео", () => StartVideo(true));
            Way(box, "save-game", "Сохранить в игре", "Фрагмент или весь повтор останется в «Галерее», смотреть можно с любой камеры", SaveInGame);
            var back = MakeButton("Отмена", () => ShowChoice(false));
            back.name = "save-cancel";
            back.focusable = false;
            back.style.marginTop = 18f;
            back.style.alignSelf = Align.FlexStart;
            box.Add(back);
            choice.style.display = DisplayStyle.None;
            Add(choice);

            schedule.Execute(Refresh).Every(50);
        }

        private static void Way(VisualElement box, string name, string title, string about, System.Action action)
        {
            Button button = MakeButton(title, action, "btn--main");
            button.name = name;
            button.focusable = false;
            button.style.marginTop = 18f;
            button.style.alignSelf = Align.FlexStart;
            box.Add(button);
            Label text = Text(about, 19f, Soft);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginTop = 6f;
            box.Add(text);
        }

        // Мышь над кнопками, полосой или окном выбора: кадр ею не крутим.
        public bool Covers(Vector2 mouse)
        {
            if (panel == null) return false;
            for (VisualElement one = panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, new Vector2(mouse.x, Screen.height - mouse.y))) as VisualElement; one != null; one = one.parent)
                if (one == this) return true;
            return false;
        }

        public void ShowChoice(bool on)
        {
            if (on) replay.Play(false);
            choice.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void StartVideo(bool live)
        {
            ShowChoice(false);
            if (!replay.Video.Begin(live, Done)) return;
            bar.style.display = live ? DisplayStyle.Flex : DisplayStyle.None;
            saving.style.display = live ? DisplayStyle.None : DisplayStyle.Flex;
            done.style.width = Length.Percent(0f);
            note.style.display = DisplayStyle.None;
            noteLeft = 0f;
        }

        private void Done(string message)
        {
            bar.style.display = DisplayStyle.Flex;
            recording.style.display = saving.style.display = DisplayStyle.None;
            replay.Play(false);
            Say(message);
        }

        private void SaveInGame()
        {
            ShowChoice(false);
            try
            {
                string path = System.IO.Path.Combine(GalleryFiles.Replays, GalleryFiles.NewName() + ".apexreplay");
                replay.Snapshot().Save(path);
                GalleryFiles.SaveThumb(path, session.chaseCamera.GetComponent<Camera>());
                Say("Повтор сохранён. Он в «Галерее»");
            }
            catch (System.Exception problem) { Say("Повтор не сохранился: " + problem.Message); }
        }

        private void Say(string message)
        {
            note.text = message;
            note.style.display = DisplayStyle.Flex;
            noteLeft = 5f;
        }

        public void Open()
        {
            bar.style.display = DisplayStyle.Flex;
            hintLeft = 0f;
            carBox.style.display = replay.CarCount > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            style.display = DisplayStyle.Flex;
            choice.style.display = recording.style.display = note.style.display = saving.style.display = DisplayStyle.None;
            noteLeft = 0f;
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
            bool record = replay.Recording;
            bool quiet = record && !replay.Video.Live;
            recording.style.display = record && !quiet ? DisplayStyle.Flex : DisplayStyle.None;
            if (quiet)
            {
                float ready = Mathf.Clamp01(replay.Video.Seconds / Mathf.Max(0.1f, replay.CutTo - replay.CutFrom));
                done.style.width = Length.Percent(ready * 100f);
                saved.text = $"{Mathf.RoundToInt(ready * 100f)} %";
            }
            save.SetEnabled(!record);                       // пока пишется видео, второй раз не сохраняем
            note.style.top = record ? 120f : 32f;           // сообщение не должно ложиться на панель записи
            if (record)
            {
                recorded.text = $"● Запись видео {Clock(replay.Video.Seconds)}";
            }
            noteLeft -= 0.05f;
            if (noteLeft <= 0f) note.style.display = DisplayStyle.None;
            line.highValue = Mathf.Max(0.1f, replay.Length);
            line.SetValueWithoutNotify(replay.At);
            now.text = Clock(replay.At);
            cut.text = replay.Cutting ? $"Сохранится фрагмент {Clock(replay.CutFrom)} – {Clock(replay.CutTo)}" : "Сохранится весь повтор";
            uncut.style.display = replay.Cutting ? DisplayStyle.Flex : DisplayStyle.None;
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
