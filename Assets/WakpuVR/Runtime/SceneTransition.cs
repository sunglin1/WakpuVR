using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WakpuVR
{
    [DefaultExecutionOrder(-1000)]
    public sealed class SceneTransition : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.65f;
        private readonly List<CanvasGroup> covers = new List<CanvasGroup>();
        private float opacity = 1f;
        private bool loading;
        private Coroutine reveal;
        public static SceneTransition Instance { get; private set; }
        public bool IsTransitioning => loading || reveal != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        public void RegisterCover(CanvasGroup cover)
        {
            if (cover == null || covers.Contains(cover)) return;
            covers.Add(cover);
            cover.alpha = opacity;
        }

        public void UnregisterCover(CanvasGroup cover) => covers.Remove(cover);

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!loading) reveal = StartCoroutine(Reveal());
        }

        private IEnumerator Reveal()
        {
            yield return null;
            yield return FadeTo(0f);
            reveal = null;
        }

        public bool LoadScene(string sceneName, float delay = 0f)
        {
            if (loading || (reveal != null && delay <= 0f)) return false;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"Scene '{sceneName}' is missing from the enabled Scene List.", this);
                return false;
            }
            loading = true;
            StartCoroutine(Transition(sceneName, delay));
            return true;
        }

        private IEnumerator Transition(string sceneName, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            if (reveal != null) { StopCoroutine(reveal); reveal = null; }
            yield return FadeTo(1f);
            yield return null;
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (!load.isDone) yield return null;
            Time.timeScale = 1f;
            yield return null;
            yield return FadeTo(0f);
            loading = false;
        }

        private IEnumerator FadeTo(float target)
        {
            float start = opacity;
            for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                SetOpacity(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / fadeDuration)));
                yield return null;
            }
            SetOpacity(target);
        }

        private void SetOpacity(float value)
        {
            opacity = value;
            for (int i = covers.Count - 1; i >= 0; i--)
                if (covers[i] == null) covers.RemoveAt(i);
                else covers[i].alpha = opacity;
        }
    }
}
