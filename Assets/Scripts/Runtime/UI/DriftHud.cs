using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Счёт дрифта вверху по центру: связка, множитель, угол и короткие сообщения. Слева — заезд и рекорд.
    [RequireComponent(typeof(UIDocument))]
    public class DriftHud : MonoBehaviour
    {
        public DriftScore score;
        public Font numberFont;
        public AudioClip clipSound, bankSound, lostSound, startSound;

        public GameSession Session { get; set; }

        // Очки нужны там, где дрифтуют: на дрифт-трассе или с конфигом для заноса. В остальных местах они только мешают.
        private bool Contest => Session != null && Session.race.Kind == RaceKind.Drift;
        public bool Counting => Contest || GameOptions.DriftPoints == 2 || GameOptions.DriftPoints == 1
            && (Session == null || Session.car.Spec.driveline.rearDiff.welded || Session.Place == Area.Drift);
        private bool counting = true;
        private float checkIn;

        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

        private VisualElement area, chainBox, pauseFill, runBox;
        private Plate multiplierLabel;
        private Label chainLabel, angleLabel, messageLabel, runLabel, bestLabel, runName;
        private float messageLeft, showLeft;
        private AudioSource sounds;

        public static string Number(float value) => Mathf.RoundToInt(value).ToString("N0", Russian);

        // Счёт заезда стоит в левом верхнем углу, а под замером разгона — если тот показан.
        public void PlaceRun(float top) => runBox.style.top = top;

        // Сверху по центру: в гонке счёта заноса нет, и сообщение встаёт на его место.
        public void MoveTo(float top, bool race)
        {
            area.style.top = top;
            chainBox.style.display = race && showLeft <= 0f ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public float PanelsBottom => runBox.resolvedStyle.display == DisplayStyle.None || runBox.resolvedStyle.visibility == Visibility.Hidden ? 0f : runBox.layout.yMax;

        private void Start()
        {
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.playOnAwake = false;
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;

            area = new VisualElement { name = "messages", pickingMode = PickingMode.Ignore };
            Place(area, left: 0f, right: 0f, top: 32f);
            area.style.alignItems = Align.Center;
            root.Insert(0, area); // под паузой и остальными панелями

            chainBox = new VisualElement();
            chainBox.style.width = 420f;
            chainBox.style.alignItems = Align.Center;
            area.Add(chainBox);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexEnd;
            row.style.justifyContent = Justify.Center;
            chainBox.Add(row);
            chainLabel = NumberText("0", 104f, Paper);
            Shade(chainLabel);
            multiplierLabel = new Plate("×1", 76f, 44f, 34f, numberFont);
            multiplierLabel.style.marginLeft = 16f;
            multiplierLabel.style.marginBottom = 24f;
            row.Add(chainLabel);
            row.Add(multiplierLabel);
            angleLabel = Text("", 24f, Paper);
            angleLabel.style.marginTop = -8f;
            Shade(angleLabel);
            chainBox.Add(angleLabel);

            // Полоска показывает, сколько осталось, чтобы продолжить связку.
            var line = new VisualElement();
            line.style.width = 344f;
            line.style.height = 5f;
            line.style.marginTop = 9f;
            line.style.backgroundColor = new Color(0.055f, 0.059f, 0.067f, 0.6f);
            chainBox.Add(line);
            pauseFill = new VisualElement();
            pauseFill.style.height = 5f;
            pauseFill.style.backgroundColor = Paper;
            line.Add(pauseFill);

            messageLabel = Text("", 24f, Paper);
            messageLabel.style.backgroundColor = Panel;
            Padding(messageLabel, 20f, 10f);
            Round(messageLabel, 3f);
            messageLabel.style.marginTop = 10f;
            messageLabel.style.maxWidth = 640f;
            messageLabel.style.whiteSpace = WhiteSpace.Normal;
            messageLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            area.Add(messageLabel);

            runBox = Card();
            Place(runBox, left: 36f, top: 32f);
            runBox.style.width = 290f;
            root.Insert(0, runBox);
            runLabel = AddLine(runBox, "Заезд");
            runName = (Label)runLabel.parent[0];
            bestLabel = AddLine(runBox, "Рекорд");

            score.Happened += Show;
            chainBox.style.visibility = Visibility.Hidden;
            messageLabel.style.display = DisplayStyle.None;
        }

        private void OnDestroy() => score.Happened -= Show;

        private void Show(DriftEvent what, int points)
        {
            if (!counting) return;
            switch (what)
            {
                case DriftEvent.Clip: Say($"Клиппинг +{Number(points)}", Good, clipSound); break;
                case DriftEvent.Banked: Say($"+{Number(points)}", Good, bankSound); break;
                case DriftEvent.Lost: Say($"Связка сорвана: −{Number(points)}", Bad, lostSound); break;
                case DriftEvent.RunStarted: Say("Заезд начался", Paper, startSound); break;
                case DriftEvent.RunFinished: Say(points == 0 ? "Заезд без очков: все связки сорваны" : $"Заезд: {Number(points)}. Рекорд: {Number(score.BestRun)}", Paper, bankSound, 6f); break;
                case DriftEvent.NewRecord: Say($"Новый рекорд: {Number(points)}", Best, bankSound, 6f); break;
            }
        }

        // Открыли паузу: старое сообщение под ней только мешает.
        public void Hush() => messageLeft = 0f;

        public void Say(string text, Color color, AudioClip sound = null, float seconds = 2.2f)
        {
            // Итог заезда важнее очков последней связки: его короткие сообщения не перебивают.
            if (messageLeft > 2.5f && seconds < 3f) return;
            messageLabel.text = text;
            messageLabel.style.whiteSpace = text.Length < 48 ? WhiteSpace.NoWrap : WhiteSpace.Normal;   // короткое не должно ломаться посреди слова
            messageLabel.style.color = color;
            messageLeft = seconds;
            if (sound != null) sounds.PlayOneShot(sound, 0.5f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            messageLeft -= dt;
            checkIn -= Time.unscaledDeltaTime;
            if (checkIn <= 0f) { checkIn = 0.3f; counting = Counting; }
            messageLabel.style.display = messageLeft > 0f ? DisplayStyle.Flex : DisplayStyle.None;

            bool chain = counting && score.Chain >= 30f;
            showLeft = chain ? 0.25f : showLeft - dt;
            chainBox.style.visibility = showLeft > 0f ? Visibility.Visible : Visibility.Hidden;
            if (chain)
            {
                chainLabel.text = Number(score.Chain);
                multiplierLabel.Text = "×" + score.Multiplier.ToString("0.#", Russian);
                angleLabel.text = score.Drifting ? $"{score.Angle:0}°" + (score.InZone ? ", зона ×2" : "") : "продолжай";
                angleLabel.style.color = score.InZone ? Good : Paper;
                multiplierLabel.Paper = score.InZone ? Good : Paper;
                pauseFill.style.width = Length.Percent(score.PauseLeft * 100f);
            }

            bool hasRun = counting && !Contest && score.enabled && (score.RunActive || score.LastRun > 0f || score.Total > 0f);
            runBox.style.visibility = hasRun ? Visibility.Visible : Visibility.Hidden;
            runName.text = score.RunActive ? "Заезд" : score.LastRun > 0f ? "Прошлый заезд" : "Дрифт";
            runLabel.text = Number(score.RunActive ? score.RunPoints : score.LastRun > 0f ? score.LastRun : score.Total);
            bestLabel.text = score.BestRun > 0f ? Number(score.BestRun) : "нет";
        }

        private Label NumberText(string text, float size, Color color)
        {
            Label label = Text(text, size, color);
            label.style.unityFontDefinition = FontDefinition.FromFont(numberFont);
            return label;
        }
    }
}
