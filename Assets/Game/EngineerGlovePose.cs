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

        InputAction gripAction, triggerAction;
        Quaternion[][] rest;
        float grip, trigger, thumbCurl;
        bool holding;

        void Awake()
        {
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
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            holding = args.interactableObject?.transform.GetComponent<XRGrabInteractable>() != null;
        }

        void OnReleased(SelectExitEventArgs args) => holding = false;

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
            Curl(index, rest[0], trigger, 52f);
            Curl(middle, rest[1], grip, 62f);
            Curl(ring, rest[2], grip, 65f);
            Curl(pinky, rest[3], grip, 68f);
            Curl(thumb, rest[4], thumbCurl, 42f);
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
