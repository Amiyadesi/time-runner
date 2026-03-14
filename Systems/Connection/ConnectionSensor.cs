using Godot;
using Systems.Connection;

namespace Systems.Connection
{
    /// <summary>
    /// 连接光束传感器：当任意一条 ConnectionBeam（每个玩家→回声线段）经过本感应器区域时，发出 Activated 信号；
    /// 光束离开时发出 Deactivated 信号。可连接到 DoorComponent.Open() 等机关。
    ///
    /// 场景结构（必须）：
    ///   ConnectionSensor (Area2D)
    ///     └─ CollisionShape2D  ← 用于确定感应区域大小，RectangleShape2D 推荐
    ///     └─ SensorVisual (Polygon2D / ColorRect) ← 可选，用于显示激活状态
    /// </summary>
    public partial class ConnectionSensor : Area2D
    {
        // ── 信号 ─────────────────────────────────────────────────────────────
        [Signal] public delegate void ActivatedEventHandler();
        [Signal] public delegate void DeactivatedEventHandler();

        // ── 导出属性 ─────────────────────────────────────────────────────────
        [Export] public Color DefaultColor   { get; set; } = new Color(0f,0f,0f, 0.8f);
        [Export] public Color ActivatedColor { get; set; } = new Color(1f,1f, 1f,    1f);

        /// <summary>
        /// 感应区域大小（本地空间，以 GlobalPosition 为中心的矩形）。
        /// 如果挂了 CollisionShape2D + RectangleShape2D，则自动从形状读取；
        /// 否则使用此值作为默认大小。
        /// </summary>
        [Export] public Vector2 SensorSize { get; set; } = new Vector2(20f, 60f);

        // ── 私有字段 ─────────────────────────────────────────────────────────
        private Sprite2D _visual;
        private PointLight2D _light;
        private bool      _isActivated;

        // ── Godot 生命周期 ───────────────────────────────────────────────────
        public override void _Ready()
        {
            _visual = GetNodeOrNull<Sprite2D>("SensorVisual");
            _light = GetNodeOrNull<PointLight2D>("PointLight2D");
            ApplyVisualColor(DefaultColor);

            // 尝试从 CollisionShape2D + RectangleShape2D 读取形状大小
            var collShape = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
            if (collShape?.Shape is RectangleShape2D rect)
                SensorSize = rect.Size;
        }

        public override void _PhysicsProcess(double delta)
        {
            CheckBeams();
        }

        // ── 光束检测 ─────────────────────────────────────────────────────────
        private void CheckBeams()
        {
            bool hit = false;
            var bounds = GetGlobalSensorRect();

            foreach (Node node in GetTree().GetNodesInGroup("ConnectionBeamGroup"))
            {
                if (node is ConnectionBeam beam && beam.IntersectsRect(bounds))
                {
                    hit = true;
                    break;
                }
            }

            if (hit && !_isActivated)
            {
                _isActivated = true;
                EmitSignal(SignalName.Activated);
                _light.Visible = true;
                ApplyVisualColor(ActivatedColor);
                MusicPlayer.Instance.PlaySfx("Connection");
            }
            else if (!hit && _isActivated)
            {
                _isActivated = false;
                EmitSignal(SignalName.Deactivated);
                _light.Visible = false;
                ApplyVisualColor(DefaultColor);
            }
        }

        // ── 工具方法 ─────────────────────────────────────────────────────────

        /// <summary>返回感应器在全局空间中的矩形包围盒。</summary>
        private Rect2 GetGlobalSensorRect()
            => new Rect2(GlobalPosition - SensorSize * 0.5f, SensorSize);

        private void ApplyVisualColor(Color color)
        {
            if (_visual != null) _visual.SetInstanceShaderParameter("color", color);
        }

        // ── 公用查询 ─────────────────────────────────────────────────────────
        public bool IsActivated => _isActivated;
    }
}