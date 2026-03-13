using Godot;
using Components;

/// <summary>
/// Level 2 ── 双手门（Dual Presence Door）
///
/// 谜题设计：
///   两块压板 A（左，靠近出生点）和 B（右，靠近终点）必须【同时】被踩住，
///   中间的 Door（RequiredCount=2）才开门。
///
/// 解题路径（引导玩家自发发现）：
///   ① 向右走到 PlateB，踩住（录制这段路径）
///   ② 在 B 附近回溯 → 回声从起点重走向 PlateB 停住
///   ③ 玩家回溯落点在 PlateA 附近 → 站上 PlateA
///   ④ PlateA + PlateB 同时有实体 → 门开 → 冲过门到达终点
/// </summary>
public partial class Level2 : BaseLevel
{
}


