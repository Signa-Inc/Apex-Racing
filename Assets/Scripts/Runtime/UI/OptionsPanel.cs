using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Все окна устроены как пауза и главное меню: никакой рамки, крупный заголовок слева, выбранное лежит на табличке.
    internal static class PanelSheet
    {
        public const float Edge = 44f, Inset = 28f;          // табличка строки начинается левее текста

        public static VisualElement Create(VisualElement owner)
        {
            Place(owner, 0, 0, 0, 0);
            owner.style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.74f);
            owner.style.display = DisplayStyle.None;
            var sheet = new VisualElement { pickingMode = PickingMode.Ignore };
            sheet.AddToClassList("sheet");
            owner.Add(sheet);
            return sheet;
        }

        public static VisualElement Line(VisualElement parent)
        {
            var line = new VisualElement();
            line.AddToClassList("sheet-line");
            parent.Add(line);
            return line;
        }

        public static Label Heading(VisualElement parent, string text)
        {
            Label title = Big(text, 96, Paper);
            Ellipsis(title);
            title.style.flexShrink = 0;
            title.style.marginLeft = Inset;
            title.style.marginBottom = 16;
            parent.Add(title);
            return title;
        }
    }

    internal class ChoiceList : ScrollView
    {
        private class Item
        {
            public VisualElement row;
            public string hint;
            public Action<int> step;
        }

        private readonly List<Item> items = new();
        private readonly Label help;
        private readonly bool bold;                 // выбранная строка лежит на белой табличке, иначе — на приглушённой
        private int selected = -1;

        public ChoiceList(Label help, bool bold = false) : base(ScrollViewMode.Vertical)
        {
            this.help = help;
            this.bold = bold;
            horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            style.flexGrow = 1;
            style.minHeight = 0;
            contentContainer.style.paddingRight = 12;
        }

        public VisualElement AddRow(string title, string hint, Action<int> step)
        {
            VisualElement row = PanelSheet.Line(this);
            row.AddToClassList("choice-row");
            Label caption = Big(title, bold ? 40 : 31, Paper);
            caption.style.flexGrow = 1;
            caption.style.flexBasis = 0;
            caption.style.marginRight = 12;
            Ellipsis(caption);
            row.Add(caption);
            int index = items.Count;
            items.Add(new Item { row = row, hint = hint.Replace('\u2014', '–'), step = step });
            row.generateVisualContent += context =>
            {
                if (selected == index) Plate.Draw(context.painter2D, row.layout.size, bold ? Paper : new Color(Paper.r, Paper.g, Paper.b, 0.13f));
            };
            row.RegisterCallback<PointerDownEvent>(_ => Select(index), TrickleDown.TrickleDown);
            row.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (e.deltaPosition.sqrMagnitude > 0) Select(index);
            });
            row.RegisterCallback<FocusInEvent>(_ => Select(index));
            return row;
        }

        public (Label value, Button less, Button more) AddStepper(string title, string hint, Action<int> step, string id = null)
        {
            VisualElement row = AddRow(title, hint, step);
            if (id != null) row.name = id;
            Button less = MakeButton("‹", () => step(-1), "btn--arrow");
            Button more = MakeButton("›", () => step(1), "btn--arrow");
            Label value = Big("", bold ? 40 : 31, Paper);
            value.AddToClassList("choice-value");
            Ellipsis(value);
            row.Add(less);
            row.Add(value);
            row.Add(more);
            return (value, less, more);
        }

        public void First()
        {
            scrollOffset = Vector2.zero;
            if (items.Count > 0) Select(0);
        }

        private void Select(int index)
        {
            if (selected == index && help.text == items[index].hint) return;
            int before = selected;
            selected = index;
            if (before >= 0) Mark(items[before].row, false);
            Mark(items[index].row, true);
            help.text = items[index].hint;
        }

        private void Mark(VisualElement row, bool on)
        {
            row.EnableInClassList("choice-row--on", on);
            row.EnableInClassList("choice-row--bold", on && bold);
            if (bold) row.Query<Label>().ForEach(label => label.style.color = on ? Ink : Paper);
            row.MarkDirtyRepaint();
        }

        public void Navigate(NavigationMoveEvent e)
        {
            if (selected < 0) return;
            switch (e.direction)
            {
                case NavigationMoveEvent.Direction.Up:
                case NavigationMoveEvent.Direction.Down:
                    int delta = e.direction == NavigationMoveEvent.Direction.Down ? 1 : -1;
                    Select((selected + delta + items.Count) % items.Count);
                    ScrollTo(items[selected].row);
                    break;
                case NavigationMoveEvent.Direction.Left:
                case NavigationMoveEvent.Direction.Right:
                    items[selected].step(e.direction == NavigationMoveEvent.Direction.Right ? 1 : -1);
                    break;
                default: return;
            }
            e.StopPropagation();
            focusController.IgnoreEvent(e);
        }
    }

    public class OptionsPanel : VisualElement
    {
        public event Action Closed;
        private const string Sound = "Звук", KeysTab = "Клавиши";
        private static readonly string[] Tabs = { GameOptions.Game, GameOptions.Picture, GameOptions.Effects, GameOptions.Display, GameOptions.Panels, GameOptions.Control, KeysTab, Sound };
        private readonly List<Action> refresh = new();
        private readonly ChoiceList[] pages = new ChoiceList[Tabs.Length];
        private readonly BigRow[] tabs = new BigRow[Tabs.Length];
        private readonly Label help = Text("", 20, Soft);
        private ChoiceList active;
        private readonly GameSession session;
        private readonly ConfirmBox confirm = new();
        private Action readScreen;

        public OptionsPanel(GameSession session, Font numberFont)
        {
            this.session = session;
            name = "options";
            focusable = true;
            VisualElement sheet = PanelSheet.Create(this);
            PanelSheet.Heading(sheet, "Настройки");
            VisualElement body = PanelSheet.Line(sheet);
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            var index = new VisualElement();
            index.AddToClassList("settings-index");
            body.Add(index);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int tab = i;
                tabs[i] = new BigRow(Tabs[i], () => ShowTab(tab), () => { }, 40f);
                index.Add(tabs[i]);
                var page = new ChoiceList(help);
                pages[i] = page;
                body.Add(page);
                if (Tabs[i] == GameOptions.Picture) AddLevels(page);
                if (Tabs[i] == GameOptions.Display) AddScreen(page);
                if (Tabs[i] == KeysTab) AddKeys(page);
                foreach (GameOption option in GameOptions.All.Where(o => o.group == Tabs[i])
                             .OrderBy(o => o.id switch { "blur" or "vsync" => 0, "limit" => 1, _ => 2 }))
                    AddOption(page, option);
                if (Tabs[i] == GameOptions.Game) AddReset(page);
            }
            AddVolume("Общая громкость", "Громкость всех звуков игры", () => AudioListener.volume, session.SetVolume);
            AddVolume("Мотор и турбина", "Звук двигателя и наддува", () => CarAudio.EngineVolume, v => CarAudio.EngineVolume = v);
            AddVolume("Шины, ветер и удары", "Шум дороги, скольжения и столкновений", () => CarAudio.RoadVolume, v => CarAudio.RoadVolume = v);

            VisualElement footer = PanelSheet.Line(sheet);
            footer.AddToClassList("sheet-footer");
            var side = new VisualElement();
            side.AddToClassList("settings-index");
            footer.Add(side);
            var done = new PlateButton("Готово", Close, true);
            done.style.alignSelf = Align.FlexStart;
            side.Add(done);
            help.style.whiteSpace = WhiteSpace.Normal;
            help.style.flexGrow = 1;
            help.style.flexBasis = 0;
            footer.Add(help);
            ShowTab(0);
            Add(confirm);

            // На узком экране разделы ложатся строками сверху: рядом со списком им нет места.
            sheet.RegisterCallback<GeometryChangedEvent>(e =>
            {
                bool narrow = e.newRect.width < 1200f;
                body.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
                index.style.flexDirection = narrow ? FlexDirection.Row : FlexDirection.Column;
                index.style.flexWrap = narrow ? Wrap.Wrap : Wrap.NoWrap;
                index.style.width = narrow ? Length.Percent(100) : 320f;
                index.style.marginBottom = narrow ? 24f : 0f;
                side.style.width = narrow ? StyleKeyword.Auto : 320f;
            });
        }

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public void Open()
        {
            BringToFront();
            readScreen();
            style.display = DisplayStyle.Flex;
            Refresh();
            panel?.visualTree.RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            Focus();
        }

        // При выключении крайней кнопки фокус может уйти со строки.
        private void Navigate(NavigationMoveEvent e)
        {
            // Ждём клавишу: стрелка сейчас — ответ игрока, а не переход по строкам.
            if (listening != null || confirm.IsOpen) { e.StopPropagation(); focusController.IgnoreEvent(e); return; }
            active.Navigate(e);
        }

        // Esc: сначала закрывает вопрос, потом окно.
        public void Back()
        {
            if (confirm.IsOpen) confirm.Close();
            else Close();
        }

        // --- Прогресс ---

        private void AddReset(ChoiceList page)
        {
            VisualElement row = page.AddRow("Прогресс сюжета", "Начать сюжет с первой главы. Рекорды, конфиги и настройки останутся", _ => { });
            row.name = "reset-progress";
            row.Add(MakeButton("Сбросить прогресс", AskReset, "btn--key"));
        }

        private void AskReset() => confirm.Ask("Сбросить прогресс?",
            "Деньги, машины, детали и победы в сюжете пропадут, начнёшь с первой главы. Вернуть их будет нельзя. Рекорды, конфиги и настройки останутся", "Сбросить", () =>
            {
                bool racing = session.story.Seated;
                session.story.Reset();
                help.text = "Прогресс сброшен, сюжет начнётся с первой главы";
                if (!racing) return;
                Close();
                session.OpenMenu();              // заезд старого прогресса продолжать не с чем
            });

        // --- Клавиши ---

        private Controls.Bind listening;
        private int listenFrame;
        public bool Listening => listening != null;

        private void AddKeys(ChoiceList page)
        {
            foreach (Controls.Bind bind in Controls.All)
            {
                Controls.Bind one = bind;
                VisualElement row = page.AddRow(bind.title, "Нажми на клавишу справа, потом на новую. Если она уже занята, действия поменяются клавишами", _ => Listen(one));
                row.name = "key-" + bind.act;
                Button cap = MakeButton("", () => Listen(one), "btn--key");
                row.Add(cap);
                refresh.Add(() =>
                {
                    cap.text = listening == one ? "Нажми клавишу" : Controls.Name(one.Key) + (one.spare != UnityEngine.InputSystem.Key.None && listening == null ? "  или  " + Controls.Name(one.spare) : "");
                    cap.EnableInClassList("btn--on", listening == one);
                });
            }
            VisualElement back = page.AddRow("Вернуть как было", "Все клавиши станут стандартными", _ => { });
            back.Add(MakeButton("Сбросить", () => { Controls.Reset(); help.text = "Клавиши стандартные"; Refresh(); }, "btn--key"));
        }

        private void Listen(Controls.Bind bind)
        {
            listening = bind;
            listenFrame = Time.frameCount;
            Refresh();
            help.text = $"{bind.title}: нажми новую клавишу. Esc — оставить прежнюю";
        }

        // Зовёт сессия каждый кадр, пока ждём клавишу.
        public void ReadKey(UnityEngine.InputSystem.Keyboard keys)
        {
            if (Time.frameCount == listenFrame) return;
            foreach (UnityEngine.InputSystem.Controls.KeyControl key in keys.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame) continue;
                Controls.Bind bind = listening;
                if (key.keyCode == UnityEngine.InputSystem.Key.Escape) help.text = "Осталась прежняя клавиша";
                else if (!Controls.Allowed(key.keyCode)) { help.text = $"{Controls.Name(key.keyCode)} занята игрой, выбери другую"; return; }
                else
                {
                    Controls.Bind other = Controls.Set(bind.act, key.keyCode);
                    help.text = $"{bind.title}: {Controls.Name(bind.Key)}" + (other == null ? "" : $". «{other.title}» теперь на {Controls.Name(other.Key)}");
                }
                listening = null;
                Refresh();
                Focus();
                return;
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            listening = null;
            confirm.Close();
            panel?.visualTree.UnregisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            style.display = DisplayStyle.None;
            if (!DemoRun.Active) PlayerPrefs.Save();
            Closed?.Invoke();
        }

        public void ShowTab(int index)
        {
            if (index < 0 || index >= Tabs.Length) return;
            active = pages[index];
            for (int i = 0; i < Tabs.Length; i++)
            {
                pages[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
                tabs[i].Mark(i == index);
            }
            active.First();
        }

        private void Refresh()
        {
            foreach (Action action in refresh) action();
        }

        private void AddLevels(ChoiceList page)
        {
            void Apply(int level)
            {
                if (level < 0) GameOptions.SetAuto();
                else GameOptions.SetLevel(Mathf.Min(level, GameOptions.LevelNames.Length - 1));
                Refresh();
            }
            VisualElement row = page.AddRow("Качество", "Авто на ходу подбирает графику под твоё устройство, чтобы игра держала 45–50 FPS или больше. Остальное – готовые наборы",
                step => Apply(GameOptions.Auto ? Mathf.Max(-1, step - 1) : GameOptions.Level < 0 ? (step > 0 ? 0 : -1) : GameOptions.Level + step));
            Label caption = row.Q<Label>();
            refresh.Add(() => caption.text = !GameOptions.Auto && GameOptions.Level < 0 ? "Качество: своё" : "Качество");
            Button auto = MakeButton("Авто", () => Apply(-1), "quality-level");
            row.Add(auto);
            refresh.Add(() => auto.EnableInClassList("btn--on", GameOptions.Auto));
            for (int i = 0; i < GameOptions.LevelNames.Length; i++)
            {
                int level = i;
                Button button = MakeButton(GameOptions.LevelNames[i], () => Apply(level), "quality-level");
                row.Add(button);
                refresh.Add(() => button.EnableInClassList("btn--on", !GameOptions.Auto && GameOptions.Level == level));
            }
        }

        private void AddOption(ChoiceList page, GameOption option)
        {
            bool Works() => option.works == null || option.works();
            var (value, less, more) = page.AddStepper(option.title, option.hint, step =>
            {
                int next = option.Value + step;
                if (!Works() || next < 0 || next >= option.names.Length) return;
                GameOptions.Set(option, next);
                Refresh();
            }, option.id);
            refresh.Add(() =>
            {
                bool works = Works();
                value.parent.EnableInClassList("row--off", !works);
                value.text = option.ValueName;
                less.SetEnabled(works && option.Value > 0);
                more.SetEnabled(works && option.Value < option.names.Length - 1);
            });
        }

        // Размер и вид окна Unity запоминает сама.
        private void AddScreen(ChoiceList page)
        {
            FullScreenMode[] modes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
            string[] names = { "Полный", "Без рамки", "Окно" };
            int mode = 0, size = 0;
            var sizes = new List<Vector2Int>();
            // Размер окна могли поменять мышью или Alt+Enter, поэтому читаем его при каждом открытии.
            readScreen = () =>
            {
                var now = new Vector2Int(Screen.width, Screen.height);
                mode = Mathf.Max(0, Array.IndexOf(modes, Screen.fullScreenMode));
                sizes.Clear();
                sizes.AddRange(Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Append(now).Distinct().OrderBy(s => s.x * s.y));
                size = sizes.IndexOf(now);
            };
            var sizeStep = page.AddStepper("Разрешение", "Чётче всего при родном разрешении монитора", step =>
            {
                if (size + step < 0 || size + step >= sizes.Count) return;
                size += step;
                Screen.SetResolution(sizes[size].x, sizes[size].y, modes[mode]);
                Refresh();
            });
            refresh.Add(() =>
            {
                sizeStep.value.text = $"{sizes[size].x} × {sizes[size].y}";
                sizeStep.less.SetEnabled(size > 0);
                sizeStep.more.SetEnabled(size < sizes.Count - 1);
            });

            var modeStep = page.AddStepper("Режим экрана", "В окне без рамки удобнее переключаться между приложениями", step =>
            {
                if (mode + step < 0 || mode + step >= modes.Length) return;
                mode += step;
                // Окно во весь монитор спрячет заголовок за край экрана: берём размер поменьше.
                Resolution desk = Screen.currentResolution;
                while (modes[mode] == FullScreenMode.Windowed && size > 0 && (sizes[size].x >= desk.width || sizes[size].y >= desk.height)) size--;
                Screen.SetResolution(sizes[size].x, sizes[size].y, modes[mode]);
                Refresh();
            });
            refresh.Add(() =>
            {
                modeStep.value.text = names[mode];
                modeStep.less.SetEnabled(mode > 0);
                modeStep.more.SetEnabled(mode < modes.Length - 1);
            });
        }

        private void AddVolume(string title, string hint, Func<float> get, Action<float> set)
        {
            void Set(float volume)
            {
                set(Mathf.Clamp01(volume));
                Refresh();
            }
            VisualElement row = pages[Tabs.Length - 1].AddRow(title, hint, step => Set(get() + step * 0.05f));
            var slider = new Slider(0f, 1f) { fill = true };
            slider.style.width = Length.Percent(40);
            Label value = Big("", 31, Paper);
            value.style.width = 88;
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            slider.RegisterValueChangedCallback(e => Set(e.newValue));
            row.Add(slider);
            row.Add(value);
            refresh.Add(() =>
            {
                slider.SetValueWithoutNotify(get());
                value.text = $"{get() * 100f:0}%";
            });
        }
    }
}
