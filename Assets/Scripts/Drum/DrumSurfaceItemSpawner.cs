using System.Collections.Generic;
using UnityEngine;

namespace Drum
{
    /// <summary>
    /// 在圆柱侧面随机散布目录中的几何体；数量可配置；点击后消失。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class DrumSurfaceItemSpawner : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] Transform drumCylinder;
        [SerializeField] bool autoFindDrumByName = true;
        [SerializeField] string drumObjectName = "TreasureDrumCylinder";
        [SerializeField] DrumItemCatalog catalog;
        [SerializeField] Camera raycastCamera;

        [Header("生成")]
        [SerializeField] [Min(0)] int spawnCount = 24;
        [SerializeField] [Min(0.01f)] float itemUniformScale = 0.12f;
        [SerializeField] [Min(0f)] float radialOutwardPadding = 0.06f;
        [SerializeField] [Range(0.05f, 0.49f)] float heightMargin = 0.12f;

        [Header("输入")]
        [SerializeField] float maxRayDistance = 200f;
        [SerializeField] LayerMask raycastMask = ~0;
        [Tooltip("按住左键并水平滑动时，每像素对应的绕世界 Y 轴旋转角度")]
        [SerializeField] float rotationDegreesPerPixel = 0.32f;
        [Tooltip("水平累计位移小于该值（像素）则视为单击，在松开时尝试拾取；超过则只旋转不拾取")]
        [SerializeField] float tapMaxDragPixels = 14f;
        [Tooltip("为 true 时反转滑动与旋转方向")]
        [SerializeField] bool invertDragRotation;

        Transform _itemsRoot;
        Vector3 _lastPointer;
        bool _pointerDown;
        float _accumulatedAbsDragX;

        /// <summary>滚筒根节点（用于任务系统在柱体子层级上查找 DrumPickableItem）。</summary>
        public Transform DrumRootTransform => drumCylinder;

        /// <summary>本关生成物体总数（与 Inspector「Spawn Count」一致）。</summary>
        public int SpawnCount => spawnCount;

        void Awake()
        {
            if (raycastCamera == null)
                raycastCamera = Camera.main;

            if (drumCylinder == null && autoFindDrumByName)
            {
                var go = GameObject.Find(drumObjectName);
                if (go != null)
                    drumCylinder = go.transform;
            }

            EnsureItemsRoot();
        }

        void Start()
        {
            Spawn();
            var mission = GetComponent<DrumMissionController>();
            if (mission != null)
                mission.NotifySpawnFinished();
        }

        void Update()
        {
            if (raycastCamera == null || drumCylinder == null)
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
                    var sign = invertDragRotation ? 1f : -1f;
                    var deg = sign * delta.x * rotationDegreesPerPixel;
                    drumCylinder.Rotate(0f, deg, 0f, Space.World);
                }
            }

            if (Input.GetMouseButtonUp(0) && _pointerDown)
            {
                _pointerDown = false;
                if (_accumulatedAbsDragX <= tapMaxDragPixels)
                    TryPickAtScreen(Input.mousePosition);
            }
        }

        void TryPickAtScreen(Vector3 screenPosition)
        {
            var ray = raycastCamera.ScreenPointToRay(screenPosition);
            if (!Physics.Raycast(ray, out var hit, maxRayDistance, raycastMask, QueryTriggerInteraction.Ignore))
                return;

            var pick = hit.collider != null ? hit.collider.GetComponentInParent<DrumPickableItem>() : null;
            if (pick == null)
                return;

            var mission = GetComponent<DrumMissionController>();
            if (mission != null)
                mission.TryHandlePick(pick);
            else
                pick.RemoveFromPlay();
        }

        /// <summary>若场上缺少某标签的物品，从目录补一个（需已执行过 <see cref="Spawn"/>）。</summary>
        public bool TrySpawnOneItemMatchingTag(string tag)
        {
            if (string.IsNullOrEmpty(tag) || catalog == null || catalog.definitions == null || _itemsRoot == null)
                return false;

            DrumItemDefinition found = null;
            for (var i = 0; i < catalog.definitions.Count; i++)
            {
                var d = catalog.definitions[i];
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
        [ContextMenu("Regenerate")]
        public void Spawn()
        {
            EnsureItemsRoot();
            ClearSpawned();

            if (drumCylinder == null)
            {
                Debug.LogWarning("[DrumSurfaceItemSpawner] 未指定 drumCylinder，且未找到对象。");
                return;
            }

            if (catalog == null || catalog.definitions == null || catalog.definitions.Count == 0)
            {
                Debug.LogWarning("[DrumSurfaceItemSpawner] 未配置 DrumItemCatalog 或 definitions 为空。");
                return;
            }

            _itemsRoot.SetParent(drumCylinder, worldPositionStays: false);
            _itemsRoot.localPosition = Vector3.zero;
            _itemsRoot.localRotation = Quaternion.identity;
            _itemsRoot.localScale = Vector3.one;

            var mission = GetComponent<DrumMissionController>();
            List<DrumItemDefinition> missionDefs = null;
            var useMissionDefs = mission != null && mission.TryGetMissionSpawnDefinitions(out missionDefs);
            if (mission != null && spawnCount > 0 && !useMissionDefs)
            {
                Debug.LogError(
                    "[DrumSurfaceItemSpawner] 任务生成失败：请检查 DrumGameRules（eliminatePerStep、missionTagCycle）与目录中 tag 是否匹配。本关未生成物体。");
                return;
            }

            for (var i = 0; i < spawnCount; i++)
            {
                DrumItemDefinition def;
                if (useMissionDefs && missionDefs != null && i < missionDefs.Count)
                    def = missionDefs[i];
                else
                    def = catalog.definitions[Random.Range(0, catalog.definitions.Count)];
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
            var scl = Vector3.one * itemUniformScale;
            if (!string.IsNullOrEmpty(def.logicalTag) && def.logicalTag.IndexOf("ring", System.StringComparison.OrdinalIgnoreCase) >= 0)
                scl = new Vector3(itemUniformScale * 2.2f, itemUniformScale * 0.22f, itemUniformScale * 2.2f);
            go.transform.localScale = scl;

            float theta = Random.Range(0f, Mathf.PI * 2f);
            float cos = Mathf.Cos(theta);
            float sin = Mathf.Sin(theta);
            float y = Random.Range(-1f + heightMargin, 1f - heightMargin);

            float radial = 0.5f + radialOutwardPadding;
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
