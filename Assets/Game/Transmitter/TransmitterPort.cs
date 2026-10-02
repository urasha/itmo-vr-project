using UnityEngine;

namespace LastSignal.Game
{
    public enum TransmitterLine { Power, Data, Output }
    public enum TransmitterPortRole { Power, Data, Output, Reserve }

    public sealed class TransmitterPort : MonoBehaviour
    {
        public TransmitterPortRole role;
        public Transform seat;
        public Renderer indicator;
        public Material offMaterial, readyMaterial, warningMaterial;
        [Range(.06f, .14f)] public float snapRadius = .105f;
        public TetheredPlug Occupant { get; internal set; }
        public bool Damaged => role == TransmitterPortRole.Output;
        public bool Correct => Occupant != null && !Damaged &&
            (role == TransmitterPortRole.Power && Occupant.line == TransmitterLine.Power ||
             role == TransmitterPortRole.Data && Occupant.line == TransmitterLine.Data ||
             role == TransmitterPortRole.Reserve && Occupant.line == TransmitterLine.Output);

        public void Refresh(bool powered)
        {
            indicator.sharedMaterial = !powered ? offMaterial : Correct ? readyMaterial :
                Occupant != null || Damaged ? warningMaterial : offMaterial;
        }
    }
}
