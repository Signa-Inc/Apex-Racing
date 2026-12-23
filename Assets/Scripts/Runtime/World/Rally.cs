using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Раллийная дорога в холмах: знает путь, трамплины и подсказки штурмана. Заодно следит, как далеко рисовать лес и траву.
    public class Rally : MonoBehaviour
    {
        public struct Note
        {
            public int index;        // точка пути, где начинается
            public int side;         // −1 — левый, 1 — правый, 0 — трамплин
            public int grade;        // 1 — разворот, 6 — почти прямо
        }

        public const float Gravel = 0.72f;           // сцепление на грунте
        public const int TreeKinds = 6;              // сколько первых видов в лесу — деревья, дальше камни
        public const float DirtBelow = 0.75f;        // ниже этого под колесом земля: пыль, следы и шорох

        public TrackPath path;
        public int[] jumps;
        public Terrain terrain;

        private readonly List<Note> notes = new List<Note>();
        public IReadOnlyList<Note> Notes => notes;
        public Vector3 StartLine => path.Point(3);

        private void Awake()
        {
            FindNotes();
            GameOptions.Changed += ApplyOptions;
            ApplyOptions();
        }

        private void OnDestroy() => GameOptions.Changed -= ApplyOptions;

        private bool grassHidden;

        // Посреди города травы за домами всё равно не видно, а видеокарта продолжала её считать.
        public void HideGrass(bool hide)
        {
            if (grassHidden == hide) return;
            grassHidden = hide;
            ApplyOptions();
        }

        public void ApplyOptions()
        {
            float reach = GameOptions.DetailReach;               // 120…600 м
            terrain.detailObjectDistance = grassHidden ? 0f : Mathf.Lerp(35f, 130f, Mathf.InverseLerp(120f, 600f, reach));
            terrain.detailObjectDensity = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(120f, 350f, reach));
            terrain.heightmapPixelError = Mathf.Lerp(10f, 4f, Mathf.InverseLerp(120f, 600f, reach));
            terrain.basemapDistance = Mathf.Lerp(250f, 900f, Mathf.InverseLerp(120f, 600f, reach));
        }

        // Самые крутые повороты, не ближе 300 м друг к другу. Нужны при сборке сцены: там ставят зрителей.
        public List<Note> FindTight(int amount)
        {
            notes.Clear();
            FindNotes();
            var found = new List<Note>();
            for (int grade = 1; grade <= 6 && found.Count < amount; grade++)
                foreach (Note note in notes)
                    if (note.side != 0 && note.grade == grade && found.Count < amount && found.TrueForAll(other => Mathf.Abs(other.index - note.index) * path.spacing > 300f)) found.Add(note);
            notes.Clear();
            return found;
        }

        // Повороты находим сами: подряд идущие точки, где дорога гнётся в одну сторону.
        private void FindNotes()
        {
            int count = path.points.Length;
            for (int i = 0; i < count; i++)
            {
                float bend = path.Curvature(i);
                if (Mathf.Abs(bend) < 1f / 230f) continue;
                float turn = Mathf.Sign(bend), worst = 0f;
                int end = i;
                while (end < count && path.Curvature(end) * turn >= 1f / 260f) worst = Mathf.Max(worst, Mathf.Abs(path.Curvature(end++)));
                if (end - i >= 5) notes.Add(new Note { index = i, side = (int)turn, grade = Grade(1f / worst) });
                i = Mathf.Max(i, end);
            }
            foreach (int jump in jumps) notes.Add(new Note { index = jump, side = 0 });
            notes.Sort((a, b) => a.index.CompareTo(b.index));
        }

        public static int Grade(float radius) =>
            radius < 30f ? 1 : radius < 50f ? 2 : radius < 75f ? 3 : radius < 105f ? 4 : radius < 150f ? 5 : 6;

        // Что впереди: ближайшая подсказка и метры до неё. Предупреждаем заранее, чем быстрее едем — тем раньше.
        public bool Next(Vector3 position, float reach, out Note note, out float meters)
        {
            int here = path.NearestIndex(position), count = path.points.Length;
            meters = float.MaxValue;
            note = default;
            foreach (Note candidate in notes)
            {
                float ahead = ((candidate.index - here + count) % count) * path.spacing;
                if (ahead >= meters || ahead > reach) continue;
                meters = ahead;
                note = candidate;
            }
            return meters < float.MaxValue;
        }
    }
}
