// Registers the service worker and shows a "new version" banner when an update is ready.
// Tapping Reload tells the waiting worker to take over, then reloads once it controls the page.
(function () {
    if (!("serviceWorker" in navigator)) return;

    let reloading = false;
    navigator.serviceWorker.addEventListener("controllerchange", () => {
        if (reloading) return;
        reloading = true;
        location.reload();
    });

    function showBanner(worker) {
        if (document.getElementById("update-banner")) return;
        const banner = document.createElement("div");
        banner.id = "update-banner";
        banner.setAttribute("role", "status");
        banner.style.cssText = "position:fixed;left:12px;right:12px;top:max(12px,env(safe-area-inset-top));z-index:100;" +
            "display:flex;gap:12px;align-items:center;padding:12px 14px;border-radius:16px;background:#1f2937;color:#f5f5f5;" +
            "font:500 15px system-ui,sans-serif;box-shadow:0 8px 24px rgba(0,0,0,.5)";
        banner.innerHTML = '<span style="flex:1">New version of Repwise available</span>' +
            '<button type="button" style="min-height:44px;padding:0 16px;border:0;border-radius:12px;background:#a3e635;color:#0a0a0a;font-weight:700">Reload</button>';
        banner.querySelector("button").addEventListener("click", () => worker.postMessage("SKIP_WAITING"));
        document.body.appendChild(banner);
    }

    navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" }).then(reg => {
        if (reg.waiting && navigator.serviceWorker.controller) showBanner(reg.waiting);
        reg.addEventListener("updatefound", () => {
            const worker = reg.installing;
            worker?.addEventListener("statechange", () => {
                if (worker.state === "installed" && navigator.serviceWorker.controller) showBanner(worker);
            });
        });
    });
})();
