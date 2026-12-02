using System;
using System.Collections.Generic;

// Theo dõi các BOSS của trận: bao nhiêu BOSS cần hạ để thắng, bao nhiêu đang sống, BOSS nào hiện trên thanh máu.
// BossSpawner đặt Expected lúc vào trận; BossBase báo khi BOSS xuất hiện và khi chết.
public static class BossTracker
{
    private static readonly List<BossBase> alive = new List<BossBase>();

    public static int Expected { get; private set; } = 1;       // Tổng số BOSS phải hạ để thắng
    public static int Defeated { get; private set; }
    public static int AliveCount => alive.Count;

    // BOSS hiện trên thanh máu: BOSS xuất hiện sớm nhất còn sống
    public static BossBase Primary => alive.Count > 0 ? alive[0] : null;

    public static event Action<BossBase> PrimaryChanged;        // null khi hết BOSS
    public static event Action CountChanged;                    // Số BOSS còn sống đổi (HUD hiện "+N")

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        alive.Clear();
        Expected = 1;
        Defeated = 0;
    }

    public static void Reset(int expected)
    {
        alive.Clear();
        Expected = Math.Max(1, expected);
        Defeated = 0;
    }

    public static void Spawned(BossBase boss)
    {
        alive.Add(boss);
        if (alive.Count == 1) PrimaryChanged?.Invoke(boss);
        CountChanged?.Invoke();
    }

    // Trả về true khi đã hạ ĐỦ mọi BOSS (thắng)
    public static bool Died(BossBase boss)
    {
        bool wasPrimary = alive.Count > 0 && alive[0] == boss;
        alive.Remove(boss);
        Defeated++;

        if (wasPrimary) PrimaryChanged?.Invoke(Primary);        // BOSS kế tiếp hoặc null
        CountChanged?.Invoke();

        return Defeated >= Expected;
    }
}