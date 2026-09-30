using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game.Audio
{
    public sealed class StationSoundscape : MonoBehaviour
    {
        public PowerStationPuzzle puzzle;
        public XRSocketInteractor socket;
        public XRGrabInteractable incorrectModule;
        public StationAudioVoice faultHum, stableHum, ventilation, hull, duct, electrical, stationEffects;
        public AudioClip creak, knock, crackle, reject, latch, startup;
        private float nextEvent, nextReject;
        private bool repaired;
        public bool Repaired => repaired;

        private void OnEnable()
        {
            puzzle.Solved += OnSolved;
            socket.selectEntered.AddListener(OnSocketSelected);
            repaired = puzzle.IsSolved;
            nextEvent = Time.time + Random.Range(12f, 24f);
        }

        private void OnDisable()
        {
            if (puzzle != null) puzzle.Solved -= OnSolved;
            if (socket != null) socket.selectEntered.RemoveListener(OnSocketSelected);
            StopAllCoroutines();
        }

        private void Update()
        {
            faultHum.gain = repaired ? 0 : 0.24f;
            stableHum.gain = repaired ? 0.22f : 0;
            ventilation.gain = repaired ? 0.21f : 0.12f;
            if (Time.time < nextEvent) return;
            nextEvent = Time.time + Random.Range(repaired ? 24f : 14f, repaired ? 42f : 28f);
            int choice = Random.Range(0, repaired ? 2 : 3);
            var voice = choice == 0 ? hull : choice == 1 ? duct : electrical;
            voice.Play(choice == 0 ? creak : choice == 1 ? knock : crackle, Random.Range(.7f, .9f), Random.Range(.94f, 1.04f));
        }

        private void OnSocketSelected(SelectEnterEventArgs args)
        {
            if (repaired || !puzzle.IsIncorrectModule(args.interactableObject) || Time.time < nextReject) return;
            nextReject = Time.time + 1.5f;
            stationEffects.Play(reject, .65f);
        }

        private void OnSolved()
        {
            if (repaired) return;
            repaired = true;
            stationEffects.Play(latch, .85f);
            StartCoroutine(StartPower());
        }

        private IEnumerator StartPower()
        {
            yield return new WaitForSeconds(.45f);
            stationEffects.Play(startup, .7f);
        }
    }
}
