BEGIN;

CREATE TABLE IF NOT EXISTS schema_migrations (
    filename TEXT PRIMARY KEY,
    applied_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

ALTER TABLE refresh_tokens
    DROP CONSTRAINT IF EXISTS refresh_tokens_replaced_by_token_id_fkey;

ALTER TABLE refresh_tokens
    ADD CONSTRAINT refresh_tokens_replaced_by_token_id_fkey
    FOREIGN KEY (replaced_by_token_id) REFERENCES refresh_tokens(id)
    DEFERRABLE INITIALLY DEFERRED;

INSERT INTO country_feature_flags (country_code, social_enabled, freerolls_enabled, real_money_enabled)
VALUES
    ('DO', TRUE, TRUE, FALSE),
    ('US', TRUE, TRUE, FALSE),
    ('MX', TRUE, TRUE, FALSE)
ON CONFLICT (country_code) DO UPDATE
   SET social_enabled = EXCLUDED.social_enabled,
       freerolls_enabled = EXCLUDED.freerolls_enabled,
       real_money_enabled = FALSE,
       updated_at = NOW();

INSERT INTO schema_migrations (filename)
VALUES ('002_sprint1_seed_countries.sql')
ON CONFLICT (filename) DO NOTHING;

COMMIT;
