/** Lets the browser save a file as if it was a normal download. */
export function saveFile(document: Document, content: Blob, name: string): void {
  const url = URL.createObjectURL(content);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  // Some browsers only start reading after the click is over.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
