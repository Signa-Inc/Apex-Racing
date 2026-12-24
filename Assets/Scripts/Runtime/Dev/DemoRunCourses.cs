using System.Collections;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Проверка новых трасс (виды и гонка на круг) и колёс с рулём у всех машин.
    public partial class DemoRun
    {
        private IEnumerator CourseRun(RenderTexture ui, string id)
        {
            Course course = session.courses.First(c => c.id == id);
            RaceControl race = session.race;
            TrackPath path = course.path;
            session.driver.enabled = false;
            for (int i = 0; i < 6; i++)
            {
                int at = path.points.Length * i / 6 + 9;
                session.dayTime.Choose(i == 3 ? 1 : i == 5 ? 2 : 0);
                session.car.PlaceRolling(path.Point(at) + Vector3.up * 0.1f, Quaternion.LookRotation(path.Direction(at)), 14f);
                session.AfterPlacing();
                yield return new WaitForSeconds(0.7f);
                Check($"{id}: на дороге в точке {at}", session.car.GroundedWheels >= 3 && !CircuitRace.OffRoad(session.car), session.car.transform.position.y);
                yield return Shot(ui, "v" + i);
                Vector3 up = path.Point(at) - path.Direction(at) * 28f + path.Side(at) * 14f + Vector3.up * 26f;
                yield return ViewShot(ui, "v" + i + "_above", up, path.Point(at + 12));
            }
            session.dayTime.Choose(0);
            session.driver.enabled = true;

            race.Place.Value = System.Array.IndexOf(session.courses, course);
            race.RivalCount.Value = 4;
            race.Laps.Value = 0;
            session.race.Level.Value = 1;
            race.StartCircuit();
            Substitute(0.86f, race.Circuit.racers.Where(r => !r.IsPlayer).Select(r => r.car).ToArray());
            race.Circuit.Tick += tick => { if (tick == 0) stand.Go = true; };
            yield return new WaitForSeconds(1.5f);
            Check($"{id}: своя трасса", race.Path == path && race.Course == course, 0f);
            yield return Shot(ui, "w1_grid");
            yield return new WaitForSeconds(12f);
            yield return Shot(ui, "w2_race");
            Time.timeScale = 4f;
            float limit = Time.time + 420f, next = 0f;
            int off = 0, notes = 0;
            while (race.Circuit.State != CircuitRace.Phase.Finished && Time.time < limit)
            {
                yield return null;
                if (Time.time < next) continue;
                next = Time.time + 1f;
                foreach (CircuitRace.Racer racer in race.Circuit.racers)
                {
                    if (!CircuitRace.OffRoad(racer.car) && racer.car.ForwardSpeed > 3f) continue;
                    off++;
                    if (notes++ < 40) Note(racer);
                }
            }
            Time.timeScale = 1f;
            foreach (CircuitRace.Racer racer in race.Circuit.racers)
                Debug.Log($"[RACE]   {racer.place}. {racer.name} {racer.finishTime:0.0}{(racer.estimated ? "~" : "")} круг {racer.laps.BestLap:0.00}, возвратов {racer.car.GetComponent<RivalDriver>().Returns}");
            int returns = race.Circuit.racers.Sum(r => r.car.GetComponent<RivalDriver>().Returns);
            Check($"{id}: гонка закончилась", race.Circuit.State == CircuitRace.Phase.Finished, race.Circuit.Player.finishTime);
            Check($"{id}: почти без возвратов на трассу", returns <= 2, returns);
            Debug.Log($"[RACE] {id}: секунд вне дороги или стоя у всех вместе {off}");
            yield return Shot(ui, "w3_results");
            race.Stop();
            race.Place.Value = 0;
        }

        // Время стоит, поэтому ждать по игровым часам нельзя.
        private IEnumerator CloseShot(RenderTexture ui, string name, Vector3 from, Vector3 at)
        {
            session.chaseCamera.Free = true;
            view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            yield return Shot(ui, name);
            session.chaseCamera.Free = false;
        }

        // Каждая машина крупно: переднее колесо вывернуто, два угла вращения (кривое колесо видно по биению), заднее, руль из салона.
        private IEnumerator WheelsRun(RenderTexture ui, int part)
        {
            session.driver.enabled = false;
            Vehicle car = session.car;
            car.arcade = false;                       // в аркаде колёса крутит само управление, а здесь угол задаём сами
            CarVisual visual = car.GetComponent<CarVisual>();
            foreach (CarInfo info in CarLibrary.All.Where((_, i) => i % 3 == part))
            {
                session.ChooseCar(info);
                car.PlaceRolling(session.path.Point(20) + Vector3.up * 0.05f, Quaternion.LookRotation(session.path.Direction(20)), 6f);
                session.AfterPlacing();
                car.steer = 0f;
                yield return new WaitForSeconds(0.25f);
                Transform[] rims = visual.Model.rims, hubs = visual.Model.hubs;
                for (int k = 0; k < 2; k++)
                {
                    car.steer = -car.Spec.steering.maxAngle;
                    yield return new WaitForSeconds(k == 0 ? 0.5f : 0.13f);
                    Time.timeScale = 0f;
                    Vector3 hub = hubs[0].position;
                    yield return CloseShot(ui, $"{info.id}_front{k}", hub - car.transform.right * 1.5f + car.transform.forward * 0.75f + Vector3.up * 0.25f, hub);
                    Time.timeScale = 1f;
                }
                Time.timeScale = 0f;
                Vector3 rear = hubs[2].position;
                yield return CloseShot(ui, $"{info.id}_rear", rear - car.transform.right * 1.6f - car.transform.forward * 0.6f + Vector3.up * 0.25f, rear);
                Time.timeScale = 1f;
                // Ось колеса должна совпадать с осью вращения, а поворот колеса — с рулём.
                float turn = Vector3.SignedAngle(car.transform.forward, Vector3.ProjectOnPlane(hubs[0].forward, car.transform.up), car.transform.up);
                Check($"{info.title}: передние колёса повернулись влево", turn < -20f, turn);
                if (info.HasCockpit)
                {
                    Check($"{info.title}: руль есть", visual.Model.steering != null, 0f);
                    for (int i = 0; i < 3; i++) session.chaseCamera.NextView();
                    car.steer = 0f;
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot(ui, info.id + "_wheel0");
                    car.steer = -9f;
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot(ui, info.id + "_wheel1");
                    session.chaseCamera.NextView();
                }
                car.steer = 0f;
            }
        }
    }
}
