using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexRacing
{
    // Фотофиниш: если первый и следующий за ним пересекли черту почти вплотную, с линии делается неподвижный снимок —
    // камера стоит перпендикулярно дороге со стороны отставшего. Гонка при этом не замедляется; снимок показывается
    // перед итогами. «Вплотную» меряется метрами на дороге, а не секундами: на медленной и быстрой машине это одно и то же.
    [DefaultExecutionOrder(-50)]        // раньше таблицы итогов, чтобы она не мелькнула перед снимком
    public class PhotoFinish : MonoBehaviour
    {
        public GameSession session;

        public const float Close = 2.5f;            // м: отставший ближе этого к носу победителя
        private const float Hold = 3.5f;            // с показывается снимок
        private const float Height = 3f;            // м: выше крыши ближней машины, дальняя из-за неё видна
        private const float Body = 5.8f;            // м дороги по ширине кадра сверх отрыва: вся отставшая машина и нос победителя

        public RenderTexture Picture { get; private set; }
        public float LineAt { get; private set; }   // где на снимке черта, доля ширины слева
        public string Caption { get; private set; }
        public bool Showing => pending && session.race.ShowResults && shown < Hold;

        private readonly Dictionary<Vehicle, Runner> previous = new Dictionary<Vehicle, Runner>();
        private readonly Dictionary<CarModel, float> noses = new Dictionary<CarModel, float>();
        private bool pending, settled;
        private float shown, gap = Close;
        private Vehicle winner, loser;
        private Pose ahead, behind;

        private struct Runner
        {
            public Vehicle car;
            public Pose pose;
            public float left, time, over;          // м до черты, время финиша и остаток шага в секундах

            public Runner(Vehicle car, float left, float time, float over)
            {
                this.car = car;
                pose = new Pose(car.transform.position, car.transform.rotation);
                this.left = left;
                this.time = time;
                this.over = over;
            }

            public Pose At(Runner next, float t) => new Pose(Vector3.Lerp(pose.position, next.pose.position, t),
                Quaternion.Slerp(pose.rotation, next.pose.rotation, t));
        }

        public void Skip() => shown = Hold;

        internal void Clear()
        {
            previous.Clear();
            winner = loser = null;
            gap = Close;
            pending = settled = false;
            shown = 0f;
        }

        // Сразу после судейства каждого шага физики. До кадра таких шагов бывает несколько.
        internal void Step(float dt)
        {
            if (settled) return;
            if (!GameOptions.PhotoFinish)
            {
                if (previous.Count > 0) Clear();
                return;
            }
            DragRace drag = session.race.Drag;
            CircuitRace circuit = session.race.Circuit;
            Runner player;
            if (drag != null)
            {
                if (drag.Player.foul || drag.Rival.foul || drag.Player.Crashed || drag.Rival.Crashed) return;
                Runner Read(DragRace.Runner r) => new Runner(r.car, drag.Marks[DragRace.Splits - 1] - (r.travelled - DragRace.RollOut),
                    r.Finished ? r.reaction + r.splits[DragRace.Splits - 1] : 0f, r.finishOver);
                player = Read(drag.Player);
                Compare(player, Read(drag.Rival), dt);
            }
            else
            {
                if (circuit.Player.Out) return;
                Runner Read(CircuitRace.Racer r) => new Runner(r.car, circuit.Laps * r.laps.length - r.laps.Counted,
                    r.estimated ? 0f : r.finishTime, r.laps.LapTime);
                player = Read(circuit.Player);
                foreach (CircuitRace.Racer racer in circuit.racers)
                    if (racer != circuit.Player && !racer.Out) Compare(player, Read(racer), dt);
            }
            previous[player.car] = player;
            settled = player.time > 0f;
        }

        private void Compare(Runner player, Runner rival, float dt)
        {
            bool known = previous.TryGetValue(rival.car, out Runner other);
            previous[rival.car] = rival;
            if (!known || other.time > 0f || player.time == rival.time || !previous.TryGetValue(player.car, out Runner mine)) return;

            // Победитель по отсечке, отрыв по положению второй машины в этот же миг.
            bool won = rival.time == 0f || player.time > 0f && player.time < rival.time;
            Runner first = won ? player : rival, second = won ? rival : player;
            Runner before = won ? mine : other, trailing = won ? other : mine;
            float t = Mathf.Clamp01(1f - first.over / dt);
            float meters = Mathf.Lerp(trailing.left, second.left, t);
            if (meters < 0f || meters >= gap) return;
            gap = meters;
            winner = first.car;
            loser = second.car;
            ahead = before.At(first, t);
            behind = trailing.At(second, t);
        }

        private void LateUpdate()
        {
            if (Showing)
            {
                shown += Time.unscaledDeltaTime;
                Mouse mouse = Mouse.current;
                if (shown > 0.6f && mouse != null && mouse.leftButton.wasPressedThisFrame) Skip();
            }
            if (winner == null || !session.race.ShowResults) return;
            try
            {
                if (!GameOptions.PhotoFinish) return;
                DragRace drag = session.race.Drag;
                Vector3 line, forward;
                if (drag != null)
                {
                    // Штраф мог изменить итог уже после пересечения.
                    if (drag.PlayerWon != (winner == drag.Player.car) || drag.Player.Crashed || drag.Rival.Crashed) return;
                    forward = session.dragway.Direction(0);
                    line = session.race.startLine + forward * DragRace.Lengths[drag.length];
                }
                else
                {
                    CircuitRace circuit = session.race.Circuit;
                    if (circuit.Player.Out) return;
                    TrackPath path = session.race.Path;
                    line = path.Run ? path.Point(path.finish) : circuit.Line;
                    forward = path.Direction(path.Run ? path.finish : path.NearestIndex(line));
                }
                if (!Take(line, forward)) return;
                Caption = $"{(winner == session.car ? "Ты" : "Соперник")} впереди на {Length(gap)}";
                pending = true;
            }
            catch (System.Exception error)
            {
                Debug.LogWarning($"Не удалось снять фотофиниш: {error.Message}");
            }
            finally
            {
                winner = loser = null;
            }
        }

        private static string Length(float meters) => meters < 0.995f ? $"{Mathf.Max(1, Mathf.RoundToInt(meters * 100f))} см" : $"{meters:0.0} м";

        // Ставит обе машины ровно так, как они были в миг финиша, снимает и возвращает на место.
        private bool Take(Vector3 line, Vector3 forward)
        {
            var first = new Pose(winner.transform.position, winner.transform.rotation);
            var second = new Pose(loser.transform.position, loser.transform.rotation);
            var hidden = new List<Renderer>();
            float detail = QualitySettings.lodBias;
            var cameraObject = new GameObject("Photo Finish Camera");
            try
            {
                var lens = cameraObject.AddComponent<Camera>();
                lens.enabled = false;
                if (Picture == null) Picture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Photo finish" };
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = Picture };
                if (!RenderPipeline.SupportsRenderRequest(lens, request)) return false;
                if (!Picture.IsCreated() && !Picture.Create()) return false;

                winner.transform.SetPositionAndRotation(ahead.position, ahead.rotation);
                loser.transform.SetPositionAndRotation(behind.position, behind.rotation);
                winner.transform.position -= forward * (Vector3.Dot(ahead.position - line, forward) + Nose(winner));
                loser.transform.position -= forward * (Vector3.Dot(behind.position - line, forward) + Nose(loser) + gap);

                // Остальные машины могут закрыть пару.
                foreach (Vehicle other in FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
                {
                    if (other == winner || other == loser || (other.transform.position - line).sqrMagnitude > 900f) continue;
                    foreach (Renderer part in other.GetComponentsInChildren<Renderer>())
                        if (part.enabled)
                        {
                            hidden.Add(part);
                            part.enabled = false;
                        }
                }

                Aim(lens, line, forward);
                QualitySettings.lodBias = detail * 4f;
                RenderPipeline.SubmitRenderRequest(lens, request);
                return true;
            }
            finally
            {
                QualitySettings.lodBias = detail;
                if (winner != null) winner.transform.SetPositionAndRotation(first.position, first.rotation);
                if (loser != null) loser.transform.SetPositionAndRotation(second.position, second.rotation);
                foreach (Renderer part in hidden) if (part != null) part.enabled = true;
                Destroy(cameraObject);
            }
        }

        private void Aim(Camera lens, Vector3 line, Vector3 forward)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float near = Vector3.Dot(loser.transform.position - line, right), far = Vector3.Dot(winner.transform.position - line, right);
            float side = near >= far ? 1f : -1f, ground = loser.transform.position.y;
            // Камера за отставшим, но не в стене: на драге между стенками, на дороге — сколько пускает обочина.
            float reach = Mathf.Abs(near) + 6.6f;
            if (session.race.Drag != null) reach = Mathf.Min(reach, 9.7f);
            Vector3 from = new Vector3(line.x, ground + 1.2f, line.z) + right * near;
            Vector3 eye = new Vector3(line.x, ground + Height, line.z) + right * (side * reach);
            foreach (RaycastHit hit in Physics.RaycastAll(from, (eye - from).normalized, Vector3.Distance(from, eye), ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Vehicle>() != null) continue;
                float allowed = Mathf.Max(Mathf.Abs(near) + 3f, Mathf.Abs(Vector3.Dot(hit.point - line, right)) - 0.4f);
                if (allowed < Mathf.Abs(Vector3.Dot(eye - line, right))) eye += right * (side * allowed - Vector3.Dot(eye - line, right));
            }

            float middle = (near + far) * 0.5f;
            float away = Mathf.Abs(Vector3.Dot(eye - line, right) - middle);
            float pitch = Mathf.Atan2(eye.y - ground - 0.6f, away) * Mathf.Rad2Deg;
            // Строго поперёк дороги: тогда черта на снимке — отвесная прямая.
            Quaternion look = Quaternion.LookRotation(-right * side, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);

            Camera main = GetComponent<Camera>();
            lens.CopyFrom(main);
            lens.enabled = false;
            lens.transform.SetPositionAndRotation(eye, look);
            lens.aspect = 16f / 9f;
            lens.rect = new Rect(0f, 0f, 1f, 1f);
            // Ширину считаем по ближней машине, иначе камера срезала бы ей зад.
            float span = gap + Body, close = Mathf.Max(3f, Mathf.Abs(Vector3.Dot(eye - line, right) - near) - 0.95f);
            lens.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(span * 0.5f / close / lens.aspect) * Mathf.Rad2Deg, 16f, 55f);
            // Черта не посередине: машины тянутся назад от неё, кадр сдвинут к ним. Сама камера при этом не поворачивается.
            Vector3 cars = new Vector3(line.x, ground, line.z) + right * (near + side * 0.95f) - forward * (span * 0.5f - 0.6f);
            lens.ResetProjectionMatrix();
            Matrix4x4 projection = lens.projectionMatrix;
            projection.m02 += 2f * (lens.WorldToViewportPoint(cars).x - 0.5f);
            lens.projectionMatrix = projection;
            LineAt = lens.WorldToViewportPoint(new Vector3(line.x, ground, line.z) + right * middle).x;

            UniversalAdditionalCameraData data = lens.GetUniversalAdditionalCameraData(), usual = main.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = usual.renderPostProcessing;
            data.volumeLayerMask = usual.volumeLayerMask;
            data.antialiasing = AntialiasingMode.None;
        }

        // От середины машины до переднего бампера.
        private float Nose(Vehicle car)
        {
            CarModel model = car.TryGetComponent(out CarVisual visual) ? visual.Model : null;
            if (model == null) return 2.2f;
            if (noses.TryGetValue(model, out float known)) return known;
            float nose = 0f;
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>())
            {
                if (part.sharedMesh == null) continue;
                Bounds box = part.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    nose = Mathf.Max(nose, car.transform.InverseTransformPoint(part.transform.TransformPoint(corner)).z);
                }
            }
            return noses[model] = nose > 0.5f ? nose : 2.2f;
        }

        private void OnDestroy()
        {
            if (Picture != null) Picture.Release();
        }
    }
}
