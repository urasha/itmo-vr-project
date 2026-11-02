using System;
using System.Collections;
using System.Text;
using LastSignal.Game.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>The power event enables diagnostics; only a physical check commits this stage.</summary>
    public sealed class TransmitterPuzzle : MonoBehaviour
    {
        public PowerStationPuzzle power;
        public TransmitterPort[] ports;
        public TetheredPlug[] plugs;
        public TMP_Text screen, communicationScreen;
        public Renderer displaySurface;
        public Material screenOff, screenOn;
        public XRSimpleInteractable checkButton;
        public Transform buttonCap;
        public StationAudioVoice voice;
        public AudioClip connectionClick, warningClick, startup;
        public Light[] antennaRouteLights;
        public Renderer[] routeIndicators;
        public Material routeReady;
        public PowerRestorationGuidance guidance;
        public AntennaPuzzle antenna;
        public SignalTransmission signal;
        [Range(.05f, .4f)] public float connectionHaptic = .18f;
        public float hapticSeconds = .055f;
        public bool HasPower => power != null && power.IsSolved;
        public bool IsSolved { get; private set; }
        public int CompletionCount { get; private set; }
        public int CheckCount { get; private set; }
        public event Action Solved;
        bool buttonBusy;
        string notice = "";
        Vector3 capHome;

        void OnEnable()
        {
            if (power != null) power.Solved += Powered;
            if (antenna != null) antenna.Solved += Refresh;
            if (checkButton != null) checkButton.selectEntered.AddListener(Pressed);
        }
        void Start()
        {
            capHome = buttonCap.localPosition;
            Refresh();
        }
        void OnDisable()
        {
            if (power != null) power.Solved -= Powered;
            if (antenna != null) antenna.Solved -= Refresh;
            if (checkButton != null) checkButton.selectEntered.RemoveListener(Pressed);
            StopAllCoroutines(); buttonBusy = false;
        }
        void Powered() { notice = "Диагностика включена. Исправьте линии."; Refresh(); }
        void Pressed(SelectEnterEventArgs args)
        {
            if (buttonBusy) return;
            StartCoroutine(PressTravel());
            CheckConnections(args.interactorObject);
        }
        IEnumerator PressTravel()
        {
            buttonBusy = true;
            buttonCap.localPosition = capHome + Vector3.forward * .006f;
            yield return new WaitForSeconds(.16f);
            buttonCap.localPosition = capHome; buttonBusy = false;
        }
        public bool CheckConnections(IXRInteractor hand = null)
        {
            CheckCount++;
            if (!HasPower || IsSolved) return false;
            foreach (var port in ports)
                if (port.role != TransmitterPortRole.Output && !port.Correct)
                {
                    notice = port.Occupant == null ? PortName(port.role) + ": нет штекера." :
                        PortName(port.role) + ": неверная линия " + LineName(port.Occupant.line) + ".";
                    voice.Play(warningClick, .5f); Haptic(hand, .1f); Refresh(); return false;
                }
            var damaged = FindPort(TransmitterPortRole.Output);
            if (damaged.Occupant != null)
            {
                notice = "ВЫХОД повреждён. Перенесите его линию в РЕЗЕРВ.";
                voice.Play(warningClick, .5f); Refresh(); return false;
            }
            IsSolved = true; CompletionCount++;
            voice.Play(startup, .72f, 1.16f); Haptic(hand, .27f);
            foreach (var light in antennaRouteLights) if (light != null) light.enabled = true;
            foreach (var indicator in routeIndicators) if (indicator != null) indicator.sharedMaterial = routeReady;
            if (guidance != null) guidance.ShowAntennaStage();
            Refresh(); Solved?.Invoke(); return true;
        }
        public TransmitterPort FindPort(TransmitterPortRole role)
        {
            foreach (var port in ports) if (port.role == role) return port;
            return null;
        }
        public void ConnectionChanged(TransmitterPort port, IXRInteractor hand, bool seated)
        {
            if (HasPower && !IsSolved)
            {
                notice = !seated ? PortName(port.role) + ": штекер извлечён." : port.Damaged ?
                    "ВЫХОД обгорел. Используйте РЕЗЕРВ для линии ВЫХОД." : port.Correct ?
                    PortName(port.role) + ": линия подключена верно." :
                    PortName(port.role) + ": неверная линия " + LineName(port.Occupant.line) + ".";
            }
            // The connector has a mechanical latch even without station power.
            if (seated) { voice.Play(connectionClick, .6f); Haptic(hand, port.Correct ? connectionHaptic : .1f); }
            Refresh();
        }
        public void OccupiedNotice(TransmitterPort port)
        {
            if (!HasPower || IsSolved) return;
            notice = PortName(port.role) + ": занято. Сначала выньте штекер."; Refresh();
        }
        public void Refresh()
        {
            foreach (var port in ports) port.Refresh(HasPower);
            screen.enabled = HasPower;
            displaySurface.sharedMaterial = HasPower ? screenOn : screenOff;
            if (signal != null) signal.RefreshDisplay();
            else if (communicationScreen != null)
            {
                communicationScreen.enabled = IsSolved;
                communicationScreen.text = antenna != null && antenna.IsSolved ?
                    "КАНАЛ ГОТОВ\nДАЛЕЕ: СИГНАЛ БЕДСТВИЯ" : "ПУЛЬТ СВЯЗИ АКТИВЕН\nАНТЕННА НЕ НАВЕДЕНА\nНАСТРОЙКА: ВЕРХНЯЯ ПЛОЩАДКА";
            }
            if (!HasPower) return;
            screen.fontSize = IsSolved ? .30f : .215f;
            if (IsSolved) { screen.text = antenna != null && antenna.IsSolved ? "ПЕРЕДАТЧИК ГОТОВ\nКАНАЛ ГОТОВ\n\nДалее: пульт связи." : "ПЕРЕДАТЧИК ГОТОВ.\nАНТЕННА НЕ НАВЕДЕНА\n\nПульт связи включён.\nПродолжайте на верхней площадке."; return; }
            var text = new StringBuilder("ДИАГНОСТИКА ЛИНИЙ\n");
            foreach (var port in ports)
                text.Append(PortName(port.role)).Append(": ").Append(port.Damaged ? "ОБГОРЕЛ / НЕ РАБОТАЕТ" :
                    port.Occupant == null ? "ПУСТО" : LineName(port.Occupant.line) + (port.Correct ? " / ВЕРНО" : " / ОШИБКА")).Append('\n');
            text.Append("\nПИТАНИЕ → ПИТАНИЕ\nДАННЫЕ → ДАННЫЕ\nВЫХОД → РЕЗЕРВ (обход)\n\n").Append(notice).Append("\nПосле ремонта нажмите ПРОВЕРКА.");
            screen.text = text.ToString();
        }
        void Haptic(IXRInteractor hand, float strength)
        {
            if (hand == null) return;
            var player = hand.transform.GetComponentInParent<HapticImpulsePlayer>();
            if (player != null) player.SendHapticImpulse(strength, hapticSeconds);
        }
        public static string LineName(TransmitterLine line) => line == TransmitterLine.Power ? "ПИТАНИЕ" : line == TransmitterLine.Data ? "ДАННЫЕ" : "ВЫХОД";
        public static string PortName(TransmitterPortRole role) => role == TransmitterPortRole.Reserve ? "РЕЗЕРВ" : LineName((TransmitterLine)role);
    }
}
