using UnityEngine;

namespace LastSignal.Game.Audio
{
    [CreateAssetMenu(menuName = "Last Signal/Audio Settings")]
    public sealed class StationAudioSettings : ScriptableObject
    {
        [Range(0, 1)] public float atmosphere = 0.65f;
        [Range(0, 1)] public float effects = 0.75f;
        [Range(0, 1)] public float music = 0.15f;
    }
}
