
CREATE TABLE IF NOT EXISTS pharmacy_requests (
    request_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NULL,
    medication_name VARCHAR(180) NOT NULL,
    details TEXT NULL,
    status ENUM('Requested', 'Approved', 'Rejected', 'Completed')
        NOT NULL DEFAULT 'Requested',
    requested_by_user_id BIGINT UNSIGNED NOT NULL,
    processed_by_user_id BIGINT UNSIGNED NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    processed_on DATETIME NULL,

    PRIMARY KEY (request_id),

    KEY ix_pharmacy_requests_queue
        (portal_id, facility_id, status, created_on),

    KEY ix_pharmacy_requests_patient
        (patient_id, created_on)

) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS laboratory_requests (
    request_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NULL,
    test_name VARCHAR(200) NOT NULL,
    details TEXT NULL,
    status ENUM('Requested', 'Approved', 'Rejected', 'Completed')
        NOT NULL DEFAULT 'Requested',
    requested_by_user_id BIGINT UNSIGNED NOT NULL,
    processed_by_user_id BIGINT UNSIGNED NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    processed_on DATETIME NULL,

    PRIMARY KEY (request_id),

    KEY ix_laboratory_requests_queue
        (portal_id, facility_id, status, created_on),

    KEY ix_laboratory_requests_patient
        (patient_id, created_on)

) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
