using System;
using UnityEngine;

// Thứ sở hữu một kỹ năng dùng chung: người chơi (PlayerStats) hoặc quái/BOSS (EnemyBase).
// Skill dùng chung chỉ được dùng những thứ này. Skill cần đồ riêng của người chơi (vũ khí, mana...) dùng PlayerStats.
public interface ISkillOwner
{
    Transform Transform { get; }
    HealthSystem Health { get; }
    DamageReductionSet Reductions { get; }

    // Aggro hiện tại và đặt aggro cộng thêm theo nguồn khóa (passive Nổi bật dùng ở 14C). Value = 0 hoặc Remove để gỡ
    float Aggro { get; }
    void SetAggroBonus(object source, float value);

    // Phát sau MỖI đòn của chủ sở hữu trúng một mục tiêu (kể cả đòn không gây sát thương).
    // Tham số: máu của mục tiêu và bậc của mục tiêu (người chơi tính là Normal). Đoạt mệnh nghe sự kiện này.
    event Action<HealthSystem, EnemyTier> OnHitTarget;

    // Phát sau khi một đòn từ bên ngoài đã trừ máu (KHÔNG gồm tự trừ máu như Huyết nộ)
    event Action<float> OnDamaged;

    // Đặt các miễn nhiễm của một nguồn (None = gỡ). Có miễn nhiễm thì hiệu ứng tương ứng đang dính bị xóa
    void SetImmunity(object source, ImmunityFlags flags);

    // Hồi máu (người chơi nhân hiệu quả hồi phục)
    void ReceiveHealing(float amount);
}