using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.EditorTools
{
    // Сетка, в которой у каждого материала своя часть.
    public class Pile
    {
        public readonly MeshTools mesh = new MeshTools();
        public readonly List<Material> materials = new List<Material>();
        public int Part(Material material)
        {
            int index = materials.IndexOf(material);
            if (index >= 0) return index;
            materials.Add(material);
            return materials.Count - 1;
        }
    }

    // Небольшие дома с двускатной крышей: пригород и деревня. Перед дома смотрит в −Z, размеры в метрах.
    public class HouseKit
    {
        private readonly Pile pile;
        private readonly Matrix4x4 at;
        private static readonly List<Material> glasses = new List<Material>();

        public static IEnumerable<Material> Windows => glasses.Where(g => g != null).Distinct();     // ночью загораются

        public HouseKit(Pile pile, Vector3 place, Quaternion turn)
        {
            this.pile = pile;
            at = Matrix4x4.TRS(place, turn, Vector3.one);
        }

        // --- Материалы ---

        // Картинка кладётся в метрах: wide × tall — сколько места занимает один повтор.
        public static Material Skin(string name, string texture, Color tint, float wide, float tall, float smooth = 0.12f, float bump = 1f)
        {
            const string folder = "Assets/Art/Textures/World/";
            Material material = ProvingGroundBuilder.Paint(name, tint, smooth);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + texture + "_diff.jpg"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + texture + "_nor_gl.jpg"));
            material.SetFloat("_BumpScale", bump);
            material.EnableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", new Vector2(1f / wide, 1f / tall));
            return material;
        }

        private static readonly Color[] SidingTints =
        {
            new Color(0.92f, 0.92f, 0.90f), new Color(0.95f, 0.86f, 0.62f), new Color(0.52f, 0.66f, 0.72f), new Color(0.62f, 0.72f, 0.56f), new Color(0.66f, 0.30f, 0.24f), new Color(0.42f, 0.45f, 0.50f), new Color(0.90f, 0.72f, 0.58f)
        };
        public static Material Siding(int n) => Skin("Siding" + n % SidingTints.Length, "siding", SidingTints[n % SidingTints.Length], 2f, 1.6f);
        public static Material Tiles => Skin("RoofClay", "rooftile", new Color(1f, 0.92f, 0.88f), 2.6f, 2.4f, 0.2f);
        public static Material Shingles(int n) => Skin("RoofShingle" + n % 3, "shingles", new[] { new Color(1f, 1f, 1.05f), new Color(1.25f, 0.95f, 0.78f), new Color(0.82f, 1.02f, 0.92f) }[n % 3], 2f, 1.6f, 0.15f);
        public static Material Logs(int n) => Skin("LogWall" + n % 3, "logs", new[] { new Color(1f, 1f, 1f), new Color(0.72f, 0.66f, 0.62f), new Color(1.05f, 0.86f, 0.62f) }[n % 3], 3.2f, 1.45f);
        public static Material Trim => ProvingGroundBuilder.Paint("CottageTrim", new Color(0.86f, 0.85f, 0.82f), 0.25f);
        private static Material Stone => ProvingGroundBuilder.Paint("CottageBase", new Color(0.33f, 0.32f, 0.30f), 0.1f);
        public static readonly Color[] Doors = { new Color(0.42f, 0.04f, 0.03f), new Color(0.03f, 0.13f, 0.30f), new Color(0.04f, 0.22f, 0.13f), new Color(0.85f, 0.45f, 0.05f), new Color(0.20f, 0.10f, 0.05f) };
        public static Material Door(int n) => ProvingGroundBuilder.Paint("CottageDoor" + n % Doors.Length, Doors[n % Doors.Length], 0.45f);

        // Половина окон ночью светится, половина спит.
        public static Material Glass(bool lit)
        {
            Material glass = ProvingGroundBuilder.Paint(lit ? "CottageGlassLit" : "CottageGlass", new Color(0.035f, 0.05f, 0.065f), 0.9f);
            if (!lit) return glass;
            glass.EnableKeyword("_EMISSION");
            glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            glass.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/World/warm_diff.jpg"));
            glass.SetColor("_EmissionColor", Color.black);
            if (!glasses.Contains(glass)) glasses.Add(glass);
            return glass;
        }

        // --- Части ---

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Material look) =>
            pile.mesh.Quad(at.MultiplyPoint3x4(a), at.MultiplyPoint3x4(b), at.MultiplyPoint3x4(c), at.MultiplyPoint3x4(d), ua, ub, uc, ud, pile.Part(look));

        public void Box(Vector3 center, Vector3 size, Material look) => Box(center, size, look, Quaternion.identity);
        public void Box(Vector3 center, Vector3 size, Material look, Quaternion turn) => PropMaker.Box(pile.mesh, at.MultiplyPoint3x4(center), size, at.rotation * turn, pile.Part(look));

        // Коробка с двускатной крышей. Конёк идёт вдоль X, а с turned — вдоль Z, и на улицу смотрит фронтон.
        public void Body(Vector3 center, float wide, float deep, float tall, float ridge, Material wall, Material roof, Material trim, bool turned = false, float over = 0.55f)
        {
            if (turned) (wide, deep) = (deep, wide);
            Quaternion spin = Quaternion.Euler(0f, turned ? 90f : 0f, 0f);
            float x = wide * 0.5f, z = deep * 0.5f, top = tall + ridge, slope = ridge / z;
            Vector3 P(float a, float b, float c) => center + spin * new Vector3(a, b, c);
            Vector2 U(float a, float b) => new Vector2(a, b);
            const float low = -1.2f;                                    // стены уходят в склон
            void Wall(float x0, float z0, float x1, float z1, float run) =>
                Quad(P(x0, low, z0), P(x0, tall, z0), P(x1, tall, z1), P(x1, low, z1), U(0, low), U(0, tall), U(run, tall), U(run, low), wall);
            Wall(-x, z, -x, -z, deep); Wall(x, z, -x, z, wide); Wall(x, -z, x, z, deep); Wall(-x, -z, x, -z, wide);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 a = P(side * x, tall, -z), b = P(side * x, tall, z), c = P(side * x, top, 0f);
                if (side < 0f) Quad(b, c, c, a, U(0, tall), U(z, top), U(z, top), U(deep, tall), wall);
                else Quad(a, c, c, b, U(0, tall), U(z, top), U(z, top), U(deep, tall), wall);

                float eave = tall - over * slope, reach = side * (z + over), run = Mathf.Sqrt((z + over) * (z + over) + (top - eave) * (top - eave)), length = wide + over * 2f;
                Vector3 e0 = P(-x - over, eave, reach), e1 = P(x + over, eave, reach), t0 = P(-x - over, top, 0f), t1 = P(x + over, top, 0f), thick = Vector3.up * 0.2f;
                if (side < 0f)
                {
                    Quad(e0 + thick, t0 + thick, t1 + thick, e1 + thick, U(0, 0), U(0, run), U(length, run), U(length, 0), roof);
                    Quad(e1, t1, t0, e0, U(0, 0), U(0, run), U(length, run), U(length, 0), trim);
                    Quad(e0, e0 + thick, e1 + thick, e1, U(0, 0), U(0, .2f), U(length, .2f), U(length, 0), trim);
                }
                else
                {
                    Quad(e1 + thick, t1 + thick, t0 + thick, e0 + thick, U(0, 0), U(0, run), U(length, run), U(length, 0), roof);
                    Quad(e0, t0, t1, e1, U(0, 0), U(0, run), U(length, run), U(length, 0), trim);
                    Quad(e1, e1 + thick, e0 + thick, e0, U(0, 0), U(0, .2f), U(length, .2f), U(length, 0), trim);
                }
                // Ветровые доски вдоль скатов на фронтонах.
                foreach (float end in new[] { -1f, 1f })
                    Box(P(end * (x + over), (eave + top) * 0.5f + 0.08f, reach * 0.5f), new Vector3(0.1f, 0.3f, run + 0.08f), trim, spin * Quaternion.Euler(side * Mathf.Atan2(top - eave, z + over) * Mathf.Rad2Deg, 0f, 0f));
            }
        }

        // Окно на стене: рама, стекло, переплёт. turn — куда смотрит: 0 вперёд, 180 назад, 90 влево, 270 вправо.
        public void Window(Vector3 place, float turn, float wide, float tall, Material trim, bool lit, Material shutters = null)
        {
            Quaternion face = Quaternion.Euler(0f, turn, 0f);
            Box(place, new Vector3(wide + 0.26f, tall + 0.26f, 0.1f), trim, face);
            Box(place + face * Vector3.back * 0.03f, new Vector3(wide, tall, 0.1f), Glass(lit), face);
            Box(place + face * Vector3.back * 0.055f, new Vector3(0.06f, tall, 0.1f), trim, face);
            Box(place + face * new Vector3(0f, tall * 0.16f, -0.055f), new Vector3(wide, 0.06f, 0.1f), trim, face);
            if (shutters == null) return;
            foreach (float side in new[] { -1f, 1f }) Box(place + face * new Vector3(side * (wide * 0.5f + 0.33f), 0f, -0.03f), new Vector3(0.42f, tall + 0.2f, 0.07f), shutters, face);
        }

        // --- Готовые дома ---

        // Дом пригорода: сайдинг, гараж сбоку, крыльцо под навесом. Возвращает размер по земле.
        public Vector2 Suburban(System.Random dice)
        {
            float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            bool two = dice.Next(5) < 3, brick = dice.Next(4) == 0;
            float wide = Roll(8.6f, 10.4f), deep = Roll(7.4f, 8.8f), tall = two ? 5.7f : 3f, garage = 5.6f, hand = dice.Next(2) == 0 ? 1f : -1f;
            Material wall = Siding(dice.Next(7)), roof = brick ? Tiles : Shingles(dice.Next(3)), trim = Trim, door = Door(dice.Next(5)), shutters = dice.Next(2) == 0 ? Door(dice.Next(5)) : null;
            float shift = -hand * garage * 0.5f;                       // вместе с гаражом дом стоит посередине участка
            Box(new Vector3(shift, 0.1f, 0f), new Vector3(wide + 0.16f, 0.5f, deep + 0.16f), Stone);
            Body(new Vector3(shift, 0f, 0f), wide, deep, tall, Roll(2.3f, 3.2f), wall, roof, trim, dice.Next(3) == 0);
            float side = shift + hand * (wide + garage) * 0.5f, front = -deep * 0.5f, set = 0.9f;
            Body(new Vector3(side - hand * 0.05f, 0f, set * 0.5f), garage, deep - set, 2.9f, 1.7f, wall, roof, trim, true, 0.4f);
            // Ворота гаража и подъезд к ним.
            float gate = front + set - 0.02f;
            Box(new Vector3(side, 1.2f, gate), new Vector3(3.5f, 2.5f, 0.1f), trim);
            for (int k = 0; k < 4; k++) Box(new Vector3(side, 0.34f + k * 0.56f, gate - 0.05f), new Vector3(3.2f, 0.5f, 0.08f), ProvingGroundBuilder.Paint("GarageGate", new Color(0.74f, 0.74f, 0.72f), 0.35f));

            float entry = shift + hand * wide * 0.18f;
            Box(new Vector3(entry, 1.2f, front - 0.03f), new Vector3(1.3f, 2.4f, 0.12f), trim);
            Box(new Vector3(entry, 1.15f, front - 0.07f), new Vector3(1.02f, 2.15f, 0.12f), door);
            Box(new Vector3(entry, 0.1f, front - 1f), new Vector3(3f, 0.3f, 2f), Stone);
            foreach (float post in new[] { -1.35f, 1.35f }) Box(new Vector3(entry + post, 1.45f, front - 1.8f), new Vector3(0.16f, 2.6f, 0.16f), trim);
            Box(new Vector3(entry, 2.82f, front - 1f), new Vector3(3.3f, 0.16f, 2.2f), roof, Quaternion.Euler(-7f, 0f, 0f));
            for (int floor = 0; floor < (two ? 2 : 1); floor++)
            {
                float y = 1.65f + floor * 2.75f;
                foreach (float part in floor == 0 ? new[] { -0.27f } : new[] { -0.27f, 0.2f }) Window(new Vector3(shift + hand * part * wide, y, front - 0.02f), 0f, 1.5f, 1.35f, trim, dice.Next(2) == 0, shutters);
                foreach (float part in new[] { -0.28f, 0.05f, 0.3f }) Window(new Vector3(shift + part * wide, y, deep * 0.5f + 0.02f), 180f, 1.2f, 1.25f, trim, dice.Next(2) == 0);
                float edge = shift - hand * (wide * 0.5f + 0.02f);
                foreach (float part in new[] { -0.22f, 0.22f }) Window(new Vector3(edge, y, part * deep), hand > 0f ? 90f : 270f, 1f, 1.25f, trim, dice.Next(3) == 0);
            }
            Box(new Vector3(shift - hand * wide * 0.3f, tall + 1.7f, deep * 0.16f), new Vector3(0.8f, 3.2f, 0.7f), ProvingGroundBuilder.Paint("Chimney", new Color(0.35f, 0.13f, 0.09f), 0.1f));
            return new Vector2(wide + garage, deep);
        }

        // Изба: сруб, три окна на улицу, резные наличники, пристройка сзади.
        public Vector2 Izba(System.Random dice)
        {
            float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            float wide = Roll(6.4f, 7.6f), deep = Roll(8.5f, 10.5f), ridge = Roll(2.8f, 3.5f);
            bool painted = dice.Next(3) == 0;
            Material wall = painted ? Siding(new[] { 1, 2, 3 }[dice.Next(3)]) : Logs(dice.Next(3)), roof = dice.Next(2) == 0 ? Shingles(dice.Next(3)) : Tiles, trim = Trim;
            Material frame = dice.Next(3) == 0 ? trim : ProvingGroundBuilder.Paint("IzbaFrame" + dice.Next(2), dice.Next(2) == 0 ? new Color(0.05f, 0.28f, 0.52f) : new Color(0.06f, 0.36f, 0.24f), 0.3f);
            const float tall = 3.1f;
            float front = -deep * 0.5f;
            Box(new Vector3(0f, 0.15f, 0f), new Vector3(wide + 0.14f, 0.6f, deep + 0.14f), Stone);
            Body(Vector3.zero, wide, deep, tall, ridge, wall, roof, frame, true, 0.7f);
            Body(new Vector3(wide * 0.5f + 1.4f, 0f, deep * 0.18f), 2.9f, deep * 0.5f, 2.4f, 0.9f, wall, roof, trim, true, 0.3f);
            // Углы сруба.
            if (!painted) foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) Box(new Vector3(a * wide * 0.5f, tall * 0.5f, b * deep * 0.5f), new Vector3(0.42f, tall, 0.42f), wall);
            void Carved(Vector3 place, float turn)
            {
                Quaternion face = Quaternion.Euler(0f, turn, 0f);
                Window(place, turn, 0.85f, 1.2f, trim, dice.Next(2) == 0, frame);
                Box(place + face * new Vector3(0f, 0.86f, -0.06f), new Vector3(1.75f, 0.22f, 0.12f), frame, face);
                foreach (float tilt in new[] { -1f, 1f }) Box(place + face * new Vector3(tilt * 0.36f, 1.05f, -0.06f), new Vector3(0.86f, 0.12f, 0.1f), trim, face * Quaternion.Euler(0f, 0f, tilt * -22f));
                Box(place + face * new Vector3(0f, -0.76f, -0.08f), new Vector3(1.5f, 0.16f, 0.16f), frame, face);
            }
            foreach (float part in new[] { -0.3f, 0f, 0.3f }) Carved(new Vector3(part * wide, 1.75f, front - 0.05f), 0f);
            foreach (float part in new[] { -0.28f, 0.05f, 0.33f }) Carved(new Vector3(-wide * 0.5f - 0.05f, 1.75f, part * deep), 90f);
            Window(new Vector3(0f, tall + ridge * 0.36f, front - 0.02f), 0f, 0.7f, 0.8f, frame, false);
            float porch = wide * 0.5f + 1.4f, step = deep * 0.18f - deep * 0.25f;
            Box(new Vector3(porch, 1.1f, step - 0.04f), new Vector3(0.95f, 2f, 0.12f), Door(4));
            Box(new Vector3(porch, 0.12f, step - 0.7f), new Vector3(1.6f, 0.3f, 1.4f), Logs(1));
            Box(new Vector3(wide * 0.12f, tall + ridge * 0.86f, deep * 0.1f), new Vector3(0.7f, 1.9f, 0.7f), ProvingGroundBuilder.Paint("Chimney", new Color(0.35f, 0.13f, 0.09f), 0.1f));
            return new Vector2(wide, deep);
        }

        // Сарай из старых досок.
        public Vector2 Shed(System.Random dice)
        {
            Body(Vector3.zero, 3.6f, 4.4f, 2.2f, 1f, Logs(1), Shingles(dice.Next(3)), Logs(1), true, 0.3f);
            Box(new Vector3(0f, 0.95f, -2.24f), new Vector3(1.5f, 1.9f, 0.1f), Door(4));
            return new Vector2(3.6f, 4.4f);
        }
    }
}
