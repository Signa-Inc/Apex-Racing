using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Мультиплеер. Сети пока нет: здесь имя гонщика и его лучшие результаты, которые потом уйдут в общую таблицу.
    public class OnlinePanel : VisualElement
    {
        private readonly GameSession session;
        private readonly ScrollView list;
        private readonly TextField player;
        public bool IsOpen => style.display == DisplayStyle.Flex;

        public OnlinePanel(GameSession session)
        {
            this.session = session;
            name = "online";
            VisualElement sheet = PanelSheet.Create(this);
            PanelSheet.Heading(sheet, "Мультиплеер");
            Label about = Text("Пока что здесь хранятся твои рекорды. Позже можно будет ездить по карте вместе со всеми и соревноваться", 21, Soft);
            about.style.whiteSpace = WhiteSpace.Normal;
            about.style.marginLeft = PanelSheet.Inset;
            about.style.maxWidth = 900;
            about.style.flexShrink = 0;
            sheet.Add(about);

            VisualElement line = PanelSheet.Line(sheet);
            line.style.marginLeft = PanelSheet.Inset;
            line.style.marginTop = 24;
            line.style.marginBottom = 16;
            line.style.flexShrink = 0;
            Label caption = Big("Имя гонщика", 34, Paper);
            caption.style.marginRight = 24;
            line.Add(caption);
            player = new TextField { maxLength = RecordBook.NameLength, name = "player-name" };
            player.AddToClassList("name-field");
            player.style.width = 360;
            line.Add(player);

            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.style.minHeight = 0;
            list.style.flexShrink = 1;
            list.style.flexGrow = 1;
            list.style.marginLeft = PanelSheet.Inset;
            list.style.maxWidth = 1240;
            list.contentContainer.style.paddingRight = 16;
            sheet.Add(list);

            VisualElement footer = PanelSheet.Line(sheet);
            footer.AddToClassList("sheet-footer");
            footer.Add(new PlateButton("Назад", Close, true));
        }

        private void Fill()
        {
            list.Clear();
            Label title = Big($"Твои рекорды, {(GameOptions.Arcade ? "аркада" : "реализм")}", 40, Paper);
            title.style.marginBottom = 4;
            list.Add(title);
            foreach (Course course in session.courses) Add(course.title, RecordBook.Lap, course.id);
            for (int i = 0; i < DragRace.Lengths.Length; i++) Add("Драг, " + DragRace.LengthNames[i], RecordBook.Drag, DragRace.LengthIds[i]);
            Add("Дрифт-трасса", RecordBook.Drift, "drift");
        }

        private void Add(string place, string mode, string course)
        {
            RecordEntry best = RecordBook.Store.Top(mode, course, GameOptions.Arcade, 1).FirstOrDefault();
            VisualElement row = PanelSheet.Line(list);
            row.AddToClassList("credit-line");
            Cell(place, 34, Paper);
            Cell(best == null ? "–" : CarLibrary.Find(best.car).title, 40, best == null ? Soft : Paper);
            Cell(best == null ? "–:––" : mode == RecordBook.Drift ? DriftHud.Number(best.value) : mode == RecordBook.Drag ? $"{best.value:0.00} с".Replace('.', ',') : RaceHud.Time(best.value), 26, best == null ? Soft : Best, true);

            void Cell(string text, int width, Color color, bool right = false)
            {
                Label cell = Text(text, 21, color);
                cell.style.width = Length.Percent(width);
                Ellipsis(cell);
                if (right) cell.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(cell);
            }
        }

        public void Open()
        {
            session.menu.ShowCard(false);
            player.SetValueWithoutNotify(RecordBook.Player);
            Fill();
            style.display = DisplayStyle.Flex;
            BringToFront();
        }

        public void Close()
        {
            if (!IsOpen) return;
            RecordBook.Player = player.value;
            style.display = DisplayStyle.None;
            session.menu.ShowCard(true);
        }
    }
}
