import type { FactFind, SaveFactFindBody } from "@/features/advice/adviceApi";

/** The lines of a situation and the goals a fact find holds at most (fact-finds R9, R16). */
export const maxLines = 50;
export const maxGoals = 20;

/**
 * adviser-portal-advice "The form of the fact find": the body of `PUT …/fact-find` built from the read, with the ids of
 * the goals and the row version, and nothing that only a read has. The server replaces everything, so the form changes
 * the parts it shows of this body and no part it does not show is lost (fact-finds R25).
 */
export function bodyFromRead(factFind: FactFind): SaveFactFindBody {
  return {
    situation: factFind.situation,
    needs: factFind.needs,
    experience: factFind.experience,
    goals: factFind.goals,
    rowVersion: factFind.rowVersion,
  };
}

export type LineDraft = { key: number; kind: string; name: string; amount: string; currency: string };

export type GoalDraft = {
  key: number;
  /** The id the read returned; none for a new row. */
  id?: string;
  name: string;
  importance: string;
  amount: string;
  currency: string;
  targetDate: string;
};

/** What a person typed. A part that is not `asked` is sent as `null`. */
export type FactFindDraft = {
  situation: { asked: boolean; statedOn: string; lines: LineDraft[]; savings: string; savingsCurrency: string; note: string };
  needs: { asked: boolean; statedOn: string; text: string };
  experience: { asked: boolean; statedOn: string; text: string };
  goals: { asked: boolean; statedOn: string; items: GoalDraft[] };
};

export type PartName = keyof FactFindDraft;

let lastKey = 0;

export function newLine(currency: string): LineDraft {
  lastKey += 1;
  return { key: lastKey, kind: "Income", name: "", amount: "", currency };
}

export function newGoal(currency: string): GoalDraft {
  lastKey += 1;
  return { key: lastKey, name: "", importance: "Important", amount: "", currency, targetDate: "" };
}

/** A part with nothing in it: what a part is before it was asked, and after it was unticked. */
export function emptyDraft(currency: string): FactFindDraft {
  return {
    situation: { asked: false, statedOn: "", lines: [], savings: "", savingsCurrency: currency, note: "" },
    needs: { asked: false, statedOn: "", text: "" },
    experience: { asked: false, statedOn: "", text: "" },
    goals: { asked: false, statedOn: "", items: [] },
  };
}

export function draftOf(factFind: FactFind, currency: string): FactFindDraft {
  const empty = emptyDraft(currency);
  const { situation, needs, experience, goals } = factFind;
  return {
    situation: situation
      ? {
          asked: true,
          statedOn: situation.statedOn,
          lines: situation.lines.map((line) => ({ ...newLine(line.currency), kind: line.kind, name: line.name, amount: String(line.amount) })),
          savings: situation.savingsPerYear ? String(situation.savingsPerYear.amount) : "",
          savingsCurrency: situation.savingsPerYear?.currency ?? currency,
          note: situation.note ?? "",
        }
      : empty.situation,
    needs: needs ? { asked: true, ...needs } : empty.needs,
    experience: experience ? { asked: true, ...experience } : empty.experience,
    goals: goals
      ? {
          asked: true,
          statedOn: goals.statedOn,
          items: goals.items.map((goal) => ({
            ...newGoal(goal.amount?.currency ?? currency),
            id: goal.id,
            name: goal.name,
            importance: goal.importance,
            amount: goal.amount ? String(goal.amount.amount) : "",
            targetDate: goal.targetDate ?? "",
          })),
        }
      : empty.goals,
  };
}

/** What was typed, for a save over `factFind`: a goal that `factFind` no longer holds is a new one (fact-finds R17). */
export function draftOver(draft: FactFindDraft, factFind: FactFind): FactFindDraft {
  const known = new Set(factFind.goals?.items.map((goal) => goal.id));
  return {
    ...draft,
    goals: { ...draft.goals, items: draft.goals.items.map((goal) => (goal.id && !known.has(goal.id) ? { ...goal, id: undefined } : goal)) },
  };
}

/** Whether a part holds something a person wrote, so that unticking it asks first. */
export function holdsSomething(draft: FactFindDraft, part: PartName): boolean {
  switch (part) {
    case "situation":
      return draft.situation.lines.length > 0 || draft.situation.savings.trim() !== "" || draft.situation.note.trim() !== "";
    case "goals":
      return draft.goals.items.length > 0;
    default:
      return draft[part].text.trim() !== "";
  }
}

function text(value: string): string | null {
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

/** An amount as it was typed, with or without thousands separators; `null` when it is empty or no number. */
export function amountOf(value: string): number | null {
  const typed = value.replaceAll(",", "").trim();
  const amount = Number(typed);
  return typed === "" || !Number.isFinite(amount) ? null : amount;
}

/** An amount with its currency, or `null` when nothing was typed. */
function amountIn(value: string, currency: string) {
  return value.trim() === "" ? null : { amount: amountOf(value), currency: text(currency) };
}

/** AV6: the whole document, the parts of the form on the body of the read. */
export function bodyOf(factFind: FactFind, draft: FactFindDraft): SaveFactFindBody {
  const { situation, needs, experience, goals } = draft;
  return {
    ...bodyFromRead(factFind),
    situation: situation.asked
      ? {
          statedOn: text(situation.statedOn),
          lines: situation.lines.map((line) => ({
            kind: line.kind,
            name: text(line.name),
            amount: amountOf(line.amount),
            currency: text(line.currency),
          })),
          savingsPerYear: amountIn(situation.savings, situation.savingsCurrency),
          note: text(situation.note),
        }
      : null,
    needs: needs.asked ? { statedOn: text(needs.statedOn), text: text(needs.text) } : null,
    experience: experience.asked ? { statedOn: text(experience.statedOn), text: text(experience.text) } : null,
    goals: goals.asked
      ? {
          statedOn: text(goals.statedOn),
          items: goals.items.map((goal) => ({
            ...(goal.id ? { id: goal.id } : {}),
            name: text(goal.name),
            amount: amountIn(goal.amount, goal.currency),
            targetDate: text(goal.targetDate),
            importance: goal.importance,
          })),
        }
      : null,
  };
}
