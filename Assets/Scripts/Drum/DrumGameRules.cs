using System;
using System.Collections.Generic;
using UnityEngine;

namespace Drum
{
    /// <summary>运行时任务步（由 <see cref="DrumGameRules.BuildRuntimeMissionSteps"/> 根据 Spawn Count 展开）。</summary>
    [Serializable]
    public class DrumMissionStep
    {
        public string targetTag = "";
        public string displayNameOverride = "";
        [Min(1)]
        public int eliminateCount = 1;
    }

    [CreateAssetMenu(fileName = "DrumGameRules", menuName = "Drum/游戏规则与任务", order = 1)]
    public class DrumGameRules : ScriptableObject
    {
        [Header("时间")]
        public float roundSeconds = 60f;
        public float wrongPenaltySeconds = 4f;

        [Header("任务（由 Spawn Count 推导）")]
        [Tooltip("每一步需点对当前标签的物体个数；最后一步可能不足此数")]
        [Min(1)]
        public int eliminatePerStep = 2;

        [Tooltip("标签按步轮换：第 1 步用列表第 1 个 tag，第 2 步用第 2 个…超出则从开头再循环")]
        public List<string> missionTagCycle = new List<string>();

        [Header("提示文案")]
        [Tooltip("{0} 替换为当前目标展示名")]
        public string taskFormat = "请找到【{0}】";

        [Header("输入（可选：与 Spawner Inspector 对齐）")]
        public float rotationDegreesPerPixel = 0.32f;
        public float tapMaxDragPixels = 14f;
        public bool invertDragRotation;

        /// <summary>
        /// 根据场上生成总数 <paramref name="totalSpawnCount"/>（即 Spawn Count）展开任务步。
        /// </summary>
        public List<DrumMissionStep> BuildRuntimeMissionSteps(int totalSpawnCount)
        {
            if (totalSpawnCount < 1 || eliminatePerStep < 1 || missionTagCycle == null)
                return new List<DrumMissionStep>();

            var tags = new List<string>();
            for (var i = 0; i < missionTagCycle.Count; i++)
            {
                var raw = missionTagCycle[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                tags.Add(raw.Trim());
            }

            if (tags.Count == 0)
                return new List<DrumMissionStep>();

            var steps = new List<DrumMissionStep>();
            var remaining = totalSpawnCount;
            var stepIndex = 0;
            while (remaining > 0)
            {
                var n = Mathf.Min(eliminatePerStep, remaining);
                steps.Add(new DrumMissionStep
                {
                    targetTag = tags[stepIndex % tags.Count],
                    eliminateCount = n,
                    displayNameOverride = ""
                });
                remaining -= n;
                stepIndex++;
            }

            return steps;
        }
    }
}
