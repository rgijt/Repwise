// Turns a chosen photo into the small square profile picture, all on the device.
const MAX_SIZE = 512;

function load(url) {
    return new Promise((resolve, reject) => {
        const img = new Image();
        img.onload = () => resolve(img);
        img.onerror = () => reject(new Error("The file is not a readable image."));
        img.src = url;
    });
}

// Centred square crop, at most 512 x 512 and never enlarged, as a JPEG data URL.
// Returns null when no file is chosen. An <img> already applies the photo's EXIF orientation.
export async function toSquareJpeg(input) {
    const file = input.files?.[0];
    if (!file) return null;
    const url = URL.createObjectURL(file);
    try {
        const img = await load(url);
        const side = Math.min(img.naturalWidth, img.naturalHeight);
        if (!side) throw new Error("The image has no size.");
        const size = Math.min(MAX_SIZE, side);
        const canvas = document.createElement("canvas");
        canvas.width = canvas.height = size;
        const ctx = canvas.getContext("2d");
        ctx.fillStyle = "#fff"; // JPEG has no transparency
        ctx.fillRect(0, 0, size, size);
        ctx.imageSmoothingQuality = "high";
        ctx.drawImage(img, (img.naturalWidth - side) / 2, (img.naturalHeight - side) / 2, side, side, 0, 0, size, size);
        return canvas.toDataURL("image/jpeg", 0.85);
    } finally {
        URL.revokeObjectURL(url);
        input.value = ""; // so choosing the same photo again counts as a change
    }
}
