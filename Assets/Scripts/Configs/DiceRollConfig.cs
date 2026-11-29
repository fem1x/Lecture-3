using _Scripts.Dices;
using UnityEngine;

namespace _Scripts.Configs
{
    [CreateAssetMenu(fileName = "DiceRollConfig", menuName = "Configs/DiceRollConfig")]
    public class DiceRollConfig : ScriptableObject
    {
        [Header("Settling")]
        [field: SerializeField, Min(0f)] public float StableDuration { get; private set; } = 0.25f;
        [field: SerializeField, Range(0f, 45f)] public float MaxFaceAngle { get; private set; } = 15f;
        [field: SerializeField, Min(0)] public int CorrectionAttempts { get; private set; } = 3;
        [field: SerializeField, Min(0f)] public float CorrectionUpwardImpulse { get; private set; } = 0.5f;
        [field: SerializeField, Min(0f)] public float CorrectionTorqueImpulse { get; private set; } = 0.5f;
        [field: SerializeField, Min(0f)] public float CorrectionLiftHeight { get; private set; } = 0.1f;

        [Header("Throw Presets")]
        [field: SerializeField] public DiceThrowSettings FirstRollSettings { get; private set; } = new()
        {
            Direction = new Vector3(0f, 0.65f, 1f),
            DirectionRandomize = 0f,
            Force = 4.1f,
            ForceRandomize = 0.5f,
            Torque = 12f,
            TorqueRandomize = 2f,
            TimeBetweenThrows = 0.2f
        };

        [field: SerializeField] public DiceThrowSettings RerollSettings { get; private set; } = new()
        {
            Direction = Vector3.up,
            DirectionRandomize = 0.15f,
            Force = 3f,
            ForceRandomize = 0.5f,
            Torque = 12f,
            TorqueRandomize = 2f,
            TimeBetweenThrows = 0.1f
        };
    }
}