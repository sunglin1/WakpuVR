
using System.Collections;
using UnityEngine;
using WakpuVR;

[RequireComponent(typeof(BoxCollider))]
public class EndingTrigger : MonoBehaviour
{
    [Header("VR Player")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private PrototypeGameOver gameState;

    [Header("Ending")]
    [SerializeField] private bool triggerOnce = true;

    private BoxCollider triggerBox;
    private bool hasTriggered;
    private bool returnRequested;

    private void Awake()
    {
        triggerBox = GetComponent<BoxCollider>();
        triggerBox.isTrigger = true;
    }

    private void OnEnable()
    {
        if (dialogueManager != null) dialogueManager.EndingNarrationCompleted += OnEndingCompleted;
    }

    private void OnDisable()
    {
        if (dialogueManager != null) dialogueManager.EndingNarrationCompleted -= OnEndingCompleted;
        StopAllCoroutines();
    }

    private void OnEndingCompleted()
    {
        if (!hasTriggered || returnRequested) return;
        returnRequested = true;
        StartCoroutine(ReturnToTitle());
    }

    private IEnumerator ReturnToTitle()
    {
        while (SceneTransition.Instance != null && SceneTransition.Instance.IsTransitioning) yield return null;
        if (SceneTransition.Instance != null) SceneTransition.Instance.LoadScene("Title");
        else Debug.LogError("A Scene Transition is required to return from the ending.", this);
    }

    private void Update()
    {
        if (hasTriggered && triggerOnce)
            return;

        if (playerCamera == null)
            return;

        // 카메라의 월드 좌표를 박스의 로컬 좌표로 변환
        Vector3 localPosition =
            transform.InverseTransformPoint(playerCamera.position);

        // BoxCollider의 실제 범위 안에 있는지 확인
        Vector3 halfSize = triggerBox.size * 0.5f;
        Vector3 offset = localPosition - triggerBox.center;

        bool inside =
            Mathf.Abs(offset.x) <= halfSize.x &&
            Mathf.Abs(offset.y) <= halfSize.y &&
            Mathf.Abs(offset.z) <= halfSize.z;

        if (inside)
        {

            PlayEnding();
        }
    }

    private void PlayEnding()
    {
        if (dialogueManager == null)
        {
            Debug.LogError("[Ending] DialogueManager.Instance가 null입니다!");
            return;
        }

        if (gameState != null && !gameState.CompleteGame()) return;
        hasTriggered = true;

        dialogueManager.PlayEndingNarration();
    }
}
