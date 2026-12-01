using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game
{
    // Visual pose only. The tracked controller and all XRI interaction components remain untouched.
    public sealed class EngineerGlovePose : MonoBehaviour
    {
        public InputActionAsset actions;
        public string interactionMap;
        public NearFarInteractor grabInteractor;
        public Transform[] index, middle, ring, pinky, thumb;
        public float poseSpeed = 9f;
        [System.Serializable]
        public struct CylinderPose
        {
            public Vector2 palmOffset;
            public Vector3 fingerAngles, thumbAngles;
            public CylinderPose(float across, float lift, Vector3 fingers, Vector3 thumb)
            { palmOffset = new Vector2(across, lift); fingerAngles = fingers; thumbAngles = thumb; }
        }
        public CylinderPose torchPose = new CylinderPose(.037f, .010f, new Vector3(10,16,18), new Vector3(56,49,8));
        public CylinderPose connectorPose = new CylinderPose(.037f, .002f, new Vector3(10,16,18), new Vector3(56,49,8));
        public CylinderPose handlePose = new CylinderPose(.035f, -.005f, new Vector3(15,40,18), new Vector3(42,44,24));
        public CylinderPose crankPose = new CylinderPose(.043f, -.007f, new Vector3(10,16,18), new Vector3(42,44,24));
        public CylinderPose latchPose = new CylinderPose(.033f, -.005f, new Vector3(8,32,17), new Vector3(56,49,8));
        [Tooltip("Both Valve glove rigs flex about local -Z. Metacarpals stay at their bind rotations.")]
        public bool valveFingerRig;

        InputAction gripAction, triggerAction;
        Quaternion[][] rest;
        float grip, trigger, thumbCurl;
        bool holding;
        bool holdingFlashlight;
        Transform contact;
        HandGrabPolicy policy;
        CylinderPose shape;
        float contactWeight;
        Vector3 lastOffset;
        Quaternion lastRotation = Quaternion.identity;
        TetheredPlug selectedPlug;
        PowerModuleHandle selectedModuleHandle;
        StationRotaryControl selectedMechanism;
        XRGrabInteractable selectedContactItem;
        ControllerHandAlignment alignment;
        Vector3 modelRestPosition;
        Quaternion modelRestRotation;

        void Awake()
        {
            alignment = GetComponent<ControllerHandAlignment>();
            policy = grabInteractor != null ? grabInteractor.GetComponent<HandGrabPolicy>() : null;
            if (alignment != null && alignment.model != null)
            { modelRestPosition = alignment.model.localPosition; modelRestRotation = alignment.model.localRotation; }
            var groups = new[] { index, middle, ring, pinky, thumb };
            rest = new Quaternion[groups.Length][];
            for (int i = 0; i < groups.Length; i++)
            {
                rest[i] = new Quaternion[groups[i]?.Length ?? 0];
                for (int j = 0; j < rest[i].Length; j++)
                    rest[i][j] = groups[i][j] != null ? groups[i][j].localRotation : Quaternion.identity;
            }
        }

        void OnEnable()
        {
            Application.onBeforeRender += AlignPlugHand;
            var map = actions != null ? actions.FindActionMap(interactionMap, false) : null;
            gripAction = map?.FindAction("Select Value", false);
            triggerAction = map?.FindAction("Activate Value", false);
            if (grabInteractor != null)
            {
                grabInteractor.selectEntered.AddListener(OnSelected);
                grabInteractor.selectExited.AddListener(OnReleased);
            }
        }

        void OnDisable()
        {
            Application.onBeforeRender -= AlignPlugHand;
            if (grabInteractor != null)
            {
                grabInteractor.selectEntered.RemoveListener(OnSelected);
                grabInteractor.selectExited.RemoveListener(OnReleased);
            }
            ClearSelection();
            contactWeight = 0;
            if (alignment != null && alignment.model != null)
                alignment.model.SetLocalPositionAndRotation(modelRestPosition, modelRestRotation);
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            var item = args.interactableObject.transform;
            selectedContactItem = item.GetComponent<XRGrabInteractable>();
            holdingFlashlight = item.TryGetComponent<HandheldFlashlight>(out _);
            selectedPlug = item.GetComponent<TetheredPlug>();
            selectedModuleHandle = item.GetComponent<PowerModuleHandle>();
            selectedMechanism = item.GetComponent<StationRotaryControl>();
            holding = selectedContactItem != null || selectedMechanism != null;
            if (holdingFlashlight) { contact = selectedContactItem.attachTransform; shape = torchPose; }
            else if (selectedPlug != null) { contact = selectedPlug.attachTransform; shape = connectorPose; }
            else if (selectedModuleHandle != null) { contact = selectedModuleHandle.Contact(grabInteractor); shape = handlePose; }
            else if (selectedMechanism != null) { contact = selectedMechanism.Contact(grabInteractor); shape = selectedMechanism.isLatch ? latchPose : crankPose; }
        }

        void ClearSelection()
        {
            holding = holdingFlashlight = false;
            selectedPlug = null; selectedModuleHandle = null;
            selectedMechanism = null; selectedContactItem = null; contact = null;
        }
        void OnReleased(SelectExitEventArgs args) => ClearSelection();
        bool AtContact => contact != null && (policy == null || !policy.PullInProgress);

        void LateUpdate()
        {
            contactWeight = Mathf.MoveTowards(contactWeight, AtContact ? 1 : 0, poseSpeed * Time.deltaTime);
            AlignPlugHand();
        }

        [BeforeRenderOrder(200)]
        void AlignPlugHand()
        {
            if (alignment == null || alignment.model == null) return;
            if (AtContact)
            {
                // All five authored cylindrical grips have their long axis along contact Z.
                // Turn the knuckle row along the cylinder and curl the fingers across it.
                float side = alignment.leftHand ? -1 : 1;
                var yaw = Quaternion.Euler(0, side * 75, 0);
                var localGrip = new Vector3(-side * shape.palmOffset.x, shape.palmOffset.y, 0);
                var offset = localGrip + yaw * (modelRestPosition - alignment.palmLocalPosition);
                lastOffset = transform.InverseTransformPoint(contact.TransformPoint(offset)) - modelRestPosition;
                lastRotation = Quaternion.Inverse(transform.rotation) * contact.rotation * yaw;
            }
            alignment.model.SetLocalPositionAndRotation(modelRestPosition + lastOffset * contactWeight,
                Quaternion.Slerp(Quaternion.identity, lastRotation, contactWeight) * modelRestRotation);
        }

        void Update()
        {
            float g = Mathf.Clamp01(gripAction?.ReadValue<float>() ?? 0f);
            float t = Mathf.Clamp01(triggerAction?.ReadValue<float>() ?? 0f);
            // A selected module holds a firm handle pose even if the analog input briefly fluctuates.
            if (holding && (policy == null || !policy.PullInProgress)) { g = Mathf.Max(g, .88f); t = Mathf.Max(t, .58f); }
            float step = poseSpeed * Time.deltaTime;
            grip = Mathf.MoveTowards(grip, g, step);
            trigger = Mathf.MoveTowards(trigger, t, step);
            thumbCurl = Mathf.MoveTowards(thumbCurl, holding ? .72f : Mathf.Max(g * .5f, t * .3f), step);
            if (AtContact)
            {
                CylindricalCurl(index, rest[0], .96f, shape.fingerAngles);
                CylindricalCurl(middle, rest[1], 1, shape.fingerAngles);
                CylindricalCurl(ring, rest[2], 1, shape.fingerAngles);
                CylindricalCurl(pinky, rest[3], 1.04f, shape.fingerAngles);
                CylindricalCurl(thumb, rest[4], 1, shape.thumbAngles, true);
                return;
            }
            Curl(index, rest[0], trigger, 52f);
            Curl(middle, rest[1], grip, 62f);
            Curl(ring, rest[2], grip, 65f);
            Curl(pinky, rest[3], grip, 68f);
            Curl(thumb, rest[4], thumbCurl, 42f, true);
        }

        void BlendJoint(Transform joint, Quaternion target)
        {
            joint.localRotation = Quaternion.RotateTowards(joint.localRotation, target, 90 * poseSpeed * Time.deltaTime);
        }
        void CylindricalCurl(Transform[] joints, Quaternion[] restPose, float amount, Vector3 angles, bool isThumb = false)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
            {
                // Bone 0 of each long finger is a metacarpal, not a knuckle: keep the palm rigid.
                float angle = isThumb ? angles[Mathf.Min(i, 2)] : i == 0 ? 0 : angles[Mathf.Min(i - 1, 2)];
                if (joints[i] != null) BlendJoint(joints[i], restPose[i] * Quaternion.AngleAxis(angle * amount, valveFingerRig ? Vector3.back : Vector3.right));
            }
        }

        void Curl(Transform[] joints, Quaternion[] restPose, float amount, float degrees, bool isThumb = false)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
                if (joints[i] != null)
                    BlendJoint(joints[i], restPose[i] * Quaternion.AngleAxis(
                        degrees * amount * (valveFingerRig && !isThumb && i == 0 ? 0 : i == 0 ? .55f : .68f),
                        valveFingerRig ? Vector3.back : Vector3.right));
        }
    }
}
