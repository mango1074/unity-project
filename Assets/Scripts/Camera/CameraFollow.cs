using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset;
    [Min(0f)]
    [SerializeField] private float smoothSpeed = 5f;

    private float cameraZ;

    private void Awake()
    {
        cameraZ = transform.position.z;
    }

    private void Start()
    {
        if (target == null)
        {
            return;
        }

        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 targetPosition = GetTargetPosition();
        float followAmount = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, targetPosition, followAmount);
    }

    private Vector3 GetTargetPosition()
    {
        return new Vector3(
            target.position.x + offset.x,
            target.position.y + offset.y,
            cameraZ
        );
    }

    private void SnapToTarget()
    {
        transform.position = GetTargetPosition();
    }

    internal void SnapToTraveler(Transform traveler, Vector2 destination)
    {
        if (target != traveler) return;
        transform.position = new Vector3(destination.x + offset.x, destination.y + offset.y, cameraZ);
    }
}
