using Unity.VisualScripting;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class KnifeShoot : MonoBehaviour
{
    [SerializeField] private float fireCooldown = 0.1f; // 발사 쿨타임(연사 방지)
    [SerializeField] private LayerMask obstacleLayerMask;
    [Header("Throw Preview")]
    [SerializeField, Min(0.01f)] private float previewDashLength = 0.25f;
    [SerializeField, Min(0.01f)] private float previewDashGap = 0.15f;
    [Header("Knife Pillar")]
    [SerializeField, Min(1)] private int maxPillarCount = 1;
    public int PillarCapacity => Manager.Instance != null && Manager.Instance.Stats != null && Manager.Instance.Stats.HasBaseData
        ? Manager.Instance.Stats.MaxPillarCount : Mathf.Max(0, maxPillarCount);
    [SerializeField] private Vector2 pillarColliderSize = new Vector2(0.65f, 0.8f);
    [SerializeField] private Vector2 pillarColliderOffset = Vector2.zero;
    [SerializeField] private Vector3 pillarInstallOffset = Vector3.zero;
    [SerializeField] private Vector2 pillarVisualSize = new Vector2(0.16f, 0.9f);
    [SerializeField] private Color pillarColor = new Color(1f, 0.78f, 0.05f, 1f);
    [SerializeField] private int pillarSortingOrder = 2;

    private Camera mainCamera;
    private LineRenderer previewLine;
    private readonly List<LineRenderer> previewDashes = new List<LineRenderer>();
    private readonly Queue<GameObject> installedPillars = new Queue<GameObject>();
    private Transform firePoint;       // 화살이 생성될 위치 (플레이어의 위치)
    private static Sprite pillarShapeSprite;
    private int obstacleLayer;
    private ContactFilter2D previewFilter;
    private readonly List<RaycastHit2D> previewHits = new List<RaycastHit2D>(8);
    private int defaultLayer;
    private float lastFireTime = -999f;
    private bool isAiming = false;
    private float aimStartedAt;
    private bool chargeSoundPlayed;
    private Color normalPreviewStart, normalPreviewEnd;
    public bool IsAiming => isAiming;
    public bool IsChainAvailable => PlayerCombatSkills.Current != null && PlayerCombatSkills.Current.ChainThrowUnlocked &&
        PlayerCombatSkills.Current.ChainCooldownRemaining <= 0f && Manager.Instance != null;
    public float ChargeProgress => isAiming && PlayerCombatSkills.Current != null
        ? PlayerCombatSkills.Current.GetThrowChargeProgress(aimStartedAt) : 0f;
    public bool IsChargedThrowReady => ChargeProgress >= 1f && IsChainAvailable;

    private void Awake()
    {
        mainCamera = Camera.main;
        firePoint = Manager.Instance.player.transform;
        previewLine = GetComponent<LineRenderer>();
        previewLine.enabled = false;
        previewDashes.Add(previewLine);
        normalPreviewStart = previewLine.startColor;
        normalPreviewEnd = previewLine.endColor;

        obstacleLayer = LayerMask.NameToLayer("Obstacle");
        if (obstacleLayer < 0)
            Debug.LogError("Obstacle 레이어가 없어 칼 기둥을 설치할 수 없습니다.", this);

        if (LayerMask.NameToLayer("Enemy") < 0)
            Debug.LogError("Enemy 레이어가 없습니다. 투척 미리보기가 적을 감지할 수 없습니다.", this);

        defaultLayer = LayerMask.NameToLayer("Default");
        previewFilter.SetLayerMask(obstacleLayerMask.value | LayerMask.GetMask("Enemy", "Default"));
        previewFilter.useTriggers = true; // 설치한 칼 기둥은 Obstacle 트리거다.
    }
    void Update()
    {
        if (Manager.Instance == null || !Manager.Instance.CanAct || Manager.Instance.isAttacking ||
            Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput || NpcServicePause.BlocksWorldInput)
        {
            CancelAim();
            return;
        }

        HandlePillarInput();

        if (Mouse.current == null)
        {
            CancelAim();
            return;
        }

        // 누르기 시작 → 조준(프리뷰) 시작
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            // UI에서 시작한 클릭만 차단한다. 월드에서 시작한 충전은 HUD 위를 지나도 유지한다.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            { CancelAim(); return; }
            // 우클릭을 우선한다. 진행 중인 좌클릭 충전은 공격을 내보내지 않고 취소한다.
            var melee = Manager.Instance.player.GetComponentInChildren<PlayerAttack>();
            if (melee != null) melee.CancelCharge();
            isAiming = !ClickInteractor.IsPointerOverSecondaryInteractable();
            aimStartedAt = Time.time;
            chargeSoundPlayed = false;
        }

        // 누르고 있는 동안 → 매 프레임 조준선 갱신
        if (isAiming)
        {
            // 연쇄 기술은 이동용 칼 재고와 독립적이다. 쿨타임 중에만 충전을 보류한다.
            if (!IsChainAvailable) { aimStartedAt = Time.time; chargeSoundPlayed = false; }
            KnifeThrowPreview(); // 칼 날라갈 곳 미리 표시
            bool ready = IsChargedThrowReady;
            foreach (var dash in previewDashes)
            {
                dash.startColor = ready ? new Color(1f, 0.65f, 0.15f) : normalPreviewStart;
                dash.endColor = ready ? Color.yellow : normalPreviewEnd;
            }
            if (ready && !chargeSoundPlayed) { chargeSoundPlayed = true; Sfx.Play(SfxId.StepDone); }
        }
        else HidePreview();

        // 떼는 순간 → 실제로 칼 던지기
        if (isAiming && !Mouse.current.rightButton.isPressed)
        {
            if ((IsChargedThrowReady || Manager.Instance.knifeNum > 0) && Time.time >= lastFireTime + fireCooldown)
                Shoot(IsChargedThrowReady);
            CancelAim();
        }
        // else if (Mouse.current.leftButton.wasPressedThisFrame)
        // {
        //     GetComponentsInChildren<Knife>()[0].KnifeCollect(); // 버그 확인용 회수용 (나중에 삭제 예정)
        // }
    }
    private void KnifeThrowPreview()
    {
        Vector2 startPos = firePoint.position;

        Vector2 mouseWorldPos = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = (mouseWorldPos - (Vector2)startPos).normalized;

        float maxRange = Manager.Instance.knifeDistance;
        RaycastHit2D hit = FindPreviewHit(startPos, direction, maxRange);
        if (hit.collider != null)
            DrawDashedPreview(startPos, hit.point);
        else if (PlayerCombatSkills.Current != null && PlayerCombatSkills.Current.ChainThrowUnlocked)
            DrawDashedPreview(startPos, startPos + direction * maxRange);
        else HidePreview();
    }

    private RaycastHit2D FindPreviewHit(Vector2 origin, Vector2 direction, float range)
    {
        // 가까운 순서로 검사해 포탈이나 아이템 뒤의 벽까지 조준선을 이어 준다.
        Physics2D.Raycast(origin, direction, previewFilter, previewHits, range);
        foreach (var hit in previewHits)
        {
            if (hit.collider.gameObject.layer == defaultLayer && !PlayerSkillHit.IsWall(hit.collider))
                continue;

            return hit;
        }
        return default;
    }

    private void DrawDashedPreview(Vector2 startPos, Vector2 endPoint)
    {
        float distance = Vector2.Distance(startPos, endPoint);
        if (distance <= Mathf.Epsilon)
        {
            HidePreview();
            return;
        }

        Vector2 direction = (endPoint - startPos) / distance; // (endPoint - startPos).normalized와 동일함
        float dashStep = previewDashLength + previewDashGap;
        int dashCount = Mathf.CeilToInt(distance / dashStep); // 이때 ceilToInt는 소수점 올림임

        EnsureDashCount(dashCount);

        for (int i = 0; i < previewDashes.Count; i++)
        {
            LineRenderer dash = previewDashes[i];
            if (i >= dashCount)
            {
                dash.enabled = false;
                continue;
            }

            float dashStartDistance = i * dashStep;
            float dashEndDistance = Mathf.Min(dashStartDistance + previewDashLength, distance);

            dash.enabled = true;
            dash.positionCount = 2;
            dash.SetPosition(0, startPos + direction * dashStartDistance);
            dash.SetPosition(1, startPos + direction * dashEndDistance);
        }
    }

    private void EnsureDashCount(int requiredCount)
    {
        while (previewDashes.Count < requiredCount)
        {
            GameObject dashObject = new GameObject($"Preview Dash {previewDashes.Count}"); // format으로 'Preview Dash 1'처럼 뜨게 함
            dashObject.transform.SetParent(transform, false);

            LineRenderer dash = dashObject.AddComponent<LineRenderer>();
            CopyLineStyle(previewLine, dash);
            previewDashes.Add(dash);
        }
    }

    private static void CopyLineStyle(LineRenderer source, LineRenderer target)
    {
        target.sharedMaterial = source.sharedMaterial;
        target.widthMultiplier = source.widthMultiplier;
        target.widthCurve = source.widthCurve;
        target.colorGradient = source.colorGradient;
        target.alignment = source.alignment;
        target.textureMode = source.textureMode;
        target.numCornerVertices = source.numCornerVertices;
        target.numCapVertices = Mathf.Max(source.numCapVertices, 4);
        target.sortingLayerID = source.sortingLayerID;
        target.sortingOrder = source.sortingOrder;
        target.useWorldSpace = true;
        target.enabled = false;
    }

    private void HidePreview()
    {
        for (int i = 0; i < previewDashes.Count; i++)
            previewDashes[i].enabled = false;
    }

    private void HandlePillarInput()
    {
        if (Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame)
            return;

        InstallPillar();
    }

    private void InstallPillar()
    {
        // 칼에 끌려가는 중 기존 발판을 교체하면 박힌 지점이 사라질 수 있으므로 설치하지 않는다.
        if (obstacleLayer < 0 || Manager.Instance.isKnifeStuck)
            return;

        int capacity = PillarCapacity;
        if (capacity == 0) return;
        while (installedPillars.Count >= capacity)
        {
            GameObject oldestPillar = installedPillars.Dequeue();
            if (oldestPillar != null)
            {
                oldestPillar.SetActive(false);
                Destroy(oldestPillar);
            }
        }

        GameObject pillar = new GameObject("Knife Pillar");
        pillar.layer = obstacleLayer;
        pillar.transform.position = firePoint.position + pillarInstallOffset;

        CreatePillarVisual(pillar.transform);

        BoxCollider2D pillarCollider = pillar.AddComponent<BoxCollider2D>();
        pillarCollider.isTrigger = true;
        pillarCollider.size = pillarColliderSize;
        pillarCollider.offset = pillarColliderOffset;

        installedPillars.Enqueue(pillar);
    }

    private void CreatePillarVisual(Transform pillar)
    {
        Sprite shape = GetPillarShapeSprite();
        float halfHeight = pillarVisualSize.y * 0.5f;
        Color highlightColor = Color.Lerp(pillarColor, Color.white, 0.25f);
        Color baseColor = Color.Lerp(pillarColor, Color.black, 0.2f);

        CreatePillarPart(pillar, "Body", Vector2.zero, pillarVisualSize,
            pillarColor, pillarSortingOrder, shape);
        CreatePillarPart(pillar, "Top", new Vector2(0f, halfHeight),
            new Vector2(pillarVisualSize.x * 1.8f, 0.1f), highlightColor,
            pillarSortingOrder + 1, shape);
        CreatePillarPart(pillar, "Base", new Vector2(0f, -halfHeight),
            new Vector2(pillarVisualSize.x * 2f, 0.12f), baseColor,
            pillarSortingOrder + 1, shape);
    }

    private static void CreatePillarPart(Transform parent, string partName, Vector2 localPosition,
        Vector2 size, Color color, int sortingOrder, Sprite shape)
    {
        GameObject part = new GameObject(partName);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = shape;
        renderer.color = color;
        renderer.sortingOrder = sortingOrder;
    }

    private static Sprite GetPillarShapeSprite()
    {
        if (pillarShapeSprite != null)
            return pillarShapeSprite;

        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            name = "Knife Pillar Shape",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        pillarShapeSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f), 1f);
        pillarShapeSprite.name = "Knife Pillar Shape";
        pillarShapeSprite.hideFlags = HideFlags.HideAndDontSave;
        return pillarShapeSprite;
    }

    private void Shoot(bool charged = false) // 마우스 방향으로 칼을 생성하고 발사
    {
        if (Manager.Instance == null) return;
        var skills = PlayerCombatSkills.Current;
        // 충전이 끝나도 스킬 쿨타임이 남았다면 이동용 일반 칼을 던진다.
        charged = charged && skills != null && skills.TryUseChain();
        if (!charged && Manager.Instance.knifeNum <= 0) return;
        lastFireTime = Time.time;
        if (!charged) Manager.Instance.knifeNum--;

        Vector2 mouseWorldPos = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = (mouseWorldPos - (Vector2)firePoint.position).normalized;

        Transform knife = Manager.Instance.pool.Get(0).transform;
        // 플레이어의 이동 보간이 발사된 칼의 월드 좌표에 섞이지 않도록 한다.
        knife.SetParent(null, true);
        knife.position = firePoint.position;
        knife.rotation = Quaternion.FromToRotation(Vector3.down, direction);
        if (charged) knife.GetComponent<Knife>().InitChain(direction, skills, returnKnifeToStock: false);
        else knife.GetComponent<Knife>().Init(direction);
        Sfx.Play(SfxId.KnifeThrow);
    }

    public void CancelAim()
    {
        isAiming = false;
        HidePreview();
    }

    private void OnDisable() => CancelAim();
    private void OnApplicationFocus(bool focused) { if (!focused) CancelAim(); }
}
