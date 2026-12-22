import { ErrorNotice, Muted } from "@/components/portal";
import { FieldLegend, FieldSet } from "@/components/ui/field";
import { TextAreaField, toggle } from "@/features/dueDiligence/formFields";
import { FieldMessages } from "@/features/dueDiligence/problems";
import { useGetRiskQuestionnaireQuery } from "@/features/portfolios/portfoliosApi";
import { useAppSelector } from "@/app/hooks";

/** What a person typed. `suitedProfiles` holds names in any spelling and order; `namesOfTheList` makes them the firm's. */
export type PurposeDraft = { description: string; objective: string; suitedProfiles: string[] };

/** The fields of a purpose as the API names them in `errors`. */
export const purposeFields = ["Description", "Objective", "SuitedProfiles"];

const textMaxLength = 1000;

function isSame(left: string, right: string) {
  return left.toLowerCase() === right.toLowerCase();
}

/** The risk profiles of the firm of the signed-in person, in the order of the firm's list. */
export function useFirmRiskProfiles() {
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId ?? null);
  const { data, isError } = useGetRiskQuestionnaireQuery(tenantId ?? "", { skip: !tenantId });
  return { profiles: data?.profiles, isError };
}

/** The chosen names as the firm's list has them: a name off the list is not among them (P23). */
export function namesOfTheList(profiles: { name: string }[], chosen: string[]) {
  return profiles.map((profile) => profile.name).filter((name) => chosen.some((item) => isSame(item, name)));
}

/** adviser-portal-portfolios P23, P25: the three fields of what a portfolio is for, for the two forms that have them. */
export function PortfolioPurposeFields({
  draft,
  onChange,
  offList = [],
  errors = {},
}: {
  draft: PurposeDraft;
  onChange: (draft: PurposeDraft) => void;
  /** Names the portfolio holds that are no longer on the firm's list. */
  offList?: string[];
  errors?: Record<string, string[]>;
}) {
  const { profiles, isError } = useFirmRiskProfiles();

  return (
    <>
      <TextAreaField
        id="portfolio-description"
        label="Description"
        value={draft.description}
        maxLength={textMaxLength}
        messages={errors.Description}
        hint="A customer reads the description and the objective when this portfolio is recommended to them."
        onChange={(description) => onChange({ ...draft, description })}
      />
      <TextAreaField
        id="portfolio-objective"
        label="Investment objective"
        value={draft.objective}
        maxLength={textMaxLength}
        messages={errors.Objective}
        onChange={(objective) => onChange({ ...draft, objective })}
      />
      <FieldSet className="gap-2">
        <FieldLegend variant="label">Suits risk profiles</FieldLegend>
        {isError ? <ErrorNotice>The risk profiles of your firm could not be loaded.</ErrorNotice> : null}
        {(profiles ?? []).map((profile, index) => {
          const id = `portfolio-suits-${index}`;
          return (
            <div key={profile.name} className="flex items-start gap-2 text-sm">
              <input
                id={id}
                type="checkbox"
                className="mt-0.5 size-4 shrink-0 accent-primary"
                aria-describedby={profile.description ? `${id}-description` : undefined}
                checked={draft.suitedProfiles.some((name) => isSame(name, profile.name))}
                onChange={(event) =>
                  onChange({
                    ...draft,
                    suitedProfiles: toggle(
                      draft.suitedProfiles.filter((name) => !isSame(name, profile.name)),
                      profile.name,
                      event.target.checked,
                    ),
                  })
                }
              />
              <div className="flex max-w-prose flex-col">
                <label htmlFor={id}>{profile.name}</label>
                {profile.description ? (
                  <p id={`${id}-description`} className="text-xs text-muted-foreground">
                    {profile.description}
                  </p>
                ) : null}
              </div>
            </div>
          );
        })}
        {offList.map((name) => (
          <p key={name} className="text-sm">
            {name} <span className="text-muted-foreground">(no longer on the firm&apos;s list; it is removed when you save)</span>
          </p>
        ))}
        <FieldMessages messages={errors.SuitedProfiles} />
        <Muted>This is your firm&apos;s statement about the portfolio. It changes no account and proposes no rebalance.</Muted>
      </FieldSet>
    </>
  );
}
