using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Сюжет поверх гаража: лестница соперников, мастерская и машины. Справа — портрет и условия выбранного.
    public class StoryScreen : VisualElement
    {
        private enum Tab { Rivals, Parts, Engines, Cars }
        private static readonly string[] TabNames = { "Соперники", "Мастерская", "Моторы", "Машины" };
        private static readonly Color[] OddsColors = { Good, Good, Paper, Best, Bad };
        private const float Wide = 1200f;

        // Строка списка: табличка под выбранной, слева портрет или номер, справа состояние.
        private class Row
        {
            public VisualElement box;
            public Label title, note, state;
            public StoryEvent story;
            public int part = -1;
            public bool closed;
            public StoryCar car;
            public EngineSwap.Donor engine;
        }

        private readonly GameSession session;
        private readonly Font numberFont;
        private readonly VisualElement sheet, bar, body, left, right, portrait, facts, oddsLine, oddsBar, tabLine, stage;
        private static readonly Color Veil = new Color(0.03f, 0.032f, 0.036f, 0.86f);
        private Color dim;                              // пелена поверх гаража на остальных вкладках
        private bool previewing;                        // в гараже стоит машина, на которую смотрят, а не та, на которой едут
        private readonly ScrollView list;
        private readonly Label title, place, money, caption, who, about, forecast, oddsTitle, oddsValue;
        private readonly PlateButton go, back, shop;
        private readonly BigRow[] tabs = new BigRow[TabNames.Length];
        private readonly StoryTalk talk;
        private readonly List<Row> rows = new List<Row>();
        private Tab tab;
        private int chapter, chosen, openedFrame;

        private StoryMode Story => session.story;
        private StorySave Save => session.story.Save;
        private StoryChapter Chapter => StoryBook.Chapters[chapter];
        public bool IsOpen => style.display == DisplayStyle.Flex;

        public StoryScreen(GameSession session, Font numberFont)
        {
            this.session = session;
            this.numberFont = numberFont;
            name = "story";
            focusable = true;
            sheet = PanelSheet.Create(this);
            sheet.style.flexDirection = FlexDirection.Column;

            dim = style.backgroundColor.value;
            bar = new VisualElement();
            bar.style.flexShrink = 0f;
            sheet.Add(bar);

            // Шапка: глава и деньги.
            VisualElement head = PanelSheet.Line(bar);
            head.style.marginBottom = 12f;
            var names = new VisualElement();
            names.style.flexGrow = 1f;
            names.style.flexShrink = 1f;
            names.style.marginLeft = PanelSheet.Inset;
            head.Add(names);
            title = Big("", 76f, Paper);
            Ellipsis(title);
            names.Add(title);
            place = Text("", 21f, Soft);
            Ellipsis(place);
            names.Add(place);
            var purse = new VisualElement();
            purse.style.alignItems = Align.FlexEnd;
            purse.style.flexShrink = 0f;
            purse.style.marginLeft = 24f;
            head.Add(purse);
            money = Big("", 52f, Paper);
            purse.Add(money);
            purse.Add(Text("на счету", 18f, Soft));

            tabLine = PanelSheet.Line(bar);
            tabLine.style.marginBottom = 16f;
            tabLine.style.marginLeft = -12f;
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = new BigRow(TabNames[i], () => Show((Tab)index), () => { }, 38f);
                tabLine.Add(tabs[i]);
            }

            body = PanelSheet.Line(sheet);
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1f;
            body.style.flexShrink = 1f;
            body.style.minHeight = 0f;
            left = new VisualElement();
            left.style.minHeight = 0f;
            body.Add(left);
            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.style.flexGrow = 1f;
            list.style.minHeight = 0f;
            left.Add(list);

            // Свободное место в середине: там стоит машина, перетаскиванием её крутят.
            stage = new VisualElement { name = "story-stage" };
            stage.RegisterCallback<PointerDownEvent>(e => stage.CapturePointer(e.pointerId));
            stage.RegisterCallback<PointerUpEvent>(e => stage.ReleasePointer(e.pointerId));
            stage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (stage.HasPointerCapture(e.pointerId)) session.chaseCamera.Orbit(e.deltaPosition.x * 0.25f, e.deltaPosition.y * 0.15f, 0f);
            });
            stage.RegisterCallback<WheelEvent>(e => session.chaseCamera.Orbit(0f, 0f, Mathf.Clamp(e.delta.y, -3f, 3f) * 0.04f));
            stage.RegisterCallback<GeometryChangedEvent>(e => FrameCar());
            body.Add(stage);

            right = new VisualElement();
            right.style.flexShrink = 0f;
            body.Add(right);
            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.marginBottom = 16f;
            right.Add(top);
            portrait = new VisualElement();
            portrait.style.width = portrait.style.height = 200f;
            portrait.style.flexShrink = 0f;
            portrait.style.marginRight = 24f;
            portrait.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            Round(portrait, 4f);
            top.Add(portrait);
            var words = new VisualElement();
            words.style.flexShrink = 1f;
            words.style.flexGrow = 1f;
            words.style.justifyContent = Justify.Center;
            top.Add(words);
            caption = Big("", 52f, Paper);
            caption.style.whiteSpace = WhiteSpace.Normal;
            words.Add(caption);
            who = Text("", 20f, Soft);
            who.style.whiteSpace = WhiteSpace.Normal;
            who.style.marginTop = 4f;
            words.Add(who);
            about = Text("", 21f, Paper);
            about.style.whiteSpace = WhiteSpace.Normal;
            about.style.marginBottom = 12f;
            right.Add(about);
            facts = new VisualElement();
            right.Add(facts);

            // Сложность заезда: слово и пять делений.
            oddsTitle = Text("", 21f, Soft);
            oddsTitle.style.marginTop = 16f;
            oddsTitle.style.whiteSpace = WhiteSpace.Normal;
            right.Add(oddsTitle);
            oddsLine = PanelSheet.Line(right);
            oddsLine.name = "story-odds";
            oddsLine.style.marginTop = 4f;
            oddsValue = Big("", 34f, Paper);
            oddsValue.style.flexGrow = 1f;
            oddsLine.Add(oddsValue);
            oddsBar = new VisualElement { pickingMode = PickingMode.Ignore };
            oddsBar.style.flexDirection = FlexDirection.Row;
            oddsBar.style.flexShrink = 0f;
            for (int i = 0; i < StoryOdds.Names.Length; i++)
            {
                var step = new VisualElement();
                step.style.width = 30f;
                step.style.height = 14f;
                step.style.marginLeft = 5f;
                oddsBar.Add(step);
            }
            oddsLine.Add(oddsBar);
            forecast = Text("", 20f, Soft);
            forecast.style.whiteSpace = WhiteSpace.Normal;
            forecast.style.marginTop = 8f;
            right.Add(forecast);
            shop = new PlateButton("В мастерскую", () => Show(Tab.Parts), false, 56f) { name = "story-shop" };
            shop.style.alignSelf = Align.FlexStart;
            shop.style.marginTop = 8f;
            shop.style.marginLeft = -12f;
            right.Add(shop);

            VisualElement buttons = PanelSheet.Line(right);
            buttons.style.marginTop = 24f;
            buttons.style.marginLeft = -12f;
            go = new PlateButton("На старт", Act, true, 72f);
            go.name = "story-go";
            buttons.Add(go);
            back = new PlateButton("В меню", Close, false, 72f);
            back.style.marginLeft = 4f;
            buttons.Add(back);

            talk = new StoryTalk();
            Add(talk);
            RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.size));
        }

        // Широкий экран: условия справа от списка. Вертикальный: под ним.
        // На вкладке машин между списком и условиями стоит сама машина: пелену убираем, а под текст кладём плашки.
        private void Arrange(Vector2 size)
        {
            if (!(size.x > 1f && size.y > 1f)) return;
            bool wide = size.x > size.y && size.x >= Wide, view = tab == Tab.Cars;
            body.style.flexDirection = wide ? FlexDirection.Row : FlexDirection.Column;
            left.style.width = wide ? Length.Percent(view ? 36f : 56f) : Length.Percent(100f);
            left.style.flexGrow = wide ? 0f : 1f;
            left.style.flexShrink = 1f;
            right.style.width = wide ? Length.Percent(view ? 31f : 40f) : StyleKeyword.Auto;
            right.style.marginLeft = wide ? Length.Percent(view ? 0f : 4f) : view ? 0f : PanelSheet.Inset;
            right.style.marginTop = wide ? 0f : view ? 12f : 24f;
            title.style.fontSize = size.x > size.y ? 76f : 58f;      // в узком экране рядом стоят деньги, длинное название иначе обрезается
            float face = wide ? 200f : 150f;
            portrait.style.width = portrait.style.height = face;

            stage.style.display = view ? DisplayStyle.Flex : DisplayStyle.None;
            stage.style.flexGrow = wide ? 1f : 0f;
            stage.style.height = wide ? StyleKeyword.Auto : Length.Percent(30f);
            stage.style.flexShrink = 0f;
            // В узком экране машина сверху, под ней список.
            if (wide) stage.PlaceBehind(right);
            else stage.SendToBack();
            style.backgroundColor = view ? Color.clear : dim;
            foreach (VisualElement plate in new[] { bar, left, right })
            {
                plate.style.backgroundColor = view ? Veil : Color.clear;
                Padding(plate, view ? 16f : 0f, view ? 12f : 0f);
                Round(plate, 4f);
            }
        }

        private void FrameCar()
        {
            Rect screen = worldBound, free = stage.worldBound;
            if (tab != Tab.Cars || !IsOpen || !(screen.width > 1f) || !(free.width > 1f)) return;
            session.chaseCamera.SetShowroomArea(new Rect((free.x - screen.x) / screen.width, (free.y - screen.y) / screen.height,
                free.width / screen.width, free.height / screen.height));
        }

        // Ушли с вкладки машин: в гараже снова машина, на которой едут, а камера там же, где в меню.
        private void StopPreview()
        {
            if (!previewing) return;
            previewing = false;
            Story.Sit();
            session.menu.PlaceCar();
        }

        // --- Открыть и закрыть ---

        public void Open(int wanted)
        {
            openedFrame = Time.frameCount;
            chapter = Mathf.Clamp(wanted >= 0 && Save.ChapterOpen(wanted) ? wanted : Save.Chapter, 0, StoryBook.Chapters.Length - 1);
            BringToFront();
            style.display = DisplayStyle.Flex;
            Story.Sit();
            Show(Tab.Rivals);
            panel?.visualTree.RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.RegisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            Focus();
            Talks(wanted);
        }

        public void ShowParts() => Show(Tab.Parts);

        // Что сказать при входе: сначала разговор после заезда, потом вступление к главе.
        private void Talks(int wanted)
        {
            StoryMode.Outcome last = Story.Last;
            Story.Last = null;
            if (last != null && last.victory && last.first)
            {
                talk.Play(last.story.WonFor(Save.Sold), () =>
                {
                    // Глава пройдена: открывается следующая.
                    if (last.story == StoryBook.ChapterOf(last.story).events.Last() && Save.Chapter > chapter)
                    {
                        chapter = Save.Chapter;
                        Show(Tab.Rivals);
                    }
                    Intro();
                });
                return;
            }
            if (last != null && !last.victory && !last.story.side)
            {
                if (last.story.loan == null) Show(Tab.Parts);      // проиграл — самое время в мастерскую. Общей машине свои детали не помогут
                talk.Play(last.story.lost, null);
                return;
            }
            if (wanted > 0 && !Save.ChapterOpen(wanted)) talk.Play(new[] { new StoryLine("rita", $"Туда пока рано. Сначала {Lower(StoryBook.Chapters[Save.Chapter].place)}: {Lower(StoryBook.Chapters[Save.Chapter].crew)}") }, Intro);
            else Intro();
        }

        // Начало с маленькой буквы, имена внутри не трогаем.
        private static string Lower(string text) => char.ToLower(text[0]) + text.Substring(1);

        private void Intro()
        {
            if (Save.met.Contains(chapter)) return;
            Save.met.Add(chapter);
            Save.Write();
            talk.Play(Chapter.intro, null);
        }

        // Esc: сначала закрывает разговор, потом экран.
        public void Back()
        {
            if (talk.IsOpen) talk.Skip();
            else Close();
        }

        public void Close()
        {
            if (!IsOpen) return;
            Hide();
            Story.Leave();
            session.menu.ShowCard(true);
            session.menu.Refresh();
        }

        public void Hide()
        {
            panel?.visualTree.UnregisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.UnregisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            StopPreview();
            style.display = DisplayStyle.None;
        }

        // --- Клавиши ---

        private void Navigate(NavigationMoveEvent e)
        {
            e.StopPropagation();
            focusController.IgnoreEvent(e);
            if (talk.IsOpen)
            {
                if (e.direction == NavigationMoveEvent.Direction.Left) talk.Turn(true);
                else if (e.direction == NavigationMoveEvent.Direction.Right) talk.Turn(false);
                return;
            }
            if (e.direction == NavigationMoveEvent.Direction.Down) Choose((chosen + 1) % rows.Count, true);
            else if (e.direction == NavigationMoveEvent.Direction.Up) Choose((chosen + rows.Count - 1) % rows.Count, true);
        }

        private void Submit(NavigationSubmitEvent e)
        {
            e.StopPropagation();
            if (Time.frameCount == openedFrame) return;      // Enter, открывший экран, ничего не запускает
            if (talk.IsOpen) talk.Next();
            else Act();
        }

        // --- Списки ---

        private void Show(Tab next)
        {
            if (next != Tab.Cars) StopPreview();
            tab = next;
            if (layout.width > 1f) Arrange(layout.size);
            for (int i = 0; i < tabs.Length; i++) tabs[i].Mark(i == (int)tab);
            title.text = $"Глава {chapter + 1}. {Chapter.title}";
            place.text = Save.Finished(chapter) ? $"{Chapter.place}. {Chapter.next}" : $"{Chapter.place}. {Chapter.crew}: побед {Chapter.events.Count(Save.Won)} из {Chapter.events.Length}";
            Fill();
            int first = 0;
            if (tab == Tab.Rivals)
            {
                StoryEvent wanted = Save.NextIn(chapter);
                // Все пройдены: остаётся заезд на деньги.
                first = Mathf.Max(0, rows.FindIndex(r => r.story == (wanted ?? Chapter.side)));
            }
            else if (tab == Tab.Engines) first = Mathf.Max(0, rows.FindIndex(r => r.engine.number == Mounted));
            else if (tab == Tab.Cars) first = Mathf.Max(0, rows.FindIndex(r => r.car.id == Save.car));
            Choose(first, true);
            if (tab == Tab.Cars) stage.schedule.Execute(FrameCar);
        }

        private void Fill()
        {
            money.text = StoryMode.Money(Save.money);
            list.Clear();
            rows.Clear();
            calm.Clear();
            if (tab == Tab.Rivals)
            {
                // Пройденные и открытые главы листаются прямо в списке.
                if (chapter > 0) AddChapter(chapter - 1);
                foreach (StoryEvent one in Chapter.events)
                {
                    StoryPerson person = StoryBook.Person(one.rival);
                    bool open = Save.Open(one), won = Save.Won(one);
                    Row row = AddRow(Small(person.id), one.title, $"{person.name}{(one.others.Length > 0 ? " и ещё " + one.others.Length : "")} · {KindName(one)}");
                    row.story = one;
                    row.state.text = won ? one.deal > 0 && Save.Sold ? "Сделка" : "Победа" : open ? StoryMode.Money(Save.RewardFor(one, true)) : "Закрыто";
                    row.state.style.color = won ? Good : open ? Paper : Soft;
                    row.closed = !open;
                }
                Row side = AddRow(WorldMap.Icon("race", 44f), Chapter.side.title, "Случайный соперник, сколько угодно раз");
                side.story = Chapter.side;
                side.state.text = StoryMode.Money(Save.RewardFor(Chapter.side, true));
                if (chapter + 1 < StoryBook.Chapters.Length && Save.ChapterOpen(chapter + 1)) AddChapter(chapter + 1);
            }
            else if (tab == Tab.Parts)
            {
                for (int i = 0; i < StoryParts.All.Length; i++)
                {
                    int stage = Save.Current.stages[i], price = Save.NextPrice(i);
                    Row row = AddRow(Steps(stage), StoryParts.All[i].title, stage == 0 ? "Заводская" : $"Ступень {stage} из {StoryParts.Stages}");
                    row.part = i;
                    row.state.text = price == 0 ? stage < StoryParts.Stages ? "Позже" : "Лучше нет" : StoryMode.Money(price);
                    row.state.style.color = price == 0 ? Good : price <= Save.money ? Paper : Soft;
                }
            }
            else if (tab == Tab.Engines)
            {
                CarInfo info = CarLibrary.Find(Save.car);
                foreach (EngineSwap.Donor donor in EngineSwap.ByPower)
                {
                    int number = EngineSwap.Clean(info, donor.number);
                    bool open = number == 0 || Save.EngineOpen(number), owned = Save.HasEngine(number);
                    var plate = new Plate(donor.Power.ToString(), 72f, 44f, 26f, numberFont);
                    Row row = AddRow(plate, donor.name, number == 0 ? "Свой мотор" : donor.Info.title);
                    row.engine = donor;
                    row.closed = !open && !owned;
                    row.state.text = donor.number == Mounted ? "Стоит" : owned ? "Куплен" : open ? StoryMode.Money(EngineSwap.Price(number))
                        : EngineSwap.Chapter(number) < StoryBook.Chapters.Length ? $"Глава {EngineSwap.Chapter(number) + 1}" : "После финала";
                    row.state.style.color = owned ? Good : open && EngineSwap.Price(number) <= Save.money ? Paper : Soft;
                }
            }
            else
            {
                foreach (StoryCar one in StoryBook.Cars)
                {
                    CarInfo info = CarLibrary.Find(one.id);
                    var plate = new Plate(info.number.ToString(), 62f, 44f, 30f, numberFont);
                    bool owned = Save.Owned(one.id) != null, sale = Save.ForSale(one);
                    Row row = AddRow(plate, info.title, info.facts);
                    row.car = one;
                    row.state.text = one.id == Save.car ? "Ты едешь на ней" : owned ? "В гараже" : one.prize ? "Приз босса" : sale ? StoryMode.Money(one.price) : $"Глава {one.chapter + 1}";
                    row.state.style.color = owned ? Good : sale && one.price <= Save.money ? Paper : Soft;
                }
            }
        }

        // Номер мотора, который сейчас под капотом: у своего он тоже есть.
        private int Mounted => Save.Current.engine > 0 ? Save.Current.engine : EngineSwap.OwnOf(CarLibrary.Find(Save.car)).number;

        private void AddChapter(int index)
        {
            Row row = AddRow(WorldMap.Icon("story", 44f), $"Глава {index + 1}. {StoryBook.Chapters[index].title}", StoryBook.Chapters[index].place);
            row.part = 100 + index;                       // строка-переход
            row.state.text = Save.Finished(index) ? "Пройдена" : "Перейти";
            row.state.style.color = Soft;
        }

        private static string KindName(StoryEvent one) => one.timed ? "на время" : one.kind switch
        {
            RaceKind.Drag => "драг",
            RaceKind.Drift => "дрифт",
            _ => "гонка"
        };

        private static VisualElement Small(string person)
        {
            var face = new VisualElement { pickingMode = PickingMode.Ignore };
            face.style.width = face.style.height = 60f;
            face.style.flexShrink = 0f;
            face.style.backgroundImage = Resources.Load<Texture2D>("Story/" + person);
            face.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            Round(face, 3f);
            return face;
        }

        // Ступени детали: четыре чёрточки, купленные закрашены.
        private static VisualElement Steps(int stage)
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.width = 72f;
            for (int i = 0; i < StoryParts.Stages; i++)
            {
                var step = new VisualElement();
                step.style.width = 13f;
                step.style.height = 32f;
                step.style.marginRight = 5f;
                step.style.backgroundColor = i < stage ? Accent : new Color(0.5f, 0.5f, 0.5f, 0.4f);
                line.Add(step);
            }
            return line;
        }

        private Row AddRow(VisualElement picture, string heading, string note)
        {
            int index = rows.Count;
            var row = new Row { box = new VisualElement() };
            row.box.style.flexDirection = FlexDirection.Row;
            row.box.style.alignItems = Align.Center;
            row.box.style.height = 76f;
            row.box.style.marginBottom = 4f;
            row.box.style.flexShrink = 0f;
            Padding(row.box, 28f, 0f);
            row.box.generateVisualContent += context => { if (chosen == index) Plate.Draw(context.painter2D, row.box.layout.size, Paper); };
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.style.width = 76f;
            frame.style.flexShrink = 0f;
            frame.Add(picture);
            row.box.Add(frame);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1f;
            words.style.flexShrink = 1f;
            words.style.flexBasis = 0f;
            row.box.Add(words);
            row.title = Big(heading, 34f, Paper);
            Ellipsis(row.title);
            words.Add(row.title);
            row.note = Text(note, 18f, Soft);
            Ellipsis(row.note);
            words.Add(row.note);
            row.state = Big("", 30f, Paper);
            row.state.style.flexShrink = 0f;
            row.state.style.marginLeft = 16f;
            row.state.style.marginRight = 8f;
            row.box.Add(row.state);
            row.box.RegisterCallback<PointerDownEvent>(e =>
            {
                Choose(index, false);
                // Своя машина или уже купленный мотор берутся сразу, вторая кнопка для этого не нужна.
                if (row.car != null && Save.Owned(row.car.id) != null || row.engine != null && Save.HasEngine(EngineSwap.Clean(CarLibrary.Find(Save.car), row.engine.number))) Act();
            });
            list.Add(row.box);
            rows.Add(row);
            return row;
        }

        private readonly Dictionary<Label, Color> calm = new Dictionary<Label, Color>();

        private void Choose(int index, bool scroll)
        {
            chosen = index;
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i == chosen;
                foreach (Label label in new[] { rows[i].title, rows[i].note, rows[i].state })
                {
                    // Первый раз запоминаем обычный цвет: на бумажной табличке текст чёрный.
                    if (!calm.ContainsKey(label)) calm[label] = label.style.color.value;
                    label.style.color = on ? Ink : calm[label];
                }
                foreach (VisualElement icon in rows[i].box[0].Children())
                    if (icon.childCount == 0 && rows[i].story != null && rows[i].story.side || rows[i].part >= 100) icon.style.unityBackgroundImageTintColor = on ? Ink : Paper;
                rows[i].box.style.opacity = !rows[i].closed ? 1f : on ? 0.8f : 0.5f;
                rows[i].box.MarkDirtyRepaint();
            }
            if (scroll) list.schedule.Execute(() => { if (chosen < rows.Count) list.ScrollTo(rows[chosen].box); });
            Describe(rows[chosen]);
        }

        // --- Правая половина ---

        private void Fact(string label, string value, Color? color = null)
        {
            Label figure = AddLine(facts, label, 21f);
            figure.text = value;
            figure.style.color = color ?? Paper;
        }

        private void Describe(Row row)
        {
            facts.Clear();
            bool race = row.story != null;
            // В мастерской видно, хватит ли этой машины на следующего соперника.
            StoryEvent rival = race ? row.story : row.part >= 100 ? null : Save.NextIn(chapter);
            ShowOdds(rival, !race, row.car != null ? row.car.id : Save.car);
            portrait.style.display = row.part >= 100 || row.car != null ? DisplayStyle.None : DisplayStyle.Flex;
            // Машину, на которую смотрят, сразу ставим в гараж, даже если она ещё не куплена.
            if (row.car != null && IsOpen)
            {
                previewing = true;
                Story.Look(row.car.id);
            }
            if (race) DescribeRace(row.story);
            else if (row.part >= 100)
            {
                StoryChapter other = StoryBook.Chapters[row.part - 100];
                caption.text = other.title;
                who.text = other.place;
                about.text = other.crew;
                Ready("Перейти", true);
            }
            else if (row.part >= 0) DescribePart(row.part);
            else if (row.engine != null) DescribeEngine(row.engine);
            else DescribeCar(row.car);
        }

        private void Ready(string text, bool can)
        {
            go.text = text;
            go.SetEnabled(can);
            go.style.opacity = can ? 1f : 0.6f;
            go.style.color = can ? Ink : Paper;
        }

        private void Face(string person) => portrait.style.backgroundImage = Resources.Load<Texture2D>("Story/" + person);

        private void DescribeRace(StoryEvent one)
        {
            StoryPerson person = StoryBook.Person(one.side ? "rita" : one.rival);
            Face(person.id);
            caption.text = one.side || one.timed ? one.title : person.name;
            who.text = one.side ? "Рита находит, кто готов поспорить на деньги" : person.about;
            about.text = one.about;
            bool open = one.side || Save.Open(one);
            if (!one.side)
            {
                if (one.loan != null) Fact("Машина у всех", CarLibrary.Find(one.loan).title, Best);
                else if (!one.timed) Fact("Машина соперника", CarLibrary.Find(person.car).title);
                if (one.kind == RaceKind.Circuit) Fact("Трасса", session.CourseNamed(one.course).title);
                if (one.knockout) Fact("На вылет", "последний на круге выбывает", Bad);
                if (one.delay > 0f) Fact("Фора", $"{one.delay:0} с", Best);
            }
            if (!one.Drift && !one.side)
            {
                StoryOdds odds = Story.OddsOf(one);
                string what = one.kind == RaceKind.Drag ? new[] { "Четверть мили", "Половина мили", "Миля" }[one.length] : one.course == WorldRun.Id ? "Весь путь" : one.delay > 0f ? "Круг с форой" : "Круг";
                if (one.timed) Fact("Лимит с места", RaceHud.Time(odds.rival), Best);
                else Fact($"{what}, расчёт соперника", Seconds(odds.rival));
                Fact($"{what}, расчёт твоей машины", Seconds(odds.own), odds.own <= odds.rival ? Good : Bad);
            }
            if (one.Drift)
            {
                StoryOdds odds = Story.OddsOf(one);
                Fact(one.top > 1 ? "Очки за второе место" : "Очки соперника", DriftHud.Number(StoryOdds.Tidy(odds.rival * one.runs)));
                Fact("Твой прогноз", DriftHud.Number(StoryOdds.Tidy(odds.own * one.runs)), odds.own >= odds.rival ? Good : Bad);
            }
            Fact(Save.Won(one) ? "Награда за повтор" : "Награда", StoryMode.Money(Save.RewardFor(one, true)));
            if (one.prize != null && !Save.Won(one)) Fact("Приз", CarLibrary.Find(one.prize).title, Best);
            if (!open) forecast.text = "Сначала победи предыдущего соперника";
            Ready("На старт", open);
        }

        private static string Seconds(float time) => time.ToString("0.00", RussianNumbers) + " с";
        private static readonly System.Globalization.CultureInfo RussianNumbers = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");

        // Сложность — для машины на экране, со всеми её деталями и настройками.
        private void ShowOdds(StoryEvent one, bool ahead, string car)
        {
            DisplayStyle shown = one != null ? DisplayStyle.Flex : DisplayStyle.None;
            oddsTitle.style.display = oddsLine.style.display = forecast.style.display = shown;
            shop.style.display = DisplayStyle.None;
            if (one == null) return;
            oddsTitle.text = one.timed ? "Круг на время" : ahead ? $"Следующий соперник, {StoryBook.Person(one.rival).name}. Сложность заезда" : "Сложность заезда";
            float behind = Behind(one, car, out StoryOdds odds);
            bool weak = behind > 0f;                        // эта машина медленнее соперника: зовём в мастерскую
            int grade = (odds ?? Story.OddsOf(one, car)).grade;
            oddsValue.text = StoryOdds.Names[grade];
            forecast.style.color = weak ? Bad : Soft;
            int spent = 0;
            if (weak && car == Save.car && tab == Tab.Rivals) Save.Advise(one, car, out spent);
            shop.style.display = spent > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            oddsValue.style.color = OddsColors[grade];
            for (int i = 0; i < oddsBar.childCount; i++) oddsBar[i].style.backgroundColor = i <= grade ? OddsColors[grade] : new Color(0.5f, 0.5f, 0.5f, 0.4f);
            forecast.text = "Рита: " + (weak ? Shortfall(one, car, odds, behind) : Hint(one, car));
        }

        // На сколько секунд эта машина медленнее соперника по расчёту. 0 — не медленнее, или сравнивать нечего.
        private float Behind(StoryEvent one, string car, out StoryOdds odds)
        {
            odds = null;
            if (one.side || one.loan != null || one.Drift) return 0f;
            odds = Story.OddsOf(one, car);
            return Mathf.Max(0f, odds.own - odds.rival);
        }

        // Чего не хватает и что это даст: сколько машина проедет с деталями на деньги, что уже есть.
        private string Shortfall(StoryEvent one, string car, StoryOdds odds, float behind)
        {
            string lead = $"эта машина медленнее на {Seconds(behind)}";
            int[] stages = Save.Advise(one, car, out int spent);
            if (spent == 0) return lead + ". Денег на детали пока нет: заработай на подработке или возьми машину сильнее";
            StorySave.OwnedCar own = Save.Owned(car);
            if (own == null) return $"{lead}. Купи детали в мастерской, на счету {StoryMode.Money(Save.money)}";
            int[] was = own.stages;
            own.stages = stages;
            float better = Story.OddsOf(one, car).own;
            own.stages = was;
            string parts = string.Join(", ", Enumerable.Range(0, stages.Length).Where(i => stages[i] > was[i]).Select(i => StoryParts.All[i].title.ToLower()));
            return $"{lead}. Поставь за {StoryMode.Money(spent)} {parts}, станет {Seconds(better)}";
        }

        // car — машина, на которую игрок сейчас смотрит, даже если она ещё не куплена.
        private string Hint(StoryEvent one, string car)
        {
            if (one.side) return "подберу соперника под твою машину";
            if (one.loan != null) return "машины у всех одинаковые, всё решат руки";
            StoryOdds odds = Story.OddsOf(one, car);
            if (one.Drift) return odds.own >= odds.rival ? "обычно ты набираешь больше. Держи связку" : "обычно ты набираешь меньше. Нужен хороший заезд, здесь важнее руки";
            float ahead = odds.rival / odds.own - 1f;
            if (ahead > 0.01f) return "по расчёту эта машина быстрее. Главное – не ошибись";
            if (ahead >= -0.01f) return "по расчёту машины равны, всё решат руки";
            bool part = car == Save.car && Enumerable.Range(0, StoryParts.All.Length).Any(i => Save.NextPrice(i) is int price && price > 0 && price <= Save.money);
            return part ? $"эта машина пока медленнее. На счету {StoryMode.Money(Save.money)} Поставь деталь, станет легче" : "эта машина пока медленнее. Нужны детали или машина посильнее";
        }

        private void DescribePart(int index)
        {
            StoryPart part = StoryParts.All[index];
            CarInfo info = CarLibrary.Find(Save.car);
            Face("rita");
            caption.text = part.title;
            who.text = $"Для {info.title}";
            about.text = part.about;
            int stage = Save.Current.stages[index], price = Save.NextPrice(index);
            CarSpec now = Save.SpecOf(info.id, false);
            Fact("Сейчас", part.shows(now));
            int rating = StoryParts.Rating(now);
            if (price == 0)
            {
                Fact("Рейтинг машины", rating.ToString());
                Ready(stage < StoryParts.Stages ? "После главы" : "Уже лучшая", false);
                return;
            }
            float[] next = Array.ConvertAll(Save.Current.stages, s => (float)s);
            next[index] = stage + 1;
            CarSpec better = StoryParts.Road(info, next, Save.Current.engine).Build(info.Stock);
            Fact($"Ступень {stage + 1}", part.shows(better), Good);
            int after = StoryParts.Rating(better);
            Fact("Рейтинг машины", after > rating ? $"{rating}, станет {after}" : rating.ToString());
            Fact("Цена", StoryMode.Money(price), price <= Save.money ? Paper : Bad);
            Ready(price <= Save.money ? "Поставить" : "Не хватает денег", price <= Save.money);
        }

        private void DescribeEngine(EngineSwap.Donor donor)
        {
            CarInfo info = CarLibrary.Find(Save.car);
            int number = EngineSwap.Clean(info, donor.number);
            Face("rita");
            caption.text = donor.name;
            who.text = number == 0 ? $"Родной мотор {info.title}" : $"С машины {donor.Info.title}";
            about.text = number == 0 ? "Свой мотор всегда ждёт на полке: вернуть его можно бесплатно" : "Ступени доработки переходят на новый мотор. Звук, вес и характер будут его";
            CarSpec now = Save.SpecOf(info.id, false);
            CarSpec next = StoryParts.Road(info, Array.ConvertAll(Save.Current.stages, s => (float)s), number).Build(info.Stock);
            bool mounted = donor.number == Mounted;
            float power = now.engine.PeakPower(out _), better = next.engine.PeakPower(out _);
            Fact("Мощность", mounted ? $"{power:0} л.с." : $"{power:0}, станет {better:0} л.с.", mounted ? Paper : better >= power ? Good : Bad);
            Fact("Масса машины", mounted ? $"{now.body.mass:0} кг" : $"{now.body.mass:0}, станет {next.body.mass:0} кг");
            int rating = StoryParts.Rating(now), after = StoryParts.Rating(next);
            Fact("Рейтинг машины", mounted || after == rating ? rating.ToString() : $"{rating}, станет {after}");
            if (mounted)
            {
                Ready("Уже стоит", false);
                return;
            }
            if (Save.HasEngine(number))
            {
                Ready("Поставить", true);
                return;
            }
            int price = EngineSwap.Price(number);
            Fact("Цена", StoryMode.Money(price), price <= Save.money ? Paper : Bad);
            bool open = Save.EngineOpen(number);
            Ready(!open ? "Пока не продаётся" : price <= Save.money ? "Купить и поставить" : "Не хватает денег", open && price <= Save.money);
        }

        private void DescribeCar(StoryCar one)
        {
            CarInfo info = CarLibrary.Find(one.id);
            StorySave.OwnedCar owned = Save.Owned(one.id);
            Face("rita");
            caption.text = info.title;
            who.text = info.facts;
            StoryEvent gift = StoryBook.Events.FirstOrDefault(e => e.prize == one.id);
            CarSpec spec = owned != null ? Save.SpecOf(one.id, false) : gift == null ? info.Stock
                : StoryParts.Road(info, StoryParts.Even(gift.prizeStage)).Build(info.Stock);
            about.text = owned != null ? "Детали остаются на той машине, на которую их поставили" : one.prize ? "Не продаётся. Её отдаёт босс, когда проиграет" : "Приедет заводской, детали покупаются отдельно";
            Fact("Мотор на кольце", $"{spec.engine.PeakPower(out _):0} л.с.");
            Fact("Масса", $"{spec.body.mass:0} кг");
            Fact("Рейтинг", StoryParts.Rating(spec).ToString());
            if (owned != null)
            {
                Ready(one.id == Save.car ? "Уже за рулём" : "Сесть за руль", one.id != Save.car);
                return;
            }
            bool sale = Save.ForSale(one);
            if (sale) Fact("Цена", StoryMode.Money(one.price), one.price <= Save.money ? Paper : Bad);
            Ready(!sale ? "Не продаётся" : one.price <= Save.money ? "Купить" : "Не хватает денег", sale && one.price <= Save.money);
        }

        // --- Главное действие ---

        private void Act()
        {
            if (talk.IsOpen || !go.enabledSelf) return;
            Row row = rows[chosen];
            if (row.story != null)
            {
                StoryEvent one = row.story;
                // Проигравшему во второй раз то же самое не рассказывают.
                bool told = heard.Contains(one.id) || Save.Won(one);
                heard.Add(one.id);
                StoryLine[] words = told ? null : one.BeforeFor(Save.Sold);
                if (one.deal > 0 && Save.deal == 0 && !Save.Won(one)) talk.Play(words, () => talk.Ask(one.offer, "Взять деньги", "Ехать честно", take => Answer(one, take)));
                else if (words == null || words.Length == 0) Start(one);
                else talk.Play(words, () => Start(one));
                return;
            }
            if (row.part >= 100)
            {
                chapter = row.part - 100;
                Show(Tab.Rivals);
                Intro();
                return;
            }
            int keep = chosen;
            if (row.part >= 0)
            {
                if (!Save.BuyPart(row.part)) return;
            }
            else if (row.engine != null)
            {
                if (!Save.PutEngine(row.engine.number)) return;
            }
            else if (Save.Owned(row.car.id) != null) Save.car = row.car.id;
            else if (!Save.BuyCar(row.car)) return;
            Save.Write();
            Story.Sit();
            Fill();
            Choose(keep, false);
        }

        // Марк предложил деньги за проигрыш.
        private void Answer(StoryEvent one, bool take)
        {
            if (take) Save.TakeDeal(one);
            else Save.deal = 2;
            Save.Write();
            if (take) Show(Tab.Rivals);
            talk.Play(take ? one.taken : one.refused, take ? null : () => Start(one));
        }

        private readonly HashSet<string> heard = new HashSet<string>();

        private void Start(StoryEvent one) => Story.Begin(one);
    }

    // Разговор: портрет, имя и одна реплика за раз. Enter — дальше.
    public class StoryTalk : VisualElement
    {
        private readonly VisualElement face;
        private readonly Label who, text, count;
        private readonly VisualElement answers;
        private readonly BigRow[] choice = new BigRow[2];
        private Action<bool> decide;                 // ждём ответа на вопрос
        private bool first;                          // выбран левый ответ
        private StoryLine[] lines;
        private Action after;
        private int at;

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public StoryTalk()
        {
            Place(this, 0f, 0f, 0f, 0f);
            style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.8f);
            style.justifyContent = Justify.FlexEnd;
            style.display = DisplayStyle.None;
            RegisterCallback<PointerDownEvent>(e => { if (decide == null) Next(); e.StopPropagation(); });
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = SolidPanel;
            box.style.marginLeft = box.style.marginRight = 72f;
            box.style.marginBottom = 72f;
            Padding(box, 32f, 28f);
            Round(box, 4f);
            Add(box);
            face = new VisualElement { pickingMode = PickingMode.Ignore };
            face.style.width = face.style.height = 240f;
            face.style.flexShrink = 0f;
            face.style.marginRight = 36f;
            face.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            Round(face, 4f);
            box.Add(face);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1f;
            words.style.flexShrink = 1f;
            box.Add(words);
            who = Big("", 44f, Accent);
            words.Add(who);
            text = Text("", 30f, Paper);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginTop = 8f;
            text.style.minHeight = 116f;
            words.Add(text);
            answers = new VisualElement();
            answers.style.flexDirection = FlexDirection.Row;
            answers.style.flexWrap = Wrap.Wrap;
            answers.style.marginLeft = -12f;
            answers.style.display = DisplayStyle.None;
            for (int i = 0; i < choice.Length; i++)
            {
                bool one = i == 0;
                choice[i] = new BigRow("", () => { Turn(one); Next(); }, () => Turn(one), 40f);
                choice[i].style.marginRight = 12f;
                answers.Add(choice[i]);
            }
            words.Add(answers);
            count = Text("", 18f, Soft);
            count.style.marginTop = 12f;
            words.Add(count);
            RegisterCallback<GeometryChangedEvent>(e =>
            {
                bool wide = e.newRect.width >= e.newRect.height;
                face.style.width = face.style.height = wide ? 240f : 170f;
                text.style.fontSize = wide ? 30f : 27f;
            });
        }

        public void Play(StoryLine[] talk, Action then)
        {
            lines = talk;
            after = then;
            at = 0;
            if (lines == null || lines.Length == 0)
            {
                Skip();
                return;
            }
            style.display = DisplayStyle.Flex;
            BringToFront();
            Tell();
        }

        // Вопрос с двумя ответами. Случайно ответить нельзя: выбирают стрелками и Enter или мышью.
        public void Ask(StoryLine line, string yes, string no, Action<bool> answer)
        {
            Play(new[] { line }, null);
            decide = answer;
            choice[0].Text = yes;
            choice[1].Text = no;
            answers.style.display = DisplayStyle.Flex;
            count.text = "← → выбрать    Enter ответить    Esc подумать ещё";
            Turn(false);
        }

        public void Turn(bool left)
        {
            if (decide == null) return;
            first = left;
            choice[0].Mark(first);
            choice[1].Mark(!first);
        }

        private void Tell()
        {
            StoryPerson person = StoryBook.Person(lines[at].who);
            face.style.backgroundImage = Resources.Load<Texture2D>("Story/" + person.id);
            who.text = person.name;
            text.text = lines[at].text;
            count.text = $"{at + 1} из {lines.Length}    Enter дальше    Esc пропустить";
        }

        public void Next()
        {
            if (!IsOpen) return;
            if (decide != null)
            {
                Action<bool> answer = decide;
                bool yes = first;
                Skip();
                answer(yes);
                return;
            }
            if (++at < lines.Length) Tell();
            else Skip();
        }

        public void Skip()
        {
            style.display = DisplayStyle.None;
            decide = null;
            answers.style.display = DisplayStyle.None;
            Action then = after;
            after = null;
            then?.Invoke();
        }
    }
}
