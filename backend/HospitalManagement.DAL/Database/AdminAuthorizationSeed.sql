INSERT IGNORE INTO modules (module_name, module_key, is_active)
VALUES
    ('Clinical', 'clinical', 1),
    ('Administration', 'administration', 1);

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
) AS defaults
INNER JOIN modules ON modules.module_key = defaults.module_key AND modules.is_active = 1;

INSERT IGNORE INTO authorization
    (role_id, tab_id, can_view, can_create, can_update, can_delete, can_export)
SELECT roles.role_id, tabs.tab_id, 1, 1, 1, 1, 1
FROM roles
CROSS JOIN tabs
WHERE roles.role_name = 'Super Admin'
  AND roles.is_active = 1
  AND tabs.is_active = 1;
