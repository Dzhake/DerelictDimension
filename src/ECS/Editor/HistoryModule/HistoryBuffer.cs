using Monod.Utils.Exceptions;
using System;

namespace DerelictDimension.ECS.Editor.HistoryModule;

/// <summary>
/// A ring buffer for storing undo/redo commands.
/// </summary>
/// <typeparam name="T">Type of the commands to store.</typeparam>
public sealed class HistoryBuffer<T>
{
    private readonly T[] Items;
    private int Start;
    private int count;

    public int Count => count;

    public HistoryBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Items = new T[capacity];
    }

    /// <summary>
    /// Add an <paramref name="item"/> to the end of the collection.
    /// </summary>
    public void Push(T item)
    {
        if (Count == Items.Length)
        {
            var evicted = Items[Start];
            (evicted as IDisposable)?.Dispose();
            Items[Start] = default!;

            Start = (Start + 1) % Items.Length;

            count--;
        }

        int index = (Start + Count) % Items.Length;
        Items[index] = item;
        count++;
    }

    /// <summary>
    /// Remove last element in the buffer.
    /// </summary>
    /// <returns>Removed element.</returns>
    public T Pop()
    {
        if (Count == 0)
            Guard.InvalidOperationException("Stack is empty.");

        int index = (Start + Count - 1) % Items.Length;

        var item = Items[index];
        Items[index] = default!;
        count--;

        return item;
    }

    public void Clear()
    {
        while (Count > 0)
        {
            var item = Pop();
            (item as IDisposable)?.Dispose();
        }

        Start = 0;
    }
}