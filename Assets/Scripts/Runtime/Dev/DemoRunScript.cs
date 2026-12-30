using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Сценарий из текстового файла: можно проиграть любые действия игрока, не меняя код.
    //   -script <файл> <папка для кадров>
    // Команды, по одной в строке: menu | hold 2.5 W A | press Escape | wait 1 | shot имя | click Текст кнопки |
    //   slide имяИлиНомер 0.7 | screen 1080 1920 | wheel -3 | look 200 0 (провести мышью по экрану) | speed 4 | buttons | say текст
    public partial class DemoRun
    {
        private IEnumerator PlayScript(string file)
        {
            Directory.CreateDirectory(captureFolder);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            GameOptions.SetLevel(3);
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
            RenderTexture ui = UseScreen(1600, 900, null);
            VisualElement root = document.rootVisualElement;
            yield return new WaitForSeconds(0.5f);
            foreach (string raw in File.ReadAllLines(file))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string rest = line.Substring(words[0].Length).Trim();
                float Number(int i) => float.Parse(words[i], CultureInfo.InvariantCulture);
                string trouble = "";
                switch (words[0])
                {
                    case "menu": session.OpenMenu(); yield return null; break;
                    case "wait": yield return new WaitForSecondsRealtime(Number(1)); break;
                    case "hold": yield return Hold(Number(1), Array.ConvertAll(words[2..], w => Enum.Parse<Key>(w, true))); break;
                    case "down": InputSystem.QueueStateEvent(keyboard, new KeyboardState(Array.ConvertAll(words[1..], w => Enum.Parse<Key>(w, true)))); yield return new WaitForSecondsRealtime(0.4f); break;      // держать, пока не придёт следующая клавиша
                    case "press": yield return Hold(0.08f, Array.ConvertAll(words[1..], w => Enum.Parse<Key>(w, true))); break;
                    case "speed": Time.timeScale = Number(1); break;
                    case "say": break;
                    case "day": session.dayTime.Choose((int)Number(1), false); break;
                    case "go": session.GoTo(Enum.Parse<Area>(words[1], true)); yield return new WaitForSecondsRealtime(0.6f); break;
                    case "road":            // road Rally точка скорость_м_с — поставить на дорогу этой карты
                    {
                        TrackPath road = words[1] == "Drift" ? session.driftCourse.Path : System.Linq.Enumerable.First(session.courses, c => c.id == (words[1] == "Ground" ? "track" : words[1].ToLowerInvariant())).path;
                        int at = (int)Number(2);
                        session.car.PlaceRolling(road.Point(at) + Vector3.up * 0.1f, Quaternion.LookRotation(road.Direction(at)), Number(3));
                        session.AfterPlacing();
                        break;
                    }
                    case "line":            // line cityring 40 — за столько метров до линии финиша, с оградами заезда; line drag 60
                    {
                        if (words[1] == "drag")
                        {
                            GameObject finish = session.race.dragFinishes[session.race.DragLength.Value];
                            finish.SetActive(true);
                            Vector3 end = finish.transform.Find("Top").position;
                            session.car.PlaceRolling(new Vector3(end.x + 2f, session.race.startLine.y + 0.15f, end.z - Number(2)), Quaternion.identity, 0f);
                        }
                        else
                        {
                            Course course = System.Linq.Enumerable.First(session.courses, c => c.id == words[1]);
                            if (course.barriers != null) course.barriers.SetActive(true);
                            int at = course.path.NearestIndex(course.startLine) - Mathf.RoundToInt(Number(2) / course.path.spacing);
                            session.car.PlaceRolling(course.path.Point(at) + Vector3.up * 0.1f, Quaternion.LookRotation(course.path.Direction(at)), 0f);
                        }
                        session.AfterPlacing();
                        break;
                    }
                    case "smash":           // smash Bollard скорость — разогнаться прямо в ближайший такой предмет
                    {
                        // Берём ближайший, к которому есть чистый подъезд: иначе машина упрётся в стену, а не в него.
                        LooseProp target = null;
                        Vector3 way = Vector3.forward, from = Vector3.zero;
                        var props = new List<LooseProp>(UnityEngine.Object.FindObjectsByType<LooseProp>(FindObjectsSortMode.None));
                        props.RemoveAll(p => !p.name.Contains(words[1]));
                        Vector3 here = session.car.transform.position;
                        props.Sort((a, b) => (a.transform.position - here).sqrMagnitude.CompareTo((b.transform.position - here).sqrMagnitude));
                        LooseProp.PutAllBack();
                        session.car.PlaceRolling(here + Vector3.up * 300f, Quaternion.identity, 0f);
                        Physics.SyncTransforms();
                        foreach (LooseProp prop in props)
                        {
                            Bounds bounds = prop.Shapes[0].bounds;
                            for (int turn = 0; turn < 12 && target == null; turn++)
                            {
                                way = Quaternion.Euler(0f, turn * 30f, 0f) * Vector3.forward;
                                Vector3 stand = new Vector3(bounds.center.x, prop.transform.position.y, bounds.center.z);
                                from = stand - way * 9f;
                                if (!Physics.Raycast(from + Vector3.up * 6f, Vector3.down, out RaycastHit below, 12f, ~GameOptions.PropMask) || Mathf.Abs(below.point.y - stand.y) > 0.7f) continue;
                                from.y = below.point.y;
                                Vector3 lift = Vector3.up * 1.15f;
                                if (Physics.CheckBox(from + lift, new Vector3(1.1f, 0.5f, 2.6f), Quaternion.LookRotation(way))) continue;
                                if (Physics.BoxCast(from + lift, new Vector3(1.1f, 0.4f, 0.1f), way, out RaycastHit hit, Quaternion.LookRotation(way), 16f, ~GameOptions.PropMask)) continue;
                                if (Physics.BoxCast(from + lift - Vector3.up * 0.5f, new Vector3(1f, 0.25f, 0.1f), way, out hit, Quaternion.LookRotation(way), 16f, GameOptions.PropMask) && hit.collider.GetComponentInParent<LooseProp>() != prop) continue;
                                target = prop;
                            }
                            if (target != null) break;
                        }
                        if (target == null) { trouble = " НЕТ предмета с чистым подъездом"; break; }
                        session.car.PlaceRolling(from + Vector3.up * 0.1f, Quaternion.LookRotation(way), Number(2));
                        session.AfterPlacing();
                        yield return new WaitForSeconds(9f / Number(2) + 0.12f);
                        yield return Shot(ui, "smash_" + words[1]);
                        yield return new WaitForSeconds(0.5f);
                        if (target.Standing) trouble = " НЕТ, устоял";
                        Debug.Log($"[SMASH] {words[1]} {target.matter} {target.mass} кг: {(target.Standing ? "стоит" : "сбит")}, было {Number(2) * 3.6f:0} км/ч, стало {session.car.SpeedKmh:0}, всего упало {LooseProp.Fallen}, отлетел на {Vector3.Distance(target.transform.position, from + way * 9f):0.0} м");
                        break;
                    }
                    case "put":             // put x z угол скорость [высота]
                        session.car.PlaceRolling(new Vector3(Number(1), words.Length > 5 ? Number(5) : 0.15f, Number(2)), Quaternion.Euler(0f, Number(3), 0f), Number(4));
                        session.AfterPlacing();
                        break;
                    case "view":            // view имя откуда_x y z куда_x y z — снимок с любого места
                        yield return ViewShot(ui, words[1], new Vector3(Number(2), Number(3), Number(4)), new Vector3(Number(5), Number(6), Number(7)));
                        break;
                    case "ahead":           // ahead 6 — поставить белую машину впереди на столько метров
                    {
                        TrafficCar white = System.Linq.Enumerable.First(session.city.traffic.cars, c => c.gameObject.activeSelf && System.Array.Exists(c.GetComponentsInChildren<Renderer>(), r => System.Array.Exists(r.sharedMaterials, m => m.name.StartsWith("Traffic") && m.color.r > 0.7f && m.color.b > 0.7f)));
                        white.enabled = false;
                        white.Body.isKinematic = true;
                        Transform me = session.car.transform;
                        white.transform.SetPositionAndRotation(me.position + me.forward * (Number(1) + 4.5f), me.rotation);
                        break;
                    }
                    case "trial":           // trial City — заезд на время на этой карте
                        session.GoTo(Enum.Parse<Area>(words[1], true));
                        yield return new WaitForSecondsRealtime(0.6f);
                        session.race.StartTrial();
                        break;
                    case "pilot":           // pilot 0.9 — за руль садится компьютер
                        Substitute(Number(1), new Vehicle[0]);
                        stand.Go = true;
                        yield return new WaitForSeconds(2f);
                        Debug.Log($"[SCRIPT] за рулём компьютер {stand.isActiveAndEnabled} {stand.Go}: газ {session.car.throttle:0.0}, тормоз {session.car.brake:0.0}, ручник {session.car.handbrake:0.0}, план {stand.Planned:0}, можно {stand.Allowed:0}, предел {stand.Cap:0}, launch {session.car.Assists.launchControl}, ускорение игры {Time.timeScale}, {session.car.Body.isKinematic} {session.car.Body.constraints}");
                        break;
                    case "timing":          // timing drag | circuit | drift — сколько мс занимает старт заезда
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        if (words[1] == "drag") session.race.StartDrag(); else if (words[1] == "drift") session.race.StartDrift(); else session.race.StartCircuit();
                        Debug.Log($"[SCRIPT] старт {words[1]}: {watch.ElapsedMilliseconds} мс");
                        break;
                    }
                    case "lap":             // lap 2 80 — ждать, пока начнётся круг 2 и машина проедет по нему 80 м
                        for (float said = Time.realtimeSinceStartup; session.race.Trial.laps.Lap < Number(1) || session.race.Trial.laps.Lap == Number(1) && session.race.Trial.laps.InLap < Number(2);)
                        {
                            yield return null;
                            if (Time.realtimeSinceStartup < said + 15f) continue;
                            said = Time.realtimeSinceStartup;
                            Debug.Log($"[SCRIPT] едем: круг {session.race.Trial.laps.Lap}, {session.race.Trial.laps.InLap:0} м, {session.car.SpeedKmh:0} км/ч, {session.car.transform.position:0}");
                        }
                        Debug.Log($"[SCRIPT] рекорд {session.race.Trial.Record?.time:0.00}, призрак {(session.race.ghost.gameObject.activeSelf ? $"виден в {Vector3.Distance(session.race.ghost.transform.position, session.car.transform.position):0} м" : "скрыт")}, отставание {session.race.Trial.Difference:0.00}");
                        break;
                    case "jitter":          // jitter 4 — по столько секунд на каждую камеру повтора: прыжки камеры больше 3 м за кадр
                        for (int view = 0; view < ReplayCamera.Names.Length; view++)
                        {
                            session.replay.Shots.Choose(view);
                            session.replay.Seek(words.Length > 2 ? Number(2) : 0f);
                            session.replay.Play(true);
                            Transform eye = session.chaseCamera.transform;
                            yield return null;
                            yield return null;
                            Vector3 held = eye.position - session.replay.Watched.transform.position, was = eye.position;
                            int jumps = 0, frames = 0;
                            float worst = 0f, fast = 0f;
                            for (float until = Time.realtimeSinceStartup + Number(1); Time.realtimeSinceStartup < until;)
                            {
                                yield return null;
                                frames++;
                                Vector3 near = eye.position - session.replay.Watched.transform.position;
                                float moved = view == 0 ? Vector3.Distance(eye.position, was) : Vector3.Distance(near, held);
                                if (moved > 3f) jumps++; else worst = Mathf.Max(worst, moved);
                                fast = Mathf.Max(fast, session.replay.Watched.Body.linearVelocity.magnitude * 3.6f);
                                held = near;
                                was = eye.position;
                            }
                            Debug.Log($"[JITTER] {ReplayCamera.Names[view]}: кадров {frames}, прыжков {jumps}, наибольший сдвиг за кадр {worst:0.00} м, скорость до {fast:0} км/ч");
                        }
                        break;
                    case "car": session.ChooseCar(CarLibrary.Find(words[1])); yield return new WaitForSecondsRealtime(0.5f); break;      // car chiron
                    case "dragfilm": yield return DragFilm(words); break;
                    case "promo": yield return Promo(words); break;      // promo preview | film | film4k | drift
                    case "length": session.race.DragLength.Value = (int)Number(1); break;
                    case "level": session.race.Level.Value = (int)Number(1); break;
                    case "jump": session.race.JumpChance = Number(1); break;                            // jump 1 — соперник сорвёт старт
                    case "foul":            // ждать, пока кто-нибудь не сорвёт старт
                        while (session.race.Drag != null && !session.race.Drag.Jumped) yield return null;
                        break;
                    case "green":           // green 0.1 — ждать, пока часы прямой покажут столько секунд после зелёного
                        while (session.race.Drag != null && session.race.Drag.Clock < Number(1)) yield return null;
                        break;
                    case "orbit":           // orbit имя кадров радиус высота: кадры вокруг машины без интерфейса
                    {
                        var frame = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                        var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                        var ask = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = frame };
                        var walls = UnityEngine.Object.FindFirstObjectByType<GarageRoom>();
                        session.OpenMenu();                     // гараж: ровный свет и пустой фон
                        yield return new WaitForSecondsRealtime(1f);
                        GameOptions.HoldBlur(true);
                        session.chaseCamera.Free = true;
                        int total = (int)Number(2);
                        for (int i = -10; i < total; i++)       // первые кадры только прогревают свет и размытие
                        {
                            float turn = Mathf.Max(0, i) * 360f / total + 35f;
                            Transform body = session.car.transform;
                            Vector3 aim = body.position + Vector3.up * 0.55f;
                            Vector3 eye = body.position + Quaternion.Euler(0f, body.eulerAngles.y + turn, 0f) * new Vector3(0f, Number(4), Number(3));
                            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                            view.fieldOfView = 34f;
                            view.aspect = 16f / 9f;
                            view.ResetProjectionMatrix();
                            if (walls != null) walls.HideNearWalls();
                            yield return null;
                            for (int pass = 0; pass < 3; pass++) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(view, ask);
                            if (i < 0) continue;
                            RenderTexture old = RenderTexture.active;
                            RenderTexture.active = frame;
                            picture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                            RenderTexture.active = old;
                            System.IO.File.WriteAllBytes(System.IO.Path.Combine(captureFolder, $"{words[1]}_{i:000}.png"), picture.EncodeToPNG());
                        }
                        GameOptions.HoldBlur(false);
                        session.chaseCamera.Free = false;
                        Destroy(picture);
                        Destroy(frame);
                        break;
                    }
                    case "shot": yield return Shot(ui, words[1]); break;
                    case "screen": ui = UseScreen((int)Number(1), (int)Number(2), ui, words.Length < 4); yield return new WaitForSecondsRealtime(0.2f); break;
                    case "click":
                        Button button = root.Query<Button>().Where(b => b.text == rest && Seen(b)).First();
                        // Самый долгий кадр вместе с самим нажатием: рывок виден только так.
                        float longest = 0f, last = Time.realtimeSinceStartup;
                        bool pressed = button == null;
                        if (button == null) trouble = " НЕТ ТАКОЙ КНОПКИ";
                        else StartCoroutine(Pressing());
                        IEnumerator Pressing() { yield return Click(button); pressed = true; }
                        for (float left = 0.6f; !pressed || left > 0f;)
                        {
                            yield return null;
                            float took = Time.realtimeSinceStartup - last;
                            last += took;
                            longest = Mathf.Max(longest, took);
                            if (pressed) left -= took;
                        }
                        Debug.Log($"[SCRIPT] после «{rest}» самый долгий кадр {longest * 1000f:0} мс");
                        break;
                    case "slide":
                        var sliders = root.Query<Slider>().Where(Seen).ToList();
                        Slider slider = int.TryParse(words[1], out int number) ? sliders[number] : sliders.Find(s => s.name == words[1]);
                        if (slider == null) trouble = " НЕТ ТАКОГО ПОЛЗУНКА";
                        else yield return Drag(slider, Number(2));
                        break;
                    case "wheel":
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(ui.width * 0.5f, ui.height * 0.5f), scroll = new Vector2(0f, Number(1)) });
                        yield return null;
                        break;
                    case "look":
                        Vector2 middle = new Vector2(ui.width * 0.4f, ui.height * 0.5f);
                        yield return MouseTo(middle, false);
                        Vector2 sweep = new Vector2(Number(1), Number(2)) / 10f;
                        for (int i = 0; i <= 10; i++)
                        {
                            // Настоящая мышь присылает и смещение, а не только место.
                            InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = middle + sweep * i, delta = i > 0 ? sweep : Vector2.zero }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, true));
                            yield return null;
                        }
                        Debug.Log($"[SCRIPT] камера смотрит {Mathf.DeltaAngle(session.car.transform.eulerAngles.y, session.chaseCamera.transform.eulerAngles.y):0}° от машины");
                        yield return MouseTo(middle, false);
                        break;
                    case "tip":             // tip 90 — завалить машину набок на столько градусов
                        session.car.Body.rotation = session.car.Body.rotation * Quaternion.Euler(0f, 0f, Number(1));
                        session.car.Body.position += Vector3.up * 1.1f;
                        session.car.Body.linearVelocity = session.car.Body.angularVelocity = Vector3.zero;
                        yield return new WaitForSeconds(2.5f);
                        trouble = $" наклон {Vector3.Angle(session.car.transform.up, Vector3.up):0}°" + (Vector3.Angle(session.car.transform.up, Vector3.up) > 15f ? " НЕТ, лежит" : "");
                        break;
                    case "record": sound.Record(); break;                       // record … save имя — общий звук игры в файл
                    case "save": Debug.Log($"[SOUND] {words[1]}: пик {sound.Save(Path.Combine(captureFolder, words[1] + ".wav")):0.00}"); break;
                    case "option": GameOptions.Set(GameOptions.Find(words[1]), (int)Number(2)); break;
                    case "effect":          // effect Bloom intensity 0.5 — поменять обработку кадра; effect Bloom off — выключить
                        VolumeComponent effect = session.dayTime.volume.profile.components.Find(c => c.GetType().Name == words[1]);
                        if (effect == null) trouble = " НЕТ ТАКОГО ЭФФЕКТА";
                        else if (words.Length == 3) effect.active = words[2] == "on";
                        else if (effect.GetType().GetField(words[2])?.GetValue(effect) is VolumeParameter<float> knob) knob.Override(Number(3));
                        else trouble = " НЕТ ТАКОГО ПАРАМЕТРА";
                        break;
                    case "reflect": RenderSettings.reflectionIntensity = Number(1); break;
                    case "sun": RenderSettings.sun.intensity = Number(1); break;
                    case "paint":
                        foreach (Renderer part in session.car.GetComponentsInChildren<Renderer>())
                            foreach (Material one in part.materials)
                                if (one.HasProperty(words[1])) one.SetFloat(words[1], Number(2));
                        break;
                    case "holes":           // есть ли земля под каждой точкой карты: holes отX доX отZ доZ шаг
                        int holes = 0, solid = 0;
                        for (float x = Number(1); x <= Number(2); x += Number(5))
                            for (float z = Number(3); z <= Number(4); z += Number(5))
                            {
                                if (Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out RaycastHit under, 120f, 1, QueryTriggerInteraction.Ignore) && under.point.y > -3f) { solid++; continue; }
                                if (holes++ < 40) Debug.Log($"[HOLE] {x} {z}: {(under.collider ? under.collider.name + " " + under.point.y : "пусто")}");
                            }
                        Debug.Log($"[SCRIPT] дыр {holes}, земли {solid}");
                        break;
                    case "buttons":
                        Debug.Log("[SCRIPT] кнопки: " + string.Join(" | ", root.Query<Button>().Where(Seen).ToList().ConvertAll(b => b.text))
                                  + "\n[SCRIPT] ползунки: " + string.Join(" | ", root.Query<Slider>().Where(Seen).ToList().ConvertAll(s => $"{s.name}={s.value:0.##}")));
                        break;
                    default: trouble = " НЕЗНАКОМАЯ КОМАНДА"; break;
                }
                yield return null;
                Vehicle car = session.car;
                string race = session.race.Kind.ToString();
                if (session.race.Circuit != null) race += $" {session.race.Circuit.State} место {session.race.Circuit.Player.place} круг {session.race.Circuit.Player.laps.Lap}";
                if (session.race.Drag != null) race += $" часы {session.race.Drag.Clock:0.0} соперник впереди на {Vector3.Dot(session.race.Drag.Rival.car.transform.position - car.transform.position, session.dragway.Direction(0)):0.0} м";
                Debug.Log($"[SCRIPT] {line}{trouble} → {session.Info.id} «{session.DisplayName(session.Setup)}» {session.Place} {car.transform.position:0.0}, {car.SpeedKmh:0} км/ч, передача {car.Powertrain.Gear}, "
                          + $"занос {car.SlipAngle:0}°, заезд {race}, экран: {ScreenName()}, время ×{Time.timeScale:0.##}");
            }
            Application.Quit();
        }

        private string ScreenName() => session.photo.IsOpen ? "фото" : session.replay.IsOpen ? "повтор" : session.garage.IsOpen ? "настройка" : session.menu.IsOpen ? "меню"
            : session.hud.Paused ? "пауза" : session.race.ShowResults ? "итоги" : "езда";

        private static bool Seen(VisualElement element)
        {
            for (VisualElement one = element; one != null; one = one.parent)
                if (one.resolvedStyle.display == DisplayStyle.None || one.resolvedStyle.visibility == Visibility.Hidden) return false;
            return element.worldBound.width > 1f;
        }
    }
}
