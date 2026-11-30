import { useAppSelector } from "@/app/hooks";
import { useGetTenantByCodeQuery } from "@/shared/api/api";

/**
 * adviser-portal-period-close "The Tenant item": the close date of the caller's Tenant. With `fresh` the page reads
 * the Tenant item again when it opens (CL15); the shell shares the same cache entry, so its copy follows. Without
 * `fresh` the copy the shell holds is used.
 */
export function useClosedThrough(fresh: boolean) {
  const tenantCode = useAppSelector((state) => state.session.currentUser?.tenantCode);
  const held = useAppSelector((state) => state.session.tenant);
  const query = useGetTenantByCodeQuery(tenantCode ?? "", {
    skip: !fresh || !tenantCode,
    refetchOnMountOrArgChange: true,
  });
  const tenant = (fresh ? query.data : undefined) ?? held;
  return {
    closedThrough: tenant?.closedThrough ?? null,
    loaded: tenant !== null && tenant !== undefined ? true : !fresh || query.isError || !tenantCode,
    refetch: () => {
      if (fresh && tenantCode) {
        void query.refetch();
      }
    },
  };
}
