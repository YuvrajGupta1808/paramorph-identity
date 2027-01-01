-- Makes the two database users, the schema and their rights. Run it once, as the administrator.
-- Replace SERVER_APP_PASSWORD and SERVER_MIGRATIONS_PASSWORD first, and never commit the real values.
-- A user made the usual way at Google would get administrator rights, which neither of these needs.
CREATE ROLE server_app LOGIN PASSWORD 'SERVER_APP_PASSWORD';
CREATE ROLE server_migrations LOGIN PASSWORD 'SERVER_MIGRATIONS_PASSWORD';

-- The administrator at Google is no superuser and may only hand a schema to a role it belongs to.
GRANT server_migrations TO CURRENT_USER;

CREATE SCHEMA identity AUTHORIZATION server_migrations;
GRANT USAGE ON SCHEMA identity TO server_app;
ALTER DEFAULT PRIVILEGES FOR ROLE server_migrations IN SCHEMA identity
    GRANT DELETE, INSERT, SELECT, UPDATE ON TABLES TO server_app;
