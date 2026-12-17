using Unity.VisualScripting;
using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    [SerializeField] private Projectile projectilePrefab;
    [SerializeField] private LayerMask target;
    [SerializeField] private int damage = 1;
    [SerializeField] private float speed = 8f;
    [SerializeField] private float cooldown = 2f;
    [SerializeField] private float offset = 0.8f;

    private Animator animator;
    private Vector2 direction;
    private float nextAttack;
    private bool pending;
    public bool isAttacking { get; private set; }
    private void Awake() 
    {
        animator = GetComponent<Animator>();
    }
    public bool TryAttack(Vector2 direction) 
    {
        if (!isActiveAndEnabled || isAttacking || Time.time < nextAttack || projectilePrefab == null || direction.sqrMagnitude < 0.0001f) 
        {
            return false;
        }
        this.direction = direction.normalized;
        pending = true;
        isAttacking = true;
        animator.SetBool("isAttacking", true);
        return true;
    }

    public void Fire() 
    {
        if (!isActiveAndEnabled || !isAttacking || !pending) 
        {
            return;
        }
        pending = false;
        Vector2 spawnPosition = (Vector2)transform.position + direction * offset;
        Projectile bullet = Instantiate(projectilePrefab, spawnPosition, Quaternion.identity);
        bullet.Shoot(direction, speed, damage, target);
    }

    public void Finish() 
    {
        if (!isAttacking) 
        {
            return;
        }
        isAttacking = false;
        animator.SetBool("isAttacking", false);
        pending = false;
        nextAttack = Time.time + cooldown;
    }

    public void CancelAttack()
    {
        if (!isAttacking) 
        {
            return;
        }
        isAttacking = false;
        pending = false;
        nextAttack = Time.time + cooldown;
        animator.SetBool("isAttacking", false);
    }
    private void OnDisable() 
    {
        CancelAttack();
    }
}
