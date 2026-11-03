using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace LastSignal.Game
{
    /// <summary>A stationary VR end card. Tracking stays live; only station locomotion ends.</summary>
    public sealed class EndingCredits : MonoBehaviour
    {
        public RescueResponse rescue;
        public Transform head;
        public Canvas canvas;
        public CanvasGroup group;
        public TMP_Text credits, restartHint;
        public UnityEngine.UI.Button restartButton;
        [Min(0)] public float delayAfterReply = 1.25f;
        [Min(.1f)] public float fadeSeconds = .8f;
        [Min(.5f)] public float viewingDistance = 1.15f;
        [Min(.3f)] public float restartHoldSeconds = 1;
        [TextArea(4, 8)] public string creditsText = "Разработка — команда проекта «Последний сигнал»\nМодели и материалы — Poly Haven, Valve\nРусский голос — HeyGen / Nadia\nСоздано на Unity";
        public bool HasShown { get; private set; }
        public bool IsRestarting { get; private set; }
        public int ShowCount { get; private set; }
        public int RestartRequestCount { get; private set; }
        float waited, fade, held;
        bool scheduled, inputArmed;
        readonly Dictionary<Behaviour, bool> locomotion = new Dictionary<Behaviour, bool>();

        void OnEnable()
        {
            if (rescue != null) rescue.Completed += Schedule;
            if (restartButton != null) restartButton.onClick.AddListener(ClickedRestart);
            if (HasShown) { canvas.gameObject.SetActive(true); FreezeLocomotion(); }
            else if (rescue != null && rescue.IsComplete) Schedule();
        }
        void OnDisable()
        {
            if (rescue != null) rescue.Completed -= Schedule;
            if (restartButton != null) restartButton.onClick.RemoveListener(ClickedRestart);
            foreach (var pair in locomotion) if (pair.Key != null) pair.Key.enabled = pair.Value;
            locomotion.Clear();
            if (canvas != null) canvas.gameObject.SetActive(false);
        }
        void Schedule() { if (!scheduled && !HasShown) { scheduled = true; waited = 0; } }
        void Update()
        {
            if (!HasShown)
            {
                if (scheduled) { waited += Time.unscaledDeltaTime; TryShow(); }
                return;
            }
            fade = Mathf.MoveTowards(fade, 1, Time.unscaledDeltaTime / Mathf.Max(.1f, fadeSeconds));
            group.alpha = fade; group.interactable = fade >= 1 && !IsRestarting;
            ProcessRestartInput(PrimaryPressed(XRNode.LeftHand) || PrimaryPressed(XRNode.RightHand), Time.unscaledDeltaTime);
        }
        static bool PrimaryPressed(XRNode node) => InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primaryButton, out var down) && down;
        public bool TryShow()
        {
            if (!isActiveAndEnabled || HasShown || rescue == null || !rescue.IsComplete || waited < delayAfterReply || head == null || canvas == null) return false;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            forward.Normalize();
            canvas.transform.SetPositionAndRotation(head.position + forward * viewingDistance, Quaternion.LookRotation(forward, Vector3.up));
            canvas.worldCamera = head.GetComponent<Camera>();
            HasShown = true; ShowCount++; fade = 0; group.alpha = 0; group.interactable = false;
            credits.text = creditsText; canvas.gameObject.SetActive(true); FreezeLocomotion();
            return true;
        }
        void FreezeLocomotion()
        {
            foreach (var provider in FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!locomotion.ContainsKey(provider)) locomotion.Add(provider, provider.enabled);
                provider.enabled = false;
            }
        }
        public bool ProcessRestartInput(bool pressed, float delta)
        {
            if (!HasShown || IsRestarting || fade < 1) return false;
            if (!pressed) { inputArmed = true; held = 0; }
            else if (inputArmed) held += Mathf.Max(0, delta);
            if (restartHint != null) restartHint.text = held > 0 ? $"НОВАЯ ИГРА: {Mathf.Min(100, Mathf.FloorToInt(held / restartHoldSeconds * 100))}%" :
                "Удерживайте A (справа) или X (слева) 1 секунду";
            return held >= Mathf.Max(.3f, restartHoldSeconds) && RequestRestart();
        }
        void ClickedRestart() => RequestRestart();
        public bool RequestRestart()
        {
            if (!HasShown || IsRestarting || fade < 1) return false;
            IsRestarting = true; RestartRequestCount++; group.interactable = false;
            if (restartHint != null) restartHint.text = "ЗАГРУЗКА НОВОЙ ИГРЫ…";
            StartCoroutine(Reload()); return true;
        }
        IEnumerator Reload()
        {
            yield return new WaitForSecondsRealtime(.25f);
            Time.timeScale = 1;
            SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
        }
    }
}
