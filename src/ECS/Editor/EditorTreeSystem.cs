using Hexa.NET.ImGui;
using Monod.ECS.Systems;
using Monod.Graphics.ECS;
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
    public long DragInsertBeforePid = -1;
    public bool DragFinished;

    public string FilterEntityName = "";
    public string FilterComponentNames = "";
    public int FilterEntityId = -1;
    public long FilterEntityPid = -1;
    /// <summary>
    /// While filtering, unmatching entities without matching descendants are rendered darkened. When false, they are not rendered at all.
    /// </summary>
    public bool ShowUnmatchingEntities = true;
    /// <summary>
    /// While filtering, unmatching entities with matching descendants are rendered darkened. When false, they don't get a tree node: only their indentation is kept, children are rendered as if the node was open.
    /// </summary>
    public bool ShowUnmatchingParentsEntities = true;

    /// <summary>
    /// Whether any filter is active. While true, tree open states are stored in the "Filter" id space, keeping the real per node states untouched.
    /// </summary>
    public bool FilterActive;
    /// <summary>
    /// Pids of entities that have at least one descendant matching the active filters, updated every frame while filtering. Entities matching themselves are not included, those are checked directly through IsFilteredOut.
    /// </summary>
    public readonly HashSet<long> EntitiesWithMatchingDescendant = new(256);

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

        FilterActive = IsAnyFilterActive();
        if (FilterActive)
        {
            ComputeFilterAutoOpenPids(ctx);

            // While any filter is active, push an extra id before the tree so that open states are read from and written to a separate storage location. The real per node states are never touched and are restored automatically once the filters are removed or reset.
            ImGui.PushID("Filter"u8);
        }

        foreach (var entity in ctx.GetQuery(Queries.All).Entities)
        {
            if (!entity.Parent.IsNull) continue;
            DrawEntity(entity);
        }

        if (FilterActive) ImGui.PopID();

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
        bool filteredOut = IsFilteredOut(in entity);
        bool hasMatchingDescendant = FilterActive && EntitiesWithMatchingDescendant.Contains(entity.Pid);

        // Nothing to render: the entity doesn't match and nothing below it does either.
        if (filteredOut && !ShowUnmatchingEntities && !hasMatchingDescendant) return;

        // Unmatching entities that lead to matches are reduced to pure indentation: no tree node is drawn for them, children are rendered as if the node was open.
        if (filteredOut && !ShowUnmatchingEntities && !ShowUnmatchingParentsEntities && hasMatchingDescendant)
        {
            // The id keeps children of different ghosted siblings apart, so their open states don't clash.
            ImGui.PushID(entity.Id);
            ImGui.TreePush("Tree"u8);

            foreach (var child in entity.ChildEntities)
                DrawEntity(child);

            ImGui.TreePop();
            ImGui.PopID();
            return;
        }

        int rowIndex = VisibleRows.Count;
        // Darkened entities are still rendered and clickable, so they are tracked like any other row.
        VisibleRows.Add(entity.Pid);
        if (entity.Pid == AnchorPid) AnchorIndex = rowIndex;

        ImGui.PushID(entity.Id);
        var headerColor = PushEntityColors(ref entity, filteredOut);

        const ImGuiTreeNodeFlags noChildrenFlags = ImGuiTreeNodeFlags.SpanFullWidth | ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.Bullet | ImGuiTreeNodeFlags.Framed;
        const ImGuiTreeNodeFlags hasChildrenFlags = ImGuiTreeNodeFlags.Framed | ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanFullWidth;
        var treeNodeFlags = entity.ChildCount == 0 ? noChildrenFlags : hasChildrenFlags;
        treeNodeFlags |= ImGuiTreeNodeFlags.Selected;

        // While filtering, nodes that match or have a matching descendant are open by default.
        if (FilterActive && entity.ChildCount > 0 && (!filteredOut || hasMatchingDescendant))
            treeNodeFlags |= ImGuiTreeNodeFlags.DefaultOpen;

        bool open = ImGui.TreeNodeEx(entity.HasName ? entity.Name.value : "", treeNodeFlags);

        var store = entity.Store;
        if (!entity.Parent.IsNull && DraggedPid != entity.Pid)
            DrawEntityInsertBeforeDragTarget(entity, store);

        DrawEntityDragTarget(entity);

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

    private void DrawEntityDragTarget(Entity entity)
    {
        var store = entity.Store;

        bool isThisDropTargetValid = DraggedPid != -1 && !store.WouldCreateCycle(entity.Id, store.PidToId(DraggedPid));
        if (!isThisDropTargetValid) ImGui.PushStyleColor(ImGuiCol.DragDropTarget, InvalidDragDropOutlineColor);

        if (ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload<EntityPayloadData>(ImGuiDragDropFlags.AcceptBeforeDelivery);

            if (ImGui.IsValidPayload<EntityPayloadData>(payload))
            {
                DraggedIntoPid = entity.Pid;
                DragInsertBeforePid = -1;
                if (isThisDropTargetValid && payload.Delivery)
                    DragFinished = true;
            }

            ImGui.EndDragDropTarget();
        }

        if (!isThisDropTargetValid) ImGui.PopStyleColor();
    }

    private void DrawEntityInsertBeforeDragTarget(Entity entity, EntityStore store)
    {
        var rowMin = ImGui.GetItemRectMin();
        var rowMax = ImGui.GetItemRectMax();
        float gapHeight = ImGui.GetStyle().ItemSpacing.Y;
        var bb = new ImRect(new System.Numerics.Vector2(rowMin.X, rowMin.Y - gapHeight - 1), new System.Numerics.Vector2(rowMax.X, rowMin.Y + 1));

        bool isTargetValid = DraggedPid != -1 && DraggedPid != entity.Pid && !store.WouldCreateCycle(entity.Parent.Id, store.PidToId(DraggedPid));
        if (!isTargetValid) ImGui.PushStyleColor(ImGuiCol.DragDropTarget, InvalidDragDropOutlineColor);

        if (ImGuiP.BeginDragDropTargetCustom(bb, (uint)entity.Id))
        {
            var payload = ImGui.AcceptDragDropPayload<EntityPayloadData>(ImGuiDragDropFlags.AcceptBeforeDelivery | ImGuiDragDropFlags.AcceptNoDrawDefaultRect);

            if (ImGui.IsValidPayload<EntityPayloadData>(payload))
            {
                DraggedIntoPid = entity.Parent.Pid;
                DragInsertBeforePid = entity.Pid;
                if (isTargetValid && payload.Delivery)
                    DragFinished = true;
            }

            float y = rowMin.Y - (gapHeight * 0.5f);
            ImGui.GetWindowDrawList().AddLine(new System.Numerics.Vector2(rowMin.X, y), new System.Numerics.Vector2(rowMax.X, y), ImGui.GetStyleColor(ImGuiCol.DragDropTarget).PackedValue, gapHeight);

            ImGui.EndDragDropTarget();
        }

        if (!isTargetValid) ImGui.PopStyleColor();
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
                ImGui.TextColored(InvalidDragDropOutlineColor, "Can't attach a parent to its child!"u8);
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
        if ((IsEntityIdFilterActive() && entity.Id != FilterEntityId) ||
        (IsEntityPidFilterActive() && entity.Pid != FilterEntityPid) ||
        (IsEntityNameFilterActive() && (!entity.HasName || !entity.Name.value.Contains(FilterEntityName, FilterStringComparison))))
            return true;

        return false;
    }

    public bool IsAnyFilterActive() => IsEntityIdFilterActive() || IsEntityPidFilterActive() || IsEntityNameFilterActive() || IsComponentNamesFilterActive();

    private void ComputeFilterAutoOpenPids(SystemCtx ctx)
    {
        EntitiesWithMatchingDescendant.Clear();
        foreach (var entity in ctx.GetQuery(Queries.All).Entities)
        {
            if (IsFilteredOut(in entity)) continue;

            // Mark the whole ancestor chain, stopping at an already marked parent, since that implies that every higher ancestor is already marked as well.
            var parent = entity.Parent;
            while (!parent.IsNull && EntitiesWithMatchingDescendant.Add(parent.Pid))
                parent = parent.Parent;
        }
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

        // Anchor missing (probably deleted): do a normal click.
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

        if (!draggedEntity.Parent.IsNull)
            draggedEntity.Parent.RemoveChild(draggedEntity);

        if (DragInsertBeforePid != -1)
        {
            var insertBeforeEntity = ctx.Store.GetEntityByPid(DragInsertBeforePid);
            var parent = insertBeforeEntity.Parent;

            int insertIndex = 0;
            foreach (int childId in parent.ChildIds)
            {
                if (childId == insertBeforeEntity.Id) break;
                insertIndex++;
            }

            parent.InsertChild(insertIndex, draggedEntity);
        }
        else
        {
            var draggedIntoEntity = ctx.Store.GetEntityByPid(DraggedIntoPid);
            draggedIntoEntity.AddChild(draggedEntity);
        }

        DraggedIntoPid = -1;
        DragInsertBeforePid = -1;
        DraggedPid = -1;
        DragFinished = false;
    }
}