using System.Collections.Generic;
using UnityEngine;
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
        [Range(.2f, 2f)] public float remoteDistance = 1f;
        [Range(.05f, .8f)] public float remoteTriggerThreshold = .2f;
        public LayerMask obstructionMask = ~0;
        readonly RaycastHit[] hits = new RaycastHit[64];
        readonly Collider[] originOverlaps = new Collider[24];
        readonly List<IXRInteractable> validTargets = new List<IXRInteractable>();

        public bool canProcess => isActiveAndEnabled;
        public bool RemoteIntent => interactor != null && interactor.activateInput.ReadValue() >= remoteTriggerThreshold &&
            !(teleportInteractor != null && teleportInteractor.isActiveAndEnabled);

        void OnEnable()
        {
            if (interactor == null) return;
            interactor.hoverFilters.Add(this);
            interactor.selectFilters.Add(this);
            interactor.targetFilter = this;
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
                if (interactor.targetFilter == this) interactor.targetFilter = null;
            }
            if (pointer != null) pointer.enabled = false;
        }

        void Update()
        {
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
            return item is XRGrabInteractable && RemoteIntent && distance <= remoteDistance;
        }

        public bool Process(IXRHoverInteractor source, IXRHoverInteractable item) => Allows(item);
        public bool Process(IXRSelectInteractor source, IXRSelectInteractable item) => Allows(item);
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
            if (pointer == null || interactor == null) return;
            pointer.enabled = false;
            if (!RemoteIntent || !interactor.isActiveAndEnabled || interactor.hasSelection) return;
            interactor.GetValidTargets(validTargets);
            foreach (var item in validTargets)
            {
                if (!(item is XRGrabInteractable) || !Allows(item) ||
                    !TryAccessibleSurface(item, out var point, out var distance) || distance <= nearDistance) continue;
                pointer.enabled = true;
                pointer.positionCount = 2;
                pointer.SetPosition(0, palm.position);
                pointer.SetPosition(1, point);
                break;
            }
        }
    }
}
