using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Фоторежим: время стоит, камера летает свободно, а снимок сохраняется в папку «Изображения» крупнее экрана.
    public class PhotoMode : MonoBehaviour
    {
        public GameSession session;
        public Volume volume;                  // свой слой обработки: размытие фона, цвет, зерно

        public bool IsOpen { get; private set; }
        public string LastFile { get; private set; }

        private const float Reach = 60f;       // м, дальше от машины не улететь
        private static readonly (string name, float contrast, float saturation, float warmth, float grain)[] Filters =
        {
            ("Обычный", 0f, 0f, 0f, 0f), ("Плёнка", 8f, -14f, 12f, 0.35f), ("Холодный", 10f, -8f, -22f, 0f), ("Яркий", 14f, 24f, 4f, 0f), ("Ч/Б", 18f, -100f, 0f, 0.3f)
        };

        private Camera view;
        private VisualElement screen, panel, list;
        private Label message;
        private readonly System.Collections.Generic.List<Action> refresh = new System.Collections.Generic.List<Action>();
        private Button[] filterButtons, timeButtons;
        private Action closed;
        private float yaw, pitch, roll, zoom, blurPower, focus, bright, contrast, saturation, warmth, edges, grain, messageLeft;
        private int filter;
        private bool wasFree, wasFrozen;
        private int wasTime;
        private Vector3 start;

        // Время должно уже стоять. После закрытия вызывается done.
        public void Open(Action done)
        {
            if (IsOpen) return;
            IsOpen = true;
            closed = done;
            view = session.chaseCamera.GetComponent<Camera>();
            wasFree = session.chaseCamera.Free;
            wasFrozen = CarVisual.Frozen;
            wasTime = session.dayTime.Current;
            session.chaseCamera.Free = true;
            session.chaseCamera.visual.InsideView = false;
            CarVisual.Frozen = true;
            session.driver.enabled = false;
            Time.timeScale = 0f;
            view.nearClipPlane = 0.06f;
            start = Subject;
            Vector3 angles = view.transform.eulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
            zoom = Mathf.Clamp(view.fieldOfView, 12f, 90f);
            roll = blurPower = bright = edges = focus = 0f;
            if (screen == null) Build();
            screen.style.display = DisplayStyle.Flex;
            panel.style.display = DisplayStyle.Flex;
            screen.BringToFront();
            messageLeft = 0f;
            UseFilter(0);
            volume.enabled = true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            volume.enabled = false;
            screen.style.display = DisplayStyle.None;
            session.chaseCamera.Free = wasFree;
            CarVisual.Frozen = wasFrozen;
            if (session.dayTime.Current != wasTime) session.dayTime.Choose(wasTime, false);       // время суток меняли только для снимка
            if (!session.replay.IsOpen) session.driver.enabled = true;
            closed?.Invoke();
        }

        private Vector3 Subject => session.chaseCamera.target.transform.position + Vector3.up * 0.6f;

        // --- Управление ---

        public void Keys(Keyboard keys)
        {
            if (keys.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) { Shoot(); return; }
            if (keys.hKey.wasPressedThisFrame) TogglePanel();
            float Axis(Key plus, Key minus) => (keys[plus].isPressed ? 1f : 0f) - (keys[minus].isPressed ? 1f : 0f);
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime), pace = keys.shiftKey.isPressed ? 14f : keys.ctrlKey.isPressed ? 0.8f : 4f;
            Vector3 move = view.transform.rotation * new Vector3(Axis(Key.D, Key.A), 0f, Axis(Key.W, Key.S)) + Vector3.up * Axis(Key.E, Key.Q);
            yaw += Axis(Key.RightArrow, Key.LeftArrow) * 60f * dt * zoom / 60f;
            pitch = Mathf.Clamp(pitch - Axis(Key.UpArrow, Key.DownArrow) * 60f * dt * zoom / 60f, -85f, 85f);
            MoveTo(view.transform.position + move * (pace * dt));
        }

        // Камера не уходит под землю, внутрь домов и слишком далеко от машины.
        private void MoveTo(Vector3 place)
        {
            Vector3 from = view.transform.position;
            place = start + Vector3.ClampMagnitude(place - start, Reach);
            // Упёрлись — скользим вдоль стены или земли.
            for (int i = 0; i < 3; i++)
            {
                Vector3 way = place - from;
                if (way.sqrMagnitude < 1e-8f) break;
                if (!Physics.SphereCast(from, 0.15f, way.normalized, out RaycastHit hit, way.magnitude + 0.02f, 1, QueryTriggerInteraction.Ignore))
                {
                    from = place;
                    break;
                }
                from += way.normalized * Mathf.Max(0f, hit.distance - 0.02f);
                place = from + Vector3.ProjectOnPlane(place - from, hit.normal);
            }
            from.y = Mathf.Max(from.y, 0.17f);
            view.transform.position = from;
        }

        private void TogglePanel()
        {
            bool shown = panel.style.display != DisplayStyle.None;
            panel.style.display = shown ? DisplayStyle.None : DisplayStyle.Flex;
            if (shown) Say("Панель вернёт клавиша H");
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            Apply();
            messageLeft -= Time.unscaledDeltaTime;
            message.style.display = messageLeft > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Apply()
        {
            view.transform.rotation = Quaternion.Euler(pitch, yaw, roll);
            view.fieldOfView = zoom;
            VolumeProfile look = volume.profile;
            if (look.TryGet(out DepthOfField blur))
            {
                blur.active = blurPower > 0.02f;
                // Ноль на ползунке резкости — сама машина.
                float distance = focus > 0f ? focus : Mathf.Max(0.5f, Vector3.Dot(Subject - view.transform.position, view.transform.forward));
                blur.focusDistance.Override(distance);
                blur.aperture.Override(Mathf.Lerp(9f, 1f, Mathf.Sqrt(blurPower)));
                blur.focalLength.Override(Mathf.Clamp(Lens(zoom) * 1.5f, 40f, 260f));
            }
            if (look.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(BaseExposure() + bright);
                color.contrast.Override(Mathf.Clamp(14f + contrast, -100f, 100f));
                color.saturation.Override(Mathf.Clamp(10f + saturation, -100f, 100f));
            }
            if (look.TryGet(out WhiteBalance white)) white.temperature.Override(warmth);
            if (look.TryGet(out Vignette dark)) dark.intensity.Override(0.22f + edges * 0.35f);
            if (look.TryGet(out FilmGrain film)) film.intensity.Override(grain);
        }

        private float BaseExposure() => session.dayTime.volume.profile.TryGet(out ColorAdjustments color) ? color.postExposure.value : 0f;

        // Угол обзора привычнее фотографу в миллиметрах объектива.
        private static float Lens(float fieldOfView) => 12f / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        private static float Angle(float lens) => 2f * Mathf.Atan(12f / lens) * Mathf.Rad2Deg;

        private void UseFilter(int index)
        {
            filter = index;
            (_, contrast, saturation, warmth, grain) = Filters[index];
            Refresh();
        }

        public void UseFilterForTest(int index) => UseFilter(index);

        public void LookAt(Vector3 point)
        {
            Vector3 angles = Quaternion.LookRotation(point - view.transform.position).eulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
        }

        // --- Снимок ---

        public void Shoot()
        {
            Apply();
            const int height = 2160;
            int width = Mathf.RoundToInt(height * view.aspect / 2f) * 2, tall = height;
            if (width > 4096) { tall = Mathf.RoundToInt(tall * 4096f / width / 2f) * 2; width = 4096; }
            var target = new RenderTexture(width, tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            float aspect = view.aspect;
            view.aspect = width / (float)tall;
            var request = new RenderPipeline.StandardRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(view, request);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(width, tall, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, tall), 0, 0);
            RenderTexture.active = old;
            if (DemoRun.Active) view.aspect = aspect;
            else view.ResetAspect();
            try
            {
                Directory.CreateDirectory(Folder);
                LastFile = Path.Combine(Folder, $"Full Lock {DateTime.Now:yyyy-MM-dd HH-mm-ss-ff}.png");
                File.WriteAllBytes(LastFile, picture.EncodeToPNG());
                Say($"Снимок {width}×{tall} сохранён: Изображения\\Full Lock");
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                LastFile = null;
                Say("Не удалось сохранить снимок: " + problem.Message);
            }
            Destroy(picture);
            target.Release();
            Destroy(target);
        }

        public static string Folder => DemoRun.Active ? Path.Combine(Application.temporaryCachePath, "TestPhotos")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Full Lock");

        private void OpenFolder()
        {
            try { Directory.CreateDirectory(Folder); }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Say("Папка не открылась: " + problem.Message);
                return;
            }
            Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
        }

        private void Say(string text)
        {
            message.text = text;
            messageLeft = 3.5f;
        }

        // --- Панель ---

        private void Build()
        {
            VisualElement root = session.document.rootVisualElement;
            screen = new VisualElement { name = "photo" };
            screen.style.position = Position.Absolute;
            screen.style.left = screen.style.right = screen.style.top = screen.style.bottom = 0f;
            root.Add(screen);
            screen.RegisterCallback<PointerDownEvent>(e => { if (e.target == screen) screen.CapturePointer(e.pointerId); });
            screen.RegisterCallback<PointerUpEvent>(e => screen.ReleasePointer(e.pointerId));
            screen.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!screen.HasPointerCapture(e.pointerId)) return;
                yaw += e.deltaPosition.x * zoom * 0.0022f;
                pitch = Mathf.Clamp(pitch + e.deltaPosition.y * zoom * 0.0022f, -85f, 85f);
            });
            screen.RegisterCallback<WheelEvent>(e =>
            {
                if (e.target != screen) return;
                zoom = Mathf.Clamp(zoom * (1f + Mathf.Clamp(e.delta.y, -3f, 3f) * 0.03f), 8f, 90f);
                Refresh();
            });

            panel = Card();
            panel.style.backgroundColor = SolidPanel;
            panel.style.width = 430f;
            Place(panel, right: 36f, top: 32f);
            Padding(panel, 26f, 20f);
            panel.style.maxHeight = Length.Percent(94f);
            screen.Add(panel);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexShrink = 1f;       // на низком экране панель прокручивается
            panel.Add(scroll);
            list = scroll.contentContainer;
            list.style.paddingRight = 4f;
            Label title = Big("Фоторежим", 44f, Paper);
            title.style.marginBottom = 6f;
            list.Add(title);

            AddSlider("Объектив", 12f, 200f, () => Lens(zoom), v => zoom = Mathf.Clamp(Angle(v), 7f, 90f), v => $"{v:0} мм");
            AddSlider("Наклон", -30f, 30f, () => roll, v => roll = v, v => $"{v:0}°");
            AddSlider("Размытие фона", 0f, 1f, () => blurPower, v => blurPower = v, v => v < 0.02f ? "нет" : $"{v * 100f:0}%");
            AddSlider("Резкость на", 0f, 40f, () => focus, v => focus = v < 0.4f ? 0f : v, v => v <= 0f ? "машине" : $"{v:0.0} м");
            AddSlider("Яркость", -2f, 2f, () => bright, v => bright = v, v => $"{v:+0.0;−0.0;0}");
            AddSlider("Контраст", -40f, 40f, () => contrast, v => contrast = v, v => $"{v:+0;−0;0}");
            AddSlider("Насыщенность", -100f, 100f, () => saturation, v => saturation = v, v => $"{v:+0;−0;0}");
            AddSlider("Тепло", -50f, 50f, () => warmth, v => warmth = v, v => $"{v:+0;−0;0}");
            AddSlider("Тёмные края", 0f, 1f, () => edges, v => edges = v, v => $"{v * 100f:0}%");

            filterButtons = AddButtons("Фильтр", Array.ConvertAll(Filters, f => f.name), UseFilter);
            timeButtons = AddButtons("Время суток", Array.ConvertAll(session.dayTime.looks, l => l.name), i => { session.dayTime.Choose(i, false); Refresh(); });

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 16f;
            panel.Add(row);                     // кнопки всегда на виду, прокручиваются только ползунки
            row.style.flexShrink = 0f;
            Button shoot = Quiet(MakeButton("Снять (Enter)", Shoot, "btn--main"));
            shoot.style.flexGrow = 1f;
            shoot.style.marginRight = 8f;
            row.Add(shoot);
            Button folder = Quiet(MakeButton("Папка", OpenFolder));
            row.Add(folder);
            var last = new VisualElement();
            last.style.flexDirection = FlexDirection.Row;
            last.style.marginTop = 8f;
            panel.Add(last);
            last.style.flexShrink = 0f;
            Button hide = Quiet(MakeButton("Скрыть (H)", TogglePanel)), back = Quiet(MakeButton("Назад (Esc)", Close));
            hide.style.flexGrow = back.style.flexGrow = 1f;
            hide.style.marginRight = 8f;
            last.Add(hide);
            last.Add(back);
            Label help = Text("W A S D — лететь, Q и E — ниже и выше, Shift — быстрее, Ctrl — медленнее. Мышь или стрелки — смотреть, колесо — приблизить.", 15f, Soft);
            help.style.whiteSpace = WhiteSpace.Normal;
            help.style.marginTop = 12f;
            list.Add(help);

            message = Text("", 19f, Paper);
            Padding(message, 18f, 10f);
            Round(message, 3f);
            message.style.backgroundColor = SolidPanel;
            message.style.maxWidth = Length.Percent(90f);
            message.style.whiteSpace = WhiteSpace.Normal;
            Place(message, left: 36f, bottom: 32f);
            screen.Add(message);
        }

        private static Button Quiet(Button button)
        {
            button.focusable = false;       // Enter и пробел заняты
            return button;
        }

        private void AddSlider(string title, float low, float high, Func<float> get, Action<float> set, Func<float, string> show)
        {
            Label value = AddLine(list, title, 17f);
            var slider = new Slider(low, high) { fill = true, focusable = false };
            slider.RegisterValueChangedCallback(e => { set(e.newValue); Refresh(); });
            list.Add(slider);
            refresh.Add(() =>
            {
                slider.SetValueWithoutNotify(get());
                value.text = show(get());
            });
        }

        private Button[] AddButtons(string title, string[] names, Action<int> choose)
        {
            Label caption = Text(title, 17f, Soft);
            caption.style.marginTop = 8f;
            list.Add(caption);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            list.Add(row);
            var made = new Button[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                made[i] = Quiet(MakeButton(names[i], () => choose(index), "btn--small"));
                made[i].style.marginRight = made[i].style.marginTop = 6f;
                row.Add(made[i]);
            }
            return made;
        }

        private void Refresh()
        {
            foreach (Action one in refresh) one();
            for (int i = 0; i < filterButtons.Length; i++) filterButtons[i].EnableInClassList("btn--on", i == filter);
            for (int i = 0; i < timeButtons.Length; i++) timeButtons[i].EnableInClassList("btn--on", i == session.dayTime.Current);
        }
    }
}
