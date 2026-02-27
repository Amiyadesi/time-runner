# 回溯与回声整合实施方案（Codex）

## 目标
将“回溯结束后释放之前回声”固定为主循环，减少能力碎片化。

## 推荐组件边界
1. TimeRewindComponent
- 只负责录制与回放玩家状态

2. GhostReplayComponent
- 只负责回声实体的重演与交互

3. RewindEchoBridge（编排层）
- 负责把回溯生命周期桥接为回声释放请求

## 关键事件流
- start_rewind()
- stop_rewind()
- if rewind_window >= threshold -> request_echo_release(window)
- echo_spawn(window_frames)

## 关键约束
- 无有效回溯窗口时禁止释放回声
- 回声释放受冷却约束
- 回声与玩家碰撞层分离，避免互相卡死

## UI 最小集
- 能量条
- 回溯窗口条
- 回声就绪/冷却提示
- 失败原因提示（冷却中、能量不足、无有效片段）

## 技术落地步骤
1. 在 Player 节点加 Bridge
2. Bridge 连接 TimeRewind start/stop
3. Bridge 输出 echo_release_requested 给 GhostReplay
4. 能量与冷却统一放 Ability 层处理

## 验收清单
- [ ] 回溯结束自动请求回声
- [ ] 无片段时不会误触发
- [ ] 回声可稳定触发压板/开关
- [ ] 重复回溯不会导致状态错乱
