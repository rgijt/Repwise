using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

public class ItemListTests : BunitContext
{
    private IRenderedComponent<ItemList<string>> Render(List<string> items, Action<ComponentParameterCollectionBuilder<ItemList<string>>>? configure = null) =>
        Render<ItemList<string>>(p =>
        {
            p.Add(x => x.Items, items)
             .Add(x => x.ListTestId, "list")
             .Add(x => x.RowTestId, "row")
             .Add(x => x.ChildContent, row => b => b.AddContent(0, $"{row.Position}:{row.Item}"));
            configure?.Invoke(p);
        });

    private static void Drag(IRenderedComponent<ItemList<string>> cut, int row, double dy)
    {
        cut.FindAll("[data-testid=row]")[row].QuerySelector("[data-testid=drag-handle]")!.PointerDown(new PointerEventArgs { ClientY = 100, PointerId = 1 });
        cut.Find("[data-testid=list]").PointerMove(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
        cut.Find("[data-testid=list]").PointerUp(new PointerEventArgs { ClientY = 100 + dy, PointerId = 1 });
    }

    [Fact]
    public void Neither_RendersNoHandleNoRemove()
    {
        var cut = Render(["a", "b"]);

        Assert.Equal(2, cut.FindAll("[data-testid=row]").Count);
        Assert.Empty(cut.FindAll("[data-testid=drag-handle]"));
        Assert.Empty(cut.FindAll("button"));
    }

    [Fact]
    public void Removable_ShowsRemove_RemovesThatIndex()
    {
        var items = new List<string> { "a", "b", "a" };
        var cut = Render(items, p => p.Add(x => x.Removable, true));

        cut.FindAll("[data-testid=remove-item]")[2].Click();

        Assert.Equal(["a", "b"], items);
        Assert.Equal(2, cut.FindAll("[data-testid=row]").Count);
    }

    [Fact]
    public void Removable_WithOnRemove_CallsItInsteadOfRemoving()
    {
        var items = new List<string> { "a", "b" };
        var removed = new List<int>();
        var cut = Render(items, p => p.Add(x => x.Removable, true).Add(x => x.OnRemove, EventCallback.Factory.Create<int>(this, removed.Add)));

        cut.FindAll("[data-testid=remove-item]")[1].Click();

        Assert.Equal([1], removed);
        Assert.Equal(["a", "b"], items);
    }

    [Fact]
    public void Reorderable_DragRow0DownOneRow_Reorders()
    {
        var items = new List<string> { "a", "b", "c" };
        var changed = 0;
        var cut = Render(items, p => p.Add(x => x.Reorderable, true).Add(x => x.OnChanged, EventCallback.Factory.Create(this, () => changed++)));

        Drag(cut, 0, 60);

        Assert.Equal(["b", "a", "c"], items);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void NotReorderable_NoHandle_PointerEventsDoNothing()
    {
        var items = new List<string> { "a", "b", "c" };
        var cut = Render(items);

        cut.Find("[data-testid=list]").PointerMove(new PointerEventArgs { ClientY = 160, PointerId = 1 });
        cut.Find("[data-testid=list]").PointerUp(new PointerEventArgs { ClientY = 160, PointerId = 1 });

        Assert.Empty(cut.FindAll("[data-testid=drag-handle]"));
        Assert.Equal(["a", "b", "c"], items);
    }

    [Fact]
    public void UsesGivenTestIds()
    {
        var cut = Render(["a"], p => p.Add(x => x.Removable, true).Add(x => x.RemoveTestId, "my-remove"));

        Assert.Single(cut.FindAll("ol[data-testid=list]"));
        Assert.Single(cut.FindAll("li[data-testid=row]"));
        Assert.Single(cut.FindAll("button[data-testid=my-remove]"));
    }

    [Fact]
    public void CanRemoveFalse_HidesRemoveOnThatRow()
    {
        var cut = Render(["a", "b"], p => p.Add(x => x.Removable, true).Add(x => x.CanRemove, s => s != "a"));

        Assert.Single(cut.FindAll("[data-testid=remove-item]"));
        Assert.Empty(cut.FindAll("[data-testid=row]")[0].QuerySelectorAll("button"));
    }

    [Fact]
    public void CanReorderFalse_RendersSpacerNotHandle()
    {
        var cut = Render(["a", "b"], p => p.Add(x => x.Reorderable, true).Add(x => x.CanReorder, s => s == "a"));

        Assert.NotNull(cut.FindAll("[data-testid=row]")[0].QuerySelector("[data-testid=drag-handle]"));
        var second = cut.FindAll("[data-testid=row]")[1];
        Assert.Null(second.QuerySelector("[data-testid=drag-handle]"));
        Assert.NotNull(second.QuerySelector("span.size-11"));
    }

    [Fact]
    public void OnMove_CalledInsteadOfReordering()
    {
        var items = new List<string> { "a", "b", "c" };
        ItemMove? move = null;
        var cut = Render(items, p => p.Add(x => x.Reorderable, true).Add(x => x.OnMove, EventCallback.Factory.Create<ItemMove>(this, m => move = m)));

        Drag(cut, 0, 60);

        Assert.Equal(["a", "b", "c"], items);
        Assert.Equal(new ItemMove(0, 1), move);
    }

    [Fact]
    public void Remove_DuringActiveDrag_CancelsDragAndKeepsOrder()
    {
        var items = new List<string> { "a", "b", "c" };
        var cut = Render(items, p => p.Add(x => x.Reorderable, true).Add(x => x.Removable, true));
        cut.FindAll("[data-testid=row]")[2].QuerySelector("[data-testid=drag-handle]")!.PointerDown(new PointerEventArgs { ClientY = 100, PointerId = 1 });

        cut.FindAll("[data-testid=remove-item]")[2].Click();

        Assert.Equal(["a", "b"], items);
        Assert.Equal(["1:a", "2:b"], cut.FindAll("[data-testid=row]").Select(r => r.TextContent.Trim().Replace("⠿", "").Replace("✕", "").Trim()).ToArray());
    }

    [Fact]
    public void RowClass_AppliedToRow()
    {
        var cut = Render(["a", "b"], p => p.Add(x => x.RowClass, s => s == "b" ? "bg-stone-800" : null));

        Assert.DoesNotContain("bg-stone-800", cut.FindAll("[data-testid=row]")[0].ClassName);
        Assert.Contains("bg-stone-800", cut.FindAll("[data-testid=row]")[1].ClassName);
    }

    [Fact]
    public void DuplicateItems_RenderAndDrag()
    {
        var items = new List<string> { "a", "a", "b" };
        var cut = Render(items, p => p.Add(x => x.Reorderable, true));

        Drag(cut, 2, -120);

        Assert.Equal(["b", "a", "a"], items);
    }

    [Fact]
    public void CanReorder_DragPastLastReorderableRow_ClampsThere()
    {
        var items = new List<string> { "a", "b", "c" };
        ItemMove? move = null;
        var cut = Render(items, p => p.Add(x => x.Reorderable, true).Add(x => x.CanReorder, s => s != "c")
            .Add(x => x.OnMove, EventCallback.Factory.Create<ItemMove>(this, m => move = m)));

        Drag(cut, 0, 400);

        Assert.Equal(new ItemMove(0, 1), move);
    }

    [Fact]
    public void NoLabel_AriaLabelFallsBackToItem()
    {
        var cut = Render(["a"], p => p.Add(x => x.Reorderable, true));

        Assert.Equal("Drag item to reorder", cut.Find("[data-testid=drag-handle]").GetAttribute("aria-label"));
    }
}
