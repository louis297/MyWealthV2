import { FormActions } from "@/components/portal";
import { Button } from "@/components/ui/button";

export function PricingErrorGenerate(_props: { reportId: string; onQueued?: (executionId: string) => void }) {
  return (
    <form>
      <FormActions>
        <Button type="submit" size="sm" disabled>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
