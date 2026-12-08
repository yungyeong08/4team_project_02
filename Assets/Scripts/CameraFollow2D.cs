using UnityEngine;

/// <summary>Pixel-friendly camera follow for the prototype map.</summary>
public sealed class CameraFollow2D : MonoBehaviour
{
    public Transform Target { get; set; }
    [SerializeField] private float followSpeed = 7f;
    private Vector2 worldSize = new(44f, 30f);

    public void SetWorldBounds(Vector2 size)
    {
        worldSize = size;
    }

    public void SnapToTarget()
    {
        if (Target != null) transform.position = ClampedCameraPosition(Target.position);
    }

    private void LateUpdate()
    {
        if (Target == null) return;
        Vector3 desired = ClampedCameraPosition(Target.position);
        transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
    }

    private Vector3 ClampedCameraPosition(Vector3 target)
    {
        Camera cameraComponent = GetComponent<Camera>();
        float halfHeight = cameraComponent != null ? cameraComponent.orthographicSize : 5.2f;
        float halfWidth = cameraComponent != null ? halfHeight * cameraComponent.aspect : 9.25f;
        float xLimit = Mathf.Max(0, worldSize.x * .5f - halfWidth);
        float yLimit = Mathf.Max(0, worldSize.y * .5f - halfHeight);
        return new Vector3(Mathf.Clamp(target.x, -xLimit, xLimit), Mathf.Clamp(target.y, -yLimit, yLimit), -10f);
    }

}
