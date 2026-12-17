using System.Runtime.CompilerServices;
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    [SerializeField] private LayerMask walls;
    [SerializeField] private float wallCheck = 0.3f;
    [SerializeField] private float moveSpeed = 2f;
    private Rigidbody2D rigidBody;
    private Animator animator;
    private Vector2 direction;
    private Collider2D collider;
    private ContactFilter2D wallFilter;
    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[1];
    private bool preferLeft = true;

    private void Awake()
    {
        collider = GetComponent<Collider2D>();
        wallFilter.SetLayerMask(walls);
        wallFilter.useTriggers = false;
        rigidBody = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    private void FixedUpdate()
    {
        rigidBody.linearVelocity = direction * moveSpeed;
    }

    public void SetDirection(Vector2 newDirection)
    {
        direction = newDirection.normalized;
        animator.SetBool("isMoving", direction != Vector2.zero);
        animator.SetFloat("X", direction.x);
        animator.SetFloat("Y", direction.y);

        if (direction != Vector2.zero)
        {
            LookDirection(direction);
        }
    }

    public void MoveTo(Vector2 target)
    {
        Vector2 newDirection = target - rigidBody.position;
        SetDirection(newDirection);
    }

    public void LookDirection(Vector2 lookDirection)
    {
        if (lookDirection == Vector2.zero)
        {
            return;
        }

        lookDirection = lookDirection.normalized;

        animator.SetFloat("LastX", lookDirection.x);
        animator.SetFloat("LastY", lookDirection.y);

    }

    public void Stop()
    {
        SetDirection(Vector2.zero);
    }

    private bool CanMove(Vector2 testDirection) 
    {
        float checkDistance = Mathf.Max(wallCheck, moveSpeed * Time.fixedDeltaTime + 0.05f);
        int hitCount = collider.Cast(testDirection, wallFilter, wallHits, checkDistance);
        return hitCount == 0;
    }

    public bool TryMoveAway(Vector2 toPlayer) 
    {
        Vector2 away = -toPlayer.normalized;
        if (away == Vector2.zero) 
        {
            away = Vector2.down;
        }
        if (CanMove(away)) 
        {
            SetDirection(away);
            return true;
        }
        Vector2 side = new Vector2(-away.y, away.x);
        if (!preferLeft) 
        {
            side = -side; 
        }
        if (CanMove(side)) 
        {
            SetDirection(side);
            return true;
        }
        if (CanMove(-side)) 
        {
            preferLeft = !preferLeft;
            SetDirection(-side);
            return true;
        }
        Stop();
        return false;
    }

}
