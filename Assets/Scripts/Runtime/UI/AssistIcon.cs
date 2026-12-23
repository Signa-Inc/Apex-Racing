using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Помощник на экране езды: картинка вместо слова. Светится, пока работает, тусклая и перечёркнутая — выключен.
    public class AssistIcon : VisualElement
    {
        private const float Size = 54f;
        private readonly VisualElement picture, strike, fill;
        private int shown = -1;

        public AssistIcon(string icon)
        {
            name = "assist-" + icon;
            pickingMode = PickingMode.Ignore;
            style.width = style.height = Size;
            style.marginRight = 8f;
            style.overflow = Overflow.Hidden;
            Round(this, 4f);
            fill = new VisualElement();                 // остаток азота поднимается снизу
            Place(fill, 0f, 0f, null, 0f);
            fill.style.backgroundColor = new Color(0.32f, 0.62f, 1f, 0.55f);
            fill.style.height = 0f;
            Add(fill);
            picture = new VisualElement();
            Place(picture, 7f, 7f, 7f, 7f);
            picture.style.backgroundImage = Resources.Load<Texture2D>("Hud/" + icon);
            picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            Add(picture);
            strike = new VisualElement();
            Place(strike, 5f, 5f, Size * 0.5f - 1.5f);
            strike.style.height = 3f;
            strike.style.backgroundColor = Soft;
            strike.style.rotate = new Rotate(-45f);
            Add(strike);
        }

        public void Show(bool enabled, bool active, float level = -1f, bool exists = true)
        {
            if (level >= 0f) fill.style.height = Length.Percent(Mathf.Clamp01(level) * 100f);
            int state = (enabled ? 1 : 0) + (active ? 2 : 0) + (exists ? 4 : 0) + GameOptions.AssistIcons * 8;
            if (state == shown) return;
            shown = state;
            bool visible = exists && (GameOptions.AssistIcons == 2 || GameOptions.AssistIcons == 1 && active);
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            style.backgroundColor = active ? Accent : Panel;
            picture.style.unityBackgroundImageTintColor = active ? Ink : enabled ? Paper : new Color(Paper.r, Paper.g, Paper.b, 0.34f);
            strike.style.display = enabled || active ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
