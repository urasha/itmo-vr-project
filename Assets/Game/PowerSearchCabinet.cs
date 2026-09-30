using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game
{
    /// <summary>The handle uses the existing XRI selection action to open a constrained door.</summary>
    public sealed class PowerSearchCabinet : MonoBehaviour
    {
        public Transform hinge;
        public XRSimpleInteractable handle;
        public bool IsOpen { get; private set; }
        bool moving;
        void OnEnable() { if (handle != null) handle.selectEntered.AddListener(Toggle); }
        void OnDisable() { if (handle != null) handle.selectEntered.RemoveListener(Toggle); }
        void Toggle(SelectEnterEventArgs args)
        {
            if (!moving) StartCoroutine(Swing());
        }
        IEnumerator Swing()
        {
            moving = true;
            IsOpen = !IsOpen;
            var from = hinge.localRotation;
            var to = Quaternion.Euler(0, IsOpen ? 105 : 0, 0);
            for (float t = 0; t < 1; t += Time.deltaTime / .8f)
            {
                hinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            hinge.localRotation = to;
            moving = false;
        }
    }
}
