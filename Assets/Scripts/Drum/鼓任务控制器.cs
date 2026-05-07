using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Drum
{
    /// <summary>
    /// 任务进度、倒计时、点对/点错；与 <see cref="圆柱表面物体生成器"/> 同物体挂载。
    /// 先于生成器执行，以便生成时可用展开后的任务步。
    /// </summary>
    [DefaultExecutionOrder(-60)]
    [DisallowMultipleComponent]
    public class 鼓任务控制器 : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("rules")]
        DrumGameRules 游戏规则;
        [SerializeField, FormerlySerializedAs("catalog")]
        DrumItemCatalog 物品目录;
        [SerializeField, FormerlySerializedAs("spawner")]
        圆柱表面物体生成器 表面生成器;

        readonly List<DrumMissionStep> _runtimeSteps = new List<DrumMissionStep>();

        int _stepIndex;
        int _remainingThisStep;
        float _timeLeft;
        int _score;
        bool _spawnNotified;
        bool _sessionStarted;

        public int 分数 => _score;
        public float 剩余时间 => _timeLeft;
        public int 当前步骤下标 => _stepIndex;
        public int 本步剩余数量 => _remainingThisStep;
        public IReadOnlyList<DrumMissionStep> 运行时步骤列表 => _runtimeSteps;

        public bool 是否所有步骤完成 => _runtimeSteps.Count > 0 && _stepIndex >= _runtimeSteps.Count;

        /// <summary>
        /// 清场：场上无拾取物，或本关正确点击数已达生成总数（避免 Destroy 当帧仍被计数导致的误判）。
        /// </summary>
        public bool 是否关卡完成 =>
            _sessionStarted && 游戏规则 != null && _runtimeSteps.Count > 0 && 是否所有步骤完成 &&
            (CountPickablesOnDrum() == 0 ||
             (表面生成器 != null && _score >= 表面生成器.生成总数));

        public bool 是否时间到 => _sessionStarted && 游戏规则 != null && _timeLeft <= 0f;

        public string 当前提示全文 => BuildPromptText();

        /// <summary>HUD：Legacy 文本（关卡完成/时间到/异常提示，或「请找到…物品 x 」前缀）。</summary>
        public string 当前提示前缀 => BuildPromptPrefixForHud();

        /// <summary>HUD：TMP 纯数字；非进行态返回 null 表示不显示数量。</summary>
        public string 当前提示数量或空 => BuildPromptCountDigitsOrNull();

        public event Action 状态已改变;

        void Awake()
        {
            if (表面生成器 == null)
                表面生成器 = GetComponent<圆柱表面物体生成器>();
            RebuildRuntimeSteps();
        }

        void RebuildRuntimeSteps()
        {
            _runtimeSteps.Clear();
            if (游戏规则 == null || 表面生成器 == null)
                return;
            _runtimeSteps.AddRange(游戏规则.BuildRuntimeMissionSteps(表面生成器.生成总数));
        }

        void Start()
        {
            _sessionStarted = true;
            if (游戏规则 == null)
            {
                Debug.LogWarning("[鼓任务控制器] 未配置游戏规则，任务系统关闭。");
                return;
            }

            RebuildRuntimeSteps();
            if (_runtimeSteps.Count == 0 && 表面生成器 != null && 表面生成器.生成总数 > 0)
                Debug.LogWarning("[鼓任务控制器] 无有效任务步：请检查 DrumGameRules.eliminatePerStep、missionTagCycle。");

            _timeLeft = Mathf.Max(0f, 游戏规则.roundSeconds);
            _stepIndex = 0;
            _score = 0;
            _remainingThisStep = _runtimeSteps.Count > 0
                ? Mathf.Max(1, _runtimeSteps[0].eliminateCount)
                : 0;
            RaiseChanged();
        }

        void Update()
        {
            if (游戏规则 == null || _runtimeSteps.Count == 0)
                return;
            if (是否关卡完成 || 是否时间到)
                return;

            var prev = _timeLeft;
            _timeLeft -= Time.deltaTime;
            if (_timeLeft < 0f)
                _timeLeft = 0f;
            if (!Mathf.Approximately(prev, _timeLeft))
                RaiseChanged();
        }

        public void 通知生成结束()
        {
            if (_spawnNotified)
                return;
            _spawnNotified = true;
            if (游戏规则 == null || _runtimeSteps.Count == 0)
                return;
            ValidateMissionSpawnCount();
            RaiseChanged();
        }

        public bool 尝试获取任务生成物定义(out List<DrumItemDefinition> defs)
        {
            defs = null;
            if (游戏规则 == null || 物品目录 == null || 物品目录.definitions == null || 表面生成器 == null)
                return false;

            var n = 表面生成器.生成总数;
            if (n < 1)
            {
                defs = new List<DrumItemDefinition>();
                return true;
            }

            if (_runtimeSteps.Count == 0)
                return false;

            defs = new List<DrumItemDefinition>(n);
            for (var s = 0; s < _runtimeSteps.Count; s++)
            {
                var step = _runtimeSteps[s];
                if (step == null || string.IsNullOrEmpty(step.targetTag))
                    return false;
                var def = FindDefinitionForTag(step.targetTag);
                if (def == null)
                    return false;
                var c = Mathf.Max(1, step.eliminateCount);
                for (var i = 0; i < c; i++)
                    defs.Add(def);
            }

            if (defs.Count != n)
            {
                defs = null;
                return false;
            }

            return true;
        }

        void ValidateMissionSpawnCount()
        {
            if (表面生成器 == null)
                return;
            var expected = 表面生成器.生成总数;
            var actual = CountPickablesOnDrum();
            if (expected != actual)
                Debug.LogWarning(
                    $"[鼓任务控制器] 场上可拾取物数量与生成总数不一致：期望 {expected}，场上 {actual}。");
        }

        DrumItemDefinition FindDefinitionForTag(string tag)
        {
            if (物品目录 == null || 物品目录.definitions == null || string.IsNullOrEmpty(tag))
                return null;
            for (var i = 0; i < 物品目录.definitions.Count; i++)
            {
                var d = 物品目录.definitions[i];
                if (d != null && d.MatchesTag(tag))
                    return d;
            }

            return null;
        }

        int CountPickablesOnDrum()
        {
            var root = 表面生成器 != null ? 表面生成器.圆柱根节点 : null;
            if (root == null)
                return 0;
            return root.GetComponentsInChildren<DrumPickableItem>(true).Length;
        }

        public void 尝试处理拾取(DrumPickableItem pick)
        {
            if (pick == null)
                return;

            if (游戏规则 == null || _runtimeSteps.Count == 0)
            {
                pick.RemoveFromPlay();
                return;
            }

            if (是否时间到 || 是否关卡完成)
                return;

            var step = _runtimeSteps[_stepIndex];
            if (pick.HasTag(step.targetTag))
            {
                pick.RemoveFromPlay();
                _score++;
                _remainingThisStep--;
                if (_remainingThisStep <= 0)
                {
                    _stepIndex++;
                    if (_stepIndex < _runtimeSteps.Count)
                        _remainingThisStep = Mathf.Max(1, _runtimeSteps[_stepIndex].eliminateCount);
                    else
                        _remainingThisStep = 0;
                }

                RaiseChanged();
                return;
            }

            _timeLeft -= Mathf.Max(0f, 游戏规则.wrongPenaltySeconds);
            if (_timeLeft < 0f)
                _timeLeft = 0f;
            RaiseChanged();
        }

        string BuildPromptText()
        {
            var prefix = BuildPromptPrefixForHud();
            var digits = BuildPromptCountDigitsOrNull();
            if (digits != null)
                return prefix + digits;
            return prefix;
        }

        string BuildPromptPrefixForHud()
        {
            if (!_sessionStarted)
                return string.Empty;
            if (游戏规则 == null || _runtimeSteps.Count == 0)
                return string.Empty;
            if (是否关卡完成)
                return "关卡完成";
            if (是否时间到)
                return "时间到";
            if (是否所有步骤完成 && CountPickablesOnDrum() > 0 &&
                (表面生成器 == null || _score < 表面生成器.生成总数))
                return "任务步已完成，但未清场（请检查生成逻辑）";

            var step = _runtimeSteps[_stepIndex];
            var name = ResolveDisplayName(step);
            string core;
            if (string.IsNullOrEmpty(游戏规则.taskFormat))
                core = name;
            else
            {
                try
                {
                    core = string.Format(游戏规则.taskFormat, name);
                }
                catch (FormatException)
                {
                    core = name;
                }
            }

            return $"{core} 物品 x ";
        }

        string BuildPromptCountDigitsOrNull()
        {
            if (!_sessionStarted || 游戏规则 == null || _runtimeSteps.Count == 0)
                return null;
            if (是否关卡完成 || 是否时间到)
                return null;
            if (是否所有步骤完成 && CountPickablesOnDrum() > 0 &&
                (表面生成器 == null || _score < 表面生成器.生成总数))
                return null;
            return Mathf.Max(0, _remainingThisStep).ToString();
        }

        string ResolveDisplayName(DrumMissionStep step)
        {
            if (!string.IsNullOrEmpty(step.displayNameOverride))
                return step.displayNameOverride;
            if (物品目录 != null && 物品目录.definitions != null)
            {
                for (var i = 0; i < 物品目录.definitions.Count; i++)
                {
                    var d = 物品目录.definitions[i];
                    if (d != null && d.MatchesTag(step.targetTag))
                        return d.displayName;
                }
            }

            return step.targetTag;
        }

        void RaiseChanged()
        {
            状态已改变?.Invoke();
        }
    }
}
