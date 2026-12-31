using UnityEngine;

namespace ApexRacing
{
    // Камера драга: пока машины недалеко друг от друга, обходит свою машину так, чтобы был виден соперник. Фотофиниш — отдельно, PhotoFinish.cs.
    // Работает поверх камеры погони: та считает свой вид каждый кадр заново, поэтому вернуться к ней можно в любой миг.
    [DefaultExecutionOrder(50)]
    public class DragCamera : MonoBehaviour
    {
        public GameSession session;

        private const float Near = 25f;          // м: соперник дальше впереди — камера обычная, его и так видно
        private const float Far = 35f;           // м: отстал дальше — тоже обычная: издалека свою машину не разглядеть

        private DragRace race;
        private float weight, turn;              // turn — на сколько градусов камера обошла машину

        private void LateUpdate() => Frame();

        // Отдельно: съёмка роликов рисует кадр раньше LateUpdate и зовёт это сама.
        public void Frame()
        {
            DragRace now = session.race.Drag;
            if (now != race)
            {
                race = now;
                weight = turn = 0f;
            }
            ChaseCamera chase = session.chaseCamera;
            // Повтор и фоторежим ведут камеру сами.
            if (race == null || chase.Free || race.Jumped || race.Player.Crashed || race.Rival.Crashed)
            {
                weight = 0f;
                return;
            }
            if (Time.timeScale == 0f) return;    // пауза: ничего не трогаем

            DragRace.Runner player = race.Player, rival = race.Rival;
            Vector3 forward = session.dragway.Direction(0), right = Vector3.Cross(Vector3.up, forward);
            float gap = Vector3.Dot(rival.car.transform.position - player.car.transform.position, forward);

            // Только в видах погони и пока игрок сам не крутит камеру.
            bool watch = GameOptions.DragCamera && chase.ViewIndex < 2 && !chase.Looking && !chase.LookingBack
                && race.State == DragRace.Phase.Running && !player.Finished && player.elapsed > 0f;
            float wanted = !watch ? 0f : gap >= 0f ? Mathf.InverseLerp(Near, 10f, gap) : Mathf.InverseLerp(-Far, 10f - Far, gap);
            weight = Mathf.MoveTowards(weight, wanted, Time.unscaledDeltaTime * 0.9f);
            if (weight <= 0f) return;

            // Камера ходит вокруг своей машины и смотрит так, чтобы соперник был в кадре: рядом — чуть из-за дальнего борта,
            // чем сильнее он отстаёт, тем дальше вокруг, вплоть до взгляда назад.
            Vector3 to = rival.car.transform.position - player.car.transform.position;
            float side = Vector3.Dot(to, right);
            float bearing = Mathf.Atan2(Mathf.Abs(side), gap) * Mathf.Rad2Deg;       // 0 — соперник прямо впереди, 90 — рядом
            float wish = bearing <= 90f ? bearing * 0.4f : Mathf.Lerp(36f, 135f, Mathf.InverseLerp(90f, 170f, bearing));
            turn = Mathf.Lerp(turn, wish, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            float blend = Mathf.SmoothStep(0f, 1f, weight);
            Vector3 view = Quaternion.AngleAxis(turn * blend * Mathf.Sign(side), Vector3.up) * forward;
            Vector3 car = player.car.transform.position;
            Vector3 eye = car - view * 6.4f + Vector3.up * 2.1f;
            // Смотрим чуть в сторону соперника: своя машина с одного края середины, его — с другого.
            Vector3 look = eye + Quaternion.AngleAxis(10f * blend * Mathf.Sign(side), Vector3.up) * view * 9.4f - Vector3.up * 1.4f;
            // По дуге вокруг машины, а не напрямик: иначе на полпути камера подъезжала бы вплотную.
            transform.SetPositionAndRotation(car + Vector3.Slerp(transform.position - car, eye - car, blend),
                Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look - eye, Vector3.up), blend));
        }
    }
}
