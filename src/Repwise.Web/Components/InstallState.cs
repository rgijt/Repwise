namespace Repwise.Web.Components;

/// <summary>From wwwroot/js/pwa.js: whether the app runs installed, the platform, and if the hint was dismissed.</summary>
public sealed record InstallState(bool Standalone, string Platform, bool Dismissed);
