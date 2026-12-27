using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace ApexRacing
{
    // Заезд для экрана загрузки: 1920×1080, три телевизионных плана, без интерфейса.
    //   loadfilm имя соперник [late=0.1]
    // Пишет <имя>.mp4 и <имя>.txt — метры лидера на каждом кадре. Оба кладутся в StreamingAssets/Loading
    // под именами drag.mp4 и drag.txt, их проигрывает запускающий файл (Tools/Launcher).
    public partial class DemoRun
    {
        private IEnumerator LoadFilm(string[] words)
        {
            const int wide = 1920, tall = 1080;
            const float nose = 2.3f;
            RaceControl race = session.race;
            string slow = Array.Find(words, w => w.StartsWith("late="));
            float late = slow == null ? 0f : float.Parse(slow.Substring(5), CultureInfo.InvariantCulture);
            DragStunt.Forced[0] = DragStunt.Forced[1] = DragStunt.Kind.None;
            race.ForcedRival = CarLibrary.Find(words[2]);
            race.DragLength.Value = 0;
            race.StartDrag();

            string path = Path.Combine(captureFolder, words[1]);
            var info = new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {wide}x{tall} -r {FilmRate} -i - -vf vflip -c:v libx264 -preset slow -crf 23 -g 30 -pix_fmt yuv420p -movflags +faststart \"{path}.mp4\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
            Process film = Process.Start(info);
            var world = new RenderTexture(wide, tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var request = new RenderPipeline.StandardRequest { destination = world };
            var bytes = new byte[wide * tall * 4];
            var meters = new StringBuilder();
            float length = DragRace.Lengths[0], after = 0f;
            Time.captureFramerate = FilmRate;
            view.aspect = (float)wide / tall;

            for (int frame = 0; frame < FilmRate * 60 && after < 1.2f; frame++)
            {
                DragRace drag = race.Drag;
                if (drag.Player.Finished || drag.Player.Crashed) Press();
                else if (drag.Clock <= -0.12f + late) Press(Key.W, Key.Space);
                else if (session.car.ForwardSpeed > 14f) Press(Key.W, Controls.Find(Act.Nitro).Key);
                else Press(Key.W);
                yield return null;
                if (drag.Clock < -0.4f) continue;

                Vector3 start = race.startLine, forward = session.dragway.Direction(0), right = Vector3.Cross(Vector3.up, forward);
                Vector3 me = drag.Player.car.transform.position - start, him = drag.Rival.car.transform.position - start;
                float mine = Vector3.Dot(me, forward), his = Vector3.Dot(him, forward);
                float lead = Mathf.Max(mine, his) + nose, middle = (mine + his) * 0.5f;
                float lane = (Vector3.Dot(me, right) + Vector3.Dot(him, right)) * 0.5f;
                float side = Mathf.Sign(Vector3.Dot(me - him, right));     // камера со стороны игрока
                if (lead >= length) after += 1f / FilmRate;

                // Все камеры — внутри отбойников (они в 10 м от середины), иначе кадр закрывают стенки и трибуны.
                Vector3 centre = start + right * lane, eye, look;
                float lens;
                if (lead < 14f)                       // старт: низко сзади, впереди вся полоса
                {
                    eye = centre - forward * 9.5f + right * (side * 1.6f) + Vector3.up * 1.25f;
                    look = centre + forward * 12f + Vector3.up * 0.7f;
                    lens = 42f;
                }
                else if (lead < 190f)                 // разгон: камера мчится впереди и смотрит на обе машины
                {
                    float ahead = 12f + Mathf.Abs(mine - his) * 0.6f;
                    eye = centre + forward * (Mathf.Max(mine, his) + ahead) + right * (side * 5.5f) + Vector3.up * 1.15f;
                    look = centre + forward * (middle + 0.5f) + Vector3.up * 0.6f;
                    lens = 34f;
                }
                else if (lead < length - 55f)         // середина: сверху сзади, впереди растёт финишная арка
                {
                    eye = centre + forward * (Mathf.Min(mine, his) - 15f) + right * (side * 3.5f) + Vector3.up * 3.8f;
                    look = centre + forward * (middle + 14f) + Vector3.up * 0.4f;
                    lens = 40f;
                }
                else                                  // финиш: камера за чертой встречает обе машины
                {
                    eye = centre + forward * (length + 24f) + right * (side * 8.8f) + Vector3.up * 1.7f;
                    look = centre + forward * (length - 8f) + Vector3.up * 0.8f;
                    lens = 27f;
                }
                session.chaseCamera.Free = true;
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                view.fieldOfView = lens;

                RenderPipeline.SubmitRenderRequest(view, request);
                Color32[] picture = Read(world);
                for (int i = 0, at = 0; i < picture.Length; i++, at += 4)
                {
                    bytes[at] = picture[i].r;
                    bytes[at + 1] = picture[i].g;
                    bytes[at + 2] = picture[i].b;
                    bytes[at + 3] = 255;
                }
                film.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                meters.Append(Mathf.Clamp(lead, 0f, length).ToString("0.0", CultureInfo.InvariantCulture)).Append('\n');
            }
            Time.captureFramerate = 0;
            session.chaseCamera.Free = false;
            film.StandardInput.Close();
            film.WaitForExit(60000);
            File.WriteAllText(path + ".txt", meters.ToString());
            Destroy(world);
            DragRace.Runner you = race.Drag.Player, foe = race.Drag.Rival;
            Debug.Log($"[RACE] заезд для загрузки {words[1]}: ты {you.reaction:0.000} + {you.splits[4]:0.00}, соперник {foe.reaction:0.000} + {foe.splits[4]:0.00}");
            DragStunt.Forced[0] = DragStunt.Forced[1] = null;
            race.ForcedRival = null;
            Press();
        }
    }
}
