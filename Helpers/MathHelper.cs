using Godot;
using System;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 数学工具类 - C# 版本
/// 
/// 适合用 C# 的原因：
///   1. 强类型 + 编译器优化，数学运算性能更高
///   2. in 参数传递避免 Vector2 值拷贝
///   3. [MethodImpl(AggressiveInlining)] 内联优化
///   4. Span/stackalloc 可用于临时缓冲区（高级场景）
///   5. MathF 提供 float 精度数学函数（GDS 只有 double）
/// </summary>
public static class MathHelper
{
    /// <summary>项目默认重力</summary>
    public static readonly float Gravity =
        (float)ProjectSettings.GetSetting("physics/2d/default_gravity");

    private const float TwoPi = MathF.PI * 2f;

    #region 随机偏移

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float CreateRandFOffset(float offsetDeg)
    {
        float rad = Mathf.DegToRad(offsetDeg);
        return (float)GD.RandRange(-rad, rad);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 CreateRandFVector2Offset(float offsetDeg)
    {
        float rad = Mathf.DegToRad(offsetDeg);
        return new Vector2(
            (float)GD.RandRange(-rad, rad),
            (float)GD.RandRange(-rad, rad)
        );
    }

    #endregion

    #region 轨迹计算

    /// <summary>
    /// 环形轨迹速度 - 围绕中心点做稳定旋转
    /// </summary>
    public static Vector2 CalculateCircularVelocity(
        float speed,
        in Vector2 centerPosition,
        float radius,
        in Vector2 selfPosition)
    {
        Vector2 toCenter = centerPosition - selfPosition;
        float distance = toCenter.Length();

        Vector2 radial = toCenter / distance; // normalized
        Vector2 tangent = new(-radial.Y, radial.X);

        float radialSpeed = 0f;
        float error = distance - radius;

        if (MathF.Abs(error) > 5f)
        {
            radialSpeed = Mathf.Clamp(error * 2f, -speed * 0.3f, speed * 0.3f);
        }

        return tangent * speed + radial * radialSpeed;
    }

    /// <summary>
    /// 追踪弹道 - 使用自然底数平滑追踪目标
    /// </summary>
    public static Vector2 CalculateTrackingTrajectory(
        in Vector2 currentVelocity,
        in Vector2 currentPos,
        in Vector2 targetPos,
        float speed,
        float trackingStrength,
        float delta)
    {
        Vector2 targetDir = (targetPos - currentPos).Normalized();
        Vector2 currentDir = currentVelocity.Normalized();

        float blend = 1f - MathF.Exp(-trackingStrength * delta * 3f);
        Vector2 newDir = currentDir.Lerp(targetDir, blend);

        return newDir * speed;
    }

    /// <summary>
    /// 正弦波动弹道
    /// </summary>
    public static Vector2 CalculateSineWaveTrajectory(
        in Vector2 initialDirection,
        float speed,
        float time,
        float waveAmplitude,
        float waveFrequency,
        float offset = 1f)
    {
        Vector2 forward = initialDirection.Normalized();
        Vector2 perpendicular = new(-forward.Y, forward.X);

        float waveOffset = MathF.Sin(time * waveFrequency * TwoPi) * waveAmplitude;
        Vector2 direction = forward + perpendicular * waveOffset * 0.1f;

        if (offset > 0f)
        {
            return direction.Normalized().Rotated(CreateRandFOffset(offset)) * speed;
        }
        return direction.Normalized() * speed;
    }

    /// <summary>
    /// 反弹弹道（带阻尼）
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 CalculateBounceTrajectory(
        in Vector2 currentVelocity,
        in Vector2 collisionNormal,
        float bounceDamping = 0.8f)
    {
        return currentVelocity.Bounce(collisionNormal) * bounceDamping;
    }

    #endregion

    #region 常用插值

    /// <summary>指数衰减插值（帧率无关）</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ExpDecay(float current, float target, float decay, float delta)
    {
        return target + (current - target) * MathF.Exp(-decay * delta);
    }

    /// <summary>指数衰减插值 Vector2 版本</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 ExpDecay(in Vector2 current, in Vector2 target, float decay, float delta)
    {
        float t = MathF.Exp(-decay * delta);
        return target + (current - target) * t;
    }

    /// <summary>SmoothDamp - 类 Unity 的平滑阻尼（帧率无关）</summary>
    public static float SmoothDamp(
        float current, float target, ref float velocity,
        float smoothTime, float delta, float maxSpeed = float.PositiveInfinity)
    {
        smoothTime = MathF.Max(0.0001f, smoothTime);
        float omega = 2f / smoothTime;
        float x = omega * delta;
        float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);

        float change = current - target;
        float maxChange = maxSpeed * smoothTime;
        change = Mathf.Clamp(change, -maxChange, maxChange);

        float temp = (velocity + omega * change) * delta;
        velocity = (velocity - omega * temp) * exp;
        float result = (current - change) + (change + temp) * exp;

        // 防止过冲
        if ((target - current > 0f) == (result > target))
        {
            result = target;
            velocity = 0f;
        }
        return result;
    }

    #endregion
}
