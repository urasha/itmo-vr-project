using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace LastSignal.Game
{
    /// <summary>Runs after XRI's normal grab pose, so the tether limits the requested pose rather than fighting tracking.</summary>
    public sealed class CableLengthGrabTransformer : XRBaseGrabTransformer
    {
        public TetheredPlug plug;
        [Range(.14f, .20f)] public float faceClearance = .16f;
        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase, ref Pose pose, ref Vector3 scale)
        {
            // Project into both the tether sphere and the accessible side of the service face.
            // This also stops a tracked kinematic plug being pushed through the rack into an unreachable space.
            Vector3 outward = -plug.puzzle.transform.forward;
            for (int i = 0; i < 3; i++)
            {
                float clearance = Vector3.Dot(pose.position - plug.puzzle.transform.position, outward);
                if (clearance < faceClearance) pose.position += outward * (faceClearance - clearance);
                Vector3 end = pose.position + pose.rotation * plug.cableEnd.localPosition;
                Vector3 offset = end - plug.cableAnchor.position;
                if (offset.sqrMagnitude > plug.cableLength * plug.cableLength)
                    pose.position += plug.cableAnchor.position + offset.normalized * plug.cableLength - end;
            }
        }
    }
}
