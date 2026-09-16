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

    private Camera mainCamera;
    private LineRenderer previewLine;
    private readonly List<LineRenderer> previewDashes = new List<LineRenderer>();
    private Transform firePoint;       // 화살이 생성될 위치 (플레이어의 위치)
    private int throwHitLayerMask;
    private float lastFireTime = -999f;
    private bool isAiming = false;

    private void Awake()
    {
        mainCamera = Camera.main;
        firePoint = Manager.Instance.player.transform;
        previewLine = GetComponent<LineRenderer>();
        previewLine.enabled = false;
        previewDashes.Add(previewLine);

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
        {
            Debug.LogError("Enemy 레이어가 없습니다. 투척 미리보기가 적을 감지할 수 없습니다.", this);
            throwHitLayerMask = obstacleLayerMask.value;
        }
        else
        {
            // 기존 장애물 마스크에 Enemy 레이어도 추가한다.
            throwHitLayerMask = obstacleLayerMask.value | (1 << enemyLayer);
        }
    }
    void Update()
    {
        if (Mouse.current == null || Manager.Instance == null || !Manager.Instance.CanAct ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            CancelAim();
            return;
        }

        // 누르기 시작 → 조준(프리뷰) 시작
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            isAiming = !ClickInteractor.IsPointerOverInteractable();
        }

        // 누르고 있는 동안 → 매 프레임 조준선 갱신
        if (isAiming)
            KnifeThrowPreview(); // 칼 날라갈 곳 미리 표시
        else HidePreview();

        // 떼는 순간 → 실제로 칼 던지기
        if (Mouse.current.rightButton.wasReleasedThisFrame)
        {
            if (isAiming && Manager.Instance.knifeNum > 0 && Time.time >= lastFireTime + fireCooldown)
                Shoot();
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
        RaycastHit2D hit = Physics2D.Raycast(startPos, direction, maxRange, throwHitLayerMask);
        Vector2 endPoint;
        if (hit.collider != null)
        {
            endPoint = hit.point; // 장애물에 맞으면 그 지점까지 선 생성
            DrawDashedPreview(startPos, endPoint);
        }
        else
        {
            HidePreview();
        }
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
    private void Shoot() // 마우스 방향으로 칼을 생성하고 발사
    {
        lastFireTime = Time.time;
        Manager.Instance.knifeNum--;

        Vector2 mouseWorldPos = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = (mouseWorldPos - (Vector2)firePoint.position).normalized;

        Transform knife = Manager.Instance.pool.Get(0).transform;
        knife.parent = transform;
        knife.position = firePoint.position;
        knife.rotation = Quaternion.FromToRotation(Vector3.down, direction);
        knife.GetComponent<Knife>().Init(direction);
    }

    public void CancelAim()
    {
        isAiming = false;
        HidePreview();
    }

    private void OnDisable() => CancelAim();
}
