using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
public class PlayerMovements : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 6f;
    private Rigidbody2D rigidBody; 
    private Vector2 moveInput;
    public Vector2 FaceDirection { get; private set; } = Vector2.down;
    private Animator animator;
    private bool canMove = true;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rigidBody = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
    }

    void FixedUpdate()
    {
        if (!canMove || Time.timeScale <= 0f)
        {
            return;
        }
        rigidBody.linearVelocity = moveInput * moveSpeed;
    }
    void Update()
    {
        if (Time.timeScale <= 0f || !canMove)
        {
            return;
        }
        animator.SetBool("isMoving", moveInput != Vector2.zero);
        animator.SetFloat("X", moveInput.x);
        animator.SetFloat("Y", moveInput.y);
        if (moveInput != Vector2.zero)
        {
            FaceDirection = moveInput.normalized;

            animator.SetFloat("LastX", moveInput.x);
            animator.SetFloat("LastY", moveInput.y);
        }
    }

    public void Move(InputAction.CallbackContext context)
    {
        if (canMove)
        {
            moveInput = context.ReadValue<Vector2>();
        }
        else
        {
            moveInput = Vector2.zero;
        }
    }

    public void DisableMovement()
    {
        canMove = false;
        moveInput = Vector2.zero;
        rigidBody.linearVelocity = Vector2.zero;

        animator.SetBool("isMoving", false); 
    }
}
