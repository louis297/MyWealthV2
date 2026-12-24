import { ErrorNotice } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";

/**
 * adviser-portal-advice AV7, adviser-portal-advice-records AR15: another person saved the document while this form was open.
 * The form saves nothing until the person has chosen: a save with the row version of the other one, and no word of it, would
 * remove what the other person wrote.
 */
export function SavedByAnother({
  read,
  onLoad,
  onKeep,
}: {
  /** The read of what the other person saved. */
  read: { isFetching: boolean; isError: boolean; refetch: () => unknown };
  onLoad: () => void;
  onKeep: () => void;
}) {
  return (
    <Alert>
      <AlertDescription className="flex flex-col gap-2 [&_p:not(:last-child)]:mb-0">
        <p>
          Someone saved this while you were writing, so yours is not saved. Load what they saved and lose what you typed, or
          keep yours: the next save then replaces theirs.
        </p>
        {read.isError && !read.isFetching ? (
          <>
            <ErrorNotice>What they saved could not be read.</ErrorNotice>
            <div>
              <Button type="button" variant="outline" size="sm" onClick={() => void read.refetch()}>
                Read it again
              </Button>
            </div>
          </>
        ) : (
          <div className="flex flex-wrap gap-2">
            <Button type="button" variant="outline" size="sm" disabled={read.isFetching} onClick={onLoad}>
              Load what they saved
            </Button>
            <Button type="button" variant="outline" size="sm" disabled={read.isFetching} onClick={onKeep}>
              Keep mine
            </Button>
          </div>
        )}
      </AlertDescription>
    </Alert>
  );
}
