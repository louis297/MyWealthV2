import { useState } from "react";
import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { useGetCustomerPerformanceQuery } from "@/features/performance/performanceApi";
import { type PeriodChoice, periodFrom } from "@/features/performance/periods";
import { PerformanceChart, PeriodButtons, ReadState, YourReturn } from "@/features/performance/ValueAndReturn";

const title = "Held on platform over time";

/**
 * C45, C78, customer-portal-performance C92, C93, C96: in a card under the net worth card, what the platform holds for
 * the Customer per day in the reporting currency, from the performance of the Customer, with "Your return" under the
 * chart. Opened on "Since the first day", whose read sends no date; the card is not shown until that read has answered
 * with a return to show.
 */
export function HeldOnPlatformChart({ customerId, heldElsewhere }: { customerId: string; heldElsewhere: boolean }) {
  const [choice, setChoice] = useState<PeriodChoice>("Since the first day");
  const first = useGetCustomerPerformanceQuery({ id: customerId });
  const valuedThrough = first.data?.valuedThrough ?? null;
  const read = useGetCustomerPerformanceQuery(
    { id: customerId, from: valuedThrough ? periodFrom(choice, valuedThrough) : undefined },
    { skip: choice !== "Since the first day" && !valuedThrough },
  );
  if (first.data?.status !== "Ok") {
    return null;
  }

  const performance = read.currentData?.status === "Ok" ? read.currentData : undefined;
  return (
    <Card>
      <CardContent>
        <Section
          title={title}
          actions={
            <PeriodButtons
              choice={choice}
              onChoose={setChoice}
              enabled={(item) => item === "Since the first day" || valuedThrough !== null}
            />
          }
        >
          <Muted>{`In ${first.data.currency}, at each day's exchange rate. The latest two days are added once their prices are final.`}</Muted>
          {performance ? (
            <>
              <PerformanceChart title={title} performance={performance} />
              <YourReturn
                performance={performance}
                notes={heldElsewhere ? ["Your return counts the accounts held on the platform only."] : []}
              />
            </>
          ) : (
            <ReadState loading={read.currentData === undefined && !read.isError} failed={read.isError} />
          )}
        </Section>
      </CardContent>
    </Card>
  );
}
