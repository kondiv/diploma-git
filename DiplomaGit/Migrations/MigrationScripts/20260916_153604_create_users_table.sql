BEGIN;

CREATE TABLE users
(
    id                  uuid                     NOT NULL,
    identity_issuer     varchar(500)             NOT NULL,
    identity_subject    varchar(255)             NOT NULL,
    username            varchar(255)             NOT NULL,
    display_name        varchar(200)             NOT NULL,
    email               varchar(320),
    normalized_email    varchar(320),
    email_verified      boolean                  NOT NULL,
    avatar_key          varchar(500),
    created_at_utc      timestamp with time zone NOT NULL,
    updated_at_utc      timestamp with time zone NOT NULL,
    CONSTRAINT pk_users PRIMARY KEY (id),
    CONSTRAINT ck_users_email_consistency
        CHECK (
            (email IS NULL AND normalized_email IS NULL AND email_verified = FALSE)
            OR (email IS NOT NULL AND normalized_email IS NOT NULL)
        )
);

CREATE UNIQUE INDEX ux_users_identity_issuer_identity_subject
    ON users (identity_issuer, identity_subject);

CREATE INDEX ix_users_username
    ON users (username);

CREATE INDEX ix_users_normalized_email
    ON users (normalized_email)
    WHERE normalized_email IS NOT NULL;

ALTER TABLE group_members
    ADD CONSTRAINT fk_group_members_users_user_id
        FOREIGN KEY (user_id)
        REFERENCES users (id)
        ON DELETE RESTRICT;

ALTER TABLE groups
    ADD CONSTRAINT fk_groups_users_created_by_user_id
        FOREIGN KEY (created_by_user_id)
        REFERENCES users (id)
        ON DELETE RESTRICT;

COMMIT;
