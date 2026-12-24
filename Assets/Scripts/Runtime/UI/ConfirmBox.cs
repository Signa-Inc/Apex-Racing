using System;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Вопрос перед тем, что нельзя отменить. Ничего не случится, пока не нажмут именно эту кнопку.
    public class ConfirmBox : VisualElement
    {
        private readonly Label title, text;
        private readonly PlateButton yes;
        private Action accepted;

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public ConfirmBox()
        {
            name = "confirm";
            Place(this, 0f, 0f, 0f, 0f);
            style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.9f);
            style.justifyContent = Justify.Center;
            style.alignItems = Align.Center;
            style.display = DisplayStyle.None;
            var box = new VisualElement();
            box.style.width = 820f;
            box.style.maxWidth = Length.Percent(88f);
            Add(box);
            title = Big("", 72f, Paper);
            title.style.whiteSpace = WhiteSpace.Normal;
            box.Add(title);
            text = Text("", 24f, Soft);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginTop = 12f;
            box.Add(text);
            var line = new VisualElement();
            line.style.flexDirection = FlexDirection.Row;
            line.style.marginTop = 32f;
            line.style.marginLeft = -12f;
            box.Add(line);
            line.Add(new PlateButton("Отмена", Close, true, 72f) { name = "confirm-no" });
            yes = new PlateButton("", Accept, false, 72f) { name = "confirm-yes" };
            yes.style.marginLeft = 4f;
            line.Add(yes);
        }

        public void Ask(string question, string details, string button, Action then)
        {
            title.text = question;
            text.text = details;
            yes.text = button;
            accepted = then;
            style.display = DisplayStyle.Flex;
            BringToFront();
        }

        private void Accept()
        {
            Action then = accepted;
            Close();
            then?.Invoke();
        }

        public void Close()
        {
            accepted = null;
            style.display = DisplayStyle.None;
        }
    }
}
