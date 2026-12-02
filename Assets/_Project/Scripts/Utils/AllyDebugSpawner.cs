using UnityEngine;
using UnityEngine.InputSystem;

// CÔNG CỤ THỬ: phím J (hoặc menu chuột phải) triệu hồi đồng minh quanh người chơi. Chỉ chạy ở Editor/Development Build.
public class AllyDebugSpawner : MonoBehaviour
{
    [SerializeField] private EnemyData allyData;               // EnemyData dùng làm đồng minh (nhân bản từ EnemyData_Warrior)
    [SerializeField, Min(1)] private int count = 1;
    [SerializeField] private float radius = 2f;

    private void Update()
    {
        if (!Debug.isDebugBuild) return;
        if (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) Spawn();
    }

    [ContextMenu("Debug: Spawn Ally")]
    private void Spawn()
    {
        if (!Debug.isDebugBuild || allyData == null || allyData.prefab == null || GameManager.Instance == null) return;

        Transform player = GameManager.Instance.Player;
        for (int i = 0; i < count; i++)
        {
            Vector2 pos = MapArea.Clamp((Vector2)player.position + Random.insideUnitCircle * radius, 0.5f);
            GameObject go = PoolManager.Instance.Get(allyData.prefab, pos, Quaternion.identity);
            go.GetComponent<EnemyBase>().Init(allyData, 1f, 1f, 1f, Faction.Player);
        }
    }
}