using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game
{
    /// <summary>Choose the glove grip before XRI captures its grab transformer offset.</summary>
    public sealed class FlashlightGrabInteractable : XRGrabInteractable
    {
        public Vector3 leftGripEuler = new Vector3(0, 0, 90);
        public Vector3 rightGripEuler = new Vector3(0, 0, -90);
        // Contact point on the 29 mm grip radius, plus 5 mm glove clearance.
        public Vector3 leftGripPosition = new Vector3(-.034f, 0, -.028f);
        public Vector3 rightGripPosition = new Vector3(.034f, 0, -.028f);

        protected override void OnSelectEntering(SelectEnterEventArgs args)
        {
            // Restore free physics before XRI caches the settings used on Drop.
            var body = GetComponent<Rigidbody>(); body.isKinematic = false; body.useGravity = true;
            foreach (var collider in colliders) if (collider != null) collider.isTrigger = false;
            var alignment = args.interactorObject.transform.parent?.GetComponentInChildren<ControllerHandAlignment>();
            if (attachTransform != null)
            {
                bool left = alignment != null && alignment.leftHand;
                attachTransform.localPosition = left ? leftGripPosition : rightGripPosition;
                attachTransform.localRotation = Quaternion.Euler(left ? leftGripEuler : rightGripEuler);
            }
            base.OnSelectEntering(args);
        }
    }
}
