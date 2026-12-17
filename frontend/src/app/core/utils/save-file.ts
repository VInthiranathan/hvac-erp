/**
 * Hands a file the app built to the browser's download, under `fileName`: a temporary link to the
 * blob, clicked and dropped. The blob's address is released once the click has handed it over.
 */
export function saveFile(blob: Blob, fileName: string, doc: Document = document): void {
  const url = URL.createObjectURL(blob);
  const link = doc.createElement('a');
  link.href = url;
  link.download = fileName;
  link.rel = 'noopener';
  link.style.display = 'none';
  doc.body.appendChild(link);
  try {
    link.click();
  } finally {
    link.remove();
    // Revoked on the next turn: some browsers start the download only after the click returns.
    setTimeout(() => URL.revokeObjectURL(url));
  }
}

/** A name safe on every file system: letters, digits, `-`, `_` and `.` kept; anything else becomes `-`. */
export function safeFileName(name: string): string {
  return name.replace(/[^\p{L}\p{N}._-]+/gu, '-').replace(/^-+|-+$/g, '') || 'file';
}
