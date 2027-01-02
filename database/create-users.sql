-- Makes the two database users, their schemas and their rights. Run it once, as the administrator.
-- They have no password yet. Give them one outside SQL, because the database can write a statement into its log:
-- with \password in psql, or with Google's own command.
-- A user made the usual way at Google would get administrator rights, which neither of these needs.
CREATE ROLE server_app LOGIN;
CREATE ROLE server_migrations LOGIN;

-- The administrator at Google is no superuser and may only hand a schema to a role it belongs to.
GRANT server_migrations TO CURRENT_USER;

-- Notes which migrations ran. The server gets no rights here.
CREATE SCHEMA identity_migrations AUTHORIZATION server_migrations;

CREATE SCHEMA identity AUTHORIZATION server_migrations;
GRANT USAGE ON SCHEMA identity TO server_app;
ALTER DEFAULT PRIVILEGES FOR ROLE server_migrations IN SCHEMA identity
    GRANT DELETE, INSERT, SELECT, UPDATE ON TABLES TO server_app;
