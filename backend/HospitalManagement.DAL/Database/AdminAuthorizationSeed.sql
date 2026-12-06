INSERT IGNORE INTO modules (module_name, module_key, is_active)
VALUES
    ('Clinical', 'clinical', 1),
    ('Administration', 'administration', 1);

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

INSERT IGNORE INTO tabs
    (tab_name, tab_key, route_path, module_id, display_order, is_default_dashboard, is_active)
SELECT defaults.tab_name,
       defaults.tab_key,
       defaults.route_path,
       modules.module_id,
       defaults.display_order,
       defaults.is_default_dashboard,
       1
FROM (
    SELECT 'Dashboard' AS tab_name, 'dashboard' AS tab_key, '/dashboard' AS route_path, 'clinical' AS module_key, 1 AS display_order, 1 AS is_default_dashboard
    UNION ALL SELECT 'Patients', 'patients', '/patients', 'clinical', 2, 0
    UNION ALL SELECT 'Providers', 'providers', '/providers', 'clinical', 3, 0
    UNION ALL SELECT 'Appointments', 'appointments', '/appointments', 'clinical', 4, 0
    UNION ALL SELECT 'Medications', 'medications', '/medications', 'clinical', 5, 0
    UNION ALL SELECT 'Encounters', 'encounters', '/encounters', 'clinical', 6, 0
    UNION ALL SELECT 'Laboratory', 'labs', '/labs', 'clinical', 7, 0
    UNION ALL SELECT 'Billing', 'bills', '/bills', 'clinical', 8, 0
    UNION ALL SELECT 'Pharmacy Queue', 'pharmacy', '/pharmacy', 'clinical', 9, 0
    UNION ALL SELECT 'Lab Request Queue', 'labqueue', '/labqueue', 'clinical', 10, 0
    UNION ALL SELECT 'Users', 'users', '/users', 'administration', 20, 0
    UNION ALL SELECT 'Facilities', 'facilities', '/facilities', 'administration', 21, 0
    UNION ALL SELECT 'Portals', 'portals', '/portals', 'administration', 22, 0
    UNION ALL SELECT 'Specialties', 'specialties', '/specialties', 'administration', 23, 0
    UNION ALL SELECT 'User Facilities', 'userfacilities', '/userfacilities', 'administration', 24, 0
    UNION ALL SELECT 'User Specialties', 'userspecialties', '/userspecialties', 'administration', 25, 0
    UNION ALL SELECT 'Roles', 'roles', '/roles', 'administration', 26, 0
    UNION ALL SELECT 'User Roles', 'userroles', '/userroles', 'administration', 27, 0
    UNION ALL SELECT 'Authorization', 'authorization', '/authorization', 'administration', 28, 0
    UNION ALL SELECT 'Sessions', 'sessions', '/sessions', 'administration', 29, 0
    UNION ALL SELECT 'Login Tracking', 'userlogintracking', '/userlogintracking', 'administration', 30, 0
    UNION ALL SELECT 'Authentication', 'authentication', '/authentication', 'administration', 31, 0
    UNION ALL SELECT 'Patient Accounts', 'patientaccounts', '/patientaccounts', 'administration', 32, 0
) AS defaults
INNER JOIN modules ON modules.module_key = defaults.module_key AND modules.is_active = 1;

INSERT INTO roles (role_name, role_description, is_active)
SELECT role_defaults.role_name, role_defaults.role_description, 1
FROM (
    SELECT 'Super Admin' AS role_name, 'Full system access with all administrative permissions' AS role_description
    UNION ALL SELECT 'Admin', 'Manages hospital operations, users, roles and settings'
    UNION ALL SELECT 'Doctor', 'Manages patient consultations, diagnosis and prescriptions'
    UNION ALL SELECT 'Nurse', 'Manages patient care, vital signs and nursing activities'
    UNION ALL SELECT 'Receptionist', 'Manages patient registration and appointments'
    UNION ALL SELECT 'Patient', 'Can view personal medical records and appointments'
    UNION ALL SELECT 'Pharmacist', 'Manages medicines, prescriptions and pharmacy inventory'
    UNION ALL SELECT 'Lab Technician', 'Manages laboratory tests and reports'
    UNION ALL SELECT 'Accountant', 'Manages billing, payments and financial records'
    UNION ALL SELECT 'HR Manager', 'Manages hospital staff and employee records'
) AS role_defaults
WHERE NOT EXISTS (
    SELECT 1
    FROM roles
    WHERE roles.role_name = role_defaults.role_name
);

UPDATE roles
INNER JOIN (
    SELECT 'Super Admin' AS role_name, 'Full system access with all administrative permissions' AS role_description
    UNION ALL SELECT 'Admin', 'Manages hospital operations, users, roles and settings'
    UNION ALL SELECT 'Doctor', 'Manages patient consultations, diagnosis and prescriptions'
    UNION ALL SELECT 'Nurse', 'Manages patient care, vital signs and nursing activities'
    UNION ALL SELECT 'Receptionist', 'Manages patient registration and appointments'
    UNION ALL SELECT 'Patient', 'Can view personal medical records and appointments'
    UNION ALL SELECT 'Pharmacist', 'Manages medicines, prescriptions and pharmacy inventory'
    UNION ALL SELECT 'Lab Technician', 'Manages laboratory tests and reports'
    UNION ALL SELECT 'Accountant', 'Manages billing, payments and financial records'
    UNION ALL SELECT 'HR Manager', 'Manages hospital staff and employee records'
) AS role_defaults ON role_defaults.role_name = roles.role_name
SET roles.role_description = role_defaults.role_description
WHERE roles.role_description IS NULL OR TRIM(roles.role_description) = '';

INSERT IGNORE INTO authorization
    (role_id, tab_id, can_view, can_create, can_update, can_delete, can_export)
SELECT roles.role_id, tabs.tab_id, 1, 1, 1, 1, 1
FROM roles
CROSS JOIN tabs
WHERE roles.role_name = 'Super Admin'
  AND roles.is_active = 1
  AND tabs.is_active = 1;

INSERT IGNORE INTO authorization
    (role_id, tab_id, can_view, can_create, can_update, can_delete, can_export)
SELECT r.role_id,
       t.tab_id,
       1,
       CASE WHEN r.role_name = 'Admin' AND t.tab_key = 'authorization' THEN 0
            WHEN r.role_name = 'Patient' THEN 0
            WHEN r.role_name IN ('Accountant', 'HR Manager') AND t.tab_key <> 'bills' THEN 0
            ELSE 1 END,
       CASE WHEN r.role_name = 'Admin' AND t.tab_key = 'authorization' THEN 0
            WHEN r.role_name = 'Patient' THEN 0
            WHEN r.role_name IN ('Accountant', 'HR Manager') AND t.tab_key <> 'bills' THEN 0
            WHEN r.role_name IN ('Pharmacist', 'Lab Technician')
                 AND t.tab_key NOT IN ('dashboard', 'patients', 'medications', 'labs',
                                       'pharmacy', 'labqueue') THEN 0
            ELSE 1 END,
       CASE WHEN r.role_name = 'Admin' AND t.tab_key = 'authorization' THEN 0
            WHEN r.role_name = 'Patient' THEN 0
            WHEN r.role_name IN ('Accountant', 'HR Manager') AND t.tab_key <> 'bills' THEN 0
            WHEN r.role_name IN ('Pharmacist', 'Lab Technician')
                 AND t.tab_key NOT IN ('dashboard', 'patients', 'medications', 'labs',
                                       'pharmacy', 'labqueue') THEN 0
            ELSE 1 END,
       CASE WHEN r.role_name IN ('Patient', 'Nurse', 'Receptionist',
                                 'Pharmacist', 'Lab Technician',
                                 'Accountant', 'HR Manager') THEN 0
            WHEN r.role_name = 'Admin' AND t.tab_key = 'authorization' THEN 0
            ELSE 1 END
FROM roles r
CROSS JOIN tabs t
WHERE r.is_active = 1
  AND t.is_active = 1
  AND (
        (r.role_name = 'Admin'
         AND t.tab_key NOT IN ('portals', 'sessions', 'userlogintracking', 'authentication'))
        OR
        (r.role_name = 'Doctor'
         AND t.tab_key IN ('dashboard', 'patients', 'providers', 'appointments',
                           'medications', 'encounters', 'labs', 'bills', 'pharmacy', 'labqueue'))
        OR
        (r.role_name IN ('Nurse', 'Receptionist')
         AND t.tab_key IN ('dashboard', 'patients', 'providers', 'appointments',
                           'medications', 'encounters', 'labs', 'bills'))
        OR
        (r.role_name = 'Patient'
         AND t.tab_key IN ('dashboard', 'patients'))
        OR
        (r.role_name = 'Pharmacist'
         AND t.tab_key IN ('dashboard', 'patients', 'medications', 'pharmacy'))
        OR
        (r.role_name = 'Lab Technician'
         AND t.tab_key IN ('dashboard', 'patients', 'labs', 'labqueue'))
        OR
        (r.role_name IN ('Accountant', 'HR Manager')
         AND t.tab_key IN ('dashboard', 'patients', 'providers', 'appointments',
                           'medications', 'encounters', 'labs', 'bills'))
  );

CREATE TABLE IF NOT EXISTS authorization_seed_state (
    seed_key VARCHAR(80) NOT NULL,
    applied_on DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (seed_key)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

SET @apply_patient_defaults = (
    SELECT NOT EXISTS(
        SELECT 1 FROM authorization_seed_state
        WHERE seed_key = 'patient_read_only_v1'
    )
);

UPDATE authorization a
INNER JOIN roles r ON r.role_id = a.role_id
INNER JOIN tabs t ON t.tab_id = a.tab_id
SET a.can_view = 1,
    a.can_create = 0,
    a.can_update = 0,
    a.can_delete = 0,
    a.can_export = 0
WHERE @apply_patient_defaults = 1
  AND r.role_name = 'Patient'
  AND t.tab_key IN ('dashboard', 'patients', 'providers', 'appointments',
                    'medications', 'encounters', 'labs', 'bills')
  AND a.can_view = 0
  AND a.can_create = 0
  AND a.can_update = 0
  AND a.can_delete = 0
  AND a.can_export = 0;

INSERT IGNORE INTO authorization_seed_state (seed_key)
VALUES ('patient_read_only_v1');

SET @apply_patient_scope = (
    SELECT NOT EXISTS(
        SELECT 1 FROM authorization_seed_state
        WHERE seed_key = 'patient_scope_v2'
    )
);

UPDATE authorization a
INNER JOIN roles r ON r.role_id = a.role_id
INNER JOIN tabs t ON t.tab_id = a.tab_id
SET a.can_view = CASE WHEN t.tab_key IN ('dashboard', 'patients') THEN 1 ELSE 0 END,
    a.can_create = 0,
    a.can_update = 0,
    a.can_delete = 0,
    a.can_export = 0
WHERE @apply_patient_scope = 1
  AND r.role_name = 'Patient';

INSERT IGNORE INTO authorization_seed_state (seed_key)
VALUES ('patient_scope_v2');

SET @apply_accounting_scope = (
    SELECT NOT EXISTS(
        SELECT 1 FROM authorization_seed_state
        WHERE seed_key = 'accounting_billing_only_v1'
    )
);

UPDATE authorization a
INNER JOIN roles r ON r.role_id = a.role_id
INNER JOIN tabs t ON t.tab_id = a.tab_id
SET a.can_create = CASE WHEN t.tab_key = 'bills' THEN 1 ELSE 0 END,
    a.can_update = CASE WHEN t.tab_key = 'bills' THEN 1 ELSE 0 END,
    a.can_delete = 0,
    a.can_export = 0
WHERE @apply_accounting_scope = 1
  AND r.role_name IN ('Accountant', 'HR Manager');

INSERT IGNORE INTO authorization_seed_state (seed_key)
VALUES ('accounting_billing_only_v1');
