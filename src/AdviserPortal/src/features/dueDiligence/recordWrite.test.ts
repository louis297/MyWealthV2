import { describe, expect, it } from "vitest";
import { bodyFromRead, withoutParty, withRelated } from "@/features/dueDiligence/recordWrite";
import {
  companyPartyId,
  companyRecord,
  jamieId,
  karori,
  leeId,
  partyId,
  record,
  relationship,
  robinId,
  trustEnhanced,
  trusteeCompanyId,
  trustPartyId,
  trustRecord,
  trustRelationship,
  trustStructure,
} from "@/test/dueDiligence";

const karoriBody = { lines: karori.lines, country: "NZ" };

/** The trust of due-diligence-entities §8.1 as the write takes it: every field of the read but those only a read has. */
const trustBody = {
  holderKind: "Trust",
  parties: [
    {
      id: trustPartyId,
      role: "Customer",
      entity: {
        legalName: "Harper Family Trust",
        legalForm: "Discretionary family trust",
        country: "NZ",
        registrationNumber: null,
        formedOn: "2015-06-02",
        address: karoriBody,
        structure: trustStructure,
        beneficiaryClasses: "The children and grandchildren of Robin and Jamie Harper.",
        charitableObjects: null,
      },
    },
    {
      id: robinId,
      role: "Related",
      person: { firstName: "Robin", middleNames: null, familyName: "Harper", dateOfBirth: "1971-09-04", address: karoriBody },
      positions: ["Trustee", "Settlor"],
      beneficialOwner: ["Control"],
      actsOnBehalf: true,
      authority: "Trustee under the deed. Gives instructions for the trust with one other trustee.",
      holdsLogin: true,
      note: null,
    },
    {
      id: jamieId,
      role: "Related",
      person: { firstName: "Jamie", middleNames: null, familyName: "Harper", dateOfBirth: "1973-01-20", address: karoriBody },
      positions: ["Trustee", "Settlor"],
      beneficialOwner: ["Control"],
      actsOnBehalf: false,
      authority: null,
      holdsLogin: false,
      note: null,
    },
    {
      id: trusteeCompanyId,
      role: "Related",
      entity: {
        legalName: "Example Trustees (2015) Limited",
        legalForm: null,
        country: null,
        registrationNumber: null,
        formedOn: null,
        address: null,
        structure: null,
      },
      positions: ["Trustee"],
      beneficialOwner: null,
      actsOnBehalf: false,
      authority: null,
      holdsLogin: false,
      note: "Independent trustee, a company of the trust's lawyers. Acts on the direction of the other two.",
    },
  ],
  relationship: trustRelationship,
  enhanced: trustEnhanced,
  rowVersion: "AAAAAAAAB9E=",
};

describe("the body built from the read (adviser-portal-due-diligence-entities One write, EN2)", () => {
  it("is the body of today for an individual with no related party", () => {
    expect(bodyFromRead(record())).toEqual({
      holderKind: "Individual",
      parties: [
        {
          id: partyId,
          role: "Customer",
          person: {
            firstName: "Jordan",
            middleNames: "Mere",
            familyName: "Lee",
            dateOfBirth: "1984-03-17",
            address: { lines: ["12 Kelburn Parade", "Kelburn", "Wellington 6012"], country: "NZ" },
          },
        },
      ],
      relationship,
      enhanced: null,
      rowVersion: "AAAAAAAAB9E=",
    });
  });

  it("is the read of a trust with four parties, field for field, without kind, countryName, underDueDiligence, unverified and missing", () => {
    const read = trustRecord();
    // Fields a read may carry beside those of the spec are left out too.
    read.parties = read.parties.map((party) => ({ ...party, linkOpen: false, reliedOn: false }));

    expect(bodyFromRead(read)).toEqual(trustBody);
  });

  it("sends the entity of a company without the fields of a trust, and the related person with its standing", () => {
    const body = bodyFromRead(companyRecord());

    expect(body.holderKind).toBe("Company");
    expect(body.parties.map((party) => party.id)).toEqual([companyPartyId, leeId]);
    expect(Object.keys(body.parties[0].entity ?? {})).toEqual([
      "legalName",
      "legalForm",
      "country",
      "registrationNumber",
      "formedOn",
      "address",
      "structure",
    ]);
    expect(body.parties[1]).toEqual({
      id: leeId,
      role: "Related",
      person: { firstName: "Lee", middleNames: null, familyName: "Carter", dateOfBirth: "1980-02-03", address: null },
      positions: ["Director", "Shareholder"],
      beneficialOwner: ["Ownership", "Control"],
      actsOnBehalf: true,
      authority: "Sole director.",
      holdsLogin: true,
      note: null,
    });
  });
});

describe("one related entry changed, added or left out (EN6, EN8)", () => {
  const changedJamie = { ...trustBody.parties[2], note: "Lives overseas." };

  it("changes one entry by its id and keeps every other party as it was read", () => {
    const body = withRelated(bodyFromRead(trustRecord()), changedJamie);

    expect(body.parties).toEqual([trustBody.parties[0], trustBody.parties[1], changedJamie, trustBody.parties[3]]);
  });

  it("adds a new entry, without an id, after the others", () => {
    const added = {
      role: "Related",
      person: { firstName: "Sam", middleNames: null, familyName: "Harper", dateOfBirth: null, address: null },
      positions: ["Beneficiary"],
      beneficialOwner: null,
      actsOnBehalf: false,
      authority: null,
      holdsLogin: false,
      note: null,
    };

    const body = withRelated(bodyFromRead(trustRecord()), added);

    expect(body.parties).toEqual([...trustBody.parties, added]);
  });

  it("moves the login: the party that held it is sent with holdsLogin false", () => {
    const body = withRelated(bodyFromRead(trustRecord()), {
      ...trustBody.parties[2],
      actsOnBehalf: true,
      authority: "Trustee under the deed.",
      holdsLogin: true,
    });

    expect(body.parties.map((party) => party.holdsLogin)).toEqual([undefined, false, true, false]);
  });

  it("leaves one entry out and keeps every other", () => {
    const body = withoutParty(bodyFromRead(trustRecord()), jamieId);

    expect(body.parties).toEqual([trustBody.parties[0], trustBody.parties[1], trustBody.parties[3]]);
    expect(body.rowVersion).toBe("AAAAAAAAB9E=");
  });
});
