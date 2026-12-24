import { Link } from "react-router";
import { Muted } from "@/components/portal";
import { type MyDisclosureLine, useGetMyDisclosuresQuery } from "@/features/advice/adviceApi";
import { channelLabel } from "@/features/advice/adviceLabels";
import { adviceLinkClass, AdviceSection } from "@/features/advice/adviceParts";
import { sectionHeading } from "@/features/advice/disclosureLabels";

function Line({ line }: { line: MyDisclosureLine }) {
  return (
    <li className="flex flex-col gap-1 text-sm">
      <Link to={`/advice/disclosures/${line.id}`} className={adviceLinkClass}>
        {`Given to you on ${line.givenOn}, ${channelLabel(line.channel)}`}
      </Link>
      {line.sections.length > 0 ? <p>{line.sections.map(sectionHeading).join(", ")}</p> : null}
      {line.adviser ? <p className="break-words">{`About your adviser, ${line.adviser.name}`}</p> : null}
      {line.acknowledgedOn ? <p>{`You told the firm on ${line.acknowledgedOn} that you received it.`}</p> : null}
    </li>
  );
}

/** customer-portal-disclosure C127, C128: each time the Customer was given something about the firm, in the order of the read. */
export function DisclosuresSection() {
  const disclosures = useGetMyDisclosuresQuery();
  return (
    <AdviceSection title="What the firm told you about itself" read={disclosures}>
      {({ items }) => (
        <>
          <Muted>
            {
              "What your adviser's firm gave you about itself: what it gives advice on, what it charges, how to complain. Each entry shows it as you were given it."
            }
          </Muted>
          {items.length === 0 ? (
            <Muted>Nothing of this kind is recorded yet.</Muted>
          ) : (
            <ul className="flex flex-col gap-4">
              {items.map((line) => (
                <Line key={line.id} line={line} />
              ))}
            </ul>
          )}
        </>
      )}
    </AdviceSection>
  );
}
