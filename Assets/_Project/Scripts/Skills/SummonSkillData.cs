using System;
using System.Collections.Generic;
using UnityEngine;

public enum SummonTrigger
{
    Timed,          // Theo hồi chiêu: dùng Mode (Cooldown/OneTime), First Delay, Cooldown của kỹ năng
    HpThreshold     // Khi máu chạm các mốc trong "Hp Thresholds" (mỗi mốc một lần)
}

// Một loại quái được triệu hồi
[Serializable]
public class SummonEntry
{
    public EnemyData enemy;                  // Quái được gọi (Elite, quái thường...). KHÔNG dùng BOSS (isBoss)
    [Min(1)] public int count = 1;           // Số con mỗi lần triệu hồi
    [Tooltip("Lớn hơn 0: HP của đơn vị được gọi (ghi đè baseHp, không nhân hệ số độ khó). Dùng cho Cột đá: 200/400/... theo cấp")]
    public float hpOverride = 0f;
}

// Triệu hồi: hiện vòng cảnh báo quanh người triệu hồi, hết giờ thì quái xuất hiện trong vòng.
// Danh sách quái được gọi và thời điểm gọi nằm ở ĐÂY (dữ liệu của kỹ năng), không nằm trong StageData.
[CreateAssetMenu(menuName = "Astral Sphere/Skills/Boss/Summon")]
public class SummonSkillData : BossSkillData
{
    [Serializable]
    public class SummonLevel : BossSkillLevel
    {
        [Tooltip("Thời gian vòng triệu hồi chạy (giây). Hết giờ thì quái xuất hiện")]
        public float castTime = 1.5f;
        [Tooltip("Quái xuất hiện ngẫu nhiên trong bán kính này quanh người triệu hồi (cũng là bán kính vòng cảnh báo)")]
        public float spawnRadius = 4f;
        [Tooltip("Tối đa bao nhiêu quái do người này triệu hồi cùng sống. 0 = không giới hạn")]
        public int maxAlive = 0;
        [Tooltip("Chỉ dùng khi Trigger = HpThreshold. 0.5 = khi máu còn 50%. Tự sắp xếp giảm dần")]
        public float[] hpThresholds = { 0.5f };
        public List<SummonEntry> summons = new List<SummonEntry>();
    }

    public SummonTrigger trigger = SummonTrigger.Timed;

    [Tooltip("Bật: người triệu hồi đứng yên trong lúc vòng triệu hồi chạy")]
    public bool standStillWhileCasting = true;
    [Tooltip("Bật: hiện vòng triệu hồi (vòng cảnh báo) khi gọi. Tắt: vẫn chờ Cast Time nhưng không vẽ vòng")]
    public bool showZone = false;

    [Header("Độ mạnh của quái được gọi")]
    [Tooltip("Bật: quái được gọi nhận hệ số máu/sát thương/DEF theo thời gian của màn như quái thường. Tắt: hệ số 1 như BOSS")]
    public bool useStageScaling = true;
    public float hpMultiplier = 1f;                      // Nhân thêm
    public float damageMultiplier = 1f;
    public float defMultiplier = 1f;

    [Header("Theo cấp (1 cấp mặc định)")]
    public SummonLevel[] levels = { new SummonLevel { firstDelay = 8f, cooldown = 20f } };

    public override int LevelCount => levels != null ? levels.Length : 0;

    public override BossSkillRuntime CreateRuntime(EnemyBase enemy, int level)
    {
        SummonLevel l = Pick(levels, level);
        return l == null ? null : new SummonRuntime(enemy, this, l, level);
    }

    private void Reset() { exclusive = true; pausedWhileOthersExecute = false; }

    private void OnValidate()
    {
        if (levels == null) return;
        foreach (SummonLevel l in levels)
            if (l != null && l.hpThresholds != null) Array.Sort(l.hpThresholds, (a, b) => b.CompareTo(a));   // Giảm dần
    }
}

public class SummonRuntime : BossSkillRuntime
{
    private readonly SummonSkillData data;
    private readonly SummonSkillData.SummonLevel level;
    private readonly Action<Telegraph> summoned;         // Lưu sẵn: không sinh rác mỗi lần thi triển
    private readonly int skillLevel;                 // Cấp skill triệu hồi: truyền cho kỹ năng module của đơn vị được gọi (cột nhận cấp Nổi bật)

    private float castTimer;                                     // Chờ Cast Time khi không vẽ vòng
    private bool useTelegraph;
    private int pending;                                 // Số lượt triệu hồi đang chờ (chế độ HpThreshold)
    private int nextThreshold;                           // Mốc máu kế tiếp chưa kích hoạt

    public SummonRuntime(EnemyBase enemy, SummonSkillData data, SummonSkillData.SummonLevel level, int skillLevel) : base(enemy, data)
    {
        this.data = data;
        this.level = level;
        this.skillLevel = skillLevel;
        summoned = OnSummoned;
    }

    public override void Begin()
    {
        Phase = BossCastPhase.Idle;
        timer = level.firstDelay;
        pending = 0;
        nextThreshold = 0;

        if (data.trigger == SummonTrigger.HpThreshold)
        {
            enemy.Health.OnHealthChanged -= HandleHealthChanged;      // Chống đăng ký trùng
            enemy.Health.OnHealthChanged += HandleHealthChanged;
        }
    }

    public override void Tick(float scaledDt, float rawDt, bool paused, bool canStart)
    {
        if (Phase == BossCastPhase.Warning)
        {
            if (!useTelegraph)                                       // Không có vòng: tự đếm giờ
            {
                castTimer -= scaledDt;                               // Đã nhân tốc độ tấn công: Tê cóng làm chậm
                if (castTimer <= 0f) OnSummoned(null);
            }
            return;                                                  // Có vòng: chờ telegraph gọi OnSummoned
        }
        if (Phase != BossCastPhase.Idle) return;

        if (data.trigger == SummonTrigger.Timed)
        {
            if (!CountdownReady(scaledDt, paused, canStart)) return;
        }
        else
        {
            if (pending <= 0 || paused || !canStart) return;          // Chưa có mốc máu nào chạm
            pending--;
        }

        BeginCast();
    }

    // Máu tụt qua một mốc thì ghi nhận một lượt triệu hồi
    private void HandleHealthChanged(float current, float max)
    {
        if (max <= 0f || current <= 0f) return;

        float ratio = current / max;
        float[] thresholds = level.hpThresholds;
        if (thresholds == null) return;

        while (nextThreshold < thresholds.Length && ratio <= thresholds[nextThreshold])
        {
            pending++;
            nextThreshold++;
        }
    }

    private void BeginCast()
    {
        Phase = BossCastPhase.Warning;

        if (data.standStillWhileCasting)
        {
            enemy.OverrideMovement = true;
            enemy.Body.linearVelocity = Vector2.zero;
        }

        useTelegraph = data.showZone;
        if (useTelegraph)
        {
            // Vòng cảnh báo = vòng triệu hồi (damage 0). Hết giờ thì OnSummoned sinh quái
            float duration = Mathf.Max(0.05f, level.castTime) / enemy.AttackSpeedMultiplier;
            TelegraphSpawner.Instance.SpawnCircle(enemy.transform.position, level.spawnRadius, duration, false, 0f,
                                                  summoned, enemy.Data.damageElement);
        }
        else
        {
            castTimer = Mathf.Max(0.05f, level.castTime);
        }
    }

    private void OnSummoned(Telegraph t)
    {
        if (Phase != BossCastPhase.Warning) return;

        SpawnUnits();

        if (data.standStillWhileCasting) enemy.OverrideMovement = false;
        FinishCast(level.cooldown);
    }

    private void SpawnUnits()
    {
        if (level.summons == null) return;

        float hpMul = 1f, dmgMul = 1f, defMul = 1f;
        if (data.useStageScaling && EnemySpawner.Instance != null)
            EnemySpawner.Instance.GetScaling(out hpMul, out dmgMul, out defMul);
        hpMul *= data.hpMultiplier;
        dmgMul *= data.damageMultiplier;
        defMul *= data.defMultiplier;

        int alive = level.maxAlive > 0 ? CountAlive() : 0;

        for (int i = 0; i < level.summons.Count; i++)
        {
            SummonEntry entry = level.summons[i];
            if (entry == null || entry.enemy == null || entry.enemy.prefab == null) continue;

            if (entry.enemy.isBoss)
            {
                Debug.LogWarning($"SummonSkill: '{entry.enemy.name}' là BOSS, không triệu hồi được (BOSS do BossSpawner quản lý).");
                continue;
            }

            for (int n = 0; n < entry.count; n++)
            {
                if (level.maxAlive > 0 && alive >= level.maxAlive) return;      // Đủ số quái triệu hồi cùng sống

                Vector2 pos = MapArea.Clamp(
                    (Vector2)enemy.transform.position + UnityEngine.Random.insideUnitCircle * level.spawnRadius, 0.5f);

                GameObject go = PoolManager.Instance.Get(entry.enemy.prefab, pos, Quaternion.identity);
                EnemyBase unit = go.GetComponent<EnemyBase>();

                // HP theo skill (cột đá) thì ghi đè, không thì dùng hệ số độ khó
                float unitHpMul = (entry.hpOverride > 0f && entry.enemy.baseHp > 0f) ? entry.hpOverride / entry.enemy.baseHp : hpMul;

                // Đơn vị được gọi cùng phe với người triệu hồi (đồng minh triệu hồi thì ra đồng minh)
                unit.Init(entry.enemy, unitHpMul, dmgMul, defMul, enemy.Faction, skillLevel);
                unit.Summoner = enemy;                                          // Đặt SAU Init (Init đặt lại về null)
                alive++;
            }
        }
    }

    // Đếm quái do người này triệu hồi còn sống (chỉ chạy lúc triệu hồi nên duyệt cả tập là chấp nhận được)
    private int CountAlive()
    {
        HashSet<EnemyBase> set = enemy.Faction == Faction.Enemy ? EnemyBase.Active : EnemyBase.Allies;
        int count = 0;
        foreach (EnemyBase e in set)
            if (e.Summoner == enemy && !e.Health.IsDead) count++;
        return count;
    }

    public override void Cancel()
    {
        enemy.Health.OnHealthChanged -= HandleHealthChanged;

        if (Phase == BossCastPhase.Idle) return;
        Phase = BossCastPhase.Idle;
        if (data.standStillWhileCasting) enemy.OverrideMovement = false;
    }
}