public enum SfxId
{
    UiClick,
    Coin,
    Spend,
    StoreOpen,
    StoreClose,
    Error,
    RecipeLearn,
    ReportOpen,
    PlayerHurt,
    Gather,
    Portal,
    StepDone,
    // 저장된 값이 밀리지 않게 새 항목은 항상 뒤에 붙인다.
    Chop,
    CookStart,
    CookFlip,
    CookSuccess,
    CookFail,
    CookCollect,
    Swing,
    KnifeThrow,
    EnemyHit,
    EnemyCritical,
    EnemyDie,
    Pickup,
    Door,
    FootstepGrass,
    FootstepWood,
    FootstepStone,
    ChestOpen,
    ChestClose,
    Typing,
}

public enum FootstepSurface
{
    Grass,
    Wood,
    Stone,
}

public static class Sfx
{
    public static void Play(SfxId id) => SfxManager.Instance?.Play(id);
}
