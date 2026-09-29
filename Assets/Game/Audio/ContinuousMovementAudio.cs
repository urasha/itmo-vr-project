using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace LastSignal.Game.Audio
{
    public sealed class ContinuousMovementAudio : MonoBehaviour
    {
        public ContinuousMoveProvider move;
        public TeleportationProvider teleport;
        public Transform origin;
        public CharacterController character;
        public StationAudioVoice voice;
        public AudioClip[] steps;
        private Vector3 previous;
        private float distance, mutedUntil, nextStep;

        private void OnEnable()
        {
            previous = origin.position;
            if (teleport != null) teleport.locomotionStateChanged += OnTeleport;
        }
        private void OnDisable()
        {
            if (teleport != null) teleport.locomotionStateChanged -= OnTeleport;
        }
        private void OnTeleport(LocomotionProvider provider, LocomotionState state)
        {
            mutedUntil = Time.time + .6f;
            distance = 0;
        }
        private void LateUpdate()
        {
            Vector3 delta = origin.position - previous;
            previous = origin.position;
            delta.y = 0;
            float travel = delta.magnitude;
            Vector2 input = move.leftHandMoveInput.ReadValue() + move.rightHandMoveInput.ReadValue();
            if (Time.time < mutedUntil || !move.isActiveAndEnabled || move.locomotionState != LocomotionState.Moving ||
                input.sqrMagnitude < .04f || !OnFloor() ||
                travel > .3f || travel > move.moveSpeed * Time.deltaTime * 1.5f + .01f)
            {
                distance = 0;
                return;
            }
            distance += travel;
            if (distance < .7f || Time.time < nextStep || steps.Length == 0) return;
            distance = 0;
            nextStep = Time.time + .28f;
            voice.transform.position = origin.position + Vector3.up * .08f;
            voice.Play(steps[Random.Range(0, steps.Length)], .55f, Random.Range(.93f, 1.06f));
        }

        private bool OnFloor()
        {
            // XRI can move the origin without CharacterController.Move, leaving isGrounded stale.
            if (character != null && character.enabled && character.isGrounded) return true;
            return Physics.Raycast(origin.position + Vector3.up * .2f, Vector3.down, out var hit,
                .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(origin);
        }
    }
}
