/** The rate that folded a line of a fund, as the server sent it, with its day and its source under it. Nothing for a line that needs none. */
export function ExchangeRate({ fx }: { fx: { rate: number; date: string; source: string } | null }) {
  return fx ? (
    <>
      {fx.rate}
      <span className="block text-xs text-muted-foreground">{`${fx.date}, ${fx.source}`}</span>
    </>
  ) : null;
}
