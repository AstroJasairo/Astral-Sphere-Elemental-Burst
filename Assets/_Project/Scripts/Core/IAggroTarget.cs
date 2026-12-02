using UnityEngine;

// Đối tượng có thể bị nhắm tới (người chơi, quái, đồng minh, cột)
public interface IAggroTarget
{
    Faction Faction { get; }
    Transform Transform { get; }
    HealthSystem Health { get; }
    float Aggro { get; }                  // Cao hơn = được ưu tiên nhắm trước
    bool IsAlive { get; }
    EnemyTier TargetTier { get; }         // Bậc (người chơi tính là Normal): Đoạt mệnh dùng
}

// Đối tượng nhận được một đòn đánh (đòn chạm, đạn, telegraph)
public interface IDamageTarget : IAggroTarget
{
    void ReceiveHit(float amount, ElementType element, DamageKind kind);
}