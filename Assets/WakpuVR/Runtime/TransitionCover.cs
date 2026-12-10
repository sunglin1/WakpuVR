using UnityEngine;

namespace WakpuVR
{
    [DefaultExecutionOrder(-900)]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class TransitionCover : MonoBehaviour
    {
        private CanvasGroup cover;
        private SceneTransition owner;
        private void OnEnable()
        {
            cover = GetComponent<CanvasGroup>();
            owner = SceneTransition.Instance;
            if (owner != null) owner.RegisterCover(cover);
            else cover.alpha = 0f;
        }
        private void OnDisable()
        {
            if (owner != null) owner.UnregisterCover(cover);
        }
    }
}
