using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
[DisallowMultipleComponent]
public class GatherableResource : MonoBehaviour, IInteractable
{
    [Serializable]
    public class GatherYield
    {
        public Item item;
        [Min(0)] public int minCount = 1;
        [Min(0)] public int maxCount = 1;
    }

    [Header("채집")]
    [SerializeField] private string resourceName = "사과나무";
    [SerializeField] private GatherYield[] yields = new GatherYield[0];
    [Tooltip("마우스 왼쪽 버튼을 누르고 있어야 하는 실제 시간(초)입니다.")]
    [Min(0.1f)]
    [SerializeField] private float gatherSeconds = 2f;
    [Tooltip("채집 중 체력이 깎이면 채집이 끊깁니다.")]
    [SerializeField] private bool cancelOnDamage = true;

    [Header("재생")]
    [Tooltip("채집 후 다시 열릴 때까지 걸리는 게임 시간(시간)입니다.")]
    [Min(0f)]
    [SerializeField] private float regrowGameHours = 6f;

    [Header("지급")]
    [SerializeField] private InventoryManager inventoryManager;
    [Tooltip("끄면 소지품 대신 발밑에 떨어뜨립니다. 켜 두어도 소지품이 가득 차면 떨어뜨립니다.")]
    [SerializeField] private bool giveToInventory = true;

    [Header("표시")]
    [Tooltip("채집할 수 있을 때만 켜 둘 오브젝트(열매 그림 등)입니다.")]
    [SerializeField] private SpriteRenderer harvestSprite;
    [SerializeField] private GameObject[] availableVisuals = new GameObject[0];
    [Tooltip("채집한 뒤 다시 열릴 때까지만 켜 둘 오브젝트입니다.")]
    [SerializeField] private GameObject[] depletedVisuals = new GameObject[0];
    [Tooltip("채집 게이지 위치입니다. 이 오브젝트 기준입니다.")]
    [SerializeField] private Vector2 barOffset = new Vector2(0f, 1.2f);
    [SerializeField] private Vector2 barSize = new Vector2(1f, 0.14f);
    [SerializeField] private Color barBackgroundColor = new Color(0.12f, 0.12f, 0.14f, 0.85f);
    [SerializeField] private Color barFillColor = new Color(0.98f, 0.78f, 0.25f);
    [SerializeField] private int barSortingOrder = 50;

    [Header("Runtime (read only during play)")]
    [SerializeField] private bool isAvailable = true;
    [SerializeField] private int minutesUntilRegrow;

    private bool isGathering;
    private float gatherElapsed;
    private float activeGatherSeconds;
    private GatheringStats activeGathering = new GatheringStats(0);
    private float healthAtStart;
    private PlayerHealth playerHealth;
    private TimeManager subscribedTimeManager;

    private Transform barRoot;
    private Transform barFill;
    private static Sprite solidSprite;

    public string ResourceName => resourceName;
    public bool IsAvailable => isAvailable;
    public bool IsGathering => isGathering;
    public int MinutesUntilRegrow => minutesUntilRegrow;

    private void Awake()
    {
        if (inventoryManager == null)
        {
            inventoryManager = FindAnyObjectByType<InventoryManager>();
        }
    }

    private void Start()
    {
        subscribedTimeManager = TimeManager.Instance;

        if (subscribedTimeManager != null)
        {
            subscribedTimeManager.OnMinuteChanged += HandleMinuteChanged;
        }
        else
        {
            Debug.LogWarning("[GatherableResource] TimeManager가 없어 채집 후 다시 열리지 않습니다.", this);
        }

        ApplyVisuals();
    }

    private void OnDestroy()
    {
        if (subscribedTimeManager != null)
        {
            subscribedTimeManager.OnMinuteChanged -= HandleMinuteChanged;
        }
    }

    private void OnDisable()
    {
        CancelGathering();
    }

    public void Interact()
    {
        if (!isAvailable || isGathering || Manager.Instance == null || !Manager.Instance.CanAct)
        {
            return;
        }

        if (!IsPlayerCloseEnough())
        {
            return;
        }

        isGathering = true;
        gatherElapsed = 0f;
        activeGathering = PlayerProgression.Current != null ? PlayerProgression.Current.Gathering : new GatheringStats(0);
        activeGatherSeconds = activeGathering.GetDuration(gatherSeconds);
        playerHealth = Manager.Instance.Vitality;
        healthAtStart = playerHealth != null ? playerHealth.Current : 0f;

        // 채집중 이동.공겨 막기
        Manager.Instance.isInteracting = true;
        SetBar(0f);
    }

    private void Update()
    {
        if (!isGathering)
        {
            return;
        }

        if (!ShouldKeepGathering())
        {
            CancelGathering();
            return;
        }

        gatherElapsed += Time.deltaTime;
        SetBar(gatherElapsed / activeGatherSeconds);

        if (gatherElapsed >= activeGatherSeconds)
        {
            FinishGathering();
        }
    }

    private bool ShouldKeepGathering()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.isPressed)
        {
            return false;
        }

        if (playerHealth != null)
        {
            if (playerHealth.IsDead)
            {
                return false;
            }

            if (cancelOnDamage && playerHealth.Current < healthAtStart)
            {
                return false;
            }

            healthAtStart = Mathf.Max(healthAtStart, playerHealth.Current);
        }

        return IsPlayerCloseEnough();
    }

    private void FinishGathering()
    {
        EndGathering();
        GiveYields();
        Sfx.Play(SfxId.Gather);

        isAvailable = false;
        minutesUntilRegrow = Mathf.Max(1, Mathf.RoundToInt(regrowGameHours * 60f));
        ApplyVisuals();
    }

    private void CancelGathering()
    {
        if (!isGathering)
        {
            return;
        }

        EndGathering();
    }

    private void EndGathering()
    {
        isGathering = false;
        gatherElapsed = 0f;
        HideBar();

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = false;
        }
    }

    private void GiveYields()
    {
        if (yields == null || inventoryManager == null)
        {
            return;
        }

        Vector3 dropPosition = Manager.Instance != null && Manager.Instance.player != null
            ? Manager.Instance.player.transform.position
            : transform.position;

        foreach (GatherYield gatherYield in yields)
        {
            if (gatherYield == null || gatherYield.item == null)
            {
                continue;
            }

            int count = UnityEngine.Random.Range(
                gatherYield.minCount,
                Mathf.Max(gatherYield.minCount, gatherYield.maxCount) + 1);

            count = activeGathering.GetYieldCount(count, UnityEngine.Random.value);
            for (int i = 0; i < count; i++)
            {
                if (giveToInventory && inventoryManager.TryAddItem(gatherYield.item))
                {
                    continue;
                }

                inventoryManager.SpawnDroppedItemAt(gatherYield.item, dropPosition);
            }
        }
    }

    private void HandleMinuteChanged()
    {
        if (isAvailable)
        {
            return;
        }

        minutesUntilRegrow--;

        if (minutesUntilRegrow <= 0)
        {
            Regrow();
        }
    }
    public void Regrow()
    {
        isAvailable = true;
        minutesUntilRegrow = 0;
        ApplyVisuals();
    }

    public void SetDepleted(int remainingGameMinutes)
    {
        if (remainingGameMinutes <= 0)
        {
            Regrow();
            return;
        }

        CancelGathering();
        isAvailable = false;
        minutesUntilRegrow = remainingGameMinutes;
        ApplyVisuals();
    }

    private void ApplyVisuals()
    {
        if (harvestSprite != null) harvestSprite.color = isAvailable ? Color.white : new Color(.65f, .65f, .65f, 1f);
        SetActiveAll(availableVisuals, isAvailable);
        SetActiveAll(depletedVisuals, !isAvailable);
    }

    private static void SetActiveAll(GameObject[] visuals, bool active)
    {
        if (visuals == null)
        {
            return;
        }

        foreach (GameObject visual in visuals)
        {
            if (visual != null)
            {
                visual.SetActive(active);
            }
        }
    }

    private bool IsPlayerCloseEnough()
    {
        if (Manager.Instance == null || Manager.Instance.player == null)
        {
            return false;
        }

        Vector2 playerPosition = Manager.Instance.player.transform.position;
        Vector2 closest = GetComponent<Collider2D>().ClosestPoint(playerPosition);
        return Vector2.Distance(playerPosition, closest) <= Manager.Instance.interactDistance;
    }

    private void SetBar(float ratio)
    {
        EnsureBar();
        ratio = Mathf.Clamp01(ratio);
        barRoot.gameObject.SetActive(true);

        float fillWidth = barSize.x * 0.94f;
        barFill.localScale = new Vector3(fillWidth * ratio, barSize.y * 0.7f, 1f);
        barFill.localPosition = new Vector3(-fillWidth * (1f - ratio) * 0.5f, 0f, 0f);
    }

    private void HideBar()
    {
        if (barRoot != null)
        {
            barRoot.gameObject.SetActive(false);
        }
    }

    private void EnsureBar()
    {
        if (barRoot != null)
        {
            return;
        }

        barRoot = new GameObject("GatherBar").transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = barOffset;

        Transform background = CreateBarPart("Background", barBackgroundColor, 0);
        background.localScale = new Vector3(barSize.x, barSize.y, 1f);
        barFill = CreateBarPart("Fill", barFillColor, 1);
    }

    private Transform CreateBarPart(string partName, Color color, int extraOrder)
    {
        GameObject part = new GameObject(partName);
        part.transform.SetParent(barRoot, false);

        SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = GetSolidSprite();
        renderer.color = color;
        renderer.sortingOrder = barSortingOrder + extraOrder;
        return part.transform;
    }

    private static Sprite GetSolidSprite()
    {
        if (solidSprite != null)
        {
            return solidSprite;
        }

        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        solidSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        solidSprite.name = "GatherBarSolid";
        return solidSprite;
    }

    [ContextMenu("Test/Regrow Now")]
    private void TestRegrow()
    {
        if (Application.isPlaying)
        {
            Regrow();
        }
    }

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }
}

