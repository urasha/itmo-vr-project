using UnityEngine;

namespace LastSignal.Game.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class StationAudioVoice : MonoBehaviour
    {
        public enum Category { Atmosphere, Effects, Music }
        public StationAudioSettings settings;
        public Category category;
        [Range(0, 1)] public float gain = 0.3f;
        public float fadeSeconds = 0.15f;
        private AudioSource source;
        public int PlayCount { get; private set; }
        public string LastClip { get; private set; }
        public bool IsPlaying => source != null && source.isPlaying;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.volume = category == Category.Effects ? gain * GroupGain : 0;
        }

        private void Update()
        {
            source.volume = Mathf.Lerp(source.volume, gain * GroupGain,
                1 - Mathf.Exp(-3 * Time.unscaledDeltaTime / Mathf.Max(0.02f, fadeSeconds)));
        }

        private float GroupGain => settings == null ? 1 : category == Category.Atmosphere ? settings.atmosphere :
            category == Category.Effects ? settings.effects : settings.music;

        public void Play(AudioClip clip, float strength = 1, float pitch = 1)
        {
            if (clip == null || !isActiveAndEnabled) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, Mathf.Clamp01(strength));
            LastClip = clip.name;
            PlayCount++;
        }
    }
}
