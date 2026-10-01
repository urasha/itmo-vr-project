using LastSignal;
using UnityEngine;

namespace LastSignal.Game
{
    /// <summary>Switches only the service bay's visual state when the existing puzzle succeeds.</summary>
    public sealed class ServiceBayLighting : MonoBehaviour
    {
        [SerializeField] private PowerStationPuzzle puzzle;
        [SerializeField] private Light emergencyLight;
        [SerializeField] private Light workLight;
        [SerializeField] private Renderer[] emergencyIndicators;
        [SerializeField] private Renderer[] readyIndicators;
        [SerializeField] private Material darkMaterial;
        [SerializeField] private Material redMaterial;
        [SerializeField] private Material greenMaterial;
        [SerializeField] private float emergencyWorkIntensity = 0.95f;
        [SerializeField] private float repairedWorkIntensity = 1.8f;
        [SerializeField] private bool sequenceControlsLights;

        public void Configure(
            PowerStationPuzzle stationPuzzle, Light redLight, Light normalLight,
            Renderer[] redIndicators, Renderer[] greenIndicators,
            Material unlit, Material emergencyRed, Material readyGreen)
        {
            if (puzzle != null)
                puzzle.Solved -= OnSolved;
            puzzle = stationPuzzle;
            emergencyLight = redLight;
            workLight = normalLight;
            emergencyIndicators = redIndicators;
            readyIndicators = greenIndicators;
            darkMaterial = unlit;
            redMaterial = emergencyRed;
            greenMaterial = readyGreen;
            Subscribe();
            ApplyState(puzzle != null && puzzle.IsSolved);
        }

        private void OnEnable()
        {
            Subscribe();
            ApplyState(puzzle != null && puzzle.IsSolved);
        }

        private void OnDisable()
        {
            if (puzzle != null)
                puzzle.Solved -= OnSolved;
        }

        private void OnSolved() => ApplyState(true);

        private void Subscribe()
        {
            if (!isActiveAndEnabled || puzzle == null)
                return;
            puzzle.Solved -= OnSolved;
            puzzle.Solved += OnSolved;
        }

        private void ApplyState(bool repaired)
        {
            if (!sequenceControlsLights && emergencyLight != null)
                emergencyLight.enabled = !repaired;
            if (!sequenceControlsLights && workLight != null)
            {
                workLight.enabled = true;
                workLight.intensity = repaired ? repairedWorkIntensity : emergencyWorkIntensity;
            }

            SetMaterials(emergencyIndicators, repaired ? darkMaterial : redMaterial);
            SetMaterials(readyIndicators, repaired ? greenMaterial : darkMaterial);
        }

        private static void SetMaterials(Renderer[] renderers, Material material)
        {
            if (renderers == null || material == null)
                return;
            foreach (var item in renderers)
            {
                if (item != null)
                    item.sharedMaterial = material;
            }
        }
    }
}
