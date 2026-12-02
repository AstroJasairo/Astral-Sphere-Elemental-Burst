using System.Collections.Generic;
using UnityEngine;

// Đếm số đối tượng có aggro khác 0 trên toàn trận. Bằng 0 thì TargetFinder khỏi tính aggro (không tốn thêm)
public static class AggroRegistry
{
    private static int nonZero;
    public static bool AnyNonZero => nonZero > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { nonZero = 0; }

    public static void Add() { nonZero++; }
    public static void Remove() { nonZero = Mathf.Max(0, nonZero - 1); }
}

// Aggro của một đối tượng = aggro gốc + các nguồn cộng thêm (mỗi nguồn tự Set, tự gỡ bằng Remove hoặc Set 0)
public class AggroSet
{
    private struct Entry { public object source; public float value; }

    private readonly List<Entry> entries = new List<Entry>();
    private float baseValue;
    private bool counted;                            // Đã được tính vào AggroRegistry chưa

    public float Total { get; private set; }

    public void SetBase(float value) { baseValue = value; Recompute(); }

    public void Set(object source, float value)
    {
        bool remove = Mathf.Approximately(value, 0f);

        for (int i = 0; i < entries.Count; i++)
        {
            if (!Equals(entries[i].source, source)) continue;

            if (remove) entries.RemoveAt(i);
            else entries[i] = new Entry { source = source, value = value };
            Recompute();
            return;
        }

        if (!remove) { entries.Add(new Entry { source = source, value = value }); Recompute(); }
    }

    public void Remove(object source) { Set(source, 0f); }

    // Đơn vị về pool hoặc bị hủy: xóa sạch để AggroRegistry không bị lệch
    public void Clear()
    {
        entries.Clear();
        baseValue = 0f;
        Recompute();
    }

    private void Recompute()
    {
        float sum = baseValue;
        for (int i = 0; i < entries.Count; i++) sum += entries[i].value;
        Total = sum;

        bool nonZero = !Mathf.Approximately(sum, 0f);
        if (nonZero == counted) return;

        counted = nonZero;
        if (nonZero) AggroRegistry.Add(); else AggroRegistry.Remove();
    }
}