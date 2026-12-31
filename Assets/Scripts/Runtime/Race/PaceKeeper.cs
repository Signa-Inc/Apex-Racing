using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Темп соперников в гонке по кругу. Меркой служит идеальный проезд на машине самого игрока, с его прокачкой:
    // соперник может приехать чуть позже него, но не раньше. Поэтому «Профи» тяжело на любой машине, но выиграть можно.
    public class PaceKeeper
    {
        // Во сколько раз первый соперник медленнее идеального проезда, по уровням сложности. Каждый следующий ещё медленнее.
        public static readonly float[] Paces = { 1.17f, 1.10f, 1.05f, 1.02f };
        private static readonly float[] Steps = { 0.02f, 0.015f, 0.012f, 0.008f };

        // Насколько лучший водитель на настоящей физике медленнее расчёта: замерено на всех машинах и трассах (ProfiTests).
        // Асфальт аркада, асфальт реализм, грунт аркада, грунт реализм.
        private static readonly Dictionary<string, Vector4> Truths = new Dictionary<string, Vector4>
        {
            { "s15", new Vector4(1.042f, 1.053f, 1.092f, 1.082f) },
            { "ae86", new Vector4(1.041f, 1.053f, 1.100f, 1.092f) },
            { "rx7", new Vector4(1.020f, 1.030f, 1.069f, 1.061f) },
            { "r34", new Vector4(1.025f, 1.031f, 1.057f, 1.023f) },
            { "supra", new Vector4(1.037f, 1.051f, 1.092f, 1.067f) },
            { "r35", new Vector4(1.002f, 1.023f, 1.015f, 1.046f) },
            { "m5e34", new Vector4(1.033f, 1.051f, 1.075f, 1.085f) },
            { "m5f90", new Vector4(1.002f, 1.014f, 1.023f, 1.038f) },
            { "vaz2107", new Vector4(1.032f, 1.058f, 1.080f, 1.092f) },
            { "gt500", new Vector4(1.031f, 1.042f, 1.055f, 1.100f) },
            { "p911", new Vector4(1.020f, 1.064f, 1.045f, 1.019f) },
            { "gt3", new Vector4(1.022f, 1.045f, 1.038f, 1.051f) },
            { "turbos", new Vector4(1.012f, 1.087f, 1.010f, 1.038f) },
            { "f40", new Vector4(1.004f, 1.012f, 1.045f, 1.079f) },
            { "s1", new Vector4(1.019f, 1.074f, 1.054f, 1.053f) },
            { "chiron", new Vector4(0.995f, 1.032f, 1.022f, 1.060f) },
            { "laferrari", new Vector4(1.008f, 1.020f, 1.040f, 1.100f) },
            { "revuelto", new Vector4(0.995f, 1.026f, 1.013f, 1.048f) },
            { "gemera", new Vector4(0.994f, 1.018f, 1.009f, 1.100f) },
            { "p1", new Vector4(1.013f, 1.036f, 1.049f, 1.100f) },
            { "zonda", new Vector4(1.018f, 1.036f, 1.055f, 1.100f) },
        };

        // Ралли с трамплинами в реализме быстрые машины проходят медленнее расчёта: в воздухе не разгонишься и не затормозишь.
        public const float Jumps = 1.03f;
        // Заводской S1 в аркаде выходит из медленных поворотов вяло: расчёт этого не видит, а прокачанному это не мешает.
        private const float LazyS1 = 1.06f;

        public static float Truth(string car, bool dirt, bool sharp)
        {
            Vector4 all = Truths.TryGetValue(car, out Vector4 own) ? own : new Vector4(1.02f, 1.04f, 1.05f, 1.07f);
            return dirt ? sharp ? all.z : all.w : sharp ? all.x : all.y;
        }

        private readonly float[] first, firstSpeed, next, nextSpeed;
        private readonly float spacing, back, whole, pace, step;
        private readonly int count;

        // back — на сколько метров игрок стоит позади линии старта.
        public PaceKeeper(RacingLine line, Vehicle player, string car, int laps, float back, int level, bool sharp, bool jumps = false, RaceOrder order = null)
        {
            count = line.Count;
            spacing = line.path.spacing;
            this.back = back;
            whole = laps * (order == null ? count * spacing : LapCounter.LengthOf(line.path)) + back;
            bool dirt = line.path.grip < 0.9f, stock = player.Spec.engine.powerScale < 1.05f && player.Spec.engine.boostBar < player.Spec.engine.stockBoostBar * 1.05f;
            pace = Paces[level] * Truth(car, dirt, sharp);
            if (jumps && !sharp) pace *= Jumps;
            if (car == "s1" && sharp && !dirt && stock) pace *= LazyS1;
            step = Steps[level];
            if (order != null)
            {
                // На кольце сюжета график строится по заданной машине, даже если игрок приехал на другой.
                pace = StoryPlayer.Mistakes * Truth(car, dirt, sharp) * (1f + order.story.margin);
                if (jumps && !sharp) pace *= Jumps;
                pace -= step * (order.story.top - 1);
            }
            first = new float[count + 1];
            firstSpeed = new float[count + 1];
            next = new float[count + 1];
            nextSpeed = new float[count + 1];
            int from = line.path.NearestIndex(player.transform.position);
            float side = sharp ? Vehicle.ArcadeSideGrip : player.gripBoost, skill = sharp ? 1.03f : 0.985f;
            CarSpec spec = order?.mark ?? player.Spec;
            if (order != null) skill = StoryPlayer.Skill;
            line.Perfect(spec, player.gripBoost, side, skill, from, true, first, firstSpeed);
            line.Perfect(spec, player.gripBoost, side, skill, from, false, next, nextSpeed);
            if (order != null) pace -= order.story.delay / Due(whole);
        }

        // Когда идеальный игрок окажется в этом месте. way — м от его места на решётке.
        public float Due(float way) => At(way, true);

        public float Whole => Due(whole) * pace;

        private float At(float way, bool time)
        {
            float place = Mathf.Max(0f, way / spacing);
            int lap = (int)(place / count), k = Mathf.Min(count - 1, (int)(place - lap * count));
            float part = Mathf.Clamp01(place - lap * count - k);
            float[] list = time ? lap == 0 ? first : next : lap == 0 ? firstSpeed : nextSpeed;
            float value = Mathf.Lerp(list[k], list[k + 1], part);
            return time && lap > 0 ? value + first[count] + (lap - 1) * next[count] : value;
        }

        // Быстрее этой скорости соперник сейчас не едет. ahead — м, на сколько он стоял впереди игрока: эту фору отдаёт к финишу.
        public float Cap(int rival, float progress, float ahead, float clock)
        {
            float slow = pace + step * rival, way = progress + back, left = Mathf.Clamp01(1f - way / whole);
            float lead = Due(way) * slow - clock, allowed = Due(ahead) * left;
            return Mathf.Max(8f, At(way, false) / slow * Mathf.Clamp(1f + (allowed - lead) * 0.06f, 0.75f, 1.3f));
        }
    }
}
