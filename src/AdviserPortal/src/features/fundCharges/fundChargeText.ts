// adviser-portal-fund-charges "Amounts and words". Every figure is a field of a read: nothing is added or rounded here.

/** The rate as the server sent it. */
export const rateText = (percent: number) => `${percent}% a year`;

export const rateStateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };
