import { Link, useSearchParams } from "react-router";
import { recordLinkClass } from "@/components/portal";

/** The Account in the address, and the address without it (adviser-portal-fund-tax FT4, FT5, FT13). */
export function useOneAccount() {
  const [params] = useSearchParams();
  const rest = new URLSearchParams(params);
  rest.delete("accountId");
  rest.delete("page");
  return { accountId: params.get("accountId") ?? "", withoutAccount: `?${rest.toString()}` };
}

/** What a page says over its table while the address names one Account, with the link that drops it. */
export function OneAccount({ words, all }: { words: string; all: string }) {
  const { accountId, withoutAccount } = useOneAccount();
  return accountId ? (
    <p className="text-sm">
      {`${words} `}
      <Link to={withoutAccount} className={recordLinkClass}>{all}</Link>
    </p>
  ) : null;
}
