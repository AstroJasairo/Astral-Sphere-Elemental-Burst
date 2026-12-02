using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Thanh máu BOSS: ẩn cho tới khi có BOSS xuất hiện. Nhiều BOSS: hiện BOSS còn sống xuất hiện sớm nhất.
// Trạng thái miễn nhiễm và giảm sát thương hiện bằng icon ở BossBuffHudView.
public class BossHealthBarView : MonoBehaviour
{
    [SerializeField] private GameObject root;        // Toàn bộ khối BossInfo (mặc định tắt)
    [SerializeField] private Slider hpBar;
    [SerializeField] private TMP_Text nameText;

    private BossBase currentBoss;
    private HealthSystem bossHealth;

    private void OnEnable()
    {
        BossTracker.PrimaryChanged += Bind;          // Sự kiện tĩnh nên đăng ký lúc nào cũng an toàn
        BossTracker.CountChanged += RefreshName;
    }

    private void OnDisable()
    {
        BossTracker.PrimaryChanged -= Bind;
        BossTracker.CountChanged -= RefreshName;
        Unbind();                                    // Có kiểm tra null: BOSS có thể đã bị hủy khi đóng scene
    }

    private void Start()
    {
        root.SetActive(false);
    }

    private void Bind(BossBase boss)
    {
        Unbind();

        if (boss == null)                            // Hết BOSS
        {
            root.SetActive(false);
            return;
        }

        currentBoss = boss;
        bossHealth = boss.Health;
        RefreshName();
        Refresh(bossHealth.CurrentHealth, bossHealth.MaxHealth);
        bossHealth.OnHealthChanged += Refresh;
        root.SetActive(true);
    }

    private void RefreshName()
    {
        if (currentBoss == null) return;

        int others = BossTracker.AliveCount - 1;
        nameText.text = others > 0 ? $"{currentBoss.BossName} (+{others})" : currentBoss.BossName;
    }

    private void Refresh(float current, float max)
    {
        hpBar.value = max > 0f ? current / max : 0f;
    }

    private void Unbind()
    {
        if (bossHealth != null) bossHealth.OnHealthChanged -= Refresh;
        bossHealth = null;
        currentBoss = null;
    }
}