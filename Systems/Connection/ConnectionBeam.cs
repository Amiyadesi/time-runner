using Godot;

namespace Systems.Connection
{
    /// <summary>
    /// 连接光束组件：在玩家与回声之间绘制一条动态可见的光束，并提供线段交叉检测供 ConnectionSensor 和 LaserComponent 使用。
    /// 挂载到场景根节点或关卡节点下；PlayerNode / EchoNode 在运行时由 EchoDirector 或关卡脚本赋值。
    /// </summary>
    public partial class ConnectionBeam : Node2D
    {
        // ── 导出属性 ─────────────────────────────────────────────────────────
        [Export] public Color BeamColorStart { get; set; } = new Color(0.53f, 0.73f, 1f, 0.9f);
        [Export] public Color BeamColorEnd   { get; set; } = new Color(1f,    1f,    1f, 0.3f);
        [Export] public float Thickness      { get; set; } = 4f;

        /// <summary>玩家节点（光束起点）。留空则运行时自动从 "player" 组查找。</summary>
        [Export] public Node2D PlayerNode { get; set; }
        /// <summary>回声节点（光束终点）。留空则每帧自动从 "ghost" 组查找最新活跃回声。</summary>
        [Export] public Node2D EchoNode   { get; set; }

        /// <summary>是否启用自动从 "player"/"ghost" 组查找节点（默认 true）。</summary>
        [Export] public bool AutoFindNodes { get; set; } = true;

        // ── 私有字段 ─────────────────────────────────────────────────────────
        private Line2D _beamLine;

        // 缓存上一帧的端点，避免不必要的清除重建
        private Vector2 _lastStart;
        private Vector2 _lastEnd;
        private bool    _hasPoints;

        // ── Godot 生命周期 ───────────────────────────────────────────────────
        public override void _Ready()
        {
            _beamLine = new Line2D
            {
                Gradient    = BuildGradient(),
                Width       = Thickness,
                Antialiased = true,
            };
            AddChild(_beamLine);

            // 加入组，供 ConnectionSensor / LaserComponent 搜索
            AddToGroup("ConnectionBeamGroup");
        }

        public override void _Process(double delta)
        {
            RefreshBeam();
        }

        // ── 光束刷新 ─────────────────────────────────────────────────────────
        private void RefreshBeam()
        {
            if (AutoFindNodes)
            {
                if (!IsInstanceValid(PlayerNode))
                {
                    var players = GetTree().GetNodesInGroup("player");
                    PlayerNode = players.Count > 0 ? players[0] as Node2D : null;
                }
                if (!IsInstanceValid(EchoNode))
                {
                    var ghosts = GetTree().GetNodesInGroup("ghost");
                    foreach (var g in ghosts)
                    {
                        if (g is Node2D n && IsInstanceValid(n))
                        {
                            EchoNode = n;
                            break;
                        }
                    }
                }
            }
            if (!IsInstanceValid(PlayerNode) || !IsInstanceValid(EchoNode))
            {
                if (_hasPoints) { _beamLine.ClearPoints(); _hasPoints = false; }
                return;
            }

            var start = PlayerNode.GlobalPosition;
            var end   = EchoNode.GlobalPosition;

            // 仅在端点变化时才重建
            if (!_hasPoints || start != _lastStart || end != _lastEnd)
            {
                _beamLine.ClearPoints();
                _beamLine.AddPoint(start - GlobalPosition);   // Line2D 坐标是本地空间
                _beamLine.AddPoint(end   - GlobalPosition);
                _lastStart = start;
                _lastEnd   = end;
                _hasPoints = true;
            }
        }

        // ── 公开接口 ─────────────────────────────────────────────────────────

        /// <summary>返回光束起点（全局坐标）。</summary>
        public Vector2 GetBeamStart() => IsInstanceValid(PlayerNode) ? PlayerNode.GlobalPosition : GlobalPosition;

        /// <summary>返回光束终点（全局坐标）。</summary>
        public Vector2 GetBeamEnd()   => IsInstanceValid(EchoNode)   ? EchoNode.GlobalPosition   : GlobalPosition;

        /// <summary>
        /// 检查光束线段是否与给定的全局 Rect2 相交（用于 ConnectionSensor）。
        /// </summary>
        public bool IntersectsRect(Rect2 globalRect)
        {
            if (!IsInstanceValid(PlayerNode) || !IsInstanceValid(EchoNode)) return false;

            var a = PlayerNode.GlobalPosition;
            var b = EchoNode.GlobalPosition;

            // 快速剔除：AABB 不重叠
            var beamRect = new Rect2(
                new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)),
                new Vector2(Mathf.Abs(b.X - a.X), Mathf.Abs(b.Y - a.Y)));
            if (!beamRect.Intersects(globalRect)) return false;

            // 若任意端点在矩形内则直接相交
            if (globalRect.HasPoint(a) || globalRect.HasPoint(b)) return true;

            // 测试光束线段与矩形 4 条边的线段相交
            var tl = globalRect.Position;
            var tr = tl + new Vector2(globalRect.Size.X, 0);
            var bl = tl + new Vector2(0, globalRect.Size.Y);
            var br = globalRect.End;

            return SegmentsIntersect(a, b, tl, tr)
                || SegmentsIntersect(a, b, tr, br)
                || SegmentsIntersect(a, b, br, bl)
                || SegmentsIntersect(a, b, bl, tl);
        }

        // ── 数学工具 ─────────────────────────────────────────────────────────

        /// <summary>判断两个线段 (p1,p2) 与 (p3,p4) 是否严格相交。</summary>
        private static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4)
        {
            float d1 = Cross(p3, p4, p1);
            float d2 = Cross(p3, p4, p2);
            float d3 = Cross(p1, p2, p3);
            float d4 = Cross(p1, p2, p4);

            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
                ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
                return true;

            // 共线情况：检查端点是否在对方线段上
            if (d1 == 0 && OnSegment(p3, p4, p1)) return true;
            if (d2 == 0 && OnSegment(p3, p4, p2)) return true;
            if (d3 == 0 && OnSegment(p1, p2, p3)) return true;
            if (d4 == 0 && OnSegment(p1, p2, p4)) return true;

            return false;
        }

        private static float Cross(Vector2 O, Vector2 A, Vector2 B)
            => (A.X - O.X) * (B.Y - O.Y) - (A.Y - O.Y) * (B.X - O.X);

        private static bool OnSegment(Vector2 p, Vector2 q, Vector2 r)
            => r.X <= Mathf.Max(p.X, q.X) && r.X >= Mathf.Min(p.X, q.X)
            && r.Y <= Mathf.Max(p.Y, q.Y) && r.Y >= Mathf.Min(p.Y, q.Y);

        // ── 渐变构建 ─────────────────────────────────────────────────────────
        private Gradient BuildGradient()
        {
            var g = new Gradient();
            g.SetColor(0, BeamColorStart);
            g.SetColor(1, BeamColorEnd);
            return g;
        }
    }
}