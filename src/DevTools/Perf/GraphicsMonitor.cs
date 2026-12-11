using Hexa.NET.ImGui;
using Monod.Graphics;
using Monod.Utils.General;

namespace DerelictDimension.DevTools.Perf;

public static class GraphicsMonitor
{
    public static void Draw()
    {
        var msBuilder = Utf8Builder.Begin();
        Utf8Builder.AppendRaw("Draw time:  "u8);
        Utf8Builder.AppendMs(TheGame.GameDrawPerf.LastAvgMs());
        ImGui.Text(msBuilder.GetBuffer());
        msBuilder.Dispose();


        var memoryBuilder = Utf8Builder.Begin();
        Utf8Builder.AppendRaw("Draw alloc: "u8);
        Utf8Builder.AppendByteSize(TheGame.GameDrawPerf.LastMemory);
        ImGui.Text(memoryBuilder.GetBuffer());
        memoryBuilder.Dispose();

        ImGui.Separator();


        var metrics = Renderer.device.Metrics;
        ImGui.Text("ClearCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.ClearCount.ToString("G4"));

        ImGui.Text("DrawCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.DrawCount.ToString("G4"));

        ImGui.Text("PixelShaderCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.PixelShaderCount.ToString("G4"));

        ImGui.Text("PrimitiveCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.PrimitiveCount.ToString("G4"));

        ImGui.Text("SpriteCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.SpriteCount.ToString("G4"));

        ImGui.Text("TargetCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.TargetCount.ToString("G4"));

        ImGui.Text("TextureCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.TextureCount.ToString("G4"));

        ImGui.Text("VertexShaderCount: "u8);
        ImGui.SameLine();
        ImGui.Text(metrics.VertexShaderCount.ToString("G4"));
    }
}
