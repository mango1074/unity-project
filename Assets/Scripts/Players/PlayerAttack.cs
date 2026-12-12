using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.EventSystems;

public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private GameObject[] attackArea;
    private Animator animator;
    private KnifeShoot knifeShoot;
    private Coroutine attackRoutine;
    private WaitForSeconds hitDelay;
    private WaitForFixedUpdate hitFrame;
    private bool charging, chargeSoundPlayed;
    private bool releaseQueued, queuedHeavy;
    private float chargeStarted;
    public float ChargeProgress => charging && PlayerCombatSkills.Current != null && PlayerCombatSkills.Current.HeavyAttackUnlocked
        ? Mathf.Clamp01((Time.time - chargeStarted) / PlayerCombatSkills.Current.heavyChargeTime) : 0f;
    public bool IsCharging => charging;
    public float ChargeMovementMultiplier => charging && isActiveAndEnabled && PlayerCombatSkills.Current != null
        ? Mathf.Clamp01(PlayerCombatSkills.Current.heavyChargeMoveMultiplier) : 1f;
    private void Awake()
    {
        animator = GetComponentInParent<Animator>();
        knifeShoot = FindAnyObjectByType<KnifeShoot>();
        hitDelay = new WaitForSeconds(0.02f);
        hitFrame = new WaitForFixedUpdate();
    }
    public void AttackStart()
    {
        if (Manager.Instance == null || !Manager.Instance.CanAct ||
            Mouse.current == null || Mouse.current.rightButton.isPressed ||
            (knifeShoot != null && knifeShoot.IsAiming) || Camera.main == null || Time.timeScale <= 0f || charging ||
            GameSaveManager.BlocksGameplayInput || NpcServicePause.BlocksWorldInput ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            return;
        if (PlayerCombatSkills.Current != null && PlayerCombatSkills.Current.HeavyAttackUnlocked)
        {
            // 기술 습득 후에는 놓는 순간 한 번만 공격한다. 강공격과 일반 공격이 겹치지 않는다.
            charging = true;
            chargeSoundPlayed = false;
            chargeStarted = Time.time;
            return;
        }
        if (!Manager.Instance.isAttacking) attackRoutine = StartCoroutine(AttackRoutine());
    }

    private void Update()
    {
        if (!charging && !releaseQueued) return;
        // 테스트 해금을 끈 경우 이미 모으던 강공격도 내보내지 않는다.
        if (PlayerCombatSkills.Current == null || !PlayerCombatSkills.Current.HeavyAttackUnlocked)
        { CancelCharge(); return; }
        if (Manager.Instance == null || !Manager.Instance.CanAct ||
            Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput || Mouse.current == null ||
            Mouse.current.rightButton.isPressed || (knifeShoot != null && knifeShoot.IsAiming) ||
            NpcServicePause.BlocksWorldInput)
        { CancelCharge(); return; }
        if (ChargeProgress >= 1f && !chargeSoundPlayed) { chargeSoundPlayed = true; Sfx.Play(SfxId.StepDone); }
        // 누르기 시작한 상태를 이미 기억하므로, 놓친 release 프레임에도 한 번만 실행한다.
        if (charging && !Mouse.current.leftButton.isPressed)
        {
            // 대기 중인 한 번의 공격과 새로 누른 충전을 별도로 유지한다.
            // 빠른 연타는 한 칸만 예약하며, 완성한 강공격을 짧은 클릭이 덮어쓰지 않는다.
            queuedHeavy = (releaseQueued && queuedHeavy) || ChargeProgress >= 1f;
            charging = false;
            releaseQueued = true;
        }
        // 충전은 직전 공격의 후딜 중에도 받되, 실제 공격은 후딜 종료 후 한 번만 실행한다.
        if (releaseQueued && !Manager.Instance.isAttacking)
        {
            releaseQueued = false;
            attackRoutine = StartCoroutine(queuedHeavy ? HeavyRoutine() : AttackRoutine());
        }
    }

    private IEnumerator HeavyRoutine()
    {
        var manager = Manager.Instance;
        var skills = PlayerCombatSkills.Current;
        manager.isAttacking = true;
        Vector2 origin = manager.player.transform.position;
        Vector2 direction = ((Vector2)Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue()) - origin).normalized;
        if (direction == Vector2.zero) direction = Vector2.down;
        animator.SetFloat("AttackX", direction.x);
        animator.SetFloat("AttackY", direction.y);
        animator.SetTrigger("DoAttack");
        yield return new WaitForSeconds(0.12f);
        if (manager.CanAct)
        {
            origin = manager.player.transform.position;
            Sfx.Play(SfxId.Swing);
            var hit = new HashSet<Enemy>();
            CombatSkillVfx.Play(origin, direction, skills.heavyRange, false, skills.heavyHalfAngle);
            PlayerSkillHit.Area(origin, direction, skills.heavyRange, skills.heavyHalfAngle, skills.heavyDamageMultiplier, hit);
        }
        yield return new WaitForSeconds(Mathf.Max(0.25f, manager.Stats.Current.attackInterval)
            + Mathf.Max(0f, skills.heavyExtraRecoveryTime));
        manager.isAttacking = false;
        attackRoutine = null;
    }
    private IEnumerator AttackRoutine()
    {
        Manager.Instance.isAttacking = true;
        Sfx.Play(SfxId.Swing);
        float startedAt = Time.time;
        float interval = Manager.Instance.Stats != null ? Manager.Instance.Stats.Current.attackInterval : 0.5f;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);
        Vector2 mouseDir = (mouseWorldPos - transform.position).normalized;

        animator.SetFloat("AttackX", mouseDir.x);
        animator.SetFloat("AttackY", mouseDir.y);

        // 공격 트리거 작동 (현재의 LastMoveX, Y 기반으로 공격 시작)
        animator.SetTrigger("DoAttack");

        int activeAttackArea;
        if (Mathf.Abs(mouseDir.x) <= Mathf.Abs(mouseDir.y))
        {
            activeAttackArea = mouseDir.y < 0 ? 0 : 1;
        }
        else
        {
            activeAttackArea = mouseDir.x < 0 ? 2 : 3;
        }

        yield return hitDelay;
        if (!Manager.Instance.CanAct)
        {
            Manager.Instance.isAttacking = false;
            attackRoutine = null;
            yield break;
        }
        attackArea[activeAttackArea].SetActive(true);
        yield return hitFrame;
        attackArea[activeAttackArea].SetActive(false);

        yield return new WaitForSeconds(Mathf.Max(0, interval - (Time.time - startedAt)));

        Manager.Instance.isAttacking = false;
        attackRoutine = null;
    }

    public void CancelAttack()
    {
        CancelCharge();
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = null;
        if (attackArea != null)
            foreach (GameObject area in attackArea)
                if (area != null) area.SetActive(false);
        if (Manager.Instance != null) Manager.Instance.isAttacking = false;
        // 종료/스크립트 재로드 중에는 Animator가 이미 해제되었을 수 있다.
        if (animator != null && animator.isActiveAndEnabled && animator.isInitialized)
            animator.ResetTrigger("DoAttack");
    }

    public void CancelCharge()
    {
        charging = false;
        releaseQueued = false;
        queuedHeavy = false;
    }

    private void OnDisable() => CancelAttack();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelAttack(); }
}
