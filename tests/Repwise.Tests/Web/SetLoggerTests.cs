using Bunit;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

public class SetLoggerTests : BunitContext
{
    private readonly List<LoggedValues> _logged = [];

    private IRenderedComponent<SetLogger> RenderLogger(int initialReps = 8) =>
        Render<SetLogger>(p => p
            .Add(x => x.InitialWeightKg, 80m)
            .Add(x => x.InitialReps, initialReps)
            .Add(x => x.OnSubmit, v => _logged.Add(v)));

    [Fact]
    public void RepsInput_IsANumberField_WithNumericKeypad()
    {
        var input = RenderLogger().Find("[data-testid=reps-input]");

        Assert.Equal("number", input.GetAttribute("type"));
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    public void Reps_EmptyOrZero_ShowsError_AndLogsNothing(string reps)
    {
        var cut = RenderLogger();

        cut.Find("[data-testid=reps-input]").Input(reps);
        cut.Find("[data-testid=log-set]").Click();

        Assert.Equal("Enter at least 1 rep.", cut.Find("[data-testid=input-error]").TextContent.Trim());
        Assert.Empty(_logged);
    }

    [Fact]
    public void Reps_Above200_IsLogged()
    {
        var cut = RenderLogger();

        cut.Find("[data-testid=reps-input]").Input("250");
        cut.Find("[data-testid=log-set]").Click();

        Assert.Equal(250, Assert.Single(_logged).Reps);
    }

    [Fact]
    public void RepsPlus_GoesAbove200()
    {
        var cut = RenderLogger(initialReps: 200);

        cut.Find("[data-testid=reps-plus]").Click();

        Assert.Equal("201", cut.Find("[data-testid=reps-input]").GetAttribute("value"));
    }

    [Fact]
    public void RepsMinus_StopsAt1()
    {
        var cut = RenderLogger(initialReps: 1);

        cut.Find("[data-testid=reps-minus]").Click();

        Assert.Equal("1", cut.Find("[data-testid=reps-input]").GetAttribute("value"));
    }

    [Fact]
    public void RepsMinus_OnEmptyField_StartsFromInitialReps()
    {
        var cut = RenderLogger(initialReps: 8);

        cut.Find("[data-testid=reps-input]").Input("");
        cut.Find("[data-testid=reps-minus]").Click();

        Assert.Equal("7", cut.Find("[data-testid=reps-input]").GetAttribute("value"));
    }

    [Fact]
    public void DeleteSet_DoubleTap_DeletesOnce()
    {
        var deletes = 0;
        var saving = new TaskCompletionSource();
        var cut = Render<SetLogger>(p => p
            .Add(x => x.IsEdit, true)
            .Add(x => x.OnDelete, async () => { deletes++; await saving.Task; }));

        cut.Find("[data-testid=delete-set]").Click();
        cut.Find("[data-testid=delete-set]").Click();
        saving.SetResult();

        Assert.Equal(1, deletes);
    }
}
