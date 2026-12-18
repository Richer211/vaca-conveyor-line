using UnityEngine;

namespace Vaca.Conveyors
{
    public class ConveyorProduct : MonoBehaviour
    {
        public ConveyorSegment Segment;
        public float Distance;
        public float LengthAlongBelt = 0.2f;
        public float WaitAtEnd;

        public void ApplyPose()
        {
            if (Segment == null || Segment.Entry == null || Segment.Exit == null)
                return;
            float length = Segment.Length;
            float t = length <= 0.0001f ? 0f : Mathf.Clamp01(Distance / length);
            transform.SetPositionAndRotation(Segment.GetPoint(t), Segment.GetRotation());
        }
    }
}
