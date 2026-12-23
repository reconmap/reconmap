DROP VIEW IF EXISTS finding_template;
DROP VIEW IF EXISTS project_template;
DROP VIEW IF EXISTS user_info;
DROP TABLE IF EXISTS user_api_token CASCADE;
DROP TABLE IF EXISTS job CASCADE;
DROP TABLE IF EXISTS runner CASCADE;
DROP TABLE IF EXISTS notification CASCADE;
DROP TABLE IF EXISTS comment CASCADE;
DROP TABLE IF EXISTS ai_usage CASCADE;
DROP TABLE IF EXISTS ai_provider_settings CASCADE;
DROP TABLE IF EXISTS ai_settings CASCADE;
DROP TABLE IF EXISTS mail_settings CASCADE;
DROP TABLE IF EXISTS custom_field CASCADE;
DROP TABLE IF EXISTS report CASCADE;
DROP TABLE IF EXISTS scan_run_task CASCADE;
DROP TABLE IF EXISTS scan_run CASCADE;
DROP TABLE IF EXISTS command_schedule CASCADE;
DROP TABLE IF EXISTS task CASCADE;
DROP TABLE IF EXISTS finding CASCADE;
DROP TABLE IF EXISTS finding_category CASCADE;
DROP TABLE IF EXISTS project_repository CASCADE;
DROP TABLE IF EXISTS asset CASCADE;
DROP TABLE IF EXISTS project_user CASCADE;
DROP TABLE IF EXISTS vault CASCADE;
DROP TABLE IF EXISTS audit_log CASCADE;
DROP TABLE IF EXISTS azure_devops_integration CASCADE;
DROP TABLE IF EXISTS jira_integration CASCADE;
DROP TABLE IF EXISTS webhook CASCADE;
DROP TABLE IF EXISTS contact CASCADE;
DROP TABLE IF EXISTS project CASCADE;
DROP TABLE IF EXISTS project_category CASCADE;
DROP TABLE IF EXISTS organisation CASCADE;
DROP TABLE IF EXISTS attachment CASCADE;
DROP TABLE IF EXISTS "user" CASCADE;

-- 1. user
CREATE TABLE "user"
(
    id          SERIAL PRIMARY KEY,
    subject_id  VARCHAR(40)   NOT NULL UNIQUE,
    role        VARCHAR(20)   NULL,
    short_bio   VARCHAR(1000) NULL,
    preferences JSONB         NULL
);

-- 2. attachment
CREATE TABLE attachment
(
    id               SERIAL PRIMARY KEY,
    created_at  TIMESTAMPTZ             NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_by_id    INT                                                                             NULL,
    updated_at  TIMESTAMPTZ             NULL,
    parent_type      VARCHAR(20) NOT NULL,
    parent_id        UUID                                                                            NOT NULL,
    client_file_name VARCHAR(200)                                                                             NOT NULL,
    file_name        VARCHAR(200)                                                                             NOT NULL,
    file_size        INT                                                                             NOT NULL,
    file_mimetype    VARCHAR(200)                                                                             NULL,
    file_hash        VARCHAR(128)                                                                           NOT NULL,
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION
);

-- 3. organisation
CREATE TABLE organisation
(
    id                       SERIAL PRIMARY KEY,
    created_at                TIMESTAMPTZ                         NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at                TIMESTAMPTZ                         NULL,
    created_by_id INT                        NULL,
    type                     VARCHAR(20) NOT NULL,
    name                     VARCHAR(80)                         NOT NULL UNIQUE,
    address                  VARCHAR(400)                        NULL,
    url                      VARCHAR(255)                        NULL,
    logo_attachment_id       INT                        NULL,
    small_logo_attachment_id INT                        NULL,
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION,
    FOREIGN KEY (logo_attachment_id) REFERENCES attachment (id) ON DELETE SET NULL,
    FOREIGN KEY (small_logo_attachment_id) REFERENCES attachment (id) ON DELETE SET NULL
);

-- 4. project_category
CREATE TABLE project_category
(
    id          SERIAL PRIMARY KEY,
    name        VARCHAR(200)  NOT NULL UNIQUE,
    description VARCHAR(2000) NULL
);

-- 5. project
CREATE TABLE project
(
    id                    UUID PRIMARY KEY DEFAULT uuidv7(),
    created_at             TIMESTAMPTZ                NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at             TIMESTAMPTZ                NULL,
    created_by_id           INT                        NULL,
    service_provider_id   INT                        NULL,
    client_id             INT                        NULL,
    category_id           INT                        NULL,
    is_template           BOOLEAN                    NOT NULL DEFAULT FALSE,
    name                  VARCHAR(200)               NOT NULL UNIQUE,
    description           VARCHAR(2000)              NULL,
    engagement_start_date DATE,
    engagement_end_date   DATE,
    archived              BOOLEAN                    NOT NULL DEFAULT FALSE,
    archived_at            TIMESTAMPTZ                NULL,
    external_id           VARCHAR(40)                NULL,
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION,
    CONSTRAINT project_fk_client_id FOREIGN KEY (client_id) REFERENCES organisation (id) ON DELETE SET NULL,
    CONSTRAINT project_fk_category_id FOREIGN KEY (category_id) REFERENCES project_category (id) ON DELETE SET NULL
);

-- 6. contact
CREATE TABLE contact
(
    id    SERIAL PRIMARY KEY,
    organisation_id INT             NOT NULL,
    type  VARCHAR(20) NOT NULL DEFAULT 'general',
    name  VARCHAR(200)                             NOT NULL,
    email VARCHAR(200)                             NOT NULL,
    phone VARCHAR(200)                             NULL,
    role  VARCHAR(200)                             NULL,
    FOREIGN KEY (organisation_id) REFERENCES organisation (id) ON DELETE CASCADE
);

-- 7. webhook
CREATE TABLE webhook
(
    id         SERIAL PRIMARY KEY,
    created_at TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ  NULL,
    name       VARCHAR(200) NOT NULL,
    url        VARCHAR(512) NOT NULL,
    secret     VARCHAR(100) NULL,
    is_enabled BOOLEAN      NOT NULL DEFAULT TRUE,
    events     VARCHAR(512) NOT NULL
);

-- 8. jira_integration
CREATE TABLE jira_integration
(
    id          SERIAL PRIMARY KEY,
    created_at  TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at  TIMESTAMPTZ  NULL,
    name        VARCHAR(200) NOT NULL,
    url         VARCHAR(512) NOT NULL,
    email       VARCHAR(200) NOT NULL,
    api_token   VARCHAR(512) NOT NULL,
    project_key VARCHAR(50)  NOT NULL,
    is_enabled  BOOLEAN      NOT NULL DEFAULT TRUE
);

-- 9. azure_devops_integration
CREATE TABLE azure_devops_integration
(
    id          SERIAL PRIMARY KEY,
    created_at  TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at  TIMESTAMPTZ  NULL,
    name        VARCHAR(200) NOT NULL,
    url         VARCHAR(512) NOT NULL,
    project_name       VARCHAR(200) NOT NULL,
    personal_access_token   VARCHAR(512) NOT NULL,
    is_enabled  BOOLEAN      NOT NULL DEFAULT TRUE
);

-- 10. audit_log
CREATE TABLE audit_log
(
    id         SERIAL PRIMARY KEY,
    created_at  TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_by_id INT NULL,
    user_agent VARCHAR(250) NULL,
    client_ip  BYTEA NOT NULL,
    action     VARCHAR(200) NOT NULL,
    object     VARCHAR(200) NOT NULL,
    context    JSONB         NULL,
    CONSTRAINT audit_log_fk_user_id FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE CASCADE
);

-- 12. project_user
CREATE TABLE project_user
(
    id         SERIAL PRIMARY KEY,
    created_at  TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    project_id UUID NOT NULL,
    user_id    INT NOT NULL,
    UNIQUE (project_id, user_id),
    FOREIGN KEY (project_id) REFERENCES project (id) ON DELETE CASCADE,
    FOREIGN KEY (user_id) REFERENCES "user" (id) ON DELETE CASCADE
);

-- 13. asset
-- Free-form node tree: structure comes from parent_id, meaning from the open-ended type and attributes.
CREATE TABLE asset
(
    id              UUID PRIMARY KEY DEFAULT uuidv7(),
    parent_id       UUID         NULL,
    project_id      UUID         NOT NULL,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at      TIMESTAMPTZ  NULL,
    first_seen_at   TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    last_seen_at    TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    name            VARCHAR(500) NOT NULL,
    type            VARCHAR(50)  NULL,
    source          VARCHAR(100) NULL,
    attributes      JSONB        NULL,
    tags            JSONB        NULL,
    scope           VARCHAR(20)  NOT NULL DEFAULT 'pending_review'
        CHECK (scope IN ('in_scope', 'out_of_scope', 'pending_review')),
    scope_note      TEXT         NULL,
    FOREIGN KEY (parent_id) REFERENCES asset (id) ON DELETE CASCADE,
    FOREIGN KEY (project_id) REFERENCES project (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX asset_project_parent_name_idx
    ON asset (project_id, COALESCE(parent_id, '00000000-0000-0000-0000-000000000000'::uuid), name);
CREATE INDEX asset_parent_id_idx ON asset (parent_id);

-- 13b. project_repository
CREATE TABLE project_repository
(
    id                  UUID PRIMARY KEY DEFAULT uuidv7(),
    project_id          UUID         NOT NULL,
    asset_id            UUID         NOT NULL,
    created_at          TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at          TIMESTAMPTZ  NULL,
    name                VARCHAR(200) NOT NULL,
    url                 VARCHAR(500) NOT NULL,
    default_branch      VARCHAR(200) NULL,
    provider            VARCHAR(20)  NOT NULL DEFAULT 'generic',
    auth_type           VARCHAR(20)  NOT NULL DEFAULT 'none',
    auth_username       VARCHAR(200) NULL,
    auth_token          TEXT         NULL,
    last_scanned_commit VARCHAR(64)  NULL,
    last_scanned_at     TIMESTAMPTZ  NULL,
    UNIQUE (project_id, url),
    FOREIGN KEY (project_id) REFERENCES project (id) ON DELETE CASCADE,
    FOREIGN KEY (asset_id) REFERENCES asset (id) ON DELETE CASCADE
);

-- 14. finding_category
CREATE TABLE finding_category
(
    id          SERIAL PRIMARY KEY,
    created_at   TIMESTAMPTZ   NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at   TIMESTAMPTZ   NULL,
    parent_id   INT  NULL,
    name        VARCHAR(200)  NOT NULL UNIQUE,
    description VARCHAR(2000) NULL,
    FOREIGN KEY (parent_id) REFERENCES finding_category (id) ON DELETE CASCADE
);

-- 15. finding
CREATE TABLE finding
(
    id                     UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    created_at              TIMESTAMPTZ                                                                                        NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at              TIMESTAMPTZ                                                                                        NULL,
    created_by_id            INT                                                                                       NULL,
    is_template            BOOLEAN                                                                                            NOT NULL DEFAULT FALSE,
    external_id            VARCHAR(50)                                                                                        NULL,
    project_id             UUID                                                                                      NULL,
    asset_id              UUID                                                                                      NULL,
    category_id            INT                                                                                       NULL,
    summary                VARCHAR(500)                                                                                       NOT NULL,
    description            TEXT                                                                                               NULL,
    external_refs          TEXT                                                                                               NULL,
    risk                   VARCHAR(20)                                                 NOT NULL,
    proof_of_concept       TEXT                                                                                               NULL,
    impact                 TEXT                                                                                               NULL,
    remediation            TEXT                                                                                               NULL,
    remediation_complexity VARCHAR(20)                                                          NULL,
    remediation_priority   VARCHAR(20)                                                                       NULL,
    cvss_vector          VARCHAR(150)                                                                                       NULL,
    cvss_score           DECIMAL(3, 1)                                                                                      NULL,
    status                 VARCHAR(20)                                                   NOT NULL DEFAULT 'open',
    substatus              VARCHAR(20) NULL     DEFAULT 'reported',
    tags                   JSONB                                                                                               NULL,
    custom_fields          JSONB                                                                                               NULL,
    ai_triage              TEXT                                                                                               NULL,
    UNIQUE (project_id, asset_id, summary),
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION,
    CONSTRAINT finding_fk_project_id FOREIGN KEY (project_id) REFERENCES project (id) ON DELETE CASCADE,
    FOREIGN KEY (asset_id) REFERENCES asset (id) ON DELETE SET NULL,
    FOREIGN KEY (category_id) REFERENCES finding_category (id) ON DELETE SET NULL
);

CREATE INDEX finding_created_at_idx ON finding (created_at DESC, id);

-- 16. task
CREATE TABLE task
(
    id                UUID PRIMARY KEY DEFAULT uuidv7(),
    project_id        UUID                                       NOT NULL,
    created_by_id       INT                                        NULL,
    assigned_to_id      INT                                        NULL,
    created_at         TIMESTAMPTZ                                         NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at         TIMESTAMPTZ                                         NULL,
    priority          VARCHAR(20) NOT NULL,
    summary           VARCHAR(200)                                        NOT NULL,
    description       VARCHAR(2000)                                       NULL,
    status            VARCHAR(20)                      NOT NULL DEFAULT 'todo',
    duration_estimate SMALLINT                                   NULL,
    due_date          DATE                                                NULL,
    FOREIGN KEY (project_id) REFERENCES project (id) ON DELETE CASCADE,
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION,
    FOREIGN KEY (assigned_to_id) REFERENCES "user" (id) ON DELETE SET NULL
);

-- 17. command_schedule
CREATE TABLE command_schedule
(
    id              SERIAL PRIMARY KEY,
    created_by_id     INT  NULL,
    project_id UUID DEFAULT NULL,
    created_at       TIMESTAMPTZ   NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at       TIMESTAMPTZ   NULL,
    command_id      VARCHAR(100)  NULL,
    command_usage_id      VARCHAR(100)  NULL,
    argument_values VARCHAR(1000) NULL,
    cron_expression VARCHAR(60)   NOT NULL,
    scan_run_task_id INT NULL,
    repository_id   UUID NULL,
    FOREIGN KEY (project_id) REFERENCES project(id) ON DELETE SET NULL
);

-- 17b. scan_run
CREATE TABLE scan_run
(
    id              SERIAL PRIMARY KEY,
    project_id      UUID          NOT NULL,
    created_by_id  INT           NULL,
    target          VARCHAR(500)  NOT NULL,
    target_type     VARCHAR(30)   NOT NULL,
    objective       VARCHAR(100)  NOT NULL,
    strategy        TEXT          NULL,
    status          VARCHAR(20)   NOT NULL DEFAULT 'queued',
    repository_id   UUID          NULL,
    aggregate_status VARCHAR(20)  NOT NULL DEFAULT 'pending',
    assets_found    INT           NULL,
    findings_found  INT           NULL,
    report_status   VARCHAR(20)   NOT NULL DEFAULT 'pending',
    report_id       UUID          NULL,
    report_error    TEXT          NULL,
    created_at      TIMESTAMPTZ   NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at      TIMESTAMPTZ   NULL,
    FOREIGN KEY (project_id) REFERENCES project(id) ON DELETE CASCADE
);

-- 17c. scan_run_task
CREATE TABLE scan_run_task
(
    id               SERIAL PRIMARY KEY,
    scan_run_id      INT           NOT NULL,
    position         INT           NOT NULL,
    command_id       VARCHAR(100)  NOT NULL,
    command_name     VARCHAR(200)  NOT NULL,
    command_usage_id VARCHAR(100)  NOT NULL,
    executable_path  VARCHAR(500)  NULL,
    arguments        VARCHAR(1000) NULL,
    rationale        TEXT          NULL,
    arguments_adapted BOOLEAN      NOT NULL DEFAULT FALSE,
    status           VARCHAR(20)   NOT NULL DEFAULT 'queued',
    error            TEXT          NULL,
    started_at       TIMESTAMPTZ   NULL,
    finished_at      TIMESTAMPTZ   NULL,
    commit_sha       VARCHAR(64)   NULL,
    parse_status     VARCHAR(20)   NOT NULL DEFAULT 'pending',
    parse_error      TEXT          NULL,
    assets_found     INT           NULL,
    findings_found   INT           NULL,
    FOREIGN KEY (scan_run_id) REFERENCES scan_run(id) ON DELETE CASCADE
);

-- 18. report
CREATE TABLE report
(
    id                  UUID PRIMARY KEY DEFAULT uuidv7(),
    project_id          UUID NULL,
    created_by_id    INT NULL,
    created_at           TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    is_template         BOOLEAN      NOT NULL DEFAULT FALSE,
    version_name        VARCHAR(50)  NOT NULL,
    version_description VARCHAR(300) NOT NULL,
    FOREIGN KEY (project_id) REFERENCES project (id) ON DELETE CASCADE,
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION
);

-- 19. custom_field
CREATE TABLE custom_field
(
    id          SERIAL PRIMARY KEY,
    created_at   TIMESTAMPTZ                         NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at   TIMESTAMPTZ                         NULL,
    parent_type VARCHAR(50)              NOT NULL,
    name        VARCHAR(100)                        NOT NULL,
    label       VARCHAR(100)                        NOT NULL,
    type        VARCHAR(20) NOT NULL,
    config      JSONB                                NOT NULL,
    UNIQUE (parent_type, name)
);

-- 20. mail_settings
CREATE TABLE mail_settings
(
    id              INTEGER NOT NULL PRIMARY KEY,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at      TIMESTAMPTZ  NULL DEFAULT NULL,
    smtp_host       VARCHAR(255) NULL,
    smtp_port       INTEGER NULL,
    smtp_username   VARCHAR(255) NULL,
    smtp_password   TEXT NULL,
    smtp_from_email VARCHAR(255) NULL,
    smtp_from_name  VARCHAR(255) NULL,
    smtp_use_ssl    BOOLEAN      NOT NULL DEFAULT TRUE,
    imap_host       VARCHAR(255) NULL,
    imap_port       INTEGER NULL,
    imap_username   VARCHAR(255) NULL,
    imap_password   TEXT NULL,
    imap_use_ssl    BOOLEAN      NOT NULL DEFAULT TRUE
);

-- 21. ai_settings
CREATE TABLE ai_settings
(
    id                INTEGER NOT NULL PRIMARY KEY,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at        TIMESTAMPTZ NULL DEFAULT NULL,
    provider          VARCHAR(50) NOT NULL DEFAULT 'Ollama',
    max_output_tokens INTEGER NOT NULL DEFAULT 4000
);

CREATE TABLE ai_provider_settings
(
    provider_id   VARCHAR(50) NOT NULL,
    setting_key   VARCHAR(100) NOT NULL,
    setting_value TEXT NOT NULL,
    is_secret     BOOLEAN NOT NULL DEFAULT FALSE,
    created_at    TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at    TIMESTAMPTZ NULL DEFAULT NULL,
    PRIMARY KEY (provider_id, setting_key)
);

CREATE TABLE ai_usage
(
    id             SERIAL PRIMARY KEY,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    provider       VARCHAR(50) NOT NULL,
    model          VARCHAR(200) NOT NULL,
    feature        VARCHAR(50) NOT NULL,
    project_id     UUID NULL,
    user_id        INTEGER NULL,
    input_tokens   BIGINT NOT NULL DEFAULT 0,
    output_tokens  BIGINT NOT NULL DEFAULT 0,
    latency_ms     BIGINT NOT NULL DEFAULT 0,
    success        BOOLEAN NOT NULL DEFAULT TRUE,
    estimated_cost NUMERIC(14, 6) NOT NULL DEFAULT 0
);

CREATE INDEX ai_usage_created_at_idx ON ai_usage (created_at);

-- 23. comment
CREATE TABLE comment
(
    id          SERIAL PRIMARY KEY,
    created_at   TIMESTAMPTZ                       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_by_id     INT                      NULL,
    parent_type VARCHAR(20) NOT NULL,
    parent_id   UUID                     NOT NULL,
    content     TEXT                              NOT NULL,
    FOREIGN KEY (created_by_id) REFERENCES "user" (id) ON DELETE NO ACTION
);

CREATE INDEX comment_parent_idx ON comment (parent_type, parent_id, created_at);

-- 24. notification
CREATE TABLE notification
(
    id         SERIAL PRIMARY KEY,
    created_at  TIMESTAMPTZ             NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at  TIMESTAMPTZ             NULL,
    to_user_id INT            NOT NULL,
    title      VARCHAR(200)            NULL,
    content    VARCHAR(4000)           NOT NULL,
    status     VARCHAR(20) NOT NULL DEFAULT 'unread',
    FOREIGN KEY (to_user_id) REFERENCES "user" (id) ON DELETE CASCADE
);

-- 25. runner
CREATE TABLE runner
(
    id           SERIAL PRIMARY KEY,
    name         VARCHAR(100) NOT NULL,
    client_id    VARCHAR(100) NOT NULL,
    last_boot_at TIMESTAMPTZ  NULL,
    last_ping_at TIMESTAMPTZ  NULL,
    active       BOOLEAN      NOT NULL DEFAULT FALSE,
    version      VARCHAR(100) NULL,
    hostname     VARCHAR(100) NULL,
    arch         VARCHAR(100) NULL,
    cpu          VARCHAR(100) NULL,
    memory       VARCHAR(100) NULL,
    os           VARCHAR(100) NULL,
    ip VARCHAR(100) NULL,
    listen_addr           VARCHAR(100) NULL
);

-- 25b. job
CREATE TABLE job
(
    id                  SERIAL PRIMARY KEY,
    status              VARCHAR(20)   NOT NULL DEFAULT 'queued',
    project_id          UUID          NULL,
    command_id          VARCHAR(100)  NULL,
    command_usage_id    VARCHAR(100)  NULL,
    command_line        VARCHAR(1000) NULL,
    repository_id       UUID          NULL,
    scan_run_task_id    INT           NULL,
    command_schedule_id INT           NULL,
    scheduled_for       TIMESTAMPTZ   NULL,
    retry_of_id         INT           NULL UNIQUE,
    runner_id           INT           NULL,
    lease_expires_at    TIMESTAMPTZ   NULL,
    error               TEXT          NULL,
    created_at          TIMESTAMPTZ   NOT NULL DEFAULT CURRENT_TIMESTAMP,
    started_at          TIMESTAMPTZ   NULL,
    finished_at         TIMESTAMPTZ   NULL,
    UNIQUE (command_schedule_id, scheduled_for),
    FOREIGN KEY (project_id) REFERENCES project(id) ON DELETE CASCADE,
    FOREIGN KEY (scan_run_task_id) REFERENCES scan_run_task(id) ON DELETE CASCADE,
    FOREIGN KEY (command_schedule_id) REFERENCES command_schedule(id) ON DELETE SET NULL,
    FOREIGN KEY (retry_of_id) REFERENCES job(id) ON DELETE SET NULL,
    FOREIGN KEY (runner_id) REFERENCES runner(id) ON DELETE SET NULL
);
CREATE INDEX job_status_idx ON job (status);
CREATE INDEX job_runner_id_idx ON job (runner_id);

-- 26. user_api_token
CREATE TABLE user_api_token
(
    id          SERIAL PRIMARY KEY,
    user_id     INT               NOT NULL,
    created_at  TIMESTAMPTZ                NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expires_at  TIMESTAMPTZ                NOT NULL,
    name        VARCHAR(100)               NOT NULL,
    token       VARCHAR(128)               NOT NULL UNIQUE,
    scope       VARCHAR(20) NOT NULL DEFAULT 'full',
    FOREIGN KEY (user_id) REFERENCES "user" (id) ON DELETE CASCADE
);

-- Views
CREATE VIEW user_info AS SELECT id, subject_id, role, short_bio FROM "user";

CREATE VIEW project_template AS
SELECT id, created_at, updated_at, created_by_id, name, description, category_id
FROM project
WHERE is_template = TRUE;

CREATE VIEW finding_template AS
SELECT id,
       created_by_id,
       category_id,
       created_at,
       updated_at,
       summary,
       description,
       proof_of_concept,
       impact,
       remediation,
       risk,
       cvss_vector,
       cvss_score,
       tags
FROM finding
WHERE is_template = TRUE;

-- Functions
CREATE OR REPLACE FUNCTION PARENT_CHILD_NAME(
    parent_name VARCHAR(100),
    child_name VARCHAR(100)
)
RETURNS VARCHAR(202)
AS $$
BEGIN
    IF parent_name IS NULL THEN
        RETURN child_name;
    END IF;
    RETURN parent_name || ', ' || child_name;
END;
$$ LANGUAGE plpgsql IMMUTABLE;

CREATE OR REPLACE FUNCTION project_archived_at_func()
RETURNS TRIGGER AS $$
BEGIN
    IF NEW.archived = TRUE AND OLD.archived = FALSE THEN
        NEW.archived_at = CURRENT_TIMESTAMP;
    ELSIF NEW.archived = FALSE THEN
        NEW.archived_at = NULL;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION update_updated_at_column()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at = CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

-- Triggers
CREATE TRIGGER project_archived_at_trigger
BEFORE UPDATE ON project
FOR EACH ROW
EXECUTE FUNCTION project_archived_at_func();

CREATE TRIGGER update_project_updated_at BEFORE UPDATE ON project FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_webhook_updated_at BEFORE UPDATE ON webhook FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_jira_integration_updated_at BEFORE UPDATE ON jira_integration FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_azure_devops_integration_updated_at BEFORE UPDATE ON azure_devops_integration FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_organisation_updated_at BEFORE UPDATE ON organisation FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_asset_updated_at BEFORE UPDATE ON asset FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_project_repository_updated_at BEFORE UPDATE ON project_repository FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_finding_category_updated_at BEFORE UPDATE ON finding_category FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_finding_updated_at BEFORE UPDATE ON finding FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_task_updated_at BEFORE UPDATE ON task FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_command_schedule_updated_at BEFORE UPDATE ON command_schedule FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_scan_run_updated_at BEFORE UPDATE ON scan_run FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_custom_field_updated_at BEFORE UPDATE ON custom_field FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_mail_settings_updated_at BEFORE UPDATE ON mail_settings FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_ai_settings_updated_at BEFORE UPDATE ON ai_settings FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_ai_provider_settings_updated_at BEFORE UPDATE ON ai_provider_settings FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_attachment_updated_at BEFORE UPDATE ON attachment FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
CREATE TRIGGER update_notification_updated_at BEFORE UPDATE ON notification FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();
