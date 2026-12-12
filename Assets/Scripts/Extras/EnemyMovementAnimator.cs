using UnityEngine;
using RobotFPSMinimal;

public class EnemyMovementAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private EnemyHealth enemyHealth;

    [Header("Animation Settings")]
    [SerializeField] private string movingParameter = "Moving";
    [SerializeField] private float movementThreshold = 0.1f;

    private Vector3 lastPosition;
    private bool hasMovingParameter;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (enemyHealth == null)
            enemyHealth = GetComponent<EnemyHealth>();

        if (animator != null)
        {
            animator.applyRootMotion = false;

            foreach (var parameter in animator.parameters)
            {
                if (parameter.name == movingParameter &&
                    parameter.type == AnimatorControllerParameterType.Bool)
                {
                    hasMovingParameter = true;
                    break;
                }
            }
        }

        if (!hasMovingParameter)
        {
            Debug.LogWarning(
                "[EnemyMovementAnimator] Missing movement Bool: "
                + movingParameter, this);
        }
    }

    private void OnEnable()
    {
        lastPosition = transform.position;
    }

    private void Update()
    {
        Vector3 movement = transform.position - lastPosition;
        movement.y = 0f;

        float speed = movement.magnitude /
                      Mathf.Max(Time.deltaTime, 0.0001f);

        lastPosition = transform.position;

        if (animator == null || !hasMovingParameter)
            return;

        bool isDead = enemyHealth != null && enemyHealth.IsDead;

        bool isMoving = !isDead &&
                        speed > movementThreshold;

        animator.SetBool(movingParameter, isMoving);
    }
}