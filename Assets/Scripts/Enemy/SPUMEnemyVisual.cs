using UnityEngine;

/// <summary>SPUM 외형만 제어한다. 이동과 피해 판정은 Enemy가 담당한다.</summary>
public class SPUMEnemyVisual : MonoBehaviour
{
    [SerializeField] private SPUM_Prefabs spum;
    [SerializeField, Min(0)] private int idleIndex;
    [SerializeField, Min(0)] private int moveIndex;
    [SerializeField, Min(0)] private int attackIndex;
    [SerializeField, Min(0)] private int damagedIndex;
    [Header("Facing")]
    [SerializeField, Min(0f)] private float turnDuration = 0.12f;
    [SerializeField, Range(0f, 1f)] private float facingDeadZone = 0.15f;
    private bool initialized;
    private bool frozen;
    private PlayerState? currentState;
    private Vector3 originalScale;
    private float targetScaleX;

    public Animator AnimationController => spum != null ? spum._anim : null;
    // 반전 중에는 현재 스케일이 0을 지나므로, 확정한 방향을 기준으로 한다.
    public Vector2 HorizontalFacingDirection => targetScaleX < 0f ? Vector2.right : Vector2.left;

    private void OnEnable()
    {
        // 실행 중 스크립트를 다시 컴파일하면 Dictionary는 복원되지 않는다.
        if (initialized && spum != null && !spum.StateAnimationPairs.ContainsKey("IDLE"))
        {
            // 기존 컨트롤러는 보존하고, 직렬화되지 않는 목록 연결만 복구한다.
            spum.StateAnimationPairs["IDLE"] = spum.IDLE_List;
            spum.StateAnimationPairs["MOVE"] = spum.MOVE_List;
            spum.StateAnimationPairs["ATTACK"] = spum.ATTACK_List;
            spum.StateAnimationPairs["DAMAGED"] = spum.DAMAGED_List;
            spum.StateAnimationPairs["DEBUFF"] = spum.DEBUFF_List;
            spum.StateAnimationPairs["DEATH"] = spum.DEATH_List;
            spum.StateAnimationPairs["OTHER"] = spum.OTHER_List;
            currentState = null;
        }
    }

    public void Initialize()
    {
        if (initialized) return;
        if (spum == null) spum = GetComponentInChildren<SPUM_Prefabs>(true);
        if (spum == null || spum._anim == null)
            throw new System.InvalidOperationException("SPUMEnemyVisual에 SPUM_Prefabs와 Animator를 연결하세요.");
        ResetUnitRootPosition();
        originalScale = spum.transform.localScale;
        targetScaleX = originalScale.x;
        if (spum.IDLE_List.Count == 0 || spum.MOVE_List.Count == 0 || spum.ATTACK_List.Count == 0 || spum.DAMAGED_List.Count == 0)
            spum.PopulateAnimationLists();
        if (idleIndex >= spum.IDLE_List.Count || moveIndex >= spum.MOVE_List.Count || attackIndex >= spum.ATTACK_List.Count)
            throw new System.InvalidOperationException("SPUM의 IDLE/MOVE/ATTACK 클립 목록과 인덱스를 확인하세요.");
        spum.OverrideControllerInit();
        if (damagedIndex < 0 || damagedIndex >= spum.DAMAGED_List.Count || spum.DAMAGED_List[damagedIndex] == null)
            Debug.LogWarning("SPUM의 DAMAGED 클립 목록과 Damaged Index를 확인하세요.", this);
        initialized = true;
    }

    public void ResetVisual()
    {
        Initialize();
        frozen = false;
        spum._anim.enabled = true;
        spum._anim.speed = 1f;
        spum.transform.localScale = originalScale;
        targetScaleX = originalScale.x;
        spum._anim.Rebind();
        currentState = null;
        SetState(PlayerState.IDLE, idleIndex);
        spum._anim.Update(0f);
        ResetUnitRootPosition();
    }

    public void SetLocomotion(Vector2 direction)
    {
        if (frozen) return;
        Face(direction);
        bool moving = direction.sqrMagnitude > 0.0001f;
        SetState(moving ? PlayerState.MOVE : PlayerState.IDLE, moving ? moveIndex : idleIndex);
    }

    public void PlayAttack(Vector2 direction)
    {
        if (frozen) return;
        Face(direction);
        currentState = null; // 연속 공격도 매번 트리거한다.
        SetState(PlayerState.ATTACK, attackIndex);
    }

    public void PlayDamaged()
    {
        if (frozen || damagedIndex < 0 || damagedIndex >= spum.DAMAGED_List.Count
            || spum.DAMAGED_List[damagedIndex] == null) return;

        // 연속 피격에도 다시 재생한다. 이동 bool 갱신은 피격 클립을 중단하지 않는다.
        spum._anim.ResetTrigger("2_Attack");
        currentState = null;
        SetState(PlayerState.DAMAGED, damagedIndex);
    }

    public void FreezeIdle()
    {
        // 회전 중 사망해도 납작해진 중간 모습으로 고정되지 않도록 한다.
        Vector3 scale = spum.transform.localScale;
        scale.x = targetScaleX;
        spum.transform.localScale = scale;
        // 이전 공격 트리거/전환을 비우고 SPUM 기본 Idle을 즉시 평가한다.
        spum._anim.Rebind();
        currentState = null;
        SetState(PlayerState.IDLE, idleIndex);
        spum._anim.Update(0f);
        ResetUnitRootPosition();
        spum._anim.speed = 0f;
        spum._anim.enabled = false; // 애니메이션이 페이드 색상을 덮어쓰지 않도록 한다.
        frozen = true;
    }

    private void SetState(PlayerState state, int index)
    {
        if (currentState == state) return;
        spum.PlayAnimation(state, index);
        currentState = state;
    }

    private void Face(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        if (Mathf.Abs(direction.normalized.x) <= facingDeadZone) return;
        targetScaleX = Mathf.Abs(originalScale.x) * (direction.x > 0f ? -1f : 1f);
    }

    private void LateUpdate()
    {
        if (!initialized || frozen) return;
        // Legacy 0_Damaged가 Animator 루트 X를 -0.15625로 기록한다.
        // 물리/공격 기준점은 유지하고 하위 Root의 몸체 애니메이션만 허용한다.
        ResetUnitRootPosition();
        // 물리 루트는 건드리지 않고 외형만 짧게 접었다 펼치며 반전한다.
        Vector3 scale = spum.transform.localScale;
        scale.x = turnDuration <= 0f ? targetScaleX : Mathf.MoveTowards(
            scale.x, targetScaleX, 2f * Mathf.Abs(originalScale.x) * Time.deltaTime / turnDuration);
        spum.transform.localScale = scale;
    }

    private void ResetUnitRootPosition()
    {
        spum._anim.transform.localPosition = Vector3.zero;
    }
}
