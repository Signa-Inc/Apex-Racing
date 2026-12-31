using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ApexRacing.Tests
{
    // Драг целиком: игрок на клавишах против соперника, со светофором, как в игре.
    public class DragTests
    {
        private const float Grip = 1.3f;
        private static readonly string[] Everyone = Array.ConvertAll(CarLibrary.All, car => car.id);

        // Игрок держит газ на ручнике и отпускает его через reaction после зелёного. late — на сколько секунд он опаздывает с каждой передачей.
        internal sealed class Duel : IDisposable
        {
            public readonly CarLab lab;
            public readonly DragRace race;
            public readonly Vehicle me, foe;
            public readonly KeyboardDriver driver;
            public bool gas = true;
            public float bottle = 14f;                 // м/с: с какой скорости жмёт закись
            private readonly float reaction, late;
            private float over;
            private readonly GameObject lamps;

            public Duel(CarSpec mine, CarSpec other, float reaction, float rivalReaction, float late = 0f, bool flights = false, int length = 0, float grip = Grip, bool arcade = true)
            {
                (this.reaction, this.late) = (reaction, late);
                lab = new CarLab(mine);
                me = lab.car;
                me.gripBoost = grip;
                driver = me.gameObject.AddComponent<KeyboardDriver>();
                driver.Attach(me);
                driver.Arcade = arcade;
                foe = new GameObject("Rival", typeof(Rigidbody)).AddComponent<Vehicle>();
                foe.Setup(other);
                foe.gripBoost = grip;
                foe.Assists.launchControl = true;
                lamps = new GameObject("Tree");
                DragTree tree = lamps.AddComponent<DragTree>();
                tree.bulbs = new Renderer[0];
                race = new DragRace(tree, me, foe, "Соперник", new Vector3(0f, 0f, -5400f), Vector3.forward, 1f, rivalReaction, 1f, flights, length);
                me.Assists.launchControl = true;
                me.FreshTires();
                foe.FreshTires();
                Physics.SyncTransforms();
            }

            public void Tick()
            {
                bool go = race.Clock >= reaction;
                me.AutoGearbox.enabled = late <= 0f || me.Powertrain.Gear < 1;
                if (late > 0f && me.Powertrain.Gear > 0 && me.Powertrain.Gear < me.Spec.gearbox.forwardRatios.Length && !me.Powertrain.IsShifting)
                {
                    over = me.Powertrain.Rpm > me.Spec.engine.limiterRpm * 0.965f ? over + CarLab.Dt : over;
                    if (over > late) { me.Powertrain.ShiftTo(me.Powertrain.Gear + 1); over = 0f; }
                }
                driver.Drive(CarLab.Dt, gas, false, 0f, !go);
                me.nitro = gas && go && me.ForwardSpeed > bottle;
                race.Update(CarLab.Dt);
                foe.Simulate(CarLab.Dt);
                lab.Tick();
            }

            public void Run(float limit = 70f)
            {
                for (float t = 0f; t < limit && race.State != DragRace.Phase.Finished; t += CarLab.Dt) Tick();
            }

            public void Dispose()
            {
                Object.DestroyImmediate(foe.gameObject);
                Object.DestroyImmediate(lamps);
                lab.Dispose();
            }
        }

        [SetUp] public void Calm() => DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;
        [TearDown] public void Free() => DragStunt.Forced[0] = DragStunt.Forced[1] = null;

        // Трогаться можно только с зелёного: за две сотых до него — уже фальстарт, хотя машина ещё стоит.
        [Test]
        public void OnlyGreenStarts()
        {
            CarSpec spec = CarLibrary.Find("s15").Presets[0].Build(CarLibrary.Find("s15").Stock);
            using (var early = new Duel(spec, spec, -0.02f, 0.3f))
            {
                for (int i = 0; i < 600 && !early.race.Player.foul; i++) early.Tick();
                Assert.True(early.race.Player.foul);
                Assert.Less(early.race.Clock, 0f);
                Assert.Less(early.race.Player.reaction, 0f);
            }
            using (var fair = new Duel(spec, spec, 0f, 0.3f))
            {
                fair.Run();
                Assert.False(fair.race.Player.foul);
                Assert.Greater(fair.race.Player.reaction, 0.05f);
                Assert.False(fair.race.Rival.foul);
                Assert.True(fair.race.PlayerWon);        // на равных машинах решает реакция
            }
        }

        // «Профи»: на любой машине и на любой дистанции идеальный заезд выигрывает, но еле-еле, а ошибка проигрывает.
        [Test]
        public void ProfiIsHardButBeatable([ValueSource(nameof(Everyone))] string id, [Values(0, 1, 2)] int length)
        {
            CarInfo info = CarLibrary.Find(id);
            // Половину мили и милю обычно проверяем через машину: заезды длинные. С DRAG_FULL=1 — все.
            if (length > 0 && Array.IndexOf(CarLibrary.All, info) % 4 != length && Environment.GetEnvironmentVariable("DRAG_FULL") != "1") return;
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new DragBench(scene))
                foreach (int preset in length == 0 ? new[] { 0, 1 } : new[] { 0 })
                {
                    CarSpec mine = info.Presets[preset].Build(info.Stock);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    DragBench.Run ideal = bench.Player(mine, length, Grip, true, new DriverAssists());
                    // Как в игре: не вышло подогнать одну машину — берём следующую.
                    float target = ideal.time * RaceControl.DragPace[3];
                    int from = Array.IndexOf(CarLibrary.All, info) * 5 + 3 + preset + length;
                    CarSpec foe = null;
                    CarInfo other = null;
                    DragBench.Run real = default;
                    for (int i = 0; i < 6 && (foe == null || Mathf.Abs(real.time - target) > 0.06f); i++)
                    {
                        other = CarLibrary.All[(from + i * 4) % CarLibrary.All.Length];
                        foe = bench.Match(other, target, length, Grip, out real);
                    }
                    long spent = watch.ElapsedMilliseconds;
                    Vector2 wait = RaceControl.DragReaction[3];
                    float middle = (wait.x + wait.y) * 0.5f, late = RaceControl.Release(middle, ideal.start, real.start);
                    float press = middle - 0.015f;       // идеальный игрок чуть быстрее соперника «Профи»
                    using (var duel = new Duel(mine, foe, press, late, 0f, false, length))
                    {
                        duel.Run();
                        DragRace.Runner a = duel.race.Player, b = duel.race.Rival;
                        float ahead = b.Total - a.Total;
                        Debug.Log($"[INFO] {id} {preset} {length}: стенд {ideal.time:0.00}, игрок {a.reaction:0.000} + {a.splits[4]:0.00} ({a.finishSpeed:0} км/ч); {other.id} стенд {real.time:0.00}, {b.reaction:0.000} + {b.splits[4]:0.00} ({b.finishSpeed:0}); запас {ahead:0.000}; {spent} мс");
                        Assert.AreEqual(ideal.time, a.splits[4], 0.05f, id);
                        Assert.AreEqual(middle + ideal.start, b.reaction, 0.02f, id);
                        Assert.That(ahead, Is.InRange(-0.02f, 0.13f), id);
                    }
                    if (length > 0 || mine.gearbox.forwardRatios.Length < 3) continue;
                    using (var sloppy = new Duel(mine, foe, press, late, 0.25f))
                    {
                        sloppy.Run();
                        Debug.Log($"[INFO] {id} {preset}: с опозданием на каждой передаче запас {sloppy.race.Rival.Total - sloppy.race.Player.Total:0.000}");
                        Assert.False(sloppy.race.PlayerWon, id + ": с поздними передачами выигрывать нельзя");
                    }
                }
            EditorSceneManager.ClosePreviewScene(scene);
        }

        // «Профи» в свободном заезде: даже если соперник на прямой чуть быстрее или медленнее, он приезжает нос в нос,
        // а победителя решает реакция игрока: быстрее порога — выиграл.
        [Test]
        public void ProfiRivalStaysNoseToNose([Values("s15", "p911", "chiron")] string id, [Values(0.97f, 1f, 1.03f)] float pace)
        {
            CarInfo info = CarLibrary.Find(id);
            CarSpec mine = info.Presets[0].Build(info.Stock);
            var scene = EditorSceneManager.NewPreviewScene();
            using (var bench = new DragBench(scene))
            {
                float distance = DragRace.Lengths[0];
                DragBench.Run ideal = bench.Player(mine, 0, Grip, true, new DriverAssists());
                CarSpec other = DragEstimate.Match(info, DragEstimate.Time(mine, Grip, distance) * pace, Grip, distance);
                float release = RaceControl.Release(RaceControl.ProfiReaction, ideal.start, bench.Rival(other, 0, Grip).start);
                foreach (float press in new[] { RaceControl.ProfiReaction - 0.08f, RaceControl.ProfiReaction + 0.08f })
                    using (var duel = new Duel(mine, other, press, release))
                    {
                        duel.race.Neck = RaceControl.ProfiReaction + ideal.start;
                        duel.Run();
                        DragRace.Runner a = duel.race.Player, b = duel.race.Rival;
                        Debug.Log($"[INFO] нос в нос {id} {pace}: игрок {a.reaction:0.000} + {a.splits[4]:0.00}, соперник {b.reaction:0.000} + {b.splits[4]:0.00}, разница {b.Total - a.Total:0.000}");
                        Assert.That(Mathf.Abs(b.Total - a.Total), Is.LessThan(0.035f), id);      // не дальше пары метров
                        Assert.AreEqual(press < RaceControl.ProfiReaction, duel.race.PlayerWon, id);
                    }
            }
            EditorSceneManager.ClosePreviewScene(scene);
        }

        // Сколько решает закись: вся с 50 км/ч, вся после 150 и никакой.
        [Test]
        public void NitroWeight([Values("s15", "vaz2107", "supra", "f40", "r35", "gt3", "chiron", "gemera")] string id)
        {
            CarInfo info = CarLibrary.Find(id);
            var said = new System.Text.StringBuilder();
            for (int preset = 0; preset < 2; preset++)
            {
                CarSpec mine = info.Presets[preset].Build(info.Stock);
                said.Append($" настройка {preset} ({mine.engine.PeakPower(out _):0} л.с., закись {mine.nitro.power:0} л.с. на {mine.nitro.seconds:0.0} с):");
                foreach (float from in new[] { 14f, 42f, 999f })
                {
                    using var duel = new Duel(mine, info.Presets[0].Build(info.Stock), 0.1f, 0.1f) { bottle = from };
                    duel.Run();
                    said.Append($" {duel.race.Player.splits[4]:0.00}/{duel.race.Player.finishSpeed:0}");
                }
            }
            Debug.Log($"[INFO] закись {id}:{said}");
        }

        [TestCase("s15"), TestCase("chiron"), TestCase("p911")]
        public void NobodyLeavesTheLane(string id)
        {
            CarInfo info = CarLibrary.Find(id);
            using var duel = new Duel(info.Presets[1].Build(info.Stock), info.Presets[0].Build(info.Stock), 0.1f, 0.1f);
            float worst = 0f;
            for (float t = 0f; t < 25f && !(duel.race.Player.Finished && duel.race.Rival.Finished); t += CarLab.Dt)
            {
                duel.Tick();
                worst = Mathf.Max(worst, Mathf.Abs(duel.me.transform.position.x + DragRace.LaneOffset), Mathf.Abs(duel.foe.transform.position.x - DragRace.LaneOffset));
            }
            Assert.IsTrue(duel.race.Player.Finished);
            Assert.Less(worst, 0.15f);
        }

        // Нос поднимается заметно, машина опускается обратно и доезжает почти с тем же временем.
        [TestCase("s15"), TestCase("f40"), TestCase("p1")]
        public void WheelieComesDownAndFinishes(string id)
        {
            CarInfo info = CarLibrary.Find(id);
            CarSpec spec = info.Presets[1].Build(info.Stock);
            float Race(DragStunt.Kind kind, out float nose)
            {
                DragStunt.Forced[0] = kind;
                using var duel = new Duel(spec, info.Presets[1].Build(info.Stock), 0.1f, 0.1f);
                nose = 0f;
                for (float t = 0f; t < 25f && !duel.race.Player.Finished; t += CarLab.Dt)
                {
                    duel.Tick();
                    nose = Mathf.Max(nose, duel.race.Player.stunt.Nose);
                }
                Assert.IsTrue(duel.race.Player.Finished, id);
                Assert.Greater(duel.me.transform.up.y, 0.99f);
                return duel.race.Player.splits[4];
            }
            float plain = Race(DragStunt.Kind.None, out float low), lifted = Race(DragStunt.Kind.Wheelie, out float high);
            Debug.Log($"[INFO] {id}: нос {low:0.0}° и {high:0.0}°, {plain:0.00} и {lifted:0.00} с");
            Assert.Greater(high, low + 1.5f);
            Assert.Less(high, 15f);
            Assert.Less(Mathf.Abs(lifted - plain), 0.35f);
        }

        // Газ не отпустил — оторвало, заезд проигран. Отпустил вовремя — машина осталась на дороге.
        [TestCase("f40", true), TestCase("f40", false), TestCase("chiron", true), TestCase("chiron", false)]
        public void FlightCanBeSaved(string id, bool lift)
        {
            CarInfo info = CarLibrary.Find(id);
            DragStunt.Forced[0] = DragStunt.Kind.Flight;
            using var duel = new Duel(info.Presets[1].Build(info.Stock), info.Presets[1].Build(info.Stock), 0.1f, 0.1f);
            float up = -1f, height = 0f;
            duel.race.NoseUp += () => up = 0f;
            for (float t = 0f; t < 30f && duel.race.State != DragRace.Phase.Finished; t += CarLab.Dt)
            {
                duel.Tick();
                if (up >= 0f) up += CarLab.Dt;
                if (lift) duel.gas = up < 0.35f || up > 1.4f;      // человек реагирует за треть секунды
                height = Mathf.Max(height, duel.me.transform.position.y);
            }
            Debug.Log($"[INFO] {id}, отпустил {lift}: высота {height:0.0} м, оторвало {duel.race.Player.Crashed}, победа {duel.race.PlayerWon}");
            Assert.Greater(up, 0f);
            Assert.AreEqual(lift, !duel.race.Player.Crashed);
            Assert.AreEqual(lift, duel.race.Player.Finished);
            if (!lift) { Assert.Greater(height, 1.5f); Assert.IsFalse(duel.race.PlayerWon); }
        }

        // Корму подбросило (стык, удар) — машина не клюёт носом и садится обратно.
        [TestCase("f40"), TestCase("zonda"), TestCase("vaz2107")]
        public void TailStaysDown(string id)
        {
            CarInfo info = CarLibrary.Find(id);
            using var duel = new Duel(info.Presets[0].Build(info.Stock), info.Presets[0].Build(info.Stock), 0.1f, 0.1f);
            for (float t = 0f; t < 6f; t += CarLab.Dt) duel.Tick();
            duel.me.Body.AddTorque(duel.me.transform.right * 2f, ForceMode.VelocityChange);       // носом вниз
            float dive = 0f;
            for (float t = 0f; t < 3f; t += CarLab.Dt)
            {
                duel.Tick();
                dive = Mathf.Max(dive, -duel.race.Player.stunt.Nose);
            }
            Debug.Log($"[INFO] {id}: клюнул на {dive:0.0}°");
            Assert.Less(dive, 8f);
            Assert.Greater(duel.me.transform.up.y, 0.99f);
        }

        [Test]
        public void StuntsAreRareAndOnlyForStrongCars()
        {
            foreach (CarInfo info in CarLibrary.All)
            {
                DragStunt.Chances(info.Presets[0].Build(info.Stock), out float wheelie, out float flight);
                Assert.LessOrEqual(wheelie, 0.36f);
                Assert.AreEqual(0f, flight, info.id);        // в игре никого не отрывает
            }
            CarInfo f40 = CarLibrary.Find("f40");
            CarSpec slow = CarLibrary.Find("vaz2107").Stock.Copy();      // Stock общий для всех, портить его нельзя
            slow.engine.powerScale *= 0.4f;
            DragStunt.Chances(slow, out float weak, out float weakFlight);
            Assert.AreEqual(0f, weak + weakFlight);
            DragStunt.Chances(f40.Stock, out float strong, out float strongFlight);
            Assert.Greater(strong, 0.1f);
        }
    }
}
