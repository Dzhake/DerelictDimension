using DerelictDimension.ECS.PhysicsModule;
using Monod.Graphics;

namespace DerelictDimension.Graphics;

/// <summary>
/// Helper class for converting coordinates from one space to another.
/// </summary>
public static class Coords
{
    public static Vector2 ScreenToWorld(Vector2 screen)
    {
        return (screen - Renderer.RenderOffset) / Physics.PixelsInMeter;
    }

    public static Vector2 WorldToScreen(Vector2 world)
    {
        return (world * Physics.PixelsInMeter) + Renderer.RenderOffset;
    }
}
