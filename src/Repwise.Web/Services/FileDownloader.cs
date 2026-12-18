using Microsoft.JSInterop;

namespace Repwise.Web.Services;

/// <summary>Saves text as a downloaded file in the browser.</summary>
public sealed class FileDownloader(IJSRuntime js)
{
    public async Task DownloadAsync(string fileName, string text)
    {
        await using var module = await js.InvokeAsync<IJSObjectReference>("import", "./js/db.js");
        await module.InvokeVoidAsync("downloadFile", fileName, text);
    }
}
