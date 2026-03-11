using Godot;
using Components;
using Systems.Connection;

/// <summary>
/// Level 4 ── 以身为桥（Bridge with Your Body）
///
/// 谜题设计：
///   玩家起点在左侧地面，中间有一段刺（三角形危险区域）。
///   刺的右侧是一座高台，高度超出玩家跳跃极限，无法直接跳上。
///   高台顶部是终点 ★。
///
/// 解题路径：
///   ① 玩家走过刺区（不致死，只造成伤害），到达高台下方（录制路径）
///   ② 回溯 → 回声重走路径，碰到刺区后「死亡固化」→ 变为可踩踏的静态平台
///   ③ 玩家跳上固化回声，借力跳上高台 → ★
///
/// 核心教学：死亡不是失败——过去的牺牲成为现在前进的道路（"连接"主题·情感层）。
///
/// 技术要点：
///   - EchoDirector 的 EchoBody 实例必须开启 EnableDeathSolidify = true
///   - Spike 的 CollisionLayer 需要匹配 EchoBody.HazardDetectMask
/// </summary>
public partial class Level4 : BaseLevel
{
    private DoorComponent     _door;
    private ConnectionSensor  _sensor;

    public override void _Ready()
    {
        base._Ready();
        
        _door   = GetNodeOrNull<DoorComponent>("Mechanics/Door");
        _sensor = GetNodeOrNull<ConnectionSensor>("Mechanics/ConnectionSensor");

        if (_door   == null) { GD.PushWarning("[Level5] Door 未找到");            return; }
        if (_sensor == null) { GD.PushWarning("[Level5] ConnectionSensor 未找到"); return; }

        // 感应器激活 → 开门；失活 → 关门
        _sensor.Activated   += OnSensorActivated;
    }
    
    private void OnSensorActivated()
    {
        _door?.Open();
    }

}
