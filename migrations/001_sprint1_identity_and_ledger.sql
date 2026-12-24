-- ============================================================================
-- MIGRATION 001: Sprint 1 — Identidad, Feature Flags y Doble Partida Inmutable
-- Propietarios: Cristian (BD/Índices) & Ray (Ledger/Webhooks)
-- ============================================================================

BEGIN;

CREATE TABLE IF NOT EXISTS schema_migrations (
    filename TEXT PRIMARY KEY,
    applied_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- ----------------------------------------------------------------------------
-- 1. TIPOS DE DOMINIO
-- ----------------------------------------------------------------------------
CREATE TYPE kyc_status AS ENUM (
    'NOT_STARTED',
    'PENDING',
    'VERIFIED',
    'REJECTED'
);

CREATE TYPE currency_domain AS ENUM (
    'PLAY_CHIPS',        -- Carril A (Fase 1): fichas sociales, valor monetario USD 0
    'PROMO_PRIZE_USD',   -- Carril B (Fase 1): premios Freerolls en centavos USD
    'REAL_TOKENS'        -- Fase 2: bloqueado hasta activar licencia por país
);

CREATE TYPE ledger_account_type AS ENUM (
    'USER_AVAILABLE',
    'USER_IN_PLAY_ESCROW',
    'USER_WITHDRAWABLE',
    'USER_BONUS',
    'SYSTEM_CHIP_ISSUANCE',
    'MARKETING_PRIZE_POOL',
    'PLATFORM_REVENUE'
);

CREATE TYPE entry_direction AS ENUM (
    'DEBIT',
    'CREDIT'
);

CREATE TYPE ledger_transaction_type AS ENUM (
    'WELCOME_BONUS_CHIPS',
    'SOCIAL_CHIP_PURCHASE',
    'TABLE_BUY_IN',
    'TABLE_CASH_OUT',
    'HAND_SETTLEMENT',
    'FREEROLL_PRIZE_AWARD',
    'FREEROLL_PRIZE_DISBURSEMENT',
    'ESCROW_RECOVERY'
);

-- ----------------------------------------------------------------------------
-- 2. IDENTIDAD, CONTROL 18+ Y FEATURE FLAGS POR PAÍS (Angel + Cristian)
-- ----------------------------------------------------------------------------
CREATE TABLE country_feature_flags (
    country_code        CHAR(2)     PRIMARY KEY,
    social_enabled      BOOLEAN     NOT NULL DEFAULT TRUE,
    freerolls_enabled   BOOLEAN     NOT NULL DEFAULT FALSE,
    real_money_enabled  BOOLEAN     NOT NULL DEFAULT FALSE,
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_country_code_iso_upper CHECK (country_code = UPPER(country_code))
);

CREATE TABLE users (
    id                  UUID         PRIMARY KEY, -- UUIDv7 generado en .NET 9
    email               VARCHAR(254) NOT NULL,
    display_name        VARCHAR(32)  NOT NULL,
    password_hash       TEXT         NOT NULL,
    birth_date          DATE         NOT NULL,
    country_code        CHAR(2)      NOT NULL REFERENCES country_feature_flags(country_code),
    kyc_state           kyc_status   NOT NULL DEFAULT 'NOT_STARTED',
    is_active           BOOLEAN      NOT NULL DEFAULT TRUE,
    created_at          TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_user_minimum_age_18 CHECK (
        birth_date <= ((created_at AT TIME ZONE 'UTC')::DATE - INTERVAL '18 years')
    )
);

CREATE UNIQUE INDEX ux_users_email_lower ON users (LOWER(email));
CREATE UNIQUE INDEX ux_users_display_name_lower ON users (LOWER(display_name));

CREATE TABLE refresh_tokens (
    id                      UUID        PRIMARY KEY, -- UUIDv7
    user_id                 UUID        NOT NULL REFERENCES users(id),
    token_family_id         UUID        NOT NULL,
    token_hash              CHAR(64)    NOT NULL,    -- SHA-256 hex, nunca texto plano
    expires_at              TIMESTAMPTZ NOT NULL,
    revoked_at              TIMESTAMPTZ NULL,
    replaced_by_token_id    UUID        NULL REFERENCES refresh_tokens(id),
    created_ip              INET        NOT NULL,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT ux_refresh_tokens_hash UNIQUE (token_hash)
);

CREATE INDEX ix_refresh_tokens_user_active
    ON refresh_tokens (user_id, expires_at)
    WHERE revoked_at IS NULL;

-- ----------------------------------------------------------------------------
-- 3. LIBRO MAYOR DE DOBLE PARTIDA INMUTABLE (Ray + Cristian)
-- ----------------------------------------------------------------------------
CREATE TABLE ledger_accounts (
    id                  UUID                PRIMARY KEY, -- UUIDv7
    owner_user_id       UUID                NULL REFERENCES users(id), -- NULL solo cuentas sistema
    account_type        ledger_account_type NOT NULL,
    domain              currency_domain     NOT NULL,
    allow_negative      BOOLEAN             NOT NULL DEFAULT FALSE,
    cached_balance      BIGINT              NOT NULL DEFAULT 0, -- Unidades mínimas / fichas
    version             BIGINT              NOT NULL DEFAULT 0, -- Control optimista / concurrencia
    created_at          TIMESTAMPTZ         NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_ledger_account_non_negative CHECK (allow_negative OR cached_balance >= 0),
    CONSTRAINT chk_user_account_requires_owner CHECK (
        (account_type IN ('SYSTEM_CHIP_ISSUANCE', 'MARKETING_PRIZE_POOL', 'PLATFORM_REVENUE') AND owner_user_id IS NULL)
        OR
        (account_type NOT IN ('SYSTEM_CHIP_ISSUANCE', 'MARKETING_PRIZE_POOL', 'PLATFORM_REVENUE') AND owner_user_id IS NOT NULL)
    )
);

CREATE UNIQUE INDEX ux_ledger_accounts_user_type_domain
    ON ledger_accounts (owner_user_id, account_type, domain)
    WHERE owner_user_id IS NOT NULL;

CREATE UNIQUE INDEX ux_ledger_accounts_system_type_domain
    ON ledger_accounts (account_type, domain)
    WHERE owner_user_id IS NULL;

CREATE TABLE ledger_transactions (
    id                  UUID                    PRIMARY KEY, -- UUIDv7
    idempotency_key     VARCHAR(128)            NOT NULL,
    transaction_type    ledger_transaction_type NOT NULL,
    domain              currency_domain         NOT NULL,
    reference_id        UUID                    NULL,        -- Ej: table_id, hand_id, order_id
    correlation_id      UUID                    NOT NULL,
    created_at          TIMESTAMPTZ             NOT NULL DEFAULT NOW(),
    CONSTRAINT ux_ledger_transactions_idempotency UNIQUE (idempotency_key)
);

CREATE TABLE ledger_entries (
    id                  UUID            PRIMARY KEY, -- UUIDv7
    transaction_id      UUID            NOT NULL REFERENCES ledger_transactions(id),
    account_id          UUID            NOT NULL REFERENCES ledger_accounts(id),
    direction           entry_direction NOT NULL,
    amount_minor_units  BIGINT          NOT NULL,
    created_at          TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_ledger_entry_positive_amount CHECK (amount_minor_units > 0)
);

CREATE INDEX ix_ledger_entries_account_created
    ON ledger_entries (account_id, created_at DESC);

CREATE INDEX ix_ledger_entries_transaction
    ON ledger_entries (transaction_id);

-- ----------------------------------------------------------------------------
-- 4. WEBHOOKS IDEMPOTENTES DE PASARELAS (Ray)
-- ----------------------------------------------------------------------------
CREATE TABLE processed_webhooks (
    provider            VARCHAR(32)  NOT NULL,
    idempotency_key     VARCHAR(128) NOT NULL,
    external_event_id   VARCHAR(128) NOT NULL,
    payload_sha256      CHAR(64)     NOT NULL,
    processed_at        TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    PRIMARY KEY (provider, idempotency_key)
);

-- ----------------------------------------------------------------------------
-- 5. TRIGGERS DE INMUTABILIDAD Y CORTAFUEGOS LEGAL / CONTABLE
-- ----------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION fn_block_ledger_mutation()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'Operación prohibida: el libro mayor es estrictamente inmutable.';
END;
$$;

CREATE TRIGGER trg_ledger_entries_immutable
    BEFORE UPDATE OR DELETE ON ledger_entries
    FOR EACH ROW EXECUTE FUNCTION fn_block_ledger_mutation();

CREATE TRIGGER trg_ledger_transactions_immutable
    BEFORE UPDATE OR DELETE ON ledger_transactions
    FOR EACH ROW EXECUTE FUNCTION fn_block_ledger_mutation();

CREATE OR REPLACE FUNCTION fn_validate_double_entry_and_domain_firewall()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_tx_domain       currency_domain;
    v_total_debits    BIGINT;
    v_total_credits   BIGINT;
    v_mismatched_rows INTEGER;
BEGIN
    SELECT lt.domain
      INTO v_tx_domain
      FROM ledger_transactions lt
     WHERE lt.id = NEW.transaction_id;

    SELECT COUNT(*)
      INTO v_mismatched_rows
      FROM ledger_entries le
      JOIN ledger_accounts la ON la.id = le.account_id
     WHERE le.transaction_id = NEW.transaction_id
       AND la.domain <> v_tx_domain;

    IF v_mismatched_rows > 0 THEN
        RAISE EXCEPTION 'Violación de cortafuegos financiero: no se pueden mezclar dominios en la transacción %.', NEW.transaction_id;
    END IF;

    SELECT COALESCE(SUM(CASE WHEN le.direction = 'DEBIT'  THEN le.amount_minor_units ELSE 0 END), 0),
           COALESCE(SUM(CASE WHEN le.direction = 'CREDIT' THEN le.amount_minor_units ELSE 0 END), 0)
      INTO v_total_debits, v_total_credits
      FROM ledger_entries le
     WHERE le.transaction_id = NEW.transaction_id;

    IF v_total_debits = 0 OR v_total_debits <> v_total_credits THEN
        RAISE EXCEPTION 'Descuadre contable en transacción %: Débitos (%) != Créditos (%).',
            NEW.transaction_id, v_total_debits, v_total_credits;
    END IF;

    RETURN NULL;
END;
$$;

CREATE CONSTRAINT TRIGGER trg_validate_double_entry_at_commit
    AFTER INSERT ON ledger_entries
    DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW EXECUTE FUNCTION fn_validate_double_entry_and_domain_firewall();

-- ----------------------------------------------------------------------------
-- 6. SEMILLA BASE DE CUENTAS SISTEMA FASE 1 (Sin hardcodear credenciales)
-- ----------------------------------------------------------------------------
INSERT INTO ledger_accounts (id, owner_user_id, account_type, domain, allow_negative)
VALUES
    ('01937800-0000-7000-8000-000000000001', NULL, 'SYSTEM_CHIP_ISSUANCE', 'PLAY_CHIPS', TRUE),
    ('01937800-0000-7000-8000-000000000002', NULL, 'MARKETING_PRIZE_POOL', 'PROMO_PRIZE_USD', TRUE),
    ('01937800-0000-7000-8000-000000000003', NULL, 'PLATFORM_REVENUE', 'PLAY_CHIPS', FALSE);

INSERT INTO schema_migrations (filename)
VALUES ('001_sprint1_identity_and_ledger.sql')
ON CONFLICT (filename) DO NOTHING;

COMMIT;
