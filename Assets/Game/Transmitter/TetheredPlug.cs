using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>One physical plug, release-to-seat occupancy and a recoverable fixed cable end.</summary>
    public sealed class TetheredPlug : XRGrabInteractable, IXRSelectFilter, IXRHoverFilter
    {
        public TransmitterLine line;
        public TransmitterPuzzle puzzle;
        public Transform cableAnchor, cableEnd, tip, home;
        public TransmitterPort initialPort;
        [Range(.5f, 2f)] public float cableLength = 1.15f;
        public float seatSeconds = .14f;
        public Vector3 leftGripPosition = new Vector3(-.028f, 0, -.015f);
        public Vector3 rightGripPosition = new Vector3(.028f, 0, -.015f);
        public TransmitterPort Port { get; private set; }
        public bool Seating { get; private set; }
        public int RecoveryCount { get; private set; }
        public bool canProcess => isActiveAndEnabled;
        Rigidbody body;
        IXRInteractor lastHand;
        Coroutine release;
        float lostSince;

        protected override void Awake() { base.Awake(); body = GetComponent<Rigidbody>(); }
        protected override void OnEnable()
        {
            base.OnEnable(); selectFilters.Add(this); hoverFilters.Add(this);
        }
        protected override void OnDisable()
        {
            selectFilters.Remove(this); hoverFilters.Remove(this);
            StopAllCoroutines(); release = null; Seating = false;
            base.OnDisable();
        }
        void Start()
        {
            if (initialPort != null) SeatInitial(initialPort);
        }
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Near(interactor);
        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Near(interactor);
        bool Near(IXRInteractor interactor)
        {
            if (interactor is XRSocketInteractor) return false;
            if (interactor is IXRSelectInteractor selecting && selecting.IsSelecting(this)) return true;
            var policy = interactor.transform.GetComponent<HandGrabPolicy>();
            return policy != null ? policy.SurfaceDistance(this) <= policy.nearDistance : interactor is XRDirectInteractor;
        }
        protected override void OnSelectEntering(SelectEnterEventArgs args)
        {
            if (release != null) { StopCoroutine(release); release = null; }
            Seating = false; Detach(args.interactorObject);
            body.isKinematic = false; body.useGravity = true;
            var alignment = args.interactorObject.transform.GetComponentInParent<ControllerHandAlignment>();
            if (alignment == null) alignment = args.interactorObject.transform.parent != null ? args.interactorObject.transform.parent.GetComponentInChildren<ControllerHandAlignment>() : null;
            bool left = alignment != null && alignment.leftHand;
            attachTransform.localPosition = left ? leftGripPosition : rightGripPosition;
            attachTransform.localRotation = Quaternion.Euler(0, 0, left ? 90 : -90);
            lastHand = args.interactorObject;
            base.OnSelectEntering(args);
        }
        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if (!isSelected && isActiveAndEnabled) release = StartCoroutine(Released());
        }
        IEnumerator Released()
        {
            // XRI finishes its delayed Detach before this component changes body physics.
            yield return new WaitForFixedUpdate(); yield return null;
            if (isSelected) yield break;
            TransmitterPort closest = null; float distance = float.PositiveInfinity;
            foreach (var port in puzzle.ports)
            {
                float d = Vector3.Distance(tip.position, port.seat.position + port.seat.forward * tip.localPosition.z);
                if (d <= port.snapRadius && d < distance) { closest = port; distance = d; }
            }
            if (closest != null)
            {
                if (closest.Occupant != null) puzzle.OccupiedNotice(closest);
                else if (CanReach(closest)) yield return Seat(closest);
            }
            release = null;
        }
        bool CanReach(TransmitterPort port) => Vector3.Distance(cableAnchor.position,
            port.seat.TransformPoint(cableEnd.localPosition)) <= cableLength;
        IEnumerator Seat(TransmitterPort port)
        {
            if (isSelected || port.Occupant != null || !CanReach(port)) yield break;
            Port = port; port.Occupant = this; Seating = true;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            body.isKinematic = true; body.useGravity = false;
            var position = transform.position; var rotation = transform.rotation;
            for (float elapsed = 0; elapsed < seatSeconds; elapsed += Time.deltaTime)
            {
                if (isSelected || Port != port) yield break;
                float t = Mathf.SmoothStep(0, 1, elapsed / seatSeconds);
                transform.SetPositionAndRotation(Vector3.Lerp(position, port.seat.position, t), Quaternion.Slerp(rotation, port.seat.rotation, t));
                yield return null;
            }
            transform.SetPositionAndRotation(port.seat.position, port.seat.rotation);
            body.position = transform.position; body.rotation = transform.rotation;
            Seating = false; puzzle.ConnectionChanged(port, lastHand, true);
        }
        public void SeatInitial(TransmitterPort port)
        {
            if (port.Occupant != null || isSelected) return;
            Port = port; port.Occupant = this; body.isKinematic = true; body.useGravity = false;
            transform.SetPositionAndRotation(port.seat.position, port.seat.rotation);
            body.position = transform.position; body.rotation = transform.rotation;
        }
        void Detach(IXRInteractor hand)
        {
            if (Port == null) return;
            var previous = Port; if (previous.Occupant == this) previous.Occupant = null;
            Port = null; puzzle.ConnectionChanged(previous, hand, false);
        }
        void FixedUpdate()
        {
            if (body == null || cableAnchor == null || isSelected || Port != null || Seating) { lostSince = 0; return; }
            Vector3 endOffset = body.rotation * cableEnd.localPosition;
            var offset = body.position + endOffset - cableAnchor.position;
            if (offset.magnitude > cableLength)
            {
                body.position = cableAnchor.position + offset.normalized * cableLength - endOffset;
                float outward = Vector3.Dot(body.linearVelocity, offset.normalized);
                if (outward > 0) body.linearVelocity -= offset.normalized * outward;
            }
            // A dropped connector is brought back onto this bench, never duplicated or taken from a hand.
            if (body.position.y < .35f || puzzle.transform.InverseTransformPoint(body.position).z > -.07f || !float.IsFinite(body.position.x))
            {
                if (lostSince == 0) lostSince = Time.time;
                if (Time.time - lostSince > 1) Recover();
            }
            else lostSince = 0;
        }
        public bool Recover()
        {
            if (isSelected || Port != null || Seating) return false;
            if (release != null) { StopCoroutine(release); release = null; }
            body.isKinematic = false; body.useGravity = true;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(home.position, home.rotation); body.position = home.position; body.rotation = home.rotation;
            lostSince = 0; RecoveryCount++; return true;
        }
    }
}
