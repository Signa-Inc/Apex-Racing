using UnityEngine;

namespace ApexRacing
{
    // Запись и показ машины в повторе. В повторе физика выключена: состояние приходит из записи,
    // а дым, звук, фары и колёса работают как обычно, потому что читают те же самые поля.
    public partial class Vehicle
    {
        public bool Puppet { get; private set; }

        private CarVisual visual;
        private CarVisual Visual => visual != null ? visual : visual = GetComponent<CarVisual>();

        public void SetPuppet(bool on)
        {
            Puppet = on;
            Body.useGravity = !on;
            Body.detectCollisions = !on;
            Body.interpolation = on ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        }

        public CarFrame Record()
        {
            var frame = new CarFrame
            {
                on = gameObject.activeSelf,
                position = Body.position, rotation = Body.rotation, velocity = Body.linearVelocity, angular = Body.angularVelocity,
                throttle = throttle, brake = brake, handbrake = handbrake,
                rpm = Powertrain.Rpm, boost = Powertrain.Boost, torque = Powertrain.EngineTorque, gear = Powertrain.Gear, nitro = Powertrain.NitroActive,
                discHeat = Visual != null ? Visual.DiscHeat : 0f
            };
            for (int i = 0; i < 4; i++)
            {
                Wheel wheel = Wheels[i];
                frame.SetWheel(i, new CarFrame.WheelFrame
                {
                    compression = wheel.compression, steer = wheel.steerAngle, spin = wheel.spinSpeed, angle = wheel.spinAngle,
                    slip = wheel.slip, slide = wheel.slideSpeed, load = wheel.load, grip = wheel.surfaceGrip, grounded = wheel.grounded
                });
            }
            return frame;
        }

        // Показывает машину между двумя записями. part — от 0 до 1, step — секунд между записями.
        public void Show(in CarFrame a, in CarFrame b, float part, float step)
        {
            if (!b.on || ReplayMath.Jumped(a.position, b.position, Mathf.Max(a.velocity.magnitude, b.velocity.magnitude), step))
            {
                Show(a);
                return;
            }
            Vector3 velocity = Vector3.Lerp(a.velocity, b.velocity, part);
            Pose(ReplayMath.Between(a.position, a.velocity, b.position, b.velocity, step, part), Quaternion.Slerp(a.rotation, b.rotation, part), velocity, Vector3.Lerp(a.angular, b.angular, part));
            throttle = Mathf.Lerp(a.throttle, b.throttle, part);
            brake = Mathf.Lerp(a.brake, b.brake, part);
            handbrake = a.handbrake;
            if (Visual != null) Visual.DiscHeat = Mathf.Lerp(a.discHeat, b.discHeat, part);
            Powertrain.Show(Mathf.Lerp(a.rpm, b.rpm, part), Mathf.Lerp(a.boost, b.boost, part), Mathf.Lerp(a.torque, b.torque, part), a.gear, a.nitro);
            for (int i = 0; i < 4; i++)
            {
                CarFrame.WheelFrame from = a.Wheel(i), to = b.Wheel(i);
                // Угол колеса не усредняем: между записями оно делает почти целый оборот. Считаем по скорости вращения.
                float turned = (from.spin * part + (to.spin - from.spin) * part * part * 0.5f) * step * Mathf.Rad2Deg;
                Show(Wheels[i], from, Mathf.Lerp(from.compression, to.compression, part), Mathf.Lerp(from.steer, to.steer, part), from.angle + turned,
                    Mathf.Lerp(from.slip, to.slip, part), Mathf.Lerp(from.slide, to.slide, part), Mathf.Lerp(from.load, to.load, part));
            }
        }

        public void Show(in CarFrame frame)
        {
            Pose(frame.position, frame.rotation, frame.velocity, frame.angular);
            throttle = frame.throttle;
            brake = frame.brake;
            handbrake = frame.handbrake;
            if (Visual != null) Visual.DiscHeat = frame.discHeat;
            Powertrain.Show(frame.rpm, frame.boost, frame.torque, frame.gear, frame.nitro);
            for (int i = 0; i < 4; i++)
            {
                CarFrame.WheelFrame wheel = frame.Wheel(i);
                Show(Wheels[i], wheel, wheel.compression, wheel.steer, wheel.angle, wheel.slip, wheel.slide, wheel.load);
            }
        }

        private void Pose(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular)
        {
            transform.SetPositionAndRotation(position, rotation);
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = velocity;
            Body.angularVelocity = angular;
            ForwardSpeed = Vector3.Dot(velocity, transform.forward);
            SideSpeed = Vector3.Dot(velocity, transform.right);
            YawRate = Vector3.Dot(angular, transform.up);
        }

        private void Show(Wheel wheel, in CarFrame.WheelFrame frame, float compression, float steerAngle, float angle, float slip, float slide, float load)
        {
            wheel.compression = compression;
            wheel.steerAngle = steerAngle;
            wheel.spinSpeed = frame.spin;
            wheel.spinAngle = Mathf.Repeat(angle, 360f);
            wheel.slip = slip;
            wheel.slideSpeed = slide;
            wheel.load = load;
            wheel.surfaceGrip = frame.grip;
            wheel.grounded = frame.grounded;
            wheel.contactPoint = transform.TransformPoint(new Vector3(wheel.topLocal.x, wheel.HubHeightLocal - wheel.Radius, wheel.topLocal.z));
            wheel.contactNormal = Vector3.up;
        }
    }
}
