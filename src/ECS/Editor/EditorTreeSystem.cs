using Hexa.NET.ImGui;
using Monod.ECS.Systems;
using Monod.InputModule;
using Monod.Utils.General;
using System;
using System.Collections.Generic;

namespace DerelictDimension.ECS.Editor;

public class EditorTreeSystem : SystemBase
{
    public static bool Show;

    // TODO (perf:low) check if there's a better way to implement multiselection, because storing a really long list is probably not the best solution. Tho afaik IEnumerator allocates on each use, so something like enumerator which returns next entity from the query would be worse here.
    /// <summary>
    /// Entities visible in the tree, in order. Updated during render, cleared at the beginning of a frame.
    /// </summary>
    public readonly List<long> VisibleRows = new(1024);

    public bool DoMultiselect;
    public int MultiselectIndex;
    public bool MultiselectIsAdditive;

    public long DraggedPid = -1;
    public long DraggedIntoPid = -1;
    public bool DragFinished;

    public string FilterEntityName = "";
    public string FilterComponentNames = "";
    public int FilterEntityId = -1;
    public long FilterEntityPid = -1;
    public bool ShowUnmatchingEntities = true;
    public bool ShowUnmatchingParentsEntities = true;

    public StringComparison FilterStringComparison = StringComparison.OrdinalIgnoreCase;
    public static System.Numerics.Vector4 InvalidDragDropOutlineColor = Color.DarkGray.ToVector4().ToNumerics();

    /// <summary>
    /// Id of the last entity clicked without multiselect active.
    /// </summary>
    public long AnchorPid = -1;
    public int AnchorIndex;

    public override void Update(SystemCtx ctx)
    {
        if (!Show) return;

        VisibleRows.Clear();
        AnchorIndex = -1;

        PushStyles();
        ImGui.Begin("Entity Tree"u8);

        ImGui.SeparatorText("Filters"u8);
        if (ImGui.Button("Reset filters"u8))
        {
            FilterEntityName = "";
            FilterEntityId = -1;
            FilterEntityPid = -1;
            FilterComponentNames = "";
        }

        ImGui.Checkbox("Show Unmatching Entities"u8, ref ShowUnmatchingEntities);
        ImGui.Checkbox("Show Unmatching Parents Entities"u8, ref ShowUnmatchingParentsEntities);
        DrawFilterInputs();

        ImGui.SeparatorText("Tree"u8);
        foreach (var entity in ctx.GetQuery(Queries.All).Entities)
        {
            if (!entity.Parent.IsNull) continue;
            DrawEntity(entity);
        }

        ImGui.End();
        PopStyles();

        if (DoMultiselect)
        {
            DoMultiselect = false;
            ApplyMultiselection();
        }

        if (DragFinished)
        {
            ApplyDrag(ctx);
        }
    }

    private void DrawFilterInputs()
    {
        var disabledColor = ImGui.GetStyleColor(ImGuiCol.FrameBg) * 0.8f;

        bool entityNameFilterActive = IsEntityNameFilterActive();
        if (!entityNameFilterActive) ImGui.PushStyleColor(ImGuiCol.FrameBg, disabledColor.PackedValue);
        ImGui.InputText("Name"u8, ref FilterEntityName, 100u);
        if (!entityNameFilterActive) ImGui.PopStyleColor();

        bool entityIdFilterActive = IsEntityIdFilterActive();
        if (!entityIdFilterActive) ImGui.PushStyleColor(ImGuiCol.FrameBg, disabledColor.PackedValue);
        ImGui.InputInt("Id"u8, ref FilterEntityId);
        if (!entityIdFilterActive) ImGui.PopStyleColor();

        bool entityPidFilterActive = IsEntityPidFilterActive();
        if (!entityPidFilterActive) ImGui.PushStyleColor(ImGuiCol.FrameBg, disabledColor.PackedValue);
        ImGui.InputLong("Pid"u8, ref FilterEntityPid);
        if (!entityPidFilterActive) ImGui.PopStyleColor();

        /* TODO (dev qol: low :sob:) implement component names filter, probably just by iterating all components and checking if they name fits, but what if there's a better way?
         * 
         * bool componentNamesFilterActive = IsComponentNamesFilterActive();
        if (!componentNamesFilterActive) ImGui.PushStyleColor(ImGuiCol.FrameBg, disabledColor.PackedValue);
        ImGui.InputText("Components", ref FilterComponentNames, 100u);
        if (!componentNamesFilterActive) ImGui.PopStyleColor();*/
    }

    public void PushStyles()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new System.Numerics.Vector2(4, 1));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new System.Numerics.Vector2(8, 2));
    }

    public void PopStyles()
    {
        ImGui.PopStyleVar(2);
    }

    private void DrawEntity(Entity entity)
    {
        int rowIndex = VisibleRows.Count;
        bool filteredOut = IsFilteredOut(in entity);
        if (!filteredOut) VisibleRows.Add(entity.Pid);
        if (entity.Pid == AnchorPid) AnchorIndex = rowIndex;

        ImGui.PushID(entity.Id);
        var headerColor = PushEntityColors(ref entity, filteredOut);

        const ImGuiTreeNodeFlags noChildrenFlags = ImGuiTreeNodeFlags.SpanFullWidth | ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.Bullet | ImGuiTreeNodeFlags.Framed;
        const ImGuiTreeNodeFlags hasChildrenFlags = ImGuiTreeNodeFlags.Framed | ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanFullWidth;
        var treeNodeFlags = entity.ChildCount == 0 ? noChildrenFlags : hasChildrenFlags;
        treeNodeFlags |= ImGuiTreeNodeFlags.Selected;

        bool open = ImGui.TreeNodeEx(entity.HasName ? entity.Name.value : "", treeNodeFlags);

        var store = entity.Store;
        bool isThisDropTargetValid = DraggedPid != -1 && !store.WouldCreateCycle(entity.Id, store.PidToId(DraggedPid));
        if (!isThisDropTargetValid) ImGui.PushStyleColor(ImGuiCol.DragDropTarget, InvalidDragDropOutlineColor);
        DrawEntityDragTarget(entity, isThisDropTargetValid);
        if (!isThisDropTargetValid) ImGui.PopStyleColor();


        if (ImGui.IsItemHovered())
            EditorSelection.HoveredPids.Add(entity.Pid);

        if (ImGui.IsItemClicked(ImGuiMouseButton.Left) && !ImGui.IsItemToggledOpen())
            OnEntityClicked(entity.Pid, rowIndex);
        DrawEntityDragSource(ref entity, store);

        if (headerColor != null) ImGui.PopStyleColor();
        ImGui.PopStyleColor(2);

        if (open)
        {
            foreach (var child in entity.ChildEntities)
                DrawEntity(child);
            ImGui.TreePop();
        }

        ImGui.PopID();
    }

    private void DrawEntityDragTarget(Entity entity, bool isThisDropTargetValid)
    {

        if (ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload<EntityPayloadData>(ImGuiDragDropFlags.AcceptBeforeDelivery);

            if (ImGui.IsValidPayload<EntityPayloadData>(payload))
            {
                DraggedIntoPid = entity.Pid;
                if (isThisDropTargetValid && payload.Delivery)
                    DragFinished = true;
            }

            ImGui.EndDragDropTarget();
        }
    }

    private void DrawEntityDragSource(ref Entity entity, EntityStore store)
    {
        if (ImGui.BeginDragDropSource())
        {
            DraggedPid = entity.Pid;

            ImGui.SetDragDropPayload(new EntityPayloadData() { Pid = entity.Pid });

            var utfBuilder = Utf8Builder.Begin();
            Utf8Builder.AppendString(entity.HasName ? entity.Name.value : "<Unnamed Entity>");
            Utf8Builder.AppendRaw("\nPid: "u8);
            Utf8Builder.AppendFormat(entity.Pid);
            Utf8Builder.AppendRaw("\nId: "u8);
            Utf8Builder.AppendFormat(entity.Id);
            ImGui.Text(utfBuilder.GetBuffer());
            utfBuilder.Dispose();

            if (DraggedIntoPid != -1 && DraggedIntoPid != DraggedPid && store.WouldCreateCycle(store.PidToId(DraggedIntoPid), store.PidToId(DraggedPid)))
            {
                ImGui.TextColored(Color.Red.ToVector4().ToNumerics(), "Can't attach a parent to its child!"u8);
            }

            ImGui.EndDragDropSource();
        }
    }

    private static Color? PushEntityColors(ref Entity entity, bool filteredOut)
    {
        Color? headerColor = null;
        var headerActiveColor = Color.MediumPurple;
        var headerHoveredColor = Color.Yellow * 0.7f;
        if (EditorSelection.SelectedPids.Contains(entity.Pid))
        {
            headerColor = Color.MediumPurple * 0.7f;
            headerHoveredColor = Color.MediumPurple * 0.9f;
        }
        else if (EditorSelection.HoveredPids.Contains(entity.Pid))
        {
            headerColor = Color.Yellow * 0.7f;
        }

        if (filteredOut)
        {
            headerColor ??= ImGui.GetStyleColor(ImGuiCol.Header);
            headerColor *= 0.7f;
            headerHoveredColor *= 3f / 7f;
        }

        if (headerColor != null) ImGui.PushStyleColor(ImGuiCol.Header, headerColor.Value.PackedValue);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, headerHoveredColor.PackedValue);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, headerActiveColor.PackedValue);
        return headerColor;
    }

    private void OnEntityClicked(long pid, int rowIndex)
    {
        bool ctrl = Input.IsCtrlDown();
        bool shift = Input.IsShiftDown();
        bool isSelected = EditorSelection.SelectedPids.Contains(pid);
        var modifier = ctrl ? isSelected ? SelectionModifier.Remove : SelectionModifier.Add : SelectionModifier.Replace;

        if (shift)
        {
            DoMultiselect = true;
            MultiselectIndex = rowIndex;
            MultiselectIsAdditive = ctrl;
            return;
        }

        EditorSelection.Select([pid], modifier);
        AnchorPid = pid;
    }

    public bool IsFilteredOut(in Entity entity)
    {
        if (
        (IsEntityIdFilterActive() && entity.Id != FilterEntityId) ||
        (IsEntityPidFilterActive() && entity.Pid != FilterEntityPid) ||
        (IsEntityNameFilterActive() && entity.HasName && !entity.Name.value.Contains(FilterEntityName, FilterStringComparison))
        )
            return true;

        return false;
    }

    public bool IsEntityPidFilterActive() => FilterEntityPid != -1;
    public bool IsEntityIdFilterActive() => FilterEntityId != -1;
    public bool IsEntityNameFilterActive() => !string.IsNullOrEmpty(FilterEntityName);
    public bool IsComponentNamesFilterActive() => !string.IsNullOrEmpty(FilterComponentNames);

    private void ApplyMultiselection()
    {
        long clickedPid = VisibleRows[MultiselectIndex];
        bool isSelected = EditorSelection.SelectedPids.Contains(clickedPid);
        var modifier = MultiselectIsAdditive ? isSelected ? SelectionModifier.Remove : SelectionModifier.Add : SelectionModifier.Replace;

        // Anchor missing (probably deleted): do a plain click.
        if (AnchorIndex < 0)
        {
            EditorSelection.Select([clickedPid], modifier);
            AnchorPid = clickedPid;
            return;
        }

        int from = Math.Min(AnchorIndex, MultiselectIndex);
        int to = Math.Max(AnchorIndex, MultiselectIndex);

        EditorSelection.SelectRange(VisibleRows, from, to, modifier);
    }

    private void ApplyDrag(SystemCtx ctx)
    {
        var draggedEntity = ctx.Store.GetEntityByPid(DraggedPid);
        var draggedIntoEntity = ctx.Store.GetEntityByPid(DraggedIntoPid);

        if (!draggedEntity.Parent.IsNull)
            draggedEntity.Parent.RemoveChild(draggedEntity);
        draggedIntoEntity.AddChild(draggedEntity);

        DraggedIntoPid = -1;
        DraggedPid = -1;
        DragFinished = false;
    }
}


