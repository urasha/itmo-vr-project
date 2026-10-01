using System.Collections;
using UnityEngine;

namespace LastSignal.Game
{
    /// <summary>Drives existing real lights from the existing power puzzle; sound remains with StationSoundscape.</summary>
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class StationPowerSequence : MonoBehaviour
    {
        public PowerStationPuzzle puzzle;
        public Light repair, upper, inspection, fill, emergency;
        public float repairEmergency = .10f, upperEmergency = .22f, inspectionEmergency = .025f, fillEmergency = .070f, redEmergency = .32f;
        public float repairPowered = 1.8f, upperPowered = 1.1f, inspectionPowered = .65f, fillPowered = .18f;
        public float firstRelayDelay = .20f, repairRamp = .40f, secondRelayDelay = .15f, upperRamp = .40f, inspectionRamp = .30f, fillRamp = .20f;
        public bool Starting { get; private set; }
        public bool Powered { get; private set; }

        void OnEnable()
        {
            if (puzzle != null) puzzle.Solved += OnSolved;
            ApplyPreview(puzzle != null && puzzle.IsSolved);
        }
        void OnDisable() { if (puzzle != null) puzzle.Solved -= OnSolved; StopAllCoroutines(); Starting = false; }
        public void ApplyPreview(bool powered)
        {
            Set(repair, powered ? repairPowered : repairEmergency);
            Set(upper, powered ? upperPowered : upperEmergency);
            Set(inspection, powered ? inspectionPowered : inspectionEmergency);
            Set(fill, powered ? fillPowered : fillEmergency);
            Set(emergency, powered ? 0 : redEmergency); Powered = powered;
        }
        static void Set(Light light, float value) { if (light != null) { light.intensity = value; light.enabled = value > 0; } }
        void OnSolved() { if (!Powered && !Starting) StartCoroutine(Startup()); }
        IEnumerator Startup()
        {
            Starting = true; yield return new WaitForSeconds(firstRelayDelay);
            yield return Ramp(repair, repairPowered, repairRamp);
            yield return new WaitForSeconds(secondRelayDelay);
            yield return Ramp(upper, upperPowered, upperRamp);
            yield return Ramp(inspection, inspectionPowered, inspectionRamp);
            yield return Ramp(fill, fillPowered, fillRamp);
            Set(emergency, 0); Starting = false; Powered = true;
        }
        static IEnumerator Ramp(Light light, float target, float duration)
        {
            if (light == null) yield break;
            float from = light.intensity; light.enabled = true;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                light.intensity = Mathf.Lerp(from, target, Mathf.SmoothStep(0, 1, elapsed / Mathf.Max(.001f, duration)));
                yield return null;
            }
            Set(light, target);
        }
    }
}
