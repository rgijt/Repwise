// Install-state helpers for the "Add to Home Screen" hint.
const DISMISSED_KEY = "repwise.installHintDismissed";

export function installState() {
    const standalone = window.matchMedia?.("(display-mode: standalone)").matches || navigator.standalone === true;
    const ua = navigator.userAgent || "";
    const ios = /iPhone|iPad|iPod/.test(ua) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
    const platform = ios ? "ios" : /Android/.test(ua) ? "android" : "other";
    let dismissed = false;
    try { dismissed = localStorage.getItem(DISMISSED_KEY) === "1"; } catch { }
    return { standalone, platform, dismissed };
}

export function dismissInstallHint() {
    try { localStorage.setItem(DISMISSED_KEY, "1"); } catch { }
}
