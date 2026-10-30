ALTER TABLE document_comments
    ADD COLUMN deleted_at_utc timestamptz;

CREATE INDEX ix_document_comments_author ON document_comments(author_user_id);
CREATE INDEX ix_document_comments_resolver ON document_comments(resolved_by_user_id);
