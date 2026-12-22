import type { AdviceRecordRef } from "@/features/advice/adviceRecordsApi";

/** "<title> of <day>": how a given record is named wherever it is chosen or linked. */
export function recordName(record: Pick<AdviceRecordRef, "title" | "givenOn">) {
  return record.givenOn ? `${record.title} of ${record.givenOn}` : record.title;
}
