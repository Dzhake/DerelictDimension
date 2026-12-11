using Hexa.NET.ImGui;
using Monod.ECS.Systems;
using Monod.Utils.General;

namespace DerelictDimension.DevTools.Perf;

public static class SystemsMonitor
{
    private const int AvgFrameCount = 60;

    public static void DrawGroup(SystemGroup group)
    {
        var perf = group.Perf;
        float groupMs = perf.LastAvgMs(AvgFrameCount);
        long groupMem = perf.LastMemory;

        if (ImGui.TreeNode(group.Name))
        {
            DrawRow(groupMs, groupMem, groupMs, groupMem);

            var children = group.ChildSystems;
            int count = children.Count;
            float avgMs = count > 0 ? groupMs / count : 0f;
            float avgMem = count > 0 ? groupMem / (float)count : 0f;

            for (int n = 0; n < count; n++)
            {
                var system = children[n];
                if (system is SystemGroup innerGroup)
                {
                    DrawGroup(innerGroup);
                }
                else
                {
                    ImGui.Text(system.Name);
                    var systemPerf = system.Perf;
                    DrawRow(systemPerf.LastAvgMs(AvgFrameCount), systemPerf.LastMemory, avgMs, avgMem);
                }
            }
            ImGui.TreePop();
        }
        else
        {
            DrawRow(groupMs, groupMem, groupMs, groupMem);
        }
    }

    /// <summary>Draws "memory  ms" right-aligned; each value is colored against its own average.</summary>
    private static void DrawRow(float ms, long memory, float avgMs, float avgMem)
    {
        // Green (below average) -> yellow (at average) -> red (2x average and above).
        float msRatio = avgMs > 0f ? Math.Clamp(ms / avgMs, 0f, 2f) * 0.5f : 0f;
        float memRatio = avgMem > 0f ? Math.Clamp(memory / avgMem, 0f, 2f) * 0.5f : 0f;

        using var utf8Builder = Utf8Builder.Begin();
        var memText = Utf8Builder.ByteSize(memory);
        var msText = Utf8Builder.Ms(ms);

        float gap = ImGui.GetStyle().ItemSpacing.X;
        float memWidth = ImGui.CalcTextSize(memText).X;
        float msWidth = ImGui.CalcTextSize(msText).X;

        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - memWidth - gap - msWidth);
        ImGui.TextColored(new(memRatio, 1f - memRatio, 0f, 1f), memText);
        ImGui.SameLine();
        ImGui.TextColored(new(msRatio, 1f - msRatio, 0f, 1f), msText);
    }

    public static void Draw()
    {
        DrawGroup(TheGame.LogicSystemRoot);
        DrawGroup(TheGame.DrawSystemRoot);
    }
}