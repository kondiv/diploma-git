BEGIN;

DO
$$
BEGIN
    IF EXISTS (
        SELECT g.id
        FROM groups AS g
        LEFT JOIN group_members AS gm
            ON gm.group_id = g.id
           AND gm.role = 'Manager'
        GROUP BY g.id
        HAVING COUNT(gm.id) <> 1
    ) THEN
        RAISE EXCEPTION
            'Cannot backfill group creator and administrator: every existing group must have exactly one Manager';
    END IF;

    IF EXISTS (
        SELECT group_id
        FROM group_members
        GROUP BY group_id
        HAVING COUNT(*) > 5
    ) THEN
        RAISE EXCEPTION
            'Cannot apply the five-member limit: an existing group contains more than five members';
    END IF;
END;
$$;

ALTER TABLE groups
    ADD COLUMN created_by_user_id uuid,
    ADD COLUMN admin_user_id uuid,
    ADD COLUMN pending_admin_user_id uuid,
    ADD COLUMN members_can_view_documents boolean NOT NULL DEFAULT FALSE,
    ADD COLUMN status varchar(20) NOT NULL DEFAULT 'Active';

UPDATE groups AS g
SET created_by_user_id = gm.user_id,
    admin_user_id = gm.user_id
FROM group_members AS gm
WHERE gm.group_id = g.id
  AND gm.role = 'Manager';

UPDATE group_members AS gm
SET role = 'Member'
FROM groups AS g
WHERE gm.group_id = g.id
  AND gm.user_id = g.admin_user_id;

ALTER TABLE groups
    ALTER COLUMN created_by_user_id SET NOT NULL,
    ALTER COLUMN admin_user_id SET NOT NULL,
    ALTER COLUMN created_at_utc TYPE timestamp with time zone
        USING created_at_utc AT TIME ZONE 'UTC',
    ALTER COLUMN updated_at_utc TYPE timestamp with time zone
        USING updated_at_utc AT TIME ZONE 'UTC',
    ADD CONSTRAINT ck_groups_status
        CHECK (status IN ('Active', 'Deleting', 'DeletionFailed')),
    ADD CONSTRAINT ck_groups_pending_admin_differs
        CHECK (pending_admin_user_id IS NULL OR pending_admin_user_id <> admin_user_id);

CREATE INDEX ix_groups_admin_user_id
    ON groups (admin_user_id);

CREATE INDEX ix_groups_pending_admin_user_id
    ON groups (pending_admin_user_id);

CREATE UNIQUE INDEX ux_group_members_group_id_manager
    ON group_members (group_id)
    WHERE role = 'Manager';

ALTER TABLE groups
    ADD CONSTRAINT fk_groups_admin_group_member
        FOREIGN KEY (id, admin_user_id)
        REFERENCES group_members (group_id, user_id)
        DEFERRABLE INITIALLY DEFERRED,
    ADD CONSTRAINT fk_groups_pending_admin_group_member
        FOREIGN KEY (id, pending_admin_user_id)
        REFERENCES group_members (group_id, user_id)
        DEFERRABLE INITIALLY DEFERRED;

COMMIT;
