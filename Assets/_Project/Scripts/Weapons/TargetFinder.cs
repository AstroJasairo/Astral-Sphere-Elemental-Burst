using UnityEngine;

// Tìm kẻ địch. Dùng bộ đệm tĩnh nên KHÔNG sinh rác mỗi lần gọi.
public static class TargetFinder
{
    private static readonly Collider2D[] buffer = new Collider2D[128];   // DÙNG CHUNG: đọc kết quả NGAY, không giữ, không gọi lồng khi đang duyệt
    private static ContactFilter2D filter;

    public static Collider2D[] Results => buffer;

    // Mục tiêu có aggro cao nhất trong tầm, bằng nhau thì gần nhất.
    // Cả trận không ai có aggro khác 0 thì chỉ còn là "gần nhất" như trước (không gọi thêm TryGetComponent nào)
    public static Transform FindNearest(Vector2 origin, float range, LayerMask mask)
    {
        int count = FindAll(origin, range, mask);
        bool useAggro = AggroRegistry.AnyNonZero;

        Transform best = null;
        float bestAggro = float.MinValue;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            // So sánh bình phương khoảng cách để tránh phép căn bậc hai (nhanh hơn)
            float sqr = ((Vector2)buffer[i].transform.position - origin).sqrMagnitude;

            float aggro = 0f;
            if (useAggro && buffer[i].TryGetComponent(out IAggroTarget target)) aggro = target.Aggro;

            if (aggro > bestAggro || (Mathf.Approximately(aggro, bestAggro) && sqr < bestSqr))
            {
                bestAggro = aggro;
                bestSqr = sqr;
                best = buffer[i].transform;
            }
        }
        return best;
    }

    // Tìm mọi collider trong một hình chữ nhật xoay góc angleDeg. Kết quả nằm trong Results.
    public static int FindBox(Vector2 center, Vector2 size, float angleDeg, LayerMask mask)
    {
        filter.SetLayerMask(mask);
        filter.useTriggers = true;           // Collider quái là Trigger
        return Physics2D.OverlapBox(center, size, angleDeg, filter, buffer);
    }

    // Trả về số collider tìm được, kết quả nằm trong Results
    public static int FindAll(Vector2 origin, float radius, LayerMask mask)
    {
        filter.SetLayerMask(mask);
        filter.useTriggers = true;           // Collider quái là Trigger
        return Physics2D.OverlapCircle(origin, radius, filter, buffer);
    }
}