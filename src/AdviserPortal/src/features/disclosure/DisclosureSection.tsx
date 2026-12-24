import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { useMayWriteAdvice } from "@/features/advice/adviceParts";
import { DisclosureSummary, disclosureRoute, whatTheCountMeans } from "@/features/disclosure/customerDisclosureParts";
import { useGetCustomerDisclosuresQuery } from "@/features/disclosure/disclosureApi";
import { cn } from "cn";

/** adviser-portal-disclosure "The section Disclosure" (DS12, DS13): fourth on the tab Advice, from one read. */
export function DisclosureSection({ customerId }: { customerId: string }) {
  const mayWrite = useMayWriteAdvice();
  const read = useGetCustomerDisclosuresQuery({ customerId }, { skip: !customerId, refetchOnMountOrArgChange: true });

  if (!read.data) {
    return (
      <Section title="Disclosure">
        <Muted>{read.isError ? "The disclosure of this customer could not be read." : "Loading…"}</Muted>
      </Section>
    );
  }

  return (
    <Section
      title="Disclosure"
      actions={
        mayWrite ? (
          <Link to={disclosureRoute(customerId, "/new")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
            Record a disclosure
          </Link>
        ) : null
      }
    >
      <Card>
        <CardContent>
          <DisclosureSummary read={read.data}>
            <p>
              <Link to={disclosureRoute(customerId)} className={recordLinkClass}>
                Open the disclosure
              </Link>
            </p>
          </DisclosureSummary>
        </CardContent>
      </Card>
      <Muted>{whatTheCountMeans}</Muted>
    </Section>
  );
}
