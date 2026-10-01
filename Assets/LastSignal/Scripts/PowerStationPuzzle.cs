using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal
{
    public sealed class PowerStationPuzzle : MonoBehaviour
    {
        [SerializeField] private XRSocketInteractor socket;
        [SerializeField] private Transform socketAttach;
        [SerializeField] private XRGrabInteractable powerModule;
        [SerializeField] private XRGrabInteractable auxiliaryModule;
        [SerializeField] private Transform powerHome;
        [SerializeField] private Transform auxiliaryHome;
        [SerializeField] private XRGrabInteractable thirdModule;
        [SerializeField] private Transform thirdHome;
        [SerializeField] private Bounds playableBounds = new Bounds(new Vector3(1, 2.5f, -2.5f), new Vector3(9.6f, 5.8f, 10.6f));
        [SerializeField] private XRSimpleInteractable returnButton;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Material readyMaterial;
        [SerializeField] private Renderer compartment;
        [SerializeField] private Material litMaterial;
        [SerializeField] private Light compartmentLight;

        private bool solved;
        private float nextLostCheck;

        public bool IsSolved => solved;
        public bool IsIncorrectModule(IXRSelectInteractable item) => ReferenceEquals(item, auxiliaryModule) || (thirdModule != null && ReferenceEquals(item, thirdModule));
        public void ConfigureCandidates(XRGrabInteractable third, Transform correctReturn, Transform auxiliaryReturn, Transform thirdReturn)
        {
            thirdModule = third;
            powerHome = correctReturn;
            auxiliaryHome = auxiliaryReturn;
            thirdHome = thirdReturn;
        }
        public event Action Solved;

        public void Configure(
            XRSocketInteractor stationSocket, Transform attach,
            XRGrabInteractable correct, XRGrabInteractable incorrect,
            Transform correctHome, Transform incorrectHome,
            XRSimpleInteractable resetControl, Renderer statusIndicator,
            Material successMaterial, Renderer compartmentRenderer,
            Material compartmentOnMaterial, Light stationLight)
        {
            Unsubscribe();
            socket = stationSocket;
            socketAttach = attach;
            powerModule = correct;
            auxiliaryModule = incorrect;
            powerHome = correctHome;
            auxiliaryHome = incorrectHome;
            returnButton = resetControl;
            indicator = statusIndicator;
            readyMaterial = successMaterial;
            compartment = compartmentRenderer;
            litMaterial = compartmentOnMaterial;
            compartmentLight = stationLight;
            Subscribe();
        }

        private void OnEnable() => Subscribe();

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (socket != null)
            {
                socket.selectEntered.RemoveListener(OnSocketSelected);
                socket.selectEntered.AddListener(OnSocketSelected);
            }

            if (returnButton != null)
            {
                returnButton.selectEntered.RemoveListener(OnReturnSelected);
                returnButton.selectEntered.AddListener(OnReturnSelected);
            }
        }

        private void Unsubscribe()
        {
            if (socket != null)
                socket.selectEntered.RemoveListener(OnSocketSelected);
            if (returnButton != null)
                returnButton.selectEntered.RemoveListener(OnReturnSelected);
        }

        private void OnSocketSelected(SelectEnterEventArgs args)
        {
            if (solved || !ReferenceEquals(args.interactableObject, powerModule))
                return;

            StartCoroutine(LockPowerModule());
        }

        private IEnumerator LockPowerModule()
        {
            // Let XRI finish its selection callback before disabling the interactable.
            yield return null;
            if (solved || !socket.IsSelecting(powerModule))
                yield break;

            solved = true;
            socket.socketActive = false;
            powerModule.enabled = false;

            var body = powerModule.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            powerModule.transform.SetParent(socketAttach, true);
            powerModule.transform.SetPositionAndRotation(socketAttach.position, socketAttach.rotation);

            indicator.sharedMaterial = readyMaterial;
            compartment.sharedMaterial = litMaterial;
            compartmentLight.enabled = true;
            Solved?.Invoke();
        }

        private void OnReturnSelected(SelectEnterEventArgs args)
        {
            if (!solved)
                ReturnToTable(powerModule, powerHome);
            ReturnToTable(auxiliaryModule, auxiliaryHome);
            ReturnToTable(thirdModule, thirdHome);
        }

        private void Update()
        {
            if (Time.time < nextLostCheck)
                return;

            nextLostCheck = Time.time + 0.5f;
            if (!solved)
                ReturnIfLost(powerModule, powerHome);
            ReturnIfLost(auxiliaryModule, auxiliaryHome);
            ReturnIfLost(thirdModule, thirdHome);
        }

        private void ReturnIfLost(XRGrabInteractable module, Transform home)
        {
            if (module == null || module.isSelected)
                return;

            if (!playableBounds.Contains(module.transform.position))
                ReturnToTable(module, home);
        }

        private static void ReturnToTable(XRGrabInteractable module, Transform home)
        {
            if (module == null || home == null || module.isSelected)
                return;

            var body = module.GetComponent<Rigidbody>();
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = home.position;
            body.rotation = home.rotation;
            module.transform.SetPositionAndRotation(home.position, home.rotation);
        }
    }
}
