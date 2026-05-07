using System;
using System.Collections.Generic;
using UnityEngine;

namespace Drum
{
    /// <summary>配表一行：名称 + 多个标签 + 外观。</summary>
    [Serializable]
    public class DrumItemDefinition
    {
        [Tooltip("展示名称")]
        public string displayName = "未命名";

        [Tooltip("兼容旧数据；若 tags 为空则用此项作为唯一标签")]
        public string logicalTag = "";

        [Tooltip("判题用标签，可多选，如：红色、圆形、水果")]
        public List<string> tags = new List<string>();

        public PrimitiveType primitiveType = PrimitiveType.Cube;

        public Color tint = Color.white;

        /// <summary>任务 <paramref name="tag"/> 是否与该行配置匹配（含 legacy logicalTag 与 tags 列表）。</summary>
        public bool MatchesTag(string tag)
        {
            if (string.IsNullOrEmpty(tag))
                return false;
            if (!string.IsNullOrEmpty(logicalTag) && logicalTag == tag)
                return true;
            if (tags == null)
                return false;
            for (var i = 0; i < tags.Count; i++)
            {
                if (tags[i] == tag)
                    return true;
            }

            return false;
        }
    }

    [CreateAssetMenu(fileName = "DrumItemCatalog", menuName = "Drum/物品目录", order = 0)]
    public class DrumItemCatalog : ScriptableObject
    {
        public List<DrumItemDefinition> definitions = new List<DrumItemDefinition>();
    }
}
