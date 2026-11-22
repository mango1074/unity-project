using UnityEngine;

// 스토리 장면에서만 켜지는 소품/인물. 시간이 멈춰 있어도 움직인다.
public class StoryActor : MonoBehaviour
{
    [Header("등장")]
    [Min(0)] [SerializeField] private int startLine;
    [SerializeField] private bool hiddenUntilStart;
    [Min(0f)] [SerializeField] private float delay;
    [Tooltip("이 대사부터 사라집니다. -1이면 끝까지 남습니다.")]
    [Min(-1)] [SerializeField] private int endLine = -1;

    [Header("걷기")]
    [SerializeField] private Vector2 moveBy;
    [Min(0.1f)] [SerializeField] private float speed = 2f;
    [SerializeField] private Vector2 facing = Vector2.down;
    [SerializeField] private bool hideOnArrive;

    private Vector3 origin;
    private Vector3 baseScale;
    private Renderer[] renderers;
    private Animator[] animators;
    private bool captured;
    private bool started;
    private bool arrived;
    private float elapsed;

    private void OnEnable()
    {
        if (!captured)
        {
            captured = true;
            origin = transform.localPosition;
            baseScale = transform.localScale;
            renderers = GetComponentsInChildren<Renderer>(true);
            animators = GetComponentsInChildren<Animator>(true);
        }

        started = arrived = false;
        elapsed = 0f;
        transform.localPosition = origin;
        transform.localScale = baseScale;
        foreach (Animator animator in animators) animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        Show(!hiddenUntilStart);
        Face(facing, false);
    }

    internal void OnLine(int line)
    {
        if (line >= startLine) started = true;
        if (endLine < 0 || line < endLine) return;
        arrived = true;
        Show(false);
    }

    private void Update()
    {
        if (!started || arrived) return;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < delay) return;
        float time = elapsed - delay;

        if (hiddenUntilStart)
        {
            Show(true);
            float pop = Mathf.Clamp01(time / 0.2f);
            transform.localScale = baseScale * (pop * (1f + 0.3f * Mathf.Sin(pop * Mathf.PI)));
        }

        float distance = moveBy.magnitude;
        if (distance <= 0f)
        {
            arrived = time >= 0.2f;
            return;
        }

        float travelled = Mathf.Min(distance, time * speed);
        transform.localPosition = origin + (Vector3)(moveBy / distance * travelled);
        arrived = travelled >= distance;
        Face(moveBy / distance, !arrived);
        if (arrived && hideOnArrive) Show(false);
    }

    private void Show(bool visible)
    {
        foreach (Renderer target in renderers)
            if (target != null) target.enabled = visible;
    }

    private void Face(Vector2 direction, bool moving)
    {
        foreach (Animator animator in animators)
        {
            if (!animator.isActiveAndEnabled || !HasParameter(animator, "IsMoving")) continue;
            animator.SetFloat("MoveX", moving ? direction.x : 0f);
            animator.SetFloat("MoveY", moving ? direction.y : 0f);
            animator.SetFloat("LastMoveX", direction.x);
            animator.SetFloat("LastMoveY", direction.y);
            animator.SetBool("IsMoving", moving);
        }
    }

    private static bool HasParameter(Animator animator, string parameterName)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.name == parameterName) return true;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        if (moveBy == Vector2.zero) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + (Vector3)moveBy);
        Gizmos.DrawWireSphere(transform.position + (Vector3)moveBy, 0.2f);
    }
}
