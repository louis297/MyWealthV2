import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type FundUpdateTexts, type KeyPerson, useGetFundUpdateTextsQuery } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { notStated } from "@/features/fundUpdates/fundUpdateText";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** A text as the firm wrote it, with its own lines. A value of a grid breaks anywhere, as an id does; a text breaks between its words. */
function Written({ text, none }: { text: string | null; none: string }) {
  return <span className="[word-break:normal] break-words whitespace-pre-line">{text ?? none}</span>;
}

function otherPositionText(other: KeyPerson["otherPosition"]) {
  return other ? `${other.title}, ${other.organisation}, ${other.months} months, ${other.current ? "held now" : "previous"}` : "None";
}

function KeyPersonnel({ people }: { people: KeyPerson[] }) {
  return (
    <Section title="Key personnel">
      {people.length === 0 ? <Muted>No person is named.</Muted> : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Key personnel">
              <TableHeader>
                <TableRow>
                  <TableHead>Name</TableHead>
                  <TableHead>Position</TableHead>
                  <TableHead className="py-1.5 whitespace-normal">In the position since</TableHead>
                  <TableHead className="py-1.5 whitespace-normal">Previous or other position</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {people.map((person, place) => (
                  <TableRow key={place}>
                    <TableCell className="whitespace-normal">{person.name}</TableCell>
                    <TableCell className="whitespace-normal">{person.position}</TableCell>
                    <TableCell>{person.positionSince}</TableCell>
                    <TableCell className="min-w-44 whitespace-normal">{otherPositionText(person.otherPosition)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Muted>A document works out the time in the position for its quarter end, and leaves out a person whose day is after that quarter end.</Muted>
    </Section>
  );
}

function Texts({ texts }: { texts: FundUpdateTexts }) {
  const { base, mayChange } = useFundUpdatesPage();
  const written = texts.rowVersion !== null;
  const { statedRiskCategory: stated } = texts;
  return (
    <div className="flex flex-col gap-6">
      <Section
        title="Texts"
        actions={mayChange ? (
          <Link to={`${base}/texts/edit`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>{written ? "Edit" : "Write the texts"}</Link>
        ) : null}
      >
        <Muted>
          These are your firm&apos;s own texts and statements. The platform prints them in a Fund Update and checks only their shape. They are
          not dated: a document prints them as they are when it is made, and a document that is made keeps what it printed.
        </Muted>
        {written ? null : <Muted>{`Nothing is written yet. A document prints "${notStated}" where a text is missing.`}</Muted>}
        <Card>
          <CardContent>
            <DetailGrid>
              <DetailItem label="Scheme"><Written text={texts.schemeName} none={notStated} /></DetailItem>
              <DetailItem label="Description"><Written text={texts.description} none={notStated} /></DetailItem>
              <DetailItem label="Risk profile address">{texts.riskProfileUrl ?? notStated}</DetailItem>
              <DetailItem label="Offer register address">{texts.offerRegisterUrl ?? notStated}</DetailItem>
              <DetailItem label="Currency hedging"><Written text={texts.currencyHedging} none="None" /></DetailItem>
              <DetailItem label="Notes of your firm"><Written text={texts.notes} none="None" /></DetailItem>
            </DetailGrid>
          </CardContent>
        </Card>
      </Section>
      <KeyPersonnel people={texts.keyPersonnel} />
      <Section title="Risk category stated by your firm">
        {stated ? (
          <>
            <p className="text-sm break-words whitespace-pre-line">{`Category ${stated.category}: ${stated.basis}`}</p>
            <Muted>A document prints this category in the place of the one the platform works out, for every quarter end.</Muted>
          </>
        ) : (
          <p className="text-sm">None. A document prints the category the platform works out from the fund&apos;s weekly returns.</p>
        )}
      </Section>
      <Section title="Statement about the Act">
        <p className="text-sm">
          {texts.preparedUnderActStated
            ? "Your firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013. A document prints that sentence."
            : "Not stated. A document leaves the sentence about the Act out."}
        </p>
      </Section>
      {texts.updatedBy && texts.updatedAt ? <Muted>{`Last written by ${texts.updatedBy.name}, ${formatInstant(texts.updatedAt)}`}</Muted> : null}
    </div>
  );
}

/** adviser-portal-fund-update "Texts" (UP25): the fund update settings, for a fund with or without a unit. */
export function FundUpdateTextsTab() {
  const { fund } = useFundUpdatesPage();
  const { data, isError } = useGetFundUpdateTextsQuery(fund.id, { refetchOnMountOrArgChange: true });
  return data ? <Texts texts={data} /> : <Muted>{isError ? "The texts could not be read." : "Loading…"}</Muted>;
}
