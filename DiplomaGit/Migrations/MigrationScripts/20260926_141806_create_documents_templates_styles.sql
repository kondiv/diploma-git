BEGIN;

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

CREATE INDEX ix_document_styles_created_by_user_id ON document_styles (created_by_user_id);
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

CREATE INDEX ix_document_templates_created_by_user_id ON document_templates (created_by_user_id);
CREATE INDEX ix_document_templates_group_id ON document_templates (group_id);
CREATE INDEX ix_document_templates_style_id ON document_templates (style_id);

CREATE TABLE documents
(
    id                 uuid                     NOT NULL,
    title              varchar(200)             NOT NULL,
    created_by_user_id uuid                     NOT NULL,
    group_id           uuid,
    template_id        uuid                     NOT NULL,
    storage_key        text                     NOT NULL,
    created_at_utc     timestamp with time zone NOT NULL,
    updated_at_utc     timestamp with time zone NOT NULL,
    CONSTRAINT pk_documents PRIMARY KEY (id),
    CONSTRAINT ck_documents_title_not_blank CHECK (btrim(title) <> ''),
    CONSTRAINT ck_documents_storage_key
        CHECK (octet_length(storage_key) BETWEEN 1 AND 1024 AND btrim(storage_key) <> ''),
    CONSTRAINT fk_documents_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_documents_groups_group_id
        FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE RESTRICT,
    CONSTRAINT fk_documents_templates_template_id
        FOREIGN KEY (template_id) REFERENCES document_templates (id) ON DELETE RESTRICT
);

CREATE INDEX ix_documents_created_by_user_id ON documents (created_by_user_id);
CREATE INDEX ix_documents_group_id ON documents (group_id);
CREATE INDEX ix_documents_template_id ON documents (template_id);
CREATE UNIQUE INDEX ux_documents_storage_key ON documents (storage_key);

COMMIT;
