// IndexedDB access for Repwise. Every write resolves only after its transaction completes,
// so a logged set is durable when the C# call returns.
const DB_NAME = "repwise";
const DB_VERSION = 1;
const STORES = ["exercises", "workouts", "sets"];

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
        req.onsuccess = () => resolve(req.result);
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

export async function requestPersist() {
    try {
        return (await navigator.storage?.persist?.()) ?? false;
    } catch {
        return false;
    }
}

export function downloadFile(fileName, text) {
    const url = URL.createObjectURL(new Blob([text], { type: "application/json" }));
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
}
