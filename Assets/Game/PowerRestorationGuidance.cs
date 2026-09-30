using System.Collections;
using UnityEngine;

namespace LastSignal.Game
{
    public sealed class PowerRestorationGuidance : MonoBehaviour
    {
        public PowerStationPuzzle puzzle;
        public Light transmitterLight;
        public Renderer strip;
        public Material activeMaterial;
        public TextMesh message;
        public bool IsGuiding { get; private set; }
        void OnEnable()
        {
            if (puzzle == null) return;
            puzzle.Solved += OnSolved;
            if (puzzle.IsSolved) Apply();
        }
        void OnDisable() { if (puzzle != null) puzzle.Solved -= OnSolved; StopAllCoroutines(); }
        void OnSolved() => StartCoroutine(Sequence());
        IEnumerator Sequence() { yield return new WaitForSeconds(2.5f); Apply(); }
        void Apply()
        {
            IsGuiding = true;
            transmitterLight.enabled = true;
            strip.sharedMaterial = activeMaterial;
            message.text = "POWER ONLINE\nNEXT: 02 TRANSMITTER";
            message.color = new Color(.55f, .9f, .86f);
        }
    }
}
