using UnityEngine;
using UnityEngine.UI;

// Ô bật/tắt hiện joystick trong màn hình Settings. Gắn vào object có component Toggle.
[RequireComponent(typeof(Toggle))]
public class JoystickVisibilityToggle : MonoBehaviour
{
    private Toggle toggle;

    private void Awake()
    {
        toggle = GetComponent<Toggle>();
        toggle.onValueChanged.AddListener(OnChanged);
    }

    // Mỗi lần mở Settings: đọc lại giá trị đã lưu (không kích hoạt sự kiện đổi)
    private void OnEnable()
    {
        toggle.SetIsOnWithoutNotify(SaveSystem.Data.showJoystick);
    }

    private void OnChanged(bool on)
    {
        SaveSystem.Data.showJoystick = on;
        SaveSystem.Save();
    }
}