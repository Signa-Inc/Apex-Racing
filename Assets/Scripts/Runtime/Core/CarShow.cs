using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexRacing
{
    // Гараж как ролик про машину: медленный наезд, быстрые крупные планы фары, колеса и хвоста, длинный проход вдоль борта.
    // Планы заданы в долях длины и ширины кузова, поэтому подходят любой машине.
    // Сначала камера стоит. Двадцать секунд никто ничего не трогает — начинает кружить, через минуту включается ролик.
    public partial class ChaseCamera
    {
        private struct Shot
        {
            public float time, fov, roll, turn;      // turn — на сколько повёрнуты передние колёса
            public Vector3 from, to, aimFrom, aimTo; // x — в половинах ширины, z — в половинах длины, плюс метры в add
            public Vector3 addFrom, addTo;
            public bool lights, brake, sharp;        // sharp — резкость только на детали
        }

        private static readonly Shot[] Shots =
        {
            new Shot { time = 4.6f, fov = 34f, roll = 1.5f, turn = -24f, from = new Vector3(1f, 0f, 1f), addFrom = new Vector3(2.5f, 0.62f, 2.9f), to = new Vector3(1f, 0f, 1f), addTo = new Vector3(1.55f, 0.5f, 2f), aimFrom = new Vector3(0f, 0.52f, 0.35f), aimTo = new Vector3(0f, 0.55f, 0.45f) },
            new Shot { time = 1.5f, fov = 24f, roll = -4f, turn = -24f, from = new Vector3(0.1f, 0f, 1f), addFrom = new Vector3(0f, 0.72f, 1.5f), to = new Vector3(1f, 0f, 1f), addTo = new Vector3(0.35f, 0.66f, 1.25f), aimFrom = new Vector3(0.55f, 0.6f, 0.92f), aimTo = new Vector3(0.7f, 0.6f, 0.9f), lights = true, sharp = true },
            new Shot { time = 1.4f, fov = 26f, roll = 3f, turn = -24f, from = new Vector3(1f, 0f, 0.6f), addFrom = new Vector3(1.75f, 0.34f, 0.95f), to = new Vector3(1f, 0f, 0.6f), addTo = new Vector3(1.55f, 0.4f, 0.1f), aimFrom = new Vector3(0.95f, 0.36f, 0.6f), aimTo = new Vector3(0.95f, 0.36f, 0.56f), sharp = true },
            new Shot { time = 1.6f, fov = 27f, roll = -3f, from = new Vector3(-1f, 0f, -1f), addFrom = new Vector3(-0.9f, 0.85f, -1.2f), to = new Vector3(-0.2f, 0f, -1f), addTo = new Vector3(0f, 0.8f, -1.75f), aimFrom = new Vector3(-0.65f, 0.75f, -0.9f), aimTo = new Vector3(-0.35f, 0.72f, -0.95f), brake = true, lights = true, sharp = true },
            new Shot { time = 5.2f, fov = 31f, turn = 0f, from = new Vector3(1f, 0f, 1.05f), addFrom = new Vector3(3.3f, 0.75f, 0f), to = new Vector3(1f, 0f, -1.05f), addTo = new Vector3(3.3f, 0.95f, 0f), aimFrom = new Vector3(0f, 0.55f, 0.42f), aimTo = new Vector3(0f, 0.58f, -0.42f), lights = true },
            new Shot { time = 2.4f, fov = 36f, roll = 2f, turn = 20f, from = new Vector3(-1f, 0f, 1f), addFrom = new Vector3(-0.3f, 0.3f, 1.8f), to = new Vector3(0.9f, 0f, 1f), addTo = new Vector3(0.2f, 0.3f, 1.8f), aimFrom = new Vector3(-0.1f, 0.5f, 0.9f), aimTo = new Vector3(0.1f, 0.5f, 0.9f), lights = true },
            new Shot { time = 1.3f, fov = 26f, roll = -2f, turn = 0f, from = new Vector3(-1f, 0f, -0.6f), addFrom = new Vector3(-1.7f, 0.42f, -0.8f), to = new Vector3(-1f, 0f, -0.6f), addTo = new Vector3(-1.5f, 0.34f, 0f), aimFrom = new Vector3(-0.95f, 0.38f, -0.6f), aimTo = new Vector3(-0.95f, 0.36f, -0.58f), sharp = true },
            new Shot { time = 5f, fov = 34f, roll = -1.5f, turn = 16f, from = new Vector3(-1f, 0f, -1f), addFrom = new Vector3(-1.7f, 0.7f, -2.7f), to = new Vector3(-1f, 0f, -1f), addTo = new Vector3(-3f, 1.05f, -0.9f), aimFrom = new Vector3(0f, 0.55f, -0.35f), aimTo = new Vector3(0f, 0.55f, -0.1f), lights = true },
            new Shot { time = 3.2f, fov = 40f, roll = 6f, turn = 0f, from = new Vector3(0.6f, 0f, 1f), addFrom = new Vector3(0.6f, 2.5f, 1.6f), to = new Vector3(-0.5f, 0f, 0.35f), addTo = new Vector3(-0.9f, 2.75f, 1.2f), aimFrom = new Vector3(0f, 0.6f, 0.25f), aimTo = new Vector3(0f, 0.6f, 0f) }
        };

        private int shotIndex;
        private static int firstShot = -1;
        private float shotTime;
        private const float CircleAfter = 20f, ShowAfter = 60f;    // с без единого действия
        private const float HomeYaw = 212f, HomePitch = 14f;
        public float Idle { get; set; }                            // сколько секунд игрок ничего не делает
        private CarModel measured;
        private Vector3 half = new Vector3(0.95f, 0.65f, 2.2f);   // половины ширины, высоты и длины кузова
        private bool playing;

        // 0..1: вспышка на склейке. Рисует её меню.
        public float CutFlash => playing ? Mathf.Exp(-shotTime * 9f) * 0.5f : 0f;
        private bool WantsShow => AutoTurn > 0f && Idle >= ShowAfter;
        private bool WantsCircle => AutoTurn > 0f && Idle >= CircleAfter;

        private void WatchIdle()
        {
            Mouse mouse = Mouse.current;
            bool busy = Keyboard.current != null && Keyboard.current.anyKey.isPressed
                || mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 1f || mouse.scroll.ReadValue().y != 0f || mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
            Idle = busy ? 0f : Idle + Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        }

        private void GoHome()
        {
            orbitYaw = HomeYaw;
            orbitPitch = HomePitch;
            orbitZoom = 1f;
        }

        public void RestartShow()
        {
            // Каждый раз с другого плана: подряд один и тот же не выпадет.
            shotIndex = (firstShot + Shots.Length + Random.Range(1, Shots.Length)) % Shots.Length;
            firstShot = shotIndex;
            shotTime = 0f;
        }

        // Размер кузова берём с самой модели: у «пятёрки» и LaFerrari он разный.
        private void Measure()
        {
            if (visual.Model == measured) return;
            measured = visual.Model;
            var bounds = new Bounds(new Vector3(0f, 0.6f, 0f), Vector3.zero);
            Transform car = target.transform;
            foreach (Renderer part in measured.GetComponentsInChildren<Renderer>())
            {
                Bounds local = part.localBounds;
                for (int i = 0; i < 8; i++)
                    bounds.Encapsulate(car.InverseTransformPoint(part.transform.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))));
            }
            half = new Vector3(Mathf.Clamp(bounds.extents.x, 0.8f, 1.12f), Mathf.Clamp(bounds.max.y * 0.5f, 0.5f, 0.95f), Mathf.Clamp(bounds.extents.z, 1.9f, 2.6f));
            RestartShow();
        }

        // Возвращает true, если этот кадр снял ролик.
        private bool PlayShow()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool wants = WantsShow;
            if (!wants)
            {
                if (playing) StopShow();
                return false;
            }
            Measure();
            playing = true;
            shotTime += dt;
            if (shotTime >= Shots[shotIndex].time)
            {
                shotTime = 0f;
                shotIndex = (shotIndex + 1) % Shots.Length;
            }
            Shot shot = Shots[shotIndex];
            float part = shotTime / shot.time;
            part = Mathf.Lerp(part, Mathf.Sin(part * Mathf.PI * 0.5f), 0.6f);      // быстрое начало, мягкий конец
            Vector3 Place(Vector3 share, Vector3 add) => new Vector3(share.x * half.x + add.x, share.y + add.y, share.z * half.z + add.z);
            Vector3 Aim(Vector3 share) => new Vector3(share.x * half.x, share.y * half.y / 0.62f, share.z * half.z);
            Vector3 eye = Vector3.Lerp(Place(shot.from, shot.addFrom), Place(shot.to, shot.addTo), part);
            Vector3 aim = Vector3.Lerp(Aim(shot.aimFrom), Aim(shot.aimTo), part);
            // Живая рука: камера чуть дышит.
            float time = Time.unscaledTime * 0.7f;
            eye += new Vector3(Mathf.PerlinNoise(time, 1f) - 0.5f, Mathf.PerlinNoise(2f, time) - 0.5f, 0f) * 0.05f;
            // На узком экране машине нужно больше места.
            float narrow = Mathf.Max(1f, 1.05f / Mathf.Max(0.3f, view.aspect * showroomArea.width));
            if (!shot.sharp) eye = aim + (eye - aim) * Mathf.Lerp(1f, narrow, 0.8f);
            eye.y = Mathf.Clamp(eye.y, 0.22f, 3.4f);
            Transform floor = room.transform;
            Vector3 position = floor.TransformPoint(eye), goal = floor.TransformPoint(aim);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(goal - position, floor.up) * Quaternion.Euler(0f, 0f, shot.roll * (1f - part * 0.5f)));
            view.fieldOfView = shot.fov * (1f + 0.3f * Mathf.Exp(-shotTime * 11f));
            ShiftPicture();
            room.HideNearWalls();

            visual.LightsOn = shot.lights && (shotTime > 0.35f || !shot.sharp);
            visual.ShowBrake = shot.brake && shotTime > 0.25f && shotTime < 1f;
            visual.ParkedTurn = shot.turn;
            Focus(shot.sharp ? Vector3.Distance(position, goal) : -1f);
            return true;
        }

        public void StopShow()
        {
            if (!playing) return;
            playing = false;
            visual.ShowBrake = false;
            visual.ParkedTurn = 0f;
            visual.LightsOn = false;
            Focus(-1f);
            GoHome();
        }

        // Размытие фона на крупных планах.
        private void Focus(float distance)
        {
            if (blur == null)
            {
                if (distance <= 0f) return;
                // Свой слой обработки: настройки фоторежима сюда не попадают.
                closeUp = new GameObject("Garage Close Up").AddComponent<Volume>();
                closeUp.priority = 11f;
                closeUp.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                blur = closeUp.profile.Add<DepthOfField>();
                blur.mode.Override(DepthOfFieldMode.Bokeh);
                blur.bladeCount.Override(7);
            }
            closeUp.enabled = distance > 0f;
            if (distance <= 0f) return;
            blur.focusDistance.Override(distance);
            blur.focalLength.Override(62f);
            blur.aperture.Override(4f);
        }

        private Volume closeUp;
        private DepthOfField blur;
    }
}
