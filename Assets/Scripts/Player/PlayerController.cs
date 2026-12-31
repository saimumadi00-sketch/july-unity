using UnityEngine;
using UnityEngine.InputSystem;

// Camera-relative third-person movement. Uses the project-wide actions (InputSystem_Actions, Player map).
[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-100)] // dodge/i-frames settle before combat and enemies read them this frame
public class PlayerController : MonoBehaviour
{
    [SerializeField] float walkSpeed = 4f;
    [SerializeField] float sprintSpeed = 7f;
    [SerializeField] float turnSpeed = 720f; // degrees/sec
    [SerializeField] float jumpHeight = 1.2f;
    [SerializeField] float gravity = -20f;
    [SerializeField] float dodgeSpeed = 12f;
    [SerializeField] float dodgeTime = 0.35f;    // also the i-frame window
    [SerializeField] float dodgeCooldown = 0.8f; // counted from dodge start

    CharacterController cc;
    InputAction move, jump, sprint, dodge;
    Transform cam;
    Health health;
    float verticalVelocity;
    float dodgeStart = -99f;
    Vector3 dodgeDir;
    Mesh runner;
    Vector3[] rest, pose;
    float stride, pace;

    public bool IsDodging => Time.time - dodgeStart < dodgeTime;
    // 0 = ready, 1 = just used. Read by the HUD (Codex, X10).
    public float DodgeCooldown01 => Mathf.Clamp01(1f - (Time.time - dodgeStart) / dodgeCooldown);

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        var body = transform.Find("Body");
        if (body && body.TryGetComponent(out MeshFilter model) && model.sharedMesh && model.sharedMesh.isReadable)
        {
            runner = model.mesh;
            runner.MarkDynamic();
            rest = runner.vertices;
            pose = (Vector3[])rest.Clone();
        }
        move = InputSystem.actions.FindAction("Player/Move", true);
        jump = InputSystem.actions.FindAction("Player/Jump", true);
        sprint = InputSystem.actions.FindAction("Player/Sprint", true);
        dodge = InputSystem.actions.FindAction("Player/Crouch", true); // Crouch binding doubles as dodge
        cam = Camera.main.transform;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (TryGetComponent(out health)) health.Died.AddListener(OnDied);
    }

    void OnDisable()
    {
        if (runner) runner.vertices = rest;
        pace = 0;
        if (health) health.Invulnerable = false; // never leave the player immortal
    }

    void OnDestroy()
    {
        if (runner) Destroy(runner);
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

    // Starts a dodge along dir (or facing) if off cooldown. Public so the smoke test drives the real path.
    public bool TryDodge(Vector3 dir)
    {
        if (!enabled || DodgeCooldown01 > 0f) return false;
        dodgeStart = Time.time;
        dodgeDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(dodgeDir);
        if (health) health.Invulnerable = true;
        return true;
    }

    void Update()
    {
        Vector2 input = move.ReadValue<Vector2>();
        Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
        Vector3 dir = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);

        if (dodge.WasPressedThisFrame()) TryDodge(dir);
        bool dodging = IsDodging;
        if (health) health.Invulnerable = dodging;

        if (!dodging && dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);

        if (cc.isGrounded)
        {
            verticalVelocity = -2f; // keep grounded on slopes
            if (jump.WasPressedThisFrame()) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 planar = dodging ? dodgeDir * dodgeSpeed : dir * (sprint.IsPressed() ? sprintSpeed : walkSpeed);
        cc.Move((planar + Vector3.up * verticalVelocity) * Time.deltaTime);
        if (runner) AnimateStride(dodging);
    }

    void AnimateStride(bool dodging)
    {
        float speed = cc.isGrounded && !dodging ? Vector3.ProjectOnPlane(cc.velocity, Vector3.up).magnitude : 0f;
        if (speed < 0.1f) speed = 0;
        if (speed == 0 && pace == 0) return;
        pace = Mathf.MoveTowards(pace, Mathf.Clamp01(speed / sprintSpeed), 9f * Time.deltaTime);
        stride = Mathf.Repeat(stride + speed * Time.deltaTime / Mathf.Lerp(1.45f, 3f, pace), 1f);
        float swing = Mathf.Sin(stride * 2 * Mathf.PI) * pace;
        float lift = Mathf.Cos(stride * 2 * Mathf.PI) * pace;
        // shortcut: Runner's legs separate below the jacket hem, replace with bone animation when rigged.
        for (int i = 0; i < rest.Length; i++)
        {
            var v = rest[i];
            if (v.y >= -0.2f) continue;
            float side = Mathf.Sign(v.x);
            float leg = Mathf.Clamp01((-v.y - 0.2f) / 0.66f);
            float knee = Mathf.Max(0f, 1f - Mathf.Abs(v.y + 0.53f) / 0.33f);
            float step = Mathf.Max(0f, lift * side);
            v.z += side * swing * leg * 0.42f + knee * step * 0.19f;
            v.y += leg * step * 0.22f;
            pose[i] = v;
        }
        runner.vertices = pose;
    }
}
