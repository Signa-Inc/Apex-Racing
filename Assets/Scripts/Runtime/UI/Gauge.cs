using UnityEngine;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Тахометр: ряд наклонных делений, которые растут к отсечке. Бумажные — набранные обороты, киноварь — красная зона.
    public class Gauge : VisualElement
    {
        public const float Side = 30f, Top = 20f, Tall = 62f;      // поля слева и справа, верх и высота самого длинного деления
        private const int Ticks = 46;

        private float rpm;
        private float maxRpm = 8000f;
        private float redRpm = 7000f;
        private float boost;

        public Gauge() => generateVisualContent += Draw;

        public void Set(float newRpm, float newMax, float newRed, float newBoost)
        {
            if (maxRpm == newMax && redRpm == newRed &&
                (boost == newBoost || (boost < 0.02f && newBoost < 0.02f)))
            {
                int i = 0;
                for (; i < Ticks; i++)
                {
                    float threshold = (i + 0.5f) / Ticks * newMax;
                    if ((threshold <= rpm) != (threshold <= newRpm)) break;
                }
                if (i == Ticks) return;
            }
            rpm = newRpm;
            maxRpm = newMax;
            redRpm = newRed;
            boost = newBoost;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D pen = context.painter2D;
            Vector2 size = contentRect.size;
            Plate.Draw(pen, size, UiKit.Panel);

            float room = size.x - Side * 2f - size.y * Plate.Slant, step = room / Ticks, floor = Top + Tall;
            float start = Side + (size.y - floor) * Plate.Slant;
            for (int i = 0; i < Ticks; i++)
            {
                float part = (i + 0.5f) / Ticks, tall = Mathf.Lerp(20f, Tall, part * part * 0.6f + part * 0.4f);
                bool on = part * maxRpm <= rpm, red = part * maxRpm >= redRpm;
                Color color = red ? UiKit.Accent : UiKit.Paper;
                color.a = on ? 1f : red ? 0.4f : 0.2f;
                pen.fillColor = color;
                float x = start + i * step, lean = tall * Plate.Slant, width = step * 0.56f;
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, floor));
                pen.LineTo(new Vector2(x + lean, floor - tall));
                pen.LineTo(new Vector2(x + lean + width, floor - tall));
                pen.LineTo(new Vector2(x + width, floor));
                pen.ClosePath();
                pen.Fill();
            }

            // Наддув: тонкая линия под делениями.
            if (boost < 0.02f) return;
            pen.strokeColor = UiKit.Accent;
            pen.lineWidth = 3f;
            pen.BeginPath();
            pen.MoveTo(new Vector2(start - 1f, floor + 6f));
            pen.LineTo(new Vector2(start - 1f + room * Mathf.Clamp01(boost), floor + 6f));
            pen.Stroke();
        }

        // Где стоит цифра на шкале, по доле от предела.
        public static float MarkX(float part, Vector2 size) =>
            Side + (size.y - Top - Tall) * Plate.Slant + part * (size.x - Side * 2f - size.y * Plate.Slant);
    }
}
