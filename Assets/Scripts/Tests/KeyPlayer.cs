using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ApexRacing.Tests
{
    // «Человек» за клавиатурой: видит дорогу с опозданием 0,2 с и умеет только нажимать и отпускать клавиши.
    // Им сравниваем управление: чем меньше он вылетает и чем реже дёргает клавиши, тем проще играть.
    public sealed class KeyPlayer
    {
        public const float Reaction = 0.2f;
        public bool drift;
        public float courage = 0.72f;      // какую долю сцепления готов использовать в повороте

        public float outside, sliding, angleSum, distance, driven, worstAngle;
        public int spins, presses;

        private struct Sight { public Vector3 place, velocity, forward; public float yaw, angle; }
        private readonly Queue<Sight> seen = new Queue<Sight>();
        private readonly TrackPath path;
        private readonly Vehicle car;
        private readonly KeyboardDriver driver;
        private int nearest;
        private float lastTurn, pull, spinning, held;

        public KeyPlayer(Vehicle car, KeyboardDriver driver, TrackPath path)
        {
            this.car = car;
            this.driver = driver;
            this.path = path;
            nearest = path.NearestIndex(car.transform.position);
        }

        // Точки трассы из настоящей игровой сцены.
        public static Vector3[] LoadTrack(string name, out float width, out float spacing)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity", OpenSceneMode.Single);
            foreach (TrackPath path in Object.FindObjectsByType<TrackPath>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (path.name != name + " Path") continue;
                width = path.width;
                spacing = path.spacing;
                return (Vector3[])path.points.Clone();
            }
            throw new System.Exception("нет трассы " + name);
        }

        public void Tick(float dt)
        {
            Transform body = car.transform;
            Vector3 velocity = Vector3.ProjectOnPlane(car.Body.linearVelocity, Vector3.up);
            seen.Enqueue(new Sight { place = body.position, velocity = velocity, forward = body.forward, yaw = car.YawRate, angle = -car.SlipAngle });
            Sight sight = seen.Peek();
            if (seen.Count > Mathf.RoundToInt(Reaction / dt)) seen.Dequeue();

            float speed = sight.velocity.magnitude;
            int place = path.NearestIndex(sight.place, nearest);
            Vector3 course = speed > 3f ? sight.velocity.normalized : sight.forward;
            Vector3 now = sight.place + course * (speed * Reaction);       // человек знает, что машина едет дальше
            Vector3 aim = path.PointAhead(place, speed * Reaction + 7f + speed * (drift ? 0.75f : 0.6f)) - now;
            float error = Vector3.SignedAngle(course, aim, Vector3.up) - Mathf.Clamp(sight.yaw * Mathf.Rad2Deg * (drift ? 0.15f : 0.25f), -20f, 20f);

            float target = 60f;
            for (float d = 0f; d < 200f; d += 6f)
            {
                float corner = Mathf.Sqrt(courage * 9.81f * car.CorneringGrip(speed) * path.RadiusAhead(place, d));
                target = Mathf.Min(target, Mathf.Sqrt(corner * corner + 2f * 5.5f * d));
            }

            // Одну клавишу держат хотя бы 0,08 с: быстрее пальцы не умеют.
            held += dt;
            float edge = drift ? 5f : 2.2f;
            float turn = Mathf.Abs(error) < edge ? 0f : Mathf.Sign(error);
            if (held < 0.08f) turn = lastTurn;
            if (turn != lastTurn) { held = 0f; if (turn != 0f) presses++; }
            lastTurn = turn;

            bool gas = speed < target - 0.3f, stop = speed > target + (drift ? 4f : 1.5f);
            if (drift)
            {
                float ahead = path.Curvature(place + Mathf.RoundToInt(speed * 0.55f / path.spacing));
                bool sleeping = Mathf.Abs(sight.angle) < 10f;
                pull = Mathf.Max(0f, pull - dt);
                if (sleeping && pull == 0f && speed > 9f && Mathf.Abs(ahead) > 1f / 70f) { pull = 0.8f; }
                bool brakeNow = pull > 0.5f;
                if (brakeNow) lastTurn = turn = Mathf.Sign(ahead);
                if (!sleeping) { gas = speed < target + 2f; stop = speed > target + 6f; }
                driver.Drive(dt, gas, stop && !brakeNow, turn, brakeNow);
            }
            else driver.Drive(dt, gas, stop, turn, false);

            // Счёт.
            driven += dt;
            int before = nearest;
            nearest = path.NearestIndex(body.position, nearest);
            int step = nearest - before;
            if (step > path.points.Length / 2) step -= path.points.Length;
            if (step < -path.points.Length / 2) step += path.points.Length;
            distance += step * path.spacing;
            float across = Mathf.Abs(path.Across(body.position, nearest));
            if (across > path.width * 0.5f) outside += dt;
            float angle = Mathf.Abs(car.SlipAngle);
            worstAngle = Mathf.Max(worstAngle, angle);
            if (velocity.magnitude > 5f && angle > 14f) { sliding += dt; angleSum += angle * dt; }
            spinning = angle > 80f || velocity.magnitude < 2f ? spinning + dt : 0f;
            if (spinning > 1.2f || across > 25f)
            {
                spins++;
                spinning = 0f;
                driver.ResetInput();
                car.Place(path.Point(nearest), Quaternion.LookRotation(path.Direction(nearest)));
                Physics.SyncTransforms();
                seen.Clear();
            }
        }

        public string Report() =>
            $"путь {distance:0} м, средняя {distance / driven * 3.6f:0} км/ч, вне дороги {outside / driven * 100f:0}%, разворотов {spins}, " +
            $"нажатий в минуту {presses / driven * 60f:0}, в заносе {sliding / driven * 100f:0}% (угол {(sliding > 0f ? angleSum / sliding : 0f):0}°), худший угол {worstAngle:0}°";
    }
}
