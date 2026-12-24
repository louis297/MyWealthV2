import { type FormEvent, useState } from "react";
import { useAppDispatch, useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, FormActions, Muted, Page, PageHeading, RecordId, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { MyAdviserStatement } from "@/features/disclosure/MyAdviserStatement";
import { useUpdateMeMutation, useUpdateMePasswordMutation } from "@/features/profile/profileApi";
import { roles } from "@/features/session/roles";
import { startLogin } from "@/features/session/session";
import { clearSession } from "@/features/session/sessionSlice";
import { personStatusTone } from "@/shared/status/personStatus";

export function ProfilePage() {
  const me = useAppSelector((state) => state.session.currentUser);
  const dispatch = useAppDispatch();
  const [name, setName] = useState(me?.name ?? "");
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [updateMe] = useUpdateMeMutation();
  const [updateMePassword] = useUpdateMePasswordMutation();

  if (!me) {
    return <Muted>Loading session…</Muted>;
  }

  const profile = me;

  async function onSaveName(event: FormEvent) {
    event.preventDefault();
    await updateMe({ name: name.trim(), rowVersion: profile.rowVersion }).unwrap();
  }

  async function onChangePassword(event: FormEvent) {
    event.preventDefault();
    await updateMePassword({ currentPassword, newPassword }).unwrap();
    dispatch(clearSession());
    startLogin();
  }

  return (
    <Page className="max-w-lg">
      <PageHeading title="Profile" />
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Email">{profile.email}</DetailItem>
            <DetailItem label="Role">{profile.role}</DetailItem>
            <DetailItem label="Status">
              <StatusBadge status={profile.status} tone={personStatusTone(profile.status)} />
            </DetailItem>
            <DetailItem label="Tenant">{profile.tenantCode ?? "—"}</DetailItem>
            <DetailItem label="Id">
              <RecordId id={profile.id} />
            </DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      {profile.role === roles.adviser ? <MyAdviserStatement /> : null}
      <Card>
        <CardHeader>
          <CardTitle>Name</CardTitle>
        </CardHeader>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSaveName(event)}>
            <TextField
              id="profile-name"
              width="long"
              label="Name"
              value={name}
              maxLength={200}
              onChange={(event) => setName(event.target.value)}
            />
            <FormActions>
              <Button type="submit">Save name</Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Password</CardTitle>
        </CardHeader>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onChangePassword(event)}>
            <TextField
              id="profile-current-password"
              width="long"
              label="Current password"
              type="password"
              value={currentPassword}
              onChange={(event) => setCurrentPassword(event.target.value)}
            />
            <TextField
              id="profile-new-password"
              width="long"
              label="New password"
              type="password"
              minLength={8}
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
            />
            <FormActions>
              <Button type="submit">Change password</Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Page>
  );
}
