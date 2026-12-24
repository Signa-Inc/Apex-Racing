using System;
using UnityEngine;

namespace ApexRacing
{
    public enum DriftEvent { Clip, Banked, Lost, RunStarted, RunFinished, NewRecord }

    // Очки за занос. Чем больше угол и скорость, тем быстрее они копятся.
    // Связка живёт, пока между заносами проходит меньше полутора секунд, и попадает в счёт, когда закончилась чисто.
    // Сжигает связку только удар. На траве очки не идут, но пока машина боком, связка ждёт. Кормой вперёд — тот же занос.
    [RequireComponent(typeof(Vehicle))]
    public class DriftScore : MonoBehaviour
    {
        public const float MinAngle = 12f;          // градусы
        public const float MinSpeed = 25f;          // км/ч
        public const float ChainPause = 1.5f;       // с
        public const float MaxMultiplier = 5f;
        private const float ClipReach = 2.6f;       // м от борта машины до стойки
        private const float ClipPoints = 400f;
        private const float CrashSpeed = 1.6f;      // м/с, потеря скорости при ударе
        private const float MostAngle = 150f;       // дальше машина уже просто катится назад
        private const float AwayTime = 6f;          // с вне трассы, после которых заезд прерван

        public DriftCourse course;

        public bool Drifting { get; private set; }
        public bool InZone { get; private set; }
        public float Angle { get; private set; }           // градусы, без знака
        public float Chain { get; private set; }           // очки связки до множителя
        public float Multiplier { get; private set; } = 1f;
        public float PauseLeft { get; private set; }       // 0..1, сколько осталось до конца связки
        public float Total { get; private set; }           // сумма вне заезда
        public bool RunActive { get; private set; }
        public float RunPoints { get; private set; }
        public float LastRun { get; private set; }
        public float BestRun { get; private set; }
        public float RunTime { get; private set; }

        // Соревнование: вылет заезд не обрывает, сколько бы ни длился. Рекорд пишет только игрок.
        public bool InContest { get; private set; }
        private bool own = true;                           // машина игрока
        public float RunShare => course == null ? 0f : Mathf.Clamp01(progress / (float)course.Path.points.Length);   // какую часть круга уже проехал

        public void BeginContest(bool player)
        {
            own = player;
            ResetRun(true);
            InContest = true;
        }

        public void EndContest()
        {
            InContest = false;
            ResetRun(true);
            own = true;
        }

        public event Action<DriftEvent, int> Happened;

        private Vehicle vehicle;
        private float driftTime, clipBonus, pause;
        private int lastIndex = -1, progress;
        private float furthest;         // самое дальнее место заезда: на пройденном участке очки второй раз не копятся
        private bool newGround = true;
        private float away;             // с вне трассы
        private float lineDistance;     // м до линии старта, минус — ещё не доехали
        private float[] clipBest;       // лучшая близость к каждой стойке, пока проезжаем мимо
        private bool[] clipDone;

        private void Awake() => vehicle = GetComponent<Vehicle>();

        public event System.Action<float> NewBest;
        private void Start() => BestRun = DriftRecords.Load();

        private void FixedUpdate() => Sample(Time.fixedDeltaTime);

        // Отдельным методом, чтобы правила можно было проверить тестом без сцены.
        public void Sample(float dt)
        {
            if (vehicle == null) vehicle = GetComponent<Vehicle>();
            int offRoad = 0;
            foreach (Wheel wheel in vehicle.Wheels)
                if (wheel.grounded && wheel.surfaceGrip < 0.7f) offRoad++;

            Angle = vehicle.TrueAngle;
            float speed = vehicle.SpeedKmh;
            bool sideways = Angle > MinAngle && Angle < MostAngle && speed > MinSpeed && vehicle.GroundedWheels >= 2;
            Drifting = sideways && offRoad < 3;

            int nearest = course != null ? course.Path.NearestIndex(transform.position) : 0;
            bool onCourse = course != null && course.IsOnCourse(transform.position, nearest);
            InZone = Drifting && onCourse
                     && (TouchesZone(vehicle.Wheels[2], nearest) || TouchesZone(vehicle.Wheels[3], nearest));
            FollowRun(dt, nearest, onCourse);

            if (Drifting && newGround) AddPoints(dt, speed);
            else if (Chain > 0f && !sideways)
            {
                pause += dt;
                if (pause >= ChainPause) BankChain();
            }
            PauseLeft = Chain > 0f ? 1f - pause / ChainPause : 0f;

            if (onCourse) CheckClips();
        }

        private bool TouchesZone(Wheel wheel, int nearest) => wheel.grounded && course.InZone(wheel.contactPoint, nearest);

        public static float PointsPerSecond(float angle, float speedKmh, bool inZone)
        {
            float byAngle = Mathf.Clamp(angle / 45f, 0f, 1.3f);
            float bySpeed = Mathf.Clamp(speedKmh / 60f, 0.3f, 2.2f);
            return 100f * byAngle * bySpeed * (inZone ? 2f : 1f);
        }

        private void AddPoints(float dt, float speed)
        {
            pause = 0f;
            driftTime += dt;
            Chain += PointsPerSecond(Angle, speed, InZone) * dt;
            UpdateMultiplier();
        }

        // Плюс 0,5 за каждые 3 секунды заноса и за каждый клиппинг.
        private void UpdateMultiplier() =>
            Multiplier = Mathf.Min(MaxMultiplier, 1f + 0.5f * Mathf.Floor(driftTime / 3f) + clipBonus);

        // Очки за стойку считаем, когда машина её уже миновала: так засчитывается самое близкое место.
        private void CheckClips()
        {
            if (clipBest == null || clipBest.Length != course.clips.Length)
            {
                clipBest = new float[course.clips.Length];
                clipDone = new bool[course.clips.Length];
            }
            for (int i = 0; i < clipBest.Length; i++)
            {
                float gap = GapToBody(course.clips[i]);
                if (gap > 25f && !RunActive) clipDone[i] = false; // в заезде каждая стойка даёт очки один раз
                if (clipDone[i]) continue;
                if (gap < ClipReach && Drifting) clipBest[i] = Mathf.Max(clipBest[i], 1f - gap / ClipReach);
                else if (gap > ClipReach && clipBest[i] > 0f)
                {
                    clipDone[i] = true;
                    float bonus = ClipPoints * Mathf.Lerp(0.4f, 1f, clipBest[i]);
                    clipBest[i] = 0f;
                    if (Chain <= 0f) continue; // связку сорвали у самой стойки
                    Chain += bonus;
                    clipBonus += 0.5f;
                    UpdateMultiplier();
                    Happened?.Invoke(DriftEvent.Clip, Mathf.RoundToInt(bonus));
                }
            }
        }

        // Расстояние от точки до прямоугольника кузова, вид сверху.
        private float GapToBody(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            float x = Mathf.Max(0f, Mathf.Abs(local.x) - 0.85f), z = Mathf.Max(0f, Mathf.Abs(local.z) - 2.2f);
            return Mathf.Sqrt(x * x + z * z);
        }

        // Заезд — полный круг по дрифт-трассе, от линии до линии.
        private void FollowRun(float dt, int nearest, bool onCourse)
        {
            newGround = true;
            if (!onCourse)
            {
                lastIndex = -1;
                away += dt;
                if (RunActive && !InContest && away > AwayTime) CancelRun();
                return;
            }
            away = 0f;
            float before = lineDistance;
            lineDistance = Vector3.Dot(transform.position - course.Path.Point(0), course.Path.Direction(0));
            int count = course.Path.points.Length;
            if (lastIndex < 0)
            {
                lastIndex = nearest;
                if (RunActive) progress = nearest;       // вернулся на трассу: круг продолжается с этого места
                return;
            }
            int step = nearest - lastIndex;
            if (step > count / 2) step -= count;
            if (step < -count / 2) step += count;
            bool crossed = (nearest < 4 || nearest > count - 4) && before < 0f && lineDistance >= 0f;
            lastIndex = nearest;
            if (Mathf.Abs(step) > 8)
            {
                if (RunActive) progress = nearest;
                return;
            } // машину переставили

            if (RunActive)
            {
                RunTime += dt;
                progress += step;
                if (crossed && progress >= count - 8) FinishRun();
                else if (progress < -8 && !InContest) CancelRun();
                else
                {
                    float place = Place(nearest);
                    newGround = place > furthest;
                    furthest = Mathf.Max(furthest, place);
                }
            }
            if (crossed && !RunActive) StartRun();
        }

        // Пройденный путь в метрах, плавно и между точками трассы.
        private float Place(int nearest) =>
            progress * course.Path.spacing + Vector3.Dot(transform.position - course.Path.Point(nearest), course.Path.Direction(nearest));

        private void StartRun()
        {
            if (Chain > 0f) BankChain();
            RunActive = true;
            if (own) LooseProp.PutAllBack();     // столбики, сбитые в прошлой попытке
            RunPoints = RunTime = 0f;
            progress = 0;
            furthest = float.MinValue;
            ForgetClips();
            Happened?.Invoke(DriftEvent.RunStarted, 0);
        }

        private void FinishRun()
        {
            if (Chain > 0f) BankChain();
            RunActive = false;
            LastRun = RunPoints;
            bool record = own && LastRun > BestRun;
            if (record)
            {
                BestRun = LastRun;
                DriftRecords.Save(BestRun);
                NewBest?.Invoke(BestRun);
            }
            Happened?.Invoke(record ? DriftEvent.NewRecord : DriftEvent.RunFinished, Mathf.RoundToInt(LastRun));
        }

        // Заезд прерван. Связка не пропадает: идёт в счёт вне заезда.
        private void CancelRun()
        {
            RunActive = false;
            RunPoints = 0f;
            if (Chain > 0f) BankChain();
        }

        private void BankChain()
        {
            float points = Chain * Multiplier;
            if (RunActive) RunPoints += points;
            else Total += points;
            ClearChain();
            if (points >= 50f) Happened?.Invoke(DriftEvent.Banked, Mathf.RoundToInt(points));
        }

        public void LoseChain()
        {
            float points = Chain * Multiplier;
            ClearChain();
            if (points >= 50f) Happened?.Invoke(DriftEvent.Lost, Mathf.RoundToInt(points));
        }

        private void ClearChain()
        {
            Chain = driftTime = clipBonus = pause = 0f;
            Multiplier = 1f;
            if (clipBest != null) Array.Clear(clipBest, 0, clipBest.Length); // стойка сорванной связки не достаётся следующей
        }

        private void ForgetClips()
        {
            if (clipDone != null) Array.Clear(clipDone, 0, clipDone.Length);
        }

        // Машину переставили клавишей: недоделанный занос и заезд не считаются.
        public void ResetRun(bool forgetResult = false)
        {
            if (InContest && RunActive)
            {
                if (Chain > 0f) BankChain();
                newGround = true;
                lastIndex = -1;
                return;
            }
            ClearChain();
            CancelRun();
            ForgetClips();
            newGround = true;
            lastIndex = -1;
            if (forgetResult) LastRun = Total = 0f;
        }

        public Collider LastHit { get; private set; }      // для проверок
        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody != null && !collision.rigidbody.TryGetComponent<Vehicle>(out _) && !collision.rigidbody.TryGetComponent<TrafficCar>(out _)) return; // конусы и стойки сбивать можно
            LastHit = collision.collider;
            if (collision.impulse.magnitude / vehicle.Spec.body.mass > CrashSpeed && Chain > 0f) LoseChain();
        }
    }
}
