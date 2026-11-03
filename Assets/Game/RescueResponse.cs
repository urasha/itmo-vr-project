using System;
using LastSignal.Game.Audio;
using UnityEngine;
using UnityEngine.Events;

namespace LastSignal.Game
{
    /// <summary>Local, one-time rescue acknowledgement after the outgoing packet, without a camera cut.</summary>
    [DisallowMultipleComponent]
    public sealed class RescueResponse : MonoBehaviour
    {
        public enum ResponseState { Inactive, AwaitingReply, Receiving, Complete }
        public SignalTransmission transmission;
        [Min(0)] public float replyDelaySeconds = 2.5f;
        [Min(.1f)] public float minimumReadingSeconds = 10;
        [TextArea(4, 7)] public string replyText = "Станция, это спасательный центр.\nВаш сигнал принят. Координаты подтверждены.\nСпасательная группа уже в пути.\nОставайтесь у пульта связи. Мы вас слышим.";
        public StationAudioVoice replyVoice;
        public AudioClip spokenReply, incomingCue;
        public UnityEvent rescueConfirmed = new UnityEvent();
        public event Action Completed;

        public ResponseState State { get; private set; }
        public bool HasStarted => State != ResponseState.Inactive;
        public bool IsComplete => State == ResponseState.Complete;
        public int CompletionCount { get; private set; }
        public int ReplyPlaybackCount { get; private set; }
        public float Elapsed => elapsed;
        public float ReplyDuration => Mathf.Max(Mathf.Max(.1f, minimumReadingSeconds),
            spokenReply != null ? spokenReply.length : 0);
        float elapsed;
        int resumeSample;
        AudioSource Source => replyVoice != null ? replyVoice.GetComponent<AudioSource>() : null;

        void OnEnable()
        {
            if (transmission != null) transmission.Sent += OnSent;
            if (State == ResponseState.Receiving) PlayReply(false);
            // A late enable may catch up to an already sent packet, but never restart a reply.
            if (!HasStarted) Begin();
            RefreshDisplay();
        }
        void OnDisable()
        {
            if (transmission != null) transmission.Sent -= OnSent;
            var source = Source;
            if (source != null)
            {
                if (State == ResponseState.Receiving) resumeSample = source.timeSamples;
                source.Stop();
            }
        }
        void OnSent() => Begin();
        public bool Begin()
        {
            if (!isActiveAndEnabled || HasStarted || transmission == null || !transmission.IsSent) return false;
            State = ResponseState.AwaitingReply; elapsed = 0; RefreshDisplay(); return true;
        }
        void Update()
        {
            if (State != ResponseState.AwaitingReply && State != ResponseState.Receiving) return;
            elapsed += Time.deltaTime;
            if (State == ResponseState.AwaitingReply && elapsed >= Mathf.Max(0, replyDelaySeconds))
            {
                State = ResponseState.Receiving; elapsed = 0;
                transmission.effectsVoice?.Play(incomingCue, .5f, 1.25f);
                PlayReply(true); RefreshDisplay();
            }
            else if (State == ResponseState.Receiving && elapsed >= ReplyDuration)
            {
                State = ResponseState.Complete; CompletionCount++;
                RefreshDisplay();
                // Commit before callbacks; repeated sends/enables cannot finish the game twice.
                Completed?.Invoke(); rescueConfirmed.Invoke();
            }
        }
        void PlayReply(bool firstPlayback)
        {
            var source = Source;
            if (source == null || spokenReply == null) return;
            source.clip = spokenReply; source.loop = false; source.pitch = 1;
            source.timeSamples = firstPlayback ? 0 : Mathf.Clamp(resumeSample, 0, spokenReply.samples - 1);
            source.Play();
            if (firstPlayback) ReplyPlaybackCount++;
        }
        public void RefreshDisplay()
        {
            if (!HasStarted || transmission == null) return;
            if (transmission.status != null)
            {
                transmission.status.enabled = true;
                transmission.status.text = State == ResponseState.AwaitingReply ? "СООБЩЕНИЕ ОТПРАВЛЕНО" :
                    IsComplete ? "СИГНАЛ ПРИНЯТ" : "ВХОДЯЩЕЕ СООБЩЕНИЕ";
                transmission.status.color = new Color(.50f, 1, .70f);
            }
            if (transmission.detail != null)
                transmission.detail.text = State == ResponseState.AwaitingReply ? "ОЖИДАНИЕ ОТВЕТА СПАСАТЕЛЕЙ" :
                    IsComplete ? "ПОМОЩЬ В ПУТИ / ЗАДАЧА ВЫПОЛНЕНА" : "ОТВЕТ СПАСАТЕЛЬНОГО ЦЕНТРА";
            if (transmission.message != null)
                transmission.message.text = State == ResponseState.AwaitingReply ?
                    "Аварийный пакет отправлен.\nОжидаем подтверждение приёма." : replyText;
            if (transmission.progressFill != null)
            {
                var scale = transmission.progressFill.localScale; scale.x = 1; transmission.progressFill.localScale = scale;
            }
            if (transmission.indicator != null) transmission.indicator.sharedMaterial = transmission.readyMaterial;
        }
    }
}
