import { useSearchParams } from "react-router";

/** The filters and the page of a list of a fund, in the address. A changed filter goes back to the first page. */
export function useListParams() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;

  function change(changes: Record<string, string>) {
    const updated = new URLSearchParams(params);
    for (const [name, value] of Object.entries({ page: "", ...changes })) {
      if (value) {
        updated.set(name, value);
      } else {
        updated.delete(name);
      }
    }
    setParams(updated);
  }

  return {
    page,
    value: (name: string) => params.get(name) ?? "",
    change,
    goTo: (next: number) => change({ page: String(next) }),
  };
}
