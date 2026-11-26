using UnityEngine;

// 다른 시스템의 이벤트를 받아 효과음을 낸다. 그쪽 코드는 고치지 않는다.
[DisallowMultipleComponent]
public class SfxGameHooks : MonoBehaviour
{
    private MoneyManager money;
    private StoreManager store;
    private RecipeBookManager recipes;
    private PlayerHealth health;
    private int lastMoney = -1;

    private void OnEnable() => TableSlot.ServeRejected += OnServeRejected;

    private void OnDisable()
    {
        TableSlot.ServeRejected -= OnServeRejected;
        Unbind();
    }

    private void Update()
    {
        if (money != MoneyManager.Instance) Rebind(ref money, MoneyManager.Instance);
        if (store != StoreManager.Instance) Rebind(ref store, StoreManager.Instance);
        if (recipes != RecipeBookManager.Instance) Rebind(ref recipes, RecipeBookManager.Instance);
        PlayerHealth vitality = Manager.Instance != null ? Manager.Instance.Vitality : null;
        if (health != vitality) Rebind(ref health, vitality);
    }

    private void Rebind<T>(ref T field, T next) where T : Object
    {
        Subscribe(field, false);
        field = next;
        Subscribe(field, true);
    }

    private void Subscribe(Object target, bool on)
    {
        if (target == null) return;
        switch (target)
        {
            case MoneyManager m:
                if (on) { m.MoneyChanged += OnMoneyChanged; lastMoney = m.CurrentMoney; }
                else m.MoneyChanged -= OnMoneyChanged;
                break;
            case StoreManager s:
                if (on) s.OnStoreOpenStateChanged += OnStoreOpenChanged;
                else s.OnStoreOpenStateChanged -= OnStoreOpenChanged;
                break;
            case RecipeBookManager r:
                if (on) r.RecipeUnlocked += OnRecipeUnlocked;
                else r.RecipeUnlocked -= OnRecipeUnlocked;
                break;
            case PlayerHealth h:
                if (on) h.Damaged += OnDamaged;
                else h.Damaged -= OnDamaged;
                break;
        }
    }

    private void Unbind()
    {
        Subscribe(money, false);
        Subscribe(store, false);
        Subscribe(recipes, false);
        Subscribe(health, false);
        money = null;
        store = null;
        recipes = null;
        health = null;
    }

    // 불러오기 중에 돈이 다시 채워질 때는 소리를 내지 않는다.
    private static bool IsPlaying
    {
        get
        {
            GameSaveManager save = GameSaveManager.Instance;
            return save == null || (save.HasSession && !save.IsBusy);
        }
    }

    private void OnMoneyChanged(int current)
    {
        int previous = lastMoney;
        lastMoney = current;
        if (previous < 0 || !IsPlaying) return;
        if (current > previous) Sfx.Play(SfxId.Coin);
        else if (current < previous) Sfx.Play(SfxId.Spend);
    }

    private void OnStoreOpenChanged(bool open)
    {
        if (IsPlaying) Sfx.Play(open ? SfxId.StoreOpen : SfxId.StoreClose);
    }

    private void OnRecipeUnlocked(CookingRecipe recipe)
    {
        if (IsPlaying) Sfx.Play(SfxId.RecipeLearn);
    }

    private void OnDamaged(float amount) => Sfx.Play(SfxId.PlayerHurt);

    private void OnServeRejected(TableSlot slot, string reason) => Sfx.Play(SfxId.Error);
}
