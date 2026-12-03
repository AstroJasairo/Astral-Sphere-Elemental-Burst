using System.Collections.Generic;
using UnityEngine;

// Dữ liệu một loại kẻ địch. Tạo bằng: Assets > Create > Astral Sphere > Enemy Data
[CreateAssetMenu(menuName = "Astral Sphere/Enemy Data")]
public class EnemyData : ScriptableObject
{
    public string enemyName;
    public EnemyType type;
    [Header("Bậc kẻ địch")]
    [Tooltip("Standard < Normal < Elite < MiniBoss < Boss < Cataclysm. Dùng cho 'giao thức' của các kỹ năng như Đoạt mệnh")]
    public EnemyTier tier = EnemyTier.Normal;

    // Bậc thực tế: quái đánh dấu BOSS mà đặt bậc thấp hơn MiniBoss thì tính là Boss
    public EnemyTier EffectiveTier => (isBoss && tier < EnemyTier.MiniBoss) ? EnemyTier.Boss : tier;
    public GameObject prefab;      // Prefab của quái (đi kèm dữ liệu)

    [Header("Vật cản (Cột đá)")]
    [Tooltip("Bật: đơn vị là vật cản cứng. Đẩy mọi đối tượng KHÔNG phải Standard ra khỏi nó và chặn đạn của phe nó. Không phát EnemyKilled khi chết")]
    public bool solid = false;
    [Tooltip("Bán kính vật cản. 0 = tự lấy từ CircleCollider2D của prefab (đã nhân scale)")]
    public float solidRadius = 0f;

    [Header("Kỹ năng dạng module (dùng được cho MỌI bậc kẻ địch)")]
    [Tooltip("Kỹ năng thi triển: Sét đánh, Lao tới, Cào... (có hồi chiêu hoặc một lần)")]
    public List<BossSkillData> activeModules = new List<BossSkillData>();
    [Tooltip("Kỹ năng bị động dùng chung: Giáp sắt, Bất tử hộ thân, Thiên thần hộ mệnh, Đoạt mệnh, Miễn nhiễm khi ở xa...")]
    public List<PassiveSkillData> passiveModules = new List<PassiveSkillData>();

    public bool HasModules =>
        (activeModules != null && activeModules.Count > 0) || (passiveModules != null && passiveModules.Count > 0);

    [Header("Sát thương")]
    [Tooltip("Nguyên tố của MỌI đòn của kẻ địch này (chạm, đạn, vùng cảnh báo). Pure = bỏ qua DEF và giảm sát thương")]
    public ElementType damageElement = ElementType.Metal;

    [Header("Chỉ số gốc (trước khi nhân hệ số theo thời gian)")]
    public float baseHp = 20f;
    public float baseDamage = 5f;
    public float moveSpeed = 2f;

    [Header("Phòng thủ")]
    [Tooltip("DEF của quái: sát thương nhận = x 100/(100+DEF). Sát thương Pure bỏ qua DEF và kháng")]
    public float baseDef = 0f;
    public ElementResistances elementResist = new ElementResistances();
    [Tooltip("Tick nguyên tố nào thì quái miễn nhiễm hoàn toàn sát thương nguyên tố đó (Pure không bao giờ bị miễn nhiễm)")]
    public ElementMask elementImmunity = ElementMask.None;

    [Header("Phe, aggro và đồng minh")]
    [Tooltip("Aggro gốc. Hệ thống tự tìm mục tiêu chọn aggro cao nhất rồi gần nhất")]
    public float baseAggro = 0f;
    [Tooltip("Tầm nhìn: quái chỉ xét đồng minh/cột trong tầm này (đồng minh xét quái trong tầm này). 0 = vô hạn. Người chơi luôn là ứng viên")]
    public float sightRange = 12f;
    [Tooltip("Khi là ĐỒNG MINH và không có quái: đứng cách người chơi bao xa")]
    public float followDistance = 2.5f;
    [Tooltip("Thời gian tồn tại (giây). 0 = không giới hạn. Hết giờ thì biến mất, không tính là bị hạ gục")]
    public float lifetime = 0f;
    [Tooltip("Khi là ĐỒNG MINH: nhân sát thương với ATK của người chơi lúc triệu hồi")]
    public bool scaleWithPlayerAtk = false;

    [Header("Phần thưởng")]
    public int scoreValue = 10;    // Điểm cộng khi tiêu diệt
    public float manaValue = 2f;   // Lượng mana nạp khi tiêu diệt quái này

    [Header("Tấn công tầm xa (attackRange = 0 nghĩa là cận chiến)")]
    public float attackRange = 0f;
    public float attackCooldown = 2f;
    public GameObject projectilePrefab;
    public float projectileSpeed = 6f;
    public float projectileLifetime = 4f;

    [Header("Rơi đồ")]
    [Tooltip("Luôn rơi (vàng)")]
    public List<DropEntry> guaranteedDrops = new List<DropEntry>();
    [Tooltip("Xác suất để rơi THÊM 1 món từ danh sách bên dưới (0..1)")]
    [Range(0f, 1f)] public float randomDropChance = 0.5f;
    [Tooltip("Nếu rơi thêm, chọn 1 món theo trọng số")]
    public List<DropEntry> randomDrops = new List<DropEntry>();
    [Tooltip("Bảng rơi dùng chung (vật phẩm hiếm). Được gộp với Random Drops riêng của quái")]
    public DropTableData sharedDrops;

    [Header("Hiệu ứng khi trúng đòn (đòn chạm và đạn)")]
    public List<HitEffect> hitEffects = new List<HitEffect>();

    [Header("Trạng thái")]
    [Tooltip("Miễn nhiễm đẩy lùi và trói (dành cho BOSS)")]
    public bool statusImmune = false;
    [Tooltip("Là BOSS: không bị dịch chuyển (recycle) khi chạm trần số lượng quái")]
    public bool isBoss = false;

    [Header("Âm thanh (chỉ BOSS)")]
    public AudioCue bossMusic = new AudioCue();       // Có file thì chuyển sang khi BOSS xuất hiện

    // protected virtual để lớp con (BOSS) mở rộng được. Private thì Unity bỏ qua hàm của lớp cha.
    protected virtual void OnValidate()
    {
        foreach (HitEffect e in hitEffects)
            if (e.kind == HitEffect.Kind.Dot && e.dot == null)
                Debug.LogWarning($"{name}: có hiệu ứng DOT chưa gán Dot Data.", this);
    }

    // Chuột phải tiêu đề asset: điền nguyên tố theo loại quái thường. BOSS đặt tay trong Inspector.
    [ContextMenu("Fill Element By Enemy Type")]
    private void FillElementByType()
    {
        switch (type)
        {
            case EnemyType.Melee: damageElement = ElementType.Metal; break;
            case EnemyType.Ranged: damageElement = ElementType.Plant; break;
            case EnemyType.Tank: damageElement = ElementType.Earth; break;
            case EnemyType.Mage: damageElement = ElementType.Fire; break;
            case EnemyType.Assassin: damageElement = ElementType.Dark; break;
        }
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}