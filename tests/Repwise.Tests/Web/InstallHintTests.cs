using Bunit;
using Repwise.Web.Components;

namespace Repwise.Tests.Web;

public class InstallHintTests : BunitContext
{
    private BunitJSModuleInterop SetupPwa(bool standalone, string platform, bool dismissed)
    {
        var module = JSInterop.SetupModule("./js/pwa.js");
        module.Setup<InstallState>("installState").SetResult(new InstallState(standalone, platform, dismissed));
        module.SetupVoid("dismissInstallHint").SetVoidResult();
        return module;
    }

    [Fact]
    public void Ios_NotInstalled_ShowsAddToHomeScreen()
    {
        SetupPwa(standalone: false, platform: "ios", dismissed: false);
        var cut = Render<InstallHint>();
        Assert.Contains("Add to Home Screen", cut.Find("[data-testid=install-hint]").TextContent);
    }

    [Fact]
    public void Android_NotInstalled_ShowsInstallApp()
    {
        SetupPwa(standalone: false, platform: "android", dismissed: false);
        var cut = Render<InstallHint>();
        Assert.Contains("Install app", cut.Find("[data-testid=install-hint]").TextContent);
    }

    [Fact]
    public void Installed_ShowsNothing()
    {
        SetupPwa(standalone: true, platform: "ios", dismissed: false);
        var cut = Render<InstallHint>();
        Assert.Empty(cut.FindAll("[data-testid=install-hint]"));
    }

    [Fact]
    public void Dismiss_HidesAndRemembers()
    {
        var module = SetupPwa(standalone: false, platform: "ios", dismissed: false);
        var cut = Render<InstallHint>();

        cut.Find("[data-testid=install-hint-dismiss]").Click();

        Assert.Empty(cut.FindAll("[data-testid=install-hint]"));
        module.VerifyInvoke("dismissInstallHint");
    }

    [Fact]
    public void PreviouslyDismissed_ShowsNothing()
    {
        SetupPwa(standalone: false, platform: "android", dismissed: true);
        var cut = Render<InstallHint>();
        Assert.Empty(cut.FindAll("[data-testid=install-hint]"));
    }
}
