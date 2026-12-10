using System.Collections;
using UnityEngine;

namespace WakpuVR
{
    public sealed class WakpuBallRespawner : MonoBehaviour
    {
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private WakpuBall currentBall;
        [SerializeField, Min(0f)] private float respawnDelay = 2.5f;
        private Coroutine respawn;

        private void OnEnable()
        {
            if (currentBall == null) return;
            currentBall.Depleted += OnBallDepleted;
            if (currentBall.RemainingUses == 0 && !currentBall.gameObject.activeSelf)
                respawn = StartCoroutine(RespawnAfterDelay());
        }

        private void OnDisable()
        {
            if (currentBall != null) currentBall.Depleted -= OnBallDepleted;
            if (respawn != null) StopCoroutine(respawn);
            respawn = null;
        }

        private void OnBallDepleted(WakpuBall ball)
        {
            if (respawn == null) respawn = StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(Mathf.Max(respawnDelay, currentBall.DepletionDuration));
            Transform point = spawnPoint != null ? spawnPoint : transform;
            currentBall.ResetForRespawn(point.position, point.rotation);
            respawn = null;
        }
    }
}
