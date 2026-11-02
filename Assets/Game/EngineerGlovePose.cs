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
        public float flashlightModelYaw = 90f, flashlightWristLift = .065f;
        public Vector3 flashlightFingerCurl = new Vector3(25, 20, 60);
        public Vector3 flashlightThumbCurl = new Vector3(10, 35, 25);
        public Vector3 plugFingerCurl = new Vector3(55, 55, 40);
        public Vector3 plugThumbCurl = new Vector3(10, 35, 25);
        [Tooltip("Valve glove bones bend around local -Z, with rigid metacarpals.")]
        public bool valveFingerRig;
        public Vector3 connectorFingerCurl = new Vector3(10, 15, 15);
        public Vector3 connectorThumbCurl = new Vector3(0, 15, 15);
        [Min(0)] public float connectorPalmLift = .012f;

        InputAction gripAction, triggerAction;
        Quaternion[][] rest;
        float grip, trigger, thumbCurl;
        bool holding;
        bool holdingFlashlight, holdingPlug, modelAdjusted;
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
            holding = false;
            holdingFlashlight = holdingPlug = false; selectedPlug = null; selectedModuleHandle = null; selectedMechanism = null; selectedContactItem = null; RestoreModel();
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            holding = args.interactableObject?.transform.GetComponent<XRGrabInteractable>() != null;
            holdingFlashlight = args.interactableObject?.transform.GetComponent<HandheldFlashlight>() != null;
            selectedPlug = args.interactableObject?.transform.GetComponent<TetheredPlug>();
            holdingPlug = selectedPlug != null;
            selectedModuleHandle = args.interactableObject?.transform.GetComponent<PowerModuleHandle>();
            selectedMechanism = args.interactableObject?.transform.GetComponent<StationRotaryControl>();
            holding |= selectedMechanism != null;
            selectedContactItem = holdingPlug || selectedModuleHandle != null ? args.interactableObject.transform.GetComponent<XRGrabInteractable>() : null;
        }

        void OnReleased(SelectExitEventArgs args) { holding = holdingFlashlight = holdingPlug = false; selectedPlug = null; selectedModuleHandle = null; selectedMechanism = null; selectedContactItem = null; RestoreModel(); }

        void LateUpdate() => AlignPlugHand();

        [BeforeRenderOrder(200)]
        void AlignPlugHand()
        {
            if ((selectedContactItem == null && selectedMechanism == null) || alignment == null || alignment.model == null || grabInteractor == null) return;
            // Follow the actual connector when its tether or the panel stops it. Only the
            // rendered glove moves; tracking and the near-interaction palm remain unchanged.
            var model = alignment.model;
            model.localPosition = modelRestPosition; model.localRotation = modelRestRotation;
            var handAttach = grabInteractor.GetAttachTransform(selectedMechanism != null ? (IXRInteractable)selectedMechanism : selectedContactItem);
            var contact = selectedMechanism != null ? selectedMechanism.Contact(grabInteractor) : selectedModuleHandle != null ? selectedModuleHandle.Contact(grabInteractor) : selectedPlug.attachTransform;
            if (contact == null) return;
            var delta = contact.rotation * Quaternion.Inverse(handAttach.rotation);
            var contactPosition = contact.position;
            // The larger connector needs an open cylindrical pose and clearance for the padded palm.
            // Move the visual only; authored item anchors and tracked interaction stay unchanged.
            if (valveFingerRig && selectedPlug != null) contactPosition += contact.up * connectorPalmLift;
            model.SetPositionAndRotation(contactPosition + delta * (model.position - handAttach.position), delta * model.rotation);
            modelAdjusted = true;
        }

        void Update()
        {
            float g = Mathf.Clamp01(gripAction?.ReadValue<float>() ?? 0f);
            float t = Mathf.Clamp01(triggerAction?.ReadValue<float>() ?? 0f);
            // A selected module holds a firm handle pose even if the analog input briefly fluctuates.
            if (holding) { g = Mathf.Max(g, .88f); t = Mathf.Max(t, .58f); }
            float step = poseSpeed * Time.deltaTime;
            grip = Mathf.MoveTowards(grip, g, step);
            trigger = Mathf.MoveTowards(trigger, t, step);
            thumbCurl = Mathf.MoveTowards(thumbCurl, holding ? .72f : Mathf.Max(g * .5f, t * .3f), step);
            if (holdingFlashlight)
            {
                // A cylindrical grip runs across the palm. Rotate only the model around its
                // contact point, leaving tracked controllers, near interaction and aim untouched.
                if (alignment != null && alignment.model != null)
                {
                    float side = alignment.leftHand ? -1 : 1;
                    var rotation = Quaternion.Euler(0, side * flashlightModelYaw, 0);
                    var pivot = alignment.palmLocalPosition;
                    alignment.model.localRotation = rotation * modelRestRotation;
                    alignment.model.localPosition = pivot + rotation * (modelRestPosition - pivot) - Vector3.right * (side * flashlightWristLift);
                    modelAdjusted = true;
                }
                CylindricalCurl(index, rest[0], grip, flashlightFingerCurl);
                CylindricalCurl(middle, rest[1], grip, flashlightFingerCurl);
                CylindricalCurl(ring, rest[2], grip, flashlightFingerCurl);
                CylindricalCurl(pinky, rest[3], grip, flashlightFingerCurl);
                CylindricalCurl(thumb, rest[4], thumbCurl, flashlightThumbCurl, true);
                return;
            }
            RestoreModel();
            if (holdingPlug || selectedModuleHandle != null || selectedMechanism != null)
            {
                var fingers = valveFingerRig && holdingPlug ? connectorFingerCurl : plugFingerCurl;
                var thumbAngles = valveFingerRig && holdingPlug ? connectorThumbCurl : plugThumbCurl;
                // A narrow connector needs a cylindrical grasp, with rigid metacarpals.
                // Fix the pose while selected so trigger input cannot drive fingers through it.
                CylindricalCurl(index, rest[0], 1, fingers);
                CylindricalCurl(middle, rest[1], 1, fingers);
                CylindricalCurl(ring, rest[2], 1, fingers);
                CylindricalCurl(pinky, rest[3], 1, fingers);
                CylindricalCurl(thumb, rest[4], 1, thumbAngles, true);
                return;
            }
            Curl(index, rest[0], trigger, 52f);
            Curl(middle, rest[1], grip, 62f);
            Curl(ring, rest[2], grip, 65f);
            Curl(pinky, rest[3], grip, 68f);
            Curl(thumb, rest[4], thumbCurl, 42f, true);
        }

        void RestoreModel()
        {
            if (!modelAdjusted || alignment == null || alignment.model == null) return;
            alignment.model.localPosition = modelRestPosition; alignment.model.localRotation = modelRestRotation;
            modelAdjusted = false;
        }
        void CylindricalCurl(Transform[] joints, Quaternion[] restPose, float amount, Vector3 angles, bool isThumb = false)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
            {
                // Bone 0 of each long finger is a metacarpal, not a knuckle: keep the palm rigid.
                float angle = isThumb ? angles[Mathf.Min(i, 2)] : i == 0 ? 0 : angles[Mathf.Min(i - 1, 2)];
                if (joints[i] != null) joints[i].localRotation = restPose[i] * Quaternion.AngleAxis(angle * amount, valveFingerRig ? Vector3.back : Vector3.right);
            }
        }

        void Curl(Transform[] joints, Quaternion[] restPose, float amount, float degrees, bool isThumb = false)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
                if (joints[i] != null)
                    joints[i].localRotation = restPose[i] * Quaternion.AngleAxis(
                        degrees * amount * (valveFingerRig && !isThumb && i == 0 ? 0 : i == 0 ? .55f : .68f),
                        valveFingerRig ? Vector3.back : Vector3.right);
        }
    }
}
