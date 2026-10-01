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

        protected override void OnSelectEntering(SelectEnterEventArgs args)
        {
            // A worn item is kinematic with trigger colliders. Restore its free state BEFORE XRI
            // caches the original body settings, so its later Drop cannot restore a frozen belt body.
            var body = GetComponent<Rigidbody>(); body.isKinematic = false; body.useGravity = true;
            foreach (var collider in colliders) if (collider != null) collider.isTrigger = false;
            var alignment = args.interactorObject.transform.parent?.GetComponentInChildren<ControllerHandAlignment>();
            if (attachTransform != null)
                attachTransform.localRotation = Quaternion.Euler(alignment != null && alignment.leftHand ? leftGripEuler : rightGripEuler);
            base.OnSelectEntering(args);
        }
    }
}
