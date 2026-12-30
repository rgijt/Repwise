using Microsoft.JSInterop;

namespace Repwise.Web.Services;

/// <summary>
/// The 24-hour or 12-hour clock chosen in Settings, kept in localStorage.
/// A device preference, so not part of the backup.
/// </summary>
public sealed class ClockSetting(IJSRuntime js)
{
    private const string StorageKey = "repwise.clock";

    // Storage can be blocked by the browser; times then show on the 24-hour clock.
    public async Task<bool> IsTwelveHourAsync()
    {
        try { return await js.InvokeAsync<string?>("localStorage.getItem", StorageKey) == "12"; }
        catch (JSException) { return false; }
    }

    public async Task SetTwelveHourAsync(bool twelveHour)
    {
        try { await js.InvokeVoidAsync("localStorage.setItem", StorageKey, twelveHour ? "12" : "24"); }
        catch (JSException) { }
    }
}
