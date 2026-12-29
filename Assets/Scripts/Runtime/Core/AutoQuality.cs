using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Качество «Авто»: на ходу следит за временем кадра и держит не меньше 44–50 FPS.
    // Просадку за полсекунды гасит чёткостью картинки, она возвращается, когда снова есть запас.
    // При долгой просадке сначала убирает малозаметные эффекты.
    // Когда устройство справляется с запасом, возвращает всё обратно в обратном порядке.
    public class AutoQuality : MonoBehaviour
    {
        public class Step
        {
            public readonly bool gpu;                    // разгружает только видеокарту
            public readonly (string id, int value)[] sets;
            public Step(bool gpu, params (string, int)[] sets) { this.gpu = gpu; this.sets = sets; }
        }

        // От «Ультра» вниз. Позиции шагов сохраняются в graphics-steps.
        public static readonly Step[] Steps =
        {
            new Step(false, ("shadows", 3)), new Step(true, ("occlusion", 1)), new Step(true, ("wet", 2)), new Step(false, ("detail", 2)),
            new Step(false, ("shadowDistance", 2)), new Step(true, ("smoke", 2), ("lamps", 2)), new Step(false, ("shadows", 2), ("headlightShadows", 0)), new Step(false, ("mirror", 1)),
            new Step(true, ("wet", 1), ("coat", 0)), new Step(true, ("msaa", 1), ("edges", 1), ("aniso", 2)),
            new Step(false, ("shadowDistance", 1), ("blur", 0)), new Step(false, ("detail", 1), ("mirror", 0), ("lamps", 1)),
            new Step(true, ("scale", 4), ("upscale", 1)), new Step(true, ("scale", 3)), new Step(true, ("occlusion", 0)), new Step(true, ("msaa", 0), ("wet", 0)),
            new Step(false, ("shadows", 1)), new Step(true, ("scale", 2), ("bloom", 0)), new Step(false, ("lamps", 0), ("smoke", 1)),
            new Step(false, ("shadowDistance", 0), ("detail", 0)), new Step(true, ("scale", 1), ("aniso", 1), ("smoke", 0))
        };
        private static readonly int[] Starts = { 16, 10, 6, 0 };       // с чего начать на слабом, среднем, хорошем и сильном устройстве

        private const float Window = 1.2f;               // с: столько копим кадры, прежде чем судить
        private const float Slow = 1f / 44f, Goal = 1f / 48f, Spare = 1f / 69f;
        private const float StepGain = 0.0018f;          // с: примерно столько даёт один шаг, с запасом: лучше спуститься ещё раз, чем лишнее
        private const int SteadyFps = 50;
        private const string Key = "graphics-steps";

        public GameSession session;
        private readonly List<float> frames = new List<float>(), works = new List<float>(), cards = new List<float>();
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private readonly bool[] on = new bool[Steps.Length];
        private readonly float[] blockedUntil = new float[Steps.Length];
        private float passed, quiet, driven, raisedAt = -99f;
        private int slow, spare, over, under, raised = -1;
        private bool steady, wasAuto;

        // Быстрый регулятор чёткости.
        private const float Beat = 0.5f, Dip = 1f / 43f, Easy = 1f / 56f, Least = 0.6f;
        private readonly List<float> recent = new List<float>(), recentCards = new List<float>();
        private float beat, easy;

        public float FrameTime { get; private set; }     // с, середина последнего окна
        public string State => string.Concat(System.Array.ConvertAll(on, s => s ? "1" : "0")) + (steady ? $", ровно {SteadyFps}" : "");

        private void Start()
        {
            GameOptions.Changed += KeepPace;
            Follow();
        }

        private void OnDestroy()
        {
            GameOptions.Changed -= KeepPace;
            GameOptions.Squeeze = 1f;
        }

        // Игрок включил или выключил «Авто».
        private void Follow()
        {
            wasAuto = GameOptions.Auto;
            steady = false;
            slow = spare = over = under = 0;
            driven = quiet = 0f;
            raised = -1;
            System.Array.Clear(blockedUntil, 0, blockedUntil.Length);
            ResetSamples();
            GameOptions.Squeeze = 1f;
            if (!wasAuto) { KeepPace(); return; }
            int start = Starts[GameOptions.DeviceLevel];
            string saved = DemoRun.Active ? "" : PlayerPrefs.GetString(Key, "");
            for (int i = 0; i < Steps.Length; i++) on[i] = saved.Length == Steps.Length ? saved[i] == '1' : i < start;
            Apply();
        }

        private void Update()
        {
            if (wasAuto != GameOptions.Auto) Follow();
            if (!wasAuto) return;
            FrameTimingManager.CaptureFrameTimings();
            // Меню, пауза, загрузка и свёрнутая игра ничего не говорят о том, как идёт езда.
            if (!session.Driving || Time.timeScale == 0f || !(Application.isFocused || DemoRun.Active) || Time.unscaledDeltaTime > 0.25f)
            {
                ResetSamples();
                quiet = 1f;
                return;
            }
            if ((quiet -= Time.unscaledDeltaTime) > 0f) return;
            driven += Time.unscaledDeltaTime;
            passed += Time.unscaledDeltaTime;
            frames.Add(Time.unscaledDeltaTime);
            recent.Add(Time.unscaledDeltaTime);
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0.0)
            {
                float card = (float)timing[0].gpuFrameTime * 0.001f;
                cards.Add(card);
                recentCards.Add(card);
                works.Add(Mathf.Max(card, (float)System.Math.Max(timing[0].cpuMainThreadFrameTime, timing[0].cpuRenderThreadFrameTime) * 0.001f));
            }
            if ((beat += Time.unscaledDeltaTime) >= Beat) Sharpness();
            if (passed < Window) return;
            FrameTime = Middle(frames);
            bool known = works.Count > frames.Count / 2;
            Judge(FrameTime, known ? Middle(works) : FrameTime, known ? Middle(cards) : FrameTime, known);
            ClearWindow();
        }

        // Четыре кадра из пяти должны укладываться: редкий рывок не повод мылить картинку.
        private void Sharpness()
        {
            float frame = Most(recent), card = recentCards.Count > recent.Count / 2 ? Most(recentCards) : -1f;
            beat = 0f;
            recent.Clear();
            recentCards.Clear();
            if (frame > Dip)
            {
                easy = 0f;
                // Видеокарта не занята — держит процессор, и чёткость тут ни при чём.
                if (card >= 0f && card < frame * 0.6f || GameOptions.Squeeze <= Least) return;
                GameOptions.Squeeze = Mathf.Max(Least, GameOptions.Squeeze - (frame > 1f / 35f ? 0.15f : 0.08f));
                quiet = 0.2f;
            }
            // При собственном ограничении в 50 FPS без таймингов GPU 56 кадров недостижимы.
            else if (GameOptions.Squeeze < 1f && (card >= 0f ? card < Easy : frame < (steady ? 1.05f / SteadyFps : Easy)))
            {
                if ((easy += Beat) < 4f) return;
                easy = 0f;
                GameOptions.Squeeze = Mathf.Min(1f, GameOptions.Squeeze + 0.05f);
                quiet = 0.2f;
            }
            else easy = 0f;
        }

        private static float Most(List<float> list)
        {
            list.Sort();
            return list[(list.Count * 4 - 1) / 5];
        }

        // frame — время кадра на экране, work — сколько из него устройство занято делом, card — доля видеокарты.
        private void Judge(float frame, float work, float card, bool known)
        {
            float beat = 1f / Mathf.Max(30f, (float)Screen.currentResolution.refreshRateRatio.value);
            slow = frame > Slow ? slow + 1 : 0;
            spare = work < Spare ? spare + 1 : 0;

            // Не успевает за монитором: кадры то ждут, то нет, и езда дёргается. Ровные 50 на глаз приятнее скачущих 40–60.
            over = work > beat * 0.94f && frame > beat * 1.04f ? over + 1 : 0;
            under = known && work < beat * 0.8f ? under + 1 : 0;
            if (!steady && over >= 2 && beat < 1f / SteadyFps || steady && under >= 5)
            {
                steady = !steady;
                over = under = 0;
                KeepPace();
            }

            if (slow >= (driven < 25f ? 1 : 2))
            {
                // Прибавка не окупилась: надолго о ней забываем, чтобы картинка не мигала туда-сюда.
                if (raised >= 0 && Time.unscaledTime - raisedAt < 15f) blockedUntil[raised] = Time.unscaledTime + 240f;
                raised = -1;
                int need = Mathf.Clamp(Mathf.CeilToInt((frame - Goal) / StepGain), 1, 3);
                bool cardWaits = known && card < frame * 0.75f;      // держит процессор: чёткость тут не поможет, не портим её зря
                for (int i = 0; i < Steps.Length && need > 0; i++)
                {
                    if (on[i] || cardWaits && Steps[i].gpu) continue;
                    on[i] = true;
                    need--;
                }
                slow = spare = 0;
                Apply();
            }
            else if (spare >= 5)
            {
                spare = 0;
                for (int i = Steps.Length - 1; i >= 0; i--)
                {
                    if (!on[i]) continue;
                    if (Time.unscaledTime < blockedUntil[i]) break;
                    on[i] = false;
                    raised = i;
                    raisedAt = Time.unscaledTime;
                    Apply();
                    break;
                }
            }
        }

        private void Apply()
        {
            GameOptions.Tune(on);
            quiet = 0.6f;                                 // первые кадры после перемены не показательны
            if (DemoRun.Active) return;
            PlayerPrefs.SetString(Key, string.Concat(System.Array.ConvertAll(on, s => s ? "1" : "0")));
        }

        // Свой предел FPS игрока не трогаем: он важнее.
        private void KeepPace()
        {
            GameOption sync = GameOptions.Find("vsync");
            if (sync.Value != 1) return;
            bool hold = GameOptions.Auto && steady;
            QualitySettings.vSyncCount = hold ? 0 : 1;
            Application.targetFrameRate = hold ? SteadyFps : -1;
        }

        // Окна 1,2 с и 0,5 с идут независимо. Не теряем часть такта и накопленный запас.
        private void ClearWindow()
        {
            frames.Clear();
            works.Clear();
            cards.Clear();
            passed = 0f;
        }

        private void ResetSamples()
        {
            ClearWindow();
            recent.Clear();
            recentCards.Clear();
            beat = easy = 0f;
        }

        private static float Middle(List<float> list)
        {
            list.Sort();
            return list[list.Count / 2];
        }
    }
}
