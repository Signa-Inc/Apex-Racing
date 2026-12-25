using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Карта мира на весь экран: рельеф, дороги, где стоит машина и что где начинается.
    // Слева список мест. Выбрал — карта подъезжает к нему, а дальше можно поставить метку или сразу перенестись.
    public class WorldMap : VisualElement
    {
        public static readonly Rect Land = new Rect(290f - 2048f, 320f - 2048f, 4096f, 4096f);     // какую землю показывает картинка рельефа

        private class Row
        {
            public MapPlace place;
            public VisualElement box, icon, pin, pinIcon;
            public Label title, far;
        }

        private readonly GameSession session;
        private readonly VisualElement picture, roads, pins, sheet, list, details, shade;
        private readonly Label about, record, hint;
        private readonly PlateButton lead, jump;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<(Label label, Vector2 place)> names = new List<(Label, Vector2)>();
        private Vector2 middle, wantedMiddle;           // точка мира в середине свободной части экрана
        private float zoom, wantedZoom;                 // точек экрана на метр
        private int chosen, openedFrame;
        private bool wide = true;

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public WorldMap(GameSession session)
        {
            this.session = session;
            name = "world-map";
            focusable = true;
            Place(this, 0f, 0f, 0f, 0f);
            style.backgroundColor = new Color(0.075f, 0.085f, 0.09f);
            style.display = DisplayStyle.None;

            picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.style.position = Position.Absolute;
            picture.style.backgroundImage = Resources.Load<Texture2D>("Map/relief");
            picture.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            Add(picture);
            roads = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(roads, 0f, 0f, 0f, 0f);
            roads.generateVisualContent += DrawRoads;
            Add(roads);
            pins = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(pins, 0f, 0f, 0f, 0f);
            Add(pins);
            // Названия районов лежат под значками мест.
            foreach ((string text, Vector2 place) in session.districts.Select(d => (d.title, new Vector2(d.place.x, d.place.z))))
            {
                // Тёмная подложка: на светлых кварталах города белые буквы иначе не читаются.
                Label label = Big(text, 26f, Paper);
                label.style.position = Position.Absolute;
                label.style.backgroundColor = new Color(0.03f, 0.035f, 0.04f, 0.62f);
                label.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
                Padding(label, 12f, 3f);
                Round(label, 3f);
                pins.Add(label);
                names.Add((label, place));
            }

            shade = Scrim(true, false, 0.94f);
            Add(shade);
            sheet = new VisualElement { pickingMode = PickingMode.Ignore };
            sheet.style.position = Position.Absolute;
            Add(sheet);
            Label heading = PanelSheet.Heading(sheet, "Карта");
            heading.style.marginLeft = 12f;
            list = new VisualElement();
            sheet.Add(list);
            foreach (MapPlace place in session.Places) AddPlace(place);

            details = new VisualElement();
            details.style.marginTop = 20f;
            details.style.marginLeft = 12f;
            sheet.Add(details);
            about = Text("", 20f, Paper);
            about.style.whiteSpace = WhiteSpace.Normal;
            about.style.minHeight = 52f;
            details.Add(about);
            record = Text("", 18f, Soft);
            record.style.marginTop = 4f;
            Ellipsis(record);
            details.Add(record);
            VisualElement buttons = PanelSheet.Line(details);
            buttons.style.marginTop = 20f;
            buttons.style.marginLeft = -12f;
            lead = new PlateButton("Поставить метку", Lead, true, 60f);
            buttons.Add(lead);
            jump = new PlateButton("Перенестись", Jump, false, 60f);
            buttons.Add(jump);

            hint = Text("", 18f, Paper);
            hint.style.position = Position.Absolute;
            hint.style.backgroundColor = Panel;
            Padding(hint, 16f, 9f);
            Round(hint, 3f);
            Add(hint);

            RegisterCallback<GeometryChangedEvent>(e => Arrange(e.newRect.size));
            RegisterCallback<WheelEvent>(e =>
            {
                Vector2 at = ToWorld(e.localMousePosition);
                wantedZoom = Mathf.Clamp(wantedZoom * Mathf.Pow(1.18f, -Mathf.Clamp(e.delta.y, -3f, 3f)), Whole * 0.9f, 1.6f);
                // Точка под указателем остаётся под ним.
                wantedMiddle = Keep(at - (at - wantedMiddle) * (zoom / wantedZoom));
                e.StopPropagation();
            });
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this) this.CapturePointer(e.pointerId); });
            RegisterCallback<PointerUpEvent>(e => this.ReleasePointer(e.pointerId));
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!this.HasPointerCapture(e.pointerId)) return;
                middle = wantedMiddle = Keep(middle + new Vector2(-e.deltaPosition.x, e.deltaPosition.y) / zoom);
                Redraw();
            });
            schedule.Execute(Glide).Every(16);
        }

        private void AddPlace(MapPlace place)
        {
            int index = rows.Count;
            var row = new Row { place = place, box = new VisualElement() };
            row.box.style.flexDirection = FlexDirection.Row;
            row.box.style.alignItems = Align.Center;
            Padding(row.box, 14f, 0f);
            row.box.generateVisualContent += context => { if (chosen == index) Plate.Draw(context.painter2D, row.box.layout.size, Paper); };
            row.icon = Icon(place.icon, 32f);
            row.icon.style.marginRight = 14f;
            row.icon.style.marginLeft = 6f;
            row.box.Add(row.icon);
            row.title = Big(place.title, 34f, Paper);
            row.title.style.flexGrow = 1f;
            row.title.style.flexShrink = 1f;
            Ellipsis(row.title);
            row.box.Add(row.title);
            row.far = Text("", 18f, Soft);
            row.far.style.marginLeft = 12f;
            row.far.style.marginRight = 10f;
            row.box.Add(row.far);
            row.box.RegisterCallback<PointerDownEvent>(e => { Choose(index, true); e.StopPropagation(); });
            list.Add(row.box);

            // Значок на самой карте.
            row.pin = new VisualElement();
            row.pin.style.position = Position.Absolute;
            row.pin.style.alignItems = Align.Center;
            row.pin.style.justifyContent = Justify.Center;
            row.pin.generateVisualContent += context => DrawPin(context.painter2D, row.pin.layout.size, chosen == index);
            row.pinIcon = Icon(place.icon, 28f);
            row.pinIcon.style.unityBackgroundImageTintColor = Ink;
            row.pin.Add(row.pinIcon);
            row.pin.RegisterCallback<PointerDownEvent>(e => { Choose(index, false); e.StopPropagation(); });
            pins.Add(row.pin);
            rows.Add(row);
        }

        public static VisualElement Icon(string icon, float size)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.style.width = element.style.height = size;
            element.style.flexShrink = 0f;
            element.style.backgroundImage = Resources.Load<Texture2D>("Map/" + icon);
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            return element;
        }

        // --- Открыть и закрыть ---

        public void Open()
        {
            openedFrame = Time.frameCount;
            style.display = DisplayStyle.Flex;
            BringToFront();
            Vector3 car = Here;
            int near = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                float far = Vector3.Distance(rows[i].place.position, car);
                rows[i].far.text = Distance(far);
                if (far < Vector3.Distance(rows[near].place.position, car)) near = i;
            }
            int target = System.Array.IndexOf(session.Places, session.Target);
            chosen = -1;
            Choose(target >= 0 ? target : near, false);
            zoom = 0f;                          // размер окна мог поменяться: показать всё заново
            hint.text = $"{Controls.Name(Act.Map)} закрыть    ↑↓ выбрать    Enter {(session.InGarageMenu ? "поехать" : "поставить метку")}    Колесо масштаб";
            if (layout.width > 1f)
            {
                Arrange(layout.size);
                ShowAll();
            }
            panel?.visualTree.RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.RegisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            Focus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel?.visualTree.UnregisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            panel?.visualTree.UnregisterCallback<NavigationSubmitEvent>(Submit, TrickleDown.TrickleDown);
            style.display = DisplayStyle.None;
            session.MapClosed();
        }

        private Vector3 Here => session.car.transform.position;

        public static string Distance(float meters) => meters < 950f ? $"{Mathf.Round(meters / 10f) * 10f:0} м" : $"{meters / 1000f:0.0} км".Replace('.', ',');

        private void Navigate(NavigationMoveEvent e)
        {
            if (e.direction == NavigationMoveEvent.Direction.Down) Choose((chosen + 1) % rows.Count, true);
            else if (e.direction == NavigationMoveEvent.Direction.Up) Choose((chosen + rows.Count - 1) % rows.Count, true);
            e.StopPropagation();
            focusController.IgnoreEvent(e);
        }

        private void Submit(NavigationSubmitEvent e)
        {
            e.StopPropagation();
            if (Time.frameCount != openedFrame) Lead();
        }

        // Метка на миникарте и расстояние до неё: доехать можно самому.
        private void Lead()
        {
            if (session.InGarageMenu)          // из меню ехать ещё не на чем: сразу ставим машину на дорогу
            {
                Jump();
                return;
            }
            MapPlace place = rows[chosen].place;
            session.Target = session.Target == place ? null : place;
            Close();
        }

        private void Jump()
        {
            MapPlace place = rows[chosen].place;
            Close();
            session.JumpTo(place);
        }

        private void Choose(int index, bool fly)
        {
            if (chosen == index && !fly) return;
            int before = chosen;
            chosen = index;
            MapPlace place = rows[index].place;
            foreach (int i in new[] { before, index })
            {
                if (i < 0) continue;
                bool on = i == chosen;
                rows[i].title.style.color = on ? Ink : Paper;
                rows[i].far.style.color = on ? Ink : Soft;
                rows[i].icon.style.unityBackgroundImageTintColor = on ? Ink : Paper;
                rows[i].pinIcon.style.unityBackgroundImageTintColor = Ink;
                rows[i].box.MarkDirtyRepaint();
                rows[i].pin.MarkDirtyRepaint();
            }
            rows[index].pin.BringToFront();
            about.text = place.about;
            TrackRecord best = place.course == null ? null : TrackRecords.Load(session.race.RecordOf(place.course));
            record.text = place.course != null ? $"{place.course.Length / 1000f:0.0} км".Replace('.', ',') + (best == null ? ", рекорда пока нет" : $", рекорд {RaceHud.Time(best.time)}")
                : place.kind == RaceKind.Drift && session.drift.BestRun > 0f ? $"Рекорд {DriftHud.Number(session.drift.BestRun)}" : " ";
            lead.text = session.InGarageMenu ? "Поехать сюда" : session.Target == place ? "Убрать метку" : "Поставить метку";
            jump.style.display = session.InGarageMenu ? DisplayStyle.None : DisplayStyle.Flex;
            if (fly)
            {
                wantedZoom = Mathf.Max(wantedZoom, 0.42f);
                wantedMiddle = Keep(new Vector2(place.position.x, place.position.z));
            }
            roads.MarkDirtyRepaint();
        }

        // --- Расстановка ---

        // Свободная часть экрана: справа от списка, а в вертикальном окне над ним.
        private Vector2 Center => wide ? new Vector2((layout.width + 460f) * 0.5f, layout.height * 0.5f) : new Vector2(layout.width * 0.5f, layout.height * 0.215f);
        private float Whole => wide ? Mathf.Min((layout.width - 500f) / 3500f, layout.height / 3700f) : Mathf.Min(layout.width / 3500f, layout.height * 0.42f / 3700f);

        private Vector2 ToScreen(Vector2 world) => Center + new Vector2(world.x - middle.x, middle.y - world.y) * zoom;
        private Vector2 ToScreen(Vector3 world) => ToScreen(new Vector2(world.x, world.z));
        private Vector2 ToWorld(Vector2 screen) => middle + new Vector2(screen.x - Center.x, Center.y - screen.y) / zoom;
        private static Vector2 Keep(Vector2 world) => new Vector2(Mathf.Clamp(world.x, Land.xMin + 300f, Land.xMax - 300f), Mathf.Clamp(world.y, Land.yMin + 300f, Land.yMax - 300f));

        private void ShowAll()
        {
            zoom = wantedZoom = Whole;
            middle = wantedMiddle = Land.center;
            Redraw();
        }

        private void Arrange(Vector2 size)
        {
            if (!(size.x > 1f && size.y > 1f)) return;
            if (wide != size.x > size.y) zoom = 0f;      // экран повернули: показываем всю карту заново
            wide = size.x > size.y;
            float height = wide ? Mathf.Min(46f, (size.y - 430f) / rows.Count) : 50f;
            foreach (Row row in rows)
            {
                row.box.style.height = height;
                row.title.style.fontSize = Mathf.Min(34f, height * 0.74f);
            }
            sheet.style.left = 44f;
            sheet.style.width = wide ? 440f : size.x - 88f;
            sheet.style.top = wide ? 40f : StyleKeyword.Auto;
            sheet.style.bottom = wide ? StyleKeyword.Auto : 96f;
            shade.style.left = 0f;
            shade.style.top = 0f;
            shade.style.bottom = 0f;
            shade.style.width = wide ? 760f : size.x;
            shade.style.display = wide ? DisplayStyle.Flex : DisplayStyle.None;
            sheet.style.backgroundColor = wide ? Color.clear : SolidPanel;
            Padding(sheet, wide ? 0f : 20f, wide ? 0f : 20f);
            hint.style.left = 44f;
            hint.style.bottom = 32f;
            if (zoom <= 0f) ShowAll();
            Redraw();
        }

        private void Glide()
        {
            if (!IsOpen || zoom <= 0f) return;
            bool still = Mathf.Abs(wantedZoom / zoom - 1f) < 0.002f && (wantedMiddle - middle).sqrMagnitude < 0.2f;
            if (still) return;
            float step = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f);
            zoom = Mathf.Lerp(zoom, wantedZoom, step);
            middle = Vector2.Lerp(middle, wantedMiddle, step);
            Redraw();
        }

        private void Redraw()
        {
            if (zoom <= 0f) return;
            Vector2 corner = ToScreen(new Vector2(Land.xMin, Land.yMax));
            picture.style.left = corner.x;
            picture.style.top = corner.y;
            picture.style.width = picture.style.height = Land.width * zoom;
            foreach (Row row in rows)
            {
                Vector2 spot = ToScreen(row.place.position);
                row.pin.style.width = 58f;
                row.pin.style.height = 62f;
                row.pin.style.paddingBottom = 14f;
                row.pin.style.left = spot.x - 29f;
                row.pin.style.top = spot.y - 62f;
            }
            foreach ((Label label, Vector2 place) in names)
            {
                Vector2 spot = ToScreen(place);
                label.style.left = spot.x;
                label.style.top = spot.y;
            }
            roads.MarkDirtyRepaint();
        }

        // --- Рисунок ---

        private static void DrawPin(Painter2D pen, Vector2 size, bool on)
        {
            // Наклонная табличка, как гоночный номер, с остриём внизу: оно стоит точно на месте старта.
            float bottom = size.y - 14f, lean = bottom * Plate.Slant;
            pen.fillColor = on ? Accent : Paper;
            pen.strokeColor = Ink;
            pen.lineWidth = 3f;
            pen.BeginPath();
            pen.MoveTo(new Vector2(lean, 2f));
            pen.LineTo(new Vector2(size.x - 2f, 2f));
            pen.LineTo(new Vector2(size.x - lean, bottom));
            pen.LineTo(new Vector2(size.x * 0.5f + 7f, bottom));
            pen.LineTo(new Vector2(size.x * 0.5f, size.y - 1f));
            pen.LineTo(new Vector2(size.x * 0.5f - 7f, bottom));
            pen.LineTo(new Vector2(2f, bottom));
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();
        }

        private static readonly Color Edge = new Color(0.03f, 0.035f, 0.04f, 0.85f), Asphalt = new Color(0.925f, 0.914f, 0.886f, 0.85f), Gravel = new Color(0.86f, 0.66f, 0.42f, 0.9f);

        private void DrawRoads(MeshGenerationContext context)
        {
            if (zoom <= 0f) return;
            Painter2D pen = context.painter2D;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;
            City city = session.city;
            Course shown = chosen >= 0 ? rows[chosen].place.course : null;
            float street = Mathf.Max(2f, City.RoadHalf * 2f * zoom);
            foreach (float x in city.xs) Line(new Vector3(x, 0f, city.zs[0]), new Vector3(x, 0f, city.zs[city.zs.Length - 1]));
            foreach (float z in city.zs) Line(new Vector3(city.xs[0], 0f, z), new Vector3(city.xs[city.xs.Length - 1], 0f, z));
            Line(new Vector3(City.LinkFrom, 0f, City.LinkZ), new Vector3(city.xs[0], 0f, City.LinkZ));

            for (int pass = 0; pass < 2; pass++)
            {
                foreach (TrackPath path in session.links) Trace(path, pass == 0 ? Edge : Asphalt, pass == 0 ? 3f : 0f);
                foreach (Course course in session.courses)
                    if (!course.InCity) Trace(course.path, pass == 0 ? Edge : course.Dirt ? Gravel : Asphalt, pass == 0 ? 3f : 0f);
                Trace(session.dragway, pass == 0 ? Edge : Asphalt, pass == 0 ? 3f : 0f);
                Trace(session.driftCourse.Path, pass == 0 ? Edge : Asphalt, pass == 0 ? 3f : 0f);
            }
            // Выбранная трасса светится киноварью.
            TrackPath bright = shown != null ? shown.path : chosen >= 0 && rows[chosen].place.kind == RaceKind.Drift ? session.driftCourse.Path : chosen >= 0 && rows[chosen].place.kind == RaceKind.Drag ? session.dragway : null;
            if (bright != null)
            {
                Trace(bright, Edge, 5f);
                Trace(bright, Accent, 1.5f);
            }

            // Метка и пунктир до неё.
            Vector2 me = ToScreen(Here);
            if (!session.InGarageMenu)
            {
                if (session.Target != null)
                {
                    Vector2 to = ToScreen(session.Target.position), way = (to - me).normalized;
                    pen.strokeColor = Accent;
                    pen.lineWidth = 3f;
                    for (float d = 26f; d < Vector2.Distance(me, to) - 8f; d += 18f)
                    {
                        pen.BeginPath();
                        pen.MoveTo(me + way * d);
                        pen.LineTo(me + way * (d + 8f));
                        pen.Stroke();
                    }
                }
                // Призрак лучшего круга.
                if (session.race.Trial != null && session.race.ghost.gameObject.activeSelf)
                {
                    pen.fillColor = MiniMap.Ghost;
                    pen.strokeColor = Ink;
                    pen.lineWidth = 3f;
                    pen.BeginPath();
                    pen.Arc(ToScreen(session.race.ghost.transform.position), 9f, 0f, 360f);
                    pen.ClosePath();
                    pen.Fill();
                    pen.Stroke();
                }
                Vector3 look = session.car.transform.forward;
                Vector2 ahead = new Vector2(look.x, -look.z).normalized, side = new Vector2(-ahead.y, ahead.x);
                pen.fillColor = Accent;
                pen.strokeColor = Ink;
                pen.lineWidth = 3f;
                pen.BeginPath();
                pen.MoveTo(me + ahead * 19f);
                pen.LineTo(me - ahead * 14f + side * 13f);
                pen.LineTo(me - ahead * 7f);
                pen.LineTo(me - ahead * 14f - side * 13f);
                pen.ClosePath();
                pen.Fill();
                pen.Stroke();
            }

            void Line(Vector3 from, Vector3 to)
            {
                pen.strokeColor = new Color(Asphalt.r, Asphalt.g, Asphalt.b, 0.55f);
                pen.lineWidth = street;
                pen.BeginPath();
                pen.MoveTo(ToScreen(from));
                pen.LineTo(ToScreen(to));
                pen.Stroke();
            }

            void Trace(TrackPath path, Color color, float more)
            {
                int step = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(6f, 3f / zoom) / path.spacing)), count = path.points.Length;
                pen.strokeColor = color;
                pen.lineWidth = Mathf.Max(2.6f, path.width * zoom) + more;
                pen.BeginPath();
                pen.MoveTo(ToScreen(path.points[0]));
                for (int i = step; i < count; i += step) pen.LineTo(ToScreen(path.points[i]));
                if (path.open) pen.LineTo(ToScreen(path.points[count - 1]));
                else pen.ClosePath();
                pen.Stroke();
            }
        }
    }

    // Подсказка внизу экрана, пока машина стоит на метке.
    public class PlacePrompt : VisualElement
    {
        private readonly GameSession session;
        private readonly VisualElement icon;
        private readonly Label title, call;
        private MapPlace shown;

        public PlacePrompt(GameSession session)
        {
            this.session = session;
            name = "place-prompt";
            pickingMode = PickingMode.Ignore;
            Place(this, left: 0f, right: 0f, bottom: 44f);
            // В вертикальном окне внизу стоят миникарта и приборы, поэтому подсказка выше них.
            RegisterCallback<GeometryChangedEvent>(e => style.bottom = panel != null && panel.visualTree.layout.height > panel.visualTree.layout.width ? 410f : 44f);
            style.alignItems = Align.Center;
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = SolidPanel;
            Round(box, 4f);
            Padding(box, 24f, 14f);
            Add(box);
            icon = WorldMap.Icon("race", 52f);
            icon.style.marginRight = 20f;
            icon.style.unityBackgroundImageTintColor = Accent;
            box.Add(icon);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            box.Add(words);
            title = Big("", 40f, Paper);
            words.Add(title);
            call = Text("", 20f, Soft);
            words.Add(call);
            style.visibility = Visibility.Hidden;
            schedule.Execute(Refresh).Every(80);
        }

        private void Refresh()
        {
            MapPlace here = session.markers == null ? null : session.markers.Here;
            if (here == shown) return;
            shown = here;
            style.visibility = here == null ? Visibility.Hidden : Visibility.Visible;
            if (here == null) return;
            title.text = here.title;
            call.text = $"Нажми Enter, чтобы {here.Call}";
            icon.style.backgroundImage = Resources.Load<Texture2D>("Map/" + here.icon);
        }
    }
}
