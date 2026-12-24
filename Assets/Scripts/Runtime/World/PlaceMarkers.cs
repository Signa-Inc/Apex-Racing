using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing
{
    // Метки на дороге в свободной езде: светящийся круг, столб света и значок над ним.
    // Наехал — внизу появляется подсказка. Enter открывает условия заезда, а без него можно просто ехать дальше.
    public class PlaceMarkers : MonoBehaviour
    {
        public GameSession session;
        public MapPlace Here { get; private set; }           // метка, на которой стоит машина

        private const float Seen = 700f;
        private Transform[] marks;
        private Transform[] signs, walls;
        private MaterialPropertyBlock block;
        private Camera view;

        private void Start()
        {
            view = session.chaseCamera.GetComponent<Camera>();
            block = new MaterialPropertyBlock();
            Material glow = Resources.Load<Material>("Map/Marker");
            Mesh ring = Ring(), wall = Wall(), card = Card();
            marks = new Transform[session.Places.Length];
            signs = new Transform[marks.Length];
            walls = new Transform[marks.Length];
            for (int i = 0; i < marks.Length; i++)
            {
                MapPlace place = session.Places[i];
                marks[i] = new GameObject("Place " + place.id).transform;
                marks[i].SetParent(transform, false);
                marks[i].SetPositionAndRotation(place.position + Vector3.up * 0.06f, place.facing);
                Color color = ColorOf(place);
                Make("Ring", ring, color * 1.1f, null, marks[i]);
                walls[i] = Make("Wall", wall, color * 0.55f, null, marks[i]);
                signs[i] = Make("Sign", card, color * 1.6f, Resources.Load<Texture2D>("Map/" + place.icon), marks[i]);
                signs[i].localPosition = Vector3.up * 5.2f;
                marks[i].gameObject.SetActive(false);
            }

            Transform Make(string title, Mesh mesh, Color color, Texture picture, Transform parent)
            {
                var part = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(parent, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = glow;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                block.Clear();
                block.SetColor("_BaseColor", color);
                block.SetTexture("_BaseMap", picture != null ? picture : Texture2D.whiteTexture);
                renderer.SetPropertyBlock(block);
                return part.transform;
            }
        }

        // Гонка киноварная, как главное действие, остальное бумажное.
        private static Color ColorOf(MapPlace place) => place.kind == RaceKind.None && place.story < 0 ? UiKit.Paper : UiKit.Accent;

        private void LateUpdate()
        {
            bool free = session.race.Kind == RaceKind.None && !session.menu.IsOpen && !session.garage.IsOpen;
            Vector3 car = session.car.transform.position;
            Here = null;
            for (int i = 0; i < marks.Length; i++)
            {
                MapPlace place = session.Places[i];
                float far = Vector3.Distance(place.position, car);
                bool shown = free && far < Seen && !session.photo.IsOpen && !session.replay.IsOpen;
                if (marks[i].gameObject.activeSelf != shown) marks[i].gameObject.SetActive(shown);
                if (!shown) continue;
                // Издалека значок растёт, иначе его не разглядеть.
                float size = Mathf.Lerp(2.2f, 9f, far / 400f);
                signs[i].localPosition = Vector3.up * ((place.kind == RaceKind.Circuit ? 8.2f : 4.4f) + size * 0.5f);     // на круге над дорогой висит вывеска: значок выше неё
                signs[i].localScale = Vector3.one * size;
                signs[i].rotation = Quaternion.LookRotation(signs[i].position - view.transform.position, Vector3.up);
                // Изнутри стенка света красила бы весь экран.
                walls[i].gameObject.SetActive(Vector3.Distance(place.position, view.transform.position) > 11f);
                if (session.Driving && far < MapPlace.Reach) Here = place;
            }
            if (session.Target != null && Vector3.Distance(session.Target.position, car) < 14f) session.Target = null;    // приехали
        }

        // Кольцо на земле: ярче к внешнему краю. Прозрачность лежит в цвете вершин.
        private static Mesh Ring()
        {
            const int sides = 48;
            var points = new Vector3[sides * 3];
            var tints = new Color[points.Length];
            var faces = new int[sides * 12];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                points[i * 3] = way * 2.6f;
                points[i * 3 + 1] = way * 4.7f;
                points[i * 3 + 2] = way * 5.1f;
                tints[i * 3] = new Color(1f, 1f, 1f, 0f);
                tints[i * 3 + 1] = Color.white;
                tints[i * 3 + 2] = new Color(1f, 1f, 1f, 0f);
                int next = (i + 1) % sides;
                for (int k = 0; k < 2; k++)
                {
                    int f = i * 12 + k * 6, a0 = i * 3 + k, b0 = next * 3 + k;
                    faces[f] = a0; faces[f + 1] = a0 + 1; faces[f + 2] = b0;
                    faces[f + 3] = b0; faces[f + 4] = a0 + 1; faces[f + 5] = b0 + 1;
                }
            }
            return Build("Marker Ring", points, tints, faces, null);
        }

        // Стенка света, которая сходит на нет кверху.
        private static Mesh Wall()
        {
            const int sides = 48;
            var points = new Vector3[sides * 2];
            var tints = new Color[points.Length];
            var faces = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 4.8f;
                points[i * 2] = way;
                points[i * 2 + 1] = way + Vector3.up * 3.2f;
                tints[i * 2] = new Color(1f, 1f, 1f, 0.5f);
                tints[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
                int next = (i + 1) % sides;
                faces[i * 6] = i * 2; faces[i * 6 + 1] = i * 2 + 1; faces[i * 6 + 2] = next * 2;
                faces[i * 6 + 3] = next * 2; faces[i * 6 + 4] = i * 2 + 1; faces[i * 6 + 5] = next * 2 + 1;
            }
            return Build("Marker Wall", points, tints, faces, null);
        }

        private static Mesh Card() => Build("Marker Card",
            new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
            new[] { Color.white, Color.white, Color.white, Color.white }, new[] { 0, 1, 2, 0, 2, 3 },
            new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });

        private static Mesh Build(string title, Vector3[] points, Color[] tints, int[] faces, Vector2[] uv)
        {
            var mesh = new Mesh { name = title, vertices = points, colors = tints, triangles = faces, uv = uv ?? new Vector2[points.Length] };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
