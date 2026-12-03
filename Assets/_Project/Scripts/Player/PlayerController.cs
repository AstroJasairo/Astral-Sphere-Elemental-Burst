using UnityEngine;
using UnityEngine.InputSystem; // Dùng để test bằng bàn phím trong Editor

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private VirtualJoystick joystick;
    //[SerializeField] private float moveSpeed = 5f; // Sau này sẽ lấy từ chỉ số SPD
    private PlayerStats stats;
    private Rigidbody2D rb;
    private Vector2 moveInput;
    public Vector2 LastMoveDirection { get; private set; } = Vector2.up;   // Hướng di chuyển gần nhất (skill Nham trụ đặt cột phía trước khi không có quái)

    [Tooltip("Bán kính thân dùng để tính va chạm với cột đá (collider người chơi chỉ 0.1 nên cần số riêng)")]
    [SerializeField] private float bodyRadius = 0.3f;

    private const float EdgeMargin = 0.4f;

    private void Awake()
    {
        // Lấy Rigidbody2D một lần duy nhất, không gọi GetComponent trong Update
        rb = GetComponent<Rigidbody2D>();
        stats = GetComponent<PlayerStats>();
    }

    // Đọc input mỗi frame
    private void Update()
    {
        moveInput = joystick.Direction;

#if UNITY_EDITOR
        // Chỉ dùng khi test trên máy tính: nếu joystick không chạm, đọc phím WASD/mũi tên
        if (moveInput == Vector2.zero && Keyboard.current != null)
        {
            var k = Keyboard.current;
            float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0)
                    - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
            float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0)
                    - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
            moveInput = new Vector2(x, y).normalized;
        }
#endif
        if (moveInput.sqrMagnitude > 0.01f) LastMoveDirection = moveInput.normalized;
    }

    // Di chuyển vật lý đặt trong FixedUpdate để mượt và ổn định
    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector2 velocity = moveInput * stats.MoveSpeed;

        // Chạm biên thì chỉ mất thành phần đi ra ngoài: nhân vật trượt dọc tường
        velocity = MapArea.ConstrainVelocity(rb.position, velocity, dt, EdgeMargin);

        // Cột đá: đẩy ra nếu đang lún, và trượt quanh cột thay vì đâm xuyên
        if (ObstacleField.Count > 0)
        {
            ObstacleField.Depenetrate(rb, bodyRadius, dt);
            velocity = ObstacleField.ConstrainVelocity(rb.position, velocity, dt, bodyRadius);
        }

        rb.linearVelocity = velocity;                    // Unity 6 dùng linearVelocity
    }
}