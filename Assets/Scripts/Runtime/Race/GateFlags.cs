using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Флаги контрольных ворот: яркие — ближайшие, бледные — следующие за ними, красные — пропущенные.
    public class GateFlags : MonoBehaviour
    {
        public GameSession session;
        public Material material;

        private const float Tall = 5.4f;
        private static readonly Color Soon = new Color(1f, 0.30f, 0.05f), Later = new Color(0.85f, 0.84f, 0.80f), Lost = new Color(1f, 0.04f, 0.04f);

        private class Pair
        {
            public Transform root;
            public Transform[] sides = new Transform[2];
            public MeshRenderer[] cloths = new MeshRenderer[2];
        }

        private readonly List<Pair> pairs = new List<Pair>();
        private MaterialPropertyBlock look;

        public static Checkpoints Current(RaceControl race) => race.Circuit?.Player.laps.gates ?? race.Trial?.laps.gates;

        private void Awake()
        {
            look = new MaterialPropertyBlock();
            Mesh pole = Slab(0f, 0f, 0.09f, Tall, 0f), cloth = Slab(0.09f, 1.7f, 1.9f, Tall - 1.7f, 0.6f);
            for (int i = 0; i < 2; i++)
            {
                var pair = new Pair { root = new GameObject("Gate " + i).transform };
                pair.root.SetParent(transform, false);
                for (int k = 0; k < 2; k++)
                {
                    pair.sides[k] = new GameObject(k == 0 ? "Left" : "Right").transform;
                    pair.sides[k].SetParent(pair.root, false);
                    Part("Pole", pole, pair.sides[k]);
                    pair.cloths[k] = Part("Cloth", cloth, pair.sides[k]);
                }
                pair.root.gameObject.SetActive(false);
                pairs.Add(pair);
            }
        }

        private MeshRenderer Part(string title, Mesh mesh, Transform parent)
        {
            var item = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            var shown = item.GetComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Tint(shown, new Color(0.10f, 0.10f, 0.11f));
            return shown;
        }

        private void Tint(MeshRenderer shown, Color color)
        {
            look.SetColor("_BaseColor", color);
            shown.SetPropertyBlock(look);
        }

        // Плоский прямоугольник со скошенным верхом, виден с обеих сторон.
        private static Mesh Slab(float x, float y, float wide, float tall, float slant)
        {
            Vector3 a = new Vector3(x, y), b = new Vector3(x, y + tall), c = new Vector3(x + wide, y + tall - slant), d = new Vector3(x + wide, y + slant * 0.6f);
            var mesh = new Mesh { name = "Gate" };
            mesh.vertices = new[] { a, b, c, d };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            RaceControl race = session.race;
            Checkpoints points = race.Kind == RaceKind.None || race.ShowResults ? null : Current(race);
            for (int i = 0; i < pairs.Count; i++)
            {
                // За последними воротами круга снова идут первые, но не за финишем гонки.
                int number = points == null ? 0 : points.Next + i;
                bool last = race.Circuit != null && race.Circuit.Player.laps.Lap >= race.Circuit.Laps;
                bool shown = points != null && (number < points.gates.Length || !last) && !(points.Missed && i > 0);
                pairs[i].root.gameObject.SetActive(shown);
                if (!shown) continue;
                Checkpoints.Gate gate = points.gates[number % points.gates.Length];
                pairs[i].root.SetPositionAndRotation(gate.place, Quaternion.LookRotation(gate.along, Vector3.up));
                Color color = points.Missed ? Lost : i == 0 ? Soon : Later;
                for (int k = 0; k < 2; k++)
                {
                    // Полотнище смотрит наружу: в проезд ничего не торчит.
                    pairs[i].sides[k].localPosition = new Vector3(k == 0 ? -gate.half : gate.half, -0.3f, 0f);
                    pairs[i].sides[k].localScale = new Vector3(k == 0 ? -1f : 1f, 1f, 1f);
                    Tint(pairs[i].cloths[k], color);
                }
            }
        }
    }
}
