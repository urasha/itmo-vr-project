using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>Fixed mechanism driven by orbital hand motion. XRI never translates its body.</summary>
    public sealed class StationRotaryControl : XRSimpleInteractable, IXRSelectFilter, IXRHoverFilter
    {
        public AntennaPuzzle puzzle;
        public bool isLatch;
        public Vector3 localAxis = Vector3.forward;
        public float minimumAngle = -120, maximumAngle = 120, initialAngle = -75;
        [Range(.1f, 2)] public float sensitivity = 1;
        [Min(.005f)] public float minimumGrabRadius = .045f;
        public Transform leftContact, rightContact, grip;
        public float Angle { get; private set; }
        public IXRSelectInteractor Hand => interactorsSelecting.Count == 0 ? null : interactorsSelecting[0];
        public bool canProcess => isActiveAndEnabled;
        Quaternion home = Quaternion.identity;
        Vector3 previousDirection;
        bool hasDirection;

        protected override void Awake() { base.Awake(); ApplyAngle(initialAngle); }
        public void PreviewInitial() { if (!Application.isPlaying) ApplyAngle(initialAngle); }
        protected override void OnEnable() { base.OnEnable(); selectFilters.Add(this); hoverFilters.Add(this); }
        protected override void OnDisable()
        {
            selectFilters.Remove(this); hoverFilters.Remove(this); hasDirection = false; base.OnDisable();
        }
        public bool Process(IXRSelectInteractor hand, IXRSelectInteractable item) => Near(hand);
        public bool Process(IXRHoverInteractor hand, IXRHoverInteractable item) => Near(hand);
        bool Near(IXRInteractor hand)
        {
            if (hand is XRSocketInteractor) return false;
            if (hand is IXRSelectInteractor selected && selected.IsSelecting(this)) return true;
            var policy = hand.transform.GetComponent<HandGrabPolicy>();
            return policy != null ? policy.SurfaceDistance(this) <= policy.nearDistance : hand is XRDirectInteractor;
        }
        public Transform Contact(IXRInteractor hand)
        {
            var alignment = hand.transform.parent != null ? hand.transform.parent.GetComponentInChildren<ControllerHandAlignment>() : null;
            return alignment != null && alignment.leftHand ? leftContact : rightContact;
        }
        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            // A new grab always establishes a new baseline. The stored angle never jumps.
            hasDirection = ReadDirection(args.interactorObject, out previousDirection);
            puzzle?.Pulse(args.interactorObject, .10f);
        }
        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args); hasDirection = false;
            if (isLatch) ApplyAngle(puzzle.IsLocked ? minimumAngle : maximumAngle);
        }
        bool ReadDirection(IXRInteractor hand, out Vector3 direction)
        {
            // Parent frame is fixed; using the rotating pivot frame would feed back its own motion.
            var delta = hand.GetAttachTransform(this).position - transform.position;
            delta = transform.parent != null ? transform.parent.InverseTransformDirection(delta) : delta;
            delta = Quaternion.Inverse(home) * delta;
            direction = Vector3.ProjectOnPlane(delta, localAxis.normalized);
            if (direction.sqrMagnitude < minimumGrabRadius * minimumGrabRadius) return false;
            direction.Normalize(); return true;
        }
        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic || Hand == null) return;
            if (!ReadDirection(Hand, out var direction)) { hasDirection = false; return; }
            if (!hasDirection) { previousDirection = direction; hasDirection = true; return; }
            float delta = Vector3.SignedAngle(previousDirection, direction, localAxis) * sensitivity;
            previousDirection = direction;
            // Consume movement while blocked/at a stop; reversing or unlocking has no accumulated wind-up.
            if (puzzle == null || puzzle.IsSolved || (!isLatch && !puzzle.CanRotate)) return;
            float before = Angle; ApplyAngle(Angle + delta);
            if (isLatch)
            {
                float travel = Mathf.InverseLerp(minimumAngle, maximumAngle, Angle);
                if (puzzle.IsLocked && travel >= .82f) { puzzle.SetGuiding(true, Hand); ApplyAngle(maximumAngle); }
                else if (!puzzle.IsLocked && travel <= .18f) { puzzle.SetGuiding(false, Hand); ApplyAngle(minimumAngle); }
            }
            else puzzle.Moved(Angle - before, Hand);
        }
        void ApplyAngle(float angle)
        {
            Angle = Mathf.Clamp(angle, minimumAngle, maximumAngle);
            transform.localRotation = home * Quaternion.AngleAxis(Angle, localAxis.normalized);
        }
    }
}
