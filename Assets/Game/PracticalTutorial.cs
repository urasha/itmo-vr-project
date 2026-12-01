using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.UI;
using UnityEngine.XR.OpenXR.Features.Interactions;
using InputController = UnityEngine.InputSystem.XR.XRController;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game
{
    /// <summary>Observes the existing equipment. Never solves, locks, or resets a puzzle.</summary>
    [DisallowMultipleComponent]
    public sealed class PracticalTutorial : MonoBehaviour
    {
        public enum Step { TakeFlashlight, SwitchLight, ReachCabinet, OpenCabinet, TakeModule, InstallModule,
            AwaitAntenna, ReleaseLatch, TurnWheels, SecureSignal, Complete, Skipped }

        public HandheldFlashlight flashlight;
        public PowerSearchCabinet cabinet;
        public PowerStationPuzzle power;
        public XRSocketInteractor powerSocket;
        public AntennaPuzzle antenna;
        public XRGrabInteractable[] modules;
        public Transform head;
        public Canvas hintCanvas;
        public TMP_Text heading, instruction, skipHint;
        public RawImage leftDiagram, rightDiagram;
        public TMP_Text diagramCaption;
        [Header("Learning thresholds, not puzzle tolerances")]
        [Min(.1f)] public float cabinetDistance = 1.5f, antennaDistance = 1.8f;
        [Min(1)] public float wheelTravelDegrees = 6;
        [Min(.3f)] public float skipHoldSeconds = 1.2f;
        [Header("Authored from the current controller action managers")]
        public bool leftSmoothMove = true, rightSmoothMove;
        [Header("Hint placement")]
        [Min(.6f)] public float hintDistance = 1.1f;
        public float hintSideOffset = .48f, hintHeightOffset = -.20f;
        [Range(12, 60)] public float followDeadAngle = 32;
        [Range(.08f, .6f)] public float followDeadDistance = .24f;
        [Min(.08f)] public float followSeconds = .24f;
        Vector3 goal, anchorEye, anchorForward, previousEye;
        bool refreshGoal;

        public Step CurrentStep { get; private set; }
        public bool IsFinished => CurrentStep == Step.Complete || CurrentStep == Step.Skipped;
        public bool LastHandIsLeft { get; private set; }
        public float AzimuthTravel { get; private set; }
        public float ElevationTravel { get; private set; }
        public bool FlashlightTaken { get; private set; }
        public bool FlashlightUsed { get; private set; }
        public bool CabinetReached { get; private set; }
        public bool CabinetOpened { get; private set; }
        public bool ModuleTaken { get; private set; }
        public event Action<Step> StepChanged;

        bool antennaVisited, skipArmed, placed, subscribed;
        float held, previousAzimuth, previousElevation, nextRefresh;
        string previousInstruction;

        void OnEnable()
        {
            Subscribe(true);
            previousAzimuth = antenna.azimuth.Angle; previousElevation = antenna.elevation.Angle;
            placed = false;
        }
        void OnDisable() { Subscribe(false); if (hintCanvas != null) hintCanvas.gameObject.SetActive(false); held = 0; skipArmed = false; }
        void Subscribe(bool add)
        {
            if (subscribed == add) return;
            subscribed = add;
            if (flashlight != null) Listen(flashlight.grab, add);
            if (cabinet != null) Listen(cabinet.handle, add);
            if (modules != null) foreach (var module in modules) Listen(module, add);
            if (antenna != null) { Listen(antenna.latch, add); Listen(antenna.azimuth, add); Listen(antenna.elevation, add); }
        }
        void Listen(XRBaseInteractable item, bool add)
        {
            if (item == null) return;
            if (add) item.selectEntered.AddListener(Selected);
            else item.selectEntered.RemoveListener(Selected);
        }
        void Selected(SelectEnterEventArgs args)
        {
            if (!IsHand(args.interactorObject)) return;
            RememberHand(args.interactorObject);
        }
        void RememberHand(IXRSelectInteractor hand)
        {
            var controller = hand.transform.parent;
            var alignment = controller != null ? controller.GetComponentInChildren<ControllerHandAlignment>() : null;
            if (alignment != null) LastHandIsLeft = alignment.leftHand;
        }
        static bool IsHand(IXRSelectInteractor interactor) => !(interactor is XRSocketInteractor) &&
            (interactor is XRDirectInteractor || interactor.transform.GetComponent<HandGrabPolicy>() != null);
        static bool HeldByHand(XRBaseInteractable item)
        {
            foreach (var hand in item.interactorsSelecting)
            {
                if (hand is XRDirectInteractor) return true;
                if (hand.transform.TryGetComponent<HandGrabPolicy>(out var policy) && !policy.PullInProgress)
                    return true;
            }
            return false;
        }
        bool Near(Transform target, float distance)
        {
            var delta = head.position - target.position;
            return Mathf.Abs(delta.y) < 1.5f && new Vector2(delta.x, delta.z).sqrMagnitude <= distance * distance;
        }
        void Update()
        {
            ProcessSkipInput(Secondary(XRNode.LeftHand) || Secondary(XRNode.RightHand), Time.unscaledDeltaTime);
            Observe();
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + .1f; Present(); }
        }
        static bool Secondary(XRNode hand) => InputDevices.GetDeviceAtXRNode(hand).TryGetFeatureValue(CommonUsages.secondaryButton, out var down) && down;
        public bool ProcessSkipInput(bool pressed, float delta)
        {
            if (IsFinished) return false;
            if (!pressed) { skipArmed = true; held = 0; }
            else if (skipArmed) held += Mathf.Max(0, delta);
            if (held < skipHoldSeconds) return false;
            ChangeStep(Step.Skipped); Present(); return true;
        }
        public void Observe()
        {
            if (IsFinished) return;
            FlashlightTaken |= HeldByHand(flashlight.grab);
            FlashlightUsed |= FlashlightTaken && flashlight.IsOn;
            if (!FlashlightUsed)
                foreach (var hand in flashlight.grab.interactorsSelecting) if (IsHand(hand)) { RememberHand(hand); break; }
            CabinetReached |= Near(cabinet.handle.transform, cabinetDistance);
            CabinetOpened |= cabinet.IsOpen;
            foreach (var module in modules) ModuleTaken |= HeldByHand(module);
            antennaVisited |= antenna.HasSignal && Near(antenna.transform, antennaDistance);
            if (antenna.CanRotate)
            {
                if (antenna.azimuth.Hand != null && IsHand(antenna.azimuth.Hand))
                    AzimuthTravel += Mathf.Abs(antenna.azimuth.Angle - previousAzimuth);
                if (antenna.elevation.Hand != null && IsHand(antenna.elevation.Hand))
                    ElevationTravel += Mathf.Abs(antenna.elevation.Angle - previousElevation);
            }
            previousAzimuth = antenna.azimuth.Angle; previousElevation = antenna.elevation.Angle;

            Step step;
            if (antenna.IsSolved) step = Step.Complete;
            else if (power.IsSolved)
            {
                if (!antennaVisited) step = Step.AwaitAntenna;
                else if (antenna.IsLocked) step = Step.ReleaseLatch;
                else if (AzimuthTravel < wheelTravelDegrees || ElevationTravel < wheelTravelDegrees) step = Step.TurnWheels;
                else step = Step.SecureSignal;
            }
            else if (!FlashlightTaken) step = Step.TakeFlashlight;
            else if (!FlashlightUsed) step = Step.SwitchLight;
            else if (!CabinetReached) step = Step.ReachCabinet;
            else if (!CabinetOpened) step = Step.OpenCabinet;
            else if (!ModuleTaken) step = Step.TakeModule;
            else step = Step.InstallModule;
            ChangeStep(step);
        }
        void ChangeStep(Step step)
        {
            if (CurrentStep == step) return;
            CurrentStep = step; refreshGoal = true; StepChanged?.Invoke(step);
        }
        public string MovementHint => (leftSmoothMove ? "Левый стик — ходьба. " : "Левый стик вперёд — луч; отпустите для телепорта. ") +
            (rightSmoothMove ? "Правый стик — ходьба." : "Правый стик вперёд — луч; отпустите для телепорта. Вбок — поворот.");
        public string InstructionText
        {
            get
            {
                string grip = LastHandIsLeft ? "Боковой хват слева" : "Боковой хват справа";
                switch (CurrentStep)
                {
                    case Step.TakeFlashlight: return "Вблизи зажмите боковой хват на фонаре. Издали зажмите курок и укажите на фонарь. Когда появится метка, удерживайте хват.";
                    case Step.SwitchLight: return $"{(LastHandIsLeft ? "Левый" : "Правый")} указательный курок — свет. Нажмите его, удерживая фонарь. Можно переложить фонарь в другую руку.";
                    case Step.ReachCabinet: return "Подойдите к шкафу «ЗАПАС ПИТАНИЯ».\n" + MovementHint;
                    case Step.OpenCabinet: return "Поднесите свободную руку к ручке шкафа. Зажмите боковой хват и потяните дверь рукой.";
                    case Step.TakeModule: return "Сверьте код со щитом. Возьмите модуль за ручку. Чтобы притянуть издали, укажите на него с зажатым курком и удерживайте боковой хват.";
                    case Step.InstallModule: return WrongModuleSeated ? "Модуль не подходит. Возьмитесь за ручку, извлеките его и проверьте маркировку по диагностике." : $"{grip} удерживает модуль. Поднесите его к гнезду питания и отпустите хват. Маркировка должна соответствовать диагностике.";
                    case Step.ReleaseLatch: return "Маховики заблокированы. Возьмите рукоятку рычага боковым хватом и переведите в «НАВЕДЕНИЕ».";
                    case Step.TurnWheels: return "Зажмите боковой хват на выступающей ручке маховика. Ведите руку по кругу вокруг оси. Отпускайте и перехватывайте; вторая ось настраивается так же.";
                    case Step.SecureSignal: return antenna.IsStable ? "Связь устойчива. Возьмите рычаг и верните в «СТОПОР», сохранив настройку." : "Настраивайте обе оси по прибору и звуку. Памятка даёт область поиска. Дождитесь устойчивой связи и верните рычаг в «СТОПОР».";
                    default: return "";
                }
            }
        }
        public bool WrongModuleSeated
        {
            get { foreach (var module in modules) if (power.IsIncorrectModule(module) && powerSocket.IsSelecting(module)) return true;
                return false; }
        }
        public void Present()
        {
            bool visible = !IsFinished && CurrentStep != Step.AwaitAntenna;
            hintCanvas.gameObject.SetActive(visible);
            if (!visible) { placed = false; return; }
            string text = InstructionText;
            if (text != previousInstruction)
            {
                previousInstruction = text; instruction.text = text;
                heading.text = CurrentStep >= Step.ReleaseLatch ? "ПРАКТИКА / АНТЕННА" : "ПРАКТИКА / " +
                    (CurrentStep == Step.TakeFlashlight ? "ВЗЯТЬ ФОНАРЬ" : CurrentStep == Step.SwitchLight ? "ВКЛЮЧИТЬ СВЕТ" :
                    CurrentStep == Step.ReachCabinet ? "ПЕРЕМЕЩЕНИЕ" : CurrentStep == Step.OpenCabinet ? "ОТКРЫТЬ ШКАФ" : "УСТАНОВКА МОДУЛЯ");
            }
            skipHint.text = held > 0 ? $"ПРОПУСК: {Mathf.Min(100, Mathf.FloorToInt(100 * held / skipHoldSeconds))}%" : $"B справа / Y слева: удерживать {skipHoldSeconds:0.#} с — пропустить обучение";
            UpdateDiagrams();
            if (!placed) UpdateHintPose();
        }

        void UpdateDiagrams()
        {
            if (leftDiagram == null || rightDiagram == null) return;
            bool single = held <= 0 && (CurrentStep == Step.SwitchLight ||
                CurrentStep == Step.InstallModule && !WrongModuleSeated);
            int button = held > 0 ? 3 : CurrentStep == Step.ReachCabinet ? 2 : CurrentStep == Step.SwitchLight ? 1 : 0;
            ShowDiagram(leftDiagram, InputController.leftHand, true, button, single);
            ShowDiagram(rightDiagram, InputController.rightHand, false, button, single);
            diagramCaption.text = single ? (LastHandIsLeft ? "ЛЕВАЯ" : "ПРАВАЯ") :
                CurrentStep == Step.ReachCabinet && held <= 0 ? "ЛЕВ.   ПРАВ." : "ЛЮБАЯ РУКА";
        }

        void ShowDiagram(RawImage image, InputController device, bool left, int button, bool single)
        {
            image.enabled = !single || LastHandIsLeft == left;
            if (!image.enabled) return;
            // These layouts are registered by the enabled OpenXR interaction profiles.
            // A runtime can expose legacy Touch on a newer headset; show the reported layout.
            int row = device is MetaQuestTouchPlusControllerProfile.QuestTouchPlusController ? 1 :
                device is OculusTouchControllerProfile.OculusTouchController ? 0 : 2;
            image.uvRect = new Rect((button + (left ? 0 : 1)) * .25f, (3 - row) * .25f, left ? .25f : -.25f, .25f);
            image.rectTransform.anchoredPosition = new Vector2(-254 + (single ? 0 : left ? -41 : 41), 6);
        }
        void LateUpdate()
        {
            if (hintCanvas.isActiveAndEnabled) UpdateHintPose();
        }
        void UpdateHintPose()
        {
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = placed ? anchorForward : Vector3.forward;
            var panel = hintCanvas.transform;
            if (placed && Vector3.Distance(previousEye, head.position) > .8f)
            {
                // A teleport moves the card with the reader on the same frame.
                panel.position += head.position - previousEye;
                refreshGoal = true;
            }
            previousEye = head.position;
            if (!placed || refreshGoal || Vector3.Distance(anchorEye, head.position) > followDeadDistance ||
                (Vector3.Angle(anchorForward, forward) > followDeadAngle &&
                 Vector3.Angle(forward, goal - head.position) > followDeadAngle))
            {
                anchorEye = head.position; anchorForward = forward;
                goal = ComputeGoal(forward);
                refreshGoal = false;
            }
            var offset = goal - head.position;
            if (placed)
            {
                // Orbit at reading distance when turning; a straight chord would cut across the face.
                float weight = 1 - Mathf.Exp(-Time.unscaledDeltaTime / followSeconds);
                offset = Vector3.Slerp(panel.position - head.position, offset, weight);
            }
            panel.SetPositionAndRotation(head.position + offset, Quaternion.LookRotation(offset, Vector3.up));
            placed = true;
        }
        Vector3 ComputeGoal(Vector3 forward)
        {
            var right = Vector3.Cross(Vector3.up, forward);
            var target = CurrentStep <= Step.SwitchLight ? flashlight.transform :
                CurrentStep <= Step.TakeModule ? cabinet.transform : CurrentStep == Step.InstallModule ? powerSocket.transform : antenna.transform;
            float side = Vector3.Dot(target.position - head.position, right) >= 0 ? -1 : 1;
            var offset = new Vector2(side * hintSideOffset, hintHeightOffset);
            var rect = hintCanvas.GetComponent<RectTransform>();
            var half = Vector2.Scale(rect.rect.size, new Vector2(rect.lossyScale.x, rect.lossyScale.y)) * .5f;
            // Project the actual equipment silhouette onto the card plane. A close console can fill
            // the view: put the card beside it instead of covering the instrument or handles.
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var renderer in target.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                var bounds = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var delta = corner - head.position; float depth = Vector3.Dot(delta, forward);
                    if (depth < .15f) continue;
                    var point = new Vector2(Vector3.Dot(delta, right), delta.y) * (hintDistance / depth);
                    min = Vector2.Min(min, point); max = Vector2.Max(max, point);
                }
            }
            float angle = Mathf.Atan2(offset.x, hintDistance);
            if (offset.x + half.x > min.x && offset.x - half.x < max.x &&
                offset.y + half.y > min.y && offset.y - half.y < max.y)
            {
                float halfAngle = Mathf.Atan2(half.x, hintDistance) + Mathf.Atan2(.08f, hintDistance);
                float leftAngle = Mathf.Atan2(min.x, hintDistance) - halfAngle;
                float rightAngle = Mathf.Atan2(max.x, hintDistance) + halfAngle;
                angle = Mathf.Abs(leftAngle) < Mathf.Abs(rightAngle) ? leftAngle : rightAngle;
            }
            angle = Mathf.Clamp(angle, -55 * Mathf.Deg2Rad, 55 * Mathf.Deg2Rad);
            var direction = (forward * Mathf.Cos(angle) + right * Mathf.Sin(angle) + Vector3.up * (offset.y / hintDistance)).normalized;
            return head.position + direction * hintDistance;
        }
    }
}
