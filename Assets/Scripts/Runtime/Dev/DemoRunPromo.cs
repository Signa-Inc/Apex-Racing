using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Постановочный промо-ролик: драг R34 против Supra своей камерой, звук только из игры.
    // Машины едут не по физике, а по заданным кривым, поэтому смена лидера и финиш «нос к носу» выходят всегда.
    //   promo preview        — по одному кадру каждого плана (preview_NN.png), быстро посмотреть постановку
    //   promo film           — ролик promo.mp4, 1920x1080, 60 к/с, и снимки финиша shot_finish*.png
    //   promo film 2 5       — только планы со 2-го по 5-й: быстро проверить кусок
    //   promo film4k         — то же в 3840x2160
    //   promo drift [4k]     — снимки дрифта по дуге (shot_drift_*.png)
    public partial class DemoRun
    {
        private const float StripLength = 402.34f, TopSpeed = 66f, Pull = 5.5f;
        private static readonly float[] Shifts = { 17f, 27f, 37f, 47f, 56f };
        // Отрыв R34 от Supra по времени заезда: плюс — R34 впереди. Конец — еле-еле в пользу R34.
        private static readonly Vector2[] Gap =
        {
            new(0f, 0f), new(1.5f, -2.3f), new(3.4f, -1.3f), new(5.6f, 2.4f), new(7.4f, 1.1f), new(8.9f, -1.5f), new(10.1f, -0.25f), new(10.75f, 0.3f), new(13f, 0.9f)
        };

        private class Actor
        {
            public Vehicle car;
            public CarVisual visual;
            public CarAudio sound;
            public CarEffects effects;
            public CarFrame rest;
            public readonly float[] angle = new float[4];
            public float side;              // +1 — Supra едет чуть «назад» от общего хода, −1 — R34 чуть впереди
            public float wheelbase, radius, nose;
            public float tau, speed;
            public int beat;                // такт отсечки перед стартом: на каждый новый — треск
        }

        private enum Kind { Race, Photo, Ending }

        private class Take
        {
            public Kind kind;
            public float fill = 0.5f;       // мягкая подсветка со стороны камеры
            public float length, tau, scale = 1f, shake, popAt = -1f;
            public int burn;                // 1 — R34 жжёт резину на месте, 2 — Supra, 3 — обе
            public int nitro;               // чья машина на азоте: 1 — R34, 2 — Supra
            public Func<float, (Vector3 eye, Vector3 look, float fov)> view;
            public Func<float, float> clock;          // доля плана → миг заезда, если он идёт неравномерно
            public float At(float u) => clock != null ? clock(u) : tau + u * length * scale;
        }

        // Рисовать кадр надо после всех LateUpdate машин, иначе колёса и свет отстанут на кадр.
        [DefaultExecutionOrder(2000)]
        private class LateHook : MonoBehaviour
        {
            public Action Run;
            private void LateUpdate() { Action once = Run; Run = null; once?.Invoke(); }
        }

        private Actor hero, foe;
        private Vector3 origin;
        private float finishTau;
        private int promoWidth, promoHeight;
        private RenderTexture promoWorld, promoUi;
        private Texture2D promoPicture;
        private byte[] promoPixels;
        private LateHook hook;
        private Volume grade;
        private int promoFrom, promoTo;  // «promo film 2 5» — только часть планов, для быстрой проверки
        private float photoGap;          // м, на сколько R34 впереди на черте

        private static float Common(float tau) => tau <= 0f ? 0f : TopSpeed * (tau - Pull * (1f - Mathf.Exp(-tau / Pull)));

        private static float Lead(float tau)
        {
            if (tau <= Gap[0].x) return 0f;
            for (int i = 1; i < Gap.Length; i++)
            {
                if (tau > Gap[i].x) continue;
                float t = Mathf.InverseLerp(Gap[i - 1].x, Gap[i].x, tau);
                return Mathf.Lerp(Gap[i - 1].y, Gap[i].y, t * t * (3f - 2f * t));
            }
            return Gap[^1].y;
        }

        private float Travel(Actor a, float tau) => Mathf.Max(0f, Common(tau) - a.side * Lead(tau) * 0.5f * Mathf.Clamp01(tau));

        private IEnumerator Promo(string[] words)
        {
            string mode = words.Length > 1 ? words[1] : "preview";
            if (words.Length > 3) { int.TryParse(words[2], out promoFrom); int.TryParse(words[3], out promoTo); }
            bool big = mode == "film4k" || (words.Length > 2 && words[2] == "4k");
            promoWidth = big ? 3840 : 1920;
            promoHeight = big ? 2160 : 1080;
            promoWorld = new RenderTexture(promoWidth, promoHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            promoPicture = new Texture2D(promoWidth, promoHeight, TextureFormat.BGRA32, false);
            promoPixels = new byte[promoWidth * promoHeight * 4];
            promoUi = UseScreen(promoWidth, promoHeight, null);
            hook = gameObject.AddComponent<LateHook>();
            view.aspect = promoWidth / (float)promoHeight;
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            pipeline.renderScale = big ? 1f : 1.5f;                 // 1080p рисуется с запасом и ужимается: ровные края
            pipeline.msaaSampleCount = 4;
            QualitySettings.lodBias *= 4f;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            TireEffects.Thick = 2.4f;
            grade = Grade();
            Debug.Log($"[PROMO] {mode} {promoWidth}x{promoHeight}, видеокарта {SystemInfo.graphicsDeviceName}");
            if (mode == "drift")
            {
                if (grade.sharedProfile.TryGet(out MotionBlur smear)) smear.intensity.value = 0f;
                TireEffects.Thick = 1.7f;
                yield return PromoDrift();
            }
            else yield return PromoDrag(mode);
            if (fill != null) Destroy(fill.gameObject);
            Destroy(grade.gameObject);
            Destroy(promoWorld);
            Destroy(promoPicture);
        }

        // Сочная картинка: контраст, насыщенность, свечение, смаз от скорости.
        private Volume Grade()
        {
            var holder = new GameObject("Promo Grade").AddComponent<Volume>();
            holder.isGlobal = true;
            holder.priority = 60f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.contrast.value = 12f;
            color.saturation.value = 20f;
            color.postExposure.value = 0.75f;
            color.colorFilter.value = Color.white;
            color.hueShift.value = 0f;
            Bloom bloom = profile.Add<Bloom>();
            bloom.intensity.Override(0.85f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.68f);
            Vignette vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            MotionBlur blur = profile.Add<MotionBlur>();
            blur.intensity.Override(0.28f);
            blur.quality.Override(MotionBlurQuality.High);
            ChromaticAberration fringe = profile.Add<ChromaticAberration>();
            fringe.intensity.Override(0.12f);
            holder.sharedProfile = profile;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            return holder;
        }

        private IEnumerator PromoDrag(string mode)
        {
            RaceControl race = session.race;
            session.dayTime.Choose(1, false);
            yield return null;
            session.ChooseCar(CarLibrary.Find("r34"));
            yield return new WaitForSecondsRealtime(0.5f);
            race.ForcedRival = CarLibrary.Find("supra");
            race.DragLength.Value = 0;
            race.StartDrag();
            yield return new WaitForSeconds(1.2f);                  // машины садятся на подвеску
            race.enabled = false;                                   // дальше заездом управляет постановка
            session.driver.enabled = false;
            session.chaseCamera.Free = true;
            if (view.TryGetComponent(out DragCamera follow)) follow.enabled = false;
            origin = race.startLine;

            Vehicle other = null;
            foreach (Vehicle one in FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
                if (one != session.car && one.gameObject.activeInHierarchy && Mathf.Abs(one.transform.position.z - origin.z) < 15f) other = one;
            if (other == null) { Debug.LogError("[PROMO] соперника на старте нет"); yield break; }
            other.GetComponent<CarVisual>().Apply(CarLibrary.Find("supra").look());
            other.GetComponent<CarVisual>().ShowGhost(null);
            hero = Cast(session.car, -1f);
            foe = Cast(other, 1f);
            for (finishTau = 8f; finishTau < 20f && Front(hero, finishTau) < StripLength; finishTau += 0.002f) { }
            photoGap = Mathf.Max(0.15f, StripLength - Front(foe, finishTau));

            List<Take> shots = DragShots();
            if (promoFrom > 0) shots = shots.GetRange(promoFrom - 1, Mathf.Clamp(promoTo, promoFrom, shots.Count) - promoFrom + 1);
            session.race.tree.gameObject.SetActive(true);
            if (mode == "preview")
            {
                for (int i = 0; i < shots.Count; i++)
                {
                    Take one = shots[i];
                    if (one.kind != Kind.Race) continue;
                    float at = one.At(0.55f);
                    Time.captureDeltaTime = 1f / 60f;
                    for (int f = 0; f <= 70; f++)        // дольше секунды: дым успевает набраться
                    {
                        yield return null;
                        Step(one, 0.55f, at - (70 - f) / 60f * one.scale, one.scale / 60f, f < 4, f >= 68, null);
                    }
                    yield return null;
                    SavePng($"preview_{i:00}");
                }
                yield break;
            }

            const int fps = 60;
            var track = new List<float>();
            yield return PromoSound(shots, fps, track);             // сначала весь звук, потом картинка
            int perFrame = AudioSettings.outputSampleRate / fps, sounded = 0;
            var pcm = new byte[perFrame * 4];

            string file = Path.Combine(captureFolder, mode == "film4k" ? "promo_4k.mp4" : "promo.mp4");
            using var writer = new Mp4Writer(file, promoWidth, promoHeight, fps, AudioSettings.outputSampleRate, mode == "film4k" ? 40_000_000 : 14_000_000);
            Time.captureDeltaTime = 1f / fps;

            // Кусок звука ровно под один кадр ролика, и сам кадр.
            void Put()
            {
                writer.AddFrame(promoPixels);
                for (int i = 0; i < perFrame * 2; i++)
                {
                    int at = sounded * perFrame * 2 + i;
                    short value = (short)(Mathf.Clamp(at < track.Count ? track[at] : 0f, -1f, 1f) * 32000f);
                    pcm[i * 2] = (byte)value;
                    pcm[i * 2 + 1] = (byte)(value >> 8);
                }
                sounded++;
                writer.AddSound(pcm, pcm.Length);
            }

            for (int i = 0; i < shots.Count; i++)
            {
                Take shot = shots[i];
                if (shot.kind == Kind.Photo) yield return PhotoTake(shot, fps, Put);
                else if (shot.kind == Kind.Ending) yield return EndingTake(shot, fps, Put);
                else yield return RaceTake(shot, fps, Put);
                Debug.Log($"[PROMO] план {i + Mathf.Max(1, promoFrom)} снят");
            }
            yield return null;
            writer.Finish();
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            Debug.Log($"[PROMO] готово: {file}, кадров {sounded}, отсчётов {track.Count / 2} из {sounded * perFrame}");
        }

        private float Front(Actor a, float tau) => a.rest.position.z - origin.z + Travel(a, tau) + a.nose;

        private IEnumerator RaceTake(Take shot, int fps, Action put)
        {
            Time.timeScale = shot.scale;
            int warm = Mathf.RoundToInt((shot.burn > 0 ? 1.4f : 0.45f) * fps);
            for (int f = 0; f < warm; f++)
            {
                yield return null;
                Step(shot, 0f, shot.At(0f) - (warm - f) * shot.scale / fps, shot.scale / fps, f < 4, f >= warm - 2, null);
            }
            int frames = Mathf.RoundToInt(shot.length * fps);
            bool popped = false;
            for (int f = 0; f < frames; f++)
            {
                float u = f / (float)frames;
                yield return null;
                if (!popped && shot.popAt >= 0f && u >= shot.popAt) { popped = true; hero.sound.Bang(); }
                bool front = f == frames - 1 && Mathf.Abs(shot.At(1f) - finishTau) < 0.05f;
                Step(shot, u, shot.At(u), shot.scale / fps, false, true, () =>
                {
                    if (front) SavePng("shot_finish_front");
                    put();
                });
            }
        }

        // Замерший снимок с черты: камера поперёк дороги со стороны отставшего, как в фотофинише игры.
        private IEnumerator PhotoTake(Take shot, int fps, Action put)
        {
            Time.timeScale = 1f;
            for (int f = 0; f < 3; f++)
            {
                yield return null;
                Pose(hero, shot, finishTau, 1f / fps, true);
                Pose(foe, shot, finishTau, 1f / fps, true);
            }
            foreach (Actor a in new[] { hero, foe }) { a.car.GetComponent<TireEffects>().Clear(); a.effects.Extinguish(); }
            float lineZ = origin.z + StripLength;
            hero.car.transform.position += Vector3.forward * (lineZ - (hero.car.transform.position.z + hero.nose));
            foe.car.transform.position += Vector3.forward * (lineZ - photoGap - (foe.car.transform.position.z + foe.nose));
            Lamps(1f);

            Vector3 eye = origin + new Vector3(9.7f, 2.9f, StripLength);
            float span = photoGap + 7f, close = 9.7f - 3.1f - 0.95f;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Vector3.left, Vector3.up) * Quaternion.Euler(13.5f, 0f, 0f));
            view.fieldOfView = 2f * Mathf.Atan(span * 0.5f / close / view.aspect) * Mathf.Rad2Deg;
            view.nearClipPlane = 0.1f;
            view.ResetProjectionMatrix();
            Matrix4x4 projection = view.projectionMatrix;
            projection.m02 += 2f * (view.WorldToViewportPoint(origin + new Vector3(4f, 0f, StripLength - (span * 0.5f - 1.3f))).x - 0.5f);
            view.projectionMatrix = projection;
            float lineAt = view.WorldToViewportPoint(origin + new Vector3(0f, 0f, StripLength)).x;
            Fill(shot.fill);
            if (grade.sharedProfile.TryGet(out MotionBlur blur)) blur.intensity.value = 0f;
            yield return Picture();
            view.ResetProjectionMatrix();
            var still = (byte[])promoPixels.Clone();

            VisualElement screen = Overlay();
            var mark = new VisualElement();
            mark.style.position = Position.Absolute;
            mark.style.left = Length.Percent(lineAt * 100f);
            mark.style.top = Length.Percent(24f);
            mark.style.width = 7f;
            mark.style.backgroundColor = UiKit.Accent;
            screen.Add(mark);

            int frames = Mathf.RoundToInt(shot.length * fps);
            for (int f = 0; f <= frames; f++)
            {
                yield return null;
                if (f > 0)
                {
                    float shown = (f - 1) / (float)fps;
                    Array.Copy(still, promoPixels, still.Length);
                    Blend(Mathf.Clamp01(1f - shown / 0.3f), 0f);
                    if (f == frames) SavePng("shot_finish");
                    put();
                }
                if (f == frames) break;
                float time = f / (float)fps;
                Only(screen);
                mark.style.height = Length.Percent(68f * (1f - Mathf.Pow(1f - Mathf.Clamp01((time - 0.3f) / 0.3f), 3f)));
            }
            document.rootVisualElement.Remove(screen);
            if (grade.sharedProfile.TryGet(out MotionBlur again)) again.intensity.value = 0.28f;
        }

        // Концовка: R34 в темноте, загораются фары, передние колёса рывком выворачиваются до упора — название.
        private const float LampsAt = 0.35f, LockAt = 1.25f, TitleAt = 1.33f;

        private void EndingPose(float time)
        {
            EngineSpec engine = hero.car.Spec.engine;
            float blip = Blip(time, LockAt);
            CarFrame frame = hero.rest;
            frame.velocity = frame.angular = Vector3.zero;
            frame.throttle = time >= LockAt && time < LockAt + 0.2f ? 1f : 0f;
            frame.brake = 0f;
            frame.handbrake = 1f;
            frame.rpm = Mathf.Lerp(engine.idleRpm, engine.limiterRpm * 0.86f, blip);
            frame.boost = frame.throttle * blip;
            frame.torque = engine.TorqueAt(frame.rpm) * frame.throttle;
            frame.gear = 1;
            frame.nitro = false;
            // Рывок с лёгким перелётом: руль бьёт в упор и чуть отдаёт назад.
            float t = Mathf.Clamp01((time - LockAt) / 0.22f) - 1f;
            float turn = time < LockAt ? 0f : 40f * (1f + 2.7f * t * t * t + 1.7f * t * t);
            for (int i = 0; i < 4; i++)
            {
                CarFrame.WheelFrame wheel = hero.rest.Wheel(i);
                wheel.spin = wheel.slip = wheel.slide = 0f;
                wheel.angle = hero.angle[i];
                wheel.steer = i < 2 ? turn : 0f;
                wheel.grounded = true;
                frame.SetWheel(i, wheel);
            }
            hero.car.Show(frame);
            hero.visual.Parked = true;           // как в гараже: фары вполнакала и не заливают пол
            hero.visual.ParkedSpeed = 100000f;   // выворот ведёт сама постановка
            hero.visual.ParkedTurn = turn;
            hero.visual.LightsOn = time >= LampsAt;
            hero.sound.Loudness = Mathf.Clamp01(0.9f - (time - 2.4f) / 1.6f);
            foe.sound.Loudness = 0f;
        }

        private IEnumerator EndingTake(Take shot, int fps, Action put)
        {
            Time.timeScale = 1f;
            foreach (Actor a in new[] { hero, foe }) { a.car.GetComponent<TireEffects>().Clear(); a.effects.Extinguish(); }
            Light[] rims = Studio(out GameObject floor);
            VisualElement screen = Overlay();
            screen.style.justifyContent = Justify.FlexEnd;
            screen.style.alignItems = Align.Center;
            screen.style.paddingBottom = 64f;
            var group = new VisualElement();
            group.style.alignItems = Align.Center;
            screen.Add(group);
            var bar = new VisualElement();
            bar.style.height = 10f;
            bar.style.backgroundColor = UiKit.Accent;
            bar.style.marginTop = 2f;
            bar.style.marginBottom = 18f;
            Label link = UiKit.Text("github.com/Signa-Inc/Full-Lock", 44f, UiKit.Paper);
            group.Add(UiKit.Big("Full Lock", 176f, UiKit.Paper));
            group.Add(bar);
            group.Add(link);
            group.style.opacity = 0f;

            int frames = Mathf.RoundToInt(shot.length * fps);
            bool popped = false;
            Transform car = hero.car.transform;
            for (int f = -20; f <= frames; f++)
            {
                yield return null;
                if (f == frames)
                {
                    Blend(0f, 1f);
                    put();
                    break;
                }
                float time = Mathf.Max(0f, f / (float)fps);
                EndingPose(time);
                if (!popped && time >= TitleAt) { popped = true; hero.sound.Bang(); }
                Only(screen);
                float come = 1f - Mathf.Pow(1f - Mathf.Clamp01((time - TitleAt) / 0.3f), 3f);
                group.style.opacity = come;
                float size = Mathf.Lerp(1.5f, 1f, come) + 0.03f * Mathf.Clamp01((time - TitleAt - 0.3f) / 2.5f);
                group.style.scale = new Scale(new Vector3(size, size, 1f));
                bar.style.width = 580f * (1f - Mathf.Pow(1f - Mathf.Clamp01((time - TitleAt - 0.15f) / 0.45f), 3f));
                link.style.opacity = 0.75f * Mathf.Clamp01((time - TitleAt - 0.6f) / 0.4f);

                float near = Mathf.SmoothStep(0f, 1f, time / shot.length);
                Vector3 eye = car.TransformPoint(new Vector3(Mathf.Lerp(3.1f, 2.6f, near), 0.8f, Mathf.Lerp(6.1f, 5.3f, near))), look = car.TransformPoint(new Vector3(0.1f, 0.12f, 0.8f));
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
                view.fieldOfView = 37f * (1f + 0.05f * Mathf.Exp(-Mathf.Max(0f, time - TitleAt) * 9f) * (time >= TitleAt ? 1f : 0f));
                Fill(0.05f);
                float glow = Mathf.Clamp01((time - LampsAt) / 0.5f);
                rims[0].intensity = 1.1f * glow;
                rims[1].intensity = 1.5f * glow;
                rims[2].intensity = 0.6f * glow;
                if (f < 0) continue;
                float out01 = Mathf.InverseLerp(shot.length - 0.3f, shot.length, time);
                hook.Run = () =>
                {
                    Render();
                    Blend(0f, out01);
                    put();
                };
            }
            document.rootVisualElement.Remove(screen);
            Destroy(floor);
            foreach (Light rim in rims) Destroy(rim.gameObject);
        }

        // Чёрная «студия»: рисуются только R34, тёмный пол под фарами и два контровых света.
        private Light[] Studio(out GameObject floor)
        {
            const int layer = 31;
            foreach (Transform part in hero.car.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
            foreach (Light lamp in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (lamp.type == LightType.Directional && lamp != fill) lamp.enabled = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.012f, 0.014f, 0.022f);
            RenderSettings.reflectionIntensity = 0.22f;
            RenderSettings.fog = false;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.black;
            view.cullingMask = 1 << layer;

            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(floor.GetComponent<Collider>());
            floor.layer = layer;
            floor.transform.position = new Vector3(hero.rest.position.x, origin.y + 0.004f, hero.rest.position.z);
            floor.transform.localScale = Vector3.one * 5f;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                var asphalt = new Material(lit);
                asphalt.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.024f));
                asphalt.SetFloat("_Smoothness", 0.28f);
                floor.GetComponent<Renderer>().sharedMaterial = asphalt;
            }
            else floor.SetActive(false);

            // Два контровых по краям кузова и мягкий передний, чтобы читались морда и колёса.
            var colors = new[] { new Color(1f, 0.45f, 0.14f), new Color(0.22f, 0.48f, 1f), new Color(1f, 0.93f, 0.85f) };
            var from = new[] { new Vector3(-2.6f, 1.6f, -1.8f), new Vector3(2.8f, 1.3f, -1.2f), new Vector3(3.2f, 2.6f, 2.4f) };
            var rims = new Light[3];
            for (int i = 0; i < rims.Length; i++)
            {
                rims[i] = new GameObject("Promo Rim").AddComponent<Light>();
                rims[i].type = LightType.Directional;
                rims[i].color = colors[i];
                rims[i].shadows = LightShadows.None;
                CarLights.Aim(rims[i], CarLights.World | CarLights.Cars);
                rims[i].transform.rotation = Quaternion.LookRotation(-hero.car.transform.TransformDirection(from[i].normalized));
                rims[i].intensity = 0f;
            }
            return rims;
        }

        // Пустой слой интерфейса поверх кадра; всё остальное на экране прячется.
        private VisualElement Overlay()
        {
            var screen = new VisualElement();
            screen.style.position = Position.Absolute;
            screen.style.left = screen.style.right = screen.style.top = screen.style.bottom = 0f;
            document.rootVisualElement.Add(screen);
            return screen;
        }

        private void Only(VisualElement screen)
        {
            foreach (VisualElement child in document.rootVisualElement.Children()) child.style.display = child == screen ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Кладёт на кадр интерфейс (он нарисован кадром раньше), белую вспышку и затемнение.
        private void Blend(float flash, float dark)
        {
            Color32[] top = Read(promoUi);
            int white = Mathf.RoundToInt(flash * 256f), keep = Mathf.RoundToInt((1f - dark) * 256f);
            for (int i = 0, at = 0; i < top.Length; i++, at += 4)
            {
                Color32 ink = top[i];
                int rest = 255 - ink.a;
                int b = Mathf.Min(255, ink.b + promoPixels[at] * rest / 255), g = Mathf.Min(255, ink.g + promoPixels[at + 1] * rest / 255), r = Mathf.Min(255, ink.r + promoPixels[at + 2] * rest / 255);
                if (white > 0) { b += (255 - b) * white >> 8; g += (255 - g) * white >> 8; r += (255 - r) * white >> 8; }
                promoPixels[at] = (byte)(b * keep >> 8);
                promoPixels[at + 1] = (byte)(g * keep >> 8);
                promoPixels[at + 2] = (byte)(r * keep >> 8);
                promoPixels[at + 3] = 255;
            }
        }

        // Звук снимается отдельным проходом на 30 кадрах: на 60 движок отдаёт пустые порции, а на 30 пишет как надо
        // (так же работает экспорт повторов). Планы те же, только без рисования, поэтому идёт быстро.
        private IEnumerator PromoSound(List<Take> shots, int fps, List<float> track)
        {
            const int rate30 = 30;
            int rate = AudioSettings.outputSampleRate, perFrame = rate / fps, photoStart = -1, endingStart = -1;
            var piece = new List<float>();
            Time.timeScale = 1f;
            Time.captureDeltaTime = 1f / rate30;
            AudioListener.volume = 1f;
            VideoExport.Capturing = AudioRenderer.Start();          // иначе проверочный приёмник звука его глушит
            Debug.Log($"[PROMO] звук: запись {VideoExport.Capturing}, {AudioSettings.speakerMode}, {rate} Гц");

            void Drain(bool keep)
            {
                int count = AudioRenderer.GetSampleCountForCaptureFrame();
                if (count <= 0) return;
                using var buffer = new NativeArray<float>(count * 2, Allocator.Temp);
                if (!AudioRenderer.Render(buffer) || !keep) return;
                for (int i = 0; i < buffer.Length; i++) piece.Add(buffer[i]);
            }

            // Ровно столько звука, сколько длится кусок ролика; края чуть приглушены, чтобы склейки не щёлкали.
            void Keep(int videoFrames)
            {
                int samples = videoFrames * perFrame, edge = 240;
                for (int i = 0; i < samples; i++)
                {
                    float soft = Mathf.Min(1f, Mathf.Min(i, samples - 1 - i) / (float)edge);
                    for (int side = 0; side < 2; side++)
                    {
                        int at = i * 2 + side;
                        track.Add(at < piece.Count ? piece[at] * soft : 0f);
                    }
                }
                piece.Clear();
            }

            foreach (Take shot in shots)
            {
                int frames = Mathf.RoundToInt(shot.length * fps), half = (frames + 1) / 2 + 2;      // два кадра в запас
                if (shot.kind == Kind.Photo)
                {
                    // Миг остановлен: моторы обрываются, остаётся щелчок затвора.
                    photoStart = track.Count / 2;
                    Keep(frames);
                    continue;
                }
                if (shot.kind == Kind.Ending)
                {
                    endingStart = track.Count / 2;
                    foreach (Actor a in new[] { hero, foe }) a.sound.ResetSound();
                    for (int f = 0; f < 6; f++) { yield return null; EndingPose(0f); hook.Run = () => Drain(false); }
                    bool hit = false;
                    for (int f = 0; f < half; f++)
                    {
                        float time = f / (float)rate30;
                        yield return null;
                        EndingPose(time);
                        if (!hit && time >= TitleAt) { hit = true; hero.sound.Bang(); }
                        hook.Run = () => Drain(true);
                    }
                    yield return null;
                    Keep(frames);
                    continue;
                }
                int warm = Mathf.RoundToInt((shot.burn > 0 ? 1.4f : 0.45f) * rate30);
                for (int f = 0; f < warm; f++)
                {
                    yield return null;
                    if (f == 0) foreach (Actor a in new[] { hero, foe }) a.sound.ResetSound();      // хлопки прошлого плана сюда не тянутся
                    Step(shot, 0f, shot.At(0f) - (warm - f) * shot.scale / rate30, shot.scale / rate30, f < 3, false, () => Drain(false));
                }
                bool popped = false;
                for (int f = 0; f < half; f++)
                {
                    float u = Mathf.Min(1f, f * 2f / frames);
                    yield return null;
                    if (!popped && shot.popAt >= 0f && u >= shot.popAt) { popped = true; hero.sound.Bang(); }
                    Step(shot, u, shot.At(u), shot.scale / rate30, false, false, () => Drain(true));
                }
                yield return null;
                Keep(frames);
            }
            hero.visual.Parked = false;         // концовка вывернула колёса: перед съёмкой картинки вернуть их прямо
            hero.visual.ParkedTurn = 0f;
            hero.visual.ParkedSpeed = 5f;
            hero.visual.LightsOn = true;
            AudioRenderer.Stop();
            VideoExport.Capturing = false;

            // Громкость по самым громким местам, пики мягко поджаты: громко, но без хрипа.
            var loud = new List<float>();
            for (int i = 0; i < track.Count; i += 7) loud.Add(Mathf.Abs(track[i]));
            loud.Sort();
            float top = loud.Count > 0 ? loud[(int)(loud.Count * 0.995f)] : 0f, gain = Mathf.Clamp(0.9f / Mathf.Max(0.01f, top), 0.5f, 2.5f);
            for (int i = 0; i < track.Count; i++) track[i] = (float)Math.Tanh(track[i] * gain);
            Debug.Log($"[PROMO] звук: {track.Count / 2f / rate:0.00} с, громкие места {top:0.000}, усиление {gain:0.00}");

            // Щелчки и удары, которых в игре нет, — считаются прямо здесь.
            var noise = new System.Random(7);
            void Add(int start, float length, Func<float, float> wave)
            {
                int count = (int)(length * rate);
                for (int i = 0; i < count; i++)
                    for (int side = 0; side < 2; side++)
                    {
                        int at = (start + i) * 2 + side;
                        if (at >= 0 && at < track.Count) track[at] = Mathf.Clamp(track[at] + wave(i / (float)rate), -1f, 1f);
                    }
            }
            float Hiss() => (float)(noise.NextDouble() * 2.0 - 1.0);
            float Thud(float t, float pitch, float fall) => Mathf.Sin(t * pitch * Mathf.PI * 2f * (1f - t * 0.6f)) * Mathf.Exp(-t / fall);
            if (photoStart >= 0)
            {
                // Настоящая запись затвора со вспышкой: freesound.org/s/353044, лицензия CC0.
                var flash = Resources.Load<AudioClip>("Promo/flash");
                var wave = new float[flash.samples * flash.channels];
                if (!flash.GetData(wave, 0)) Debug.LogError("[PROMO] звук вспышки не прочитан");
                Add(photoStart, flash.length, t => wave[Mathf.Min((int)(t * flash.frequency), flash.samples - 1) * flash.channels] * 0.9f);
            }
            if (endingStart >= 0)
            {
                Add(endingStart + (int)(LampsAt * rate), 0.12f, t => (Hiss() * 0.35f + Thud(t, 190f, 0.03f) * 0.7f) * Mathf.Exp(-t / 0.025f));   // реле фар
                Add(endingStart + (int)(LockAt * rate), 0.35f, t => Thud(t, 95f, 0.07f) * 0.9f + Hiss() * Mathf.Exp(-t / 0.03f) * 0.3f);        // руль в упор
                Add(endingStart + (int)(TitleAt * rate), 1.6f, t => Thud(t, 46f, 0.45f) * 0.75f);
            }
        }

        private Actor Cast(Vehicle car, float side)
        {
            var a = new Actor
            {
                car = car, visual = car.GetComponent<CarVisual>(), sound = car.GetComponent<CarAudio>(), effects = car.GetComponent<CarEffects>(),
                rest = car.Record(), side = side, wheelbase = car.Spec.body.wheelbase, radius = car.Wheels[2].Radius, nose = 2.3f
            };
            float nose = 0f;
            foreach (MeshFilter part in a.visual.Model.GetComponentsInChildren<MeshFilter>())
            {
                if (part.sharedMesh == null) continue;
                Bounds box = part.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    nose = Mathf.Max(nose, car.transform.InverseTransformPoint(part.transform.TransformPoint(corner)).z);
                }
            }
            if (nose > 1.5f && nose < 3f) a.nose = nose;
            car.SetPuppet(true);
            a.visual.LightsOn = true;
            a.sound.Loudness = 1f;
            a.sound.Screech = 2.4f;
            foreach (AudioSource source in car.GetComponents<AudioSource>())
            {
                source.spatialBlend = 0f;                           // громкость по расстоянию считаем сами: на склейках нет скачков
                source.dopplerLevel = 0f;
                source.priority = 32;
            }
            return a;
        }

        // Ставит машину туда, где она должна быть в миг tau, со всем, что нужно звуку, дыму и колёсам.
        private void Pose(Actor a, Take shot, float tau, float dt, bool still)
        {
            EngineSpec engine = a.car.Spec.engine;
            float limit = engine.limiterRpm;
            bool burning = (shot.burn & (a == hero ? 1 : 2)) != 0;
            bool nitro = shot.nitro == (a == hero ? 1 : 2);
            float s = Travel(a, tau), v = tau <= 0f ? 0f : (Travel(a, tau + 0.02f) - Travel(a, tau - 0.02f)) / 0.04f;
            float launch = tau > 0f ? Mathf.Clamp01(1f - tau / 1.3f) : 0f;
            float rpm, throttle = 1f;
            int gear = 1;
            if (burning)
            {
                rpm = limit * (0.82f + 0.08f * Mathf.Sin(tau * 31f + a.side));
            }
            else if (tau < -1.6f)
            {
                // Пока тихо: у R34 два коротких «врум», Supra урчит на холостых и не мешает.
                float blip = a == hero ? Mathf.Max(Blip(tau, -6.05f), Blip(tau, -5.45f)) : 0f;
                rpm = Mathf.Lerp(engine.idleRpm * 1.25f, limit * 0.9f, blip);
                throttle = blip > 0.6f ? 1f : 0f;
            }
            else if (tau < 0f)
            {
                // Перед зелёным обе держат обороты на отсечке: «та-та-та» с треском из выхлопа, машины в свой такт.
                float phase = a == hero ? 0f : 0.5f;
                rpm = limit * (Mathf.Repeat(tau * 12f + phase, 1f) < 0.5f ? 0.76f : 0.66f);
                int beat = Mathf.FloorToInt(tau * 7f + phase);
                if (beat != a.beat && !still) a.sound.Pop();
                a.beat = beat;
            }
            else
            {
                foreach (float shift in Shifts) if (v > shift) gear++;
                float low = gear == 1 ? 0f : Shifts[gear - 2], high = gear - 1 < Shifts.Length ? Shifts[gear - 1] : 72f;
                float t = Mathf.InverseLerp(low, high, v);
                rpm = limit * Mathf.Lerp(gear == 1 ? 0.55f : 0.62f, 0.97f, t);
                if (launch > 0.3f) rpm = limit * (0.86f + 0.07f * Mathf.Sin(tau * 40f));
                if (gear > 1 && v - low < 1.1f) throttle = 0.15f;
            }
            if (shot.scale < 0.9f) rpm *= Mathf.Lerp(0.55f, 1f, shot.scale);      // замедление: мотор звучит ниже и тяжелее

            CarFrame frame = a.rest;
            float squat = tau > 0f ? Mathf.Clamp01(tau / 0.22f) * Mathf.Exp(-tau / 1.6f) : 0f;
            float shudder = tau < 0f && throttle > 0.5f ? Mathf.Sin(tau * 63f) * 0.25f : 0f;
            frame.position = a.rest.position + Vector3.forward * s;
            frame.rotation = a.rest.rotation * Quaternion.Euler(-2.4f * squat, 0f, shudder);
            frame.velocity = Vector3.forward * v;
            frame.angular = Vector3.zero;
            frame.throttle = throttle;
            frame.brake = 0f;
            frame.handbrake = tau < 0f ? 1f : 0f;
            frame.rpm = Mathf.Clamp(rpm, engine.idleRpm, limit);
            frame.boost = throttle * Mathf.InverseLerp(limit * 0.35f, limit * 0.65f, rpm);
            frame.torque = engine.TorqueAt(frame.rpm) * throttle;
            frame.gear = gear;
            frame.nitro = nitro;
            for (int i = 0; i < 4; i++)
            {
                bool rear = i >= 2, all = a == hero;                 // R34 полноприводный
                CarFrame.WheelFrame wheel = a.rest.Wheel(i);
                float spin = v / a.radius, slip = 0f, slide = 0f;
                if ((burning && (rear || all && tau > -0.01f)) || (!still && launch > 0.05f && (rear || all)))
                {
                    float force = burning ? 1f : launch;
                    if (!rear) force *= 0.5f;
                    spin = Mathf.Max(spin, 75f * force);
                    slip = 1.2f + 1.4f * force;
                    slide = 16f * force;
                    wheel.load = Mathf.Max(wheel.load, 4200f);
                }
                // Не больше 23° за кадр: у пяти спиц шаг 72°, и быстрое колесо на кадрах «стояло» или крутилось назад.
                a.angle[i] = Mathf.Repeat(a.angle[i] + Mathf.Min(spin * dt * Mathf.Rad2Deg, 23f), 360f);
                wheel.spin = spin;
                wheel.angle = a.angle[i];
                wheel.slip = still ? 0f : slip;
                wheel.slide = still ? 0f : slide;
                wheel.compression += (rear ? 0.035f : -0.03f) * squat;
                wheel.steer = rear ? 0f : Mathf.Sin(tau * 9f) * 2.5f * launch;
                wheel.grounded = true;
                frame.SetWheel(i, wheel);
            }
            a.car.Show(frame);
            a.tau = tau;
            a.speed = v;
        }

        // Короткая перегазовка: резко вверх и чуть медленнее вниз.
        private static float Blip(float time, float at)
        {
            float d = time - at;
            return d < 0f ? 0f : d < 0.13f ? d / 0.13f : Mathf.Exp(-(d - 0.13f) / 0.17f);
        }

        // Один кадр: машины и камера сейчас, рисунок — после всех LateUpdate этого же кадра.
        private void Step(Take shot, float u, float tau, float dt, bool still, bool draw, Action after)
        {
            CarAudio.Muted = false;             // за кадром открыто меню, а оно глушит моторы
            AudioListener.pause = false;
            if (still) foreach (Actor a in new[] { hero, foe }) { a.car.GetComponent<TireEffects>().Clear(); a.effects.Extinguish(); }
            Pose(hero, shot, tau, dt, still);
            Pose(foe, shot, tau, dt, still);
            Lamps(tau);
            (Vector3 eye, Vector3 look, float fov) = shot.view(u);
            float time = u * shot.length, punch = 1f + 0.07f * Mathf.Exp(-time * 9f);
            float shakeX = (Mathf.PerlinNoise(time * 13f, 0.3f) - 0.5f) * shot.shake, shakeY = (Mathf.PerlinNoise(0.7f, time * 15f) - 0.5f) * shot.shake;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up) * Quaternion.Euler(shakeY * 1.6f, shakeX * 1.6f, shakeX * 0.9f));
            view.fieldOfView = fov * punch;
            view.nearClipPlane = 0.08f;
            Fill(shot.fill);
            foreach (Actor a in new[] { hero, foe }) a.sound.Loudness = Mathf.Clamp(1.25f - Vector3.Distance(eye, a.car.transform.position) / 26f, 0.28f, 1f);
            hook.Run = () =>
            {
                if (draw) Render();
                after?.Invoke();
            };
        }

        // Мягкая подсветка со стороны камеры, чуть сбоку: кузова блестят с любого ракурса.
        private Light fill;
        private void Fill(float strength = 0.5f)
        {
            if (fill == null)
            {
                fill = new GameObject("Promo Fill").AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = new Color(1f, 0.87f, 0.74f);
                fill.shadows = LightShadows.None;
                CarLights.Aim(fill, CarLights.World | CarLights.Cars);
            }
            fill.intensity = strength;
            fill.transform.rotation = view.transform.rotation * Quaternion.Euler(14f, 32f, 0f);
        }

        private void Lamps(float tau)
        {
            DragTree tree = session.race.tree;
            int lamp = tau < -1.5f ? 0 : tau < -1f ? 1 : tau < -0.5f ? 2 : tau < 0f ? 3 : 4;
            int mask = 0;
            for (int lane = 0; lane < 2; lane++)
            {
                if (lamp < 4) mask |= 1 << (lane * DragTree.Bulbs + DragTree.Stage);
                if (lamp > 0) mask |= 1 << (lane * DragTree.Bulbs + lamp);
            }
            tree.Mask = mask;
        }

        private void Render()
        {
            RenderPipeline.SubmitRenderRequest(view, new RenderPipeline.StandardRequest { destination = promoWorld });
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = promoWorld;
            promoPicture.ReadPixels(new Rect(0, 0, promoWidth, promoHeight), 0, 0);
            RenderTexture.active = old;
            promoPicture.GetRawTextureData<byte>().CopyTo(promoPixels);
        }

        private void SavePng(string name)
        {
            var copy = new Texture2D(promoWidth, promoHeight, TextureFormat.RGB24, false);
            Color32[] from = new Color32[promoWidth * promoHeight];
            for (int i = 0, at = 0; i < from.Length; i++, at += 4) from[i] = new Color32(promoPixels[at + 2], promoPixels[at + 1], promoPixels[at], 255);
            copy.SetPixels32(from);
            File.WriteAllBytes(Path.Combine(captureFolder, name + ".png"), copy.EncodeToPNG());
            Destroy(copy);
        }

        private List<Take> DragShots()
        {
            Vector3 At(float x, float y, float z) => origin + new Vector3(x, y, z);
            float Mid(Take shot, float u) => Common(shot.tau + u * shot.length * shot.scale);
            Vector3 On(Actor a, float x, float y, float z) => a.car.transform.TransformPoint(new Vector3(x, y, z));
            Vector3 Rear(Actor a, float outer)
            {
                Wheel wheel = a.car.Wheels[2].topLocal.x * outer > 0f ? a.car.Wheels[2] : a.car.Wheels[3];
                return new Vector3(wheel.topLocal.x, wheel.HubHeightLocal, wheel.topLocal.z);
            }
            var list = new List<Take>();
            Take Add(float length, float tau, float scale = 1f, float shake = 0.25f)
            {
                var shot = new Take { length = length, tau = tau, scale = scale, shake = shake };
                list.Add(shot);
                return shot;
            }

            // 1. Выхлоп R34 крупно: перегазовка и отстрел.
            Take s = Add(1.2f, -6.2f, 1f, 0.5f);
            s.popAt = 0.42f;
            s.view = u =>
            {
                Vector3 pipe = hero.visual.Model.exhaust;
                return (On(hero, pipe.x - 0.75f, pipe.y + 0.22f, pipe.z - Mathf.Lerp(1.55f, 1.15f, u)), On(hero, pipe.x + 0.15f, pipe.y + 0.1f, pipe.z), 38f);
            };
            // 2. Supra жжёт резину.
            Take burnout = Add(1.2f, -4.6f, 1f, 0.45f);
            burnout.burn = 2;
            burnout.view = u =>
            {
                Vector3 wheel = Rear(foe, 1f);
                return (On(foe, wheel.x + Mathf.Lerp(2.2f, 1.75f, u), 0.34f, wheel.z - 1.35f), On(foe, wheel.x, wheel.y + 0.1f, wheel.z + 0.15f), 40f);
            };
            // 3. Обе машины в лоб с земли.
            Take front = Add(1.2f, -3.3f, 1f, 0.2f);
            front.burn = 3;
            front.view = u => (At(0f, 0.4f, Mathf.Lerp(8.4f, 6.6f, u)), At(0f, 0.75f, -1f), 42f);
            // 4. Ёлка: жёлтые и зелёный.
            Take tree = Add(1.45f, -1.35f, 1f, 0.15f);
            tree.view = u => (At(Mathf.Lerp(0.9f, 0.5f, u), 1.5f, Mathf.Lerp(3.6f, 4.6f, u)), At(0f, 2.1f, 9f), 36f);
            // 5. Старт: спереди сбоку.
            Take go = Add(1.3f, 0.05f, 1f, 0.6f);
            go.view = u => (At(7.6f, 0.45f, 8.5f), Vector3.Lerp(hero.car.transform.position, foe.car.transform.position, 0.6f) + Vector3.up * 0.5f, 40f);
            // 6. Колесо R34 в дыму на ходу.
            Take roll = Add(1f, 1.35f, 1f, 0.8f);
            roll.view = u =>
            {
                Vector3 wheel = Rear(hero, -1f);
                return (On(hero, wheel.x - 1.3f, 0.3f, wheel.z - Mathf.Lerp(1.5f, 0.6f, u)), On(hero, wheel.x, wheel.y + 0.1f, wheel.z + 0.45f), 48f);
            };
            // 7. Боковой пролёт вместе с машинами.
            Take track = Add(1.5f, 2.4f, 1f, 0.35f);
            track.fill = 0.7f;
            track.view = u => (At(-9f, 1.75f, Mid(track, u) + Mathf.Lerp(3f, -4f, u)), At(0f, 0.6f, Mid(track, u) - 1.5f), 42f);
            // 8. Погоня сзади между машинами.
            Take chase = Add(1.2f, 3.9f, 1f, 0.55f);
            chase.fill = 0.7f;
            chase.view = u => (At(0f, 0.85f, Mid(chase, u) - Mathf.Lerp(11.5f, 9f, u)), At(0f, 0.9f, Mid(chase, u) + 8f), 58f);
            // 9. R34 выходит вперёд: камера перед ним смотрит назад.
            Take pass = Add(1.7f, 4.8f, 1f, 0.4f);
            pass.fill = 0.7f;
            pass.view = u =>
            {
                Vector3 car = hero.car.transform.position;
                return (new Vector3(origin.x - 1.2f, origin.y + 0.65f, car.z + Mathf.Lerp(8.2f, 6.2f, u)), new Vector3(origin.x - 0.2f, origin.y + 0.65f, car.z - 2f), 42f);
            };
            // 10. Сверху: видно, кто впереди.
            Take drone = Add(1f, 6.55f, 1f, 0.15f);
            drone.fill = 0.7f;
            drone.view = u => (At(Mathf.Lerp(-3.5f, 2.5f, u), 8.5f, Mid(drone, u) - 10.5f), At(0f, 0f, Mid(drone, u) - 0.5f), 44f);
            // 11. Supra включает азот.
            Take boost = Add(1.2f, 7.55f, 1f, 1f);
            boost.fill = 0.7f;
            boost.nitro = 2;
            boost.view = u =>
            {
                Vector3 pipe = foe.visual.Model.exhaust;
                return (On(foe, pipe.x + 1.45f, pipe.y + 0.35f, pipe.z - Mathf.Lerp(2.5f, 1.8f, u)), On(foe, pipe.x - 0.2f, pipe.y + 0.25f, pipe.z + 1.1f), 48f);
            };
            // 12. Пролёт мимо камеры у стены.
            Take fly = Add(1.3f, 8.55f, 1f, 0.7f);
            fly.fill = 0.7f;
            fly.view = u => (At(-9f, 0.45f, Common(fly.tau + fly.length * 0.62f)), (hero.car.transform.position + foe.car.transform.position) * 0.5f + Vector3.up * 0.5f, Mathf.Lerp(28f, 42f, Mathf.Sin(u * Mathf.PI)));
            // 13. Подход к черте спереди, в обычной скорости.
            Take finish = Add(0.95f, finishTau - 0.95f, 1f, 0.2f);
            finish.fill = 0.7f;
            finish.view = u => (At(0f, Mathf.Lerp(1.2f, 1.45f, u), StripLength + Mathf.Lerp(12.2f, 11.2f, u)), At(0f, 2.25f, StripLength - 2f), 52f);
            // 14. Фотофиниш: кто выиграл.
            Take photo = Add(2.4f, finishTau);
            photo.kind = Kind.Photo;
            photo.fill = 1.1f;
            // 15. Победитель влетает в объектив.
            Take crash = Add(1.1f, finishTau + 1.2f, 1f, 0.45f);
            crash.fill = 0.7f;
            float offset = hero.rest.position.z - origin.z + hero.nose;
            float hit = Travel(hero, finishTau + 2f) + offset;
            crash.clock = u =>
            {
                float need = hit - Mathf.Lerp(40f, -0.9f, u * (0.7f + 0.3f * u)) - offset, low = finishTau, high = finishTau + 6f;
                for (int i = 0; i < 30; i++)
                {
                    float middle = (low + high) * 0.5f;
                    if (Travel(hero, middle) < need) low = middle; else high = middle;
                }
                return low;
            };
            crash.popAt = 0.85f;
            crash.view = u => (At(-3.1f, 0.55f, hit), At(-3.1f, 0.6f, hit - 10f), 58f);
            // 16. Концовка.
            Take ending = Add(4f, 0f);
            ending.kind = Kind.Ending;
            return list;
        }

        private IEnumerator Picture()
        {
            bool done = false;
            hook.Run = () => { Render(); done = true; };
            while (!done) yield return null;
        }

        // Дрифт по дуге: машина идёт боком точно по повороту, передние колёса против заноса.
        private IEnumerator PromoDrift()
        {
            session.dayTime.Choose(1, false);
            yield return null;
            session.ChooseCar(CarLibrary.Find("s15"));
            yield return new WaitForSecondsRealtime(0.5f);
            foreach (Course course in session.courses)
                Debug.Log($"[PROMO] дорога {course.id} {course.title}: {course.path.points.Length} точек");
            int shot = 0;
            foreach (string id in new[] { "pass", "forest", "track" })
            {
                Course course = Array.Find(session.courses, c => c.id == id);
                TrackPath path = course.path;
                session.GoTo(course.area);
                yield return new WaitForSecondsRealtime(1.2f);
                Vehicle car = session.car;
                Vector3 ground = car.transform.position;
                float clearance = Physics.Raycast(ground + Vector3.up, Vector3.down, out RaycastHit under, 6f, 1) ? ground.y - under.point.y : 0.4f;
                session.driver.enabled = false;
                session.chaseCamera.Free = true;
                session.race.enabled = false;
                CarFrame rest = car.Record();
                car.SetPuppet(true);
                car.GetComponent<CarVisual>().LightsOn = true;

                // Два самых выразительных поворота: крутые и достаточно длинные, не рядом друг с другом.
                var bends = new List<int>();
                var order = new List<int>();
                for (int i = 14; i < path.points.Length - 14; i++) order.Add(i);
                float Bend(int i) => Mathf.Abs(path.Curvature(i) + path.Curvature(i - 4) + path.Curvature(i + 4));
                order.Sort((a, b) => Bend(b).CompareTo(Bend(a)));
                foreach (int i in order)
                {
                    float radius = 1f / Mathf.Max(0.001f, Mathf.Abs(path.Curvature(i)));
                    if (radius < 18f || radius > 70f || bends.Exists(k => Mathf.Abs(k - i) * path.spacing < 150f)) continue;
                    bends.Add(i);
                    if (bends.Count == 2) break;
                }

                foreach (int apex in bends)
                {
                    float turn = Mathf.Sign(path.Curvature(apex));             // +1 — поворот вправо
                    Vector3 Line(float metres)
                    {
                        float at = apex + metres / path.spacing;
                        int i = Mathf.FloorToInt(at);
                        float t = at - i;
                        Vector3 p0 = path.Point(i - 1), p1 = path.Point(i), p2 = path.Point(i + 1), p3 = path.Point(i + 2);
                        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);
                    }
                    float[] angle = new float[4];
                    const float speed = 19f;
                    car.GetComponent<TireEffects>().Clear();
                    Time.captureDeltaTime = 1f / 60f;
                    for (int f = 0; f <= 150; f++)
                    {
                        yield return null;
                        float metres = -44f + speed * f / 60f;
                        Vector3 here = Line(metres), ahead = (Line(metres + 1.5f) - Line(metres - 1.5f)).normalized;
                        Vector3 side = Vector3.Cross(Vector3.up, ahead).normalized;
                        here += side * (turn * path.width * 0.12f);
                        float drift = 36f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-40f, -24f, metres));
                        float y = Physics.Raycast(here + Vector3.up * 3f, Vector3.down, out RaycastHit floor, 12f, 1) ? floor.point.y : here.y;
                        CarFrame frame = rest;
                        frame.position = new Vector3(here.x, y + clearance, here.z);
                        frame.rotation = Quaternion.AngleAxis(turn * drift, Vector3.up) * Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(0f, 0f, turn * 2.2f * drift / 36f);
                        frame.velocity = ahead * speed;
                        frame.angular = Vector3.up * (turn * speed * Mathf.Abs(path.Curvature(apex)));
                        frame.throttle = 0.9f;
                        frame.brake = 0f;
                        frame.rpm = 6600f;
                        frame.gear = 2;
                        frame.torque = car.Spec.engine.TorqueAt(6600f);
                        for (int i = 0; i < 4; i++)
                        {
                            bool back = i >= 2;
                            CarFrame.WheelFrame wheel = rest.Wheel(i);
                            float spin = back ? speed / car.Wheels[i].Radius * 2.2f : speed / car.Wheels[i].Radius;
                            angle[i] = Mathf.Repeat(angle[i] + spin / 60f * Mathf.Rad2Deg, 360f);
                            wheel.spin = spin;
                            wheel.angle = angle[i];
                            wheel.steer = back ? 0f : -turn * drift * 0.85f;
                            wheel.slip = f < 4 ? 0f : drift > 8f ? (back ? 2.4f : 1.15f) : 0f;
                            wheel.slide = f < 4 ? 0f : drift > 8f ? (back ? 12f : 3f) : 0f;
                            wheel.load = 4200f;
                            wheel.grounded = true;
                            frame.SetWheel(i, wheel);
                        }
                        car.Show(frame);

                        // Камера с внешней стороны поворота, навстречу машине: дуга и дым читаются целиком.
                        Vector3 look = frame.position + Vector3.up * 0.5f;
                        Vector3 outward = Vector3.Cross(Vector3.up, ahead).normalized * -turn;
                        Vector3 eye = frame.position + ahead * 6.5f + outward * 4.2f + Vector3.up * 1.15f;
                        view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - ahead * 1.2f - eye));
                        view.fieldOfView = 46f;
                        view.nearClipPlane = 0.1f;
                        Fill();
                        if (f < 146) continue;
                        if (f == 150)
                        {
                            yield return Picture();
                            SavePng($"shot_drift_{shot}_near");
                            Vector3 high = frame.position + ahead * 9f + outward * 8f + Vector3.up * 6f;
                            view.transform.SetPositionAndRotation(high, Quaternion.LookRotation(frame.position - ahead * 4f - high));
                            view.fieldOfView = 44f;
                            Fill();
                            yield return Picture();
                            SavePng($"shot_drift_{shot}_high");
                            Debug.Log($"[PROMO] дрифт {shot}: {id}, точка {apex}, радиус {1f / Mathf.Abs(path.Curvature(apex)):0} м");
                            shot++;
                        }
                    }
                    Time.captureDeltaTime = 0f;
                }
                car.SetPuppet(false);
                session.race.enabled = true;
                session.driver.enabled = true;
            }
        }
    }
}
