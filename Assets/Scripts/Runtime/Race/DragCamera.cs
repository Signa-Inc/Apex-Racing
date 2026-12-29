using UnityEngine;

namespace ApexRacing
{
    // Камера драга: пока машины рядом, встаёт так, чтобы было видно соперника. Фотофиниш — отдельно, PhotoFinish.cs.
    // Работает поверх камеры погони: та считает свой вид каждый кадр заново, поэтому вернуться к ней можно в любой миг.
    [DefaultExecutionOrder(50)]
    public class DragCamera : MonoBehaviour
    {
        public GameSession session;

        private const float Near = 25f;          // м: соперник дальше — камера обычная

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
            if (race == null || chase.Free || race.Player.foul || race.Player.Crashed || race.Rival.Crashed)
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
    }
}
