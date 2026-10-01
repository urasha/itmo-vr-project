using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace LastSignal.Game
{
    [DisallowMultipleComponent]
    public sealed class HandheldFlashlight : MonoBehaviour, IXRSelectFilter
    {
        public XRGrabInteractable grab;
        public Rigidbody body;
        public Light beam;
        public Renderer lens;
        public Material onLens, offLens;
        public Audio.StationAudioVoice switchVoice;
        public AudioClip switchOn, switchOff;
        public Transform home, sceneParent, playerHead;
        public XRSimpleInteractable recoveryButton;
        public Bounds playableBounds = new Bounds(new Vector3(1, 2.5f, -2.5f), new Vector3(9.6f, 5.8f, 10.6f));
        public bool startOn = true;
        [Range(.05f, 1)] public float recoveryHapticAmplitude = .25f;
        public float recoveryHapticSeconds = .07f;
        public float unattendedGroundSeconds = 25, unattendedDistance = 3;
        public bool enableBeamShadows;
        public bool IsOn { get; private set; }
        public int RecoveryCount { get; private set; }
        public bool ReleasePending => releaseRoutine != null;
        public bool canProcess => isActiveAndEnabled;
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => !(interactor is XRSocketInteractor);

        Coroutine releaseRoutine;
        float grabbedAt, nextLostCheck, idleSince = -1;

        void Awake() => SetOn(startOn);
        void OnEnable()
        {
            grab.selectEntered.AddListener(PickedUp); grab.selectExited.AddListener(Released);
            grab.activated.AddListener(Activated);
            grab.selectFilters.Add(this);
            if (recoveryButton != null) recoveryButton.selectEntered.AddListener(ManualRecovery);
        }
        void OnDisable()
        {
            grab.selectEntered.RemoveListener(PickedUp); grab.selectExited.RemoveListener(Released);
            grab.activated.RemoveListener(Activated);
            grab.selectFilters.Remove(this);
            if (recoveryButton != null) recoveryButton.selectEntered.RemoveListener(ManualRecovery);
            StopAllCoroutines(); releaseRoutine = null;
        }
        void PickedUp(SelectEnterEventArgs args)
        {
            if (releaseRoutine != null) { StopCoroutine(releaseRoutine); releaseRoutine = null; }
            idleSince = -1; grabbedAt = Time.unscaledTime;
            transform.SetParent(sceneParent, true); // XRI owns held-body settings until it finishes Drop.
        }
        void Released(SelectExitEventArgs args)
        {
            if (releaseRoutine != null) StopCoroutine(releaseRoutine);
            releaseRoutine = StartCoroutine(FinishRelease());
        }
        IEnumerator FinishRelease()
        {
            // Wait for XRI's detach physics and possible same-frame hand transfer before capturing.
            // XRI finalizes detach in LateUpdate. Cross two frame boundaries before restoring physics,
            // including a frame with a large delta (e.g. headset stall or an Editor capture).
            yield return null; yield return null; yield return new WaitForFixedUpdate(); releaseRoutine = null;
            if (grab.isSelected) yield break;
            body.isKinematic = false; body.useGravity = true;
        }
        void Activated(ActivateEventArgs args)
        {
            if (!grab.isSelected || args.interactorObject is XRSocketInteractor || Time.unscaledTime - grabbedAt < .20f) return;
            SetOn(!IsOn, true);
        }
        public void SetOn(bool value, bool playSound = false)
        {
            bool changed = value != IsOn;
            IsOn = value;
            if (beam != null) { beam.enabled = value; beam.shadows = enableBeamShadows ? LightShadows.Hard : LightShadows.None; }
            if (lens != null) lens.sharedMaterial = value ? onLens : offLens;
            if (changed && playSound && switchVoice != null) switchVoice.Play(value ? switchOn : switchOff);
        }
        void ManualRecovery(SelectEnterEventArgs args) { if (TryRecover()) Haptic(args.interactorObject); }
        public bool TryRecover()
        {
            if (grab.isSelected || releaseRoutine != null) return false;
            if (home == null) return false;
            RecoveryCount++; idleSince = -1;
            // This moves the single existing object. It never instantiates a replacement.
            transform.SetParent(sceneParent, true); StopBody();
            transform.SetPositionAndRotation(home.position, home.rotation); body.position = home.position; body.rotation = home.rotation;
            body.isKinematic = false; body.useGravity = true;
            return true;
        }
        void StopBody()
        {
            if (body.isKinematic) body.isKinematic = false;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
        }
        void Haptic(IXRInteractor hand)
        {
            var controller = hand?.transform.GetComponentInParent<HapticImpulsePlayer>();
            controller?.SendHapticImpulse(recoveryHapticAmplitude, recoveryHapticSeconds);
        }
        void Update()
        {
            if (Time.unscaledTime < nextLostCheck) return;
            nextLostCheck = Time.unscaledTime + .5f;
            if (grab.isSelected || releaseRoutine != null) { idleSince = -1; return; }
            if (!playableBounds.Contains(transform.position)) { TryRecover(); return; }
            // Recover an abandoned torch on the lower room floor, to the single start stand.
            bool abandoned = playerHead != null && transform.position.y < .14f &&
                Vector3.Distance(playerHead.position, transform.position) > unattendedDistance && body.linearVelocity.sqrMagnitude < .0225f;
            if (!abandoned) idleSince = -1;
            else if (idleSince < 0) idleSince = Time.unscaledTime;
            else if (Time.unscaledTime - idleSince > unattendedGroundSeconds) TryRecover();
        }
    }
}
