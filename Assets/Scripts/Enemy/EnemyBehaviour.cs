using UnityEngine;
using System.Collections;

public class EnemyBehaviour : MonoBehaviour
{
    private enum EnemyState
    {
        Wander,
        Notice,
        Chase
    }

    [SerializeField] private float detectionRange = 4f;
    [SerializeField] private float minWander = 8f;
    [SerializeField] private float maxWander = 10f;
    [SerializeField] private float minIdle = 6f;
    [SerializeField] private float maxIdle = 8f;
    [SerializeField] private float noticeDuration = 1f;

   
    [SerializeField] private float maxAttackDistance = 3f;
    private EnemyAttack attack;
    private EnemyState state = EnemyState.Wander;

    private EnemyMovement movement;
    private Animator animator;
    private Transform player;

    private float nextWander;
    private bool isWalking = false;

    private void Awake()
    {
        attack = GetComponent<EnemyAttack>();
        movement = GetComponent<EnemyMovement>();
        animator = GetComponent<Animator>();
    }

    private void Start()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
        }

        movement.LookDirection(Vector2.down);
        if (attack != null)
        {
            Idle();
        }
        else
        {
            Walk();
        }
    }

    private bool PlayerInRange()
    {
        if (player == null)
        {
            return false;
        }
        float distance = Vector2.Distance(transform.position, player.position);

        return distance <= detectionRange;
    }

    private void Walk()
    {
        isWalking = true;

        float wanderTime = Random.Range(minWander, maxWander);
        nextWander = Time.time + wanderTime;

        int randomDirection = Random.Range(0, 4);

        if (randomDirection == 0)
        {
            movement.SetDirection(Vector2.up);
        }
        else if (randomDirection == 1)
        {
            movement.SetDirection(Vector2.down);
        }
        else if (randomDirection == 2)
        {
            movement.SetDirection(Vector2.left);
        }
        else
        {
            movement.SetDirection(Vector2.right);
        }
    }

    private void Idle() 
    {
        isWalking = false;
        movement.Stop();
        float idleTime = Random.Range(minIdle, maxIdle);
        nextWander = Time.time + idleTime; 
    }

    private void Wander()
    {
        if (Time.time >= nextWander)
        {
            if (isWalking)
            {
                Idle();
            }
            else 
            {
                Walk();
            }
        }
    }

    private IEnumerator NoticePlayer() 
    {
        state = EnemyState.Notice;
        movement.Stop();
        Vector2 lookDirection = player.position - transform.position;
        movement.LookDirection(lookDirection);
        animator.SetTrigger("Notice");
        yield return new WaitForSeconds(noticeDuration);
        if (attack != null)
        {
            animator.SetBool("isChasing", true);
        }
        state = EnemyState.Chase;
    }

    private void ChasePlayer()
    {
        if (player == null)
        {
            movement.Stop();
            if (attack != null)
            {
                attack.CancelAttack();
            }
            return;
        }
        if (attack == null)
        {
            movement.MoveTo(player.position);
            return;
        }
        if (attack.isAttacking) 
        {
            movement.Stop();
            return;
        }
        Vector2 toPlayer = player.position - transform.position;
        float distance = toPlayer.magnitude;
        if (distance > maxAttackDistance)
        {
   
            movement.MoveTo(player.position);
        }
      
        else 
        {
        
            movement.Stop();
            movement.LookDirection(toPlayer);
            attack.TryAttack(toPlayer);
        }
    }

    private void OnDisable()
    {
        if (attack == null && gameObject.activeInHierarchy)
        {
            return;
        }
        StopAllCoroutines();
        if (attack != null)
        {
            attack.CancelAttack();
            animator.SetBool("isChasing", false);
        }
        state = EnemyState.Wander;
        animator.ResetTrigger("Notice");
        Idle();
    }


    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }
        if (state == EnemyState.Wander)
        {
            Wander();

            if (PlayerInRange())
            {
                StartCoroutine(NoticePlayer());
            }
        }
        else if (state == EnemyState.Chase)
        {
            if (!PlayerInRange()) 
            {
                state = EnemyState.Wander;
                if (attack != null) 
                {
                    attack.CancelAttack();
                    animator.SetBool("isChasing", false);
                }
                animator.ResetTrigger("Notice");
                Idle();
            }
            else 
            {
                ChasePlayer();
            }
        }
    }

}
