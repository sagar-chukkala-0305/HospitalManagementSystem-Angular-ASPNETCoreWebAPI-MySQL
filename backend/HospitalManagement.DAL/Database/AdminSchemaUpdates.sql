-- Apply to the central administration database; safe to rerun.
SET @portal_id_exists = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'users'
      AND column_name = 'portal_id'
);
SET @portal_id_sql = IF(
    @portal_id_exists = 0,
    'ALTER TABLE users ADD COLUMN portal_id INT NULL AFTER phone',
    'SELECT 1'
);
PREPARE portal_id_statement FROM @portal_id_sql;
EXECUTE portal_id_statement;
DEALLOCATE PREPARE portal_id_statement;

CREATE TABLE IF NOT EXISTS patient_accounts (
    patient_account_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    user_id BIGINT UNSIGNED NOT NULL,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    PRIMARY KEY (patient_account_id),
    UNIQUE KEY uq_patient_accounts_user_portal (user_id, portal_id),
    UNIQUE KEY uq_patient_accounts_patient_portal (portal_id, patient_id),
    KEY ix_patient_accounts_portal_facility (portal_id, facility_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
