using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Drum
{
    /// <summary>
    /// 在圆柱侧面随机散布目录中的几何体；数量可配置；点击后消失。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class 圆柱表面物体生成器 : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField, FormerlySerializedAs("drumCylinder")]
        Transform 圆柱体;
        [SerializeField, FormerlySerializedAs("autoFindDrumByName")]
        bool 按名称自动查找圆柱 = true;
        [SerializeField, FormerlySerializedAs("drumObjectName")]
        string 圆柱对象名称 = "TreasureDrumCylinder";
        [SerializeField, FormerlySerializedAs("catalog")]
        DrumItemCatalog 物品目录;
        [SerializeField, FormerlySerializedAs("raycastCamera")]
        Camera 射线相机;

        [Header("生成")]
        [SerializeField, FormerlySerializedAs("spawnCount"), Min(0)]
        int 生成数量 = 24;
        [SerializeField, FormerlySerializedAs("itemUniformScale"), Min(0.01f)]
        float 物品统一缩放 = 0.12f;
        [SerializeField, FormerlySerializedAs("radialOutwardPadding"), Min(0f)]
        float 径向外扩边距 = 0.06f;
        [SerializeField, FormerlySerializedAs("heightMargin"), Range(0.05f, 0.49f)]
        float 高度边距 = 0.12f;

        [Header("输入")]
        [SerializeField, FormerlySerializedAs("maxRayDistance")]
        float 最大射线距离 = 200f;
        [SerializeField, FormerlySerializedAs("raycastMask")]
        LayerMask 射线层遮罩 = ~0;
        [Tooltip("按住左键并水平滑动时，每像素对应的绕世界 Y 轴旋转角度")]
        [SerializeField, FormerlySerializedAs("rotationDegreesPerPixel")]
        float 每像素旋转角度 = 0.32f;
        [Tooltip("水平累计位移小于该值（像素）则视为单击，在松开时尝试拾取；超过则只旋转不拾取")]
        [SerializeField, FormerlySerializedAs("tapMaxDragPixels")]
        float 单击最大拖动像素 = 14f;
        [Tooltip("为 true 时反转滑动与旋转方向")]
        [SerializeField, FormerlySerializedAs("invertDragRotation")]
        bool 反转拖动旋转;

        Transform _itemsRoot;
        Vector3 _lastPointer;
        bool _pointerDown;
        float _accumulatedAbsDragX;

        /// <summary>滚筒根节点（任务系统在柱体子层级上查找 DrumPickableItem）。</summary>
        public Transform 圆柱根节点 => 圆柱体;

        /// <summary>本关生成物体总数（与 Inspector「生成数量」一致）。</summary>
        public int 生成总数 => 生成数量;

        void Awake()
        {
            if (射线相机 == null)
                射线相机 = Camera.main;

            if (圆柱体 == null && 按名称自动查找圆柱)
            {
                var go = GameObject.Find(圆柱对象名称);
                if (go != null)
                    圆柱体 = go.transform;
            }

            EnsureItemsRoot();
        }

        void Start()
        {
            生成();
            var mission = GetComponent<鼓任务控制器>();
            if (mission != null)
                mission.通知生成结束();
        }

        void Update()
        {
            if (射线相机 == null || 圆柱体 == null)
                return;

            if (Input.GetMouseButtonDown(0))
            {
                _pointerDown = true;
                _lastPointer = Input.mousePosition;
                _accumulatedAbsDragX = 0f;
            }

            if (Input.GetMouseButton(0) && _pointerDown)
            {
                var cur = Input.mousePosition;
                var delta = cur - _lastPointer;
                _lastPointer = cur;
                _accumulatedAbsDragX += Mathf.Abs(delta.x);
                if (Mathf.Abs(delta.x) > 0.0001f)
                {
                    var sign = 反转拖动旋转 ? 1f : -1f;
                    var deg = sign * delta.x * 每像素旋转角度;
                    圆柱体.Rotate(0f, deg, 0f, Space.World);
                }
            }

            if (Input.GetMouseButtonUp(0) && _pointerDown)
            {
                _pointerDown = false;
                if (_accumulatedAbsDragX <= 单击最大拖动像素)
                    TryPickAtScreen(Input.mousePosition);
            }
        }

        void TryPickAtScreen(Vector3 screenPosition)
        {
            var ray = 射线相机.ScreenPointToRay(screenPosition);
            if (!Physics.Raycast(ray, out var hit, 最大射线距离, 射线层遮罩, QueryTriggerInteraction.Ignore))
                return;

            var pick = hit.collider != null ? hit.collider.GetComponentInParent<DrumPickableItem>() : null;
            if (pick == null)
                return;

            var mission = GetComponent<鼓任务控制器>();
            if (mission != null)
                mission.尝试处理拾取(pick);
            else
                pick.RemoveFromPlay();
        }

        /// <summary>若场上缺少某标签的物品，从目录补一个（需已执行过 <see cref="生成"/>）。</summary>
        public bool 尝试按标签补生成一个(string tag)
        {
            if (string.IsNullOrEmpty(tag) || 物品目录 == null || 物品目录.definitions == null || _itemsRoot == null)
                return false;

            DrumItemDefinition found = null;
            for (var i = 0; i < 物品目录.definitions.Count; i++)
            {
                var d = 物品目录.definitions[i];
                if (d != null && d.MatchesTag(tag))
                {
                    found = d;
                    break;
                }
            }

            if (found == null)
                return false;

            SpawnOne(found, _itemsRoot.childCount);
            return true;
        }

        static List<string> BuildTagListForSpawn(DrumItemDefinition def)
        {
            var list = new List<string>();
            if (def.tags != null)
            {
                for (var i = 0; i < def.tags.Count; i++)
                {
                    var t = def.tags[i];
                    if (string.IsNullOrEmpty(t) || list.Contains(t))
                        continue;
                    list.Add(t);
                }
            }

            if (!string.IsNullOrEmpty(def.logicalTag) && !list.Contains(def.logicalTag))
                list.Add(def.logicalTag);
            return list;
        }

        void EnsureItemsRoot()
        {
            if (_itemsRoot != null)
                return;

            var root = transform.Find("DrumSurfaceItems");
            if (root == null)
            {
                var go = new GameObject("DrumSurfaceItems");
                go.transform.SetParent(transform, false);
                root = go.transform;
            }

            _itemsRoot = root;
        }

        /// <summary>清空并重新生成（可在编辑器或运行时调用）。</summary>
        [ContextMenu("重新生成")]
        public void 生成()
        {
            EnsureItemsRoot();
            ClearSpawned();

            if (圆柱体 == null)
            {
                Debug.LogWarning("[圆柱表面物体生成器] 未指定圆柱体，且未找到对象。");
                return;
            }

            if (物品目录 == null || 物品目录.definitions == null || 物品目录.definitions.Count == 0)
            {
                Debug.LogWarning("[圆柱表面物体生成器] 未配置物品目录或 definitions 为空。");
                return;
            }

            _itemsRoot.SetParent(圆柱体, worldPositionStays: false);
            _itemsRoot.localPosition = Vector3.zero;
            _itemsRoot.localRotation = Quaternion.identity;
            _itemsRoot.localScale = Vector3.one;

            var mission = GetComponent<鼓任务控制器>();
            List<DrumItemDefinition> missionDefs = null;
            var useMissionDefs = mission != null && mission.尝试获取任务生成物定义(out missionDefs);
            if (mission != null && 生成数量 > 0 && !useMissionDefs)
            {
                Debug.LogError(
                    "[圆柱表面物体生成器] 任务生成失败：请检查 DrumGameRules（eliminatePerStep、missionTagCycle）与目录中 tag 是否匹配。本关未生成物体。");
                return;
            }

            for (var i = 0; i < 生成数量; i++)
            {
                DrumItemDefinition def;
                if (useMissionDefs && missionDefs != null && i < missionDefs.Count)
                    def = missionDefs[i];
                else
                    def = 物品目录.definitions[Random.Range(0, 物品目录.definitions.Count)];
                SpawnOne(def, i);
            }
        }

        void ClearSpawned()
        {
            if (_itemsRoot == null)
                return;

            for (int i = _itemsRoot.childCount - 1; i >= 0; i--)
            {
                var ch = _itemsRoot.GetChild(i);
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    DestroyImmediate(ch.gameObject);
                else
#endif
                    Destroy(ch.gameObject);
            }
        }

        void SpawnOne(DrumItemDefinition def, int index)
        {
            var go = GameObject.CreatePrimitive(def.primitiveType);
            go.name = $"Item_{index:000}_{def.logicalTag}";

            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (mat.shader == null || !mat.shader.isSupported)
                    mat = new Material(Shader.Find("Standard"));
                mat.color = def.tint;
                rend.sharedMaterial = mat;
            }

            go.transform.SetParent(_itemsRoot, false);
            var scl = Vector3.one * 物品统一缩放;
            if (!string.IsNullOrEmpty(def.logicalTag) && def.logicalTag.IndexOf("ring", System.StringComparison.OrdinalIgnoreCase) >= 0)
                scl = new Vector3(物品统一缩放 * 2.2f, 物品统一缩放 * 0.22f, 物品统一缩放 * 2.2f);
            go.transform.localScale = scl;

            float theta = Random.Range(0f, Mathf.PI * 2f);
            float cos = Mathf.Cos(theta);
            float sin = Mathf.Sin(theta);
            float y = Random.Range(-1f + 高度边距, 1f - 高度边距);

            float radial = 0.5f + 径向外扩边距;
            var localPos = new Vector3(radial * cos, y, radial * sin);
            go.transform.localPosition = localPos;

            var outward = new Vector3(cos, 0f, sin);
            if (outward.sqrMagnitude > 0.0001f)
                go.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);

            var pick = go.AddComponent<DrumPickableItem>();
            pick.Configure(def.displayName, BuildTagListForSpawn(def));
        }
    }
}
