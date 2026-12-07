CREATE TABLE users (
    id            BIGSERIAL PRIMARY KEY,
    login         TEXT NOT NULL,
    password_hash TEXT NOT NULL,
    role          TEXT NOT NULL CHECK (role IN ('ADMIN', 'VIEWER')),
    CONSTRAINT users_login_key UNIQUE (login)
);

CREATE TABLE employees (
    id              BIGSERIAL PRIMARY KEY,
    registry_number TEXT    NOT NULL,
    registry_key    TEXT    NOT NULL,
    rcp_card_number TEXT,
    rcp_key         TEXT,
    first_name      TEXT    NOT NULL CHECK (btrim(first_name) <> ''),
    last_name       TEXT    NOT NULL CHECK (btrim(last_name) <> ''),
    active          BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT employees_registry_key_key UNIQUE (registry_key),
    CONSTRAINT employees_rcp_key_key UNIQUE (rcp_key)
);

CREATE TABLE realizations (
    id          BIGSERIAL PRIMARY KEY,
    employee_id BIGINT NOT NULL REFERENCES employees (id),
    work_date   DATE   NOT NULL,
    plan_from   TIME   NOT NULL,
    plan_to     TIME   NOT NULL,
    actual_from TIME,
    actual_to   TIME,
    comment     TEXT   NOT NULL DEFAULT '',
    CONSTRAINT realizations_employee_date_key UNIQUE (employee_id, work_date),
    CONSTRAINT realizations_plan_order CHECK (plan_to > plan_from),
    CONSTRAINT realizations_actual_pair CHECK ((actual_from IS NULL) = (actual_to IS NULL)),
    CONSTRAINT realizations_actual_order CHECK (actual_to > actual_from)
);

CREATE TABLE imports (
    id            BIGSERIAL PRIMARY KEY,
    kind          TEXT        NOT NULL CHECK (kind IN ('REALIZATIONS', 'WORK_TIME')),
    file_name     TEXT        NOT NULL,
    user_login    TEXT        NOT NULL,
    created_at    TIMESTAMPTZ NOT NULL,
    total_count   INT         NOT NULL,
    ok_count      INT         NOT NULL,
    error_count   INT         NOT NULL,
    skipped_count INT         NOT NULL
);

CREATE TABLE import_rows (
    import_id BIGINT NOT NULL REFERENCES imports (id) ON DELETE CASCADE,
    line      INT    NOT NULL,
    raw       TEXT   NOT NULL,
    status    TEXT   NOT NULL,
    message   TEXT   NOT NULL,
    PRIMARY KEY (import_id, line)
);
