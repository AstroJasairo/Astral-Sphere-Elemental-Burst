using System.Collections.Generic;
using UnityEngine;

public enum EdgeSpawnMode
{
    SkipWhenOutside,    // Ngoài biên thì thử góc khác, không được thì bỏ lượt spawn
    ClampIntoBounds     // Ngoài biên thì kẹp vào mép biên (chỉ nhận nếu nằm ngoài tầm nhìn camera)
}

public class EnemySpawner : MonoBehaviour
{
    public static EnemySpawner Instance { get; private set; }      // Skill Triệu hồi dùng để lấy hệ số độ khó của màn

    [SerializeField] private StageData stage;
    [Tooltip("Cột CŨ, chỉ dùng khi StageData có Roster trống. Thứ tự khớp enum EnemyType: Melee, Ranged, Tank, Mage, Assassin")]
    [SerializeField] private EnemyData[] enemyByType = new EnemyData[5];
    [SerializeField] private int maxAlive = 300;        // Giới hạn quái cùng lúc để bảo vệ hiệu năng
    [SerializeField] private float spawnMargin = 1.5f;  // Khoảng cách thêm ra ngoài mép màn hình

    [Header("Spawn gần biên bản đồ")]
    [SerializeField] private EdgeSpawnMode edgeSpawnMode = EdgeSpawnMode.SkipWhenOutside;

    [Header("Nạp trước pool theo roster của màn (tránh khựng lần đầu gặp mỗi loại quái)")]
    [SerializeField, Min(0)] private int prewarmPerType = 8;

    private const float ViewPadding = 0.5f;             // Lề thêm quanh vùng camera nhìn thấy
    private const int MaxSpawnAttempts = 10;            // Số lần thử chọn góc khác khi điểm rơi không hợp lệ
    private const float SpawnEdgeMargin = 0.5f;         // Quái không spawn sát mép biên

    private float spawnTimer;
    private int waveIndex;                              // Số chu kỳ spawn đã chạy (cho everyNthWave)
    private Camera cam;
    private readonly HashSet<GameObject> prewarmed = new HashSet<GameObject>();

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        cam = Camera.main;
        PrewarmStage();                                 // Start (không phải Awake): MapLoader đã đặt StageData ở Awake
    }

    public void SetStage(StageData newStage)
    {
        stage = newStage;
    }

    // Hệ số máu/sát thương/DEF của màn tại thời điểm hiện tại (cho quái triệu hồi dùng cùng độ khó với quái thường)
    public void GetScaling(out float hp, out float damage, out float def)
    {
        hp = damage = def = 1f;
        if (stage == null || GameManager.Instance == null) return;

        float minutes = GameManager.Instance.ElapsedTime / 60f;
        hp = stage.hpMultiplier.Evaluate(minutes);
        damage = stage.damageMultiplier.Evaluate(minutes);
        def = stage.defMultiplier.Evaluate(minutes);
    }

    private void Update()
    {
        if (stage == null) return;

        spawnTimer += Time.deltaTime;
        if (spawnTimer < stage.spawnInterval) return;

        spawnTimer -= stage.spawnInterval;     // Trừ đi (không đặt về 0) để không lệch nhịp theo thời gian
        SpawnWave();
    }

    // ---------------- Nạp trước pool ----------------

    private void PrewarmStage()
    {
        if (prewarmPerType <= 0 || stage == null || PoolManager.Instance == null) return;

        prewarmed.Clear();

        if (stage.UsesRoster)
        {
            foreach (RosterEntry r in stage.roster) if (r != null) PrewarmOne(r.enemy);
        }
        else
        {
            foreach (EnemyData d in enemyByType) PrewarmOne(d);
        }

        foreach (SpawnPhase p in stage.phases)
        {
            if (p == null || p.extra == null) continue;
            foreach (SpawnEntry e in p.extra) if (e != null) PrewarmOne(e.enemy);
        }
    }

    private void PrewarmOne(EnemyData data)
    {
        if (data == null || data.prefab == null || !prewarmed.Add(data.prefab)) return;

        // Elite trở lên xuất hiện thưa nên chỉ nạp một con
        int count = data.tier >= EnemyTier.Elite ? 1 : prewarmPerType;
        PoolManager.Instance.Prewarm(data.prefab, count);
    }

    // ---------------- Spawn ----------------

    private void SpawnWave()
    {
        float time = GameManager.Instance.ElapsedTime;
        if (stage.stopNormalSpawnOnBoss && time >= stage.bossTime) return;

        SpawnPhase phase = stage.GetPhase(time);
        if (phase == null) return;              // Chưa tới mốc đầu tiên thì chưa spawn

        waveIndex++;

        GetScaling(out float hpMul, out float dmgMul, out float defMul);

        if (stage.UsesRoster)
        {
            // Roster của màn: mỗi cột một loại quái, số lượng theo mốc, thưa theo everyNthWave
            for (int i = 0; i < stage.roster.Count; i++)
            {
                RosterEntry entry = stage.roster[i];
                if (entry == null || entry.enemy == null) continue;
                if (waveIndex % Mathf.Max(1, entry.everyNthWave) != 0) continue;

                int count = phase.GetRosterCount(i);
                for (int n = 0; n < count; n++) SpawnOne(entry.enemy, hpMul, dmgMul, defMul);
            }
        }
        else
        {
            // Cách cũ: 5 cột cố định theo EnemySpawner.enemyByType
            for (int i = 0; i < enemyByType.Length; i++)
            {
                EnemyData data = enemyByType[i];
                if (data == null) continue;     // Loại quái này chưa làm thì bỏ qua

                int count = phase.GetCount((EnemyType)i);
                for (int n = 0; n < count; n++) SpawnOne(data, hpMul, dmgMul, defMul);
            }
        }

        // Quái thêm lẻ của mốc
        if (phase.extra == null) return;
        for (int i = 0; i < phase.extra.Count; i++)
        {
            SpawnEntry e = phase.extra[i];
            if (e == null || e.enemy == null || e.count <= 0) continue;
            if (waveIndex % Mathf.Max(1, e.everyNthWave) != 0) continue;

            for (int n = 0; n < e.count; n++) SpawnOne(e.enemy, hpMul, dmgMul, defMul);
        }
    }

    private void SpawnOne(EnemyData data, float hpMul, float dmgMul, float defMul)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        float baseRadius = Mathf.Sqrt(halfW * halfW + halfH * halfH) + spawnMargin;

        Vector3 playerPos = GameManager.Instance.Player.position;
        Vector3 camPos = cam.transform.position;            // Camera có thể lệch người chơi khi chạm biên (Confiner)

        Vector3 pos = playerPos;
        float radius = baseRadius;
        bool found = false;

        for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
        {
            radius = baseRadius + Random.Range(0f, 2f);
            float angle = Random.value * Mathf.PI * 2f;
            Vector3 candidate = playerPos + (Vector3)(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);

            if (!MapArea.Contains(candidate, SpawnEdgeMargin))
            {
                if (edgeSpawnMode == EdgeSpawnMode.SkipWhenOutside) continue;     // Cách 1: thử góc khác

                // Cách 2: kẹp vào trong biên, nhưng loại nếu rơi vào vùng camera đang nhìn thấy
                candidate = (Vector3)MapArea.Clamp(candidate, SpawnEdgeMargin);

                bool insideView = Mathf.Abs(candidate.x - camPos.x) < halfW + ViewPadding
                               && Mathf.Abs(candidate.y - camPos.y) < halfH + ViewPadding;
                if (insideView) continue;
            }

            pos = candidate;
            found = true;
            break;
        }

        if (!found) return;      // Không có chỗ hợp lệ: bỏ lượt này

        // Chạm trần: không tạo thêm, mà kéo một con đang ở quá xa về vị trí này
        if (EnemyBase.ActiveCount >= maxAlive)
        {
            TryRecycleFarEnemy(pos, radius * 1.5f);
            return;
        }

        GameObject go = PoolManager.Instance.Get(data.prefab, pos, Quaternion.identity);
        go.GetComponent<EnemyBase>().Init(data, hpMul, dmgMul, defMul);
    }

    // Tìm một con quái cách người chơi xa hơn minDistance và dịch chuyển nó tới newPos
    private void TryRecycleFarEnemy(Vector3 newPos, float minDistance)
    {
        float minSqr = minDistance * minDistance;
        Vector3 playerPos = GameManager.Instance.Player.position;

        // Duyệt HashSet bằng foreach không sinh rác
        foreach (EnemyBase enemy in EnemyBase.Active)
        {
            // Không bao giờ tái sử dụng BOSS, Mini Boss trở lên, hay quái do skill triệu hồi (đang gắn với người triệu hồi)
            if (enemy.Data.isBoss || enemy.Tier >= EnemyTier.MiniBoss || enemy.Summoner != null || enemy.Data.solid) continue;

            if ((enemy.transform.position - playerPos).sqrMagnitude > minSqr)
            {
                enemy.TeleportTo(newPos);
                return;   // Mỗi lần chỉ tái sử dụng 1 con
            }
        }
    }
}