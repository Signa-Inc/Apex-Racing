using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Штурман: показывает, какой поворот или трамплин впереди и сколько до него метров.
    public class RallyHud : MonoBehaviour
    {
        public GameSession session;
        private VisualElement root, area, box, arrow;
        private Label title, distance;
        private Rally.Note note;
        private float timer;

        private void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            area = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(area, left: 0f, right: 0f, top: 32f);
            area.style.alignItems = Align.Center;
            root.Insert(0, area);

            box = Card();
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.paddingLeft = 20f;
            box.style.paddingRight = 24f;
            area.Add(box);
            arrow = new VisualElement();
            arrow.style.width = arrow.style.height = 64f;
            arrow.style.marginRight = 18f;
            arrow.generateVisualContent += Draw;
            box.Add(arrow);
            var words = new VisualElement();
            box.Add(words);
            title = Big("", 44f, Paper);
            distance = Text("", 22f, Soft);
            words.Add(title);
            words.Add(distance);
            box.style.display = DisplayStyle.None;
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.1f;
            Arrange();
            float speed = session.car.Body.linearVelocity.magnitude, meters = 0f;
            bool shown = !GameOptions.Clean && session.Driving && session.Place == Area.Rally && speed > 4f
                         && session.rally.Next(session.car.transform.position, Mathf.Clamp(speed * 5f, 60f, 230f), out note, out meters);
            box.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            title.text = note.side == 0 ? "Трамплин" : (note.side < 0 ? "Левый " : "Правый ") + Words[note.grade - 1];
            distance.text = $"через {Mathf.Max(0f, Mathf.Round(meters / 10f) * 10f):0} м";
            arrow.MarkDirtyRepaint();
        }

        // Всё, что стоит сверху по центру: штурман, под ним счёт заноса и сообщения, ниже отсчёт.
        // На узком экране боковые панели занимают всю ширину, поэтому центр начинается под ними.
        private void Arrange()
        {
            DriftHud drift = GetComponent<DriftHud>();
            RaceHud race = GetComponent<RaceHud>();
            drift.PlaceRun(session.hud.MeterBottom > 1f ? session.hud.MeterBottom + 12f : 32f);
            float top = 32f;
            if (root.layout.width < 1500f) top = Mathf.Max(top, Mathf.Max(session.hud.PanelsBottom, Mathf.Max(drift.PanelsBottom, race.PanelsBottom)) + 16f);
            area.style.top = top;
            float next = session.Place == Area.Rally ? top + 114f : top;
            drift.MoveTo(next, session.race.Kind != RaceKind.None && session.race.Kind != RaceKind.Drift);
            race.PlaceCenter(next + 158f);
        }

        private static readonly string[] Words = { "разворот", "крутой", "средний", "пологий", "быстрый", "лёгкий" };
        private static readonly float[] Angles = { 165f, 125f, 95f, 65f, 42f, 24f };

        // Стрелка гнётся так же, как дорога. Красная — тормозить, жёлтая — внимание, белая — можно не сбрасывать.
        private void Draw(MeshGenerationContext context)
        {
            Painter2D pen = context.painter2D;
            pen.lineWidth = 8f;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;
            if (note.side == 0)
            {
                pen.strokeColor = Bad;
                pen.BeginPath();
                pen.MoveTo(new Vector2(6f, 52f));
                pen.BezierCurveTo(new Vector2(22f, 52f), new Vector2(26f, 24f), new Vector2(36f, 24f));
                pen.LineTo(new Vector2(38f, 52f));
                pen.LineTo(new Vector2(58f, 52f));
                pen.Stroke();
                return;
            }
            pen.strokeColor = note.grade <= 2 ? Accent : note.grade <= 4 ? Bad : Paper;
            float angle = Angles[note.grade - 1] * Mathf.Deg2Rad, length = 40f, radius = Mathf.Min(18f, length / angle);
            // Считаем стрелку от нуля, потом ставим её посередине квадрата.
            var points = new System.Collections.Generic.List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, -14f) };
            Vector2 place = points[1];
            float turn = 0f;
            for (int i = 0; i < 16; i++)
            {
                turn += angle / 16f;
                place += new Vector2(Mathf.Sin(turn) * note.side, -Mathf.Cos(turn)) * (radius * angle / 16f);
                points.Add(place);
            }
            var ahead = new Vector2(Mathf.Sin(turn) * note.side, -Mathf.Cos(turn));
            place += ahead * 12f;
            points.Add(place);
            var across = new Vector2(-ahead.y, ahead.x);
            Vector2 low = place, high = place;
            foreach (Vector2 p in points) { low = Vector2.Min(low, p); high = Vector2.Max(high, p); }
            Vector2 shift = new Vector2(32f, 32f) - (low + high) * 0.5f;
            pen.BeginPath();
            pen.MoveTo(points[0] + shift);
            for (int i = 1; i < points.Count; i++) pen.LineTo(points[i] + shift);
            pen.Stroke();
            pen.BeginPath();
            pen.MoveTo(place + shift - ahead * 11f + across * 11f);
            pen.LineTo(place + shift);
            pen.LineTo(place + shift - ahead * 11f - across * 11f);
            pen.Stroke();
        }
    }
}
