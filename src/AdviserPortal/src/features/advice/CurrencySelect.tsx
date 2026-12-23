import { SelectField } from "@/components/portal";
import { SelectItem } from "@/components/ui/select";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";

export function CurrencySelect({ id, label, value, onChange }: { id: string; label: string; value: string; onChange: (value: string) => void }) {
  const currencies = useGetCurrenciesQuery();
  // A currency that is no longer enabled stays on the row that was read with it; the server says so at the save.
  const codes = [...new Set([...(currencies.data ?? []).map((currency) => currency.code), ...(value ? [value] : [])])].sort();
  return (
    <SelectField id={id} width="short" label={label} value={value} onChange={(event) => onChange(event.target.value)}>
      {codes.map((code) => (
        <SelectItem key={code} value={code}>
          {code}
        </SelectItem>
      ))}
    </SelectField>
  );
}
