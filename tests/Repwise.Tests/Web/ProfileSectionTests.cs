using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Repwise.Web.Components;
using Repwise.Web.Pages;

namespace Repwise.Tests.Web;

public class ProfileSectionTests : AppTestContext
{
    private const string Jpeg = "data:image/jpeg;base64,AAAA";

    private BunitJSModuleInterop ImageModule() => JSInterop.SetupModule("./js/image.js");

    private static void Choose(IRenderedComponent<ProfileSection> cut) =>
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("x", "photo.jpg"));

    private static string Value(IRenderedComponent<ProfileSection> cut, string field) =>
        cut.Find($"[data-testid=profile-{field}]").GetAttribute("value") ?? string.Empty;

    private static void Type(IRenderedComponent<ProfileSection> cut, string field, string value) =>
        cut.Find($"[data-testid=profile-{field}]").Input(value);

    [Fact]
    public void Empty_ShowsPlaceholderFirst_AndAcceptsImages()
    {
        var cut = Render<ProfileSection>();

        Assert.NotNull(cut.Find("h2 + div [data-testid=picture-placeholder]"));
        Assert.Equal("image/*", cut.Find("[data-testid=picture-file]").GetAttribute("accept"));
        Assert.Empty(cut.FindAll("[data-testid=picture-remove]"));
    }

    [Fact]
    public void SavedDetails_ShowAgain()
    {
        var cut = Render<ProfileSection>();
        Type(cut, "username", "Sam");
        Type(cut, "height", "182");
        Type(cut, "email", "sam@example.com");
        Type(cut, "birth", "1990-05-14");
        cut.Find("[data-testid=profile-save]").Click();
        cut.WaitForElement("[data-testid=profile-saved]");

        var again = Render<ProfileSection>();

        Assert.Equal(["Sam", "182", "sam@example.com", "1990-05-14"],
            new[] { "username", "height", "email", "birth" }.Select(f => Value(again, f)));
    }

    [Fact]
    public void SaveEmpty_ShowsNoError()
    {
        var cut = Render<ProfileSection>();

        cut.Find("[data-testid=profile-save]").Click();

        cut.WaitForElement("[data-testid=profile-saved]");
        Assert.Empty(cut.FindAll("[data-testid=profile-error]"));
    }

    [Fact]
    public async Task Invalid_ShowsErrors_AndSavesNothing()
    {
        var cut = Render<ProfileSection>();
        Type(cut, "height", "49");
        Type(cut, "email", "sam@");
        Type(cut, "birth", "2026-12-19");

        cut.Find("[data-testid=profile-save]").Click();

        var text = cut.WaitForElement("[data-testid=profile-error]").TextContent;
        Assert.Contains("Height", text);
        Assert.Contains("Email", text);
        Assert.Contains("Date of birth", text);
        Assert.Null(await Profiles.GetAsync());
    }

    [Fact]
    public async Task ChoosingPhoto_SavesAndShowsIt_KeepingTypedText()
    {
        ImageModule().Setup<string?>("toSquareJpeg", _ => true).SetResult(Jpeg);
        var cut = Render<ProfileSection>();
        Type(cut, "username", "Not saved yet");

        Choose(cut);

        Assert.Equal(Jpeg, cut.WaitForElement("[data-testid=picture]").GetAttribute("src"));
        Assert.Equal("Not saved yet", Value(cut, "username"));
        var saved = (await Profiles.GetAsync())!;
        Assert.Equal(Jpeg, saved.PictureDataUrl);
        Assert.Null(saved.Username);
    }

    [Fact]
    public async Task ChoosingAnotherPhoto_ReplacesPicture()
    {
        await Profiles.SavePictureAsync("data:image/jpeg;base64,OLD");
        ImageModule().Setup<string?>("toSquareJpeg", _ => true).SetResult(Jpeg);
        var cut = Render<ProfileSection>();

        Choose(cut);

        cut.WaitForAssertion(() => Assert.Equal(Jpeg, cut.Find("[data-testid=picture]").GetAttribute("src")));
        Assert.Equal(Jpeg, (await Profiles.GetAsync())!.PictureDataUrl);
    }

    [Fact]
    public async Task RemovePicture_ShowsPlaceholder()
    {
        await Profiles.SavePictureAsync(Jpeg);
        var cut = Render<ProfileSection>();

        cut.Find("[data-testid=picture-remove]").Click();

        cut.WaitForElement("[data-testid=picture-placeholder]");
        Assert.Null((await Profiles.GetAsync())!.PictureDataUrl);
    }

    [Fact]
    public async Task UnreadableFile_ShowsError_AndKeepsPicture()
    {
        await Profiles.SavePictureAsync(Jpeg);
        ImageModule().Setup<string?>("toSquareJpeg", _ => true).SetException(new JSException("not an image"));
        var cut = Render<ProfileSection>();

        Choose(cut);

        cut.WaitForElement("[data-testid=picture-error]");
        Assert.Equal(Jpeg, cut.Find("[data-testid=picture]").GetAttribute("src"));
        Assert.Equal(Jpeg, (await Profiles.GetAsync())!.PictureDataUrl);
    }

    [Fact]
    public async Task RestoringBackup_RefreshesTheProfileOnScreen()
    {
        await Profiles.SaveDetailsAsync("Exported", "", "", "");
        var json = await new Repwise.Core.Backup.BackupService(Store, Time).ExportAsync();
        await Profiles.SaveDetailsAsync("Changed", "", "", "");
        var cut = Render<Settings>();

        cut.FindComponents<InputFile>()
            .Single(f => f.Find("input").GetAttribute("data-testid") == "import-file")
            .UploadFiles(InputFileContent.CreateFromText(json, "backup.json"));
        cut.WaitForElement("[data-testid=import-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Exported", cut.Find("[data-testid=profile-username]").GetAttribute("value")));
    }
}
