
CREATE TABLE IF NOT EXISTS patients (
    patient_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    medical_record_number VARCHAR(50) NOT NULL,
    first_name VARCHAR(100) NOT NULL,
    last_name VARCHAR(100) NOT NULL,
    middle_name VARCHAR(100) NULL,
    ssn_last4 CHAR(4) NULL,
    dob DATE NULL,
    gender VARCHAR(40) NULL,
    race VARCHAR(80) NULL,
    marital_status VARCHAR(40) NULL,
    address_line1 VARCHAR(200) NULL,
    address_line2 VARCHAR(200) NULL,
    city VARCHAR(100) NULL,
    state VARCHAR(100) NULL,
    postal_code VARCHAR(20) NULL,
    phone VARCHAR(30) NULL,
    email VARCHAR(254) NULL,
    emergency_contact_name VARCHAR(200) NULL,
    emergency_contact_phone VARCHAR(30) NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_on DATETIME NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (patient_id),
    UNIQUE KEY uq_patients_mrn (medical_record_number),
    KEY ix_patients_facility_name (facility_id, last_name, first_name),
    KEY ix_patients_portal (portal_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS providers (
    provider_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    first_name VARCHAR(100) NOT NULL,
    last_name VARCHAR(100) NOT NULL,
    specialty VARCHAR(120) NULL,
    npi VARCHAR(20) NULL,
    phone VARCHAR(30) NULL,
    email VARCHAR(254) NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_on DATETIME NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (provider_id),
    KEY ix_providers_facility (facility_id, last_name, first_name),
    KEY ix_providers_portal (portal_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS appointments (
    appointment_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NOT NULL,
    appointment_date DATETIME NOT NULL,
    appointment_type VARCHAR(100) NULL,
    reason VARCHAR(500) NULL,
    status VARCHAR(40) NOT NULL DEFAULT 'Scheduled',
    notes TEXT NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_on DATETIME NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (appointment_id),
    KEY ix_appointments_facility_date (facility_id, appointment_date),
    KEY ix_appointments_patient (patient_id, appointment_date),
    KEY ix_appointments_provider (provider_id, appointment_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS medications (
    medication_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NULL,
    medication_name VARCHAR(180) NOT NULL,
    strength VARCHAR(80) NULL,
    dosage_form VARCHAR(80) NULL,
    dose VARCHAR(100) NULL,
    route VARCHAR(80) NULL,
    frequency VARCHAR(100) NULL,
    start_date DATE NULL,
    end_date DATE NULL,
    status VARCHAR(40) NOT NULL DEFAULT 'Active',
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (medication_id),
    KEY ix_medications_patient (patient_id, status)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS encounters (
    encounter_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NOT NULL,
    appointment_id BIGINT UNSIGNED NULL,
    encounter_date DATETIME NOT NULL,
    chief_complaint VARCHAR(500) NULL,
    diagnosis TEXT NULL,
    clinical_notes LONGTEXT NULL,
    status VARCHAR(40) NOT NULL DEFAULT 'Open',
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_on DATETIME NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (encounter_id),
    KEY ix_encounters_patient_date (patient_id, encounter_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS labs (
    lab_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NULL,
    appointment_id BIGINT UNSIGNED NULL,
    lab_name VARCHAR(200) NOT NULL,
    order_date DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    result_date DATETIME NULL,
    result_value VARCHAR(200) NULL,
    units VARCHAR(50) NULL,
    reference_range VARCHAR(100) NULL,
    status ENUM('Ordered', 'Collected', 'Completed', 'Cancelled') NOT NULL DEFAULT 'Ordered',
    notes TEXT NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_on DATETIME NULL DEFAULT NULL ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (lab_id),
    KEY ix_labs_portal_facility_order (portal_id, facility_id, order_date),
    KEY ix_labs_appointment (appointment_id),
    KEY ix_labs_provider (provider_id),
    KEY ix_labs_patient_date (patient_id, order_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS bills (
    bill_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    encounter_id BIGINT UNSIGNED NULL,
    bill_number VARCHAR(50) NOT NULL,
    bill_date DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    subtotal DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    tax_amount DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    discount_amount DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    total_amount DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    amount_paid DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    balance_amount DECIMAL(12, 2) NOT NULL DEFAULT 0.00,
    status ENUM('Draft', 'Pending', 'PartiallyPaid', 'Paid', 'Cancelled') NOT NULL DEFAULT 'Pending',
    PRIMARY KEY (bill_id),
    UNIQUE KEY uq_bills_number (bill_number),
    KEY ix_bills_portal_facility_date (portal_id, facility_id, bill_date),
    KEY ix_bills_facility_date (facility_id, bill_date),
    KEY ix_bills_patient_date (patient_id, bill_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS pharmacy_requests (
    request_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NULL,
    medication_name VARCHAR(180) NOT NULL,
    details TEXT NULL,
    status ENUM('Requested', 'Approved', 'Rejected', 'Completed') NOT NULL DEFAULT 'Requested',
    requested_by_user_id BIGINT UNSIGNED NOT NULL,
    processed_by_user_id BIGINT UNSIGNED NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    processed_on DATETIME NULL,
    PRIMARY KEY (request_id),
    KEY ix_pharmacy_requests_queue (portal_id, facility_id, status, created_on),
    KEY ix_pharmacy_requests_patient (patient_id, created_on)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;


CREATE TABLE IF NOT EXISTS laboratory_requests (
    request_id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    portal_id BIGINT UNSIGNED NOT NULL,
    facility_id BIGINT UNSIGNED NOT NULL,
    patient_id BIGINT UNSIGNED NOT NULL,
    provider_id BIGINT UNSIGNED NULL,
    test_name VARCHAR(200) NOT NULL,
    details TEXT NULL,
    status ENUM('Requested', 'Approved', 'Rejected', 'Completed') NOT NULL DEFAULT 'Requested',
    requested_by_user_id BIGINT UNSIGNED NOT NULL,
    processed_by_user_id BIGINT UNSIGNED NULL,
    created_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    processed_on DATETIME NULL,
    PRIMARY KEY (request_id),
    KEY ix_laboratory_requests_queue (portal_id, facility_id, status, created_on)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
