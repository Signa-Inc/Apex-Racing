using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Лес. Земля Unity рисует каждое дерево отдельной командой, и тысячи елей съедали половину кадра даже в городе.
    // Поэтому картинку деревьев ставим обычными предметами: видеокарта сама отбирает видимые и рисует их пачками.
    // Стволы для столкновений остаются в земле.
    public class Forest : MonoBehaviour
    {
        // Осенняя раскраска листвы: светлые и тёмные веточки одного цвета. Первая пара — обычная зелень.
        [System.Serializable]
        public class Palette
        {
            public Material light, shade;
        }

        public Terrain terrain;
        public Palette[] palettes = new Palette[0];
        public int leafyFrom = 3, leafyTo = 5;   // какие виды деревьев лиственные

        private readonly List<LODGroup> trees = new List<LODGroup>();
        public int Count => trees.Count;

        private void Awake()
        {
            TerrainData data = terrain.terrainData;
            Vector3 size = data.size, corner = terrain.transform.position;
            TreePrototype[] kinds = data.treePrototypes;
            int colors = Mathf.Max(1, palettes.Length);
            var samples = new GameObject[kinds.Length, colors];
            var store = new GameObject("Samples");
            store.SetActive(false);
            store.transform.SetParent(transform, false);
            for (int i = 0; i < kinds.Length; i++)
                for (int color = 0; color < colors; color++)
                {
                    if (color > 0 && !Leafy(i)) continue;
                    GameObject sample = samples[i, color] = Instantiate(kinds[i].prefab, store.transform);
                    foreach (Collider collider in sample.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);
                    foreach (Transform child in sample.GetComponentsInChildren<Transform>(true))
                        if (child != null && child != sample.transform && child.GetComponent<Renderer>() == null && child.childCount == 0) DestroyImmediate(child.gameObject);
                    if (color > 0) Dye(sample, palettes[color]);
                }
            foreach (TreeInstance tree in data.treeInstances)
            {
                Vector3 place = corner + Vector3.Scale(tree.position, size);
                int shade = colors > 1 && Leafy(tree.prototypeIndex) ? PaletteAt(place) : 0;
                GameObject item = Instantiate(samples[tree.prototypeIndex, shade], place, Quaternion.Euler(0f, tree.rotation * Mathf.Rad2Deg, 0f), transform);
                item.transform.localScale = new Vector3(tree.widthScale, tree.heightScale, tree.widthScale);
                trees.Add(item.GetComponent<LODGroup>());
            }
            Destroy(store);
            terrain.treeDistance = 0f;                 // картинку деревьев земля больше не рисует
        }

        private bool Leafy(int kind) => kind >= leafyFrom && kind <= leafyTo;

        // Цвет меняется рощами: рядом растут похожие деревья, но с примесью других.
        private int PaletteAt(Vector3 p)
        {
            float grove = Mathf.PerlinNoise(p.x * 0.006f + 40f, p.z * 0.006f + 70f) + (Mathf.PerlinNoise(p.x * 0.31f + 9f, p.z * 0.31f + 3f) - 0.5f) * 0.55f;
            return Mathf.Clamp(Mathf.FloorToInt((grove - 0.42f) / 0.11f) + 1, 0, palettes.Length - 1);
        }

        private void Dye(GameObject sample, Palette palette)
        {
            foreach (Renderer part in sample.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = part.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = slots[i] == palettes[0].light ? palette.light : slots[i] == palettes[0].shade ? palette.shade : slots[i];
                part.sharedMaterials = slots;
            }
        }
    }
}
