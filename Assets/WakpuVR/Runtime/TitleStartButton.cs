using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace WakpuVR
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class TitleStartButton : MonoBehaviour
    {
        private XRSimpleInteractable interactable;
        private bool requested;
        private void Awake() => interactable = GetComponent<XRSimpleInteractable>();
        private void OnEnable() => interactable.selectEntered.AddListener(OnSelect);
        private void OnDisable() => interactable.selectEntered.RemoveListener(OnSelect);
        private void OnSelect(SelectEnterEventArgs args) => StartGame();
        public void StartGame()
        {
            if (requested || SceneTransition.Instance == null) return;
            requested = SceneTransition.Instance.LoadScene("Wakpu_Map");
            if (requested) interactable.enabled = false;
        }
    }
}
