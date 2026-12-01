using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace LastSignal.Game
{
    /// <summary>Filters the existing XRI near/far interactor, including actual selection eligibility.</summary>
    [DefaultExecutionOrder(-110), DisallowMultipleComponent]
    public sealed class HandGrabPolicy : MonoBehaviour, IXRHoverFilter, IXRSelectFilter, IXRTargetFilter
    {
        public NearFarInteractor interactor;
        public Transform palm, wrist, playerRoot, playerHead;
        public XRRayInteractor teleportInteractor;
        public SphereInteractionCaster nearCaster;
        public CurveInteractionCaster farCaster;
        public LineRenderer pointer;
        [Range(.04f, .2f)] public float nearDistance = .12f;
        [Range(.3f, 4f)] public float remoteDistance = 2.25f;
        [Min(.1f)] public float pullSpeed = 3.5f;
        [Range(0, .25f)] public float arcHeight = .11f;
        [Range(.05f, .8f)] public float remoteTriggerThreshold = .2f;
        public LayerMask obstructionMask = ~0;
        readonly RaycastHit[] hits = new RaycastHit[64];
        readonly Collider[] originOverlaps = new Collider[24];
        readonly List<IXRInteractable> validTargets = new List<IXRInteractable>();
        readonly PullFlight flight = new PullFlight();
        public bool PullInProgress => flight.item != null && !flight.arrived;
        public XRGrabInteractable RemoteTarget { get; private set; }
        bool waitForRelease;

        public bool canProcess => isActiveAndEnabled;
        public bool RemoteIntent => interactor != null && interactor.activateInput.ReadValue() >= remoteTriggerThreshold &&
            !interactor.hasSelection && !waitForRelease &&
            !(teleportInteractor != null && teleportInteractor.isActiveAndEnabled);

        void OnEnable()
        {
            if (interactor == null) return;
            interactor.hoverFilters.Add(this);
            interactor.selectFilters.Add(this);
            interactor.targetFilter = this;
            interactor.selectEntered.AddListener(StartPull);
            interactor.selectExited.AddListener(EndPull);
            Application.onBeforeRender += UpdatePointer;
            if (pointer != null) pointer.enabled = false;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= UpdatePointer;
            if (interactor != null)
            {
                interactor.hoverFilters.Remove(this);
                interactor.selectFilters.Remove(this);
                interactor.selectEntered.RemoveListener(StartPull);
                interactor.selectExited.RemoveListener(EndPull);
                flight.Clear();
                waitForRelease = false;
                if (ReferenceEquals(interactor.targetFilter, this)) interactor.targetFilter = null;
            }
            if (pointer != null) pointer.enabled = false;
        }

        void Update()
        {
            if (waitForRelease && !interactor.selectInput.ReadIsPerformed()) waitForRelease = false;
            if (flight.blocked && flight.item != null)
            {
                waitForRelease = true;
                interactor.interactionManager.SelectExit((IXRSelectInteractor)interactor, flight.item);
            }
            if (nearCaster != null) nearCaster.castRadius = nearDistance;
            // The cast may begin a few cm away from the palm. The filter enforces the exact surface distance.
            if (farCaster != null) farCaster.castDistance = remoteDistance +
                Vector3.Distance(palm.position, farCaster.effectiveCastOrigin.position);
            if (interactor != null) interactor.enableFarCasting = RemoteIntent;
        }

        bool IsHeld(IXRInteractable item) => item is IXRSelectInteractable select && interactor.IsSelecting(select);

        public bool Allows(IXRInteractable item)
        {
            // Acquisition checks must never eject an already selected item or a dragged door.
            if (IsHeld(item)) return true;
            if (!TryAccessibleSurface(item, out var point, out var distance)) return false;
            if (distance <= nearDistance) return true;
            return item is XRGrabInteractable portable && !portable.isSelected && !(portable is TetheredPlug) &&
                RemoteIntent && distance <= remoteDistance;
        }

        public bool Process(IXRHoverInteractor source, IXRHoverInteractable item) => Allows(item);
        public bool Process(IXRSelectInteractor source, IXRSelectInteractable item) => !waitForRelease && Allows(item);

        void StartPull(SelectEnterEventArgs args)
        {
            if (!(args.interactableObject is XRGrabInteractable item)) return;
            float distance = SurfaceDistance(item);
            if (distance <= nearDistance || item is TetheredPlug) return;
            flight.Start(this, item, Mathf.Clamp(distance / pullSpeed, .22f, .8f));
        }

        void EndPull(SelectExitEventArgs args)
        {
            if (ReferenceEquals(args.interactableObject, flight.item)) flight.Clear();
        }

        // Appended after the object's normal grip transformer. Its destination is the same
        // left/right grip pose that XRI uses for near pickup, including a moving hand.
        sealed class PullFlight : IXRGrabTransformer
        {
            public XRGrabInteractable item;
            public bool arrived, blocked;
            public bool canProcess => item != null && !arrived;
            HandGrabPolicy hand;
            Rigidbody body;
            Pose start;
            float began, duration, originalEase;
            public void Start(HandGrabPolicy policy, XRGrabInteractable target, float seconds)
            {
                Clear();
                hand = policy; item = target; duration = seconds; began = Time.time;
                body = target.GetComponent<Rigidbody>();
                start = new Pose(item.transform.position, item.transform.rotation);
                originalEase = item.attachEaseInTime; item.attachEaseInTime = 0;
                item.AddSingleGrabTransformer(this);
            }
            public void Clear()
            {
                if (item != null)
                {
                    item.RemoveSingleGrabTransformer(this);
                    item.attachEaseInTime = originalEase;
                }
                item = null; body = null; blocked = arrived = false;
            }
            public void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase, ref Pose target, ref Vector3 scale)
            {
                float t = Mathf.Clamp01((Time.time - began) / duration);
                float eased = Mathf.SmoothStep(0, 1, t);
                Vector3 next = Vector3.Lerp(start.position, target.position, eased) +
                    Vector3.up * (4 * eased * (1 - eased) * hand.arcHeight);
                var current = grab.transform.position;
                var step = next - current;
                if (!blocked && body != null && step.sqrMagnitude > .000001f &&
                    body.SweepTest(step.normalized, out var hit, step.magnitude, QueryTriggerInteraction.Ignore) &&
                    !hand.IsIgnored(hit.collider, grab)) blocked = true;
                if (!blocked && (!hand.ClearSegment(current, next, grab) ||
                    !hand.ClearSegment(hand.palm.position, current, grab))) blocked = true;
                target = blocked ? new Pose(current, grab.transform.rotation) :
                    new Pose(next, Quaternion.Slerp(start.rotation, target.rotation, eased));
                arrived = !blocked && t >= 1;
            }
            public void OnLink(XRGrabInteractable grab) { }
            public void OnUnlink(XRGrabInteractable grab) { }
            public void OnGrab(XRGrabInteractable grab) { }
            public void OnGrabCountChanged(XRGrabInteractable grab, Pose pose, Vector3 scale) { }
        }
        public void Link(IXRInteractor source) { }
        public void Unlink(IXRInteractor source) { }
        public void Process(IXRInteractor source, List<IXRInteractable> targets, List<IXRInteractable> results)
        {
            results.Clear();
            foreach (var target in targets) if (Allows(target)) results.Add(target);
            // No centre-distance bias for large items. NearFar evaluates filtered near targets before far targets.
            for (int i = 1; i < results.Count; i++)
            {
                var item = results[i]; float distance = SurfaceDistance(item); int j = i - 1;
                while (j >= 0 && SurfaceDistance(results[j]) > distance) { results[j + 1] = results[j]; j--; }
                results[j + 1] = item;
            }
        }

        public float SurfaceDistance(IXRInteractable item)
        {
            float best = float.PositiveInfinity;
            foreach (var col in item.colliders)
                if (col != null && col.enabled && col.gameObject.activeInHierarchy)
                    best = Mathf.Min(best, Vector3.Distance(palm.position, col.ClosestPoint(palm.position)));
            return best;
        }

        public bool TryAccessibleSurface(IXRInteractable item, out Vector3 point, out float distance)
        {
            point = palm.position; distance = float.PositiveInfinity;
            // Tracked hands can physically move through virtual geometry. Reject acquisition if the
            // hand has reached the far side of a wall/closed door, even when the target is now next to it.
            if (playerHead != null && !ClearSegment(playerHead.position, palm.position, item)) return false;
            foreach (var col in item.colliders)
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                var closest = col.ClosestPoint(palm.position);
                float d = Vector3.Distance(palm.position, closest);
                if (d >= distance || d > remoteDistance) continue;
                if (!ClearSegment(palm.position, closest, item)) continue;
                // The wrist must also be outside intervening geometry. This rejects reaching the palm through a thin door.
                if (!ClearSegment(wrist != null ? wrist.position : transform.parent.position, closest, item)) continue;
                point = closest; distance = d;
            }
            return !float.IsPositiveInfinity(distance);
        }

        bool IsIgnored(Collider col, IXRInteractable target)
        {
            if (playerRoot != null && col.transform.IsChildOf(playerRoot)) return true;
            foreach (var own in target.colliders) if (col == own) return true;
            return false;
        }

        bool ClearSegment(Vector3 from, Vector3 to, IXRInteractable target)
        {
            // Raycasts alone don't report a collider containing their origin.
            int overlaps = Physics.OverlapSphereNonAlloc(from, .004f, originOverlaps, obstructionMask, QueryTriggerInteraction.Ignore);
            if (overlaps == originOverlaps.Length) return false;
            for (int i = 0; i < overlaps; i++) if (!IsIgnored(originOverlaps[i], target)) return false;
            var delta = to - from; float length = delta.magnitude;
            if (length < .001f) return true;
            int count = Physics.RaycastNonAlloc(from, delta / length, hits, length + .001f, obstructionMask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++) if (!IsIgnored(hits[i].collider, target)) return false;
            return true;
        }

        void LateUpdate() => UpdatePointer();
        [BeforeRenderOrder(102)]
        void UpdatePointer()
        {
            RemoteTarget = null;
            if (pointer == null || interactor == null) return;
            pointer.enabled = false;
            if (!RemoteIntent || !interactor.isActiveAndEnabled || interactor.hasSelection) return;
            interactor.GetValidTargets(validTargets);
            foreach (var item in validTargets)
            {
                if (!TryAccessibleSurface(item, out var point, out var distance)) continue;
                if (distance <= nearDistance) break;
                if (!(item is XRGrabInteractable grab) || !Allows(item) || !grab.IsSelectableBy((IXRSelectInteractor)interactor)) continue;
                RemoteTarget = grab;
                pointer.enabled = true;
                pointer.positionCount = 19;
                pointer.SetPosition(0, palm.position);
                var aim = Quaternion.LookRotation((point - palm.position).normalized);
                float radius = Mathf.Clamp(distance * .012f, .012f, .026f);
                point = Vector3.MoveTowards(point, palm.position, .008f);
                for (int i = 0; i < 18; i++)
                {
                    float a = (i % 17) * (Mathf.PI * 2 / 17);
                    pointer.SetPosition(i + 1, point + aim * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius);
                }
                break;
            }
        }
    }
}
