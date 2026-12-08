using System;
using System.Collections.Generic;

namespace DerelictDimension.ECS.Editor.HistoryModule;

public static class History
{
    public static int MaxUndoSize = 300;

    private static HistoryBuffer<HistoryCommand> UndoBuffer = new(MaxUndoSize);
    private static Stack<HistoryCommand> RedoStack = new();

    /// <summary>
    /// Try to undo the last recorded command.
    /// </summary>
    public static void Undo()
    {
        if (UndoBuffer.Count == 0) return;
        var command = UndoBuffer.Pop();
        RedoStack.Push(command);
        command.Undo();
    }

    /// <summary>
    /// Try to redo the last undone command.
    /// </summary>
    public static void Redo()
    {
        if (RedoStack.Count == 0) return;
        var command = RedoStack.Pop();
        command.Do();
        UndoBuffer.Push(command);
    }

    /// <summary>
    /// Execute the command store it in the undo buffer.
    /// </summary>
    public static void Execute(HistoryCommand command)
    {
        ClearRedo();
        command.Do();
        UndoBuffer.Push(command);
    }

    /// <summary>
    /// Store the command in the undo buffer without executing it.
    /// </summary>
    public static void Record(HistoryCommand command)
    {
        ClearRedo();
        UndoBuffer.Push(command);
    }

    private static void ClearRedo()
    {
        while (RedoStack.Count > 0)
        {
            var redoCommand = RedoStack.Pop();
            (redoCommand as IDisposable)?.Dispose();
        }
    }
}