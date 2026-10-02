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
CREATE INDEX ix_users_username ON users (username);
CREATE INDEX ix_users_normalized_email
    ON users (normalized_email)
    WHERE normalized_email IS NOT NULL;

CREATE TABLE groups
(
    id                         uuid                     NOT NULL,
    name                       varchar(200)             NOT NULL,
    created_by_user_id         uuid                     NOT NULL,
    admin_user_id              uuid                     NOT NULL,
    pending_admin_user_id      uuid,
    members_can_view_documents boolean                  NOT NULL DEFAULT FALSE,
    status                     varchar(20)              NOT NULL DEFAULT 'Active',
    created_at_utc             timestamp with time zone NOT NULL,
    updated_at_utc             timestamp with time zone NOT NULL,
    CONSTRAINT pk_groups PRIMARY KEY (id),
    CONSTRAINT ck_groups_status
        CHECK (status IN ('Active', 'Deleting', 'DeletionFailed')),
    CONSTRAINT ck_groups_pending_admin_differs
        CHECK (pending_admin_user_id IS NULL OR pending_admin_user_id <> admin_user_id),
    CONSTRAINT fk_groups_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE INDEX ix_groups_name ON groups (name);
CREATE INDEX ix_groups_admin_user_id ON groups (admin_user_id);
CREATE INDEX ix_groups_pending_admin_user_id ON groups (pending_admin_user_id);

CREATE TABLE group_members
(
    id       uuid        NOT NULL,
    group_id uuid        NOT NULL,
    user_id  uuid        NOT NULL,
    role     varchar(20) NOT NULL,
    CONSTRAINT pk_group_members PRIMARY KEY (id),
    CONSTRAINT ck_group_members_role
        CHECK (role IN ('Member', 'Manager', 'Reviewer')),
    CONSTRAINT fk_group_members_groups_group_id
        FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE CASCADE,
    CONSTRAINT fk_group_members_users_user_id
        FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ux_group_members_group_id_user_id
    ON group_members (group_id, user_id);
CREATE UNIQUE INDEX ux_group_members_group_id_manager
    ON group_members (group_id)
    WHERE role = 'Manager';
CREATE INDEX ix_group_members_user_id ON group_members (user_id);

ALTER TABLE groups
    ADD CONSTRAINT fk_groups_admin_group_member
        FOREIGN KEY (id, admin_user_id)
        REFERENCES group_members (group_id, user_id)
        DEFERRABLE INITIALLY DEFERRED,
    ADD CONSTRAINT fk_groups_pending_admin_group_member
        FOREIGN KEY (id, pending_admin_user_id)
        REFERENCES group_members (group_id, user_id)
        DEFERRABLE INITIALLY DEFERRED;

CREATE TABLE styles
(
    id             uuid                     NOT NULL,
    group_id       uuid,
    name           varchar(255)             NOT NULL,
    padding        varchar(255),
    created_at_utc timestamp                NOT NULL,
    updated_at_utc timestamp                NOT NULL,
    CONSTRAINT pk_styles PRIMARY KEY (id),
    CONSTRAINT fk_styles_groups_group_id
        FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE CASCADE
);

CREATE INDEX ix_styles_group_id ON styles (group_id);
CREATE INDEX ix_styles_name ON styles (name);

CREATE TABLE document_styles
(
    id                 uuid                     NOT NULL,
    name               varchar(200)             NOT NULL,
    created_by_user_id uuid,
    group_id           uuid,
    formatting         jsonb                    NOT NULL,
    created_at_utc     timestamp with time zone NOT NULL,
    updated_at_utc     timestamp with time zone NOT NULL,
    CONSTRAINT pk_document_styles PRIMARY KEY (id),
    CONSTRAINT ck_document_styles_scope
        CHECK (group_id IS NULL OR created_by_user_id IS NOT NULL),
    CONSTRAINT ck_document_styles_name_not_blank CHECK (btrim(name) <> ''),
    CONSTRAINT ck_document_styles_formatting_object CHECK (jsonb_typeof(formatting) = 'object'),
    CONSTRAINT fk_document_styles_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_styles_groups_group_id
        FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE RESTRICT
);

CREATE INDEX ix_document_styles_created_by_user_id
    ON document_styles (created_by_user_id);
CREATE INDEX ix_document_styles_group_id ON document_styles (group_id);

CREATE TABLE document_templates
(
    id                 uuid                     NOT NULL,
    name               varchar(200)             NOT NULL,
    created_by_user_id uuid,
    group_id           uuid,
    style_id           uuid                     NOT NULL,
    structure          jsonb                    NOT NULL,
    created_at_utc     timestamp with time zone NOT NULL,
    updated_at_utc     timestamp with time zone NOT NULL,
    CONSTRAINT pk_document_templates PRIMARY KEY (id),
    CONSTRAINT ck_document_templates_scope
        CHECK (group_id IS NULL OR created_by_user_id IS NOT NULL),
    CONSTRAINT ck_document_templates_name_not_blank CHECK (btrim(name) <> ''),
    CONSTRAINT ck_document_templates_structure_object CHECK (jsonb_typeof(structure) = 'object'),
    CONSTRAINT fk_document_templates_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_templates_groups_group_id
        FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_templates_styles_style_id
        FOREIGN KEY (style_id) REFERENCES document_styles (id) ON DELETE RESTRICT
);

CREATE INDEX ix_document_templates_created_by_user_id
    ON document_templates (created_by_user_id);
CREATE INDEX ix_document_templates_group_id ON document_templates (group_id);
CREATE INDEX ix_document_templates_style_id ON document_templates (style_id);

CREATE TABLE documents
(
    id                 uuid                     NOT NULL,
    title              varchar(200)             NOT NULL,
    created_by_user_id uuid                     NOT NULL,
    group_id           uuid,
    template_id        uuid,
    style_id           uuid,
    storage_key        text,
    content            jsonb                    NOT NULL DEFAULT '{}'::jsonb,
    created_at_utc     timestamp with time zone NOT NULL,
    updated_at_utc     timestamp with time zone NOT NULL,
    CONSTRAINT pk_documents PRIMARY KEY (id),
    CONSTRAINT ck_documents_title_not_blank CHECK (btrim(title) <> ''),
    CONSTRAINT ck_documents_storage_key
        CHECK (
            storage_key IS NULL
            OR (octet_length(storage_key) BETWEEN 1 AND 1024 AND btrim(storage_key) <> '')
        ),
    CONSTRAINT ck_documents_content_object CHECK (jsonb_typeof(content) = 'object'),
    CONSTRAINT fk_documents_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_documents_groups_group_id
        FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE RESTRICT,
    CONSTRAINT fk_documents_templates_template_id
        FOREIGN KEY (template_id) REFERENCES document_templates (id) ON DELETE RESTRICT,
    CONSTRAINT fk_documents_styles_style_id
        FOREIGN KEY (style_id) REFERENCES document_styles (id) ON DELETE RESTRICT
);

CREATE INDEX ix_documents_created_by_user_id ON documents (created_by_user_id);
CREATE INDEX ix_documents_group_id ON documents (group_id);
CREATE INDEX ix_documents_template_id ON documents (template_id);
CREATE INDEX ix_documents_style_id ON documents (style_id);
CREATE UNIQUE INDEX ux_documents_storage_key
    ON documents (storage_key)
    WHERE storage_key IS NOT NULL;

CREATE TABLE document_access_requests
(
    id                   uuid                     NOT NULL,
    document_id          uuid                     NOT NULL,
    requested_by_user_id uuid                     NOT NULL,
    recipient_user_id    uuid                     NOT NULL,
    permission           varchar(32)              NOT NULL,
    status               varchar(32)              NOT NULL,
    created_at_utc       timestamp with time zone NOT NULL,
    resolved_at_utc      timestamp with time zone,
    CONSTRAINT pk_document_access_requests PRIMARY KEY (id),
    CONSTRAINT ck_document_access_requests_users_differ
        CHECK (requested_by_user_id <> recipient_user_id),
    CONSTRAINT ck_document_access_requests_permission
        CHECK (permission IN ('View', 'Edit', 'ManageGit')),
    CONSTRAINT ck_document_access_requests_status
        CHECK (status IN ('Pending', 'Accepted', 'Rejected')),
    CONSTRAINT fk_document_access_requests_documents_document_id
        FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE,
    CONSTRAINT fk_document_access_requests_users_requested_by_user_id
        FOREIGN KEY (requested_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_access_requests_users_recipient_user_id
        FOREIGN KEY (recipient_user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE INDEX ix_document_access_requests_document_id
    ON document_access_requests (document_id);
CREATE INDEX ix_document_access_requests_recipient_user_id
    ON document_access_requests (recipient_user_id);
CREATE INDEX ix_document_access_requests_requested_by_user_id
    ON document_access_requests (requested_by_user_id);
CREATE UNIQUE INDEX ux_document_access_requests_pending
    ON document_access_requests (document_id, recipient_user_id, permission)
    WHERE status = 'Pending';

CREATE TABLE user_access
(
    user_id        uuid                     NOT NULL,
    document_id    uuid                     NOT NULL,
    can_view       boolean                  NOT NULL,
    can_comment    boolean                  NOT NULL DEFAULT FALSE,
    can_edit       boolean                  NOT NULL,
    can_manage_git boolean                  NOT NULL,
    created_at_utc timestamp with time zone NOT NULL,
    updated_at_utc timestamp with time zone NOT NULL,
    CONSTRAINT pk_user_access PRIMARY KEY (user_id, document_id),
    CONSTRAINT ck_user_access_at_least_one_permission
        CHECK (can_view OR can_comment OR can_edit OR can_manage_git),
    CONSTRAINT ck_user_access_comment_requires_view
        CHECK (NOT can_comment OR can_view),
    CONSTRAINT ck_user_access_edit_requires_comment
        CHECK (NOT can_edit OR can_comment),
    CONSTRAINT ck_user_access_git_requires_edit
        CHECK (NOT can_manage_git OR can_edit),
    CONSTRAINT fk_user_access_users_user_id
        FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_user_access_documents_document_id
        FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE
);

CREATE INDEX ix_user_access_document_id ON user_access (document_id);

CREATE TABLE document_share_links
(
    id                 uuid                     NOT NULL,
    document_id        uuid                     NOT NULL,
    created_by_user_id uuid                     NOT NULL,
    token_hash         varchar(64)              NOT NULL,
    permission         varchar(32)              NOT NULL,
    expires_at_utc     timestamp with time zone NOT NULL,
    claimed_by_user_id uuid,
    claimed_at_utc     timestamp with time zone,
    created_at_utc     timestamp with time zone NOT NULL,
    CONSTRAINT pk_document_share_links PRIMARY KEY (id),
    CONSTRAINT ck_document_share_links_token_hash_not_blank
        CHECK (length(btrim(token_hash)) > 0),
    CONSTRAINT ck_document_share_links_permission
        CHECK (permission IN ('View', 'Comment', 'Edit', 'ManageGit')),
    CONSTRAINT ck_document_share_links_claim_state
        CHECK ((claimed_by_user_id IS NULL) = (claimed_at_utc IS NULL)),
    CONSTRAINT fk_document_share_links_documents_document_id
        FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE,
    CONSTRAINT fk_document_share_links_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_share_links_users_claimed_by_user_id
        FOREIGN KEY (claimed_by_user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ux_document_share_links_token_hash
    ON document_share_links (token_hash);
CREATE INDEX ix_document_share_links_document_id
    ON document_share_links (document_id);
CREATE INDEX ix_document_share_links_created_by_user_id
    ON document_share_links (created_by_user_id);
CREATE INDEX ix_document_share_links_claimed_by_user_id
    ON document_share_links (claimed_by_user_id);

COMMIT;
