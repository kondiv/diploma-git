BEGIN;

CREATE TABLE IF NOT EXISTS groups
(
    id         uuid                     NOT NULL,
    name       varchar(200)             NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_groups PRIMARY KEY (id)
    );

CREATE TABLE IF NOT EXISTS group_members
(
    id       uuid        NOT NULL,
    group_id uuid        NOT NULL,
    user_id  uuid        NOT NULL,
    role     varchar(20) NOT NULL,
    CONSTRAINT pk_group_members PRIMARY KEY (id),
    CONSTRAINT fk_group_members_groups_group_id
    FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE CASCADE,
    CONSTRAINT ck_group_members_role
    CHECK (role IN ('Member', 'Manager', 'Reviewer'))
    );

CREATE INDEX IF NOT EXISTS ix_groups_name
    ON groups (name);

CREATE UNIQUE INDEX IF NOT EXISTS ux_group_members_group_id_user_id
    ON group_members (group_id, user_id);

CREATE INDEX IF NOT EXISTS ix_group_members_user_id
    ON group_members (user_id);

COMMIT;