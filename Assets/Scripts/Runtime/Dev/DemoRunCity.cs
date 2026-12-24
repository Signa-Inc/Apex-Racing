using System.Collections;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Проверка города: виды в разное время суток, поток машин, столкновение, заезды по улицам.
    public partial class DemoRun
    {
        private IEnumerator ViewShot(RenderTexture ui, string name, Vector3 from, Vector3 at)
        {
            session.chaseCamera.Free = true;
            view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            yield return new WaitForSeconds(0.4f);     // фонари включаются не каждый кадр
            yield return Shot(ui, name);
            session.chaseCamera.Free = false;
        }

        private IEnumerator CityViews(RenderTexture ui)
        {
            City city = session.city;
            session.GoTo(Area.City);
            session.driver.enabled = false;
            yield return new WaitForSeconds(2f);
            string[] times = { "day", "sunset", "night" };
            for (int i = 0; i < 3; i++)
            {
                session.dayTime.Choose(i);
                yield return new WaitForSeconds(0.5f);
                yield return Shot(ui, "e1_drive_" + times[i]);
                yield return ViewShot(ui, "e2_above_" + times[i], new Vector3(560f, 190f, -40f), new Vector3(1200f, 0f, 240f));
                yield return ViewShot(ui, "e3_street_" + times[i], city.Node(4, 5) + new Vector3(5f, 2.2f, -40f), city.Node(4, 6) + Vector3.up * 14f);
                yield return ViewShot(ui, "e4_park_" + times[i], city.Node(1, 7) + new Vector3(9.5f, 1.8f, 60f), city.Node(2, 8) + new Vector3(-30f, 4f, -20f));
            }
            session.dayTime.Choose(0);
            yield return ViewShot(ui, "e5_link", new Vector3(500f, 14f, 420f), new Vector3(690f, 5f, 450f));
            yield return ViewShot(ui, "e6_crossing", city.Node(1, 4) + new Vector3(-22f, 12f, -24f), city.Node(1, 4) + new Vector3(4f, 0f, 6f));
            yield return ViewShot(ui, "e7_old_shops", city.Node(0, 4) + new Vector3(3f, 1.7f, 20f), city.Node(0, 4) + new Vector3(12f, 3f, 34f));
        }

        // Город живёт сам: игрок стоит у тротуара, а мы считаем, кто ездит, кто застрял и кто врезался без нас.
        private IEnumerator CityTraffic(RenderTexture ui)
        {
            Traffic traffic = session.city.traffic;
            session.GoTo(Area.City);
            session.driver.enabled = false;
            session.car.brake = 1f;
            session.car.Place(session.city.Node(1, 5) + new Vector3(-60f, 0.2f, -9f), Quaternion.Euler(0f, 90f, 0f));
            yield return new WaitForSeconds(1f);
            GameOption amount = GameOptions.Find("traffic");
            GameOptions.Set(amount, 3);
            yield return new WaitForSeconds(1f);
            // Плотный поток должен быть виден: считаем машины впереди на своей улице.
            float seen = 0f;
            session.driver.enabled = false;
            for (int n = 0; n < 40; n++)
            {
                yield return new WaitForSeconds(0.5f);
                Transform me = session.car.transform;
                seen += traffic.cars.Count(c => c.gameObject.activeSelf && Vector3.Dot(c.transform.position - me.position, me.forward) is > 0f and < 200f && Mathf.Abs(Vector3.Dot(c.transform.position - me.position, me.right)) < 16f) / 40f;
            }
            Check("машин на улицах", traffic.cars.Count(c => c.gameObject.activeSelf) >= 60, traffic.cars.Count(c => c.gameObject.activeSelf));
            Check("впереди плотно", seen >= 14f, seen);
            Time.timeScale = 3f;
            var still = new float[traffic.cars.Length];
            float worst = 0f, sum = 0f, crashes = 0f, bump = 0f, lean = 0f;
            int samples = 0;
            var loose = new bool[traffic.cars.Length];
            for (float time = 0f; time < 150f; time += Time.deltaTime)
            {
                yield return null;
                for (int i = 0; i < traffic.cars.Length; i++)
                {
                    TrafficCar car = traffic.cars[i];
                    if (!car.gameObject.activeSelf) continue;
                    sum += car.Speed;
                    samples++;
                    still[i] = car.Speed < 0.4f ? still[i] + Time.deltaTime : 0f;
                    if (still[i] > worst)
                    {
                        worst = still[i];
                        if (worst > 45f && worst % 5f < Time.deltaTime) Debug.Log($"[CITY] {car.name} стоит {worst:0} с: {car.Describe()}\n" + string.Join("\n", traffic.cars.Where(c => c != car && c.gameObject.activeSelf && (c.transform.position - car.transform.position).magnitude < 45f).Select(c => $"[CITY]    рядом {c.name} {c.transform.position - car.transform.position}: {c.Describe()}")));
                    }
                    if (car.Loose && !loose[i]) { crashes++; Debug.Log($"[CITY] авария без игрока: {car.name} {car.transform.position}: {car.Describe()}"); }
                    loose[i] = car.Loose;
                    bump = Mathf.Max(bump, Mathf.Abs(car.transform.position.y));
                    if (!car.Loose) lean = Mathf.Max(lean, Vector3.Angle(car.transform.up, Vector3.up));
                }
            }
            Time.timeScale = 1f;
            Debug.Log($"[CITY] средняя скорость {sum / samples * 3.6f:0} км/ч, дольше всех стоял {worst:0} с, выше всех поднялся {bump:0.00} м");
            Check("сами не врезаются", crashes == 0f, crashes);
            Check("машины потока стоят ровно", lean < 0.6f, lean);
            Check("никто не застрял", worst < 60f, worst);
            Check("поток едет", sum / samples > 4.5f, sum / samples);
            yield return ViewShot(ui, "f1_traffic", session.city.Node(1, 5) + new Vector3(-30f, 7f, -10f), session.city.Node(1, 5) + new Vector3(5f, 0f, 0f));

            // Встаём перед машиной: она должна остановиться.
            TrafficCar near = traffic.cars.Where(c => c.gameObject.activeSelf && !c.Loose && c.Speed > 8f)
                .OrderBy(c => (c.transform.position - session.car.transform.position).sqrMagnitude).First();
            session.car.Place(near.transform.position + near.transform.forward * 38f + Vector3.up * 0.1f, near.transform.rotation);
            for (float time = 0f; time < 9f; time += Time.deltaTime) yield return null;
            Check("перед игроком останавливаются", !near.Loose && near.Speed < 1f, Vector3.Distance(near.transform.position, session.car.transform.position));
            session.chaseCamera.Snap();
            yield return ViewShot(ui, "f2_stopped", session.car.transform.TransformPoint(new Vector3(-6f, 2.2f, 5f)), near.transform.position);

            // Таран: чужая машина отлетает, а не стоит столбом.
            session.dayTime.Choose(1);
            float run = 24f; // после поворота позади может оказаться дом
            while (run > 10f && Physics.CheckSphere(near.transform.position - near.transform.forward * run + Vector3.up * 2f, 1.4f, 1)) run -= 2f;
            Vector3 back = near.transform.position - near.transform.forward * run;
            foreach (TrafficCar other in traffic.cars) // на пути тарана не должно быть других
                if (other != near && Vector3.Distance(other.transform.position, near.transform.position) < 34f) other.gameObject.SetActive(false);
            session.car.brake = 0f;
            session.car.PlaceRolling(back + Vector3.up * 0.1f, near.transform.rotation, 22f);
            Debug.Log($"[CITY] таран: {near.name} {near.transform.position}, старт {back}, игрок {session.car.transform.position}");
            float before = near.transform.position.x + near.transform.position.z;
            yield return new WaitForSeconds(1.25f);
            session.chaseCamera.Snap();
            yield return Shot(ui, "f3_crash");
            bool hit = near.Loose;
            yield return new WaitForSeconds(2f);
            Check("сбитая машина отлетела", hit && Mathf.Abs(near.transform.position.x + near.transform.position.z - before) > 1.5f, near.transform.position.x + near.transform.position.z - before);
            Check("сбитая стоит на колёсах", near.transform.up.y > 0.8f && Mathf.Abs(near.transform.position.y) < 0.4f, near.transform.position.y);
            // Игрок отъехал: через несколько секунд сбитая машина сама возвращается на полосу и едет дальше.
            session.car.Place(session.car.transform.position - near.transform.forward * 30f, session.car.transform.rotation);
            session.car.brake = 1f;
            Vector3 left = near.transform.position;
            // Красный горит 19 секунд: ждём дольше целого цикла.
            for (float time = 0f; time < 45f && (near.Loose || Vector3.Distance(near.transform.position, left) < 3.5f); time += Time.deltaTime) yield return null;
            Debug.Log($"[CITY] после тарана: сбита {near.Loose}, {near.Describe()}");
            Check("сбитая машина поехала дальше", !near.Loose && Vector3.Distance(near.transform.position, left) > 3f, Vector3.Distance(near.transform.position, left));
            GameOptions.Set(amount, 0);
            yield return new WaitForSeconds(0.3f);
            Check("поток выключается", traffic.cars.All(c => !c.gameObject.activeSelf), 0f);
            GameOptions.Set(amount, 2);
        }

        private IEnumerator CityRace(RenderTexture ui)
        {
            RaceControl race = session.race;
            race.Place.Value = 1;
            race.RivalCount.Value = 4;
            race.Laps.Value = 1;
            session.race.Level.Value = 1;
            race.StartCircuit();
            Substitute(0.88f, race.Circuit.racers.Where(r => !r.IsPlayer).Select(r => r.car).ToArray());
            race.Circuit.Tick += tick => { if (tick == 0) stand.Go = true; };
            yield return new WaitForSeconds(1.5f);
            Check("потока в гонке нет", session.city.traffic.cars.All(c => !c.gameObject.activeSelf) && session.city.barriers.activeSelf, 0f);
            yield return Shot(ui, "g1_grid");
            yield return new WaitForSeconds(9f);
            yield return Shot(ui, "g2_first_corner");
            yield return new WaitForSeconds(7f);
            session.dayTime.Choose(2);
            yield return new WaitForSeconds(0.4f);
            yield return Shot(ui, "g3_night");
            Time.timeScale = 3f;
            float limit = Time.time + 330f, nextNote = 0f;
            while (race.Circuit.State != CircuitRace.Phase.Finished && Time.time < limit)
            {
                yield return null;
                if (Time.time < nextNote) continue;
                nextNote = Time.time + 1f;
                foreach (CircuitRace.Racer racer in race.Circuit.racers)
                    if (racer.car.ForwardSpeed < 4f || CircuitRace.OffRoad(racer.car)) Note(racer);
            }
            Time.timeScale = 1f;
            foreach (CircuitRace.Racer racer in race.Circuit.racers)
                Debug.Log($"[RACE]   {racer.place}. {racer.name} {racer.finishTime:0.0}{(racer.estimated ? "~" : "")} лучший {racer.laps.BestLap:0.00}, возвратов {racer.car.GetComponent<RivalDriver>().Returns}");
            Check("гонка в городе закончилась", race.Circuit.State == CircuitRace.Phase.Finished, race.Circuit.Player.finishTime);
            Check("за гонку не больше одного возврата на трассу", race.Circuit.racers.Sum(r => r.car.GetComponent<RivalDriver>().Returns) <= 1, race.Circuit.racers.Sum(r => r.car.GetComponent<RivalDriver>().Returns));   // после столкновения разворот возможен и в жизни
            yield return Shot(ui, "g4_results");

            race.StartTrial();
            Substitute(0.9f, new Vehicle[0]);
            stand.Go = true;
            Time.timeScale = 4f;
            limit = Time.time + 200f;
            while (race.Trial.laps.Lap < 2 && Time.time < limit) yield return null;
            Time.timeScale = 1f;
            Check("круг на время в городе засчитан", race.Trial.Record != null && TrackRecords.Load(race.RecordName) != null, race.Trial.laps.LastLap);
            race.Stop();
            Check("ограждения убраны", !session.city.barriers.activeSelf, 0f);
            race.Place.Value = 0;
        }
    }
}
