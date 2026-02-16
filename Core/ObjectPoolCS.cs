using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 对象池 C# 版 - 零 GC 高性能对象复用
/// 适用于高频创建/销毁场景：弹幕、粒子、浮动文字等
/// </summary>
public partial class ObjectPoolCS : Node
{
    [Signal] public delegate void PoolExhaustedEventHandler(StringName poolName);

    private class Pool
    {
        public PackedScene Scene;
        public Stack<Node> Available;
        public HashSet<Node> InUse;
        public Node Parent;
        public int MaxSize;
        public bool AutoExpand;

        public Pool(PackedScene scene, int initialSize, Node parent, int maxSize, bool autoExpand)
        {
            Scene = scene;
            Parent = parent;
            MaxSize = maxSize;
            AutoExpand = autoExpand;
            Available = new Stack<Node>(initialSize > 0 ? initialSize : 8);
            InUse = new HashSet<Node>();
            WarmUp(initialSize);
        }

        private void WarmUp(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var obj = Scene.Instantiate();
                Parent.AddChild(obj);
                Deactivate(obj);
                Available.Push(obj);
            }
        }

        public Node Acquire()
        {
            Node obj;
            if (Available.Count > 0)
            {
                obj = Available.Pop();
            }
            else if (AutoExpand && (MaxSize <= 0 || TotalCount < MaxSize))
            {
                obj = Scene.Instantiate();
                Parent.AddChild(obj);
            }
            else
            {
                return null;
            }

            InUse.Add(obj);
            Activate(obj);
            return obj;
        }

        public void Release(Node obj)
        {
            InUse.Remove(obj);
            Deactivate(obj);
            Available.Push(obj);
        }

        public int TotalCount => Available.Count + InUse.Count;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Activate(Node obj)
        {
            if (obj is Node2D n2d) n2d.Visible = true;
            else if (obj is Node3D n3d) n3d.Visible = true;
            obj.ProcessMode = ProcessModeEnum.Inherit;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Deactivate(Node obj)
        {
            if (obj is Node2D n2d) n2d.Visible = false;
            else if (obj is Node3D n3d) n3d.Visible = false;
            obj.ProcessMode = ProcessModeEnum.Disabled;
        }

        public void Clear()
        {
            foreach (var obj in InUse)
                if (GodotObject.IsInstanceValid(obj)) obj.QueueFree();
            foreach (var obj in Available)
                if (GodotObject.IsInstanceValid(obj)) obj.QueueFree();
            InUse.Clear();
            Available.Clear();
        }
    }

    private readonly Dictionary<StringName, Pool> _pools = new();
    private Node _container;

    public override void _Ready()
    {
        _container = new Node { Name = "PoolContainer" };
        AddChild(_container);
    }

    #region Register / Unregister

    public void RegisterPool(StringName poolName, PackedScene scene,
        int initialSize = 5, int maxSize = 0, bool autoExpand = true)
    {
        if (_pools.ContainsKey(poolName))
            UnregisterPool(poolName);

        var parent = new Node { Name = poolName };
        _container.AddChild(parent);
        _pools[poolName] = new Pool(scene, initialSize, parent, maxSize, autoExpand);
    }

    public void UnregisterPool(StringName poolName)
    {
        if (!_pools.TryGetValue(poolName, out var pool)) return;
        pool.Clear();
        if (GodotObject.IsInstanceValid(pool.Parent))
            pool.Parent.QueueFree();
        _pools.Remove(poolName);
    }

    #endregion

    #region Acquire / Release

    public Node Acquire(StringName poolName)
    {
        if (!_pools.TryGetValue(poolName, out var pool))
        {
            GD.PushError($"[ObjectPoolCS] Pool '{poolName}' not found");
            return null;
        }

        var obj = pool.Acquire();
        if (obj == null)
            EmitSignal(SignalName.PoolExhausted, poolName);
        return obj;
    }

    public void Release(StringName poolName, Node obj)
    {
        if (!_pools.TryGetValue(poolName, out var pool))
        {
            obj.QueueFree();
            return;
        }
        pool.Release(obj);
    }

    public void ReleaseAll(StringName poolName)
    {
        if (!_pools.TryGetValue(poolName, out var pool)) return;
        var buf = new List<Node>(pool.InUse);
        foreach (var obj in buf)
            pool.Release(obj);
    }

    #endregion

    #region Query

    public int GetAvailableCount(StringName poolName) =>
        _pools.TryGetValue(poolName, out var p) ? p.Available.Count : 0;

    public int GetInUseCount(StringName poolName) =>
        _pools.TryGetValue(poolName, out var p) ? p.InUse.Count : 0;

    public bool HasPool(StringName poolName) => _pools.ContainsKey(poolName);

    #endregion

    #region Debug

    public Dictionary<string, Variant> GetComponentData()
    {
        var poolsInfo = new Godot.Collections.Dictionary<string, Variant>();
        foreach (var (name, pool) in _pools)
        {
            poolsInfo[name] = new Godot.Collections.Dictionary<string, Variant>
            {
                ["available"] = pool.Available.Count,
                ["in_use"] = pool.InUse.Count,
                ["total"] = pool.TotalCount,
            };
        }
        return new Dictionary<string, Variant>
        {
            ["type"] = "ObjectPoolCS",
            ["pool_count"] = _pools.Count,
            ["pools"] = poolsInfo,
        };
    }

    #endregion
}
