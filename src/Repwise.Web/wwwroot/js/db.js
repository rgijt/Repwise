// IndexedDB access for Repwise. Every write resolves only after its transaction completes,
// so a logged set is durable when the C# call returns.
const DB_NAME = "repwise";
const DB_VERSION = 2; // 2: adds "plans"
const STORES = ["exercises", "workouts", "sets", "plans"];

let dbPromise;

function openDb() {
    dbPromise ??= new Promise((resolve, reject) => {
        const req = indexedDB.open(DB_NAME, DB_VERSION);
        req.onupgradeneeded = () => {
            const db = req.result;
            for (const name of STORES) {
                if (!db.objectStoreNames.contains(name)) db.createObjectStore(name, { keyPath: "id" });
            }
        };
        req.onsuccess = () => {
            const db = req.result;
            // A newer version opened in another tab: let it upgrade instead of blocking it.
            db.onversionchange = () => db.close();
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
export async function replaceAll(exercises, workouts, sets, plans) {
    const db = await openDb();
    const tx = db.transaction(STORES, "readwrite");
    const data = { exercises, workouts, sets, plans };
    for (const name of STORES) {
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
