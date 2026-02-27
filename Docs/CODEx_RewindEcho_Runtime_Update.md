# CODEx 回溯回声机制更新（逆序消费数组版）

## 变更摘要

当前自动回声释放逻辑改为：
1. 回溯阶段由 `TimeRewindComponent` 消费历史快照（消费顺序：新 -> 旧）。
2. 回溯结束后，导出“被消费快照数组”。
3. 取该数组逆序（旧 -> 新）作为回声播放轨迹。
4. `GhostReplayComponent` 使用该轨迹直接播放回声。

这符合你提出的规则：回声来源于“回溯消耗数据的逆数组”。

## 关键文件

- `Systems/TimeRewind/TimeRewindComponent.cs`
  - 新增 `_lastConsumedSnapshots`。
  - `StopRewind()` 内捕获本次回溯消费帧。
  - 新增 `BuildEchoFramesFromLastRewind()`：输出逆序轨迹帧。

- `Systems/GhostReplay/GhostReplayComponent.cs`
  - 新增 `PlayGhost(IReadOnlyList<GhostFrame> frames)` 重载。
  - 新增 `NormalizePlaybackTimes()`，保障外部轨迹时间轴可播。

- `CharacterComponents/Components/TimeAbilityComponent.cs`
  - Echo 配置新增 `UseRewindConsumedFramesForEcho`（默认开启）。
  - 自动释放回声时优先使用 `BuildEchoFramesFromLastRewind()`。
  - 若轨迹不足则回退旧录制回放。

## 新增关卡脚本模板组件

- `Systems/LevelLogic/RewindEchoSequenceGateComponent.cs`
  - 时序机关门（在窗口内按顺序完成步骤）。

- `Systems/LevelLogic/TutorialHintTriggerComponent.cs`
  - 教学提示触发器（支持一次性）。

- `Systems/LevelLogic/RetryLoopMarkerComponent.cs`
  - 重试循环统计组件（便于调试关卡失败闭环）。
