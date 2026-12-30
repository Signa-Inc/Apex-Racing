using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Проверка повтора и фоторежима.
    public partial class DemoRun
    {
        private IEnumerator ReplayTest(RenderTexture ui)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            Replay replay = session.replay;
            RaceControl race = session.race;
            VisualElement root = document.rootVisualElement;

            // Гонка на трассе: едем 25 секунд, потом смотрим.
            race.RivalCount.Value = 4;
            race.StartCircuit();
            Substitute(0.9f, race.rivals);
            race.Circuit.Tick += tick => { if (tick == 0) stand.Go = true; };
            Vehicle car = session.car;
            // На прямой ставим конус прямо перед машиной: в повторе он должен стоять, а потом отлететь.
            yield return new WaitForSeconds(12f);
            LooseProp cone = System.Array.Find(FindObjectsByType<LooseProp>(FindObjectsSortMode.InstanceID), p => p.Standing && p.name.Contains("Cone"));
            Vector3 stood = Vector3.zero;
            stood = car.transform.position + car.Body.linearVelocity * 0.7f;
            float put = Time.time;
            cone.MoveTo(stood);
            Physics.SyncTransforms();
            // Сбить его может и соперник, поэтому запоминаем, когда конус тронулся на самом деле.
            float hit = 0f, watching = Time.time;
            while (Time.time - watching < 18f)
            {
                yield return null;
                if (hit == 0f && Vector3.Distance(cone.transform.position, stood) > 0.3f) hit = Time.time;
            }
            Vector3 thrown = cone.transform.position;
            // Конус может ещё катиться: тогда за время проверки он честно уедет дальше.
            float rolling = cone.GetComponent<Rigidbody>().linearVelocity.magnitude;
            put = Time.time - put;
            hit = Time.time - hit;
            Vector3 place = car.transform.position, velocity = car.Body.linearVelocity;
            float rpm = car.Powertrain.Rpm, clock = race.Circuit.Player.laps.LapTime;
            Press(Key.O);
            yield return null;
            yield return null;
            Press();
            Check("O: повтор открыт", replay.IsOpen && replay.Playing, replay.Length);
            Check("запись длиной с гонку", replay.Length > 28f && replay.Length < 36f, replay.Length);
            float highest = 0f, fastest = 0f;
            Vector3 before = car.transform.position;
            string[] cameras = { "cine", "chase", "orbit", "wheel", "hood", "cockpit", "mouse" };
            for (int i = 0; i < cameras.Length; i++)
            {
                replay.Shots.Choose(i);
                replay.Seek(10f + i * 2.6f);
                before = car.transform.position;
                for (float t = 0f; t < 1.2f; t += Time.deltaTime)
                {
                    yield return null;
                    highest = Mathf.Max(highest, Mathf.Abs(car.transform.position.y - 0.05f));
                    if (t > 0.1f) fastest = Mathf.Max(fastest, (car.transform.position - before).magnitude / Mathf.Max(0.001f, Time.deltaTime));
                    before = car.transform.position;
                }
                yield return Shot(ui, "r1_" + cameras[i]);
            }
            Check("машина в повторе едет плавно", fastest < 90f && highest < 0.3f, fastest * 3.6f);
            float knocked = replay.Length - put;
            replay.Play(false);
            replay.Seek(Mathf.Max(knocked + 0.05f, replay.Length - hit - 0.12f));
            yield return null;
            float standing = Vector3.Distance(cone.transform.position, stood);
            Debug.Log($"[KEYS] конус: стоял {stood}, показан {cone.transform.position}, машина {car.transform.position}, время {replay.At:0.00} из {replay.Length:0.00}");
            replay.Seek(knocked + 3f);
            yield return null;
            Check("конус в повторе стоит, а потом отлетает", standing < 0.5f && Vector3.Distance(cone.transform.position, stood) > 1f, Vector3.Distance(cone.transform.position, stood));
            replay.Play(true);
            // «Кино»: несколько планов подряд, машина всегда должна быть видна.
            replay.Shots.Choose(0);
            replay.Seek(6f);
            int hidden = 0, all = 0;
            for (float t = 0f, next = 2f; t < 20f; t += Time.deltaTime)
            {
                yield return null;
                Vector3 seen = view.WorldToViewportPoint(car.transform.position + Vector3.up * 0.5f);
                all++;
                if (seen.z < 0f || seen.x < 0.05f || seen.x > 0.95f || seen.y < 0.05f || seen.y > 0.95f || Physics.Linecast(view.transform.position, car.transform.position + Vector3.up * 0.6f, 1)) hidden++;
                if (t < next || t > 16f) continue;
                next += 5f;
                yield return Shot(ui, "r2_cine" + (int)next);
            }
            Check("«Кино» теряет машину, % времени", hidden < all * 0.06f, hidden * 100f / all);
            Press(Key.V);
            yield return null;
            yield return null;
            Press();
            yield return new WaitForSeconds(0.6f);
            Check("V: другая машина", replay.Watched != session.car, 0f);
            yield return Shot(ui, "r3_rival");
            UseScreen(1080, 1920, ui);
            ui = document.panelSettings.targetTexture;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "r4_portrait");
            ui = UseScreen(1600, 900, ui);
            yield return null;

            replay.NextCar(-1);
            replay.Shots.Choose(0);
            replay.Seek(14f);
            yield return new WaitForSeconds(0.8f);
            Press(Key.P);
            yield return null;
            yield return null;
            Press();
            Check("P: фоторежим из повтора", session.photo.IsOpen && Time.timeScale == 0f, 0f);
            yield return PhotoShots(ui, root);
            Press(Key.Escape);
            yield return null;
            yield return null;
            Press();
            yield return null;
            Check("Esc: назад в повтор", replay.IsOpen && !session.photo.IsOpen, 0f);
            Press(Key.Escape);
            yield return null;
            Vector3 after = car.transform.position;
            yield return null;
            Press();
            Check("Esc: снова едем с того же места", !replay.IsOpen && Time.timeScale == 1f && Vector3.Distance(after, place) < 3f, Vector3.Distance(after, place));
            Check("скорость и обороты вернулись", (car.Body.linearVelocity - velocity).magnitude < 4f && Mathf.Abs(car.Powertrain.Rpm - rpm) < 900f, car.SpeedKmh);
            float lived = race.Circuit.Player.laps.LapTime - clock;      // часы гонки в повторе стоят
            float rolled = Vector3.Distance(cone.transform.position, thrown), allowed = 0.3f + rolling * lived * 1.5f;
            Debug.Log($"[KEYS] конус до повтора катился {rolling:0.00} м/с, прошло {lived:0.00} с, сдвинулся на {rolled:0.00} м при допуске {allowed:0.00}");
            Check("конус там же, где был", rolled < allowed, rolled);
            yield return new WaitForSeconds(1.5f);
            Check("часы гонки пошли дальше", race.Circuit.Player.laps.LapTime - clock > 1f && race.Circuit.Player.laps.LapTime - clock < 3f, race.Circuit.Player.laps.LapTime - clock);
            Check("машина едет сама", car.GroundedWheels == 4 && car.SpeedKmh > 30f && Vector3.Distance(car.transform.position, after) > 10f, car.SpeedKmh);

            // Город: поток тоже записан.
            race.Stop();
            Destroy(stand);
            session.GoTo(Area.City);
            session.driver.enabled = false;
            car.throttle = 0.4f;
            yield return new WaitForSeconds(7f);
            car.throttle = 0f;
            car.brake = 1f;
            yield return new WaitForSeconds(2f);
            TrafficCar other = System.Array.Find(session.city.traffic.cars, c => c.gameObject.activeSelf && c.Speed > 4f);
            Vector3 otherPlace = other.transform.position;
            replay.Open();
            yield return new WaitForSeconds(3f);
            yield return Shot(ui, "r5_city");
            Check("поток в повторе сдвинулся", Vector3.Distance(other.transform.position, otherPlace) > 3f, Vector3.Distance(other.transform.position, otherPlace));
            replay.Close();
            yield return null;
            Check("поток вернулся на место", Vector3.Distance(other.transform.position, otherPlace) < 1.5f, Vector3.Distance(other.transform.position, otherPlace));
            yield return new WaitForSeconds(2f);
            Check("поток едет дальше", Vector3.Distance(other.transform.position, otherPlace) > 1f || other.Speed < 1f, other.Speed);

            session.dayTime.Choose(2);
            yield return new WaitForSeconds(0.5f);
            Press(Key.P);
            yield return null;
            yield return null;
            Press();
            Check("P: фоторежим на ходу", session.photo.IsOpen, 0f);
            yield return Hold(0.5f, Key.D);
            yield return Shot(ui, "r8_photo_night");
            Press(Key.Escape);
            yield return null;
            yield return null;
            Press();
            Check("из фоторежима вышли за руль", !session.photo.IsOpen && Time.timeScale == 1f && !session.chaseCamera.Free, 0f);

            session.hud.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "r9_pause");
            session.OpenMenu();
            session.OpenCredits();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "r10_credits");
            ui = UseScreen(1080, 1920, ui);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(ui, "r11_credits_portrait");
        }

        private IEnumerator PhotoShots(RenderTexture ui, VisualElement root)
        {
            PhotoMode photo = session.photo;
            VisualElement panel = root.Q("photo");
            var sliders = panel.Query<Slider>().ToList();
            Vector3 from = view.transform.position;
            yield return Hold(0.4f, Key.W);
            Check("W: камера летит", Vector3.Distance(from, view.transform.position) > 0.5f, Vector3.Distance(from, view.transform.position));
            Transform car = session.car.transform;
            view.transform.SetPositionAndRotation(car.TransformPoint(new Vector3(2.6f, 0.75f, 4.6f)), Quaternion.identity);
            photo.LookAt(car.position + Vector3.up * 0.5f);
            sliders[0].value = 50f;
            yield return Shot(ui, "r6_photo_plain");
            sliders[2].value = 0.8f;
            yield return Shot(ui, "r6_photo_blur");
            photo.Shoot();
            Check("снимок сохранён", photo.LastFile != null && File.Exists(photo.LastFile) && new FileInfo(photo.LastFile).Length > 300000, 0f);
            if (photo.LastFile != null) File.Copy(photo.LastFile, Path.Combine(captureFolder, "r7_saved.png"), true);
            photo.UseFilterForTest(4);
            sliders[1].value = 12f;
            yield return Shot(ui, "r6_photo_bw");
        }
    }
}
