-- Personal document discussions also use the durable invalidation outbox.
ALTER TABLE state_changes ALTER COLUMN group_id DROP NOT NULL;
ALTER TABLE state_changes ADD COLUMN document_id uuid NULL;
