using Godot;
using System.Collections.Generic;

namespace Systems.Connection
{
    /// <summary>
    /// 连接光束组件：在玩家与一个或多个回声之间绘制动态可见的光束，并提供线段交叉检测供 ConnectionSensor 和 LaserComponent 使用。
    /// 挂载到场景根节点或关卡节点下；PlayerNode 在运行时由 EchoDirector 或关卡脚本赋值，回声由 EchoNodes 列表或自动搜索获得。
    /// </summary>
    public partial class ConnectionBeam : Node2D
    {
        // ── 导出属性 ─────────────────────────────────────────────────────────
        [Export] public Color BeamColorStart { get; set; } = new Color(0.53f, 0.73f, 1f, 0.9f);
        [Export] public Color BeamColorEnd   { get; set; } = new Color(1f,    1f,    1f, 0.3f);
        [Export] public float Thickness      { get; set; } = 4f;

        /// <summary>玩家节点（光束起点）。留空则运行时自动从 "player" 组查找。</summary>
        [Export] public Node2D PlayerNode { get; set; }

        /// <summary>
        /// 手动指定的回声节点列表。通常不需要手动填写，
        /// AutoFindEchoes 启用时会自动收集所有 "ghost" 组的节点。
        /// </summary>
        [Export] public Godot.Collections.Array<Node2D> EchoNodes { get; set; } = new();

        /// <summary>是否启用自动寻找玩家和回声节点（默认 true）。</summary>
        [Export] public bool AutoFindNodes { get; set; } = true;

        /// <summary>是否启用自动从 "ghost" 组查找回声节点（默认 true）。</summary>
        [Export] public bool AutoFindEchoes { get; set; } = true;

        // ── 私有字段 ─────────────────────────────────────────────────────────
        // 每个回声对应一条 Line2D
        private readonly Dictionary<Node2D, Line2D> _beamLines = new Dictionary<Node2D, Line2D>();
        private readonly List<Node2D> _currentEchoes = new List<Node2D>();

        // 缓存上一帧的端点，避免不必要的清除重建
        private Vector2 _lastStart;
        private readonly Dictionary<Node2D, Vector2> _lastEndPositions = new Dictionary<Node2D, Vector2>();
        private bool _hasLines;

        // ── Godot 生命周期 ───────────────────────────────────────────────────
        public override void _Ready()
        {
            // 不再预建单条线；随着回声数量动态创建
            AddToGroup("ConnectionBeamGroup");
        }

        public override void _Process(double delta)
        {
            RefreshBeam();
        }

        // ── 光束刷新 ─────────────────────────────────────────────────────────
        private void RefreshBeam()
        {
            // 自动定位玩家
            if (AutoFindNodes)
            {
                if (!IsInstanceValid(PlayerNode))
                {
                    var players = GetTree().GetNodesInGroup("player");
                    PlayerNode = players.Count > 0 ? players[0] as Node2D : null;
                }
            }

            // 自动收集回声节点
            // 仅排除当前处于休眠（负时间轴）的回声；
            // 已死亡的回声仍保留供光束链接与物理踩踏使用。
            if (AutoFindEchoes)
            {
                _currentEchoes.Clear();
                var ghosts = GetTree().GetNodesInGroup("ghost");
                foreach (var g in ghosts)
                {
                    if (g is Node2D n && IsInstanceValid(n))
                    {
                        // 忽略仅在负时间轴（休眠）状态的回声；
                        // 死亡或已循环结束的回声应继续被链接。
                        if (n is EchoBody eb && eb.IsDormant)
                            continue;
                        _currentEchoes.Add(n);
                    }
                }
            }
            else
            {
                // 用户手动设置的回声列表
                _currentEchoes.Clear();
                foreach (var n in EchoNodes)
                    if (IsInstanceValid(n))
                    {
                        if (n is EchoBody eb && eb.IsDormant)
                            continue;
                        _currentEchoes.Add(n);
                    }
            }

            if (!IsInstanceValid(PlayerNode) || _currentEchoes.Count == 0)
            {
                if (_hasLines)
                {
                    foreach (var line in _beamLines.Values)
                        line.ClearPoints();
                    _hasLines = false;
                }
                return;
            }

            var start = PlayerNode.GlobalPosition;
            bool startChanged = !_hasLines || start != _lastStart;

            // 清除已失效的回声
            var toRemove = new List<Node2D>();
            foreach (var kvp in _beamLines)
            {
                if (!_currentEchoes.Contains(kvp.Key) || !IsInstanceValid(kvp.Key))
                    toRemove.Add(kvp.Key);
            }
            foreach (var e in toRemove)
            {
                RemoveChild(_beamLines[e]);
                _beamLines[e].QueueFree();
                _beamLines.Remove(e);
                _lastEndPositions.Remove(e);
            }

            // 为每个回声更新或创建光束
            foreach (var echo in _currentEchoes)
            {
                if (!_beamLines.ContainsKey(echo))
                {
                    var line = new Line2D
                    {
                        Gradient = BuildGradient(),
                        Width = Thickness,
                        Antialiased = true,
                    };
                    AddChild(line);
                    _beamLines[echo] = line;
                }

                var end = echo.GlobalPosition;
                bool needsUpdate = startChanged;
                if (_lastEndPositions.TryGetValue(echo, out var lastEnd))
                {
                    if (end != lastEnd)
                        needsUpdate = true;
                }
                else
                {
                    needsUpdate = true;
                }

                if (needsUpdate)
                {
                    var line = _beamLines[echo];
                    line.ClearPoints();
                    line.AddPoint(start - GlobalPosition);
                    line.AddPoint(end - GlobalPosition);
                    _lastEndPositions[echo] = end;
                }
            }

            _lastStart = start;
            _hasLines = true;
        }

        // ── 公开接口 ─────────────────────────────────────────────────────────

        /// <summary>返回光束起点（全局坐标）。</summary>
        public Vector2 GetBeamStart() => IsInstanceValid(PlayerNode) ? PlayerNode.GlobalPosition : GlobalPosition;

        /// <summary>
        /// 返回所有有效回声终点位置的集合。
        /// 顺序与内部 EchoNodes 列表保持一致。
        /// </summary>
        public IEnumerable<Vector2> GetBeamEnds()
        {
            foreach (var echo in _beamLines.Keys)
            {
                if (IsInstanceValid(echo))
                    yield return echo.GlobalPosition;
            }
        }

        /// <summary>向显示列表动态添加一个回声节点。</summary>
        public void AddEcho(Node2D echo)
        {
            if (echo == null || !IsInstanceValid(echo))
                return;
            // skip echo nodes that are currently dormant (negative timeline)
            if (echo is EchoBody eb && eb.IsDormant)
                return;
            if (!EchoNodes.Contains(echo))
                EchoNodes.Add(echo);
        }

        /// <summary>从显示列表移除一个回声节点，并销毁对应光束。</summary>
        public void RemoveEcho(Node2D echo)
        {
            if (echo == null)
                return;
            EchoNodes.Remove(echo);
            if (_beamLines.TryGetValue(echo, out var line))
            {
                RemoveChild(line);
                line.QueueFree();
                _beamLines.Remove(echo);
                _lastEndPositions.Remove(echo);
            }
        }

        /// <summary>
        /// 检查任意一条玩家→回声光束线段是否与给定的全局 Rect2 相交（用于 ConnectionSensor）。
        /// </summary>
        public bool IntersectsRect(Rect2 globalRect)
        {
            if (!IsInstanceValid(PlayerNode)) return false;
            if (_beamLines.Count == 0) return false;

            var a = PlayerNode.GlobalPosition;

            // 对每个回声位置执行相交测试，只要有一条相交即可返回 true
            foreach (var echo in _beamLines.Keys)
            {
                if (!IsInstanceValid(echo))
                    continue;

                var b = echo.GlobalPosition;
                var beamRect = new Rect2(
                    new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)),
                    new Vector2(Mathf.Abs(b.X - a.X), Mathf.Abs(b.Y - a.Y)));
                if (!beamRect.Intersects(globalRect))
                    continue;

                if (globalRect.HasPoint(a) || globalRect.HasPoint(b))
                    return true;

                var tl = globalRect.Position;
                var tr = tl + new Vector2(globalRect.Size.X, 0);
                var bl = tl + new Vector2(0, globalRect.Size.Y);
                var br = globalRect.End;

                if (SegmentsIntersect(a, b, tl, tr)
                    || SegmentsIntersect(a, b, tr, br)
                    || SegmentsIntersect(a, b, br, bl)
                    || SegmentsIntersect(a, b, bl, tl))
                {
                    return true;
                }
            }

            return false;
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