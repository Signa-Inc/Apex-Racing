using UnityEngine;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Кирпичики интерфейса, общие для приборов и экрана настройки.
    public static class UiKit
    {
        // Графит и бумага стартового листа. Киноварь — только выбор, главное действие и красная зона.
        public static readonly Color Ink = new Color(0.055f, 0.059f, 0.067f);
        public static readonly Color Paper = new Color(0.925f, 0.914f, 0.886f);
        public static readonly Color Panel = new Color(0.055f, 0.059f, 0.067f, 0.78f);
        public static readonly Color SolidPanel = new Color(0.063f, 0.067f, 0.075f, 0.97f);
        public static readonly Color Raised = new Color(0.925f, 0.914f, 0.886f, 0.08f);
        public static readonly Color Hairline = new Color(0.925f, 0.914f, 0.886f, 0.12f);
        public static readonly Color Soft = new Color(0.925f, 0.914f, 0.886f, 0.68f);
        public static readonly Color Accent = new Color(1f, 0.33f, 0.13f);
        // Как на гоночном хронометраже: лиловый — рекорд, зелёный — лучше, жёлтый — хуже.
        public static readonly Color Best = new Color(0.76f, 0.55f, 1f);
        public static readonly Color Good = new Color(0.42f, 0.85f, 0.55f);
        public static readonly Color Bad = new Color(0.96f, 0.79f, 0.24f);

        public static Font Heading { get; set; }    // узкий курсив с одинаковой шириной цифр

        // Крупный текст и числа.
        public static Label Big(string text, float size, Color color)
        {
            Label label = Text(text, size, color);
            if (Heading != null) label.style.unityFontDefinition = FontDefinition.FromFont(Heading);
            return label;
        }

        // Тень под текстом, который лежит прямо на картинке.
        public static void Shade(Label label) => label.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 6f, color = new Color(0f, 0f, 0f, 0.7f) };

        // Затемнение, которое сходит на нет: слева направо, снизу вверх и обратно.
        public static VisualElement Scrim(bool acrossX, bool fromEnd, float strength)
        {
            var texture = new Texture2D(acrossX ? 32 : 1, acrossX ? 1 : 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int i = 0; i < 32; i++)
            {
                float part = i / 31f, dark = Mathf.SmoothStep(0f, 1f, fromEnd ? part : 1f - part) * strength;
                texture.SetPixel(acrossX ? i : 0, acrossX ? 0 : i, new Color(Ink.r, Ink.g, Ink.b, dark));
            }
            texture.Apply();
            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.style.position = Position.Absolute;
            scrim.style.backgroundImage = texture;
            scrim.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            return scrim;
        }

        public static Label Text(string text, float size, Color color)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
            Padding(label, 0f, 0f);
            return label;
        }

        // Длинный текст заканчивается многоточием, а не вылезает за панель.
        public static void Ellipsis(VisualElement element)
        {
            element.style.overflow = Overflow.Hidden;
            element.style.textOverflow = TextOverflow.Ellipsis;
            element.style.whiteSpace = WhiteSpace.NoWrap;
        }

        public static void CenterRow(Label label, float top, float height)
        {
            label.style.position = Position.Absolute;
            label.style.left = label.style.right = 0f;
            label.style.top = top;
            label.style.height = height;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        public static VisualElement Card()
        {
            var box = new VisualElement();
            box.style.backgroundColor = Panel;
            Round(box, 4f);
            Padding(box, 18f, 14f);
            return box;
        }

        public static Button MakeButton(string text, System.Action click, string extraClass = null)
        {
            var button = new Button(click) { text = text };
            foreach (string old in new System.Collections.Generic.List<string>(button.GetClasses())) button.RemoveFromClassList(old);
            button.AddToClassList("btn");
            if (extraClass != null) button.AddToClassList(extraClass);
            return button;
        }

        public static Label AddLine(VisualElement box, string name, float size = 18f)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginTop = row.style.marginBottom = 3f;
            Label title = Text(name, size, Soft);
            title.style.flexShrink = 0f;
            title.style.marginRight = 12f;
            row.Add(title);
            Label value = Text("", size, Paper);
            // На всю свободную ширину: ячейка впритык к тексту из-за округления обрезала имя.
            value.style.flexGrow = 1f;
            value.style.unityTextAlign = TextAnchor.UpperRight;
            value.style.flexShrink = 1f;
            Ellipsis(value);
            row.Add(value);
            box.Add(row);
            return value;
        }

        public static Label Chip(string text)
        {
            Label chip = Text(text, 17f, Paper);
            Padding(chip, 14f, 8f);
            chip.style.marginRight = 8f;
            Round(chip, 3f);
            return chip;
        }

        public static void PaintChip(Label chip, bool enabled, bool active)
        {
            chip.style.backgroundColor = active ? Accent : Panel;
            chip.style.color = active ? Ink : enabled ? Paper : new Color(0.925f, 0.914f, 0.886f, 0.36f);
        }

        public static void Place(VisualElement element, float? left = null, float? right = null, float? top = null, float? bottom = null)
        {
            element.style.position = Position.Absolute;
            if (left.HasValue) element.style.left = left.Value;
            if (right.HasValue) element.style.right = right.Value;
            if (top.HasValue) element.style.top = top.Value;
            if (bottom.HasValue) element.style.bottom = bottom.Value;
        }

        public static void Padding(VisualElement element, float horizontal, float vertical)
        {
            element.style.paddingLeft = element.style.paddingRight = horizontal;
            element.style.paddingTop = element.style.paddingBottom = vertical;
        }

        public static void Round(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = radius;
        }
    }
}
