import { useId, useState } from "react";
import type { Evidence } from "@/features/dueDiligence/dueDiligenceApi";
import { uploadCopy, type FileCall } from "@/features/dueDiligence/documentFiles";

/** The limit of the read, in whole megabytes of 1,048,576 bytes: "10 MB". */
function limitText(bytes: number) {
  return `${Math.round(bytes / 1048576)} MB`;
}

/**
 * adviser-portal-due-diligence "Upload": each chosen file in a request of its own, one after another. A file of
 * another type or above the limit is named and not sent. The name of the file on the person's disk is not shown.
 */
export function CopyUpload({
  customerId,
  documentId,
  upload,
  onStored,
}: {
  customerId: string;
  documentId: string;
  upload: Evidence["upload"];
  onStored: () => void;
}) {
  const id = useId();
  const [busy, setBusy] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const notAType = "is not a JPEG, a PNG or a PDF.";
  const tooLarge = `is larger than ${limitText(upload.maxFileBytes)}.`;

  function refused(answer: Exclude<FileCall<unknown>, { ok: true }>) {
    if (answer.status === 413) {
      return `The file ${tooLarge}`;
    }
    if (answer.status === 415) {
      return `The file ${notAType}`;
    }
    if (answer.errorKeys.some((key) => key.toLowerCase() === "content")) {
      return "The file is not what its type says.";
    }
    return answer.detail ?? "The file could not be stored.";
  }

  async function send(files: File[]) {
    setMessages([]);
    const name = (index: number) => (files.length === 1 ? "The file" : `File ${index + 1}`);
    const checked = files.map((file, index) => {
      if (!upload.contentTypes.includes(file.type)) {
        return `${name(index)} ${notAType}`;
      }
      if (file.size > upload.maxFileBytes) {
        return `${name(index)} ${tooLarge}`;
      }
      return null;
    });
    const refusals = checked.filter((message): message is string => message !== null);
    if (refusals.length > 0) {
      setMessages(refusals);
      return;
    }
    setBusy(true);
    let stored = 0;
    for (const [index, file] of files.entries()) {
      const answer = await uploadCopy(customerId, documentId, file);
      if (!answer.ok) {
        setMessages([`${files.length === 1 ? "The file" : `File ${index + 1}`} was not stored. ${refused(answer)}`]);
        break;
      }
      stored += 1;
    }
    setBusy(false);
    if (stored > 0) {
      onStored();
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <label htmlFor={id} className="text-sm font-medium">
        Add a copy
      </label>
      <input
        id={id}
        type="file"
        multiple
        accept={upload.contentTypes.join(",")}
        disabled={busy}
        className="text-sm"
        onChange={(event) => {
          const files = Array.from(event.target.files ?? []);
          event.target.value = "";
          if (files.length > 0) {
            void send(files);
          }
        }}
      />
      {busy ? <p className="text-sm text-muted-foreground">Uploading…</p> : null}
      {messages.map((message) => (
        <p key={message} className="text-sm text-destructive">
          {message}
        </p>
      ))}
    </div>
  );
}
