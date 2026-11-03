using System;
using LastSignal.Game.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>One prepared distress packet, sent only after the antenna has been fixed.</summary>
    [DisallowMultipleComponent]
    public sealed class SignalTransmission : MonoBehaviour
    {
        public enum TransmissionState { ChannelUnavailable, Ready, Transmitting, Sent }

        public TransmitterPuzzle transmitter;
        public SignalTransmitButton sendButton;
        public Transform buttonCap, progressFill;
        public TMP_Text status, detail, message;
        public Renderer indicator;
        public Material unavailableMaterial, readyMaterial;
        public StationAudioVoice effectsVoice, transmissionVoice;
        public RescueResponse response;
        public AudioClip startClick, sentClick, unavailableClick;
        [Min(.1f)] public float transmissionSeconds = 6;
        [Min(0)] public float buttonTravel = .006f;
        [Min(.01f)] public float buttonReturnSeconds = .16f;
        [Range(0, 1)] public float hapticStrength = .18f;
        [Min(.01f)] public float hapticSeconds = .055f;
        [TextArea(2, 4)] public string preparedMessage = "СИГНАЛ БЕДСТВИЯ\nАвария на станции. Требуется помощь.";
        public UnityEvent signalSent = new UnityEvent();
        public event Action Sent;

        public bool IsSent { get; private set; }
        public int CompletionCount { get; private set; }
        public bool ChannelReady => transmitter != null && transmitter.IsSolved &&
            transmitter.antenna != null && transmitter.antenna.IsSolved;
        public TransmissionState State => IsSent ? TransmissionState.Sent : transmitting ?
            TransmissionState.Transmitting : ChannelReady ? TransmissionState.Ready : TransmissionState.ChannelUnavailable;
        public float Progress => IsSent ? 1 : transmitting ? Mathf.Clamp01(elapsed / Mathf.Max(.1f, transmissionSeconds)) : 0;

        bool transmitting;
        float elapsed, capReturnAt, nextDisplay;
        Vector3 capHome;
        TransmissionState displayedState;
        bool hasDisplay;

        void Awake() { if (buttonCap != null) capHome = buttonCap.localPosition; }
        void OnEnable()
        {
            if (sendButton != null) sendButton.selectEntered.AddListener(Pressed);
            if (transmitting && transmissionVoice != null) transmissionVoice.GetComponent<AudioSource>().Play();
            RefreshDisplay();
        }
        void OnDisable()
        {
            if (sendButton != null) sendButton.selectEntered.RemoveListener(Pressed);
            if (buttonCap != null) buttonCap.localPosition = capHome;
            if (transmissionVoice != null) transmissionVoice.GetComponent<AudioSource>().Stop();
            // Disabling the console pauses its packet; it never creates a second transmission.
        }
        void Pressed(SelectEnterEventArgs args)
        {
            if (Time.time < capReturnAt) return;
            capReturnAt = Time.time + buttonReturnSeconds;
            if (buttonCap != null) buttonCap.localPosition = capHome + Vector3.forward * buttonTravel;
            TryTransmit(args.interactorObject);
        }
        void Update()
        {
            if (buttonCap != null && Time.time >= capReturnAt) buttonCap.localPosition = capHome;
            if (transmitting)
            {
                elapsed += Time.deltaTime;
                if (elapsed >= Mathf.Max(.1f, transmissionSeconds)) Complete();
            }
            if (!hasDisplay || displayedState != State || Time.unscaledTime >= nextDisplay)
            {
                nextDisplay = Time.unscaledTime + .1f;
                RefreshDisplay();
            }
        }
        public bool TryTransmit(IXRInteractor hand = null)
        {
            if (!isActiveAndEnabled || transmitting || IsSent) return false;
            if (!ChannelReady)
            {
                effectsVoice?.Play(unavailableClick, .35f);
                Pulse(hand, .08f); RefreshDisplay(); return false;
            }
            transmitting = true; elapsed = 0;
            effectsVoice?.Play(startClick, .55f); Pulse(hand, hapticStrength);
            if (transmissionVoice != null) transmissionVoice.GetComponent<AudioSource>().Play();
            RefreshDisplay(); return true;
        }
        void Complete()
        {
            if (IsSent) return;
            transmitting = false; IsSent = true; CompletionCount++;
            if (transmissionVoice != null) transmissionVoice.GetComponent<AudioSource>().Stop();
            effectsVoice?.Play(sentClick, .65f, 1.12f);
            RefreshDisplay();
            // State is committed before callbacks so a listener cannot start another packet.
            Sent?.Invoke(); signalSent.Invoke();
        }
        public void RefreshDisplay()
        {
            var state = State; displayedState = state; hasDisplay = true;
            if (response != null && response.isActiveAndEnabled && response.HasStarted)
            {
                response.RefreshDisplay(); return;
            }
            bool ready = state != TransmissionState.ChannelUnavailable;
            if (status != null)
            {
                status.enabled = true;
                status.text = state == TransmissionState.Sent ? "СООБЩЕНИЕ ОТПРАВЛЕНО" :
                    state == TransmissionState.Transmitting ? "ПЕРЕДАЧА СООБЩЕНИЯ" :
                    ready ? "КАНАЛ ГОТОВ" : "КАНАЛ НЕДОСТУПЕН";
                status.color = ready ? new Color(.50f, 1, .70f) : new Color(1, .70f, .30f);
            }
            if (detail != null)
                detail.text = state == TransmissionState.Sent ? "ПАКЕТ ПЕРЕДАН / 100%" :
                    state == TransmissionState.Transmitting ? $"ПЕРЕДАНО {Mathf.FloorToInt(Progress * 100):0}% / НЕ ПРЕРЫВАЙТЕ ПИТАНИЕ" :
                    ready ? "НАЖМИТЕ «ОТПРАВИТЬ»" : transmitter == null || !transmitter.HasPower ?
                    "ВОССТАНОВИТЕ ПИТАНИЕ СТАНЦИИ" : !transmitter.IsSolved ?
                    "ВОССТАНОВИТЕ ПЕРЕДАТЧИК" : "НАВЕДИТЕ И ЗАФИКСИРУЙТЕ АНТЕННУ";
            if (message != null) message.text = preparedMessage;
            if (progressFill != null)
            {
                var scale = progressFill.localScale; scale.x = Mathf.Max(.001f, Progress); progressFill.localScale = scale;
            }
            if (indicator != null) indicator.sharedMaterial = ready ? readyMaterial : unavailableMaterial;
        }
        void Pulse(IXRInteractor hand, float strength)
        {
            var player = hand?.transform.GetComponentInParent<HapticImpulsePlayer>();
            if (player != null) player.SendHapticImpulse(strength, hapticSeconds);
        }
    }
}
