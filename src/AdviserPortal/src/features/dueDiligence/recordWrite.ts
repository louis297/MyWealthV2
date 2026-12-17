import type {
  Address,
  AddressBody,
  DueDiligenceRecord,
  Entity,
  EntityBody,
  Party,
  PartyBody,
  Person,
  PersonBody,
  SaveRecordBody,
} from "@/features/dueDiligence/dueDiligenceApi";

/** A record holds at most 30 parties, the Customer party among them (due-diligence-entities R10). */
export const maxParties = 30;

/** An address as the write takes it: its lines and the code of its country, without the name the read adds. */
export function addressBody(address: Address | null): AddressBody | null {
  return address ? { lines: address.lines, country: address.country } : null;
}

export function personBody(person: Person): PersonBody {
  return {
    firstName: person.firstName,
    middleNames: person.middleNames,
    familyName: person.familyName,
    dateOfBirth: person.dateOfBirth,
    address: addressBody(person.address),
  };
}

/** The particulars of an entity; the classes and the objects only when the read has them, on the Customer of a trust. */
export function entityBody(entity: Entity): EntityBody {
  return {
    legalName: entity.legalName,
    legalForm: entity.legalForm,
    country: entity.country,
    registrationNumber: entity.registrationNumber,
    formedOn: entity.formedOn,
    address: addressBody(entity.address),
    structure: entity.structure,
    ...("beneficiaryClasses" in entity ? { beneficiaryClasses: entity.beneficiaryClasses ?? null } : {}),
    ...("charitableObjects" in entity ? { charitableObjects: entity.charitableObjects ?? null } : {}),
  };
}

/** One entry of the write from a party of the read: its id, its role, its particulars and, for a related party, its standing. */
export function partyBody(party: Party): PartyBody {
  return {
    id: party.id,
    role: party.role,
    ...(party.person ? { person: personBody(party.person) } : {}),
    ...(party.entity ? { entity: entityBody(party.entity) } : {}),
    ...(party.role === "Related"
      ? {
          positions: party.positions ?? [],
          beneficialOwner: party.beneficialOwner ?? null,
          actsOnBehalf: party.actsOnBehalf ?? false,
          authority: party.authority ?? null,
          holdsLogin: party.holdsLogin ?? false,
          note: party.note ?? null,
        }
      : {}),
  };
}

/**
 * adviser-portal-due-diligence-entities "One write": the body of `PUT …/due-diligence` built from the staff read, with
 * every party as it was read and nothing that only a read has (`kind`, `countryName`, `underDueDiligence`,
 * `unverified`, `missing`). The server replaces everything, so a page changes its own part of this body and nothing
 * else (due-diligence-entities R40).
 */
export function bodyFromRead(record: DueDiligenceRecord): SaveRecordBody {
  return {
    holderKind: record.holderKind ?? "Individual",
    parties: record.parties.map(partyBody),
    relationship: {
      purpose: record.relationship.purpose,
      sourceOfFunds: record.relationship.sourceOfFunds,
      expectedDeposits: record.relationship.expectedDeposits,
      expectedActivity: record.relationship.expectedActivity,
      sourceOfWealth: record.relationship.sourceOfWealth,
    },
    enhanced: record.enhanced
      ? {
          circumstances: record.enhanced.circumstances,
          reason: record.enhanced.reason,
          examines: record.enhanced.examines,
          ...("riskMitigated" in record.enhanced ? { riskMitigated: record.enhanced.riskMitigated ?? null } : {}),
        }
      : null,
    rowVersion: record.rowVersion,
  };
}

/**
 * The body with `entry` in the place of the related entry of the same id, or added last when it has no id. When `entry`
 * holds the login, the party that held it is sent with `holdsLogin` `false`: the server takes one holder (R19).
 */
export function withRelated(body: SaveRecordBody, entry: PartyBody): SaveRecordBody {
  const others = body.parties.map((party) =>
    entry.holdsLogin && party.id !== entry.id && party.holdsLogin ? { ...party, holdsLogin: false } : party,
  );
  const parties =
    entry.id && others.some((party) => party.id === entry.id)
      ? others.map((party) => (party.id === entry.id ? entry : party))
      : [...others, entry];
  return { ...body, parties };
}

/** The body without the entry of `partyId`: that party leaves the submission (R9). */
export function withoutParty(body: SaveRecordBody, partyId: string): SaveRecordBody {
  return { ...body, parties: body.parties.filter((party) => party.id !== partyId) };
}
