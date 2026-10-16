BEGIN;

CREATE TABLE IF NOT EXISTS styles
(
    id             uuid         NOT NULL,
    group_id       uuid         NULL,
    name           varchar(255) NOT NULL,
    padding        varchar(255) NULL,
    created_at_utc timestamp    NOT NULL,
    updated_at_utc timestamp    NOT NULL,
    CONSTRAINT pk_styles PRIMARY KEY (id),
    CONSTRAINT fk_styles_groups_group_id
    FOREIGN KEY (group_id) REFERENCES groups (id) ON DELETE CASCADE
    );


CREATE INDEX IF NOT EXISTS ix_styles_group_id
    ON styles (group_id);

CREATE INDEX IF NOT EXISTS ix_styles_name
    ON styles (name);

COMMIT;
