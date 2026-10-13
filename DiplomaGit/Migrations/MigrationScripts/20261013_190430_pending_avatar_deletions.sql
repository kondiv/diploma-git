CREATE TABLE pending_avatar_deletions (
    id uuid NOT NULL,
    avatar_key varchar(500) NOT NULL,
    created_at_utc timestamp with time zone NOT NULL,
    CONSTRAINT pk_pending_avatar_deletions PRIMARY KEY (id)
);

CREATE INDEX ix_pending_avatar_deletions_created_at_utc_id
    ON pending_avatar_deletions (created_at_utc, id);
