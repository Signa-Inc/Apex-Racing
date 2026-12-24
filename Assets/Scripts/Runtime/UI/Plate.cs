using UnityEngine;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Гоночный номер: наклонная бумажная табличка. Одна и та же в меню, на приборах и в таблице гонки.
    public class Plate : VisualElement
    {
        public const float Slant = 0.2f;           // наклон — как у курсивных цифр на ней

        private readonly Label label;
        private Color color;

        public string Text { get => label.text; set { if (label.text != value) label.text = value; } }
        public Color Paper { set { if (color == value) return; color = value; MarkDirtyRepaint(); } }
        public Color Ink { set => label.style.color = value; }

        public Plate(string text, float width, float height, float fontSize, Font font)
        {
            pickingMode = PickingMode.Ignore;
            style.width = width;
            style.height = height;
            style.flexShrink = 0f;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            color = UiKit.Paper;
            label = UiKit.Text(text, fontSize, UiKit.Ink);
            if (font != null) label.style.unityFontDefinition = FontDefinition.FromFont(font);
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(label);
            generateVisualContent += context => Draw(context.painter2D, contentRect.size, color);
        }

        public static void Draw(Painter2D pen, Vector2 size, Color color)
        {
            float lean = size.y * Slant;
            pen.fillColor = color;
            pen.BeginPath();
            pen.MoveTo(new Vector2(lean, 0f));
            pen.LineTo(new Vector2(size.x, 0f));
            pen.LineTo(new Vector2(size.x - lean, size.y));
            pen.LineTo(new Vector2(0f, size.y));
            pen.ClosePath();
            pen.Fill();
        }
    }

    // Рисунок трассы сверху, вписанный в свой прямоугольник. Точка бежит по кругу: видно направление.
    public class TrackSketch : VisualElement
    {
        private Vector2[] line;
        private bool closed;

        public TrackSketch()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            schedule.Execute(MarkDirtyRepaint).Every(33);
        }

        public void Show(TrackPath path)
        {
            closed = path != null;
            line = path == null ? new[] { new Vector2(0f, 0f), new Vector2(1f, 0f) } : new Vector2[Mathf.Min(260, path.points.Length)];
            if (path != null)
                for (int i = 0; i < line.Length; i++)
                {
                    Vector3 point = path.points[i * path.points.Length / line.Length];
                    line[i] = new Vector2(point.x, -point.z);
                }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (line == null || contentRect.width < 10f) return;
            Vector2 low = line[0], high = line[0];
            foreach (Vector2 point in line)
            {
                low = Vector2.Min(low, point);
                high = Vector2.Max(high, point);
            }
            Vector2 size = high - low, room = contentRect.size - Vector2.one * 24f;
            float scale = Mathf.Min(room.x / Mathf.Max(0.001f, size.x), room.y / Mathf.Max(0.001f, size.y));
            // Прижимаем к правому краю: там же стоит подпись.
            Vector2 Spot(int i) => new Vector2(contentRect.width - 12f - (high.x - line[i % line.Length].x) * scale, 12f + (line[i % line.Length].y - low.y + (room.y / scale - size.y) * 0.5f) * scale);
            Painter2D pen = context.painter2D;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;
            void Stroke(float width, Color color)
            {
                pen.lineWidth = width;
                pen.strokeColor = color;
                pen.BeginPath();
                pen.MoveTo(Spot(0));
                for (int i = 1; i < line.Length; i++) pen.LineTo(Spot(i));
                if (closed) pen.ClosePath();
                pen.Stroke();
            }
            Stroke(11f, new Color(0f, 0f, 0f, 0.4f));
            Stroke(5f, UiKit.Paper);
            float turn = Time.unscaledTime * 0.07f % 1f * (closed ? line.Length : 1f);
            int at = (int)turn;
            Vector2 dot = Vector2.Lerp(Spot(at), closed ? Spot(at + 1) : Spot(1), turn - at);
            pen.fillColor = UiKit.Accent;
            pen.BeginPath();
            pen.Arc(dot, 9f, 0f, 360f);
            pen.Fill();
        }
    }

    // Кнопка-табличка: киноварная — главное действие, приглушённая — остальные.
    public class PlateButton : Button
    {
        private readonly Color calm, bright;
        private bool over;

        public PlateButton(string text, System.Action click, bool main, float height = 64f) : base(click)
        {
            this.text = text;
            focusable = false;                       // Enter обрабатывает сам экран
            foreach (string old in new System.Collections.Generic.List<string>(GetClasses())) RemoveFromClassList(old);
            AddToClassList("plate");
            calm = main ? UiKit.Accent : new Color(0.925f, 0.914f, 0.886f, 0.12f);
            bright = main ? new Color(1f, 0.46f, 0.28f) : new Color(0.925f, 0.914f, 0.886f, 0.26f);
            style.height = height;
            style.fontSize = Mathf.Round(height * 0.58f);
            style.paddingLeft = style.paddingRight = Mathf.Round(height * 0.5f);
            style.color = main ? UiKit.Ink : UiKit.Paper;
            if (UiKit.Heading != null) style.unityFontDefinition = FontDefinition.FromFont(UiKit.Heading);
            RegisterCallback<PointerEnterEvent>(_ => { over = true; MarkDirtyRepaint(); });
            RegisterCallback<PointerLeaveEvent>(_ => { over = false; MarkDirtyRepaint(); });
            // Табличку рисуем раньше надписи: иначе она закрашивает собственный текст.
            generateVisualContent = (System.Action<MeshGenerationContext>)(context => Plate.Draw(context.painter2D, new Vector2(layout.width, layout.height), over ? bright : calm)) + generateVisualContent;
        }
    }

    // Крупная строка меню: выбранная лежит на бумажной табличке.
    public class BigRow : VisualElement
    {
        private readonly Plate back;
        private readonly Button button;

        public BigRow(string text, System.Action click, System.Action hover, float size = 54f)
        {
            pickingMode = PickingMode.Ignore;
            style.alignSelf = Align.FlexStart;
            back = new Plate("", 0f, size + 2f, 10f, null);
            back.style.width = StyleKeyword.Auto;
            UiKit.Place(back, left: 12f, right: 0f, top: 4f);
            Add(back);
            button = new Button(click) { text = text, focusable = false };
            foreach (string old in new System.Collections.Generic.List<string>(button.GetClasses())) button.RemoveFromClassList(old);
            button.AddToClassList("mode");
            button.style.fontSize = size;
            button.style.height = size + 10f;
            if (UiKit.Heading != null) button.style.unityFontDefinition = FontDefinition.FromFont(UiKit.Heading);
            // Только настоящее движение: список, открытый под неподвижной мышью, выбор не меняет.
            button.RegisterCallback<PointerMoveEvent>(e => { if (e.deltaPosition.sqrMagnitude > 0f && !button.ClassListContains("mode--on")) hover(); });
            Add(button);
            Mark(false);
        }

        public string Text { set => button.text = value; }

        public void Mark(bool on)
        {
            back.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            button.EnableInClassList("mode--on", on);
        }
    }
}
