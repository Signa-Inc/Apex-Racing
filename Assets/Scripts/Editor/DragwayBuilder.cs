using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Драг-полоса на террасе к востоку от города: миля прямой и место, чтобы затормозить.
    // Землю под неё ровняет Tools/World/make_dragway.py, числа там те же.
    public static class DragwayBuilder
    {
        public const float X = 2030f, Y = 22f, From = -1450f, To = 800f, StartZ = -1400f, Half = 10f;
        private const float WayZ = -962f, Gap = 12f;         // середина и половина проёма для съезда
        public static readonly Vector3 StartLine = new Vector3(X, Y, StartZ);

        private static Vector3 At(float x, float y, float z) => new Vector3(X + x, Y + y, z);
        public static bool AtWay(Vector3 p) => Mathf.Abs(p.z - WayZ) < Gap + 2f;
        private static bool InGap(float x, float z) => x < 0f && Mathf.Abs(z - WayZ) < Gap;

        // Путь нужен раньше всего остального: к нему подводят съезд.
        public static TrackPath Path()
        {
            var path = new GameObject("Dragway Path").AddComponent<TrackPath>();
            int count = Mathf.RoundToInt((To - From) / 5f) + 1;
            path.points = new Vector3[count];
            for (int i = 0; i < count; i++) path.points[i] = At(0f, 0f, From + i * 5f);
            path.spacing = 5f;
            path.width = Half * 2f;
            path.open = true;
            return path;
        }

        public static void Build(TrackPath path, List<Light> lamps, RaceControl race)
        {
            Transform parent = new GameObject("Dragway").transform;
            Pave(parent);
            Walls(parent);
            race.startLine = StartLine;
            race.dragFinishes = new GameObject[DragRace.Lengths.Length];
            for (int i = 0; i < DragRace.Lengths.Length; i++) race.dragFinishes[i] = Finish(DragRace.Lengths[i], i);
            StartArea(parent);
            Runoff(parent);
            ProvingGroundBuilder.BuildMasts(path, 12, lamps);
            Debug.Log($"[SETUP] Dragway: {To - From:0} m");
        }

        // --- Полотно: асфальт, бетон на старте, накатанные следы и разметка ---

        private static void Pave(Transform parent)
        {
            const float slab = 120f;                        // м бетона от начала полосы
            MeshTools road = new MeshTools(), concrete = new MeshTools(), paint = new MeshTools(), rubber = new MeshTools();
            void Lay(MeshTools mesh, float x0, float x1, float z0, float z1, float y, int part = 0) =>
                mesh.Flat(At((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), x1 - x0, z1 - z0, 0f, part);
            Lay(concrete, -Half, Half, From, From + slab, 0f);
            for (float z = From + slab; z < To; z += 25f) Lay(road, -Half, Half, z, Mathf.Min(z + 25f, To), 0f);
            for (float z = From; z < To; z += 25f)
            {
                float end = Mathf.Min(z + 25f, To);
                foreach (float x in new[] { -Half + 0.5f, -0.24f, 0.12f, Half - 0.62f }) Lay(paint, x, x + 0.12f, z, end, 0.012f);
            }
            // Резина на асфальте: у старта густо, дальше сходит на нет.
            float[] stops = { StartZ - 6f, StartZ + 70f, StartZ + 190f, StartZ + 420f };
            for (int k = 0; k < 3; k++)
                foreach (float lane in new[] { -DragRace.LaneOffset, DragRace.LaneOffset })
                    foreach (float wheel in new[] { -0.78f, 0.78f })
                        for (float z = stops[k]; z < stops[k + 1]; z += 10f) Lay(rubber, lane + wheel - 0.24f, lane + wheel + 0.24f, z, Mathf.Min(z + 10f, stops[k + 1]), 0.006f, k);
            Checkers(paint, StartZ, 2);
            // Метки каждые 100 м по краям.
            for (float m = 100f; m < 1600f; m += 100f)
                foreach (float x in new[] { -8.2f, 8.2f }) Lay(paint, x - 0.7f, x + 0.7f, StartZ + m - 0.12f, StartZ + m + 0.12f, 0.012f);

            GameObject track = ProvingGroundBuilder.CreateMesh("Dragway Road", road.Save("DragwayRoad"), 1f, 1f, ProvingGroundBuilder.Textured("DragAsphalt", "asphalt_track", new Color(1.15f, 1.3f, 1.42f), 0.12f, 1f));
            GameObject pad = ProvingGroundBuilder.CreateMesh("Dragway Pad", concrete.Save("DragwayPad"), 1f, 1f, CityBuilder.Surface("DragConcrete", "concrete", new Color(0.62f, 0.65f, 0.76f), 0.25f, 0.2f));
            GameObject lines = ProvingGroundBuilder.CreateMesh("Dragway Paint", paint.Save("DragwayPaint"), null, null, PropMaker.White);
            GameObject marks = ProvingGroundBuilder.CreateMesh("Dragway Rubber", rubber.Save("DragwayRubber"), null, null, Marks(0.62f), Marks(0.38f), Marks(0.18f));
            foreach (GameObject item in new[] { track, pad, lines, marks }) item.transform.SetParent(parent);
            foreach (GameObject item in new[] { track, pad }) ProvingGroundBuilder.wetRoads.Add(ProvingGroundBuilder.Wet(item, "WetTrack", 0.6f, 0.75f));
        }

        private static Material Marks(float strength)
        {
            Material material = ProvingGroundBuilder.Paint("DragRubber" + Mathf.RoundToInt(strength * 100f), new Color(0.02f, 0.02f, 0.022f, strength), 0.42f);
            ProvingGroundBuilder.SetBlend(material, UnityEngine.Rendering.BlendMode.SrcAlpha, UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            return material;
        }

        private static void Checkers(MeshTools mesh, float line, int rows)
        {
            for (int x = 0; x < 19; x++)
                for (int z = 0; z < rows; z++)
                    if ((x + z) % 2 == 0) mesh.Flat(At(x - 9f, 0.016f, line + z - rows * 0.5f + 0.5f), 1f, 1f);
        }

        // --- Бетонные стенки с рекламой ---

        private static void Walls(Transform parent)
        {
            Material concrete = ProvingGroundBuilder.Textured("StandConcrete", "painted_concrete", new Color(0.92f, 0.63f, 0.84f), 0.4f, 1f)      /* картинка сама зелёная */;
            var smooth = new PhysicsMaterial("WallSlide") { dynamicFriction = 0.05f, staticFriction = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            UnityEditor.AssetDatabase.CreateAsset(smooth, "Assets/Art/Meshes/WallSlide.asset");
            foreach (float side in new[] { -1f, 1f })
            {
                float at = side * (Half + 0.2f);
                foreach ((float a, float b) in side < 0f ? new[] { (From, WayZ - Gap), (WayZ + Gap, To) } : new[] { (From, To) })
                {
                    var wall = new MeshTools();
                    for (float z = a; z < b - 0.01f; z += 6f)
                    {
                        float long_ = Mathf.Min(6f, b - z);
                        int number = Mathf.RoundToInt((z - From) / 6f);
                        bool ad = z < StartZ + 420f ? number % 3 != 0 : number % 12 < 2;
                        PropMaker.Box(wall, At(at, 0.5f, z + long_ * 0.5f), new Vector3(0.36f, 1f, long_ - 0.03f), Quaternion.identity);
                        if (ad) PropMaker.Box(wall, At(at - side * 0.19f, 0.52f, z + long_ * 0.5f), new Vector3(2.7f, 0.82f, 0.02f), Quaternion.Euler(0f, side * 90f, 0f), 1, PropMaker.Banner(number), 2);
                    }
                    GameObject item = ProvingGroundBuilder.CreateMesh("Dragway Wall", wall.Save("DragwayWall" + (side > 0f ? "R" : a == From ? "L0" : "L1")), null, null, concrete, PropMaker.Dark, PropMaker.Ads());
                    item.transform.SetParent(parent);
                    var box = item.AddComponent<BoxCollider>();
                    box.center = At(at, 1f, (a + b) * 0.5f);
                    box.size = new Vector3(0.4f, 2f, b - a);
                    box.sharedMaterial = smooth;
                    item.AddComponent<Solid>().matter = Matter.Metal;
                }
            }
        }

        // --- Арки ---

        private static Transform Arch(string name, float z, float height)
        {
            Transform arch = new GameObject(name).transform;
            foreach (float x in new[] { -Half - 0.9f, Half + 0.9f }) ProvingGroundBuilder.Block(arch, "Post", PropMaker.Steel, At(x, 3.8f, z), new Vector3(0.5f, 7.6f, 0.5f));
            ProvingGroundBuilder.Block(arch, "Top", PropMaker.Dark, At(0f, 7.1f, z), new Vector3(Half * 2f + 2.3f, height, 0.7f));
            ProvingGroundBuilder.Block(arch, "Stripe", ProvingGroundBuilder.Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f)), At(0f, 7.1f - height * 0.5f - 0.1f, z), new Vector3(Half * 2f + 2.3f, 0.2f, 0.74f));
            return arch;
        }

        // Финиш у каждой дистанции свой. Видно только тот, до которого едут.
        private static GameObject Finish(float length, int index)
        {
            float z = StartZ + length;
            Transform end = Arch("Drag Finish " + index, z, 1.7f);
            PropMaker.FinishSign(end, At(0f, 7.1f, z), 1.6f, false);
            var cells = new MeshTools();
            Checkers(cells, z, 4);
            PropMaker.Shape(end, "Checkers", cells.Save("DragFinishLine" + index), Vector3.zero, Quaternion.identity, PropMaker.White);
            end.gameObject.AddComponent<Solid>().matter = Matter.Metal;
            end.gameObject.SetActive(false);
            return end.gameObject;
        }

        // --- Старт: арка, трибуны, вышка судей, палатки ---

        private static void StartArea(Transform parent)
        {
            Transform gate = Arch("Drag Gantry", StartZ + 1f, 1.3f);
            gate.SetParent(parent);
            gate.gameObject.AddComponent<Solid>().matter = Matter.Metal;
            var top = new MeshTools();
            for (int k = 0; k < 4; k++)
                foreach (float face in new[] { 180f, 0f })
                    PropMaker.Box(top, At(-7.8f + k * 5.2f, 7.1f, StartZ + 1f), new Vector3(5f, 1.24f, 0.76f), Quaternion.Euler(0f, face, 0f), 0, PropMaker.Banner(k * 2 + 1), 1);
            GameObject ads = ProvingGroundBuilder.CreateMesh("Drag Gantry Ads", top.Save("DragGantryAds"), null, null, PropMaker.Dark, PropMaker.Ads("BannersLit", 0f));
            ads.transform.SetParent(gate);

            for (int k = 0; k < 3; k++) ProvingGroundBuilder.Grandstand(parent, At(-Half - 4f, -0.1f, StartZ + 30f + k * 38f), 90f, 6 + k);
            ProvingGroundBuilder.Grandstand(parent, At(Half + 4f, -0.1f, StartZ + 60f), -90f, 9);

            Material wall = ProvingGroundBuilder.Paint("BuildingWall", new Color(0.5f, 0.52f, 0.54f)), glass = ProvingGroundBuilder.Metal("BuildingGlass", new Color(0.05f, 0.07f, 0.09f), 0.8f);
            Material orange = ProvingGroundBuilder.Paint("BuildingOrange", new Color(0.85f, 0.3f, 0.05f));
            // Вышка судей справа от линии: оттуда видно и старт, и финиш.
            Vector3 tower = At(Half + 9f, -0.1f, StartZ + 8f);
            ProvingGroundBuilder.Block(parent, "Tower Base", wall, tower + Vector3.up * 4f, new Vector3(6f, 8f, 9f));
            ProvingGroundBuilder.Block(parent, "Tower Room", glass, tower + Vector3.up * 9.4f, new Vector3(7.4f, 2.8f, 10.4f));
            ProvingGroundBuilder.Block(parent, "Tower Roof", orange, tower + Vector3.up * 11f, new Vector3(8.6f, 0.4f, 11.6f));
            foreach (float y in new[] { 3f, 6f }) ProvingGroundBuilder.Block(parent, "Tower Window", glass, tower + new Vector3(-3.02f, y, 0f), new Vector3(0.1f, 1.2f, 7f));

            Color[] cloths = { new Color(0.8f, 0.06f, 0.04f), new Color(0.95f, 0.62f, 0.03f), new Color(0.03f, 0.2f, 0.6f), new Color(0.85f, 0.85f, 0.83f) };
            Material Cloth(int n) => ProvingGroundBuilder.Paint("FlagCloth" + n % cloths.Length, cloths[n % cloths.Length], 0.15f);
            for (int k = 0; k < 12; k++)
            {
                float z = StartZ - 40f + k * 24f;
                foreach (float side in new[] { -1f, 1f }) PropMaker.Flag(parent, At(side * (Half + 2f), -0.1f, z), Quaternion.identity, Cloth(k + (side > 0f ? 1 : 0)));
            }
            // За стартом: палатки команд, бочки, ящики, покрышки.
            for (int k = 0; k < 4; k++)
            {
                float x = k < 2 ? -Half - 5f - k * 5f : Half + 5f + (k - 2) * 5f;
                Vector3 place = At(x, -0.1f, StartZ - 32f);
                PropMaker.Umbrella(parent, place, Cloth(k));
                PropMaker.Model(parent, k % 2 == 0 ? "Barrel_01" : "barrel_03", place + new Vector3(1.6f, 0f, 1.2f), k * 40f, Matter.Tin, 20f, 0.4f);
                PropMaker.Model(parent, "wooden_crate_01", place + new Vector3(-1.4f, 0f, 1.1f), k * 25f, Matter.Wood, 9f, 0f);
                PropMaker.Tyres(parent, place + new Vector3(0.4f, 0f, 2f), Quaternion.identity, PropMaker.Rubber);
            }
            for (int k = 0; k < 8; k++)
            {
                float side = k % 2 == 0 ? 1f : -1f;
                PropMaker.Billboard(parent, At(side * (Half + 13f), -0.1f, StartZ + 230f + k * 190f), Quaternion.LookRotation(new Vector3(-side * 0.5f, 0f, -1f)), k + 1, PropMaker.Ads("BannersLit", 0f), false);
            }
        }

        // Конец полосы: стена из покрышек и щиты.
        private static void Runoff(Transform parent)
        {
            Material white = ProvingGroundBuilder.Paint("TyreWhite", new Color(0.75f, 0.75f, 0.73f), 0.25f), red = ProvingGroundBuilder.Paint("TyreRed", new Color(0.6f, 0.04f, 0.03f), 0.25f);
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 30; k++) PropMaker.Tyres(parent, At(-9.7f + k * 0.67f, 0f, To - 1.5f + row * 0.7f), Quaternion.Euler(0f, k * 40f, 0f), (k + row) % 4 == 0 ? red : (k + row) % 4 == 2 ? white : PropMaker.Rubber);
            for (int k = 0; k < 6; k++) PropMaker.AdBoard(parent, At(-7.8f + k * 3.1f, -0.1f, To + 2f), Quaternion.Euler(0f, 180f, 0f), k, PropMaker.Ads());
        }
    }
}
