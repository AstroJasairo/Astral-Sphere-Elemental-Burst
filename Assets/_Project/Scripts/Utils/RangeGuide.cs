using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

// CÔNG CỤ CÂN BẰNG: vẽ các vòng tròn đồng tâm 1, 2, 3... đơn vị quanh người chơi để nhìn tầm bắn trực quan.
// Đang chơi: vẽ bằng LineRenderer + chữ 3D nên hiện ở CẢ Scene view và Game view.
// Chưa chơi: vẽ Gizmo trong Scene view. Phím F3 bật/tắt. Chỉ chạy ở Editor và Development Build.
public class RangeGuide : MonoBehaviour
{
    [Serializable]
    public class RangeMarker
    {
        public string label = "Tầm";
        public float radius = 5f;
        public Color color = Color.yellow;
        public bool enabled = true;
    }

    [Header("Bám theo (để trống: bám Player khi chơi, bám chính object này khi chưa chơi)")]
    [SerializeField] private Transform target;

    [Header("Vòng đồng tâm")]
    [SerializeField, Min(1)] private int maxRange = 12;
    [SerializeField, Min(0.25f)] private float step = 1f;
    [SerializeField, Min(1)] private int majorEvery = 5;               // Vòng đậm mỗi N vòng
    [SerializeField] private Color ringColor = new Color(1f, 1f, 1f, 0.22f);
    [SerializeField] private Color majorColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private float lineWidth = 0.03f;
    [SerializeField] private bool showLabels = true;
    [SerializeField] private float labelSize = 0.35f;                  // Chiều cao chữ theo đơn vị thế giới

    [Header("Vòng đánh dấu")]
    [Tooltip("Tự thêm vòng tầm của các vũ khí đang mang (cập nhật khi lên cấp)")]
    //[SerializeField] private bool showWeaponRanges = true;
    [SerializeField] private List<RangeMarker> markers = new List<RangeMarker>();      // Vòng thủ công: Brave, tầm bắn quái...

    [Header("Hiển thị")]
    [Tooltip("Material shader Sprite Unlit (dùng Mat_Telegraph). Trống thì dùng Sprites/Default")]
    [SerializeField] private Material material;
    [SerializeField] private int sortingOrder = 500;                   // Vẽ trên mọi thứ
    [SerializeField] private bool startVisible = true;
    [SerializeField] private bool allowHotkey = true;                  // Phím F3 bật/tắt

    private const int Segments = 96;                                   // Số đoạn thẳng xấp xỉ một vòng tròn
    private const float MarkerRefreshInterval = 0.5f;

    private Transform root, gridRoot, markerRoot;
    private Material runtimeMaterial;
    private bool visible;
    private float refreshTimer;
    private int markerSignature = int.MinValue;                        // Dấu vân tay danh sách vòng đánh dấu
    //private readonly List<WeaponDebugRange> tempRanges = new List<WeaponDebugRange>();
    private readonly List<RangeMarker> activeMarkers = new List<RangeMarker>();
    private PlayerStats player;

    // ---------------- Vòng đời ----------------

    private void Awake()
    {
        if (!Debug.isDebugBuild)                                        // Bản phát hành: không làm gì cả
        {
            Destroy(this);
            return;
        }

        visible = startVisible;

        GameObject go = new GameObject("RangeGuideRoot");
        root = go.transform;
        root.SetParent(transform, false);
        gridRoot = new GameObject("Grid").transform;
        gridRoot.SetParent(root, false);
        markerRoot = new GameObject("Markers").transform;
        markerRoot.SetParent(root, false);

        BuildGrid();
        root.gameObject.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null) Destroy(runtimeMaterial);          // Material tạo bằng code phải tự hủy
    }

    private void LateUpdate()
    {
        if (root == null) return;

        // Hotkey F3 (Input System)
        if (allowHotkey && Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
        {
            visible = !visible;
            root.gameObject.SetActive(visible);
        }
        if (!visible) return;

        Transform follow = ResolveTarget();
        root.position = follow != null ? follow.position : transform.position;

        // Vòng đánh dấu: kiểm tra mỗi 0.5s, chỉ dựng lại khi có gì đổi
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer > 0f) return;
        refreshTimer = MarkerRefreshInterval;
        RefreshMarkers();
    }

    private Transform ResolveTarget()
    {
        if (target != null) return target;
        if (GameManager.Instance != null) return GameManager.Instance.Player;
        return null;
    }

    // ---------------- Vòng đồng tâm ----------------

    private void BuildGrid()
    {
        ClearChildren(gridRoot);

        int count = Mathf.FloorToInt(maxRange / step);
        for (int i = 1; i <= count; i++)
        {
            float r = i * step;
            bool major = i % majorEvery == 0;

            CreateRing(gridRoot, r, major ? majorColor : ringColor, major ? lineWidth * 2f : lineWidth, "Ring_" + r);

            if (showLabels)
                CreateLabel(gridRoot, FormatRadius(r), new Vector3(0f, r, 0f), major ? majorColor : ringColor);
        }
    }

    // ---------------- Vòng đánh dấu (vũ khí + thủ công) ----------------

    private void RefreshMarkers()
    {
        activeMarkers.Clear();

        // Thủ công
        for (int i = 0; i < markers.Count; i++)
            if (markers[i] != null && markers[i].enabled && markers[i].radius > 0f) activeMarkers.Add(markers[i]);

        // Tự động từ vũ khí đang mang
        //if (showWeaponRanges) AddWeaponMarkers();

        // Dấu vân tay: chỉ dựng lại khi nhãn hoặc bán kính đổi
        int signature = 17;
        for (int i = 0; i < activeMarkers.Count; i++)
        {
            signature = signature * 31 + (activeMarkers[i].label ?? "").GetHashCode();
            signature = signature * 31 + Mathf.RoundToInt(activeMarkers[i].radius * 100f);
        }
        if (signature == markerSignature) return;
        markerSignature = signature;

        ClearChildren(markerRoot);

        for (int i = 0; i < activeMarkers.Count; i++)
        {
            RangeMarker m = activeMarkers[i];
            CreateRing(markerRoot, m.radius, m.color, lineWidth * 2.5f, "Marker_" + m.label);

            if (showLabels)
            {
                // Rải nhãn quanh vòng (mỗi vòng một góc) để khỏi chồng lên nhau
                float angle = (35f + 27f * i) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * m.radius;
                CreateLabel(markerRoot, $"{m.label} {FormatRadius(m.radius)}", pos, m.color);
            }
        }
    }

    //private void AddWeaponMarkers()
    //{
    //    if (player == null && GameManager.Instance != null && GameManager.Instance.Player != null)
    //        GameManager.Instance.Player.TryGetComponent(out player);
    //    if (player == null || player.Weapons == null) return;

    //    IReadOnlyList<WeaponBase> weapons = player.Weapons.Weapons;
    //    for (int i = 0; i < weapons.Count; i++)
    //    {
    //        WeaponBase w = weapons[i];
    //        if (w == null || w.Data == null) continue;

    //        tempRanges.Clear();
    //        w.CollectDebugRanges(tempRanges);

    //        Color color = Color.HSVToRGB((i * 0.17f) % 1f, 0.75f, 1f);       // Mỗi vũ khí một màu
    //        for (int r = 0; r < tempRanges.Count; r++)
    //        {
    //            if (tempRanges[r].radius <= 0f) continue;
    //            activeMarkers.Add(new RangeMarker
    //            {
    //                label = $"{w.Data.weaponName} {tempRanges[r].label}",
    //                radius = tempRanges[r].radius,
    //                color = color,
    //                enabled = true
    //            });
    //        }
    //    }
    //}

    // ---------------- Dựng hình ----------------

    private Material GetMaterial()
    {
        if (material != null) return material;

        if (runtimeMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("RangeGuide: không tìm thấy shader Sprites/Default, hãy gán Material (Mat_Telegraph).", this);
                return null;
            }
            runtimeMaterial = new Material(shader);
        }
        return runtimeMaterial;
    }

    private void CreateRing(Transform parent, float radius, Color color, float width, string ringName)
    {
        GameObject go = new GameObject(ringName);
        go.transform.SetParent(parent, false);

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = GetMaterial();
        lr.useWorldSpace = false;                           // Tọa độ cục bộ: vòng đi theo root
        lr.loop = true;
        lr.alignment = LineAlignment.TransformZ;
        lr.widthMultiplier = width;
        lr.startColor = color;
        lr.endColor = color;
        lr.sortingOrder = sortingOrder;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        lr.positionCount = Segments;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * (2f * Mathf.PI / Segments);
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
        }
    }

    private void CreateLabel(Transform parent, string text, Vector3 localPos, Color color)
    {
        GameObject go = new GameObject("Label_" + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();           // Chữ 3D (không phải UGUI)
        tmp.text = text;
        tmp.fontSize = labelSize * 10f;                             // TMP 3D: khoảng 10 điểm = 1 đơn vị thế giới
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(color.r, color.g, color.b, Mathf.Max(color.a, 0.8f));
        tmp.sortingOrder = sortingOrder + 1;
        tmp.rectTransform.sizeDelta = new Vector2(8f, 1f);          // Đủ rộng để chữ không bị xuống dòng
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject);
    }

    private static string FormatRadius(float r)
    {
        return r.ToString(Mathf.Approximately(r, Mathf.Round(r)) ? "0" : "0.##");
    }

    // ---------------- Scene view khi chưa chơi (Gizmo) ----------------

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (Application.isPlaying) return;                          // Đang chơi đã có LineRenderer

        Vector3 center = target != null ? target.position : transform.position;

        int count = Mathf.FloorToInt(maxRange / step);
        for (int i = 1; i <= count; i++)
        {
            float r = i * step;
            bool major = i % majorEvery == 0;
            Handles.color = major ? majorColor : ringColor;
            Handles.DrawWireDisc(center, Vector3.forward, r);

            if (showLabels) Handles.Label(center + new Vector3(0f, r, 0f), FormatRadius(r));
        }

        for (int i = 0; i < markers.Count; i++)
        {
            RangeMarker m = markers[i];
            if (m == null || !m.enabled || m.radius <= 0f) continue;

            Handles.color = m.color;
            Handles.DrawWireDisc(center, Vector3.forward, m.radius);
            float angle = (35f + 27f * i) * Mathf.Deg2Rad;
            Handles.Label(center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * m.radius,
                          $"{m.label} {FormatRadius(m.radius)}");
        }
    }

    // Đổi thông số trong Inspector khi đang chơi: dựng lại vòng ngay
    private void OnValidate()
    {
        if (!Application.isPlaying || root == null) return;
        BuildGrid();
        markerSignature = int.MinValue;
        refreshTimer = 0f;
    }
#endif
}