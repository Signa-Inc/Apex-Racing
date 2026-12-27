using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace ApexRacing
{
    // Съёмка драга в видео, кадр за кадром: картинка в <имя>.mp4, звук в <имя>.wav.
    //   dragfilm имя дистанция(0–2) трюк_игрока трюк_соперника соперник|any [lift] [side]
    // Трюки: None, Wheelie, Flight, any. lift — отпустить газ, когда нос пошёл вверх. side — камера сбоку вместо игровой.
    public partial class DemoRun
    {
        private const int FilmRate = 60;

        private IEnumerator DragFilm(string[] words)
        {
            RaceControl race = session.race;
            // late=0.3 — нажать газ позже, чтобы снять плотный заезд.
            string slow = Array.Find(words, w => w.StartsWith("late="));
            float late = slow == null ? 0f : float.Parse(slow.Substring(5), System.Globalization.CultureInfo.InvariantCulture);
            bool lift = Array.IndexOf(words, "lift") > 0, side = Array.IndexOf(words, "side") > 0;
            RenderTexture ui = UseScreen(1280, 720, null);
            yield return null;
            DragStunt.Kind? Trick(string word) => word == "any" ? (DragStunt.Kind?)null : Enum.Parse<DragStunt.Kind>(word);
            DragStunt.Forced[0] = Trick(words[3]);
            DragStunt.Forced[1] = Trick(words[4]);
            race.ForcedRival = words[5] == "any" ? null : CarLibrary.Find(words[5]);
            race.DragLength.Value = int.Parse(words[2]);
            race.StartDrag();
            float raised = -1f;
            race.Drag.NoseUp += () => raised = Time.time;

            string path = Path.Combine(captureFolder, words[1]);
            var info = new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s 1280x720 -r {FilmRate} -i - -vf vflip -c:v libx264 -preset veryfast -crf 19 -pix_fmt yuv420p \"{path}.mp4\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
            Process film = Process.Start(info);
            var world = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var request = new RenderPipeline.StandardRequest { destination = world };
            var bytes = new byte[1280 * 720 * 4];
            var samples = new List<float>();
            Time.captureFramerate = FilmRate;
            AudioRenderer.Start();
            view.aspect = 1280f / 720f;
            Vector3 eye = Vector3.zero;
            float after = 0f;
            for (int frame = 0; frame < FilmRate * 60 && after < 2.5f; frame++)
            {
                DragRace drag = race.Drag;
                bool go = drag.Clock > -0.12f + late, gas = !(lift && raised >= 0f && Time.time - raised > 0.3f && Time.time - raised < 1.3f);
                if (drag.Player.Finished || drag.Player.Crashed) Press();
                else if (!go) Press(Key.W, Key.Space);
                else if (!gas) Press();
                else if (session.car.ForwardSpeed > 14f) Press(Key.W, Controls.Find(Act.Nitro).Key);
                else Press(Key.W);
                if (drag.State == DragRace.Phase.Finished) after += 1f / FilmRate;

                yield return null;
                if (side)
                {
                    session.chaseCamera.Free = true;
                    Vector3 car = session.car.transform.position;
                    eye = Vector3.Lerp(car + new Vector3(-8.5f, 1.6f - (car.y - DragwayGround) * 0.5f, 5.5f), eye, eye == Vector3.zero ? 0f : 0.35f);
                    view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(car + Vector3.up * 0.5f - eye));
                }
                else
                {
                    session.chaseCamera.Refresh();
                    if (view.TryGetComponent(out DragCamera follow)) follow.Frame();
                }
                RenderPipeline.SubmitRenderRequest(view, request);
                Color32[] picture = Read(world), overlay = Read(ui);
                for (int i = 0, at = 0; i < picture.Length; i++, at += 4)
                {
                    Color32 top = overlay[i], back = picture[i];
                    int under = 255 - top.a;
                    bytes[at] = (byte)Mathf.Min(255, top.r + back.r * under / 255);
                    bytes[at + 1] = (byte)Mathf.Min(255, top.g + back.g * under / 255);
                    bytes[at + 2] = (byte)Mathf.Min(255, top.b + back.b * under / 255);
                    bytes[at + 3] = 255;
                }
                film.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                int count = AudioRenderer.GetSampleCountForCaptureFrame();
                using var piece = new NativeArray<float>(count * 2, Allocator.Temp);
                if (AudioRenderer.Render(piece)) samples.AddRange(piece.ToArray());
            }
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            session.chaseCamera.Free = false;
            film.StandardInput.Close();
            film.WaitForExit(20000);
            Destroy(world);
            WriteWave(path + ".wav", samples, AudioSettings.outputSampleRate);
            DragRace.Runner me = race.Drag.Player, foe = race.Drag.Rival;
            Debug.Log($"[RACE] фильм {words[1]}: ты {me.reaction:0.000} + {me.splits[4]:0.00}, {foe.name} {foe.reaction:0.000} + {foe.splits[4]:0.00}, оторвало {me.Crashed}/{foe.Crashed}, победа {race.Drag.PlayerWon}");
            DragStunt.Forced[0] = DragStunt.Forced[1] = null;
            race.ForcedRival = null;
            Press();
        }

        private float DragwayGround => session.race.startLine.y;

        private static void WriteWave(string file, List<float> samples, int rate)
        {
            using var writer = new BinaryWriter(File.Create(file));
            writer.Write("RIFF".ToCharArray()); writer.Write(36 + samples.Count * 2); writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16); writer.Write((short)1); writer.Write((short)2); writer.Write(rate); writer.Write(rate * 4); writer.Write((short)4); writer.Write((short)16);
            writer.Write("data".ToCharArray()); writer.Write(samples.Count * 2);
            foreach (float sample in samples) writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * 32767f));
        }
    }
}
