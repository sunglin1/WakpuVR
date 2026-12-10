using UnityEngine;

namespace WakpuVR
{
    /// <summary>Explicit Walkway flight bounds, also used without physics trigger callbacks.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class GhostStairZone : MonoBehaviour
    {
        public Vector3 AscentDirection => transform.forward;
        public bool Contains(Vector3 position)
        {
            var box = GetComponent<BoxCollider>();
            Vector3 point = transform.InverseTransformPoint(position) - box.center;
            Vector3 half = box.size * 0.5f;
            return Mathf.Abs(point.x) <= half.x && Mathf.Abs(point.y) <= half.y && Mathf.Abs(point.z) <= half.z;
        }
    }
}
