using System;
using System.Collections.Generic;
using UnityEngine;

// Một loại quái thêm vào mốc spawn (dùng cho trường hợp lẻ: ngoài roster)
[Serializable]
public class SpawnEntry
{
    public EnemyData enemy;                  // Quái bất kỳ
    [Min(1)] public int count = 1;           // Số con mỗi lần spawn
    [Tooltip("Chỉ spawn mỗi N chu kỳ spawn (1 = mọi chu kỳ)")]
    [Min(1)] public int everyNthWave = 1;
}

// Một cột của bảng spawn: một loại quái của màn này
[Serializable]
public class RosterEntry
{
    public EnemyData enemy;
    [Tooltip("Chỉ spawn mỗi N chu kỳ spawn (1 = mọi chu kỳ). Elite/Mini Boss nên đặt lớn, ví dụ 15 = mỗi 30 giây nếu chu kỳ là 2s")]
    [Min(1)] public int everyNthWave = 1;
}

// Một mốc spawn: từ startTime (giây) trở đi, mỗi chu kỳ spawn bấy nhiêu quái mỗi loại
[Serializable]
public class SpawnPhase
{
    public float startTime;                              // Tính bằng GIÂY (3:00 = 180)

    [Tooltip("Số quái mỗi loại, theo thứ tự cột của Roster. Nhập ở bảng bên dưới ô Phases cho dễ nhìn")]
    public int[] counts = new int[0];

    public List<SpawnEntry> extra = new List<SpawnEntry>();      // Quái thêm lẻ (ngoài roster)

    [Header("Cột cũ: CHỈ dùng khi Roster trống (cần EnemySpawner.enemyByType)")]
    public int melee, ranged, tank, mage, assassin;      // Cận chiến/Xạ thủ/Đỡ đòn/Pháp sư/Sát thủ

    public int GetCount(EnemyType type)
    {
        switch (type)
        {
            case EnemyType.Melee: return melee;
            case EnemyType.Ranged: return ranged;
            case EnemyType.Tank: return tank;
            case EnemyType.Mage: return mage;
            case EnemyType.Assassin: return assassin;
            default: return 0;
        }
    }

    // Số quái của cột roster thứ index
    public int GetRosterCount(int index)
    {
        return (counts != null && index >= 0 && index < counts.Length) ? Mathf.Max(0, counts[index]) : 0;
    }
}

// Dữ liệu một màn chơi. Tạo bằng: Assets > Create > Astral Sphere > Stage Data
[CreateAssetMenu(menuName = "Astral Sphere/Stage Data")]
public class StageData : ScriptableObject
{
    public float spawnInterval = 2f;                     // Chu kỳ spawn (tài liệu: 2 giây)
    public float bossTime = 1800f;                       // 30:00 BOSS xuất hiện
    public bool stopNormalSpawnOnBoss = false;           // true: hết 30:00 thì ngừng spawn quái thường

    // Hệ số máu/sát thương/DEF theo thời gian. Trục X = PHÚT, trục Y = hệ số nhân.
    public AnimationCurve hpMultiplier = new AnimationCurve(new Keyframe(0, 1f), new Keyframe(30, 4f));
    public AnimationCurve damageMultiplier = new AnimationCurve(new Keyframe(0, 1f), new Keyframe(30, 3f));
    public AnimationCurve defMultiplier = AnimationCurve.Constant(0f, 30f, 1f);

    [Header("Roster: các loại quái của MÀN NÀY (mỗi loại một cột). Trống = dùng 5 cột cũ")]
    public List<RosterEntry> roster = new List<RosterEntry>();

    [Tooltip("PHẢI sắp xếp theo startTime tăng dần")]
    public List<SpawnPhase> phases = new List<SpawnPhase>();

    public bool UsesRoster => roster != null && roster.Count > 0;

    // Trả về mốc spawn đang hiệu lực tại thời điểm t (giây). Chưa tới mốc đầu tiên thì trả về null.
    public SpawnPhase GetPhase(float t)
    {
        SpawnPhase result = null;
        foreach (var p in phases)
        {
            if (p.startTime <= t) result = p;   // Mốc nào đã qua thì ghi nhận, lấy mốc cuối cùng đã qua
            else break;
        }
        return result;
    }

    // Giữ mảng số lượng của mọi mốc cùng độ dài với roster
    private void OnValidate()
    {
        if (!UsesRoster || phases == null) return;

        foreach (SpawnPhase p in phases)
        {
            if (p == null) continue;
            if (p.counts == null) p.counts = new int[roster.Count];
            else if (p.counts.Length != roster.Count) Array.Resize(ref p.counts, roster.Count);
        }
    }
}