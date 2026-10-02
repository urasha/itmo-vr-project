using System.Collections;
using TMPro;
using UnityEngine;

namespace LastSignal.Game
{
    public sealed class PowerRestorationGuidance : MonoBehaviour
    {
        public PowerStationPuzzle puzzle;
        public Light transmitterLight;
        public Renderer strip;
        public Material activeMaterial;
        public TMP_Text message;
        public TextMesh legacyMessage;
        public bool IsGuiding { get; private set; }
        bool transmitterReady;
        public void ShowAntennaStage()
        {
            transmitterReady = true;
            if (message != null) message.text = "ПЕРЕДАТЧИК ГОТОВ\nДАЛЕЕ: 03 АНТЕННА";
            else if (legacyMessage != null) legacyMessage.text = "ПЕРЕДАТЧИК ГОТОВ\nДАЛЕЕ: 03 АНТЕННА";
        }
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
            const string restored = "ПИТАНИЕ ВОССТАНОВЛЕНО\nДАЛЕЕ: 02 ПЕРЕДАТЧИК";
            var color = new Color(.55f, .9f, .86f);
            if (message != null) { message.text = restored; message.color = color; }
            else if (legacyMessage != null) { legacyMessage.text = restored; legacyMessage.color = color; }
            if (transmitterReady) ShowAntennaStage();
        }
    }
}
