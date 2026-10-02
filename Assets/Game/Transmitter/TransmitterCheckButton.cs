using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    public sealed class TransmitterCheckButton : XRSimpleInteractable
    {
        public Transform pressPlane;
        public override Transform GetAttachTransform(IXRInteractor interactor) => pressPlane != null ? pressPlane : transform;
    }
}
