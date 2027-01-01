import { useState, type ReactNode } from "react";
import { ChevronDownIcon, LandmarkIcon, LogOutIcon, UserRoundIcon } from "lucide-react";
import { Link, Outlet, useLocation } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLinkItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Separator } from "@/components/ui/separator";
import {
  Sidebar,
  SidebarContent,
  SidebarGroup,
  SidebarGroupContent,
  SidebarGroupLabel,
  SidebarHeader,
  SidebarInset,
  SidebarMenu,
  SidebarMenuButton,
  SidebarMenuItem,
  SidebarProvider,
  SidebarRail,
  SidebarSeparator,
  SidebarTrigger,
  useSidebar,
} from "@/components/ui/sidebar";
import { startEndSession } from "@/features/session/session";
import { canAccessProfile } from "@/features/session/roles";
import { useNavCounts } from "@/layouts/navCounts";
import { cn } from "cn";
import { ModeToggle } from "@/components/mode-toggle";
import {
  isCurrentNavItem,
  type NavCount,
  readFoldedNavGroups,
  visibleNavGroups,
  writeFoldedNavGroups,
} from "@/layouts/navGroups";

export function ShellLayout({ children }: { children?: ReactNode }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const tenant = useAppSelector((state) => state.session.tenant);
  const firmName = tenant?.name;
  const { pathname } = useLocation();
  const role = me?.role;
  // D88, D90, D103, DD24, the screening hits, the review reasons, the alerts, the advice reviews, the held unit prices, the open fund tax quarters and the limit breaches to assess: the eleven counts of the nav. The Dashboard reads the same requests.
  const states = useNavCounts(role, me?.compliancePermissions);
  const counts: Record<NavCount, number | undefined> = {
    dueDiligence: states.dueDiligence.count,
    screeningHits: states.screeningHits.count,
    reviewReasons: states.reviewReasons.count,
    monitoringAlerts: states.monitoringAlerts.count,
    adviceReviews: states.adviceReviews.count,
    transfers: states.transfers.count,
    custodyMovements: states.custodyMovements.count,
    unitPricesHeld: states.unitPricesHeld.count,
    fundTaxQuarters: states.fundTaxQuarters.count,
    limitBreaches: states.limitBreaches.count,
    adjustments: states.adjustments.count,
  };

  return (
    <SidebarProvider>
      <Sidebar collapsible="icon" variant="inset">
        <SidebarHeader>
          <div className="flex items-center gap-2 px-1 py-1">
            <div className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-sidebar-primary text-sidebar-primary-foreground">
              <LandmarkIcon className="size-4" />
            </div>
            <span className="truncate text-sm font-medium group-data-[collapsible=icon]:hidden">
              Adviser Portal
            </span>
          </div>
        </SidebarHeader>
        <SidebarContent>
          <ShellNav role={role} compliancePermissions={me?.compliancePermissions} pathname={pathname} counts={counts} />
        </SidebarContent>
        <SidebarRail />
      </Sidebar>
      {/* It may be narrower than its content, so that long page tabs and wide tables scroll and not the page. */}
      <SidebarInset className="min-w-0">
        <header className="flex min-h-14 shrink-0 flex-wrap items-center gap-2 border-b px-4 py-2">
          <SidebarTrigger />
          <Separator orientation="vertical" className="h-4" />
          {firmName ? <span className="text-sm font-medium">{firmName}</span> : null}
          {me?.tenantCode ? (
            <span className="text-sm text-muted-foreground">{me.tenantCode}</span>
          ) : null}
          <div className="ml-auto flex flex-wrap items-center gap-2">
            <UserMenu name={me?.name ?? me?.email ?? "Account"} profile={canAccessProfile(role)} />
            {me?.role ? <Badge variant="secondary">{me.role}</Badge> : null}
            <ModeToggle />
          </div>
        </header>
        <div className="flex flex-1 flex-col p-4">{children ?? <Outlet />}</div>
      </SidebarInset>
    </SidebarProvider>
  );
}

/** adviser-portal-nav-groups: the groups the user sees, each with a label that folds it. */
function ShellNav({
  role,
  compliancePermissions,
  pathname,
  counts,
}: {
  role: string | null | undefined;
  compliancePermissions?: boolean;
  pathname: string;
  counts: Record<NavCount, number | undefined>;
}) {
  const [folded, setFolded] = useState(readFoldedNavGroups);
  const sidebar = useSidebar();
  // NG8: the rail has no group labels, so it shows every item whatever is folded. The sheet of a narrow window is the full nav.
  const rail = sidebar.state === "collapsed" && !sidebar.isMobile;

  function toggle(id: string) {
    const next = folded.includes(id) ? folded.filter((other) => other !== id) : [...folded, id];
    setFolded(next);
    writeFoldedNavGroups(next);
  }

  return visibleNavGroups(role, compliancePermissions).map((group, index) => {
    // NG5: the group of the current page is open whatever is kept, and its label does not fold it.
    const holdsCurrent = group.items.some((item) => isCurrentNavItem(item, pathname, role));
    const open = rail || holdsCurrent || !folded.includes(group.id);
    const listId = `nav-group-${group.id}`;
    // NG7: a folded group shows the sum of the counts of its items; an open one shows none, its items do.
    const sum = group.items.reduce((total, item) => total + ((item.count && counts[item.count]) || 0), 0);
    return (
      <SidebarGroup key={group.id} role="group" aria-label={group.label}>
        {rail ? (
          index > 0 ? <SidebarSeparator className="mx-0 mb-2" /> : null
        ) : (
          <SidebarGroupLabel
            render={<button type="button" />}
            aria-expanded={open}
            aria-controls={listId}
            aria-disabled={holdsCurrent || undefined}
            onClick={holdsCurrent ? undefined : () => toggle(group.id)}
            className="w-full justify-between gap-2 hover:bg-sidebar-accent hover:text-sidebar-accent-foreground aria-disabled:cursor-default aria-disabled:hover:bg-transparent aria-disabled:hover:text-sidebar-foreground/70"
          >
            <span className="truncate">{group.label}</span>
            {!open && sum > 0 ? (
              <Badge variant="count" className="ml-auto">
                {sum}
              </Badge>
            ) : null}
            <ChevronDownIcon
              className={cn("transition-transform", open ? null : "-rotate-90", holdsCurrent ? "opacity-40" : null)}
            />
          </SidebarGroupLabel>
        )}
        <SidebarGroupContent id={listId} hidden={!open}>
          {open ? (
            <SidebarMenu>
              {group.items.map((item) => {
                const Icon = item.icon;
                const count = item.count ? counts[item.count] : undefined;
                const current = isCurrentNavItem(item, pathname, role);
                return (
                  <SidebarMenuItem key={item.to}>
                    <SidebarMenuButton
                      render={<Link to={item.to} aria-current={current ? "page" : undefined} />}
                      isActive={current}
                      tooltip={item.label}
                    >
                      <Icon />
                      <span>{item.label}</span>
                      {count && !rail ? (
                        <Badge variant="count" className="ml-auto">
                          {count}
                        </Badge>
                      ) : null}
                    </SidebarMenuButton>
                  </SidebarMenuItem>
                );
              })}
            </SidebarMenu>
          ) : null}
        </SidebarGroupContent>
      </SidebarGroup>
    );
  });
}

/** NG9: the user's name as a button, with Profile and Sign out in its menu. */
function UserMenu({ name, profile }: { name: string; profile: boolean }) {
  return (
    <DropdownMenu>
      <DropdownMenuTrigger
        render={
          <Button variant="ghost" size="sm">
            <span className="max-w-48 truncate">{name}</span>
            <ChevronDownIcon />
          </Button>
        }
      />
      <DropdownMenuContent align="end" className="w-auto">
        {profile ? (
          <DropdownMenuLinkItem render={<Link to="/profile" />}>
            <UserRoundIcon />
            Profile
          </DropdownMenuLinkItem>
        ) : null}
        <DropdownMenuItem onClick={() => void startEndSession()}>
          <LogOutIcon />
          Sign out
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
