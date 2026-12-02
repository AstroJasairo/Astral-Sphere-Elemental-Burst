using System;
using UnityEngine;

// Lớp cha cho mọi BOSS. Đi kèm với EnemyBase và HealthSystem trên cùng object.
[RequireComponent(typeof(EnemyBase), typeof(HealthSystem))]
public abstract class BossBase : MonoBehaviour
{
    // HUD lắng nghe để hiện thanh máu BOSS
    public static event Action<BossBase> BossSpawned;

    public EnemyBase Enemy { get; private set; }
    public HealthSystem Health { get; private set; }
    public bool IsImmune { get; private set; }
    public event Action<bool> ImmunityChanged;      // HUD lắng nghe để hiện nhãn "MIỄN NHIỄM"
    public string BossName => Enemy.Data != null ? Enemy.Data.enemyName : "BOSS";

    protected Transform player;

    protected virtual void Awake()
    {
        Enemy = GetComponent<EnemyBase>();
        Health = GetComponent<HealthSystem>();
    }

    protected virtual void OnEnable() { EnemyBase.EnemyKilled += HandleEnemyKilled; }
    protected virtual void OnDisable() { EnemyBase.EnemyKilled -= HandleEnemyKilled; }

    // BossSpawner gọi SAU KHI đã gọi EnemyBase.Init
    public void Begin()
    {
        player = GameManager.Instance.Player;
        IsImmune = false;
        Health.Invulnerable = false;
        OnBegin();
        BossTracker.Spawned(this);
        BossSpawned?.Invoke(this);
    }

    // Lớp con khởi tạo kỹ năng, đặt bộ đếm giờ...
    protected abstract void OnBegin();

    private void HandleEnemyKilled(EnemyBase killed)
    {
        if (killed != Enemy) return;                // Sự kiện này phát cho MỌI quái chết, chỉ quan tâm chính mình

        bool allDown = BossTracker.Died(this);
        if (!allDown) return;                       // Còn BOSS khác: chưa thắng, vùng cảnh báo của BOSS khác vẫn chạy

        Telegraph.CancelAll();                      // Hạ hết BOSS: xóa mọi vùng cảnh báo còn đang chạy
        GameManager.Instance.TriggerVictory();
    }

    // Lớp con gọi để bật/tắt miễn nhiễm
    protected void SetImmune(bool immune) { SetImmuneState(immune, true); }

    // Mới: affectHealth = false chỉ cập nhật hiển thị (HUD, màu thân). Miễn nhiễm thật nằm ở Health.Immunities
    protected void SetImmuneState(bool immune, bool affectHealth)
    {
        if (IsImmune == immune) return;
        IsImmune = immune;
        if (affectHealth) Health.Invulnerable = immune;
        ImmunityChanged?.Invoke(immune);
    }
}