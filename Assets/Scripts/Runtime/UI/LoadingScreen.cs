using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Первое, что видит игрок: кадр из игры, полоса загрузки и подсказка. Мир в это время грузится следом.
    // Живёт в своей маленькой сцене, поэтому появляется сразу, а исчезает, когда меню уже нарисовано.
    [RequireComponent(typeof(UIDocument))]
    public class LoadingScreen : MonoBehaviour
    {
        public Texture2D picture;
        public Font numberFont, textFont;

        private const float TipTime = 5f, FadeTime = 0.35f;
        private const int WarmFrames = 4;               // первые кадры мира идут рывками, их прячем

        private VisualElement screen, fill;
        private Label percent, tip;
        private float shown, tipAt;
        private int tipIndex;

        // Клавиши берём из настроек: игрок мог их поменять.
        private static string[] Tips => new[]
        {
            $"{Controls.Name(Act.Return)} возвращает машину на дорогу, а после пропущенных ворот ставит прямо перед ними",
            $"{Controls.Name(Act.Camera)} меняет камеру, {Controls.Name(Act.LookBack)} показывает, кто сзади",
            $"{Controls.Name(Act.Map)} открывает карту: на ней видны все заезды долины",
            $"{Controls.Name(Act.Gearbox)} на ходу меняет коробку: автомат или ручная",
            "В дрифте связка очков теряется только от удара",
            $"{Controls.Name(Act.Tuning)} открывает тюнинг: там же можно поставить мотор от другой машины",
            $"{Controls.Name(Act.Photo)} включает фоторежим, {Controls.Name(Act.Replay)} показывает реплей заезда"
        };

        private IEnumerator Start()
        {
            bool background = Application.runInBackground;
            Application.runInBackground = true;         // свернул игру на время загрузки — она всё равно загрузится
            float began = Time.realtimeSinceStartup;
            Build();
            // Сначала рисуем экран, потом занимаем диск.
            yield return null;
            yield return null;
            if (LoadingShot.Wanted) yield return LoadingShot.Take(GetComponent<UIDocument>(), Show);

            DontDestroyOnLoad(gameObject);
            Application.backgroundLoadingPriority = ThreadPriority.High;
            AsyncOperation world = SceneManager.LoadSceneAsync(1);
            while (!world.isDone)
            {
                Show(Mathf.MoveTowards(shown, world.progress, Time.unscaledDeltaTime * 1.5f));
                yield return null;
            }
            Application.runInBackground = background;
            Debug.Log($"[LOADING] {Time.realtimeSinceStartup - began:0.0} с");
            if (!DemoRun.Active)
            {
                for (int i = 0; i < WarmFrames; i++)
                {
                    Show(Mathf.Lerp(shown, 1f, (i + 1f) / WarmFrames));
                    yield return null;
                }
                for (float left = FadeTime; left > 0f; left -= Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                {
                    screen.style.opacity = left / FadeTime;
                    yield return null;
                }
            }
            Destroy(gameObject);
        }

        private void Build()
        {
            var document = GetComponent<UIDocument>();
            document.sortingOrder = 1000f;              // поверх меню, которое открывается под ним
            VisualElement root = document.rootVisualElement;
            root.style.flexGrow = 1f;
            root.style.unityFontDefinition = FontDefinition.FromFont(textFont);
            Heading = numberFont;

            screen = new VisualElement { name = "loading" };
            Place(screen, left: 0f, right: 0f, top: 0f, bottom: 0f);
            screen.style.backgroundColor = Ink;
            screen.style.backgroundImage = picture;
            screen.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            screen.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            screen.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Bottom);
            root.Add(screen);
            VisualElement shade = Scrim(false, false, 0.92f);
            Place(shade, left: 0f, right: 0f, bottom: 0f);
            shade.style.height = 420f;
            screen.Add(shade);

            var box = new VisualElement();
            Place(box, left: 64f, right: 64f, bottom: 64f);
            screen.Add(box);
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.FlexEnd;
            head.style.justifyContent = Justify.SpaceBetween;
            box.Add(head);
            head.Add(Big("Apex Racing", 96f, Paper));
            percent = Big("0", 64f, Paper);
            percent.style.marginLeft = 24f;
            head.Add(percent);

            var line = new VisualElement();
            line.style.height = 8f;
            line.style.marginTop = 12f;
            line.style.backgroundColor = new Color(Paper.r, Paper.g, Paper.b, 0.22f);
            box.Add(line);
            fill = new VisualElement();
            fill.style.height = 8f;
            fill.style.backgroundColor = Accent;
            line.Add(fill);

            tip = Text("", 24f, Paper);
            tip.style.marginTop = 20f;
            tip.style.height = 64f;                     // место под две строки: на узком экране полоса не прыгает
            tip.style.whiteSpace = WhiteSpace.Normal;
            box.Add(tip);
            tipIndex = Random.Range(0, Tips.Length);
            Show(0f);
        }

        private void Show(float part)
        {
            shown = part;
            fill.style.width = Length.Percent(part * 100f);
            percent.text = $"{part * 100f:0} %";
            if (Time.unscaledTime < tipAt) return;
            tipAt = Time.unscaledTime + TipTime;
            string[] tips = Tips;
            tip.text = tips[tipIndex++ % tips.Length];
        }
    }
}
