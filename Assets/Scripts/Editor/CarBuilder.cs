using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing.EditorTools
{
    // Собирает машину: один объект с физикой и звуком и внутри него все модели, из которых видна одна.
    public static class CarBuilder
    {
        private const string Folder = "Assets/Art/Cars";
        private const string TextureFolder = Folder + "/S15/Textures";
        private const string SoundFolder = "Assets/Art/Audio";

        // Что пишет рядом с моделью Tools/Blender/convert_car.py.
        [System.Serializable]
        private class ModelFacts
        {
            [System.Serializable]
            public class Finish
            {
                public string name, texture;
                public float[] color;
                public float metallic, smoothness;
                public bool cut;
            }

            public float wheelRadius, tireWidth, wheelbase, frontTrack, rearTrack;
            public Vector3 steering, steeringAxis, low, high;
            public Finish[] materials;
        }

        // Чего нет в файле модели: где фары и труба. id как в CarLibrary, folder — папка с моделью.
        private class Shape
        {
            public string id, folder;
            public Vector3 lamp, exhaust;      // правая фара; срез трубы
            public bool twin;                  // такая же труба с другой стороны
            public Color leather = new Color(0.045f, 0.04f, 0.038f);
        }

        private static readonly Shape[] Shapes =
        {
            new Shape { id = "r34", folder = "R34", lamp = new Vector3(0.6f, 0.66f, 2.1f), exhaust = new Vector3(-0.41f, 0.35f, -2.32f) },
            new Shape { id = "supra", folder = "Supra", lamp = new Vector3(0.55f, 0.62f, 2.05f), exhaust = new Vector3(-0.55f, 0.29f, -2.2f), leather = new Color(0.3f, 0.2f, 0.13f) },
            new Shape { id = "m5e34", folder = "M5E34", lamp = new Vector3(0.56f, 0.56f, 2.12f), exhaust = new Vector3(-0.58f, 0.28f, -2.28f) },
            new Shape { id = "p911", folder = "P911", lamp = new Vector3(0.62f, 0.62f, 1.78f), exhaust = new Vector3(-0.46f, 0.25f, -2.2f), twin = true },
            new Shape { id = "s1", folder = "S1", lamp = new Vector3(0.34f, 0.55f, 2f), exhaust = new Vector3(-0.52f, 0.24f, -2f) },
            new Shape { id = "ae86", folder = "AE86", lamp = new Vector3(0.6f, 0.72f, 1.95f), exhaust = new Vector3(-0.5f, 0.24f, -2.12f) },
            new Shape { id = "rx7", folder = "RX7", lamp = new Vector3(0.68f, 0.6f, 1.85f), exhaust = new Vector3(-0.52f, 0.3f, -2.18f) },
            new Shape { id = "r35", folder = "R35", lamp = new Vector3(0.72f, 0.72f, 1.88f), exhaust = new Vector3(-0.56f, 0.3f, -2.34f), twin = true },
            new Shape { id = "m5f90", folder = "M5F90", lamp = new Vector3(0.72f, 0.7f, 2.05f), exhaust = new Vector3(-0.58f, 0.36f, -2.52f), twin = true, leather = new Color(0.16f, 0.05f, 0.02f) },
            new Shape { id = "vaz2107", folder = "VAZ", lamp = new Vector3(0.56f, 0.68f, 1.78f), exhaust = new Vector3(-0.4f, 0.22f, -2.2f) },
            new Shape { id = "gt500", folder = "GT500", lamp = new Vector3(0.72f, 0.72f, 1.95f), exhaust = new Vector3(-0.58f, 0.3f, -2.38f), twin = true },
            new Shape { id = "gt3", folder = "GT3", lamp = new Vector3(0.72f, 0.7f, 1.75f), exhaust = new Vector3(-0.08f, 0.28f, -2.25f), twin = true },
            new Shape { id = "turbos", folder = "TurboS", lamp = new Vector3(0.7f, 0.72f, 1.72f), exhaust = new Vector3(-0.5f, 0.31f, -2.27f), twin = true, leather = new Color(0.34f, 0.12f, 0.045f) },
            new Shape { id = "f40", folder = "F40", lamp = new Vector3(0.68f, 0.62f, 1.95f), exhaust = new Vector3(0f, 0.28f, -2.12f), leather = new Color(0.4f, 0.02f, 0.012f) },
            new Shape { id = "chiron", folder = "Chiron", lamp = new Vector3(0.72f, 0.62f, 1.95f), exhaust = new Vector3(-0.12f, 0.345f, -2.17f), twin = true, leather = new Color(0.03f, 0.06f, 0.14f) },
            new Shape { id = "laferrari", folder = "LaFerrari", lamp = new Vector3(0.75f, 0.62f, 1.75f), exhaust = new Vector3(-0.75f, 0.34f, -2.08f), twin = true, leather = new Color(0.05f, 0.05f, 0.052f) },
            new Shape { id = "revuelto", folder = "Revuelto", lamp = new Vector3(0.8f, 0.55f, 1.9f), exhaust = new Vector3(-0.19f, 0.82f, -2.23f), twin = true },
            new Shape { id = "gemera", folder = "Gemera", lamp = new Vector3(0.7f, 0.6f, 1.95f), exhaust = new Vector3(-0.4f, 1.05f, -1.67f), twin = true, leather = new Color(0.3f, 0.2f, 0.08f) },
            new Shape { id = "p1", folder = "P1", lamp = new Vector3(0.72f, 0.6f, 1.85f), exhaust = new Vector3(0f, 0.575f, -2.13f), leather = new Color(0.035f, 0.035f, 0.037f) },
            new Shape { id = "zonda", folder = "Zonda", lamp = new Vector3(0.65f, 0.55f, 1.95f), exhaust = new Vector3(0f, 0.51f, -2.31f), leather = new Color(0.22f, 0.012f, 0.01f) }
        };

        // rival — машина соперника: за рулём компьютер, вдали видна упрощённая модель.
        public static Vehicle Build(Vector3 position, bool rival = false)
        {
            if (!rival) ConfigureModel();
            var car = new GameObject(rival ? "Rival" : "Car", typeof(Rigidbody));
            car.transform.position = position;
            var vehicle = car.AddComponent<Vehicle>();
            if (rival) car.AddComponent<RivalDriver>();
            else
            {
                car.AddComponent<KeyboardDriver>();
                car.AddComponent<PerformanceMeter>();
            }
            var visual = car.AddComponent<CarVisual>();
            visual.simpleLights = rival;
            if (!rival) car.AddComponent<DriftScore>();
            car.AddComponent<TireEffects>().smokeMaterial = ProvingGroundBuilder.Transparent("TireSmoke", ProvingGroundBuilder.SmokePath, true);
            car.AddComponent<TireMarks>().material = ProvingGroundBuilder.Transparent("TireMarks", ProvingGroundBuilder.MarkPath, false);
            AddSound(car);
            car.GetComponent<CarAudio>().distant = rival;
            if (!rival) car.GetComponent<CarAudio>().hornSound = Sound("Loops/horn");
            car.AddComponent<CarEffects>().Set(ProvingGroundBuilder.Additive("GlowAdd", "Assets/Art/Effects/Glow.png"), ProvingGroundBuilder.GetMaterial("Chips", "Universal Render Pipeline/Particles/Simple Lit"));

            var models = new List<CarModel> { BuildSilvia(car.transform, rival) };
            foreach (Shape shape in Shapes)
                models.Add(BuildModel(shape, car.transform, rival));
            visual.models = models.ToArray();
            for (int i = 1; i < models.Count; i++) models[i].gameObject.SetActive(false);
            foreach (Transform part in car.GetComponentsInChildren<Transform>(true))
                if (part != car.transform) part.gameObject.layer = ProvingGroundBuilder.CarLayer; // гараж показывает только себя и машину
            return vehicle;
        }

        private static CarModel BuildSilvia(Transform car, bool rival)
        {
            var facts = new ModelFacts
            {
                wheelRadius = 0.316f, tireWidth = 0.235f,
                // Место и наклон руля напечатал Tools/Blender/convert_s15.py.
                steering = new Vector3(0.3617f, 0.7597f, 0.2115f), steeringAxis = new Vector3(0f, 0.3058f, -0.9521f)
            };
            var shape = new Shape { id = "s15", folder = "S15", lamp = new Vector3(0.62f, 0.66f, 2.12f), exhaust = new Vector3(-0.39f, 0.27f, -2.27f) };
            CarModel model = Assemble(shape, facts, SilviaMaterials(), car, rival, out Transform shell);
            AddCollider(shell.gameObject, new Vector3(0f, 0.55f, 0f), new Vector3(1.66f, 0.6f, 4.38f));
            AddCollider(shell.gameObject, new Vector3(0f, 1.02f, -0.4f), new Vector3(1.2f, 0.44f, 1.7f));
            return model;
        }

        private static CarModel BuildModel(Shape shape, Transform car, bool rival)
        {
            var facts = JsonUtility.FromJson<ModelFacts>(File.ReadAllText($"{Folder}/{shape.folder}/car.json"));
            CarModel model = Assemble(shape, facts, PlainMaterials(shape, facts), car, rival, out Transform shell);
            Vector3 middle = (facts.low + facts.high) * 0.5f, size = facts.high - facts.low;
            AddCollider(shell.gameObject, new Vector3(0f, 0.55f, middle.z), new Vector3(size.x * 0.88f, 0.6f, size.z - 0.12f)); // ширина вместе с зеркалами
            float roof = facts.high.y;
            AddCollider(shell.gameObject, new Vector3(0f, (0.8f + roof) * 0.5f, -0.35f), new Vector3(1.2f, roof - 0.8f, 1.7f));
            return model;
        }

        // Машина потока: та же модель, но без настройки, салона с рулём и сложной физики.
        private static readonly Shape[] TrafficShapes =
        {
            new Shape { folder = "M2" }, new Shape { folder = "G63" }
        };
        private static readonly Dictionary<string, Dictionary<string, Material>> trafficMaterials = new Dictionary<string, Dictionary<string, Material>>();
        private static readonly Color[] RearGlow = { Color.black, new Color(0.9f, 0.02f, 0.012f), new Color(5f, 0.09f, 0.05f) };

        public static TrafficCar BuildTraffic(Transform parent, string folder, Material paint, bool taxi, Material headlight)
        {
            Shape shape = Shapes.Concat(TrafficShapes).First(s => s.folder == folder);
            var facts = JsonUtility.FromJson<ModelFacts>(File.ReadAllText($"{Folder}/{folder}/car.json"));
            if (!trafficMaterials.TryGetValue(folder, out Dictionary<string, Material> shared) || shared["Tire"] == null)
                trafficMaterials[folder] = shared = PlainMaterials(shape, facts);
            var materials = new Dictionary<string, Material>(shared) { ["Paint"] = paint, ["Light"] = headlight };
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{folder}/{folder}.fbx");

            var item = new GameObject(taxi ? "Taxi" : "Traffic " + folder, typeof(Rigidbody));
            item.transform.SetParent(parent, false);
            var car = item.AddComponent<TrafficCar>();
            car.wheelRadius = facts.wheelRadius;
            car.axle = facts.wheelbase * 0.5f;
            car.length = facts.high.z - facts.low.z;
            var body = item.GetComponent<Rigidbody>();
            body.mass = folder == "G63" ? 2500f : 1550f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.automaticCenterOfMass = false;
            body.centerOfMass = new Vector3(0f, 0.5f, 0f);
            body.angularDamping = 0.6f;
            body.linearDamping = 0.15f;

            var shell = new GameObject("Shell").transform;
            shell.SetParent(item.transform, false);
            AddPart(source, "Body", shell, materials);
            Clear(AddPart(source, "Windows", shell, materials));
            AddPart(source, "Wing", shell, materials);
            Vector3 middle = (facts.low + facts.high) * 0.5f, size = facts.high - facts.low;
            float roof = facts.high.y;
            AddCollider(shell.gameObject, new Vector3(0f, 0.58f, middle.z), new Vector3(size.x * 0.88f, 0.6f, size.z - 0.12f));
            AddCollider(shell.gameObject, new Vector3(0f, (0.8f + roof) * 0.5f, -0.35f), new Vector3(1.3f, roof - 0.8f, folder == "G63" ? 3f : 1.8f));

            car.hubs = new Transform[4];
            car.rims = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                car.hubs[i] = new GameObject("Hub").transform;
                car.hubs[i].SetParent(item.transform, false);
                float track = i < 2 ? facts.frontTrack : facts.rearTrack;
                car.hubs[i].localPosition = new Vector3((i % 2 == 0 ? -0.5f : 0.5f) * track, facts.wheelRadius, (i < 2 ? 1f : -1f) * car.axle);
                car.rims[i] = new GameObject("Rim").transform;
                car.rims[i].SetParent(car.hubs[i], false);
                AddPart(source, "Wheel", car.rims[i], materials);
                // На этих шарах машина стоит, когда её сбили.
                var ball = item.AddComponent<SphereCollider>();
                ball.radius = facts.wheelRadius - 0.02f;
                ball.center = car.hubs[i].localPosition;
            }
            if (taxi)
            {
                Material sign = Lamp("TaxiSign", new Color(0.95f, 0.75f, 0.2f));
                sign.SetColor("_EmissionColor", new Color(1.5f, 1f, 0.25f));
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(box.GetComponent<Collider>());
                box.name = "Taxi Sign";
                box.transform.SetParent(shell, false);
                box.transform.localPosition = new Vector3(0f, roof + 0.05f, -0.2f);
                box.transform.localScale = new Vector3(0.62f, 0.13f, 0.17f);
                box.GetComponent<MeshRenderer>().sharedMaterial = sign;
            }
            Renderer extra = taxi ? shell.Find("Taxi Sign").GetComponent<Renderer>() : null;
            if (extra != null) extra.enabled = false;       // чтобы не попала в список ближних деталей
            AddFarModel(item, $"{Folder}/{folder}/{folder}_far.fbx", materials, 0.34f);
            if (extra != null) extra.enabled = true;

            // Где стоят задние фонари и во что они превращаются на торможении.
            var lights = new List<TrafficCar.RearLight>();
            foreach (MeshRenderer renderer in item.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i].name.StartsWith("Taillight")) lights.Add(new TrafficCar.RearLight { renderer = renderer, slot = i, states = RearStates(slots[i]) });
            }
            car.rearLights = lights.ToArray();

            Light lamp = Headlight(item.transform, new Vector3(0f, 0.68f, facts.high.z), false);
            lamp.intensity = 1500f;
            lamp.range = 45f;
            car.headlight = lamp;
            AudioSource Source(string clip, bool loop, float volume)
            {
                var source3d = item.AddComponent<AudioSource>();
                source3d.clip = Sound(clip);
                source3d.loop = source3d.playOnAwake = loop;
                source3d.volume = volume;
                source3d.spatialBlend = 1f;
                source3d.dopplerLevel = 0.6f;
                source3d.minDistance = 5f;
                source3d.maxDistance = loop ? 60f : 120f;
                source3d.rolloffMode = AudioRolloffMode.Linear;
                return source3d;
            }
            car.roll = Source("Loops/roll", true, 0f);
            car.horn = Source("Shots/horn", false, 0.55f);
            return car;
        }

        private static Material[] RearStates(Material plain)
        {
            var states = new Material[3];
            string kind = plain.name.Replace("Taillight", "").Trim();
            for (int i = 0; i < 3; i++)
            {
                states[i] = Lamp($"TrafficRear {kind} {i}", plain.GetColor("_BaseColor"));
                states[i].SetTexture("_BaseMap", plain.GetTexture("_BaseMap"));
                states[i].SetTexture("_EmissionMap", plain.GetTexture("_EmissionMap"));
                states[i].SetColor("_EmissionColor", RearGlow[i]);
            }
            return states;
        }

        // Стекло фары или фонаря, которое может светиться.
        public static Material Lamp(string name, Color color)
        {
            Material material = ProvingGroundBuilder.Paint(name, color, 0.85f);
            Glow(material, null);
            return material;
        }

        public static Material TrafficPaint(string name, Color color)
        {
            Material paint = ProvingGroundBuilder.GetMaterial("TrafficPaint " + name, "Universal Render Pipeline/Complex Lit");
            SetPaint(paint, color);
            return paint;
        }

        private static void SetPaint(Material paint, Color color)
        {
            paint.SetColor("_BaseColor", color);
            paint.SetFloat("_Metallic", 0.45f);
            paint.SetFloat("_Smoothness", 0.5f);
            paint.SetFloat("_ClearCoat", 1f);
            paint.SetFloat("_ClearCoatMask", 0.45f);             // лак неполной силы: блик есть, зеркала нет
            paint.SetFloat("_ClearCoatSmoothness", 0.86f);
            paint.EnableKeyword("_CLEARCOAT");
        }

        private static CarModel Assemble(Shape shape, ModelFacts facts, Dictionary<string, Material> materials, Transform car, bool rival, out Transform shell)
        {
            string path = $"{Folder}/{shape.folder}/{shape.folder}";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx");
            var model = new GameObject(shape.folder).AddComponent<CarModel>();
            model.transform.SetParent(car, false);
            model.id = shape.id;
            model.wheelRadius = facts.wheelRadius;
            model.tireWidth = facts.tireWidth;

            // Колёса в модели могут быть больше настоящих: кузов опускается следом, чтобы арки остались на месте.
            AxleSpec front = CarLibrary.Find(shape.id).Stock.front;
            shell = new GameObject("Shell").transform;
            shell.SetParent(model.transform, false);
            shell.localPosition = Vector3.up * (front.tire.radius - facts.wheelRadius);
            model.exhaust = shape.exhaust + shell.localPosition;
            model.twinExhaust = shape.twin;

            AddPart(source, "Body", shell, materials);
            Clear(AddPart(source, "Windows", shell, materials)); // свет проходит в салон
            MeshRenderer wing = AddPart(source, "Wing", shell, materials);
            if (wing != null) model.wing = wing.gameObject;
            if (facts.steeringAxis != Vector3.zero)
            {
                model.steering = new GameObject("Steering").transform;
                model.steering.SetParent(shell, false);
                model.steering.localPosition = facts.steering;
                model.steeringAxis = facts.steeringAxis;
                AddPart(source, "Steering", model.steering, materials);
            }
            model.liveryMask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{shape.folder}/Textures/Paint_mask.png");
            Vector3 left = Vector3.Scale(shape.lamp, new Vector3(-1f, 1f, 1f));
            model.headlights = new[] { Headlight(shell, left, true), Headlight(shell, shape.lamp, false) };

            string[] names = { "Front Left", "Front Right", "Rear Left", "Rear Right" };
            model.hubs = new Transform[4];
            model.rims = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var hub = new GameObject(names[i]).transform;
                hub.SetParent(model.transform, false);
                hub.localPosition = new Vector3((i % 2 == 0 ? -0.5f : 0.5f) * front.track, front.tire.radius,
                    (i < 2 ? 0.5f : -0.5f) * CarLibrary.Find(shape.id).Stock.body.wheelbase);
                var rim = new GameObject("Rim").transform;
                rim.SetParent(hub, false);
                AddPart(source, "Wheel", rim, materials);
                AddPart(source, "Caliper " + names[i], hub, materials);
                model.hubs[i] = hub;
                model.rims[i] = rim;
            }
            if (rival) AddFarModel(model.gameObject, path + "_far.fbx", materials);
            return model;
        }

        // Упрощённые детали встают рядом с обычными и включаются, когда машина на экране маленькая.
        // Модель готовит Tools/Blender/make_lod.py.
        private static void AddFarModel(GameObject car, string path, Dictionary<string, Material> materials, float nearUntil = 0.24f)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Renderer[] near = car.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            var far = new List<Renderer>();
            foreach (Renderer part in near)
            {
                string name = part.name.Replace(" Mesh", "");
                if (name.StartsWith("Caliper")) continue;
                MeshRenderer copy = AddPart(model, name, part.transform.parent, materials);
                copy.name = name + " Far";
                if (name == "Wing") copy.transform.SetParent(part.transform, true); // крыло снимают вместе
                if (name == "Windows") copy.shadowCastingMode = ShadowCastingMode.Off;
                far.Add(copy);
            }
            var group = car.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(nearUntil, near), new LOD(0.006f, far.ToArray()) });
            group.RecalculateBounds();
        }

        public static AudioClip Sound(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundFolder}/{name}.wav");

        // Моторы и отстрелы готовит Tools/Audio/EngineLab, остальное — Tools/Audio/make_sounds.py. Обороты слоя записаны в имени файла.
        private static void AddSound(GameObject car)
        {
            var sound = car.AddComponent<CarAudio>();
            sound.voices = CarLibrary.All.Select(info => EngineVoice(info.id, "Engine_" + info.id)).ToArray();
            sound.squeal = Sound("Loops/squeal");
            sound.scrub = Sound("Loops/scrub");
            sound.grass = Sound("Loops/grass");
            sound.roll = Sound("Loops/roll");
            sound.wind = Sound("Loops/wind");
            sound.turbo = Sound("Loops/turbo");
            sound.nitro = Sound("Loops/nitro");
            sound.scrape = Sound("Loops/scrape");
            sound.blowoff = Sound("Shots/blowoff");
            sound.shift = Sound("Shots/shift");
            sound.cracks = Enumerable.Range(0, 6).Select(i => Sound("Shots/crack_" + i)).ToArray();
            sound.bangs = Enumerable.Range(0, 4).Select(i => Sound("Shots/bang_" + i)).ToArray();
            car.AddComponent<CarImpacts>().hits = ((Matter[])System.Enum.GetValues(typeof(Matter))).Select(matter => new CarImpacts.Hits
            {
                matter = matter,
                small = Enumerable.Range(0, 4).Select(i => Sound($"Hits/{matter.ToString().ToLower()}_small_{i}")).ToArray(),
                big = Enumerable.Range(0, 4).Select(i => Sound($"Hits/{matter.ToString().ToLower()}_big_{i}")).ToArray()
            }).ToArray();
        }

        private static CarAudio.Voice EngineVoice(string id, string folder)
        {
            string[] files = Directory.GetFiles($"{SoundFolder}/{folder}", "engine_*_on.wav")
                .OrderBy(file => int.Parse(Path.GetFileName(file).Split('_')[1])).Select(Path.GetFileNameWithoutExtension).ToArray();
            return new CarAudio.Voice
            {
                id = id, rpm = files.Select(file => float.Parse(file.Split('_')[1])).ToArray(),
                on = files.Select(file => Sound($"{folder}/{file}")).ToArray(),
                off = files.Select(file => Sound($"{folder}/{file.Replace("_on", "_off")}")).ToArray()
            };
        }

        // В сборке звук сжат почти без потерь, а при загрузке распаковывается: на ходу он не стоит ничего. Стыки петель проверяет SoundTests.
        public static void ConfigureSounds()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SoundFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                // Шипение и скрежет сжатие заметно меняет, а весят эти петли всего пару мегабайт.
                AudioCompressionFormat format = path.Contains("/Loops/") || path.EndsWith("/blowoff.wav") ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                if (settings.compressionFormat == format && settings.quality == 1f && settings.loadType == AudioClipLoadType.DecompressOnLoad) continue;
                settings.compressionFormat = format;
                settings.quality = 1f;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        // У раллийной Audi стёкла наглухо тёмные и входят в кузов, отдельной детали нет.
        private static void Clear(MeshRenderer windows)
        {
            if (windows != null) windows.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static MeshRenderer AddPart(GameObject model, string name, Transform parent, Dictionary<string, Material> materials)
        {
            Transform source = null;
            foreach (Transform child in model.GetComponentsInChildren<Transform>())
                if (child.name == name && child.TryGetComponent(out MeshFilter _)) source = child;

            if (source == null) return null;         // крыло и руль есть не у всех
            var part = new GameObject(name + " Mesh", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localRotation = source.localRotation;
            part.transform.localScale = source.localScale;
            part.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = part.GetComponent<MeshRenderer>();
            Material[] slots = source.GetComponent<MeshRenderer>().sharedMaterials;
            for (int i = 0; i < slots.Length; i++) slots[i] = materials[slots[i].name];
            renderer.sharedMaterials = slots;
            return renderer;
        }

        private static void AddCollider(GameObject car, Vector3 center, Vector3 size)
        {
            const string path = "Assets/Art/Physics/CarBody.physicMaterial";
            var physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (physics == null)
            {
                physics = new PhysicsMaterial { dynamicFriction = 0.25f, staticFriction = 0.25f, bounciness = 0.05f,
                    frictionCombine = PhysicsMaterialCombine.Minimum };
                AssetDatabase.CreateAsset(physics, path);
            }
            var box = car.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.sharedMaterial = physics;
        }

        // Ближний свет: рисунок пятна делает Tools/Textures/make_effects.py.
        private static Light Headlight(Transform car, Vector3 place, bool shadows)
        {
            var lamp = new GameObject("Headlight", typeof(Light)).GetComponent<Light>();
            lamp.transform.SetParent(car, false);
            lamp.transform.localPosition = place;
            lamp.transform.localRotation = Quaternion.Euler(0.6f, place.x > 0f ? 1.5f : -1.5f, 0f);
            lamp.type = LightType.Spot;
            lamp.color = new Color(1f, 0.86f, 0.66f);
            lamp.intensity = 2100f;
            lamp.range = 120f;
            lamp.spotAngle = 78f;
            lamp.innerSpotAngle = 70f;
            lamp.cookie = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Effects/Headlight.png");
            lamp.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            lamp.shadowNearPlane = 1.1f;             // собственный нос тени на дорогу не бросает
            lamp.enabled = false;
            return lamp;
        }

        public static void ConfigureModel()
        {
            foreach (string modelPath in new[] { "S15" }.Concat(Shapes.Concat(TrafficShapes).Select(s => s.folder)).SelectMany(f => new[] { $"{Folder}/{f}/{f}.fbx", $"{Folder}/{f}/{f}_far.fbx" }))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                if (!importer.importAnimation && !importer.importCameras) continue;
                importer.importAnimation = false;
                importer.importCameras = importer.importLights = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.SaveAndReimport();
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "S15" }.Concat(Shapes.Concat(TrafficShapes).Select(s => s.folder)).Select(f => $"{Folder}/{f}/Textures").Where(AssetDatabase.IsValidFolder).ToArray()))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var texture = (TextureImporter)AssetImporter.GetAtPath(path);
                bool isNormal = path.EndsWith("_nor.png"), isMask = path.EndsWith("_mask.png");
                TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (texture.textureType == type && texture.isReadable == isMask && texture.anisoLevel == 8) continue;
                texture.textureType = type;
                texture.sRGBTexture = !isNormal && !isMask;
                texture.isReadable = isMask;
                texture.anisoLevel = 8;
                texture.alphaIsTransparency = path.Contains("symbols") || path.Contains("logo");
                texture.mipMapsPreserveCoverage = path.Contains("symbols") || path.Contains("Badge") || path.Contains("Grille") || path.Contains("Interior");
                if (isMask || path.Contains("Coloured") || path.Contains("Paint")) texture.textureCompression = TextureImporterCompression.Uncompressed;
                texture.SaveAndReimport();
            }
        }

        // Краска, стёкла и диски общие: их красит игрок. Остальное — из описания рядом с моделью.
        private static Dictionary<string, Material> PlainMaterials(Shape shape, ModelFacts facts)
        {
            Dictionary<string, Material> all = SilviaMaterials();
            Material headlight = ProvingGroundBuilder.Metal("CarHeadlight Plain", new Color(0.72f, 0.74f, 0.77f), 0.72f);
            Material taillight = ProvingGroundBuilder.Paint("Taillight Plain", new Color(0.3f, 0.006f, 0.006f), 0.85f);
            Glow(headlight, null);
            Glow(taillight, null);
            all["Light"] = headlight;
            all["Taillight"] = taillight;
            all["Tire"] = ProvingGroundBuilder.Paint("CarTire Plain", new Color(0.017f, 0.017f, 0.018f), 0.2f);
            all["Caliper"] = ProvingGroundBuilder.Paint("CarCaliper Plain", new Color(0.55f, 0.03f, 0.02f), 0.6f);
            all["RimDark"] = ProvingGroundBuilder.Metal("CarRimDark", new Color(0.05f, 0.05f, 0.053f), 0.55f);
            all["Black"] = ProvingGroundBuilder.Paint("CarBlack", new Color(0.014f, 0.014f, 0.015f), 0.4f);
            all["Grey"] = ProvingGroundBuilder.Paint("CarGrey", new Color(0.06f, 0.06f, 0.063f), 0.35f);
            all["Chrome"] = ProvingGroundBuilder.Metal("CarChrome", new Color(0.75f, 0.76f, 0.78f), 0.82f);
            all["Leather"] = ProvingGroundBuilder.Paint(shape.folder + "_Leather", shape.leather, 0.35f);
            // У GT500 часть граней шины и ступицы обращена внутрь. Общие материалы других машин не меняем.
            if (shape.folder == "GT500")
            {
                foreach (string key in new[] { "Tire", "RimDark" })
                {
                    Material original = all[key];
                    Material both = ProvingGroundBuilder.GetMaterial(original.name + " GT500", original.shader.name);
                    both.CopyPropertiesFromMaterial(original);
                    both.SetFloat("_Cull", (float)CullMode.Off);
                    all[key] = both;
                }
            }
            foreach (ModelFacts.Finish finish in facts.materials)
            {
                if (finish.name == "Paint") continue;
                bool tail = finish.name == "TAILTEX" || finish.name == "LAMPTEX";
                string name = tail ? "Taillight " + shape.folder : $"{shape.folder}_{finish.name}";
                bool inside = finish.name.Contains("Interior") || finish.name.Contains("mats") || finish.name.Contains("gauges");
                Color tint = finish.texture == "" ? new Color(finish.color[0], finish.color[1], finish.color[2]) * 0.8f : inside ? new Color(0.55f, 0.55f, 0.55f) : Color.white;
                Material material = Part(name, null, finish.metallic, finish.smoothness, new Color(tint.r, tint.g, tint.b), finish.cut);
                var picture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{shape.folder}/Textures/{finish.texture}.png");
                material.SetTexture("_BaseMap", picture);
                if (tail)
                {
                    Glow(material, null);
                    material.SetTexture("_EmissionMap", picture);
                }
                all[finish.name] = material;
            }
            return all;
        }

        private static Dictionary<string, Material> SilviaMaterials()
        {
            Material paint = ProvingGroundBuilder.GetMaterial("CarPaint", "Universal Render Pipeline/Complex Lit");
            SetPaint(paint, new Color(0f, 0.013f, 0.202f));

            Material headlight = Part("CarHeadlight", "Light", 0.1f, 0.85f, Color.white), taillight = Part("Taillight", "Light", 0.1f, 0.85f, Color.white);
            Glow(headlight, "Light");
            Glow(taillight, "Light");
            Material disc = ProvingGroundBuilder.Metal("CarDisc", new Color(0.42f, 0.42f, 0.43f), 0.62f);
            Glow(disc, null);
            Material redGlass = Glass("CarGlassRed", new Color(0.32f, 0.004f, 0.004f, 0.62f));
            Glow(redGlass, null);
            Color dim = new Color(0.55f, 0.55f, 0.55f); // салон в тени крыши

            return new Dictionary<string, Material>
            {
                ["Paint"] = paint,
                ["Glass"] = Glass("CarGlass", new Color(0.004f, 0.005f, 0.006f, 0.3f)),
                ["GlassLight"] = Glass("CarGlassLight", new Color(0.02f, 0.02f, 0.02f, 0.08f)),
                ["GlassOrange"] = Glass("CarGlassOrange", new Color(0.55f, 0.12f, 0f, 0.4f)),
                ["GlassRed"] = redGlass,
                ["Mirror"] = ProvingGroundBuilder.Metal("CarMirror", new Color(0.92f, 0.93f, 0.95f), 0.97f),
                ["Coloured"] = Part("CarColoured", "Coloured", 0.35f, 0.5f, Color.white),
                ["Interior"] = Part("CarInterior", "Interior", 0f, 0.25f, dim, true),
                ["Fabric"] = Part("CarFabric", "Fabric", 0f, 0.12f, dim),
                ["Under"] = ProvingGroundBuilder.Paint("CarUnder", new Color(0.008f, 0.008f, 0.008f), 0.1f),
                ["Badge"] = Part("CarBadge", "Badge", 0.5f, 0.75f, Color.white, true),
                ["Banner"] = Part("CarBanner", "Banner", 0f, 0.6f, Color.white),
                ["Plate"] = Part("CarPlate", "Plate", 0f, 0.5f, Color.white),
                ["Carbon"] = Part("CarCarbon", "Carbon", 0f, 0.75f, Color.white),
                ["Grille1"] = Part("CarGrille1", "Grille1", 0.3f, 0.5f, Color.white, true),
                ["Grille2"] = Part("CarGrille2", "Grille2", 0.5f, 0.5f, Color.white),
                ["Grille3"] = Part("CarGrille3", "Grille3", 0.3f, 0.4f, Color.white),
                ["Grille4"] = Part("CarGrille4", "Grille4", 0.3f, 0.4f, Color.white),
                ["Grille5"] = Part("CarGrille5", "Grille5", 0.3f, 0.4f, Color.white),
                ["Grille6"] = Part("CarGrille6", "Grille6", 0.3f, 0.4f, Color.white),
                ["Light"] = headlight,
                ["Taillight"] = taillight,
                ["Wheel"] = Part("CarWheelBadge", "Wheel", 0.2f, 0.5f, Color.white),
                ["Tire"] = Part("CarTire", "Wheel", 0f, 0.22f, new Color(0.75f, 0.75f, 0.75f)),
                ["Rim"] = ProvingGroundBuilder.Metal("CarRim", new Color(0.36f, 0.37f, 0.39f), 0.55f),
                ["Disc"] = disc,
                ["Caliper"] = Part("CarCaliper", "Caliper", 0f, 0.6f, new Color(0.55f, 0.03f, 0.02f)),
                ["CaliperBadge"] = Part("CarCaliperBadge", "CaliperBadge", 0f, 0.4f, Color.white, true),
                ["Pads"] = ProvingGroundBuilder.Metal("CarPads", new Color(0.05f, 0.05f, 0.05f), 0.4f)
            };
        }

        // Деталь с картинками из модели. cut — дырки по прозрачности: сетки, буквы.
        private static Material Part(string name, string texture, float metallic, float smoothness, Color tint, bool cut = false)
        {
            Material material = ProvingGroundBuilder.Paint(name, tint, smoothness);
            material.SetFloat("_Metallic", metallic);
            if (texture != null) material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}_diff.png"));
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}_nor.png");
            material.SetTexture("_BumpMap", normal);
            if (normal != null) material.EnableKeyword("_NORMALMAP");
            if (cut)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.45f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return material;
        }

        private static Material Glass(string name, Color color)
        {
            Material material = ProvingGroundBuilder.Paint(name, color, 0.97f);
            ProvingGroundBuilder.SetBlend(material, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_BlendModePreserveSpecular", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One); // блики на стекле остаются яркими
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            return material;
        }

        private static void Glow(Material material, string texture)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", Color.black);
            if (texture != null) material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}_diff.png"));
        }
    }
}
