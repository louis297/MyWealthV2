import { NavLink } from "react-router";
import { cn } from "cn";

const tabs = [
  { to: "/fees/trade", label: "Trade fees" },
  { to: "/fees/advisory", label: "Advisory fees" },
];

/** adviser-portal-advisory-fees FA1: the tab row of the Fees page. Each tab is a link to its route. */
export function FeesTabs() {
  return (
    <nav aria-label="Fee kinds" className="inline-flex w-fit items-center gap-1 rounded-lg bg-muted p-[3px] text-muted-foreground">
      {tabs.map((tab) => (
        <NavLink
          key={tab.to}
          to={tab.to}
          end
          className={({ isActive }) =>
            cn(
              "rounded-md px-3 py-1 text-sm font-medium transition-colors hover:text-foreground",
              isActive && "bg-background text-foreground shadow-sm",
            )
          }
        >
          {tab.label}
        </NavLink>
      ))}
    </nav>
  );
}
