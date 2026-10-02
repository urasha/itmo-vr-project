using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>Only presents existing puzzle state; no additional repair conditions.</summary>
    public sealed class PowerEquipmentState : MonoBehaviour
    {
        public PowerStationPuzzle puzzle;
        public XRSocketInteractor socket;
        public TMP_Text screen;
        public TMP_Text detail;
        public GameObject warningIcon, successIcon;
        public Light taskLight;
        public float emergencyIntensity = .06f, poweredIntensity = .45f;
        public void Preview(bool powered)
        {
            Present(powered ? "ПИТАНИЕ ВОССТАНОВЛЕНО" : "СБОЙ ПИТАНИЯ",
                powered ? "ПЕРЕДАТЧИК ДОСТУПЕН" : "ТРЕБУЕТСЯ МОДУЛЬ PWR-II", powered);
            taskLight.intensity = powered ? poweredIntensity : emergencyIntensity;
        }
        void Present(string title, string caption, bool powered)
        {
            screen.text = title;
            screen.color = powered ? new Color(.47f, .78f, .55f) : new Color(.95f, .58f, .14f);
            if (detail != null) { detail.text = caption; detail.color = screen.color; }
            if (warningIcon != null) warningIcon.SetActive(!powered);
            if (successIcon != null) successIcon.SetActive(powered);
        }
        void OnEnable()
        {
            puzzle.Solved += Ready; socket.selectEntered.AddListener(Connected); socket.selectExited.AddListener(Removed);
            Preview(puzzle.IsSolved);
        }
        void OnDisable()
        {
            if (puzzle != null) puzzle.Solved -= Ready;
            if (socket != null) { socket.selectEntered.RemoveListener(Connected); socket.selectExited.RemoveListener(Removed); }
        }
        void Ready() => Preview(true);
        void Connected(SelectEnterEventArgs args)
        {
            if (!puzzle.IsSolved && puzzle.IsIncorrectModule(args.interactableObject))
                Present("НЕПОДХОДЯЩИЙ МОДУЛЬ", "ТРЕБУЕТСЯ PWR-II", false);
        }
        void Removed(SelectExitEventArgs args) { if (!puzzle.IsSolved) Preview(false); }
    }
}
