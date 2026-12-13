using UnityEngine;
using UnityEngine.InputSystem;

// Camera-relative third-person movement. Uses the project-wide actions (InputSystem_Actions, Player map).
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] float walkSpeed = 4f;
    [SerializeField] float sprintSpeed = 7f;
    [SerializeField] float turnSpeed = 720f; // degrees/sec
    [SerializeField] float jumpHeight = 1.2f;
    [SerializeField] float gravity = -20f;

    CharacterController cc;
    InputAction move, jump, sprint;
    Transform cam;
    float verticalVelocity;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        move = InputSystem.actions.FindAction("Player/Move", true);
        jump = InputSystem.actions.FindAction("Player/Jump", true);
        sprint = InputSystem.actions.FindAction("Player/Sprint", true);
        cam = Camera.main.transform;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (TryGetComponent(out Health health)) health.Died.AddListener(OnDied);
    }

    void OnDied()
    {
        enabled = false;
        if (TryGetComponent(out PlayerCombat combat)) combat.enabled = false;
        // Freeze the orbit camera so the mouse can reach the game-over UI.
        foreach (var axes in FindObjectsByType<Unity.Cinemachine.CinemachineInputAxisController>())
            axes.enabled = false;
        GameEvents.RaisePlayerDied();
    }

    void Update()
    {
        Vector2 input = move.ReadValue<Vector2>();
        Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
        Vector3 dir = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);

        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);

        if (cc.isGrounded)
        {
            verticalVelocity = -2f; // keep grounded on slopes
            if (jump.WasPressedThisFrame()) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;

        float speed = sprint.IsPressed() ? sprintSpeed : walkSpeed;
        cc.Move((dir * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
    }
}
