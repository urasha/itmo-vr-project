using System;
using LastSignal.Game.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace LastSignal.Game
{
    /// <summary>Two manual axes; qualification is lost immediately outside either tolerance.</summary>
    public sealed class AntennaPuzzle : MonoBehaviour
    {
        public TransmitterPuzzle transmitter;
        public StationRotaryControl azimuth, elevation, latch;
        [Header("Direction / degrees")]
        public float targetAzimuth = 38, targetElevation = 24;
        [Min(.1f)] public float azimuthTolerance = 6, elevationTolerance = 5;
        [Min(.1f)] public float confirmationSeconds = 2;
        [Min(1)] public float azimuthSignalWidth = 55, elevationSignalWidth = 40;
        [Header("Service search bands / degrees")]
        public Vector2 azimuthSearchBand = new Vector2(15, 65), elevationSearchBand = new Vector2(10, 40);
        public TMP_Text status, readings, serviceNote;
        public Transform directionNeedle, elevationNeedle, qualityFill;
        public StationAudioVoice mechanicalVoice, noiseVoice, toneVoice;
        public AudioClip rotationClick, leverClick, lockClick, rejectClick;
        public Light taskLight;
        public float emergencyLightIntensity = .04f, readyLightIntensity = .48f;
        [Range(0, 1)] public float hapticStrength = .18f;
        [Min(.01f)] public float hapticSeconds = .055f;
        public UnityEvent channelReady = new UnityEvent();
        public event Action Solved;
        public bool HasSignal => transmitter != null && transmitter.IsSolved;
        public bool IsSolved { get; private set; }
        public bool IsLocked { get; private set; } = true;
        public bool IsStable => HasSignal && InsideTolerance && stableSeconds >= confirmationSeconds;
        public bool InsideTolerance => Mathf.Abs(azimuth.Angle - targetAzimuth) <= azimuthTolerance &&
            Mathf.Abs(elevation.Angle - targetElevation) <= elevationTolerance;
        public int CompletionCount { get; private set; }
        public float Quality { get; private set; }
        public float StableSeconds => stableSeconds;
        float stableSeconds, nextDisplay, nextRotationSound;
        bool weakFixation, wasStable;

        void OnEnable() { if (transmitter != null) transmitter.Solved += TransmitterReady; }
        void OnDisable() { if (transmitter != null) transmitter.Solved -= TransmitterReady; }
        void Start() { RefreshServiceNote(); Refresh(); }
        void TransmitterReady() { stableSeconds = 0; weakFixation = false; Refresh(); }
        void Update()
        {
            Qualify(Time.deltaTime);
            if (Time.unscaledTime >= nextDisplay) { nextDisplay = Time.unscaledTime + .1f; Refresh(); }
        }
        void Qualify(float delta)
        {
            // No drift, noise in the measured direction or discontinuous quality plateau.
            float a = (azimuth.Angle - targetAzimuth) / Mathf.Max(1, azimuthSignalWidth);
            float e = (elevation.Angle - targetElevation) / Mathf.Max(1, elevationSignalWidth);
            Quality = HasSignal ? Mathf.Exp(-2 * (a * a + e * e)) : 0;
            if (!IsSolved)
            {
                if (HasSignal && InsideTolerance) stableSeconds = Mathf.Min(confirmationSeconds, stableSeconds + delta);
                else stableSeconds = 0;
            }
            bool stable = IsStable;
            if (stable && !wasStable && !IsSolved)
            {
                mechanicalVoice?.Play(leverClick, .25f, 1.15f);
                Pulse(azimuth.Hand); Pulse(elevation.Hand);
            }
            wasStable = stable;
            if (noiseVoice != null) noiseVoice.gain = HasSignal && !IsSolved ? Mathf.Lerp(.11f, .007f, Quality) : 0;
            if (toneVoice != null) toneVoice.gain = HasSignal && !IsSolved ? .09f * Quality * Quality : 0;
            if (taskLight != null) taskLight.intensity = HasSignal ? readyLightIntensity : emergencyLightIntensity;
        }
        public bool CanRotate => !IsLocked && !IsSolved;
        public void SetGuiding(bool guiding, IXRInteractor hand = null)
        {
            if (IsSolved || IsLocked == !guiding) return;
            // Re-evaluate both axes at the instant of fixation, even if Update has not run yet.
            Qualify(0);
            IsLocked = !guiding;
            mechanicalVoice?.Play(leverClick, .55f); Pulse(hand);
            if (guiding) weakFixation = false;
            else if (IsStable)
            {
                IsSolved = true; CompletionCount++;
                mechanicalVoice?.Play(lockClick, .6f); Pulse(hand, .27f);
                Qualify(0);
                if (noiseVoice != null) noiseVoice.GetComponent<AudioSource>().Stop();
                if (toneVoice != null) toneVoice.GetComponent<AudioSource>().Stop();
                Refresh(); Solved?.Invoke(); channelReady.Invoke();
            }
            else { weakFixation = HasSignal; mechanicalVoice?.Play(rejectClick, .35f); }
            Refresh();
        }
        public void Moved(float degrees, IXRInteractor hand)
        {
            if (Mathf.Abs(degrees) < .15f) return;
            Qualify(0); // Immediately invalidates a previously qualified direction.
            if (Time.unscaledTime < nextRotationSound) return;
            nextRotationSound = Time.unscaledTime + .12f;
            mechanicalVoice?.Play(rotationClick, .13f, Mathf.Clamp(.9f + Mathf.Abs(degrees) * .02f, .9f, 1.15f));
        }
        public void Pulse(IXRInteractor hand, float strength = -1)
        {
            if (hand == null) return;
            var player = hand.transform.GetComponentInParent<HapticImpulsePlayer>();
            if (player != null) player.SendHapticImpulse(strength < 0 ? hapticStrength : strength, hapticSeconds);
        }
        public void RefreshServiceNote()
        {
            if (serviceNote != null) serviceNote.text = "СЕРВИС / АНТ-03\n" +
                $"АЗИМУТ: {azimuthSearchBand.x:0}–{azimuthSearchBand.y:0}°\nУГОЛ МЕСТА: {elevationSearchBand.x:0}–{elevationSearchBand.y:0}°\n" +
                "После аварии показания приблизительные.\n\nОсвободите СТОПОР. Настройте обе оси.\nДождитесь устойчивой связи. Верните СТОПОР.";
        }
        public void Refresh()
        {
            if (status != null)
            {
                status.text = IsSolved ? "КАНАЛ ГОТОВ" : !HasSignal ? "НЕТ СИГНАЛА ОТ ПЕРЕДАТЧИКА" :
                    weakFixation && IsLocked ? "СЛАБЫЙ СИГНАЛ —\nПРОДОЛЖИТЕ НАВЕДЕНИЕ" :
                    IsStable ? "СВЯЗЬ УСТОЙЧИВА" : "ПОИСК СИГНАЛА";
                status.color = IsSolved || IsStable ? new Color(.48f, .85f, .60f) : new Color(.90f, .65f, .26f);
            }
            if (readings != null) readings.text = $"АЗ {azimuth.Angle:0.0}°   УМ {elevation.Angle:0.0}°\nКАЧЕСТВО {Quality * 100:0}%" +
                (IsSolved ? "\nДАЛЕЕ: ПУЛЬТ СВЯЗИ" : IsStable ? "\nВЕРНИТЕ СТОПОР" : IsLocked ? "\nМЕХАНИЗМ ЗАБЛОКИРОВАН" : "\nРУЧНОЕ НАВЕДЕНИЕ");
            if (directionNeedle != null) directionNeedle.localRotation = Quaternion.Euler(0, 0, -azimuth.Angle);
            if (elevationNeedle != null) elevationNeedle.localRotation = Quaternion.Euler(0, 0, elevation.Angle);
            if (qualityFill != null) { var s = qualityFill.localScale; s.x = Mathf.Max(.001f, Quality); qualityFill.localScale = s; }
        }
    }
}
