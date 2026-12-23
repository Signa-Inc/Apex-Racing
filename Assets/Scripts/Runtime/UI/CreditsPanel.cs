using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    public class CreditsPanel : VisualElement
    {
        private readonly GameSession session;
        private readonly ScrollView list;
        public bool IsOpen => style.display == DisplayStyle.Flex;

        public CreditsPanel(GameSession session, Font numberFont)
        {
            this.session = session;
            name = "credits";
            VisualElement sheet = PanelSheet.Create(this, 1160);
            PanelSheet.Heading(sheet, "Авторы");
            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.style.minHeight = 0;
            list.style.flexShrink = 1;
            list.contentContainer.style.paddingRight = 16;
            sheet.Add(list);

            Section("Машины");
            Credit("Nissan Silvia S15", "Ddiaz Design", "CC BY-NC-SA 4.0");
            Credit("Nissan Skyline GT-R R34", "vecarz", "CC BY 4.0");
            Credit("Toyota Supra Mk4", "Black Snow", "CC BY 4.0");
            Credit("BMW M5 E34", "temich", "CC BY-NC 4.0");
            Credit("Porsche 911 Carrera 4S", "Karol Miklas", "CC BY-SA 4.0");
            Credit("Toyota AE86 Trueno", "Martin Trafas", "CC BY 4.0");
            Credit("Mazda RX-7 VeilSide", "Ddiaz Design", "CC BY-NC-SA 4.0");
            Credit("Nissan GT-R R35", "Автор не указан в файле");
            Credit("BMW M5 F90", "RES1N", "CC BY 4.0");
            Credit("ВАЗ-2107", "Aslan", "CC BY 4.0");
            Credit("Ford Mustang Shelby GT500", "Jiaxing", "CC BY 4.0");
            Credit("Porsche 911 GT3", "Ddiaz Design", "CC BY 4.0");
            Credit("Ferrari F40", "Ddiaz Design", "CC BY 4.0");
            Credit("Apex Vanta", "Построена кодом для этой игры, GPT 6.3 Astra");
            Credit("Bugatti Chiron", "ALIEEEN", "CC BY 4.0");
            Credit("Ferrari LaFerrari", "Ddiaz Design", "CC BY 4.0");
            Credit("Lamborghini Revuelto", "ALIEEEN", "CC BY 4.0");
            Credit("Koenigsegg Gemera", "Desiccated_Lemon", "CC BY 4.0");
            Credit("McLaren P1", "David & 3D", "Sketchfab Standard");
            Credit("Audi Sport quattro S1", "chwashere123", "CC BY 4.0");
            Credit("Pagani Zonda Revolucion", "Ddiaz Design", "CC BY-NC-SA 4.0");
            Credit("BMW M2 в потоке", "Outlaw Games", "CC BY-NC 4.0");
            Credit("Mercedes G63 в потоке", "Ddiaz Design", "CC BY-NC-SA 4.0");

            Section("Город, трасса и гараж");
            Credit("Небо, предметы и часть текстур", "Poly Haven", "CC0");
            Credit("Фасады, асфальт, плитка и листва", "ambientCG", "CC0");
            Credit("Витрины, реклама, комнаты за окнами и наклейки", "Нарисованы в Gemini");

            Section("Звук");
            Credit("Записи моторов", "markeasting, engine-audio", "MIT");
            Credit("Удары по предметам", "Kenney", "CC0");
            Credit("Удары машин", "Stunt Rally 3 и авторы freesound", "CC BY");
            Credit("Шины, ветер, турбины и сигналы", "Синтезированы для игры");
            Credit("Отклики выхлопа", "engine-sim, © 2022 Ange Yaghi", "MIT");

            Section("Шрифты");
            Credit("Sofia Sans и Russo One", "SIL Open Font License");
            Section("Движок");
            Credit("Unity 6", "Universal Render Pipeline");

            VisualElement footer = PanelSheet.Line(sheet);
            footer.AddToClassList("sheet-footer");
            Label note = Text("Игра сделана для себя и портфолио. Часть моделей нельзя использовать в коммерческих проектах.", 17, Soft);
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.flexShrink = 1;
            note.style.flexGrow = 1;
            note.style.marginRight = 32;
            footer.Add(note);
            Button back = MakeButton("Назад (Esc)", Close, "btn--main");
            back.style.width = 196;
            back.style.flexShrink = 0;
            footer.Add(back);
        }

        private void Section(string title)
        {
            Label label = Big(title, 30, Paper);
            if (list.contentContainer.childCount > 0) label.style.marginTop = 20;
            label.style.marginBottom = 4;
            list.Add(label);
        }

        private void Credit(string work, string author, string license = "")
        {
            VisualElement row = PanelSheet.Line(list);
            row.AddToClassList("credit-line");
            Cell(work, 48, Paper);
            Cell(author, 32, Paper);
            Cell(license, 20, Soft, true);

            void Cell(string text, int width, Color color, bool right = false)
            {
                Label cell = Text(text, 19, color);
                cell.style.width = Length.Percent(width);
                cell.style.whiteSpace = WhiteSpace.Normal;
                if (right) cell.style.unityTextAlign = TextAnchor.MiddleRight;
                else cell.style.paddingRight = 16;
                row.Add(cell);
            }
        }

        public void Open()
        {
            session.menu.ShowCard(false);
            style.display = DisplayStyle.Flex;
            BringToFront();
            list.scrollOffset = Vector2.zero;
            list.Focus();
        }

        public void Close()
        {
            style.display = DisplayStyle.None;
            session.menu.ShowCard(true);
        }
    }
}
