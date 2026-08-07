using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class KnifeShoot : MonoBehaviour
{
    [SerializeField] private float fireCooldown = 0.1f; // 발사 쿨타임(연사 방지)
    [SerializeField] private LayerMask obstacleLayerMask;

    private Camera mainCamera;
    private LineRenderer previewLine;
    private Transform firePoint;       // 화살이 생성될 위치 (플레이어의 위치)
    private float lastFireTime = -999f;
    private bool isAiming = false;

    private void Awake()
    {
        mainCamera = Camera.main;
        firePoint = Manager.Instance.player.transform;
        previewLine = GetComponent<LineRenderer>();
    }
    void Update()
    {
        if (Mouse.current == null) return;

        // 누르기 시작 → 조준(프리뷰) 시작
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            isAiming = !ClickInteractor.IsPointerOverInteractable();
        }

        // 누르고 있는 동안 → 매 프레임 조준선 갱신
        if (isAiming)
            KnifeThrowPreview(); // 칼 날라갈 곳 미리 표시
        else previewLine.enabled = false;

        // 떼는 순간 → 실제로 칼 던지기
        if (Mouse.current.rightButton.wasReleasedThisFrame && isAiming && Manager.Instance.knifeNum > 0 && Time.time >= lastFireTime + fireCooldown)
        {
            Shoot();
            isAiming = false;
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
        RaycastHit2D hit = Physics2D.Raycast(startPos, direction, maxRange, obstacleLayerMask);
        Vector2 endPoint;
        if (hit.collider != null)
        {
            endPoint = hit.point; // 장애물에 맞으면 그 지점까지 선 생성
            previewLine.enabled = true;
            previewLine.SetPosition(0, startPos);
            previewLine.SetPosition(1, endPoint);
        }
        else
        {
            previewLine.enabled = false;
        }
    }
    private void Shoot() // 마우스 방향으로 칼을 생성하고 발사
    {
        Manager.Instance.knifeNum--;

        Vector2 mouseWorldPos = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 direction = (mouseWorldPos - (Vector2)firePoint.position).normalized;

        Transform knife = Manager.Instance.pool.Get(0).transform;
        knife.parent = transform;
        knife.position = firePoint.position;
        knife.rotation = Quaternion.FromToRotation(Vector3.down, direction);
        knife.GetComponent<Knife>().Init(direction);
    }
}
