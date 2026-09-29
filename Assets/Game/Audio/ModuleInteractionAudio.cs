using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game.Audio
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class ModuleInteractionAudio : MonoBehaviour
    {
        public StationAudioVoice voice;
        public AudioClip grab, release;
        public AudioClip[] impacts;
        private XRGrabInteractable interactable;
        private float nextImpact;

        private void Awake() => interactable = GetComponent<XRGrabInteractable>();
        private void OnEnable()
        {
            interactable.selectEntered.AddListener(OnGrab);
            interactable.selectExited.AddListener(OnRelease);
            nextImpact = Time.time + 1;
        }
        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(OnGrab);
            interactable.selectExited.RemoveListener(OnRelease);
        }
        private void OnGrab(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            voice.Play(grab, .7f);
        }
        private void OnRelease(SelectExitEventArgs args)
        {
            if (args.isCanceled || args.interactorObject is XRSocketInteractor) return;
            voice.Play(release, .55f);
        }
        private void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (Time.time < nextImpact || speed < .18f || interactable.isSelected || !interactable.enabled || impacts.Length == 0) return;
            nextImpact = Time.time + .22f;
            voice.Play(impacts[Random.Range(0, impacts.Length)], Mathf.Lerp(.15f, .8f, Mathf.Clamp01(speed / 3f)), Random.Range(.94f, 1.05f));
        }
    }
}
