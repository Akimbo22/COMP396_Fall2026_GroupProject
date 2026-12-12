using UnityEngine;

namespace RobotFPSMinimal
{
    // Attach only to the visual child of a loot box, not its physics root.
    [DisallowMultipleComponent]
    public class LootBoxFloatAndSpin : MonoBehaviour
    {
        [Header("Rotation")]
        [SerializeField] private float rotationSpeed = 60f;
        [Header("Floating")]
        [SerializeField, Min(0f)] private float floatHeight = 0.2f;
        [SerializeField, Min(0f)] private float floatSpeed = 2f;
        private Vector3 startPosition;
        private Quaternion startRotation;
        private float elapsed;

        private void OnEnable()
        {
            startPosition = transform.localPosition;
            startRotation = transform.localRotation;
            elapsed = 0f;
        }
        private void Update()
        {
            elapsed += Time.deltaTime;
            transform.localRotation = startRotation * Quaternion.AngleAxis(elapsed * rotationSpeed, Vector3.up);
            transform.localPosition = startPosition + Vector3.up * (Mathf.Sin(elapsed * floatSpeed) * floatHeight);
        }
        private void OnDisable()
        {
            transform.localPosition = startPosition;
            transform.localRotation = startRotation;
        }
    }
}
