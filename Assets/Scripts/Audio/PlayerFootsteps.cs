using UnityEngine;

// 플레이어 위치 변화로 걸음을 판단하므로 이동 코드는 고치지 않는다.
[DisallowMultipleComponent]
public class PlayerFootsteps : MonoBehaviour
{
    [Tooltip("한 걸음에 해당하는 이동 거리입니다.")]
    [Min(0.1f)]
    [SerializeField] private float strideLength = 1.1f;
    [Min(0.05f)]
    [SerializeField] private float minInterval = 0.2f;
    [Tooltip("이보다 크게 한 번에 움직이면 순간이동으로 보고 무시합니다.")]
    [Min(0.5f)]
    [SerializeField] private float teleportDistance = 2f;

    private Transform player;
    private Vector2 lastPosition;
    private float travelled;
    private float lastStepTime;

    private void Update()
    {
        Manager manager = Manager.Instance;
        Transform current = manager != null && manager.player != null ? manager.player.transform : null;
        if (current != player)
        {
            player = current;
            if (player != null) lastPosition = player.position;
            travelled = 0f;
        }
        if (player == null) return;

        Vector2 position = player.position;
        float moved = Vector2.Distance(position, lastPosition);
        lastPosition = position;
        if (moved > teleportDistance || Time.timeScale <= 0f || manager.isInteracting)
        {
            travelled = 0f;
            return;
        }

        travelled += moved;
        if (travelled < strideLength || Time.time - lastStepTime < minInterval) return;
        travelled = 0f;
        lastStepTime = Time.time;
        Sfx.Play(StepFor(position));
    }

    private static SfxId StepFor(Vector2 position)
    {
        BgmZone zone = BgmManager.FindZone(position);
        switch (zone != null ? zone.Footstep : FootstepSurface.Grass)
        {
            case FootstepSurface.Wood: return SfxId.FootstepWood;
            case FootstepSurface.Stone: return SfxId.FootstepStone;
            default: return SfxId.FootstepGrass;
        }
    }
}
