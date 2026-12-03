using System.Collections.Generic;
using UnityEngine;

// Đạn của quái VÀ của đồng minh. Trúng đơn vị KHÁC PHE thì gây sát thương rồi biến mất, cùng phe thì bay qua.
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyProjectile : MonoBehaviour
{
    private Rigidbody2D rb;
    private float damage;
    private ElementType element;
    private List<HitEffect> effects;                             // Tham chiếu tới danh sách trong EnemyData, không sao chép
    private float lifeLeft;
    private Faction faction = Faction.Enemy;

    private static int enemyProjectileLayer = -2, playerProjectileLayer = -2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLayerCache() { enemyProjectileLayer = playerProjectileLayer = -2; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    // Gọi mỗi lần lấy từ pool: đặt lại toàn bộ trạng thái. faction là tham số tùy chọn: chỗ gọi cũ vẫn là đạn của quái
    public void Init(float damage, ElementType element, List<HitEffect> effects, Vector2 direction, float speed,
                     float lifetime, Faction faction = Faction.Enemy)
    {
        this.damage = damage;
        this.element = element;
        this.effects = effects;
        this.faction = faction;
        lifeLeft = lifetime;
        rb.linearVelocity = direction * speed;

        // Đạn đồng minh dùng layer PlayerProjectile (va chạm với quái), đạn quái dùng EnemyProjectile (va chạm với người chơi và đồng minh)
        if (enemyProjectileLayer == -2)
        {
            enemyProjectileLayer = LayerMask.NameToLayer("EnemyProjectile");
            playerProjectileLayer = LayerMask.NameToLayer("PlayerProjectile");
        }
        int layer = faction == Faction.Enemy ? enemyProjectileLayer : playerProjectileLayer;
        if (layer >= 0) gameObject.layer = layer;
    }

    private void Update()
    {
        lifeLeft -= Time.deltaTime;
        if (lifeLeft <= 0f) PoolManager.Instance.Release(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.TryGetComponent(out IDamageTarget victim)) return;
        if (!victim.IsAlive) return;

        if (victim.Faction == faction)
        {
            // Cùng phe: bay qua, trừ cột (vật cản) của chính phe mình thì chặn lại, không sát thương
            if (victim is EnemyBase unit && unit.IsSolid) PoolManager.Instance.Release(gameObject);
            return;
        }

        victim.ReceiveHit(damage, element, DamageKind.Normal);
        if (victim is PlayerStats player) HitEffect.ApplyAll(effects, player);

        PoolManager.Instance.Release(gameObject);                         // Pool tự bỏ qua nếu đã trả về rồi
    }
}