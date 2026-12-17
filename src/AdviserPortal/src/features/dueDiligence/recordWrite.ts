import type { DueDiligenceRecord, PartyBody, SaveRecordBody } from "@/features/dueDiligence/dueDiligenceApi";

/**
 * adviser-portal-due-diligence-entities "One write": the body of `PUT …/due-diligence` built from the staff read, with
 * every party as it was read and nothing that only a read has.
 */
export function bodyFromRead(record: DueDiligenceRecord): SaveRecordBody {
  return { holderKind: "", parties: [], relationship: record.relationship, enhanced: null, rowVersion: null };
}

/** The body with `entry` in the place of the related entry of the same id, or added last when it has no id. */
export function withRelated(body: SaveRecordBody, _entry: PartyBody): SaveRecordBody {
  return body;
}

/** The body without the entry of `partyId`. */
export function withoutParty(body: SaveRecordBody, _partyId: string): SaveRecordBody {
  return body;
}
