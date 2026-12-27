using UnityEngine;

namespace ApexRacing
{
    // Камера драга. Пока машины рядом, встаёт так, чтобы было видно соперника; на плотном финише
    // переезжает вбок к линии, время замедляется и на миг почти замирает — фотофиниш.
    // Работает поверх камеры погони: та считает свой вид каждый кадр заново, поэтому вернуться к ней можно в любой миг.
    [DefaultExecutionOrder(50)]
    public class DragCamera : MonoBehaviour
    {
        public GameSession session;

        private const float Near = 25f;          // м: соперник дальше — камера обычная
        private const float Tight = 7f;          // м: разрыв на финише, при котором это фотофиниш
        private const float SlowZone = 30f;      // м до линии: отсюда замедляем
        private const float Slow = 0.3f, Still = 0.04f, StillSeconds = 1f, After = 0.7f;
        private const float Nose = 2.3f;         // м от середины машины до носа

        private DragRace race;
        private float weight, side = 1f, still, after;
        private bool photo, crossed, slowed, done;

        public bool Showing => photo;           // идёт крупный план финиша: итоги подождут

        private void LateUpdate() => Frame();

        // Отдельно: съёмка роликов рисует кадр раньше LateUpdate и зовёт это сама.
        public void Frame()
        {
            DragRace now = session.race.Drag;
            if (now != race)
            {
                Stop();
                race = now;
                weight = still = after = 0f;
                photo = crossed = done = false;
            }
            ChaseCamera chase = session.chaseCamera;
            // Повтор и фоторежим ведут камеру сами.
            if (race == null || chase.Free || race.Player.foul || race.Player.Crashed || race.Rival.Crashed)
            {
                Stop();
                weight = 0f;
                return;
            }
            if (Time.timeScale == 0f) return;    // пауза: ничего не трогаем

            DragRace.Runner player = race.Player, rival = race.Rival;
            Vector3 forward = session.dragway.Direction(0), right = Vector3.Cross(Vector3.up, forward);
            float mine = Vector3.Dot(player.car.transform.position - session.race.startLine, forward);
            float his = Vector3.Dot(rival.car.transform.position - session.race.startLine, forward);
            float line = DragRace.Lengths[race.length] - Nose;      // середина машины, когда нос на линии
            float left = line - Mathf.Max(mine, his), gap = his - mine;

            if (GameOptions.PhotoFinish && !done && !photo && left < SlowZone && left > 0f && Mathf.Abs(gap) < Tight && race.State == DragRace.Phase.Running)
            {
                photo = true;
                side = -1f;                      // со стороны игрока: его машина на переднем плане
                chase.Cut();
                session.driftHud.Say("Фотофиниш", UiKit.Paper, null, 1.5f);
            }

            if (photo)
            {
                Shoot(forward, right, line, (mine + his) * 0.5f);
                return;
            }

            // Камера за соперником: только в видах погони и пока игрок сам не крутит камеру.
            bool watch = GameOptions.DragCamera && chase.ViewIndex < 2 && !chase.Looking && !chase.LookingBack
                && race.State == DragRace.Phase.Running && !player.Finished && player.elapsed > 0f;
            float wanted = watch && gap > -3f && gap < Near ? Mathf.InverseLerp(Near, 10f, gap) * Mathf.InverseLerp(-3f, -0.5f, gap) : 0f;
            weight = Mathf.MoveTowards(weight, wanted, Time.unscaledDeltaTime * 0.9f);
            if (weight <= 0f) return;

            float toward = Mathf.Sign(Vector3.Dot(rival.car.transform.position - player.car.transform.position, right));
            Vector3 car = player.car.transform.position;
            Vector3 eye = car - forward * 6.4f - right * (toward * 2.1f) + Vector3.up * 2.1f;
            Vector3 look = Vector3.Lerp(car, rival.car.transform.position, 0.5f) + forward * 5f + Vector3.up * 0.5f;
            float blend = Mathf.SmoothStep(0f, 1f, weight);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, eye, blend),
                Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look - eye, Vector3.up), blend));
        }

        // Крупный план у линии: камера стоит чуть впереди неё и смотрит на обе машины.
        private void Shoot(Vector3 forward, Vector3 right, float line, float middle)
        {
            DragRace.Runner player = race.Player, rival = race.Rival;
            Vector3 finish = session.race.startLine + forward * (line + Nose);
            Vector3 eye = finish + right * (side * 7.4f) + forward * 4.5f + Vector3.up * 1.9f;
            Vector3 look = session.race.startLine + forward * Mathf.Min(middle + 1f, line + Nose) + Vector3.up * 0.6f;
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            var view = GetComponent<Camera>();
            // Пока машины далеко, объектив приближает их; подъехали — кадр расширяется.
            view.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(4.5f / Vector3.Distance(eye, look)) * Mathf.Rad2Deg, 14f, 46f);
            if (session.car.TryGetComponent(out CarVisual visual)) visual.InsideView = false;

            float dt = Time.unscaledDeltaTime;
            if (!crossed && (player.Finished || rival.Finished))
            {
                crossed = true;
                still = StillSeconds;
            }
            float scale = Slow;
            if (still > 0f)
            {
                still -= dt;
                scale = Still;
            }
            else if (player.Finished && rival.Finished)
            {
                if (after == 0f)
                {
                    float margin = Mathf.Abs(player.Total - rival.Total);
                    session.driftHud.Say($"{(player.Total < rival.Total ? "Ты" : "Соперник")} быстрее на {margin:0.000} с", UiKit.Paper, null, 3f);
                }
                after += dt;
            }
            // Кто-то так и не доехал: не держать замедление вечно.
            if (after > After || race.State == DragRace.Phase.Finished && !(player.Finished && rival.Finished))
            {
                photo = false;
                done = true;
                Stop();
                session.chaseCamera.Cut();
                return;
            }
            Time.timeScale = scale;
            slowed = true;
        }

        // Вернуть обычный ход времени, только если замедляли сами.
        private void Stop()
        {
            photo = false;
            if (!slowed) return;
            slowed = false;
            if (Time.timeScale > 0f) Time.timeScale = 1f;
        }

        private void OnDisable() => Stop();
    }
}
