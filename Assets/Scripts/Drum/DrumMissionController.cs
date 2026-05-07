using System;
using System.Collections.Generic;
using UnityEngine;

namespace Drum
{
    /// <summary>
    /// 任务进度、倒计时、点对/点错；与 <see cref="DrumSurfaceItemSpawner"/> 同物体挂载。
    /// 先于 Spawner 执行，以便生成时可用展开后的任务步。
    /// </summary>
    [DefaultExecutionOrder(-60)]
    [DisallowMultipleComponent]
    public class DrumMissionController : MonoBehaviour
    {
        [SerializeField] DrumGameRules rules;
        [SerializeField] DrumItemCatalog catalog;
        [SerializeField] DrumSurfaceItemSpawner spawner;

        readonly List<DrumMissionStep> _runtimeSteps = new List<DrumMissionStep>();

        int _stepIndex;
        int _remainingThisStep;
        float _timeLeft;
        int _score;
        bool _spawnNotified;
        bool _sessionStarted;

        public int Score => _score;
        public float TimeRemaining => _timeLeft;
        public int CurrentStepIndex => _stepIndex;
        public int RemainingThisStep => _remainingThisStep;
        public IReadOnlyList<DrumMissionStep> RuntimeSteps => _runtimeSteps;

        public bool IsAllStepsComplete => _runtimeSteps.Count > 0 && _stepIndex >= _runtimeSteps.Count;

        /// <summary>
        /// 清场：场上无拾取物，或本关正确点击数已达 Spawn Count（避免 Destroy 当帧仍被计数导致的误判）。
        /// </summary>
        public bool IsLevelComplete =>
            _sessionStarted && rules != null && _runtimeSteps.Count > 0 && IsAllStepsComplete &&
            (CountPickablesOnDrum() == 0 ||
             (spawner != null && _score >= spawner.SpawnCount));

        public bool IsTimeUp => _sessionStarted && rules != null && _timeLeft <= 0f;

        public string CurrentPromptText => BuildPromptText();

        /// <summary>HUD：Legacy 文本（关卡完成/时间到/异常提示，或「请找到…物品 x 」前缀）。</summary>
        public string CurrentPromptPrefixForHud => BuildPromptPrefixForHud();

        /// <summary>HUD：TMP 纯数字；非进行态返回 null 表示不显示数量。</summary>
        public string CurrentPromptCountDigitsOrNull => BuildPromptCountDigitsOrNull();

        public event Action OnStateChanged;

        void Awake()
        {
            if (spawner == null)
                spawner = GetComponent<DrumSurfaceItemSpawner>();
            RebuildRuntimeSteps();
        }

        void RebuildRuntimeSteps()
        {
            _runtimeSteps.Clear();
            if (rules == null || spawner == null)
                return;
            _runtimeSteps.AddRange(rules.BuildRuntimeMissionSteps(spawner.SpawnCount));
        }

        void Start()
        {
            _sessionStarted = true;
            if (rules == null)
            {
                Debug.LogWarning("[DrumMissionController] 未配置 DrumGameRules，任务系统关闭。");
                return;
            }

            RebuildRuntimeSteps();
            if (_runtimeSteps.Count == 0 && spawner != null && spawner.SpawnCount > 0)
                Debug.LogWarning("[DrumMissionController] 无有效任务步：请检查 DrumGameRules.eliminatePerStep、missionTagCycle。");

            _timeLeft = Mathf.Max(0f, rules.roundSeconds);
            _stepIndex = 0;
            _score = 0;
            _remainingThisStep = _runtimeSteps.Count > 0
                ? Mathf.Max(1, _runtimeSteps[0].eliminateCount)
                : 0;
            RaiseChanged();
        }

        void Update()
        {
            if (rules == null || _runtimeSteps.Count == 0)
                return;
            if (IsLevelComplete || IsTimeUp)
                return;

            var prev = _timeLeft;
            _timeLeft -= Time.deltaTime;
            if (_timeLeft < 0f)
                _timeLeft = 0f;
            if (!Mathf.Approximately(prev, _timeLeft))
                RaiseChanged();
        }

        public void NotifySpawnFinished()
        {
            if (_spawnNotified)
                return;
            _spawnNotified = true;
            if (rules == null || _runtimeSteps.Count == 0)
                return;
            ValidateMissionSpawnCount();
            RaiseChanged();
        }

        public bool TryGetMissionSpawnDefinitions(out List<DrumItemDefinition> defs)
        {
            defs = null;
            if (rules == null || catalog == null || catalog.definitions == null || spawner == null)
                return false;

            var n = spawner.SpawnCount;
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
            if (spawner == null)
                return;
            var expected = spawner.SpawnCount;
            var actual = CountPickablesOnDrum();
            if (expected != actual)
                Debug.LogWarning(
                    $"[DrumMissionController] 场上可拾取物数量与 Spawn Count 不一致：期望 {expected}，场上 {actual}。");
        }

        DrumItemDefinition FindDefinitionForTag(string tag)
        {
            if (catalog == null || catalog.definitions == null || string.IsNullOrEmpty(tag))
                return null;
            for (var i = 0; i < catalog.definitions.Count; i++)
            {
                var d = catalog.definitions[i];
                if (d != null && d.MatchesTag(tag))
                    return d;
            }

            return null;
        }

        int CountPickablesOnDrum()
        {
            var root = spawner != null ? spawner.DrumRootTransform : null;
            if (root == null)
                return 0;
            return root.GetComponentsInChildren<DrumPickableItem>(true).Length;
        }

        public void TryHandlePick(DrumPickableItem pick)
        {
            if (pick == null)
                return;

            if (rules == null || _runtimeSteps.Count == 0)
            {
                pick.RemoveFromPlay();
                return;
            }

            if (IsTimeUp || IsLevelComplete)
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

            _timeLeft -= Mathf.Max(0f, rules.wrongPenaltySeconds);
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
            if (rules == null || _runtimeSteps.Count == 0)
                return string.Empty;
            if (IsLevelComplete)
                return "关卡完成";
            if (IsTimeUp)
                return "时间到";
            if (IsAllStepsComplete && CountPickablesOnDrum() > 0 &&
                (spawner == null || _score < spawner.SpawnCount))
                return "任务步已完成，但未清场（请检查生成逻辑）";

            var step = _runtimeSteps[_stepIndex];
            var name = ResolveDisplayName(step);
            string core;
            if (string.IsNullOrEmpty(rules.taskFormat))
                core = name;
            else
            {
                try
                {
                    core = string.Format(rules.taskFormat, name);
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
            if (!_sessionStarted || rules == null || _runtimeSteps.Count == 0)
                return null;
            if (IsLevelComplete || IsTimeUp)
                return null;
            if (IsAllStepsComplete && CountPickablesOnDrum() > 0 &&
                (spawner == null || _score < spawner.SpawnCount))
                return null;
            return Mathf.Max(0, _remainingThisStep).ToString();
        }

        string ResolveDisplayName(DrumMissionStep step)
        {
            if (!string.IsNullOrEmpty(step.displayNameOverride))
                return step.displayNameOverride;
            if (catalog != null && catalog.definitions != null)
            {
                for (var i = 0; i < catalog.definitions.Count; i++)
                {
                    var d = catalog.definitions[i];
                    if (d != null && d.MatchesTag(step.targetTag))
                        return d.displayName;
                }
            }

            return step.targetTag;
        }

        void RaiseChanged()
        {
            OnStateChanged?.Invoke();
        }
    }
}
