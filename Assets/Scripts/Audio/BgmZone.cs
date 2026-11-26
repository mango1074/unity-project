using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class BgmZone : MonoBehaviour
{
    private static readonly List<BgmZone> zones = new List<BgmZone>();

    [SerializeField] private Vector2 size = new Vector2(20f, 20f);
    [SerializeField] private AudioClip dayClip;
    [Tooltip("비워 두면 밤에도 낮 음악을 틉니다.")]
    [SerializeField] private AudioClip nightClip;
    [Tooltip("영역이 겹치면 높은 쪽이 이깁니다.")]
    [SerializeField] private int priority;
    [Tooltip("보스전 중이면 보스 음악으로 바뀝니다.")]
    [SerializeField] private bool combat;
    [SerializeField] private FootstepSurface footstep;

    public static IReadOnlyList<BgmZone> All => zones;
    public int Priority => priority;
    public bool Combat => combat;
    public FootstepSurface Footstep => footstep;
    public float Area => size.x * size.y;

    public AudioClip GetClip(bool night) => night && nightClip != null ? nightClip : dayClip;

    public bool Contains(Vector2 point)
    {
        Vector2 offset = point - (Vector2)transform.position;
        return Mathf.Abs(offset.x) <= size.x * 0.5f && Mathf.Abs(offset.y) <= size.y * 0.5f;
    }

    private void OnEnable() => zones.Add(this);
    private void OnDisable() => zones.Remove(this);

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
