using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(HealthSystem), typeof(StatusEffectHandler))]
public class EnemyBase : MonoBehaviour, ISkillOwner, IDamageTarget
{
    // CHỈ phát cho quái phe Enemy: người nghe (điểm, rơi vật phẩm, mana, thắng BOSS) không cần biết đồng minh
    public static event Action<EnemyBase> EnemyKilled;

    // Phát cho MỌI đơn vị chết (quái, đồng minh, cột)
    public static event Action<EnemyBase> UnitDied;

    // Quái phe Enemy đang hoạt động (Brave, aura, giới hạn maxAlive... đều dùng tập này nên tự bỏ qua đồng minh)
    public static readonly HashSet<EnemyBase> Active = new HashSet<EnemyBase>();
    public static int ActiveCount => Active.Count;

    // Đồng minh và cột phe người chơi đang hoạt động
    public static readonly HashSet<EnemyBase> Allies = new HashSet<EnemyBase>();

    public static void ResetStatics() { Active.Clear(); Allies.Clear(); }      // GameManager gọi khi vào trận mới

    // Bản sao tập đồng minh để duyệt an toàn khi gây sát thương (đồng minh chết sẽ tự gỡ khỏi tập gốc)
    private static readonly List<EnemyBase> allyBuffer = new List<EnemyBase>();
    public static List<EnemyBase> SnapshotAllies()
    {
        allyBuffer.Clear();
        foreach (EnemyBase a in Allies) allyBuffer.Add(a);
        return allyBuffer;
    }

    public EnemyData Data { get; private set; }
    public Faction Faction { get; private set; } = Faction.Enemy;
    public Transform Target => target;                      // Mục tiêu hiện tại (EnemyShooter, kỹ năng BOSS dùng để ngắm)
    public float MaxHealth => health.MaxHealth;             // Máu tối đa thực tế (đã nhân hệ số độ khó). Vẫn đọc được lúc phát EnemyKilled
    public bool OverrideMovement { get; set; }              // true: BOSS đang tự điều khiển (lao tới...), EnemyBase không đuổi theo nữa

    // Bậc kẻ địch (cho giao thức của Đoạt mệnh...)
    public EnemyTier Tier => Data != null ? Data.EffectiveTier : EnemyTier.Normal;
    public EnemyTier TargetTier => Tier;                    // IAggroTarget

    // Quái đã triệu hồi con này (null nếu sinh tự nhiên theo màn). Dùng để đếm số quái triệu hồi còn sống và không bị dịch chuyển
    public EnemyBase Summoner { get; set; }

    // Nguồn triệu hồi không phải EnemyBase (skill của người chơi). Dùng để đếm và thay thế đơn vị đã gọi
    public object SummonSource { get; set; }

    // Đặt lại thời gian tồn tại sau Init (skill triệu hồi có thời gian riêng theo cấp). 0 = không giới hạn
    public void SetLifetime(float seconds) { lifeLeft = seconds > 0f ? seconds : 0f; }

    // Loại sát thương của đòn CHẠM. BOSS đặt Mechanic khi một cơ chế dùng đòn chạm (reset mỗi lần Init)
    public DamageKind ContactKind { get; set; } = DamageKind.Normal;

    // ----- Aggro -----
    private readonly AggroSet aggro = new AggroSet();
    public float Aggro => aggro.Total;
    public void SetAggroBonus(object source, float value) { aggro.Set(source, value); }

    // ----- ISkillOwner / IDamageTarget -----
    public Transform Transform => transform;
    public HealthSystem Health => health;
    public DamageReductionSet Reductions { get; } = new DamageReductionSet();
    public event Action<float> OnDamaged;
    public event Action<HealthSystem, EnemyTier> OnHitTarget;      // Quái vừa đánh trúng một mục tiêu (Đoạt mệnh nghe)

    public bool IsAlive => health != null && !health.IsDead && isActiveAndEnabled;
    public bool IsDormant => health != null && health.IsDormant;   // Tối thượng: đứng yên, ngừng tấn công
    public Rigidbody2D Body => rb;                                  // Module kỹ năng (Lao tới) điều khiển trực tiếp

    public void SetImmunity(object source, ImmunityFlags flags)
    {
        health.Immunities.Set(source, flags);
        Debuffs.PurgeImmune(health.Immunities.Flags);
    }

    public void ReceiveHealing(float amount)
    {
        if (amount > 0f) health.Heal(amount);
    }

    // Nhận một đòn từ nguồn khác (đòn chạm, đạn, telegraph) qua DEF, kháng và miễn nhiễm của đơn vị này
    public void ReceiveHit(float amount, ElementType element, DamageKind kind)
    {
        health.TakeHit(amount, element, kind);
    }

    [Header("Đồng minh")]
    [SerializeField] private Color allyTint = new Color(0.45f, 0.85f, 1f);     // Màu thân khi là đồng minh

    private const float EdgeMargin = 0.3f;
    private const float RetargetInterval = 0.25f;               // Chọn lại mục tiêu 4 lần/giây (so le giữa các đơn vị)
    private const float AttackCooldown = 1f;                    // Hồi sát thương khi chạm (chia cho tốc độ đánh)

    // Debuff của quái. Thuộc tính lấy lười: tự thêm component nếu prefab chưa có
    private EnemyDebuffSystem debuffs;
    public EnemyDebuffSystem Debuffs
    {
        get
        {
            if (debuffs == null && !TryGetComponent(out debuffs))
                debuffs = gameObject.AddComponent<EnemyDebuffSystem>();
            return debuffs;
        }
    }

    private EnemySkillRunner skillRunner;
    private EnemySkillRunner SkillRunner
    {
        get
        {
            if (skillRunner == null && !TryGetComponent(out skillRunner))
                skillRunner = gameObject.AddComponent<EnemySkillRunner>();
            return skillRunner;
        }
    }

    // Các hệ số do debuff (BOSS và EnemyShooter đọc)
    public float Damage => damage * Debuffs.DamageDealtMultiplier;     // Sát thương đã nhân hệ số theo thời gian và Exhaust
    public float DamageDealtMultiplier => Debuffs.DamageDealtMultiplier;
    public float SpeedMultiplier => Debuffs.SpeedMultiplier;           // Slow
    public float AttackSpeedMultiplier => Debuffs.AttackSpeedMultiplier;   // Tê cóng
    public bool IsStunned => Debuffs.IsStunned;

    private Rigidbody2D rb;
    private HealthSystem health;
    private StatusEffectHandler status;
    private SpriteRenderer bodyRenderer;
    private Color normalColor = Color.white;

    // ----- Vật cản (Cột đá) -----
    public float BodyRadius { get; private set; } = 0.4f;                    // Bán kính thân (CircleCollider2D x scale), dùng để đẩy khỏi cột
    public bool IsSolid => Data != null && Data.solid;
    public float SolidRadius => (Data != null && Data.solidRadius > 0f) ? Data.solidRadius : BodyRadius;
    private bool Pushable => Tier != EnemyTier.Standard;                     // Standard (cột) không bị cột đẩy

    private Transform target;
    private IAggroTarget targetInfo;
    private PlayerStats playerStats;                            // Người chơi: ứng viên mục tiêu và nguồn ATK
    private float retargetTimer;

    private float damage;
    private float defense;               // DEF thực tế = baseDef x hệ số theo thời gian
    private float nextAttackTime;
    private float stopDistanceSqr;       // Quái tầm xa dừng lại khi tới khoảng cách này
    private float followSqr;             // Đồng minh đi theo người chơi: dừng cách bấy xa
    private float lifeLeft;              // Thời gian tồn tại còn lại (0 = không giới hạn)

    // ---------------- Layer theo phe ----------------

    private static int enemyLayer = -2, allyLayer = -2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLayerCache() { enemyLayer = allyLayer = -2; }

    private static int LayerFor(Faction faction)
    {
        if (enemyLayer == -2)
        {
            enemyLayer = LayerMask.NameToLayer("Enemy");
            allyLayer = LayerMask.NameToLayer("Ally");
            if (allyLayer < 0)
                Debug.LogWarning("EnemyBase: chưa có layer 'Ally' (Project Settings > Tags and Layers). Đồng minh tạm dùng layer Enemy " +
                                 "nên vũ khí người chơi sẽ bắn trúng đồng minh.");
        }

        if (faction == Faction.Player && allyLayer >= 0) return allyLayer;
        return enemyLayer >= 0 ? enemyLayer : 0;
    }

    // ---------------- Vòng đời ----------------

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthSystem>();
        health.OnDied += HandleDied;
        health.DamageTaken += HandleDamageTaken;                 // Phát lại thành OnDamaged cho kỹ năng dùng chung
        health.IncomingFilter = FilterIncoming;                  // DEF, kháng, miễn nhiễm, Vulnerable (gán một lần)
        status = GetComponent<StatusEffectHandler>();
        if (status == null) status = gameObject.AddComponent<StatusEffectHandler>();

        bodyRenderer = GetComponentInChildren<SpriteRenderer>();
        if (bodyRenderer != null) normalColor = bodyRenderer.color;

        CircleCollider2D circle = GetComponent<CircleCollider2D>();
        if (circle != null)
        {
            Vector3 s = transform.lossyScale;
            BodyRadius = circle.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
        }
    }

    // Không thêm vào Active/Allies ở OnEnable: phe chỉ biết sau Init
    private void OnDisable()
    {
        ObstacleField.Unregister(this);
        Active.Remove(this);
        Allies.Remove(this);
        aggro.Clear();                                           // Giữ AggroRegistry không lệch
    }

    private void HandleDamageTaken(float amount) { OnDamaged?.Invoke(amount); }

    // defMultiplier, faction, skillLevel là tham số TÙY CHỌN ở cuối: chỗ gọi cũ vẫn biên dịch.
    // skillLevel > 0: cấp kỹ năng module của đơn vị (đơn vị được triệu hồi dùng cấp của skill triệu hồi). 0 = theo độ khó.
    public void Init(EnemyData data, float hpMultiplier, float damageMultiplier, float defMultiplier = 1f,
                     Faction faction = Faction.Enemy, int skillLevel = 0)
    {
        Summoner = null;
        SummonSource = null;
        Data = data;
        Faction = faction;

        // Phe quyết định layer và tập đơn vị đang hoạt động
        gameObject.layer = LayerFor(faction);
        Active.Remove(this);
        Allies.Remove(this);
        if (faction == Faction.Enemy) Active.Add(this); else Allies.Add(this);
        if (data.solid) ObstacleField.Register(this); else ObstacleField.Unregister(this);

        Transform playerTransform = GameManager.Instance.Player;
        if (playerStats == null || playerStats.transform != playerTransform)
            playerTransform.TryGetComponent(out playerStats);

        damage = data.baseDamage * damageMultiplier;
        if (faction == Faction.Player && data.scaleWithPlayerAtk && playerStats != null) damage *= playerStats.Atk;

        defense = data.baseDef * defMultiplier;
        health.Init(data.baseHp * hpMultiplier);                 // Cũng xóa mọi miễn nhiễm và bất tử

        aggro.Clear();
        aggro.SetBase(data.baseAggro);

        rb.linearVelocity = Vector2.zero;
        nextAttackTime = 0f;
        OverrideMovement = false;
        ContactKind = DamageKind.Normal;
        lifeLeft = data.lifetime > 0f ? data.lifetime : 0f;
        status.ResetEffects();
        Debuffs.ResetAll();                                      // Quái lấy lại từ pool: xóa debuff và DOT cũ

        // Kháng nguyên tố cơ bản của quái = một nguồn giảm sát thương (cùng hệ thống với người chơi)
        Reductions.Clear();
        if (data.elementResist != null)
        {
            foreach (ElementType e in ElementMaskUtil.Basic)
            {
                float resist = data.elementResist.GetClamped(e);
                if (!Mathf.Approximately(resist, 0f)) Reductions.Set(this, (int)e, resist);
            }
        }

        // Quái tầm xa dừng ở 90% tầm đánh. Cận chiến (attackRange = 0) thì luôn lao vào.
        float stop = data.attackRange * 0.9f;
        stopDistanceSqr = stop * stop;
        followSqr = data.followDistance * data.followDistance;

        if (bodyRenderer != null) bodyRenderer.color = faction == Faction.Player ? allyTint : normalColor;

        // Chọn mục tiêu ngay (kỹ năng và EnemyShooter đọc Target), rồi so le nhịp chọn lại giữa các đơn vị
        Retarget();
        retargetTimer = UnityEngine.Random.value * RetargetInterval;

        if (data.HasModules) SkillRunner.Setup(data, skillLevel);   // Chỉ quái có module mới tốn component. Quái cũ còn runner thì tự dọn ở OnDisable
    }

    // ---------------- Chọn mục tiêu theo Aggro ----------------

    private void Update()
    {
        if (Data == null) return;

        if (lifeLeft > 0f)
        {
            lifeLeft -= Time.deltaTime;
            if (lifeLeft <= 0f) { Despawn(); return; }           // Hết thời gian tồn tại: biến mất lặng lẽ
        }

        retargetTimer -= Time.deltaTime;
        bool lost = !Data.solid && (targetInfo == null || !targetInfo.IsAlive);
        if (lost || retargetTimer <= 0f)
        {
            retargetTimer = RetargetInterval;
            Retarget();
        }
    }

    // Biến mất không tính là bị hạ gục (không điểm, không vật phẩm)
    public void Despawn() { PoolManager.Instance.Release(gameObject); }

    // Quái: ứng viên = người chơi (luôn, kể cả ngoài tầm nhìn) + đồng minh/cột trong tầm nhìn.
    // Đồng minh: ứng viên = quái trong tầm nhìn; không có thì đi theo người chơi.
    // Luật: aggro cao nhất, bằng nhau thì gần nhất.
    private void Retarget()
    {
        if (Data.solid) { targetInfo = null; target = null; return; }          // Cột không đuổi, không đánh
        Vector2 pos = rb.position;
        float sight = Data.sightRange;
        float sightSqr = sight > 0f ? sight * sight : float.MaxValue;

        IAggroTarget best = null;
        float bestAggro = float.MinValue, bestSqr = float.MaxValue;

        if (Faction == Faction.Enemy)
        {
            if (playerStats != null) Consider(playerStats, pos, float.MaxValue, ref best, ref bestAggro, ref bestSqr);
            foreach (EnemyBase ally in Allies) Consider(ally, pos, sightSqr, ref best, ref bestAggro, ref bestSqr);
        }
        else
        {
            foreach (EnemyBase foe in Active) Consider(foe, pos, sightSqr, ref best, ref bestAggro, ref bestSqr);
            if (best == null && playerStats != null) best = playerStats;     // Hết quái: đi theo người chơi
        }

        targetInfo = best;
        target = best != null ? best.Transform : null;
    }

    private static void Consider(IAggroTarget candidate, Vector2 pos, float maxSqr,
                                 ref IAggroTarget best, ref float bestAggro, ref float bestSqr)
    {
        if (candidate == null || !candidate.IsAlive) return;

        float sqr = ((Vector2)candidate.Transform.position - pos).sqrMagnitude;
        if (sqr > maxSqr) return;

        float a = candidate.Aggro;
        if (a > bestAggro || (Mathf.Approximately(a, bestAggro) && sqr < bestSqr))
        {
            best = candidate;
            bestAggro = a;
            bestSqr = sqr;
        }
    }

    // ---------------- Nhận sát thương ----------------

    // Sát thương nhận vào theo nguyên tố: miễn nhiễm, giảm sát thương, DEF, rồi Vulnerable.
    // Pure bỏ qua miễn nhiễm nguyên tố, giảm sát thương và DEF.
    private float FilterIncoming(float amount, ElementType element)
    {
        if (Data == null) return amount;

        if (element != ElementType.Pure)
        {
            if (ElementMaskUtil.Contains(Data.elementImmunity, element)) return 0f;

            amount *= 1f - Reductions.GetTotalReduction(element);     // Kháng cơ bản + Giáp sắt... (cùng luật gộp với người chơi)
            amount *= 100f / (100f + Mathf.Max(0f, defense));
        }

        return amount * Debuffs.DamageTakenMultiplier;          // Vulnerable áp dụng cả Pure
    }

    // BOSS gọi khi bắt đầu một đòn lao: đòn lao luôn gây sát thương nếu trúng, dù đang trong hồi chiêu chạm
    public void ResetContactCooldown() { nextAttackTime = 0f; }

    // ---------------- Di chuyển ----------------

    private void FixedUpdate()
    {
        if (Data == null) return;

        if (health.IsDormant)                                  // Tối thượng: đứng yên
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        if (Pushable && ObstacleField.Count > 0) ObstacleField.Depenetrate(rb, BodyRadius, Time.fixedDeltaTime);
        if (OverrideMovement) return;
        if (status.TryGetForcedVelocity(out Vector2 forced))
        {
            Move(forced);     // Bị trói hoặc đẩy lùi: bỏ qua việc đuổi theo
            return;
        }

        if (Debuffs.IsStunned)             // Choáng: đứng yên (đẩy lùi ở trên vẫn tác dụng)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (target == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toTarget = (Vector2)target.position - rb.position;

        // Đã vào tầm bắn thì đứng yên (EnemyShooter lo việc bắn). Đồng minh đi theo người chơi dừng cách followDistance
        float stopSqr = stopDistanceSqr;
        if (Faction == Faction.Player && ReferenceEquals(targetInfo, playerStats)) stopSqr = Mathf.Max(stopSqr, followSqr);

        if (stopSqr > 0f && toTarget.sqrMagnitude <= stopSqr)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        Move(toTarget.normalized * Data.moveSpeed * Debuffs.SpeedMultiplier);   // Slow
    }

    // Đặt vận tốc nhưng không cho vượt biên bản đồ và không đâm xuyên cột (đẩy lùi, đuổi theo đều đi qua đây)
    private void Move(Vector2 velocity)
    {
        velocity = MapArea.ConstrainVelocity(rb.position, velocity, Time.fixedDeltaTime, EdgeMargin);

        if (Pushable && ObstacleField.Count > 0)
            velocity = ObstacleField.ConstrainVelocity(rb.position, velocity, Time.fixedDeltaTime, BodyRadius);

        rb.linearVelocity = velocity;
    }

    public void TeleportTo(Vector2 position)
    {
        rb.position = position;
        transform.position = position;
    }

    // ---------------- Đòn chạm ----------------

    private void OnTriggerStay2D(Collider2D other)
    {
        if (Time.time < nextAttackTime) return;
        if (Debuffs.IsStunned || health.IsDormant) return;     // Choáng hoặc Dormant: không gây sát thương khi chạm

        float hit = Damage;
        if (hit <= 0f) return;                                 // Đơn vị sát thương 0 (cột đá): không tấn công

        // Đánh bất kỳ mục tiêu KHÁC PHE: người chơi, đồng minh, cột, hoặc quái (nếu mình là đồng minh)
        if (!other.TryGetComponent(out IDamageTarget victim)) return;
        if (victim.Faction == Faction || !victim.IsAlive) return;

        victim.ReceiveHit(hit, Data.damageElement, ContactKind);          // Damage đã nhân hệ số Exhaust
        if (victim is PlayerStats player) HitEffect.ApplyAll(Data.hitEffects, player);   // Áp dụng cả khi khiên hấp thụ hết sát thương

        OnHitTarget?.Invoke(victim.Health, victim.TargetTier);
        nextAttackTime = Time.time + AttackCooldown / Debuffs.AttackSpeedMultiplier;
    }

    // ---------------- Chết ----------------

    private void HandleDied()
    {
        try
        {
            UnitDied?.Invoke(this);
            if (Faction == Faction.Enemy && !Data.solid) EnemyKilled?.Invoke(this);   // Đồng minh và cột chết: không điểm, không vật phẩm, không mana
        }
        finally
        {
            PoolManager.Instance.Release(gameObject);   // Luôn trả về pool, kể cả khi có hàm lắng nghe bị lỗi
        }
    }

    // ---------------- Debug (chỉ Editor/Development Build): thử Đoạt mệnh mà không cần đánh lâu ----------------
    [ContextMenu("Debug: Set HP to 10%")]
    private void DebugSetLow()
    {
        if (!Debug.isDebugBuild || health == null) return;
        health.TakeDamage(health.CurrentHealth - health.MaxHealth * 0.10f);
    }
}