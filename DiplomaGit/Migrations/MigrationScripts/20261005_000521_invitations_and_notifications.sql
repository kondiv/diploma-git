-- Enum names are validated by the domain; remove catalog checks from existing group tables.
-- Keep foreign keys, uniqueness, manager cardinality and other integrity constraints.
ALTER TABLE groups DROP CONSTRAINT IF EXISTS ck_groups_status;
ALTER TABLE group_members DROP CONSTRAINT IF EXISTS ck_group_members_role;

CREATE TABLE group_invitations (
    id uuid CONSTRAINT pk_group_invitations PRIMARY KEY,
    group_id uuid NOT NULL CONSTRAINT fk_group_invitations_group REFERENCES groups(id) ON DELETE CASCADE,
    created_by_user_id uuid NOT NULL CONSTRAINT fk_group_invitations_sender REFERENCES users(id) ON DELETE RESTRICT,
    recipient_user_id uuid CONSTRAINT fk_group_invitations_recipient REFERENCES users(id) ON DELETE RESTRICT,
    email varchar(320) NOT NULL,
    normalized_email varchar(320) NOT NULL,
    status varchar(20) NOT NULL,
    lifetime integer,
    created_at_utc timestamptz NOT NULL,
    updated_at_utc timestamptz NOT NULL,
    expires_at_utc timestamptz,
    CONSTRAINT ck_group_invitations_lifetime CHECK (lifetime IS NULL OR lifetime BETWEEN 1 AND 30),
    CONSTRAINT ck_group_invitations_expiry CHECK ((lifetime IS NULL AND expires_at_utc IS NULL) OR (lifetime IS NOT NULL AND expires_at_utc IS NOT NULL AND expires_at_utc > created_at_utc)),
    CONSTRAINT ck_group_invitations_response_recipient CHECK (status NOT IN ('Accepted','Rejected') OR recipient_user_id IS NOT NULL)
);
CREATE UNIQUE INDEX ux_group_invitations_pending_email ON group_invitations(group_id, normalized_email) WHERE status = 'Pending';
CREATE INDEX ix_group_invitations_email ON group_invitations(normalized_email);
CREATE INDEX ix_group_invitations_sender ON group_invitations(created_by_user_id);
CREATE INDEX ix_group_invitations_recipient ON group_invitations(recipient_user_id);
CREATE INDEX ix_group_invitations_expiry ON group_invitations(expires_at_utc) WHERE status = 'Pending' AND expires_at_utc IS NOT NULL;
CREATE TABLE notifications (
    id uuid CONSTRAINT pk_notifications PRIMARY KEY,
    user_id uuid NOT NULL CONSTRAINT fk_notifications_user REFERENCES users(id) ON DELETE CASCADE,
    type varchar(80) NOT NULL,
    reference_id uuid NOT NULL,
    title varchar(300) NOT NULL,
    created_at_utc timestamptz NOT NULL,
    updated_at_utc timestamptz NOT NULL,
    read_at_utc timestamptz,
    pending_delivery boolean NOT NULL
);
CREATE UNIQUE INDEX ux_notifications_reference ON notifications(user_id, type, reference_id);
CREATE INDEX ix_notifications_user_created ON notifications(user_id, created_at_utc);
CREATE INDEX ix_notifications_pending_delivery ON notifications(pending_delivery) WHERE pending_delivery = TRUE;
