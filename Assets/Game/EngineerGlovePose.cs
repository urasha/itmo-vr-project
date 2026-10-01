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

        InputAction gripAction, triggerAction;
        Quaternion[][] rest;
        float grip, trigger, thumbCurl;
        bool holding;
        bool holdingFlashlight, modelAdjusted;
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
            if (grabInteractor != null)
            {
                grabInteractor.selectEntered.RemoveListener(OnSelected);
                grabInteractor.selectExited.RemoveListener(OnReleased);
            }
            holding = false;
            holdingFlashlight = false; RestoreModel();
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            holding = args.interactableObject?.transform.GetComponent<XRGrabInteractable>() != null;
            holdingFlashlight = args.interactableObject?.transform.GetComponent<HandheldFlashlight>() != null;
        }

        void OnReleased(SelectExitEventArgs args) { holding = holdingFlashlight = false; RestoreModel(); }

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
            Curl(index, rest[0], trigger, 52f);
            Curl(middle, rest[1], grip, 62f);
            Curl(ring, rest[2], grip, 65f);
            Curl(pinky, rest[3], grip, 68f);
            Curl(thumb, rest[4], thumbCurl, 42f);
        }

        void RestoreModel()
        {
            if (!modelAdjusted || alignment == null || alignment.model == null) return;
            alignment.model.localPosition = modelRestPosition; alignment.model.localRotation = modelRestRotation;
            modelAdjusted = false;
        }
        static void CylindricalCurl(Transform[] joints, Quaternion[] restPose, float amount, Vector3 angles, bool isThumb = false)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
            {
                // Bone 0 of each long finger is a metacarpal, not a knuckle: keep the palm rigid.
                float angle = isThumb ? angles[Mathf.Min(i, 2)] : i == 0 ? 0 : angles[Mathf.Min(i - 1, 2)];
                if (joints[i] != null) joints[i].localRotation = restPose[i] * Quaternion.Euler(angle * amount, 0, 0);
            }
        }

        static void Curl(Transform[] joints, Quaternion[] restPose, float amount, float degrees)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
                if (joints[i] != null)
                    joints[i].localRotation = restPose[i] * Quaternion.Euler(degrees * amount * (i == 0 ? .55f : .68f), 0f, 0f);
        }
    }
}
