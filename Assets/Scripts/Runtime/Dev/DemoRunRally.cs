using System.Collections;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Проверка ралли: виды, прыжки, круг на время и гонка с соперниками.
    public partial class DemoRun
    {
        private IEnumerator RallyViews(RenderTexture ui)
        {
            if (!CarGiven) session.ChooseCar(CarLibrary.Find(CarLibrary.RallyCar));
            session.UsePreset(session.Presets[5]);
            session.GoTo(Area.Rally);
            yield return new WaitForSeconds(1.5f);
            Check("ралли: машина на дороге", session.Place == Area.Rally && session.car.GroundedWheels == 4, session.car.transform.position.y);
            TrackPath path = session.rally.path;
            int[] places = { 0, 160, 420, 700, 1000, 1350 };
            for (int i = 0; i < places.Length; i++)
            {
                session.dayTime.Choose(i == 4 ? 1 : i == 5 ? 2 : 0);
                session.car.PlaceRolling(path.Point(places[i]) + Vector3.up * 0.1f, Quaternion.LookRotation(path.Direction(places[i])), 24f);
                session.AfterPlacing();
                yield return new WaitForSeconds(0.9f);
                yield return Shot(ui, $"h{i}_rally");
            }
            session.dayTime.Choose(0);
            session.GoTo(Area.Ground);
            yield return new WaitForSeconds(1.5f);
            yield return Shot(ui, "h7_ground");
            session.GoTo(Area.Drift);
            yield return new WaitForSeconds(1.5f);
            yield return Shot(ui, "h8_drift");
        }

        private IEnumerator RallyTrial(RenderTexture ui)
        {
            RaceControl race = session.race;
            if (!CarGiven) session.ChooseCar(CarLibrary.Find(CarLibrary.RallyCar));
            session.UsePreset(session.Presets[5]);
            race.Place.Value = 2;
            race.StartTrial();
            Substitute(0.82f, new Vehicle[0]);
            stand.Go = true;
            float air = 0f, longest = 0f, top = 0f, limit = Time.time + 420f, nextShot = Time.time + 12f;
            float lastNote = 0f;
            int flights = 0, shots = 0, off = 0, mark = 0;
            string way = "";
            bool wasOff = false;
            var trail = new System.Collections.Generic.Queue<string>();   // последние секунды перед вылетом
            Time.timeScale = 3f;
            while (race.Trial.laps.Lap < 2 && Time.time < limit)
            {
                yield return new WaitForFixedUpdate();
                Vehicle car = session.car;
                top = Mathf.Max(top, car.SpeedKmh);
                bool isOff = CircuitRace.OffRoad(car);
                if (isOff) off++;
                int point = session.rally.path.NearestIndex(car.transform.position, -1);
                if (trail.Count == 0 || Time.time > lastNote + 0.25f)
                {
                    lastNote = Time.time;
                    TrackPath road = session.rally.path;
                    trail.Enqueue($"{point} {car.SpeedKmh:0}/{car.GetComponent<RivalDriver>().Planned * 3.6f:0} угол{car.SlipAngle:0} руль{car.steer:0} газ{car.throttle:0.0} торм{car.brake:0.0} вбок{road.Across(car.transform.position, point):0.0} колёс{car.GroundedWheels} кривизна{road.Curvature(point) * 1000f:0}");
                    if (trail.Count > 14) trail.Dequeue();
                }
                if (isOff && !wasOff && car.GroundedWheels > 1) Debug.Log("[RACE] вылет: " + string.Join(" | ", trail));
                if (isOff != wasOff || race.Trial.laps.Progress > mark * 200f)
                {
                    if (isOff == wasOff) mark++;
                    way += $" {point}{(isOff ? "!" : "")}:{car.SpeedKmh:0}";
                    wasOff = isOff;
                }
                if (car.GroundedWheels == 0) air += Time.fixedDeltaTime;
                else if (air > 0f)
                {
                    if (air > 0.2f) flights++;
                    longest = Mathf.Max(longest, air);
                    air = 0f;
                }
                if (shots < 2 && air > 0.16f || shots >= 2 && shots < 5 && Time.time > nextShot)
                {
                    nextShot = Time.time + 35f;
                    Time.timeScale = 1f;
                    yield return Shot(ui, $"i{shots++}_rally_run");
                    Time.timeScale = 3f;
                }
            }
            Time.timeScale = 1f;
            Debug.Log($"[RACE] ралли: круг {race.Trial.laps.LastLap:0.0} с, средняя {race.Trial.laps.length / Mathf.Max(1f, race.Trial.laps.LastLap) * 3.6f:0} км/ч, наибольшая {top:0}, прыжков {flights}, самый долгий {longest:0.00} с, вне дороги {off * Time.fixedDeltaTime:0.0} с, возвратов {stand.Returns}");
            Debug.Log("[RACE] точка:скорость" + way);
            Check("ралли: круг засчитан", race.Trial.Record != null && TrackRecords.Load(race.RecordName) != null, race.Trial.laps.LastLap);
            race.Stop();
        }

        private IEnumerator RallyRace(RenderTexture ui)
        {
            RaceControl race = session.race;
            if (!CarGiven) session.ChooseCar(CarLibrary.Find(CarLibrary.RallyCar));
            session.UsePreset(session.Presets[5]);
            race.Place.Value = 2;
            race.RivalCount.Value = 4;
            race.Laps.Value = 0;
            session.race.Level.Value = 1;
            race.StartCircuit();
            Substitute(0.85f, race.Circuit.racers.Where(r => !r.IsPlayer).Select(r => r.car).ToArray());
            race.Circuit.Tick += tick => { if (tick == 0) stand.Go = true; };
            yield return new WaitForSeconds(2f);
            yield return Shot(ui, "j1_grid");
            yield return new WaitForSeconds(12f);
            yield return Shot(ui, "j2_pack");
            Time.timeScale = 3f;
            float limit = Time.time + 700f;
            while (race.Circuit.Player.laps.Lap < 2 && race.Circuit.State != CircuitRace.Phase.Finished && Time.time < limit) yield return null;
            Time.timeScale = 1f;
            foreach (CircuitRace.Racer racer in race.Circuit.racers)
                Debug.Log($"[RACE]   {racer.place}. {racer.name} круг {racer.laps.LastLap:0.0}, путь {racer.laps.Progress:0}, возвратов {racer.car.GetComponent<RivalDriver>().Returns}");
            Check("ралли: игрок проехал круг", race.Circuit.Player.laps.Lap >= 2, race.Circuit.Player.laps.LastLap);
            Check("ралли: все едут", race.Circuit.racers.All(r => r.laps.Progress > race.Circuit.Player.laps.length * 0.7f), race.Circuit.racers.Min(r => r.laps.Progress));
            race.Stop();
        }
    }
}
