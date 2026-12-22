import { useParams } from "react-router";
import { Page, PageHeading } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { useGetMyFactFindVersionQuery } from "@/features/advice/adviceApi";
import { NoAnswer, WhatYouToldUs } from "@/features/advice/adviceParts";

/** customer-portal-advice C119: what the Customer had told the firm when a piece of advice was given. */
export function FactFindVersionPage() {
  const { number = "" } = useParams();
  const { data: told, error } = useGetMyFactFindVersionQuery(number);

  if (!told || error) {
    return <NoAnswer error={error} />;
  }

  return (
    <Page>
      <PageHeading title="What you had told us when the advice was given" />
      <Card>
        <CardContent className="flex flex-col gap-5">
          <WhatYouToldUs told={told} />
        </CardContent>
      </Card>
    </Page>
  );
}
