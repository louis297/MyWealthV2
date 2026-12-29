import { Children, cloneElement, isValidElement, useEffect, useState, type ComponentProps, type KeyboardEvent, type ReactNode } from "react";
import { CheckIcon, CopyIcon } from "lucide-react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Field, FieldLabel, type ControlWidth } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { Select, SelectContent, SelectGroup, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Link, matchPath, useLocation } from "react-router";
import { cn } from "cn";

/**
 * A page, at most 1,280 px wide. A cap passed as `className` (`max-w-lg`, say) makes the page narrower from the
 * right: it starts where every page starts (adviser-portal-control-widths CW9).
 */
export function Page({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <div className="mx-auto w-full max-w-7xl">
      <div className={cn("flex w-full flex-col gap-4", className)}>{children}</div>
    </div>
  );
}

export function PageHeading({
  title,
  description,
  actions,
}: {
  title: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div className="space-y-1">
        <h1 className="text-lg font-semibold tracking-tight">{title}</h1>
        {description ? <p className="text-sm text-muted-foreground">{description}</p> : null}
      </div>
      {actions ? <div className="flex flex-wrap items-center gap-2">{actions}</div> : null}
    </div>
  );
}

/** A tab of the page tabs: the route it opens and its label. `end` marks the tab of the subject's own address. */
export type PageTab = {
  to: string;
  label: string;
  end?: boolean;
  /** Other paths the tab is current on, and what is under them (adviser-portal-page-structure PS1). */
  also?: string[];
};

/**
 * The page tabs, the one form of the secondary navigation (adviser-portal-page-structure PS1, PS2, PS7): a row of
 * links under the header of a page, each a route. The caller passes only the tabs this reader sees (PS6).
 */
export function PageTabs({ label, tabs }: { label: string; tabs: PageTab[] }) {
  const { pathname } = useLocation();
  const isCurrent = ({ to, end, also = [] }: PageTab) =>
    matchPath({ path: to, end: end ?? false }, pathname) !== null || also.some((path) => matchPath({ path, end: false }, pathname) !== null);
  return (
    <nav aria-label={label} data-slot="page-tabs" className="flex max-w-full overflow-x-auto whitespace-nowrap">
      <div className="inline-flex w-fit shrink-0 items-center gap-1 rounded-lg bg-muted p-[3px] text-muted-foreground">
        {tabs.map((tab) => (
          <Link
            key={tab.to}
            to={tab.to}
            aria-current={isCurrent(tab) ? "page" : undefined}
            className={cn(
              "rounded-md px-3 py-1 text-sm font-medium transition-colors hover:text-foreground",
              isCurrent(tab) && "bg-background text-foreground shadow-sm",
            )}
          >
            {tab.label}
          </Link>
        ))}
      </div>
    </nav>
  );
}

export function Section({
  title,
  actions,
  children,
  id,
}: {
  title: ReactNode;
  actions?: ReactNode;
  children: ReactNode;
  /** An anchor a link may point to, `#id`. */
  id?: string;
}) {
  return (
    <section id={id} className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-sm font-semibold">{title}</h2>
        {actions}
      </div>
      {children}
    </section>
  );
}

export function Muted({ children }: { children: ReactNode }) {
  return <p className="text-sm text-muted-foreground">{children}</p>;
}

/**
 * adviser-portal-visual-language "Type and measures": a headline figure with its label above it and its notes, each a
 * `KeyFigureNote`, under it.
 */
export function KeyFigure({ label, value, children }: { label: string; value: ReactNode; children?: ReactNode }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="text-xs font-semibold text-muted-foreground">{label}</p>
      <p className="text-2xl font-semibold whitespace-nowrap tabular-nums">{value}</p>
      {children}
    </div>
  );
}

/** A note of a key figure. A warning has the `attention` text colour. */
export function KeyFigureNote({ warning, children }: { warning?: boolean; children: ReactNode }) {
  return (
    <p className={cn("text-xs", warning ? "text-status-attention-foreground" : "text-muted-foreground")}>{children}</p>
  );
}

export function ErrorNotice({ children }: { children: ReactNode }) {
  return (
    <Alert variant="destructive">
      <AlertDescription>{children}</AlertDescription>
    </Alert>
  );
}

export function Messages({ messages }: { messages: string[] }) {
  if (messages.length === 0) {
    return null;
  }

  return (
    <div className="flex flex-col gap-2">
      {messages.map((message) => (
        <ErrorNotice key={message}>{message}</ErrorNotice>
      ))}
    </div>
  );
}

export function ConflictNotice() {
  return (
    <Alert>
      <AlertDescription>This row changed. Reload and try again.</AlertDescription>
    </Alert>
  );
}

/** adviser-portal-visual-language "Status tones". */
export type StatusTone = "neutral" | "progress" | "attention" | "done" | "failed";

const toneClass: Record<StatusTone, string> = {
  neutral: "bg-status-neutral text-status-neutral-foreground",
  progress: "bg-status-progress text-status-progress-foreground",
  attention: "bg-status-attention text-status-attention-foreground",
  done: "bg-status-done text-status-done-foreground",
  failed: "bg-status-failed text-status-failed-foreground",
};

/** The words that mean the same on every page. Any other word is neutral until its page passes a tone. */
const toneOfWord: Record<string, StatusTone> = { open: "done", active: "done", failed: "failed" };

/** VL5: the word, always shown, on the fill and in the text colour of its tone. */
export function StatusBadge({ status, tone }: { status: string; tone?: StatusTone }) {
  const shown = tone ?? toneOfWord[status.toLowerCase()] ?? "neutral";
  return (
    <Badge variant={null} data-tone={shown} className={toneClass[shown]}>
      {status}
    </Badge>
  );
}

/**
 * adviser-portal-accounts-list AL7: a Custodial account is marked with a tag on the tint of the primary colour; an
 * External one is plain text. The word is always shown, so the tint is never the only sign.
 */
export function CustodyTag({ custodyMode }: { custodyMode: string }) {
  if (custodyMode !== "Custodial") {
    return <>{custodyMode}</>;
  }
  return (
    <Badge variant={null} data-slot="custody-tag" className="bg-primary-subtle text-primary-subtle-foreground">
      {custodyMode}
    </Badge>
  );
}

export function DetailGrid({ children }: { children: ReactNode }) {
  return <dl className="grid gap-4 sm:grid-cols-2">{children}</dl>;
}

export function DetailItem({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="space-y-1">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm break-all">{children}</dd>
    </div>
  );
}

/**
 * frontend-conventions "Session": a shown id, followed by a button that copies it. The button has no text, so the
 * line reads as the id alone; it reads "Id copied" for two seconds after a copy that worked.
 */
export function RecordId({ id }: { id: string }) {
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    if (!copied) {
      return;
    }
    const timer = setTimeout(() => setCopied(false), 2000);
    return () => clearTimeout(timer);
  }, [copied]);

  async function copy() {
    try {
      await navigator.clipboard.writeText(id);
      setCopied(true);
    } catch {
      // No clipboard, or the browser refused: the button stays "Copy id".
    }
  }

  return (
    <>
      {id}
      <Button
        type="button"
        variant="ghost"
        size="icon-xs"
        className="ml-1 align-middle"
        aria-label={copied ? "Id copied" : "Copy id"}
        onClick={() => void copy()}
      >
        {copied ? <CheckIcon aria-hidden /> : <CopyIcon aria-hidden />}
      </Button>
    </>
  );
}

/**
 * adviser-portal-control-widths "The filter bar": the filters of a list in one row, each field a direct child at its
 * own width. A field moves to the next line when the row has no room; below 640 px each is as wide as the page.
 */
export function FilterBar({ children }: { children: ReactNode }) {
  return (
    <div
      data-slot="filter-bar"
      className="flex flex-wrap items-end gap-3 sm:*:data-[slot=field]:w-auto sm:*:data-[slot=field]:min-w-0"
    >
      {children}
    </div>
  );
}

/**
 * adviser-portal-control-widths "A row of fields": fields side by side at their own widths, 12 px apart, their
 * controls on one line. A button or a link of the row has the default size and sits on the line of the controls: it
 * is moved down by the height of a label (12 px at line height 1.375) and the 8 px under it (CW8). Below 640 px a
 * field is as wide as the row, so a button is on a line of its own and is not moved.
 */
export function FieldRow({ children }: { children: ReactNode }) {
  return (
    <div
      data-slot="field-row"
      className="flex flex-wrap items-start gap-3 sm:*:data-[slot=field]:w-auto sm:*:data-[slot=field]:min-w-0 sm:*:not-data-[slot=field]:mt-[calc(0.75rem*1.375+0.5rem)]"
    >
      {children}
    </div>
  );
}

/**
 * adviser-portal-control-widths "Buttons": the actions of a form in one row at its end, at the left, 8 px apart, in
 * the order of the page.
 */
export function FormActions({ children }: { children: ReactNode }) {
  return (
    <div data-slot="form-actions" className="flex flex-wrap items-center gap-2">
      {children}
    </div>
  );
}

export function TextField({
  id,
  label,
  className,
  width,
  ...props
}: ComponentProps<typeof Input> & { id: string; label: string; width?: ControlWidth }) {
  return (
    <Field width={width}>
      <FieldLabel htmlFor={id}>{label}</FieldLabel>
      <Input id={id} className={className} {...props} />
    </Field>
  );
}

function itemLabel(node: ReactNode): string {
  if (typeof node === "string" || typeof node === "number") {
    return String(node);
  }
  if (Array.isArray(node)) {
    return node.map(itemLabel).join("");
  }
  if (isValidElement<{ children?: ReactNode }>(node)) {
    return itemLabel(node.props.children);
  }
  return "";
}

/** The items of a select, also those inside a SelectGroup (adviser-portal-page-structure PS32). */
function readItems(children: ReactNode) {
  const items: { label: string; value: string | null }[] = [];
  Children.forEach(children, (child) => {
    if (isValidElement<{ children?: ReactNode }>(child) && child.type === SelectGroup) {
      items.push(...readItems(child.props.children));
      return;
    }
    if (!isValidElement<{ value?: string | null; children?: ReactNode }>(child) || child.type !== SelectItem) {
      return;
    }
    const raw = child.props.value;
    items.push({
      label: itemLabel(child.props.children).trim(),
      value: raw === "" || raw == null ? null : String(raw),
    });
  });
  return items;
}

function withNullEmpty(children: ReactNode): ReactNode {
  return Children.map(children, (child) => {
    if (isValidElement<{ children?: ReactNode }>(child) && child.type === SelectGroup) {
      return cloneElement(child, {}, withNullEmpty(child.props.children));
    }
    if (!isValidElement<{ value?: string | null }>(child) || child.type !== SelectItem) {
      return child;
    }
    if (child.props.value === "" || child.props.value == null) {
      return cloneElement(child, { value: null });
    }
    return child;
  });
}

/** Whether the items of a select are in groups, each a SelectGroup with its label (PS32). */
function hasGroups(children: ReactNode) {
  return Children.toArray(children).some((child) => isValidElement(child) && child.type === SelectGroup);
}

export function SelectField({
  id,
  label,
  className,
  value,
  onChange,
  onOpen,
  required,
  disabled,
  width,
  children,
}: {
  id: string;
  label: string;
  className?: string;
  width?: ControlWidth;
  value?: string;
  onChange?: (event: { target: { value: string } }) => void;
  /** Called each time the list opens, for options that are read only then. */
  onOpen?: () => void;
  required?: boolean;
  disabled?: boolean;
  children?: ReactNode;
}) {
  const selected = value === "" || value == null ? null : value;

  return (
    <Field width={width}>
      <FieldLabel htmlFor={id}>{label}</FieldLabel>
      <Select
        items={readItems(children)}
        value={selected}
        onValueChange={(next) => onChange?.({ target: { value: next == null ? "" : String(next) } })}
        onOpenChange={(open) => (open ? onOpen?.() : undefined)}
        required={required}
        disabled={disabled}
      >
        <SelectTrigger id={id} className={className}>
          <SelectValue />
        </SelectTrigger>
        <SelectContent alignItemWithTrigger={false}>
          {hasGroups(children) ? withNullEmpty(children) : <SelectGroup>{withNullEmpty(children)}</SelectGroup>}
        </SelectContent>
      </Select>
    </Field>
  );
}

export type SegmentOption = { value: string; label: string };

/** adviser-portal-visual-language "Type and measures": a choice of a few options as segments of one control. */
export function SegmentedField({
  id,
  label,
  value,
  options,
  onChange,
  hideLabel,
}: {
  id: string;
  label: string;
  value: string;
  options: SegmentOption[];
  onChange: (value: string) => void;
  /** The label names the group for a screen reader only, where the segments say what they choose. */
  hideLabel?: boolean;
}) {
  const labelId = `${id}-label`;

  function onKeyDown(event: KeyboardEvent<HTMLButtonElement>, index: number) {
    const step = event.key === "ArrowRight" || event.key === "ArrowDown" ? 1 : event.key === "ArrowLeft" || event.key === "ArrowUp" ? -1 : 0;
    if (step === 0) {
      return;
    }
    event.preventDefault();
    const next = (index + step + options.length) % options.length;
    const group = event.currentTarget.parentElement;
    onChange(options[next].value);
    group?.querySelectorAll<HTMLButtonElement>("[role=radio]")[next]?.focus();
  }

  return (
    <Field>
      <FieldLabel id={labelId} className={hideLabel ? "sr-only" : undefined}>
        {label}
      </FieldLabel>
      <div
        id={id}
        role="radiogroup"
        aria-labelledby={labelId}
        className="flex min-h-7 w-fit! overflow-hidden rounded-md border border-input"
      >
        {options.map((option, index) => {
          const checked = option.value === value;
          return (
            <button
              key={option.value}
              type="button"
              role="radio"
              aria-checked={checked}
              tabIndex={checked ? 0 : -1}
              onClick={() => onChange(option.value)}
              onKeyDown={(event) => onKeyDown(event, index)}
              className={cn(
                "px-4 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring/50 [&+&]:border-l [&+&]:border-input",
                checked ? "bg-primary-subtle font-semibold text-primary-subtle-foreground" : "text-foreground hover:bg-muted",
              )}
            >
              {option.label}
            </button>
          );
        })}
      </div>
    </Field>
  );
}

export function CheckField({ children, ...props }: ComponentProps<"input"> & { children: ReactNode }) {
  return (
    <label className="flex h-7 items-center gap-2 text-sm">
      <input
        {...props}
        type="checkbox"
        className="size-4 shrink-0 rounded-[4px] border border-input accent-primary"
      />
      {children}
    </label>
  );
}

export const recordLinkClass = "font-medium underline-offset-4 hover:underline";

/**
 * A link to a record for a caller who may open its page; otherwise the words as text, so that no link leads to
 * `/forbidden` (adviser-portal-account-monitoring AM4; adviser-portal-compliance-officer-accounts CR2).
 */
export function MaybeLink({ to, may, children }: { to: string; may: boolean; children: ReactNode }) {
  return may ? (
    <Link to={to} className={recordLinkClass}>
      {children}
    </Link>
  ) : (
    <span>{children}</span>
  );
}
