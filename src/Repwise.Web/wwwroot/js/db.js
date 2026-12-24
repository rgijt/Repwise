// IndexedDB access for Repwise. Every write resolves only after its transaction completes,
// so a logged set is durable when the C# call returns.
const DB_NAME = "repwise";
const DB_VERSION = 5; // 2: adds "plans", 3: adds "routines", 4: adds "families", 5: adds "profile"
const STORES = ["exercises", "workouts", "sets", "plans", "routines", "families", "profile"];

let dbPromise;

// A plain banner outside Blazor: it must work while the app is still waiting for the database.
function showNotice(id, text, withReload) {
    if (document.getElementById(id)) return;
    const el = document.createElement("div");
    el.id = id;
    el.setAttribute("role", "alert");
    el.style.cssText = "position:fixed;left:12px;right:12px;top:max(12px,env(safe-area-inset-top));z-index:110;" +
        "display:flex;gap:12px;align-items:center;padding:12px 14px;border-radius:16px;background:#292524;color:#f5f5f4;" +
        "font:500 15px system-ui,sans-serif;box-shadow:0 8px 24px rgba(0,0,0,.5)";
    el.innerHTML = `<span style="flex:1">${text}</span>` + (withReload
        ? '<button type="button" style="min-height:44px;padding:0 16px;border:0;border-radius:12px;background:#ff8a3d;color:#0c0a09;font-weight:700">Reload</button>'
        : "");
    el.querySelector("button")?.addEventListener("click", () => location.reload());
    document.body.appendChild(el);
}

function hideNotice(id) {
    document.getElementById(id)?.remove();
}

function openDb() {
    dbPromise ??= new Promise((resolve, reject) => {
        const req = indexedDB.open(DB_NAME, DB_VERSION);
        // An older Repwise tab or window still has the database open, so the upgrade waits for it.
        req.onblocked = () => showNotice("db-blocked", "Repwise is updating. Close other Repwise tabs or windows to continue.", false);
        req.onupgradeneeded = () => {
            const db = req.result;
            for (const name of STORES) {
                if (!db.objectStoreNames.contains(name)) db.createObjectStore(name, { keyPath: "id" });
            }
        };
        req.onsuccess = () => {
            const db = req.result;
            hideNotice("db-blocked");
            // A newer version opened in another tab: step aside so it can upgrade, and ask for a reload
            // (this tab's code is now out of date). Every logged set is already saved.
            db.onversionchange = () => {
                db.close();
                dbPromise = undefined;
                showNotice("db-replaced", "Repwise was updated in another tab. Reload to continue.", true);
            };
            resolve(db);
        };
        req.onerror = () => reject(req.error);
    });
    return dbPromise;
}

function done(tx) {
    return new Promise((resolve, reject) => {
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
        tx.onabort = () => reject(tx.error ?? new Error("IndexedDB transaction aborted"));
    });
}

export async function getAll(store) {
    const db = await openDb();
    return new Promise((resolve, reject) => {
        const req = db.transaction(store, "readonly").objectStore(store).getAll();
        req.onsuccess = () => resolve(req.result);
        req.onerror = () => reject(req.error);
    });
}

export async function put(store, obj) {
    const db = await openDb();
    const tx = db.transaction(store, "readwrite");
    tx.objectStore(store).put(obj);
    await done(tx);
}

export async function putMany(store, arr) {
    const db = await openDb();
    const tx = db.transaction(store, "readwrite");
    const os = tx.objectStore(store);
    for (const obj of arr) os.put(obj);
    await done(tx);
}

export async function clear(store) {
    const db = await openDb();
    const tx = db.transaction(store, "readwrite");
    tx.objectStore(store).clear();
    await done(tx);
}

// Replaces all stores in ONE transaction: if anything fails (or the app is killed),
// IndexedDB rolls back and the old data stays.
// A null list (the profile, for backups older than it) leaves that store untouched.
export async function replaceAll(exercises, workouts, sets, plans, routines, families, profile) {
    const db = await openDb();
    const tx = db.transaction(STORES, "readwrite");
    const data = { exercises, workouts, sets, plans, routines, families, profile };
    for (const name of STORES) {
        if (!data[name]) continue;
        const os = tx.objectStore(name);
        os.clear();
        for (const obj of data[name]) os.put(obj);
    }
    await done(tx);
}

export async function requestPersist() {
    try {
        return (await navigator.storage?.persist?.()) ?? false;
    } catch {
        return false;
    }
}

// Saves a backup file. Where the share sheet can take files (iPhone, Android) it is used,
// because <a download> often does nothing in an iOS Home Screen app. Elsewhere: normal download.
export async function downloadFile(fileName, text) {
    const file = new File([text], fileName, { type: "application/json" });
    if (navigator.canShare?.({ files: [file] })) {
        try {
            await navigator.share({ files: [file], title: fileName });
            return;
        } catch (e) {
            if (e?.name === "AbortError") return; // user closed the share sheet
        }
    }
    const url = URL.createObjectURL(file);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 60000);
}
