using UnityEngine;

namespace DeadMansHand
{
    /// <summary>Angular presentation only; positional dealing is a separate animation.</summary>
    public sealed class CardSpring : MonoBehaviour
    {
        [Min(0)] public float stiffness = 60f;
        [Min(0)] public float damping = 10f;
        [Min(0.05f)] public float inertia = 1f;
        public bool reducedMotion;

        public float Angle { get; private set; }
        public float AngularVelocity { get; private set; }
        public const float MaximumAngle = 8f;

        public void Kick(float angularVelocity)
        {
            if (float.IsNaN(angularVelocity) || float.IsInfinity(angularVelocity)) return;
            AngularVelocity = Mathf.Clamp(AngularVelocity + angularVelocity, -180f, 180f);
        }

        public void MotionImpulse(float deltaX)
        {
            Kick(Mathf.Clamp(-deltaX * 0.08f, -12f, 12f));
        }

        void FixedUpdate() { Simulate(Time.fixedDeltaTime); }

        // Public to let the small verification suite exercise slow frame conditions.
        public void Simulate(float deltaTime)
        {
            if (deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            if (reducedMotion)
            {
                Angle = 0;
                AngularVelocity = 0;
                transform.localRotation = Quaternion.identity;
                return;
            }

            float mass = Mathf.Clamp(inertia, 0.05f, 100f);
            float k = Mathf.Clamp(stiffness, 0f, 500f);
            float c = Mathf.Clamp(damping, 0f, 100f);
            // Bound work after stalls and substep stiff/damped configurations.
            float duration = Mathf.Min(deltaTime, 0.1f);
            float safeStep = Mathf.Min(1f / 120f, 0.2f * Mathf.Sqrt(mass / Mathf.Max(k, 1f)));
            safeStep = Mathf.Min(safeStep, 0.5f * mass / Mathf.Max(c, 1f));
            int count = Mathf.Clamp(Mathf.CeilToInt(duration / safeStep), 1, 512);
            float step = duration / count;
            for (int i = 0; i < count; i++)
            {
                float torque = -k * Angle - c * AngularVelocity;
                AngularVelocity += torque / mass * step;
                Angle += AngularVelocity * step;
                if (Mathf.Abs(Angle) > MaximumAngle)
                {
                    Angle = Mathf.Clamp(Angle, -MaximumAngle, MaximumAngle);
                    if (Mathf.Sign(AngularVelocity) == Mathf.Sign(Angle)) AngularVelocity = 0f;
                }
            }
            transform.localRotation = Quaternion.Euler(0f, 0f, Angle);
        }
    }
}
