import { useState } from "react";
import { Messages, Muted, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import { useStateLastPieDayMutation } from "@/features/fundLimits/fundLimitsApi";
import type { FundTaxSettings } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { problemCode } from "@/shared/api/problem";
import { utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

const state = "State the last PIE day";
const change = "Change the last PIE day";
const takeAway = "Take the last PIE day away";

/** What the day does, and last what cannot be undone. */
function WhatTheDayDoes({ fundName }: { fundName: string }) {
  return (
    <ul className="flex list-disc flex-col gap-1.5 pl-5 text-sm text-muted-foreground">
      <li>{`With this day your firm states that ${fundName} is a multi-rate PIE through that day, and not after it.`}</li>
      <li>The income of the fund and its attribution to the unit holders are worked out through that day, and for no day after it.</li>
      <li>
        The last tax quarter of the fund ends on that day. It is worked out, released and applied as any quarter, and no quarter follows it.
      </li>
      <li>The tax year that holds that day is final when that last quarter is applied. Its statements and its files wait for it.</li>
      <li>From the day after, the platform checks no investor requirement, and the open breaches of the two requirements are ended.</li>
      <li>A fund update of a later quarter counts no tax after that day, and says so in a note.</li>
      <li>
        The fund is valued, priced, dealt in and charged as before. The platform tells no unit holder and nobody outside, and works out
        nothing else that the Act may ask of a fund that stops being a PIE.
      </li>
      <li className="text-foreground">
        <strong>What cannot be undone:</strong> until that day has passed you can change it or take it away. Once it has passed it stays, the
        tax settings cannot be written again, and the fund cannot be stated as a multi-rate PIE again on the platform.
      </li>
    </ul>
  );
}

/** FL25: the day, who stated it, and whether it has passed. */
function StatedDay({ settings }: { settings: FundTaxSettings }) {
  const { multiRatePieTo, lastDayStatedBy, lastDayStatedAt, ended } = settings;
  if (multiRatePieTo === null) {
    return <p>No last PIE day is stated: the income and the tax of the fund have no last day.</p>;
  }
  return (
    <>
      <p className="font-medium">{`Last PIE day: ${multiRatePieTo}`}</p>
      {lastDayStatedBy && lastDayStatedAt ? <p>{`Stated by ${lastDayStatedBy.name}, ${formatInstant(lastDayStatedAt)}`}</p> : null}
      <p>
        {ended
          ? "Ended: the last PIE day has passed. The tax settings of this fund cannot be written again, and the platform has no way to state this fund as a multi-rate PIE again. The IRD number can still be changed."
          : "Until that day has passed it can be changed or taken away."}
      </p>
    </>
  );
}

/**
 * adviser-portal-fund-limits "The last PIE day" (FL25 to FL27), last on the tab Overview of the tax of a fund with tax settings. It is the
 * statement of the firm that ends the tax of the fund: no check, breach or quarter end writes it.
 */
export function LastPieDaySection({ settings }: { settings: FundTaxSettings }) {
  const { fund, mayChange, readAgain } = useFundTaxPage();
  const [put] = useStateLastPieDayMutation();
  const [open, setOpen] = useState<"day" | "none" | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const { multiRatePieFrom, multiRatePieTo, ended, rowVersion } = settings;
  const today = utcDate();

  /** A 404 and a 409 say that the settings are not as they were read. */
  async function send(day: string | null) {
    try {
      await put({ fundId: fund.id, body: { multiRatePieTo: day, rowVersion } }).unwrap();
    } catch (error: unknown) {
      if (isNotFound(error)) {
        readAgain();
        return;
      }
      if (problemCode(error) === "fund_tax_settings_ended") {
        readAgain();
      }
      throw error;
    }
  }

  function start(what: "day" | "none") {
    setMessages([]);
    setOpen(what);
  }

  const dialog = {
    onClose: () => setOpen(null),
    onConflict: () => {
      setMessages(["Another person changed the tax settings. Check them and try again."]);
      readAgain();
    },
  };
  const actions = mayChange && !ended ? (
    <div className="flex flex-wrap gap-2">
      <Button type="button" size="sm" variant="outline" onClick={() => start("day")}>{multiRatePieTo === null ? state : change}</Button>
      {multiRatePieTo === null ? null : <Button type="button" size="sm" variant="outline" onClick={() => start("none")}>{takeAway}</Button>}
    </div>
  ) : null;
  return (
    <Section title="Last PIE day" actions={actions}>
      <Messages messages={messages} />
      <Card>
        <CardContent className="flex flex-col gap-2 text-sm">
          <StatedDay settings={settings} />
          <Muted>The platform never writes this day. No check, breach or quarter end ends the tax of a fund.</Muted>
        </CardContent>
      </Card>
      {open === "day" ? (
        <FundDialog
          {...dialog}
          title={multiRatePieTo === null ? state : change}
          sentences={[]}
          fields={[{
            name: "MultiRatePieTo", label: "Last PIE day", kind: "date", start: multiRatePieTo ?? "", min: multiRatePieFrom > today ? multiRatePieFrom : today,
            missing: "Give the last PIE day.",
          }]}
          action={multiRatePieTo === null ? state : change}
          send={({ MultiRatePieTo }) => send(MultiRatePieTo)}
        >
          <WhatTheDayDoes fundName={fund.name} />
        </FundDialog>
      ) : null}
      {open === "none" ? (
        <FundDialog
          {...dialog}
          title={`${takeAway}?`}
          sentences={["The fund is stated as a multi-rate PIE with no last day again. Its income and its tax go on as before."]}
          action={takeAway}
          send={() => send(null)}
        />
      ) : null}
    </Section>
  );
}
