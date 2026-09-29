BEGIN;

ALTER TABLE documents
    ALTER COLUMN template_id DROP NOT NULL,
    ALTER COLUMN storage_key DROP NOT NULL,
    ADD COLUMN style_id uuid,
    ADD COLUMN content jsonb NOT NULL DEFAULT '{}'::jsonb;

UPDATE documents AS document
SET style_id = template.style_id
FROM document_templates AS template
WHERE document.template_id = template.id;

ALTER TABLE documents
    ADD CONSTRAINT ck_documents_content_object
        CHECK (jsonb_typeof(content) = 'object'),
    ADD CONSTRAINT fk_documents_styles_style_id
        FOREIGN KEY (style_id) REFERENCES document_styles (id) ON DELETE RESTRICT;

CREATE INDEX ix_documents_style_id ON documents (style_id);

DROP INDEX ux_documents_storage_key;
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

COMMIT;
