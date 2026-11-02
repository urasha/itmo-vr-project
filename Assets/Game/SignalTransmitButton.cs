using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>Physical console button: near controller selection or direct finger poke only.</summary>
    public sealed class SignalTransmitButton : XRSimpleInteractable, IXRSelectFilter, IXRHoverFilter
    {
        public Transform pressPlane;
        public bool canProcess => isActiveAndEnabled;
        public override Transform GetAttachTransform(IXRInteractor interactor) => pressPlane != null ? pressPlane : transform;
        protected override void OnEnable() { base.OnEnable(); selectFilters.Add(this); hoverFilters.Add(this); }
        protected override void OnDisable() { selectFilters.Remove(this); hoverFilters.Remove(this); base.OnDisable(); }
        public bool Process(IXRSelectInteractor hand, IXRSelectInteractable item) => Near(hand);
        public bool Process(IXRHoverInteractor hand, IXRHoverInteractable item) => Near(hand);
        bool Near(IXRInteractor hand)
        {
            if (hand is XRSocketInteractor) return false;
            if (hand is IXRSelectInteractor selected && selected.IsSelecting(this)) return true;
            var policy = hand.transform.GetComponent<HandGrabPolicy>();
            return policy != null ? policy.SurfaceDistance(this) <= policy.nearDistance :
                hand is XRDirectInteractor || hand is XRPokeInteractor;
        }
    }
}
