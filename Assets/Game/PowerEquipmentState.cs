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
        public Light taskLight;
        public float emergencyIntensity = .06f, poweredIntensity = .45f;
        public void Preview(bool powered)
        {
            screen.text = powered ? "ПИТАНИЕ ВОССТАНОВЛЕНО\nДАЛЕЕ: 02 ПЕРЕДАТЧИК" : "АВАРИЙНАЯ ЦЕПЬ / 12 В\nСБОЙ ПИТАНИЯ\nТРЕБУЕТСЯ PWR-II / 24 В";
            screen.color = powered ? new Color(.48f, .95f, .67f) : new Color(1, .65f, .19f);
            taskLight.intensity = powered ? poweredIntensity : emergencyIntensity;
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
                screen.text = "АВАРИЙНАЯ ЦЕПЬ / 12 В\nНЕПОДХОДЯЩИЙ МОДУЛЬ\nНУЖЕН PWR-II / 24 В";
        }
        void Removed(SelectExitEventArgs args) { if (!puzzle.IsSolved) Preview(false); }
    }
}
