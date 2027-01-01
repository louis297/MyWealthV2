import { DetailGrid, DetailItem } from "@/components/portal";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { ManagedFundsPart } from "@/features/profile/ManagedFundsPart";
import { type MyTaxProfile, useGetMyTaxProfileQuery } from "@/features/profile/profileApi";

/** customer-portal-fund-tax C153: the number is shown masked, as the server sends it. */
function irdNumberWords({ irdNumber, irdNumberHeld }: MyTaxProfile) {
  if (irdNumber) {
    return `On file, ${irdNumber.masked}`;
  }
  return irdNumberHeld ? "On file" : "Not on file";
}

/** C28: the Customer's own tax details, read only. */
export function TaxDetailsSection() {
  const { data } = useGetMyTaxProfileQuery();
  if (!data) {
    return null;
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Tax details</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        <DetailGrid>
          <DetailItem label="Tax residency">{data.taxResidency === "Overseas" ? "Overseas" : "New Zealand"}</DetailItem>
          <DetailItem label="IRD number">{irdNumberWords(data)}</DetailItem>
          <DetailItem label="RWT rate">{data.rwtRatePercent === null ? "Not chosen" : `${data.rwtRatePercent} %`}</DetailItem>
        </DetailGrid>
        <p className="text-sm">{`Tax taken from your interest: ${data.withholding.ratePercent} %`}</p>
        <ManagedFundsPart profile={data} />
        <p className="text-muted-foreground text-sm">To change these details, contact your adviser.</p>
      </CardContent>
    </Card>
  );
}
