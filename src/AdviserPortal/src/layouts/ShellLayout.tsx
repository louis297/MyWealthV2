import type { ReactNode } from "react";
import { LandmarkIcon, LogOutIcon, UserRoundIcon } from "lucide-react";
import { NavLink, Outlet, useLocation } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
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
  SidebarTrigger,
} from "@/components/ui/sidebar";
import { startEndSession } from "@/features/session/session";
import {
  canAccessProfile,
  canApproveInKindTransfers,
  canManageAdjustments,
  canManageCustodyMovements,
} from "@/features/session/roles";
import { useGetCustodyMovementsQuery } from "@/features/custodyMovements/custodyMovementsApi";
import { useGetAdjustmentRequestsQuery } from "@/features/adjustmentRequests/adjustmentRequestsApi";
import { useGetInKindTransfersQuery } from "@/features/inKindTransfers/inKindTransfersApi";
import { ModeToggle } from "@/components/mode-toggle";
import { type NavCount, visibleNavGroups } from "@/layouts/navGroups";

export function ShellLayout({ children }: { children?: ReactNode }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const tenant = useAppSelector((state) => state.session.tenant);
  const firmName = tenant?.name;
  const { pathname } = useLocation();
  const role = me?.role;
  // D88: a TenantAdmin sees the transfers waiting for approval; D90: the custody movements in suspense.
  const waiting = useGetInKindTransfersQuery({ status: "Requested", pageSize: 1 }, { skip: !canApproveInKindTransfers(role) });
  const suspense = useGetCustodyMovementsQuery({ status: "Unmatched", pageSize: 1 }, { skip: !canManageCustodyMovements(role) });
  // adjustment-review D103: a TenantAdmin sees the adjustments waiting for approval.
  const adjustments = useGetAdjustmentRequestsQuery({ status: "Requested", pageSize: 1 }, { skip: !canManageAdjustments(role) });

  const counts: Record<NavCount, number | undefined> = {
    transfers: waiting.data?.totalCount,
    custodyMovements: suspense.data?.totalCount,
    adjustments: adjustments.data?.totalCount,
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
          {visibleNavGroups(role).map((group) => (
            <SidebarGroup key={group.id} role="group" aria-label={group.label}>
              <SidebarGroupLabel>{group.label}</SidebarGroupLabel>
              <SidebarGroupContent>
                <SidebarMenu>
                  {group.items.map((item) => {
                    const Icon = item.icon;
                    const count = item.count ? counts[item.count] : undefined;
                    return (
                      <SidebarMenuItem key={item.to}>
                        <SidebarMenuButton
                          render={<NavLink to={item.to} />}
                          isActive={isNavActive(pathname, item.to)}
                          tooltip={item.label}
                        >
                          <Icon />
                          <span>{item.label}</span>
                          {count ? (
                            <Badge variant="count" className="ml-auto group-data-[collapsible=icon]:hidden">
                              {count}
                            </Badge>
                          ) : null}
                        </SidebarMenuButton>
                      </SidebarMenuItem>
                    );
                  })}
                </SidebarMenu>
              </SidebarGroupContent>
            </SidebarGroup>
          ))}
          {canAccessProfile(role) ? (
            <SidebarGroup>
              <SidebarGroupContent>
                <SidebarMenu>
                  <SidebarMenuItem>
                    <SidebarMenuButton
                      render={<NavLink to="/profile" />}
                      isActive={isNavActive(pathname, "/profile")}
                      tooltip="Profile"
                    >
                      <UserRoundIcon />
                      <span>Profile</span>
                    </SidebarMenuButton>
                  </SidebarMenuItem>
                </SidebarMenu>
              </SidebarGroupContent>
            </SidebarGroup>
          ) : null}
        </SidebarContent>
        <SidebarRail />
      </Sidebar>
      <SidebarInset>
        <header className="flex min-h-14 shrink-0 flex-wrap items-center gap-2 border-b px-4 py-2">
          <SidebarTrigger />
          <Separator orientation="vertical" className="h-4" />
          {firmName ? <span className="text-sm font-medium">{firmName}</span> : null}
          {me?.tenantCode ? (
            <span className="text-sm text-muted-foreground">{me.tenantCode}</span>
          ) : null}
          <div className="ml-auto flex flex-wrap items-center gap-2">
            {me?.name ? <span className="text-sm">{me.name}</span> : null}
            {me?.role ? <Badge variant="secondary">{me.role}</Badge> : null}
            <ModeToggle />
            <Button variant="outline" size="sm" onClick={() => void startEndSession()}>
              <LogOutIcon />
              Sign out
            </Button>
          </div>
        </header>
        <div className="flex flex-1 flex-col p-4">{children ?? <Outlet />}</div>
      </SidebarInset>
    </SidebarProvider>
  );
}

function isNavActive(pathname: string, to: string) {
  return pathname === to || pathname.startsWith(`${to}/`);
}
