using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ApexRacing
{
    // Невидимый заезд перед настоящим. На нём машина игрока едет идеально, а соперника готовят так, чтобы он приехал в нужное время.
    // Прикидка ошибается на три десятых, а на «Профи» решают сотые, поэтому здесь настоящая физика.
    public sealed class DragBench : IDisposable
    {
        private const float Dt = 0.01f;
        private const float Early = 0.3f;                    // с до зелёного: ездок стенда уходит рано, реакция потом не считается
        private static readonly Vector3 Line = new Vector3(0f, 0f, -5400f);

        // Что показал стенд: время от ухода со старта до финиша и сколько машина трогается.
        public struct Run
        {
            public float time, start;
        }

        private readonly PhysicsScene physics;
        private readonly GameObject road, treeHolder;
        private readonly DragTree tree;
        private readonly Vehicle left, right;
        private readonly KeyboardDriver driver;
        private readonly Dictionary<string, Run> known = new Dictionary<string, Run>();

        public DragBench(Scene scene)
        {
            physics = scene.GetPhysicsScene();
            road = new GameObject("Drag bench road", typeof(BoxCollider));
            road.transform.position = new Vector3(0f, -0.5f, 0f);
            road.transform.localScale = new Vector3(3000f, 1f, 12000f);
            treeHolder = new GameObject("Drag bench tree");
            tree = treeHolder.AddComponent<DragTree>();
            tree.bulbs = new Renderer[0];
            left = Car("Drag bench left");
            right = Car("Drag bench right");
            foreach (GameObject item in new[] { road, treeHolder, left.gameObject, right.gameObject }) SceneManager.MoveGameObjectToScene(item, scene);
            driver = left.gameObject.AddComponent<KeyboardDriver>();
            driver.enabled = false;
            driver.Attach(left);
        }

        private static Vehicle Car(string name)
        {
            var car = new GameObject(name, typeof(Rigidbody)).AddComponent<Vehicle>();
            car.enabled = false;                             // шагаем сами
            return car;
        }

        public void Dispose()
        {
            foreach (GameObject item in new[] { road, treeHolder, left.gameObject, right.gameObject })
                if (Application.isPlaying) Object.Destroy(item);
                else Object.DestroyImmediate(item);
        }

        private static string Key(CarSpec spec, int length, float grip, bool arcade, DriverAssists assists) =>
            $"{length} {grip} {arcade} {assists?.Choice} {JsonUtility.ToJson(spec)}";

        // Прогоны считаются по шагам: заранее — понемногу в каждом кадре, а если ждать некогда — сразу до конца.
        public static void Rush(IEnumerator work)
        {
            while (work.MoveNext()) { }
        }

        // Идеальный заезд игрока: газ в пол, launch control, передачи вовремя, закись сразу.
        public Run Player(CarSpec spec, int length, float grip, bool arcade, DriverAssists assists)
        {
            Rush(PlayerSteps(spec, length, grip, arcade, assists));
            return known[Key(spec, length, grip, arcade, assists)];
        }

        public IEnumerator PlayerSteps(CarSpec spec, int length, float grip, bool arcade, DriverAssists assists)
        {
            string key = Key(spec, length, grip, arcade, assists);
            return known.ContainsKey(key) ? Nothing() : Drive(key, spec, null, length, grip, arcade, assists);
        }

        private static IEnumerator Nothing() { yield break; }

        private static string RivalKey(CarSpec spec, int length, float grip, float launch) => launch + Key(spec, length, grip, false, null);

        // Одна машина едет, вторая стоит выключенной. mine — за игрока, иначе за соперника.
        private IEnumerator Drive(string key, CarSpec mine, CarSpec other, int length, float grip, bool arcade, DriverAssists assists, float launch = 1f)
        {
            bool playing = mine != null;
            foreach (Vehicle car in new[] { left, right })
            {
                car.gameObject.SetActive(true);
                car.Setup((mine ?? other).Copy());
                car.gripBoost = grip;
                car.Body.interpolation = RigidbodyInterpolation.None;
                car.throttle = car.brake = car.handbrake = car.steer = 0f;
                car.nitro = false;
                car.AutoGearbox.enabled = true;
            }
            if (assists != null) left.Assists.Choice = assists.Choice;
            left.Assists.launchControl = right.Assists.launchControl = true;
            driver.Arcade = arcade;
            DragStunt.Kind?[] forced = (DragStunt.Kind?[])DragStunt.Forced.Clone();
            DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;
            var race = new DragRace(tree, left, right, "", Line, Vector3.forward, 1f, -Early, launch, false, length);
            (DragStunt.Forced[0], DragStunt.Forced[1]) = (forced[0], forced[1]);
            left.FreshTires();
            right.FreshTires();
            (playing ? right : left).gameObject.SetActive(false);
            Physics.SyncTransforms();
            DragRace.Runner runner = playing ? race.Player : race.Rival;
            race.Solo = runner;
            for (float t = 0f; t < 60f && !runner.Finished; t += Dt)
            {
                if (playing)
                {
                    bool go = race.Clock >= -Early;
                    driver.Drive(Dt, true, false, 0f, !go);
                    left.nitro = go && left.ForwardSpeed > 14f;
                }
                race.Update(Dt);
                runner.car.Simulate(Dt);
                physics.Simulate(Dt);
                yield return null;
            }
            left.gameObject.SetActive(false);
            right.gameObject.SetActive(false);
            known[key] = new Run { time = runner.Finished ? runner.splits[DragRace.Splits - 1] : 60f, start = runner.reaction + Early };
        }

        // Сколько на деле едет соперник на такой машине: за сколько трогается и время от ухода со старта до финиша.
        public Run Rival(CarSpec spec, int length, float grip, float launch = 1f)
        {
            string key = RivalKey(spec, length, grip, launch);
            if (!known.ContainsKey(key)) Rush(Drive(key, null, spec, length, grip, false, null, launch));
            return known[key];
        }

        // Готовит машину соперника так, чтобы на деле она ехала target секунд. guess — во сколько раз прикидка длиннее правды.
        public CarSpec Match(CarInfo info, float target, int length, float grip, out Run real, float launch = 1f)
        {
            var fit = new Fit();
            Rush(MatchSteps(info, target, length, grip, launch, fit));
            real = fit.real;
            return fit.spec;
        }

        public class Fit
        {
            public CarInfo info;
            public CarSpec spec;
            public Run real;
        }

        public IEnumerator MatchSteps(CarInfo info, float target, int length, float grip, float launch, Fit fit)
        {
            float guess = 1.045f, closest = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                CarSpec spec = DragEstimate.Match(info, target * guess, grip, DragRace.Lengths[length]);
                string key = RivalKey(spec, length, grip, launch);
                if (!known.ContainsKey(key))
                    for (IEnumerator ride = Drive(key, null, spec, length, grip, false, null, launch); ride.MoveNext();) yield return null;
                Run run = known[key];
                float off = Mathf.Abs(run.time - target);
                if (off < closest) (closest, fit.info, fit.spec, fit.real) = (off, info, spec, run);
                if (off < 0.015f) break;
                guess *= target / run.time;
            }
        }
    }
}
