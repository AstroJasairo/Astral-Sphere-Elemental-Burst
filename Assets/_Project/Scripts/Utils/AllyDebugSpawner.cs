using UnityEngine;
using UnityEngine.InputSystem;

// CÔNG CỤ THỬ: phím J (hoặc menu chuột phải) triệu hồi đơn vị quanh người chơi. Chỉ chạy ở Editor/Development Build.
// Thử đồng minh: Ally Data = quái nhân bản, Faction = Player. Thử cột đá: Ally Data = EnemyData cột.
// Thử cột của quái: Faction = Enemy.
public class AllyDebugSpawner : MonoBehaviour
{
    [SerializeField] private EnemyData allyData;
    [SerializeField] private Faction faction = Faction.Player;
    [SerializeField, Range(1, 5)] private int skillLevel = 1;      // Cấp kỹ năng module của đơn vị (cột: cấp Nổi bật)
    [SerializeField] private float hpOverride = 0f;                // > 0: ghi đè HP (cột đá)
    [SerializeField, Min(1)] private int count = 1;
    [SerializeField] private float radius = 3f;

    private void Update()
    {
        if (!Debug.isDebugBuild) return;
        if (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) Spawn();
    }

    [ContextMenu("Debug: Spawn Unit")]
    private void Spawn()
    {
        if (!Debug.isDebugBuild || allyData == null || allyData.prefab == null || GameManager.Instance == null) return;

        Transform player = GameManager.Instance.Player;
        float hpMul = (hpOverride > 0f && allyData.baseHp > 0f) ? hpOverride / allyData.baseHp : 1f;

        for (int i = 0; i < count; i++)
        {
            Vector2 pos = MapArea.Clamp((Vector2)player.position + Random.insideUnitCircle * radius, 0.5f);
            GameObject go = PoolManager.Instance.Get(allyData.prefab, pos, Quaternion.identity);
            go.GetComponent<EnemyBase>().Init(allyData, hpMul, 1f, 1f, faction, skillLevel);
        }
    }
}