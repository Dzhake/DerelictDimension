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
        ImGui.Text(Utf8Builder.Format(metrics.ClearCount, "G4"));

        ImGui.Text("DrawCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.DrawCount, "G4"));

        ImGui.Text("PixelShaderCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.PixelShaderCount, "G4"));

        ImGui.Text("PrimitiveCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.PrimitiveCount, "G4"));

        ImGui.Text("SpriteCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.SpriteCount, "G4"));

        ImGui.Text("TargetCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.TargetCount, "G4"));

        ImGui.Text("TextureCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.TextureCount, "G4"));

        ImGui.Text("VertexShaderCount: "u8);
        ImGui.SameLine();
        ImGui.Text(Utf8Builder.Format(metrics.VertexShaderCount, "G4"));
    }
}
