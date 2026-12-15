namespace StarlightCabaret
{
    internal static class TrainMotion
    {
        public const float Cruise=4.6f, Traction=1.25f, Brake=2.35f;
        // Keep braking capacity in reserve for the step between measuring and applying
        // the force. Match the Event Server's approach curve (Activities::step).
        public const float Approach=1.5f;
    }
}
