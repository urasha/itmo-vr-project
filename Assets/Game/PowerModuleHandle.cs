using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace LastSignal.Game
{
    /// <summary>Hand contact belongs to the handle; socket seating still uses the module's original origin.</summary>
    public sealed class PowerModuleHandle : XRBaseGrabTransformer
    {
        public Transform leftContact, rightContact;
        public Transform Contact(IXRSelectInteractor hand)
        {
            var alignment = hand.transform.parent != null ? hand.transform.parent.GetComponentInChildren<ControllerHandAlignment>() : null;
            return alignment != null && alignment.leftHand ? leftContact : rightContact;
        }
        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase, ref Pose pose, ref Vector3 scale)
        {
            if (grab.interactorsSelecting.Count != 1 || grab.interactorsSelecting[0] is XRSocketInteractor) return;
            var hand = grab.interactorsSelecting[0]; var contact = Contact(hand);
            if (contact == null) return;
            var anchor = hand.GetAttachTransform(grab);
            pose.rotation = anchor.rotation * Quaternion.Inverse(contact.localRotation);
            pose.position = anchor.position - pose.rotation * Vector3.Scale(contact.localPosition, grab.transform.localScale);
        }
    }
}
