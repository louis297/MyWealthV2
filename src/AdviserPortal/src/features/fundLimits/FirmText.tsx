/** A text of the firm as it was written, which breaks between words and keeps its lines. */
export function FirmText({ children }: { children: string }) {
  return <span className="[word-break:normal] break-words whitespace-pre-line">{children}</span>;
}
