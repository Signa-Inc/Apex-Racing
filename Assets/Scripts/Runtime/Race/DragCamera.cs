using UnityEngine;

namespace ApexRacing
{
    // Камера драга: пока машины недалеко друг от друга, видно обе — она стоит за той, что сзади. Фотофиниш — отдельно, PhotoFinish.cs.
    // Работает поверх камеры погони: та считает свой вид каждый кадр заново, поэтому вернуться к ней можно в любой миг.
    [DefaultExecutionOrder(50)]
    public class DragCamera : MonoBehaviour
    {
        public GameSession session;

        private const float Near = 25f;          // м: соперник дальше впереди — камера обычная, его и так видно
        private const float Far = 40f;           // м: отстал дальше — тоже обычная: издалека свою машину не разглядеть

        private DragRace race;
        private float weight;

        private void LateUpdate() => Frame();

        // Отдельно: съёмка роликов рисует кадр раньше LateUpdate и зовёт это сама.
        public void Frame()
        {
            DragRace now = session.race.Drag;
            if (now != race)
            {
                race = now;
                weight = 0f;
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

            float toward = Mathf.Sign(Vector3.Dot(rival.car.transform.position - player.car.transform.position, right));
            Vector3 car = player.car.transform.position;
            // Соперник отстал — отъезжаем назад, за него, и встаём между дорожками: своя машина впереди, его рядом.
            float lead = Mathf.InverseLerp(-0.5f, -8f, gap);
            Vector3 eye = car + forward * (Mathf.Min(0f, gap) - 6.4f) + right * (toward * Mathf.Lerp(-2.1f, 2.6f, lead)) + Vector3.up * (2.1f + 0.7f * lead);
            Vector3 look = Vector3.Lerp(car, rival.car.transform.position, 0.5f) + forward * 5f + Vector3.up * 0.5f;
            float blend = Mathf.SmoothStep(0f, 1f, weight);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, eye, blend),
                Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look - eye, Vector3.up), blend));
        }
    }
}
