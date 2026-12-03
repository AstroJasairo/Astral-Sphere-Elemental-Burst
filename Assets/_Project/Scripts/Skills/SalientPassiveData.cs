using UnityEngine;

// Nổi bật: tăng aggro cho bản thân. Hệ thống tự tìm mục tiêu luôn chọn aggro cao nhất, rồi gần nhất.
// Cột đá có skill này (cấp = cấp skill triệu hồi) nên quái ưu tiên đánh cột. Dùng chung cho người chơi, đồng minh, quái.
[CreateAssetMenu(menuName = "Astral Sphere/Skills/Passive/Salient")]
public class SalientPassiveData : PassiveSkillData
{
    [Header("Aggro cộng thêm theo cấp 1..5")]
    public float[] aggroBonus = new float[MaxLevel];

    public float GetBonus(int level) => Pick(aggroBonus, level);

    public override PassiveSkillEffect CreateEffect(PlayerStats stats) => new SalientPassiveEffect(stats, this);
    public override PassiveSkillEffect CreateEffect(ISkillOwner owner) => new SalientPassiveEffect(owner, this);

    public override string DescribeLevel(int level)
        => $"Tăng {GetBonus(level):0.#} aggro cho bản thân: kẻ địch và vũ khí tự nhắm sẽ ưu tiên mục tiêu có aggro cao nhất.";

    [ContextMenu("Fill Defaults")]
    private void FillDefaults()
    {
        id = "salient";
        skillName = "Nổi bật";
        aggroBonus = new[] { 1f, 2f, 3f, 4f, 5f };
        upgradeCost = new[] { 1000, 3000, 8000, 20000, 50000 };          // TẠM (chỉ có ý nghĩa khi dùng cho nhân vật)
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}

public class SalientPassiveEffect : PassiveSkillEffect
{
    private readonly SalientPassiveData data;
    private float value;

    public SalientPassiveEffect(ISkillOwner owner, SalientPassiveData data) : base(owner) { this.data = data; }

    public override void SetLevel(int level) { value = data.GetBonus(level); }

    // Gọi nhiều lần vẫn an toàn: Set cùng khóa nguồn là cập nhật, không cộng dồn
    public override void Enable() { owner.SetAggroBonus(this, value); }

    // Câm lặng hoặc đơn vị về pool: gỡ sạch
    public override void Disable() { owner.SetAggroBonus(this, 0f); }
}