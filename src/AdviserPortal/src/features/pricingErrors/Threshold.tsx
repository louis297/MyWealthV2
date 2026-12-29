import { reachesWords, thresholdText } from "@/features/pricingErrors/pricingErrorText";

/** The words of `reachesThreshold`, under a figure. */
export function Reaches({ reaches }: { reaches: boolean | null }) {
  const words = reachesWords(reaches);
  return words ? <span className="block text-xs text-muted-foreground">{words}</span> : null;
}

/** The materiality threshold of a day, and whether the difference of the day reaches it. */
export function Threshold({ percent, reaches }: { percent: number; reaches: boolean | null }) {
  return (
    <>
      {thresholdText(percent)}
      <Reaches reaches={reaches} />
    </>
  );
}
