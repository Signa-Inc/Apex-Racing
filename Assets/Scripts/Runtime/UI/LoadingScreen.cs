using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Загрузку игрок видит в окне FullLock.exe (Tools/Launcher): там идёт драг-заезд, который начинается сразу.
    // Здесь в это время под ним грузится мир. Когда он готов, просим окно доехать до финиша, и из той же темноты
    // проявляем гараж. Без того окна (редактор, проверки без окна) показываем своё: название и полосу.
    [RequireComponent(typeof(UIDocument))]
    public class LoadingScreen : MonoBehaviour
    {
        public Font numberFont, textFont;

        private const float FadeTime = 0.8f;
        private const float LauncherTime = 8f;          // с: окно не закрылось — не ждать вечно
        private const int WarmFrames = 4;               // первые кадры мира идут рывками, их прячем

        private VisualElement screen, plain, fill;
        private Label meters;
        private float shown;

        // Подсказки показывает запускающий файл: перед первым кадром игры он их ещё не знает, поэтому берёт с прошлого раза.
        // Клавиши берём из настроек: игрок мог их поменять.
        private static string[] Tips => new[]
        {
            $"{(GameSession.HoldToReturn ? "Если подержать" : "Клавиша")} {Controls.Name(Act.Return)}{(GameSession.HoldToReturn ? "," : "")} {(GameSession.HoldToReturn ? "машина вернётся на дорогу" : "возвращает машину на дорогу")}, а после пропущенных ворот ставит прямо перед ними",
            $"{Controls.Name(Act.Camera)} меняет камеру, {Controls.Name(Act.LookBack)} показывает, кто сзади",
            $"{Controls.Name(Act.Map)} открывает карту: на ней видны все заезды долины",
            $"{Controls.Name(Act.Gearbox)} на ходу меняет коробку: автомат или ручная",
            "В дрифте связка очков теряется только от удара",
            $"{Controls.Name(Act.Tuning)} открывает тюнинг: там же можно поставить мотор от другой машины",
            $"{Controls.Name(Act.Clean)} прячет и возвращает приборы, карту и подсказки",
            $"{Controls.Name(Act.Photo)} включает фоторежим, {Controls.Name(Act.Replay)} показывает реплей заезда"
        };

        private IEnumerator Start()
        {
            bool background = Application.runInBackground;
            Application.runInBackground = true;         // свернул игру на время загрузки — она всё равно загрузится
            float began = Time.realtimeSinceStartup;
            bool covered = LauncherOpen();
            Debug.Log($"[LOADING] окно загрузки: {(covered ? "есть" : "нет")}");
            Build(covered);
            yield return null;
            yield return null;
            if (LoadingShot.Wanted) yield return LoadingShot.Take(GetComponent<UIDocument>(), Show);

            DontDestroyOnLoad(gameObject);
            Application.backgroundLoadingPriority = ThreadPriority.High;
            AsyncOperation world = SceneManager.LoadSceneAsync(1);
            while (!world.isDone)
            {
                Show(Mathf.MoveTowards(shown, world.progress, Time.unscaledDeltaTime * 1.5f));
                if (covered && !LauncherOpen())         // окно сдалось раньше, чем мир готов, — показываем свою полосу
                {
                    covered = false;
                    plain.style.display = DisplayStyle.Flex;
                }
                yield return null;
            }
            Debug.Log($"[LOADING] {Time.realtimeSinceStartup - began:0.0} с");
            if (!DemoRun.Active)
            {
                for (int i = 0; i < WarmFrames; i++)
                {
                    Show(Mathf.Lerp(shown, 1f, (i + 1f) / WarmFrames));
                    yield return null;
                }
                SaveTips();
                if (covered)
                {
                    CloseLauncher();
                    float sent = Time.realtimeSinceStartup;
                    while (LauncherOpen() && Time.realtimeSinceStartup < sent + LauncherTime)
                        yield return null;
                    Debug.Log(LauncherOpen() ? "[LOADING] окно загрузки не закрылось" : $"[LOADING] окно закрылось за {Time.realtimeSinceStartup - sent:0.0} с");
                }
                for (float passed = 0f; passed < FadeTime; passed += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
                {
                    screen.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, passed / FadeTime);
                    yield return null;
                }
            }
            Application.runInBackground = background;
            Destroy(gameObject);
        }

        private static void SaveTips()
        {
            try { File.WriteAllLines(Path.Combine(Application.persistentDataPath, "tips.txt"), Tips); }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException) { }   // без подсказки загрузка не хуже
        }

        private void Build(bool covered)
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
            root.Add(screen);

            plain = new VisualElement();
            Place(plain, left: 64f, right: 64f, bottom: 64f);
            plain.style.display = covered ? DisplayStyle.None : DisplayStyle.Flex;
            screen.Add(plain);
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.FlexEnd;
            head.style.justifyContent = Justify.SpaceBetween;
            plain.Add(head);
            head.Add(Big("Full Lock", 96f, Paper));
            meters = Big("", 64f, Paper);
            meters.style.marginLeft = 24f;
            head.Add(meters);
            var line = new VisualElement();
            line.style.height = 8f;
            line.style.marginTop = 12f;
            line.style.backgroundColor = new Color(Paper.r, Paper.g, Paper.b, 0.22f);
            plain.Add(line);
            fill = new VisualElement();
            fill.style.height = 8f;
            fill.style.backgroundColor = Accent;
            line.Add(fill);
            Show(0f);
        }

        private void Show(float part)
        {
            shown = part;
            fill.style.width = Length.Percent(part * 100f);
            meters.text = $"{part * DragRace.Lengths[0]:0} м";
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern System.IntPtr FindWindowEx(System.IntPtr parent, System.IntPtr after, string kind, string title);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(System.IntPtr window, out uint process);
        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();
        [DllImport("user32")] private static extern bool PostMessage(System.IntPtr window, uint message, System.IntPtr w, System.IntPtr l);

        // Только своё окно: у второй запущенной копии игры окно того же вида.
        private static System.IntPtr Launcher()
        {
            for (System.IntPtr window = System.IntPtr.Zero; (window = FindWindowEx(System.IntPtr.Zero, window, "ApexLoading", null)) != System.IntPtr.Zero;)
            {
                GetWindowThreadProcessId(window, out uint owner);
                if (owner == GetCurrentProcessId()) return window;
            }
            return System.IntPtr.Zero;
        }

        private static bool LauncherOpen() => Launcher() != System.IntPtr.Zero;

        // WM_CLOSE: окно доведёт заезд до финиша, потемнеет и закроется само.
        private static void CloseLauncher()
        {
            System.IntPtr window = Launcher();
            if (window != System.IntPtr.Zero) PostMessage(window, 0x0010, System.IntPtr.Zero, System.IntPtr.Zero);
        }
#else
        private static bool LauncherOpen() => false;
        private static void CloseLauncher() { }
#endif
    }
}
