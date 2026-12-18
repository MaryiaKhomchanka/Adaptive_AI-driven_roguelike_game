using Generation.Runtime;
using UnityEngine;
using UnityEngine.InputSystem; 

[RequireComponent(typeof(PlayerInput))]
public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private Projectile projectileObject;
    [SerializeField] private LayerMask targetLayers;

    [SerializeField] private int damage = 1;
    [SerializeField] private float speed = 10f;
    [SerializeField] private float cooldown = 0.25f;
    [SerializeField] private float spawnOffset = 0.5f;

    [SerializeField] private string attackActionName = "Attack";

    private PlayerMovements movement;
    private Animator animator;
    private InputAction attackAction;
    private float nextFire;


    private void Awake()
    {
        movement = GetComponent<PlayerMovements>();
        animator = GetComponent<Animator>();
        attackAction = GetComponent<PlayerInput>().actions[attackActionName];
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }
        if (attackAction.IsPressed() && Time.time >= nextFire)
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        if(projectileObject == null)
        {
            return;
        }

        Vector2 direction = movement.FaceDirection;

        animator.SetFloat("LastX", direction.x);
        animator.SetFloat("LastY", direction.y);
        animator.SetTrigger("Attack");

        Vector2 spawnPosition = (Vector2)transform.position + direction * spawnOffset;

        Projectile projectile = Instantiate(projectileObject, spawnPosition, Quaternion.identity);

        projectile.Shoot(direction, speed, damage, targetLayers);
        Fx.Burst(spawnPosition, new Color(1f, 0.9f, 0.5f), 4, 2.5f, 0.2f);

        nextFire = Time.time + cooldown;
    }
}
