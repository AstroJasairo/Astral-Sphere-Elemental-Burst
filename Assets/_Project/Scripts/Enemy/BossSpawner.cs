using System.Collections.Generic;
using UnityEngine;

// Triệu hồi BOSS khi tới thời điểm bossTime của màn chơi: BOSS chính, rồi các BOSS thêm theo độ trễ riêng
public class BossSpawner : MonoBehaviour
{
    [SerializeField] private StageData stage;
    [SerializeField] private EnemyData bossData;                                  // BOSS chính
    [SerializeField] private List<BossSpawnEntry> extraBosses = new List<BossSpawnEntry>();
    [SerializeField] private float spawnMargin = 2f;

    private bool spawned;
    private bool[] extraSpawned = new bool[0];

    // Start (không phải Awake): MapLoader đã cấu hình xong ở Awake
    private void Start() { ResetTracker(); }

    private void ResetTracker()
    {
        int expected = bossData != null ? 1 : 0;
        if (extraBosses != null)
            foreach (BossSpawnEntry e in extraBosses)
                if (e != null && e.boss != null) expected++;

        BossTracker.Reset(expected);                                              // Số BOSS phải hạ để thắng
        extraSpawned = new bool[extraBosses != null ? extraBosses.Count : 0];
    }

    private void Update()
    {
        if (stage == null) return;

        float t = GameManager.Instance.ElapsedTime;

        if (!spawned && bossData != null && t >= stage.bossTime)
        {
            spawned = true;
            SpawnBoss(bossData);
        }

        if (extraBosses == null) return;
        for (int i = 0; i < extraBosses.Count && i < extraSpawned.Length; i++)
        {
            BossSpawnEntry e = extraBosses[i];
            if (extraSpawned[i] || e == null || e.boss == null) continue;

            if (t >= stage.bossTime + e.delay)
            {
                extraSpawned[i] = true;
                SpawnBoss(e.boss);
            }
        }
    }

    private void SpawnBoss(EnemyData data)
    {
        // Xuất hiện ngoài mép màn hình theo một góc ngẫu nhiên (cùng cách tính với EnemySpawner)
        Camera cam = Camera.main;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        float radius = Mathf.Sqrt(halfW * halfW + halfH * halfH) + spawnMargin;

        Vector3 playerPos = GameManager.Instance.Player.position;
        Vector3 pos = playerPos;

        // Thử vài góc để rơi vào trong biên. Không được thì kẹp vào trong biên (BOSS bắt buộc phải xuất hiện)
        for (int attempt = 0; attempt < 10; attempt++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            pos = playerPos + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            if (MapArea.Contains(pos, 1f)) break;

            if (attempt == 9) pos = (Vector3)MapArea.Clamp(pos, 1f);
        }

        GameObject go = PoolManager.Instance.Get(data.prefab, pos, Quaternion.identity);
        go.GetComponent<EnemyBase>().Init(data, 1f, 1f);       // Hệ số 1: BOSS không tăng chỉ số theo thời gian
        go.GetComponent<BossBase>().Begin();
    }

    // Chuột phải vào component khi đang Play để gọi mọi BOSS chưa xuất hiện ngay, khỏi phải chờ 30 phút
    [ContextMenu("Debug: Spawn All Bosses Now")]
    private void DebugSpawn()
    {
        if (!spawned && bossData != null) { spawned = true; SpawnBoss(bossData); }

        if (extraBosses == null) return;
        for (int i = 0; i < extraBosses.Count && i < extraSpawned.Length; i++)
        {
            BossSpawnEntry e = extraBosses[i];
            if (extraSpawned[i] || e == null || e.boss == null) continue;
            extraSpawned[i] = true;
            SpawnBoss(e.boss);
        }
    }

    // Cấu hình BOSS và màn chơi từ bên ngoài (null thì giữ nguyên giá trị đã gán trong Inspector)
    public void Configure(StageData newStage, EnemyData newBoss, List<BossSpawnEntry> newExtras = null)
    {
        if (newStage != null) stage = newStage;
        if (newBoss != null) bossData = newBoss;
        if (newExtras != null) extraBosses = newExtras;
    }
}