using System.Globalization;
using Repwise.Core.Logging;

namespace Repwise.Web.Components;

/// <summary>
/// Drag-to-reorder for a list of fixed-height rows, the same way as the workout's exercise panel:
/// press a row's handle, move, and release. The row moves one place per row height and follows the finger
/// in between; nothing changes until release, and a cancelled drag leaves the order as it was.
/// Rows are tracked by position, so lists may hold the same item more than once.
/// </summary>
public sealed class DragReorder(double rowHeightPx = DragReorder.RowHeightPx)
{
    /// <summary>The height of an <c>h-14</c> row.</summary>
    public const double RowHeightPx = 56;

    private int _start;
    private double _startY;
    private double _dy;

    public bool IsDragging { get; private set; }
    /// <summary>Where the dragged row would land if released now.</summary>
    public int Target { get; private set; }

    public void Start(int index, double clientY)
    {
        IsDragging = true;
        _start = Target = index;
        _startY = clientY;
        _dy = 0;
    }

    public void Move(double clientY, int count)
    {
        if (!IsDragging) return;
        _dy = clientY - _startY;
        Target = WorkoutFocus.DragTarget(_start, count, _dy, rowHeightPx);
    }

    /// <summary>Ends the drag without touching any list. The move it made, or null when nothing moved.</summary>
    public (int From, int To)? Finish()
    {
        if (!IsDragging) return null;
        IsDragging = false;
        return Target == _start ? null : (_start, Target);
    }

    /// <summary>Ends the drag and applies it to <paramref name="items"/>. True when the order changed.</summary>
    public bool End<T>(IList<T> items)
    {
        if (Finish() is not { } move) return false;
        var (from, to) = move;
        var dragged = items[from];
        items.RemoveAt(from);
        items.Insert(to, dragged);
        return true;
    }

    public void Cancel() => IsDragging = false;

    /// <summary>
    /// The rows to show, each with its index in <paramref name="items"/>; while dragging,
    /// the dragged row sits at the place it would land.
    /// </summary>
    public IReadOnlyList<(int Index, T Item)> Rows<T>(IEnumerable<T> items)
    {
        var rows = items.Select((item, i) => (i, item)).ToList();
        if (!IsDragging || _start >= rows.Count || Target >= rows.Count) return rows;
        var dragged = rows[_start];
        rows.RemoveAt(_start);
        rows.Insert(Target, dragged);
        return rows;
    }

    public bool IsDragged(int index) => IsDragging && index == _start;

    /// <summary>Keeps the dragged row under the finger between whole-row steps.</summary>
    public string? OffsetStyle(int index) => IsDragged(index)
        ? string.Create(CultureInfo.InvariantCulture, $"transform: translateY({_dy - (Target - _start) * rowHeightPx}px)")
        : null;
}
