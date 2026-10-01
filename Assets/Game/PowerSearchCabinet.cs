using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game
{
    /// <summary>Hand-driven cabinet hinge. The XR handle selects the door; it never toggles itself.</summary>
    public sealed class PowerSearchCabinet : MonoBehaviour
    {
        public Transform hinge;
        public XRSimpleInteractable handle;
        [Range(30f, 150f)] public float maximumOpenAngle = 105f;
        [Min(30f)] public float maximumDegreesPerSecond = 300f;

        public float CurrentAngle { get; private set; }
        public bool IsOpen => CurrentAngle > 70f;

        Transform hand;
        Rigidbody hingeBody;
        float handAngleAtGrab;
        float doorAngleAtGrab;

        void Awake()
        {
            hingeBody = hinge.GetComponent<Rigidbody>();
            if (hingeBody != null)
            {
                hingeBody.isKinematic = true;
                hingeBody.interpolation = RigidbodyInterpolation.Interpolate;
            }
            CurrentAngle = Mathf.Clamp(Mathf.DeltaAngle(0f, hinge.localEulerAngles.y), 0f, maximumOpenAngle);
        }

        void OnEnable()
        {
            if (handle == null) return;
            handle.selectEntered.AddListener(BeginDrag);
            handle.selectExited.AddListener(EndDrag);
        }

        void OnDisable()
        {
            if (handle != null)
            {
                handle.selectEntered.RemoveListener(BeginDrag);
                handle.selectExited.RemoveListener(EndDrag);
            }
            hand = null;
        }

        void BeginDrag(SelectEnterEventArgs args)
        {
            hand = args.interactorObject?.GetAttachTransform(args.interactableObject);
            if (hand == null) return;
            handAngleAtGrab = AngleFromHinge(hand.position);
            doorAngleAtGrab = CurrentAngle;
        }

        void EndDrag(SelectExitEventArgs args) => hand = null;

        void FixedUpdate()
        {
            if (hand == null) return;
            var target = Mathf.Clamp(doorAngleAtGrab + Mathf.DeltaAngle(handAngleAtGrab, AngleFromHinge(hand.position)),
                0f, maximumOpenAngle);
            CurrentAngle = Mathf.MoveTowards(CurrentAngle, target, maximumDegreesPerSecond * Time.fixedDeltaTime);
            var worldRotation = hinge.parent.rotation * Quaternion.Euler(0f, CurrentAngle, 0f);
            if (hingeBody != null) hingeBody.MoveRotation(worldRotation);
            else hinge.rotation = worldRotation;
        }

        float AngleFromHinge(Vector3 worldPoint)
        {
            var point = hinge.parent.InverseTransformPoint(worldPoint) - hinge.localPosition;
            if (point.x * point.x + point.z * point.z < .0025f) return handAngleAtGrab;
            return Mathf.Atan2(-point.z, point.x) * Mathf.Rad2Deg;
        }
    }
}
