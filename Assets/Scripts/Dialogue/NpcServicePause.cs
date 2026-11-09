using UnityEngine;

// Keeps the handoff from a paused conversation to its service window modal.
internal sealed class NpcServicePause
{
    private static NpcServicePause active;
    internal static bool BlocksWorldInput => active != null && active.ownsPause;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    private Manager owner;
    private float previousTimeScale;
    private bool ownsPause;

    internal bool TryAcquire()
    {
        var manager = Manager.Instance;
        if (ownsPause || manager == null || manager.isInteracting || Time.timeScale <= 0 ||
            GameSaveManager.BlocksGameplayInput || (manager.Vitality != null && manager.Vitality.IsDead)) return false;
        owner = manager; previousTimeScale = Time.timeScale; ownsPause = true; active = this;
        manager.player.GetComponentInChildren<PlayerAttack>()?.CancelAttack();
        manager.player.GetComponentInChildren<KnifeShoot>()?.CancelAim();
        var body = manager.player.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
        manager.isInteracting = true; Time.timeScale = 0;
        return true;
    }

    internal void Maintain()
    {
        if (!ownsPause) return;
        if (owner == null || owner != Manager.Instance) { ownsPause = false; owner = null; if (active == this) active = null; return; }
        Time.timeScale = 0; owner.isInteracting = true;
    }

    internal void Release()
    {
        if (!ownsPause) return;
        ownsPause = false;
        if (active == this) active = null;
        NpcDialogueUI.BlockWorldInputThroughNextFrame();
        if (!GameSaveManager.BlocksGameplayInput && owner != null && owner == Manager.Instance)
        {
            Time.timeScale = previousTimeScale;
            owner.isInteracting = false;
        }
        owner = null;
    }
}
