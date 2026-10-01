using UnityEngine;

namespace LastSignal.Game
{
    /// <summary>Estimated torso anchor: room-scale translation, rig turns and delayed wide head turns.</summary>
    [DefaultExecutionOrder(300), DisallowMultipleComponent]
    public sealed class FlashlightHolster : MonoBehaviour
    {
        public enum BeltSide { Left, Right }
        public Transform playerRoot, playerHead, dock;
        public BoxCollider captureZone;
        public HandheldFlashlight flashlight;
        public Transform[] palms;
        public BeltSide side = BeltSide.Left;
        [Range(.2f, .5f)] public float sideOffset = .32f;
        public float forwardOffset = .055f;
        public float heightOffset = -.54f;
        public float minimumHeight = .50f, maximumHeight = 1.20f;
        public Vector3 dockEuler = new Vector3(32, 0, 0);
        public Vector3 captureSize = new Vector3(.40f, .42f, .42f);
        [Range(40, 110)] public float headTurnDeadZone = 70;
        public float headTurnDelay = .55f, turnSpeed = 75;
        public float heightChangeDelay = .8f, heightDeadZone = .15f;

        float bodyYaw, lastRigYaw, beltHeight, turnSince = -1, heightSince = -1;
        Vector3 bodyCenter;
        bool initialized, followingTurn;
        public bool IsOccupied => flashlight != null && flashlight.IsDocked;

        void OnEnable() { initialized = false; RefreshPose(true); }
        void LateUpdate() => RefreshPose(false);

        public void RefreshPose(bool reset)
        {
            if (playerRoot == null || playerHead == null || dock == null) return;
            float rigYaw = playerRoot.eulerAngles.y;
            var headPlanar = Vector3.ProjectOnPlane(playerHead.forward, Vector3.up);
            var targetCenter = new Vector3(playerHead.position.x, playerRoot.position.y, playerHead.position.z);
            float desiredHeight = Mathf.Clamp(playerHead.position.y - playerRoot.position.y + heightOffset, minimumHeight, maximumHeight);
            if (reset || !initialized)
            {
                bodyYaw = rigYaw; lastRigYaw = rigYaw; beltHeight = desiredHeight;
                bodyCenter = targetCenter; initialized = true; turnSince = heightSince = -1;
                followingTurn = false;
            }
            bodyYaw += Mathf.DeltaAngle(lastRigYaw, rigYaw); lastRigYaw = rigYaw;
            bool reaching = false;
            if (!reset && palms != null)
                foreach (var palm in palms) if (palm != null && Vector3.Distance(palm.position, transform.position) < .45f) reaching = true;
            if (!reaching)
            {
                // Small leans and nods do not chase the head; larger sustained movements follow gradually.
                float distance = Vector3.Distance(bodyCenter, targetCenter);
                if (distance > .065f)
                    bodyCenter = distance > .65f ? targetCenter : Vector3.Lerp(bodyCenter, targetCenter, 1 - Mathf.Exp(-8 * Time.unscaledDeltaTime));
                if (Mathf.Abs(desiredHeight - beltHeight) > heightDeadZone)
                {
                    if (heightSince < 0) heightSince = Time.unscaledTime;
                    if (Time.unscaledTime - heightSince >= heightChangeDelay)
                        beltHeight = Mathf.MoveTowards(beltHeight, desiredHeight, .35f * Time.unscaledDeltaTime);
                }
                else heightSince = -1;
                if (headPlanar.sqrMagnitude > .25f)
                {
                    float headYaw = Quaternion.LookRotation(headPlanar).eulerAngles.y;
                    float delta = Mathf.DeltaAngle(bodyYaw, headYaw);
                    if (Mathf.Abs(delta) > headTurnDeadZone)
                    {
                        if (turnSince < 0) turnSince = Time.unscaledTime;
                        if (Time.unscaledTime - turnSince >= headTurnDelay) followingTurn = true;
                    }
                    else if (!followingTurn) turnSince = -1;
                    if (followingTurn)
                    {
                        // Complete the inferred torso turn after the delayed threshold; do not leave
                        // the holster permanently 70 degrees behind the body after a physical turn.
                        bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, headYaw, turnSpeed * Time.unscaledDeltaTime);
                        if (Mathf.Abs(Mathf.DeltaAngle(bodyYaw, headYaw)) < 5) { followingTurn = false; turnSince = -1; }
                    }
                }
            }
            else { turnSince = heightSince = -1; followingTurn = false; }
            // Teleport and floor-height changes always translate the belt, even while a hand is near it.
            if (Vector3.Distance(bodyCenter, targetCenter) > .65f) bodyCenter = targetCenter;
            bodyCenter.y = playerRoot.position.y;
            var rotation = Quaternion.Euler(0, bodyYaw, 0);
            transform.SetPositionAndRotation(bodyCenter + Vector3.up * beltHeight +
                rotation * new Vector3(side == BeltSide.Left ? -sideOffset : sideOffset, 0, forwardOffset), rotation);
            dock.localRotation = Quaternion.Euler(dockEuler);
            if (captureZone != null) captureZone.size = captureSize;
        }

        public bool ContainsGrip(HandheldFlashlight item)
        {
            if (!isActiveAndEnabled || captureZone == null || !captureZone.enabled || item != flashlight) return false;
            var p = captureZone.transform.InverseTransformPoint(item.grab.attachTransform.position) - captureZone.center;
            var half = captureZone.size * .5f;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }
    }
}
