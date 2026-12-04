namespace AliceInCradleHack.utils.animation
{
    /// <summary>
    /// Damped spring animation driven by Hooke's law, integrated with the
    /// semi-implicit (symplectic) Euler method with bounded integration steps.
    /// </summary>
    public class SpringAnimation
    {
        private float _stiffness;
        private readonly float _mass;
        private float _damping;
        private float _velocity;
        private float _acceleration;

        public float TargetValue { get; set; }
        public float CurrentValue { get; private set; }
        public float Velocity => _velocity;
        public float Acceleration => _acceleration;

        /// <summary>Changes response without resetting position or interrupting velocity.</summary>
        public void Configure(float stiffness, float damping)
        {
            _stiffness = stiffness;
            _damping = damping;
        }

        public SpringAnimation(float stiffness, float mass, float damping, float initialValue)
        {
            _stiffness = stiffness;
            _mass = mass;
            _damping = damping;
            CurrentValue = initialValue;
            TargetValue = initialValue;
        }

        public void Reset(float value)
        {
            CurrentValue = value;
            TargetValue = value;
            _velocity = 0f;
            _acceleration = 0f;
        }

        public void Update(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            // Stiff drag-follow springs become unstable at a single 30-50ms step.
            // Substeps keep their response consistent at low and high frame rates.
            int steps = System.Math.Max(1, (int)System.Math.Ceiling(deltaTime * 240f));
            float step = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                float force = -_stiffness * (CurrentValue - TargetValue) - _damping * _velocity;
                _acceleration = force / _mass;
                _velocity += _acceleration * step;
                CurrentValue += _velocity * step;
            }
        }
    }
}
