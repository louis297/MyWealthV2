export type Tenant = {
  id: string;
  name: string;
  code: string;
  reportingCurrency: string;
  // tenant-custody-modes R5: always in the order External, Custodial.
  allowedCustodyModes: ("External" | "Custodial")[];
  // client-money-accounts R23: currencies with an active client money account, A–Z.
  clientMoneyCurrencies: string[];
  // period-close R29: the close date `yyyy-MM-dd`, or null for none. Optional for fixtures written before it.
  closedThrough?: string | null;
  // due-diligence-decision R24, R44: the risk ratings of the firm, in their order. Optional for fixtures written before it.
  // due-diligence-enhanced R33, R39: requiresEnhanced on each. Optional for fixtures written before it.
  riskRatings?: { name: string; band: string; requiresEnhanced?: boolean }[];
  isActive: boolean;
  rowVersion: string;
  created: string;
};
