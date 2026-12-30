using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    // Камеры: погоня, дальняя, с капота и из салона.
    // Камера погони. Смотрит туда, куда машина едет, а не куда повёрнут нос: в заносе видно и дорогу, и угол.
    public partial class ChaseCamera : MonoBehaviour
    {
        public Vehicle target;
        public LayerMask obstacles = ~0;
        public GarageRoom room;
        public CarVisual visual;
        public float AutoTurn { get; set; }      // градусов в секунду: в меню машина медленно поворачивается

        private int ViewCount => Info.HasCockpit ? 4 : 3;
        private static readonly Vector3 Near = new Vector3(0f, 1.9f, 5.3f), Far = new Vector3(0f, 2.65f, 7.4f); // вбок, вверх, назад

        // С капота и из салона у каждой машины своя точка.
        private Vector3 ViewOffset() => viewIndex == 0 ? Near : viewIndex == 1 ? Far : viewIndex == 2 ? Info.hood : Info.eye;
        private CarInfo info = CarLibrary.All[0];
        public CarInfo Info
        {
            get => info;
            set
            {
                info = value;
                if (viewIndex >= ViewCount) viewIndex = 0;
            }
        }

        private Camera view;
        private int viewIndex;
        private Vector3 direction;
        private float distanceLag, headTurn;
        private float height, slope, jolt, joltSpeed, lastFall, shake;   // высота, наклон дороги и толчки

        // Осмотр машины на экране настройки
        private bool showroom;
        private float orbitYaw = HomeYaw, orbitPitch = HomePitch, orbitZoom = 1f;
        private Rect showroomArea = new Rect(0.2f, 0f, 0.47f, 0.65f); // свободное от панелей место, доли экрана от верха

        private void Awake() => view = GetComponent<Camera>();

        private void Start() => Snap();

        public void Snap()
        {
            direction = Flat(target.transform.forward);
            distanceLag = jolt = joltSpeed = shake = lastFall = lookYaw = lookPitch = 0f;
            height = target.transform.position.y;
            slope = target.transform.forward.y;
            behind = crest = 0f;
            Follow(1f);
            Cut();
        }

        // --- Смотреть назад: пока держат клавишу. У каждого вида свой взгляд ---

        public bool LookingBack { get; private set; }

        private void WatchBack()
        {
            bool back = Time.timeScale > 0f && !showroom && !Free && !Locked && !CarAudio.Muted && Controls.Held(Act.LookBack);
            if (back == LookingBack) return;
            LookingBack = back;
            lookYaw = lookPitch = 0f;
            behind = lift = 0f;
            Cut();
        }

        private CarModel tailOf;
        private float tail, deck;                   // м: где кончается машина сзади и насколько высок её задний край

        // С капота назад смотрим от заднего бампера, иначе весь кадр займёт собственный салон.
        private Vector3 TailPoint()
        {
            if (tailOf != visual.Model)
            {
                tailOf = visual.Model;
                tail = 0f;
                deck = 1.1f;
                foreach (MeshFilter part in tailOf.GetComponentsInChildren<MeshFilter>())
                {
                    if (part.sharedMesh == null) continue;
                    Bounds bounds = part.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                        tail = Mathf.Min(tail, target.transform.InverseTransformPoint(part.transform.TransformPoint(corner)).z);
                    }
                }
            }
            return new Vector3(0f, deck, tail - 0.05f);
        }

        // Из салона голова поворачивается через плечо к середине машины: сбоку мешала бы стойка.
        // Где мотор спереди, смотрим с заднего дивана: спинки кресел закрыли бы весь кадр. Где он сзади, там сразу перегородка.
        private Vector3 TurnedHead() => target.Spec.body.frontWeight > 0.47f ? new Vector3(0f, info.eye.y + 0.02f, info.eye.z - 0.62f) : new Vector3(info.eye.x * 0.35f, info.eye.y + 0.03f, info.eye.z + 0.12f);

        private int cutFrames;

        // Склейка: два кадра без размытия.
        public void Cut()
        {
            cutFrames = 3;
            GameOptions.HoldBlur(true);
        }

        public void NextView()
        {
            viewIndex = (viewIndex + 1) % ViewCount;
            Snap();
        }

        // Подтянуть камеру к машине прямо сейчас, для съёмки кадра.
        public void Refresh() => Follow(0f);

        public void SetShowroom(bool on)
        {
            showroom = on;
            StopShow();
            RestartShow();
            Idle = 0f;
            GoHome();
            view.nearClipPlane = 0.15f;
            visual.InsideView = false;
            view.ResetProjectionMatrix();
            if (!on) Snap();
        }

        // --- Осмотреться: зажать любую кнопку мыши и вести ---

        public bool Looking { get; private set; }
        public System.Func<bool> Grab { get; set; }      // повтор говорит, тянут ли мышью кадр
        private float lookYaw, lookPitch, lookIdle = 9f;

        private void LookAround()
        {
            Mouse mouse = Mouse.current;
            // В повторе мышь слушаем и на паузе, но не когда ею жмут кнопки.
            bool can = !showroom && !Free && mouse != null && !CarAudio.Muted && (Grab != null ? Grab() : !Locked && Time.timeScale > 0f);
            bool held = can && !LookingBack && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
            Look(held ? mouse.delta.ReadValue() * 0.18f : Vector2.zero, held);
        }

        // move — градусы. Отпустили — секунду камера ждёт и плавно возвращается за машину.
        public void Look(Vector2 move, bool held)
        {
            Looking = held;
            float dt = Time.unscaledDeltaTime;
            if (held)
            {
                lookIdle = 0f;
                lookYaw = Mathf.Repeat(lookYaw + move.x + 180f, 360f) - 180f;
                lookPitch = Mathf.Clamp(lookPitch - move.y, viewIndex < 2 ? -14f : -35f, viewIndex < 2 ? 55f : 35f);
                return;
            }
            lookIdle += dt;
            if (lookIdle < 0.9f) return;
            float back = Mathf.Exp(-dt * 4.5f);
            lookYaw *= back;
            lookPitch *= back;
        }

        private float behind, crest;                // м: подъём над склоном сзади и над перевалом впереди

        // Высота дороги или земли в этой точке. Дома, мосты и машины не считаются: там остаётся прежняя высота.
        private float GroundAt(Vector3 place, float level)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(place.x, level + 9f, place.z), Vector3.down, hits, 22f, 1, QueryTriggerInteraction.Ignore);
            float best = level, closest = 99f;
            for (int i = 0; i < count; i++)
            {
                float off = Mathf.Abs(hits[i].point.y - level);
                if (hits[i].rigidbody != null || hits[i].normal.y < 0.7f || off > closest) continue;
                closest = off;
                best = hits[i].point.y;
            }
            // Бордюры и мелкие кочки не в счёт.
            return level + Mathf.Sign(best - level) * Mathf.Max(0f, Mathf.Abs(best - level) - 0.2f);
        }

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly Collider[] near = new Collider[24];
        private float lift;

        public void SetShowroomArea(Rect area)
        {
            if (area.width > 0.01f && area.height > 0.01f) showroomArea = area; // «не число» сюда тоже не проходит
        }

        public void Orbit(float yaw, float pitch, float zoom)
        {
            if (yaw != 0f || pitch != 0f || zoom != 0f)
            {
                StopShow();
                Idle = 0f;
            }
            orbitYaw += yaw;
            orbitPitch = Mathf.Clamp(orbitPitch + pitch, 6f, 50f);
            orbitZoom = Mathf.Clamp(orbitZoom + zoom, 0.7f, 1.6f);
        }

        // Камера вращается вокруг машины, а картинка сдвинута так, чтобы машина была посередине свободного места.
        private void ShowCar()
        {
            const float fieldOfView = 40f, visibleMeters = 5.6f;
            room.StandUnder(target);
            WatchIdle();
            if (PlayShow()) return;
            if (WantsCircle) orbitYaw += AutoTurn * Time.unscaledDeltaTime;
            view.fieldOfView = fieldOfView;
            float halfHeight = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = visibleMeters / (2f * halfHeight * view.aspect * showroomArea.width);
            distance = Mathf.Max(distance, 2.9f / (2f * halfHeight * showroomArea.height)) * orbitZoom;    // на низком экране машина должна влезть и по высоте

            Quaternion turn = room.transform.rotation * Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            Vector3 position = target.transform.position + room.transform.up * 0.55f - turn * Vector3.forward * distance;
            transform.SetPositionAndRotation(position, turn);

            ShiftPicture();
            room.HideNearWalls();
        }

        // Картинка сдвинута так, чтобы машина была посередине свободного от панелей места.
        private void ShiftPicture()
        {
            view.ResetProjectionMatrix();
            Matrix4x4 projection = view.projectionMatrix;
            projection.m02 = -(showroomArea.center.x - 0.5f) * 2f;
            projection.m12 = -(0.5f - showroomArea.center.y) * 2f;
            view.projectionMatrix = projection;
        }

        private void LateUpdate()
        {
            if (Time.timeScale > 0f && !Locked && Controls.Pressed(Act.Camera)) NextView();
            if (cutFrames > 0 && --cutFrames == 0) GameOptions.HoldBlur(false);
            WatchBack();
            LookAround();
            Follow(Time.deltaTime);
        }

        public bool Locked { get; set; }           // клавиша C занята повтором
        public int ViewIndex => viewIndex;

        // Повтор показывает и чужие машины.
        public void Watch(Vehicle car, CarInfo carInfo, int index)
        {
            if (visual != null) visual.InsideView = false;
            target = car;
            visual = car.GetComponent<CarVisual>();
            Info = carInfo;
            viewIndex = Mathf.Min(index, ViewCount - 1);
            Snap();
        }

        public bool Free { get; set; }             // камерой управляет кто-то другой: фоторежим или повтор

        private void Follow(float dt)
        {
            if (Free) return;
            if (showroom) { ShowCar(); return; }
            Transform car = target.transform;
            Vector3 velocity = target.Body.linearVelocity;
            float speed = velocity.magnitude;
            Vector3 offset = ViewOffset();
            // Чем быстрее, тем шире кадр и ближе машина: так скорость чувствуется.
            float fast = Mathf.InverseLerp(5f, 70f, speed);
            view.fieldOfView = Mathf.Lerp(57f, 82f, fast) + GameOptions.FieldOfView;
            if (viewIndex < 2) offset.z *= Mathf.Lerp(1f, 0.86f, fast);
            Shake(dt, speed);

            bool inside = viewIndex == 3;
            view.nearClipPlane = inside ? 0.06f : 0.15f;
            visual.InsideView = inside;
            if (viewIndex >= 2 && LookingBack)
            {
                view.fieldOfView = (inside ? 72f : 66f) + GameOptions.FieldOfView;
                headTurn = 0f;
                transform.SetPositionAndRotation(car.TransformPoint(inside ? TurnedHead() : TailPoint()) + Vector3.up * (jolt * 0.12f),
                    car.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(inside ? 2f : 5f, 0f, 0f) * Tremble(0.5f));
                return;
            }
            if (viewIndex >= 2) // с капота и из салона: жёстко закреплена
            {
                // Голова водителя чуть поворачивается в сторону движения.
                if (inside) headTurn = Mathf.Lerp(headTurn, speed > 4f ? Mathf.Clamp(target.SlipAngle * 0.5f, -28f, 28f) : 0f, 1f - Mathf.Exp(-dt * 5f));
                if (inside) view.fieldOfView = Mathf.Lerp(64f, 74f, Mathf.InverseLerp(5f, 65f, speed)) + GameOptions.FieldOfView;
                transform.SetPositionAndRotation(car.TransformPoint(offset) + Vector3.up * (jolt * 0.12f),
                    car.rotation * Quaternion.Euler(0f, lookYaw, 0f) * Quaternion.Euler((inside ? 4f : 3f) + lookPitch, inside && lookYaw == 0f ? headTurn : 0f, 0f) * Tremble(0.5f));
                return;
            }

            Vector3 forward = Flat(car.forward);
            Vector3 wanted = forward;
            if (speed > 3f && target.ForwardSpeed > 0f)
                wanted = Vector3.Slerp(forward, Flat(velocity), 0.6f * Mathf.InverseLerp(3f, 10f, speed));
            direction = Vector3.Slerp(direction, wanted, 1f - Mathf.Exp(-dt * 7f)).normalized;

            // При разгоне машина чуть уезжает вперёд, при торможении приближается.
            distanceLag = Mathf.Lerp(distanceLag, Mathf.Clamp(target.GForce.z, -1.2f, 1.2f) * 0.45f, 1f - Mathf.Exp(-dt * 4f));
            // По высоте камера чуть отстаёт: на трамплине машина уходит вверх, после приземления проседает.
            height = Mathf.Lerp(height, car.position.y, 1f - Mathf.Exp(-dt * 9f));
            height = Mathf.Clamp(height, car.position.y - 0.7f, car.position.y + 0.7f);
            // Холмы: смотрим на саму землю, а не только на наклон кузова. Впереди подъём — камера заранее смотрит выше,
            // перевал — приподнимается над ним, сзади склон — поднимается над склоном, а не утыкается в него.
            float level = GroundAt(car.position, car.position.y);
            float nearAhead = (GroundAt(car.position + direction * 9f, level) - level) / 9f, farAhead = (GroundAt(car.position + direction * 24f, level) - level) / 24f;
            float hill = Mathf.Lerp(car.forward.y, nearAhead * 0.5f + farAhead * 0.5f, 0.6f);
            if (target.GroundedWheels > 1 || dt == 1f) slope = Mathf.Lerp(slope, Mathf.Clamp(hill, -0.45f, 0.45f), 1f - Mathf.Exp(-dt * 3.2f));
            crest = Mathf.Lerp(crest, Mathf.Clamp((nearAhead - farAhead - 0.03f) * 9f, 0f, 1.3f), 1f - Mathf.Exp(-dt * 3f));
            Vector3 along = (direction + Vector3.up * slope).normalized;
            // Назад: камера встаёт перед машиной. Дальняя выше и видит больше дороги.
            if (LookingBack)
            {
                along = (-direction - Vector3.up * slope).normalized;
                offset.y += viewIndex == 0 ? 0.25f : 0.5f;
            }
            if (lookYaw != 0f || lookPitch != 0f)
            {
                along = Quaternion.AngleAxis(lookYaw, Vector3.up) * along;
                along = Quaternion.AngleAxis(lookPitch, Vector3.Cross(Vector3.up, along).normalized) * along;
            }
            Vector3 pivot = new Vector3(car.position.x, Mathf.Lerp(car.position.y, height, 0.5f) + 0.9f, car.position.z);
            Vector3 position = new Vector3(car.position.x, height, car.position.z) - along * (offset.z + distanceLag) + Vector3.up * (offset.y + jolt + crest);
            // Камера не ниже полутора метров над землёй под ней.
            float under = GroundAt(position, level) + Mathf.Min(1.35f, offset.y - 0.15f);
            behind = Mathf.Lerp(behind, Mathf.Clamp(under - position.y, 0f, 3f), 1f - Mathf.Exp(-dt * 7f));
            position.y += behind;

            Vector3 toCamera = position - pivot;
            int count = Physics.RaycastNonAlloc(pivot, toCamera.normalized, hits, toCamera.magnitude, obstacles & ~GameOptions.PropMask, QueryTriggerInteraction.Ignore);
            float allowed = toCamera.magnitude;
            for (int i = 0; i < count; i++)
                if (hits[i].rigidbody == null && hits[i].normal.y < 0.6f) allowed = Mathf.Min(allowed, hits[i].distance - 0.2f);
            // Сзади стена — чем ближе к ней, тем выше камера, иначе она окажется в заднем стекле.
            float squeezed = toCamera.magnitude - allowed;
            position = pivot + toCamera.normalized * allowed;
            // Сзади чужая машина — плавно поднимаемся над ней.
            bool above = false;
            int close = Physics.OverlapSphereNonAlloc(position, 2.2f, near, obstacles, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < close; i++)
                above |= near[i].attachedRigidbody != null && near[i].attachedRigidbody.TryGetComponent(out TrafficCar _);
            lift = Mathf.Lerp(lift, Mathf.Max(above ? 1.5f : 0f, squeezed * 0.6f), 1f - Mathf.Exp(-dt * 6f));
            position += Vector3.up * lift;

            transform.position = position;
            transform.rotation = Quaternion.LookRotation(pivot + along * 3f - position, Vector3.up) * Tremble(1f);
        }

        // Толчок при приземлении — короткая пружина, дрожь — от скорости и неровной земли.
        private void Shake(float dt, float speed)
        {
            bool grounded = target.GroundedWheels > 1;
            float fall = target.Body.linearVelocity.y;
            if (grounded && lastFall < -1.2f) joltSpeed -= Mathf.Min(-lastFall, 6f) * 0.55f;
            lastFall = grounded ? 0f : fall;
            float step = Mathf.Min(dt, 0.05f) * 0.25f;
            for (int i = 0; i < 4; i++)
            {
                joltSpeed += (-jolt * 160f - joltSpeed * 15f) * step;
                jolt += joltSpeed * step;
            }
            float dirt = 0f;
            foreach (Wheel wheel in target.Wheels) if (wheel.grounded && wheel.surfaceGrip < Rally.DirtBelow) dirt += 0.25f;
            float wanted = Mathf.Pow(Mathf.InverseLerp(25f, 80f, speed), 1.5f) * 0.16f + dirt * Mathf.InverseLerp(4f, 35f, speed) * 0.16f;
            shake = Mathf.Lerp(shake, wanted, 1f - Mathf.Exp(-dt * 6f));
        }

        private Quaternion Tremble(float amount)
        {
            float time = Time.time * 11f, power = shake * amount;
            return Quaternion.Euler((Mathf.PerlinNoise(time, 3f) - 0.5f) * 2f * power, (Mathf.PerlinNoise(7f, time) - 0.5f) * 2f * power, (Mathf.PerlinNoise(time, time) - 0.5f) * 2.4f * power);
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector.sqrMagnitude > 1e-4f ? vector.normalized : Vector3.forward;
        }
    }
}
