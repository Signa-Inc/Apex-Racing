using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Одинаковая шкала у обеих настроек. Пунктир остаётся различимым и без цвета.
    public class PowerChart : VisualElement
    {
        public static readonly Color PowerColor = Paper;
        public static readonly Color TorqueColor = new Color(0.54f, 0.75f, 0.84f);
        private const float StartRpm = 1000;
        private const int Divisions = 4;
        private readonly Label[] rpmLabels = new Label[Divisions + 1], loadLabels = new Label[Divisions + 1];
        private readonly Label comparison;
        private EngineSpec current, other;
        private float endRpm, top;

        public PowerChart()
        {
            pickingMode = PickingMode.Ignore;
            VisualElement legend = PanelSheet.Line(this);
            legend.style.height = 36;
            legend.Add(Text("Мощность, л.с.", 17, PowerColor));
            Label torque = Text("Момент, Н·м", 17, TorqueColor);
            torque.style.marginLeft = 24;
            legend.Add(torque);
            for (int i = 0; i <= Divisions; i++)
            {
                rpmLabels[i] = Tick(TextAnchor.MiddleCenter);
                loadLabels[i] = Tick(TextAnchor.MiddleRight);
            }
            comparison = Text("", 16, Soft);
            Ellipsis(comparison);
            Place(comparison, left: 0, right: 80, bottom: 0);
            Add(comparison);
            Label unit = Text("об/мин", 16, Soft);
            Place(unit, right: 0, bottom: 0);
            Add(unit);
            RegisterCallback<GeometryChangedEvent>(_ => PlaceTicks());
            generateVisualContent += Draw;
        }

        private Label Tick(TextAnchor align)
        {
            Label label = Big("", 17, Soft);
            label.style.position = Position.Absolute;
            label.style.unityTextAlign = align;
            label.style.height = 24;
            Add(label);
            return label;
        }

        private Rect Plot => Rect.MinMaxRect(44, 48, contentRect.width - 24, contentRect.height - 52);

        private void PlaceTicks()
        {
            Rect plot = Plot;
            if (!(plot.width > 0 && plot.height > 0)) return;
            for (int i = 0; i <= Divisions; i++)
            {
                float part = (float)i / Divisions;
                rpmLabels[i].style.left = plot.x + plot.width * part - 24;
                rpmLabels[i].style.top = plot.yMax + 2;
                rpmLabels[i].style.width = 48;
                loadLabels[i].style.left = 0;
                loadLabels[i].style.top = plot.yMax - plot.height * part - 12;
                loadLabels[i].style.width = 36;
            }
        }

        public void Show(EngineSpec engine, EngineSpec compareWith, string setupName = null)
        {
            current = engine;
            other = compareWith;
            comparison.text = setupName == null ? "Пунктир · сравнение" : $"Пунктир · {setupName}";
            endRpm = Mathf.Ceil(Mathf.Max(current.limiterRpm, other.limiterRpm) / 1000) * 1000;
            float peak = Mathf.Max(current.PeakPower(out _), other.PeakPower(out _),
                current.PeakTorque(), other.PeakTorque());
            float step = peak <= 400 ? 25 : peak <= 1000 ? 50 : 100;
            top = Mathf.Ceil(peak * 1.04f / (step * Divisions)) * step * Divisions;
            for (int i = 0; i <= Divisions; i++)
            {
                float part = (float)i / Divisions;
                rpmLabels[i].text = Mathf.Lerp(StartRpm, endRpm, part).ToString("0");
                loadLabels[i].text = (top * part).ToString("0");
            }
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect plot = Plot;
            if (current == null || plot.width < 80 || plot.height < 40) return;
            Painter2D pen = context.painter2D;
            pen.lineJoin = LineJoin.Round;
            pen.lineWidth = 1;
            pen.strokeColor = Hairline;
            pen.BeginPath();
            for (int i = 0; i <= Divisions; i++)
            {
                float part = (float)i / Divisions;
                float x = plot.x + plot.width * part, y = plot.y + plot.height * part;
                pen.MoveTo(new Vector2(plot.x, y));
                pen.LineTo(new Vector2(plot.xMax, y));
                pen.MoveTo(new Vector2(x, plot.y));
                pen.LineTo(new Vector2(x, plot.yMax));
            }
            pen.Stroke();

            float limit = X(current.limiterRpm);
            pen.strokeColor = new Color(Accent.r, Accent.g, Accent.b, 0.7f);
            pen.lineWidth = 2;
            pen.BeginPath();
            pen.MoveTo(new Vector2(limit, plot.y));
            pen.LineTo(new Vector2(limit, plot.yMax));
            pen.Stroke();

            Curve(other, true, true);
            Curve(other, false, true);
            Vector2 torque = Curve(current, false, false);
            Vector2 power = Curve(current, true, false);
            Peak(torque, TorqueColor);
            Peak(power, PowerColor);

            float X(float rpm) => plot.x + plot.width * Mathf.InverseLerp(StartRpm, endRpm, rpm);

            Vector2 Curve(EngineSpec engine, bool powerCurve, bool dashed)
            {
                Color color = powerCurve ? PowerColor : TorqueColor;
                if (dashed) color.a = 0.54f;
                pen.strokeColor = color;
                pen.lineWidth = dashed ? 1.5f : 3;
                pen.BeginPath();
                Vector2 peak = new Vector2(0, float.MaxValue);
                int samples = Mathf.CeilToInt((X(engine.limiterRpm) - plot.x) / 2);
                for (int i = 0; i <= samples; i++)
                {
                    float rpm = Mathf.Lerp(StartRpm, engine.limiterRpm, (float)i / samples);
                    float value = powerCurve ? engine.PowerAt(rpm) : engine.TorqueAt(rpm);
                    var point = new Vector2(X(rpm), plot.yMax - plot.height * value / top);
                    if (point.y < peak.y) peak = point;
                    if (i == 0 || dashed && i % 6 < 2) pen.MoveTo(point);
                    else pen.LineTo(point);
                }
                pen.Stroke();
                return peak;
            }

            void Peak(Vector2 point, Color color)
            {
                pen.fillColor = Ink;
                pen.strokeColor = color;
                pen.lineWidth = 3;
                pen.BeginPath();
                pen.Arc(point, 5, 0, 360);
                pen.Fill();
                pen.Stroke();
            }
        }
    }
}
