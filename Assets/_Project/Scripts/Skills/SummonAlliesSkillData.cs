using System;
using System.Collections.Generic;
using UnityEngine;

// Triệu hồi (chủ động, người chơi): gọi đơn vị phe người chơi (Cột đá, đồng minh thường) ở chỗ đông quái nhất trong tầm.
// Ví dụ "Nham trụ": Summons = Cột đá, HP 200/400/600/800/1000 theo cấp, hồi chiêu 60/55/50/45/40s.
[CreateAssetMenu(menuName = "Astral Sphere/Skills/Active/Summon Allies")]
public class SummonAlliesSkillData : ActiveSkillData
{
    [Header("Danh sách đơn vị được gọi mỗi lần dùng")]
    public List<SummonEntry> summons = new List<SummonEntry>();

    [Header("Theo cấp 1..5")]
    [Tooltip("Tầm tìm điểm đông quái nhất quanh người chơi")]
    public float[] range = new float[MaxLevel];
    [Tooltip("HP của đơn vị được gọi (ghi đè baseHp, không nhân hệ số độ khó). 0 = dùng baseHp của EnemyData. Một dòng Summons có Hp Override riêng thì dùng giá trị đó")]
    public float[] unitHp = new float[MaxLevel];
    [Tooltip("Tối đa bao nhiêu đơn vị do skill này gọi cùng sống. Vượt thì đơn vị CŨ NHẤT biến mất. 0 = không giới hạn")]
    public int[] maxAlive = new int[MaxLevel];
    [Tooltip("Thời gian tồn tại (giây). 0 = theo EnemyData.lifetime")]
    public float[] unitLifetime = new float[MaxLevel];

    [Header("Chọn điểm đặt")]
    [Tooltip("Điểm đặt = chỗ có nhiều quái nhất trong bán kính này")]
    public float clusterRadius = 2.5f;
    [Tooltip("Nhiều đơn vị: rải ngẫu nhiên trong bán kính này quanh điểm đặt. 0 = đặt đúng điểm")]
    public float scatter = 0f;
    [Tooltip("Không có quái trong tầm: đặt cách người chơi bấy xa theo hướng đang đi")]
    public float fallbackDistance = 2f;

    [Header("Vùng triệu hồi")]
    [Tooltip("Bật: hiện vòng đánh dấu chỗ đơn vị sẽ xuất hiện và chờ Cast Time. Tắt: gọi tức thì")]
    public bool showZone = false;
    public float castTime = 0.5f;
    public float zoneRadius = 1f;

    public float GetRange(int level) => Pick(range, level);
    public float GetUnitHp(int level) => Pick(unitHp, level);
    public float GetUnitLifetime(int level) => Pick(unitLifetime, level);

    public int GetMaxAlive(int level)
    {
        if (maxAlive == null || maxAlive.Length == 0) return 0;
        return maxAlive[Mathf.Clamp(level, 1, maxAlive.Length) - 1];
    }

    public override ActiveSkillEffect CreateEffect(PlayerStats stats) => new SummonAlliesEffect(stats, this);

    public override string DescribeLevel(int level)
    {
        string hp = GetUnitHp(level) > 0f ? $" ({GetUnitHp(level):0} HP)" : "";
        string limit = GetMaxAlive(level) > 0 ? $" Tối đa {GetMaxAlive(level)} cùng lúc, đơn vị cũ nhất biến mất khi vượt." : "";
        return $"Triệu hồi{hp} ở chỗ đông kẻ địch nhất trong tầm {GetRange(level):0.#}.{limit}\nHồi chiêu {GetCooldown(level):0.#}s.";
    }

    // Chuột phải tiêu đề asset: điền số của "Nham trụ". Sau đó kéo EnemyData cột đá vào Summons
    [ContextMenu("Fill Stone Pillar Defaults")]
    private void FillDefaults()
    {
        id = "acronomia_stone_pillar";
        skillName = "Nham trụ";
        cooldownStart = CooldownStart.OnActivate;               // Hồi chiêu tính ngay khi dùng
        showEffectIcon = false;                                 // Hiệu lực tức thì: không hiện icon xanh dương
        duration = new[] { 0.01f, 0.01f, 0.01f, 0.01f, 0.01f };
        cooldown = new[] { 60f, 55f, 50f, 45f, 40f };
        range = new[] { 6f, 6f, 6f, 6f, 6f };
        unitHp = new[] { 200f, 400f, 600f, 800f, 1000f };
        maxAlive = new[] { 1, 1, 1, 1, 1 };
        unitLifetime = new[] { 0f, 0f, 0f, 0f, 0f };
        upgradeCost = new[] { 1500, 4000, 10000, 25000, 60000 };          // TẠM
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}

public class SummonAlliesEffect : ActiveSkillEffect
{
    private const int MaxSample = 128;                              // Số quái tối đa xét khi tìm điểm đông nhất (128 x 128 phép so, chỉ chạy mỗi lần dùng)

    private readonly SummonAlliesSkillData data;
    private readonly PlayerController controller;
    private readonly List<EnemyBase> spawned = new List<EnemyBase>();       // Các đơn vị skill này đã gọi (cũ nhất ở đầu)
    private readonly Vector2[] positions = new Vector2[MaxSample];          // Bản sao vị trí quái (không giữ tham chiếu)
    private readonly Action<Telegraph> landed;                              // Lưu sẵn: không sinh rác

    private int skillLevel;
    private Vector2 pendingSpot;
    private bool casting;

    public SummonAlliesEffect(PlayerStats stats, SummonAlliesSkillData data) : base(stats)
    {
        this.data = data;
        stats.TryGetComponent(out controller);
        landed = OnZoneLanded;
    }

    public override void Begin(int level, float duration)
    {
        if (casting) return;                                        // Đang chờ vòng chạy hết

        skillLevel = level;
        Vector2 spot = FindSpot(data.GetRange(level));

        if (data.showZone && data.castTime > 0f)
        {
            // Vòng đánh dấu chỗ đơn vị sẽ xuất hiện. damage = 0, hết giờ thì OnZoneLanded sinh đơn vị
            casting = true;
            pendingSpot = spot;
            TelegraphSpawner.Instance.SpawnCircle(spot, data.zoneRadius, data.castTime, false, 0f, landed);
        }
        else
        {
            SpawnAt(spot);
        }
    }

    public override void End() { }                                  // Đơn vị đã gọi tồn tại độc lập với hiệu lực của skill

    private void OnZoneLanded(Telegraph t)
    {
        casting = false;
        SpawnAt(pendingSpot);
    }

    // ---------------- Chọn điểm đặt ----------------

    private Vector2 FindSpot(float range)
    {
        Vector2 origin = stats.transform.position;
        float rangeSqr = range * range;

        int n = 0;
        foreach (EnemyBase e in EnemyBase.Active)                   // foreach trên HashSet không sinh rác
        {
            if (e.Data == null || e.Data.solid) continue;           // Bỏ cột của quái
            Vector2 p = e.transform.position;
            if ((p - origin).sqrMagnitude > rangeSqr) continue;

            positions[n++] = p;
            if (n >= positions.Length) break;
        }

        // Không có quái trong tầm: đặt phía trước theo hướng đang đi
        if (n == 0)
        {
            Vector2 dir = controller != null ? controller.LastMoveDirection : Vector2.up;
            return origin + dir * data.fallbackDistance;
        }

        // Điểm có nhiều quái xung quanh nhất
        float clusterSqr = data.clusterRadius * data.clusterRadius;
        int best = 0, bestCount = -1;
        for (int i = 0; i < n; i++)
        {
            int neighbours = 0;
            for (int j = 0; j < n; j++)
                if ((positions[i] - positions[j]).sqrMagnitude <= clusterSqr) neighbours++;

            if (neighbours > bestCount) { bestCount = neighbours; best = i; }
        }

        // Dời tâm về trọng tâm các quái quanh điểm tốt nhất để phủ đều hơn
        Vector2 sum = Vector2.zero;
        int members = 0;
        for (int j = 0; j < n; j++)
        {
            if ((positions[best] - positions[j]).sqrMagnitude > clusterSqr) continue;
            sum += positions[j];
            members++;
        }
        return sum / Mathf.Max(1, members);
    }

    // ---------------- Sinh đơn vị ----------------

    private void SpawnAt(Vector2 spot)
    {
        spot = MapArea.Clamp(spot, 0.5f);
        Prune();

        int maxAlive = data.GetMaxAlive(skillLevel);
        float levelHp = data.GetUnitHp(skillLevel);
        float lifetime = data.GetUnitLifetime(skillLevel);

        for (int i = 0; i < data.summons.Count; i++)
        {
            SummonEntry entry = data.summons[i];
            if (entry == null || entry.enemy == null || entry.enemy.prefab == null) continue;

            if (entry.enemy.isBoss)
            {
                Debug.LogWarning($"Summon Allies: '{entry.enemy.name}' là BOSS, không triệu hồi được.");
                continue;
            }

            for (int n = 0; n < entry.count; n++)
            {
                // Vượt giới hạn: đơn vị CŨ NHẤT biến mất (cột cũ bị thay bằng cột mới)
                while (maxAlive > 0 && spawned.Count >= maxAlive) RemoveOldest();

                Vector2 pos = data.scatter > 0f ? spot + UnityEngine.Random.insideUnitCircle * data.scatter : spot;
                pos = MapArea.Clamp(pos, 0.5f);

                // HP: dòng Summons có Hp Override thì dùng, không thì HP theo cấp skill, không thì baseHp
                float hp = entry.hpOverride > 0f ? entry.hpOverride : levelHp;
                float hpMul = (hp > 0f && entry.enemy.baseHp > 0f) ? hp / entry.enemy.baseHp : 1f;

                GameObject go = PoolManager.Instance.Get(entry.enemy.prefab, pos, Quaternion.identity);
                EnemyBase unit = go.GetComponent<EnemyBase>();

                // Cấp kỹ năng module của đơn vị (cột nhận cấp Nổi bật) = cấp skill này
                unit.Init(entry.enemy, hpMul, 1f, 1f, Faction.Player, skillLevel);
                unit.SummonSource = this;                           // Đặt SAU Init (Init đặt lại về null)
                if (lifetime > 0f) unit.SetLifetime(lifetime);

                spawned.Add(unit);
            }
        }
    }

    // Bỏ các đơn vị đã chết, hết hạn, hoặc đã được pool dùng lại cho nguồn khác
    private void Prune()
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            EnemyBase u = spawned[i];
            if (u == null || !u.IsAlive || !ReferenceEquals(u.SummonSource, this)) spawned.RemoveAt(i);
        }
    }

    private void RemoveOldest()
    {
        EnemyBase oldest = spawned[0];
        spawned.RemoveAt(0);

        if (oldest != null && oldest.IsAlive && ReferenceEquals(oldest.SummonSource, this))
            oldest.Despawn();                                       // Biến mất lặng lẽ, không tính là bị hạ gục
    }
}