CREATE TABLE state_changes (
    id uuid NOT NULL CONSTRAINT pk_state_changes PRIMARY KEY,
    group_id uuid NOT NULL,
    invitation_id uuid NULL,
    kind varchar(32) NOT NULL,
    recipients uuid[] NOT NULL,
    created_at_utc timestamptz NOT NULL,
    due_at_utc timestamptz NOT NULL
);
CREATE INDEX ix_state_changes_due ON state_changes (due_at_utc, id);

-- Existing invitations must also become stale in connected clients at their deadline.
INSERT INTO state_changes (id, group_id, invitation_id, kind, recipients, created_at_utc, due_at_utc)
SELECT id, group_id, id, 'Invitation', ARRAY[]::uuid[], CURRENT_TIMESTAMP, expires_at_utc
FROM group_invitations
WHERE status = 'Pending' AND expires_at_utc IS NOT NULL;
