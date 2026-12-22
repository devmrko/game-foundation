CREATE TABLE IF NOT EXISTS foundation_jobs (
 id VARCHAR(36) PRIMARY KEY NOT NULL, job_type VARCHAR(100) NOT NULL, payload VARCHAR(4000) NOT NULL,
 idempotency_key VARCHAR(200) NOT NULL UNIQUE, status VARCHAR(20) NOT NULL, attempts INTEGER NOT NULL,
 created_at BIGINT NOT NULL, updated_at BIGINT NOT NULL, claim_token VARCHAR(36), lease_until BIGINT,
 result_text VARCHAR(4000), error_text VARCHAR(2000)
);
CREATE INDEX IF NOT EXISTS ix_foundation_jobs_queue ON foundation_jobs(status, created_at);
CREATE TABLE IF NOT EXISTS foundation_job_capacity (id INTEGER PRIMARY KEY NOT NULL, revision BIGINT NOT NULL);
INSERT INTO foundation_job_capacity (id, revision) SELECT 1,0 WHERE NOT EXISTS (SELECT 1 FROM foundation_job_capacity WHERE id=1);
CREATE TABLE IF NOT EXISTS studio_documents (id VARCHAR(64) PRIMARY KEY, kind VARCHAR(24) NOT NULL, project_id VARCHAR(64) NOT NULL, revision BIGINT NOT NULL, body CLOB NOT NULL, created_at BIGINT NOT NULL);
CREATE INDEX IF NOT EXISTS ix_studio_documents ON studio_documents(kind, project_id, created_at);
CREATE TABLE IF NOT EXISTS studio_drafts (project_id VARCHAR(64) NOT NULL, scope VARCHAR(24) NOT NULL, body CLOB NOT NULL, PRIMARY KEY(project_id,scope));
