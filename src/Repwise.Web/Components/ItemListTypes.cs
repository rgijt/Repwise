namespace Repwise.Web.Components;

/// <summary>A finished drag: the row at <paramref name="From"/> now belongs at <paramref name="To"/>.</summary>
public sealed record ItemMove(int From, int To);

/// <summary>One row of an <see cref="ItemList{TItem}"/>; <paramref name="Position"/> is the 1-based place shown, which follows a drag.</summary>
public sealed record ItemListRow<TItem>(TItem Item, int Index, int Position);
