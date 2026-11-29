using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lớp điều khiển trung tâm của Người chơi, kế thừa từ Entity.
/// Thu thập Input qua Unity Input System (hỗ trợ đa thiết bị & Key Rebinding), quản lý trạng thái chung và điều phối các mảnh ghép phụ.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerCombat))]
[RequireComponent(typeof(PlayerSwordTech))]
[RequireComponent(typeof(PlayerAnima))]
[RequireComponent(typeof(PlayerHeal))]
public class Player : Entity
{
    // Các tham chiếu đến mảnh ghép phụ gắn chung trên một Object (Đã được cam kết luôn tồn tại nhờ RequireComponent)
    public PlayerMovement Movement { get; private set; }
    public PlayerCombat Combat { get; private set; }
    public PlayerSwordTech SwordTech { get; private set; }
    public PlayerAnima Anima { get; private set; }
    public PlayerHeal Heal { get; private set; }

    [Header("Input System")]
    [Tooltip("Để trống sẽ tự dùng Project-Wide Actions (InputSystem.actions).")]
    [SerializeField] private InputActionAsset inputActions;
    public InputActionAsset InputActions => inputActions;

    [Header("Input Data")]
    public float horizontalInput { get; private set; }
    public bool jumpInput { get; private set; }
    public bool jumpUpInput { get; private set; }
    public bool jumpHeld { get; private set; }

    public bool AttackPressed => attackAction != null && attackAction.WasPressedThisFrame();
    public bool ThrowSwordPressed => throwSwordAction != null && throwSwordAction.WasPressedThisFrame();
    public bool DashPressed => dashAction != null && dashAction.WasPressedThisFrame();
    public bool RecallSwordPressed => recallSwordAction != null && recallSwordAction.WasPressedThisFrame();
    public bool HealHeld => healAction != null && healAction.IsPressed();
    public bool HealPressedThisFrame => healAction != null && healAction.WasPressedThisFrame();

    private InputActionMap playerMap;
    private InputActionMap uiMap;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction attackAction;
    private InputAction dashAction;
    private InputAction throwSwordAction;
    private InputAction recallSwordAction;
    private InputAction healAction;

    public static Player Instance { get; private set; }

    protected override void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        base.Awake(); // Lấy Rigidbody, Animator, Health từ Entity

        // Tự động kết nối đến các mảnh ghép chức năng
        Movement = GetComponent<PlayerMovement>();
        Combat = GetComponent<PlayerCombat>();
        SwordTech = GetComponent<PlayerSwordTech>();
        Anima = GetComponent<PlayerAnima>();
        Heal = GetComponent<PlayerHeal>();

        InitializeInputActions();
    }

    private void InitializeInputActions()
    {
        if (inputActions == null)
        {
            inputActions = InputSystem.actions;
        }

        if (inputActions == null)
        {
            Debug.LogError("[Player] Không tìm thấy InputActionAsset (InputSystem.actions bị null)!");
            return;
        }

        InputRebindService.LoadBindings(inputActions);

        playerMap = inputActions.FindActionMap("Player", true);
        uiMap = inputActions.FindActionMap("UI", false);

        moveAction = playerMap.FindAction("Move", true);
        jumpAction = playerMap.FindAction("Jump", true);
        attackAction = playerMap.FindAction("Attack", true);
        dashAction = playerMap.FindAction("Dash", true);
        throwSwordAction = playerMap.FindAction("ThrowSword", true);
        recallSwordAction = playerMap.FindAction("RecallSword", true);
        healAction = playerMap.FindAction("Heal", true);
    }

    private void OnEnable()
    {
        GameManager.OnGameStateChanged += HandleGameStateChanged;
        if (GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Gameplay || GameManager.Instance.CurrentState == GameState.Booting)
        {
            playerMap?.Enable();
        }
    }

    private void Start()
    {
        if (GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Gameplay || GameManager.Instance.CurrentState == GameState.Booting)
        {
            uiMap?.Disable();
            playerMap?.Enable();
        }
    }

    private void OnDisable()
    {
        GameManager.OnGameStateChanged -= HandleGameStateChanged;
        playerMap?.Disable();
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (newState == GameState.Paused || newState == GameState.GameOver)
        {
            playerMap?.Disable();
            uiMap?.Enable();
            ClearInput();
        }
        else if (newState == GameState.Gameplay)
        {
            uiMap?.Disable();
            playerMap?.Enable();
        }
    }

    protected virtual void Update()
    {
        // Nếu đang Dash, khóa toàn bộ Input di chuyển và không cho phép lật mặt
        if (Movement.isDashing)
        {
            ClearInput();
            return;
        }

        GatherInput();

        // Tận dụng hàm lật mặt ảo của Entity bằng cách truyền dữ liệu trục ngang vào
        // Chỉ cho phép lật mặt khi thực sự có di chuyển ngang
        if (Mathf.Abs(horizontalInput) > 0.01f)
        {
            ControlFlip(horizontalInput);
        }
    }

    private void GatherInput()
    {
        if (moveAction != null)
        {
            horizontalInput = moveAction.ReadValue<Vector2>().x;
        }

        // Đọc phím nhảy (nhấn, giữ, nhả)
        if (jumpAction != null)
        {
            if (jumpAction.WasPressedThisFrame()) jumpInput = true;
            if (jumpAction.WasReleasedThisFrame()) jumpUpInput = true;
            jumpHeld = jumpAction.IsPressed();
        }
    }

    public Vector2 GetPointerScreenPosition()
    {
        if (Mouse.current != null) return Mouse.current.position.ReadValue();
        if (Pointer.current != null) return Pointer.current.position.ReadValue();
        return Vector2.zero;
    }

    /// <summary>
    /// Hàm xóa dữ liệu đệm Jump Input sau khi đã thực hiện cú nhảy (gọi từ PlayerMovement) để tránh nhảy liên tục.
    /// </summary>
    public void UseJumpInput() => jumpInput = false;
    public void UseJumpUpInput() => jumpUpInput = false;

    /// <summary>
    /// Hàm xóa dữ liệu đệm Input để tránh lỗi kẹt phím khi bị khựng hoặc dash.
    /// </summary>
    public void ClearInput()
    {
        horizontalInput = 0f;
        jumpInput = false;
        jumpUpInput = false;
        jumpHeld = false;
    }
}