using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WakpuVR
{
    public sealed class PrototypeGameOver : MonoBehaviour
    {
        [SerializeField] private FearSystem fear;
        [SerializeField] private PrototypeHUD hud;
        [SerializeField] private CanvasGroup gameOverPanel;
        [SerializeField] private AudioSource gameOverSound;

        [SerializeField] private Behaviour[] controlsToDisable;
        [SerializeField, Min(0f)] private float fadeDuration = 1f;
        public bool IsGameOver { get; private set; }
        public bool IsGameCleared { get; private set; }
        public bool IsGameFinished => IsGameOver || IsGameCleared;

        public void Configure(FearSystem fearSystem, PrototypeHUD prototypeHud, Image fade, Behaviour[] controls)
        {
            fear = fearSystem;
            hud = prototypeHud;
            controlsToDisable = controls;
        }

        private void Start()
        {
            if (fear != null) fear.FearChanged += OnFearChanged;
        }

        private void OnDestroy()
        {
            if (fear != null) fear.FearChanged -= OnFearChanged;
        }

        private void OnFearChanged(float current, float maximum)
        {
            if (current >= maximum) EndGame();
        }

        public void EndGame()
        {
            if (IsGameFinished) return;
            IsGameOver = true;
            fear?.SetFear(fear.MaximumFear);
            DisableLocomotion();
            StartCoroutine(Fade());
            if (gameOverSound != null) gameOverSound.Play();
            SceneTransition.Instance?.LoadScene("Title", 2f);
        }

        public bool CompleteGame()
        {
            if (IsGameFinished) return false;
            IsGameCleared = true;
            DisableLocomotion();
            return true;
        }

        private void DisableLocomotion()
        {
            if (controlsToDisable == null) return;
            foreach (Behaviour control in controlsToDisable)
                if (control != null) control.enabled = false;
        }

        private IEnumerator Fade()
        {
            if (gameOverPanel != null)
            {
                for (float elapsed = 0f; elapsed < fadeDuration; elapsed += Time.unscaledDeltaTime)
                {
                    gameOverPanel.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeDuration));
                    yield return null;
                }

                gameOverPanel.alpha = 1f;
            }
        }
    }
}
