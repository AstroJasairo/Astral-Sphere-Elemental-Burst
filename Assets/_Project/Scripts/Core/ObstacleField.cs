using System.Collections.Generic;
using UnityEngine;

// Các vật cản cứng (cột đá) đang có trên sân. Đẩy mọi đối tượng KHÔNG phải Standard ra khỏi chúng.
// Làm bằng code (không dùng collider vật lý) vì collider quái là Trigger nên vật lý không đẩy được.
// Mỗi cột là một vòng tròn bán kính EnemyBase.SolidRadius.
public static class ObstacleField
{
    private const float Overlap = 0.9f;          // Khoảng đẩy = bán kính cột + 90% bán kính thân: vẫn chồng nhẹ để đòn chạm còn trúng cột
    private const float InstantPush = 0.3f;      // Lún ít hơn mức này: đưa ra mép ngay
    private const float PushSpeed = 12f;         // Lún nhiều (cột mới xuất hiện đè lên quái): đẩy mượt, đơn vị/giây
    private const float SlideGain = 0.6f;        // Phần vận tốc đi vào cột được đổi thành trượt ngang

    private static readonly List<EnemyBase> pillars = new List<EnemyBase>();

    public static int Count => pillars.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { pillars.Clear(); }

    public static void Register(EnemyBase pillar) { if (!pillars.Contains(pillar)) pillars.Add(pillar); }
    public static void Unregister(EnemyBase pillar) { pillars.Remove(pillar); }

    private static float MinDistance(EnemyBase pillar, float bodyRadius)
    {
        return pillar.SolidRadius + bodyRadius * Overlap;
    }

    // Đang lún vào cột nào thì đẩy ra. Gọi mỗi FixedUpdate cho đối tượng không phải Standard
    public static void Depenetrate(Rigidbody2D rb, float bodyRadius, float deltaTime)
    {
        Vector2 pos = rb.position;
        bool moved = false;

        for (int i = 0; i < pillars.Count; i++)
        {
            EnemyBase pillar = pillars[i];
            if (pillar == null || !pillar.IsAlive) continue;

            Vector2 offset = pos - (Vector2)pillar.transform.position;
            float min = MinDistance(pillar, bodyRadius);
            float sqr = offset.sqrMagnitude;
            if (sqr >= min * min) continue;

            float dist = Mathf.Sqrt(sqr);
            Vector2 normal = dist > 0.0001f ? offset / dist : Vector2.up;     // Trùng tâm: đẩy lên trên

            float penetration = min - dist;
            float step = penetration <= InstantPush ? penetration : Mathf.Min(penetration, PushSpeed * deltaTime);

            pos += normal * step;
            moved = true;
        }

        if (moved) rb.position = pos;
    }

    // Đang đi vào cột thì bỏ phần đi vào và đổi một phần thành trượt ngang (không kẹt cứng, không đứng yên sau cột)
    public static Vector2 ConstrainVelocity(Vector2 position, Vector2 velocity, float deltaTime, float bodyRadius)
    {
        float original = velocity.magnitude;
        if (original < 0.01f) return velocity;

        Vector2 next = position + velocity * deltaTime;

        for (int i = 0; i < pillars.Count; i++)
        {
            EnemyBase pillar = pillars[i];
            if (pillar == null || !pillar.IsAlive) continue;

            Vector2 center = pillar.transform.position;
            float min = MinDistance(pillar, bodyRadius);
            if ((next - center).sqrMagnitude >= min * min) continue;

            Vector2 normal = position - center;
            float dist = normal.magnitude;
            normal = dist > 0.0001f ? normal / dist : Vector2.up;

            float inward = Vector2.Dot(velocity, normal);
            if (inward >= 0f) continue;                    // Đang đi ra xa cột

            // Chọn bên trượt: theo thành phần ngang sẵn có, không có thì theo vị trí (ổn định, không lắc qua lại)
            Vector2 tangent = new Vector2(-normal.y, normal.x);
            float side = Vector2.Dot(velocity, tangent);
            float sign = Mathf.Abs(side) > 0.001f ? Mathf.Sign(side) : ((position.x + position.y) >= 0f ? 1f : -1f);

            velocity -= inward * normal;                   // Bỏ phần đi vào cột
            velocity += tangent * (sign * -inward * SlideGain);

            if (velocity.sqrMagnitude > original * original)
                velocity = velocity.normalized * original; // Không nhanh hơn tốc độ gốc

            next = position + velocity * deltaTime;
        }

        return velocity;
    }

    // Cột đang chặn ngay trước mặt (cú lao BOSS dùng). margin: chạm sát cột còn trong khoảng này vẫn tính là bị chặn
    public static EnemyBase FindBlocking(Vector2 position, float bodyRadius, float margin)
    {
        for (int i = 0; i < pillars.Count; i++)
        {
            EnemyBase pillar = pillars[i];
            if (pillar == null || !pillar.IsAlive) continue;

            float limit = MinDistance(pillar, bodyRadius) + margin;
            if (((Vector2)pillar.transform.position - position).sqrMagnitude < limit * limit) return pillar;
        }
        return null;
    }
}