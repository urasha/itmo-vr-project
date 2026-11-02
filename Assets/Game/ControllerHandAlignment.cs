using UnityEngine;
using UnityEngine.InputSystem;

namespace LastSignal.Game
{
    /// <summary>Visual calibration in metres. Never changes the tracked controller or XR Origin.</summary>
    [ExecuteAlways, DefaultExecutionOrder(-29984)]
    public sealed class ControllerHandAlignment : MonoBehaviour
    {
        public bool leftHand;
        public Transform model, wrist, palmAnchor;
        [Min(.01f)] public float sourceWristToMiddleTip = 6.2928f;
        [Range(.15f, .25f)] public float handLength = .195f;
        public Vector3 wristOffset = new Vector3(0, 0, -.075f);
        public Vector3 visualEulerOffset;
        public bool mirrorLeftModel = true;
        public Vector3 modelEulerOffset = new Vector3(90, 0, 0);
        public Vector3 palmLocalPosition = new Vector3(0, -.014f, .075f);
        public Vector3 palmLocalEuler;

        InputAction gripPosition, gripRotation, isTracked;

        void OnEnable()
        {
            ApplyCalibration();
            if (!Application.isPlaying) return;
            var usage = leftHand ? "LeftHand" : "RightHand";
            gripPosition = new InputAction("Glove grip position", InputActionType.Value, "<XRController>{" + usage + "}/devicePosition");
            gripRotation = new InputAction("Glove grip rotation", InputActionType.Value, "<XRController>{" + usage + "}/deviceRotation");
            isTracked = new InputAction("Glove tracked", InputActionType.Button, "<XRController>{" + usage + "}/isTracked");
            gripPosition.Enable(); gripRotation.Enable(); isTracked.Enable();
            Application.onBeforeRender += UpdatePose;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= UpdatePose;
            gripPosition?.Dispose(); gripRotation?.Dispose(); isTracked?.Dispose();
            gripPosition = gripRotation = isTracked = null;
        }

        void OnValidate() => ApplyCalibration();
        void Update() => UpdatePose();

        public void ApplyCalibration()
        {
            if (model != null && wrist != null)
            {
                float scale = handLength / Mathf.Max(.01f, sourceWristToMiddleTip);
                model.localScale = new Vector3(leftHand && mirrorLeftModel ? -scale : scale, scale, scale);
                model.localRotation = Quaternion.Euler(modelEulerOffset);
                model.localPosition = Vector3.zero;
                model.localPosition = -transform.InverseTransformPoint(wrist.position);
            }
            if (palmAnchor != null)
            {
                palmAnchor.localPosition = palmLocalPosition;
                palmAnchor.localRotation = Quaternion.Euler(palmLocalEuler);
            }
            UpdatePose();
        }

        [BeforeRenderOrder(99)]
        void UpdatePose()
        {
            var controller = transform.parent;
            if (controller == null) return;
            // Starter Assets tracks pointer/aim first. Read the separate OpenXR grip pose for the glove.
            // With no device (Editor), preview the offsets relative to the existing controller pose.
            if (Application.isPlaying && isTracked != null && isTracked.ReadValue<float>() > .5f)
            {
                var trackingSpace = controller.parent;
                var rotation = gripRotation.ReadValue<Quaternion>();
                if (Quaternion.Dot(rotation, rotation) > .5f)
                {
                    var worldRotation = trackingSpace.rotation * rotation;
                    transform.SetPositionAndRotation(trackingSpace.TransformPoint(gripPosition.ReadValue<Vector3>()) +
                        worldRotation * wristOffset, worldRotation * Quaternion.Euler(visualEulerOffset));
                    return;
                }
            }
            transform.localPosition = wristOffset;
            transform.localRotation = Quaternion.Euler(visualEulerOffset);
        }
    }
}
