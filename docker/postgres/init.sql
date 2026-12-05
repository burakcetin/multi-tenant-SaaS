-- Tek PostgreSQL veritabanı, servis başına ayrı schema ve ayrı kullanıcı.
-- Her servis sadece kendi schema'sına erişir; diğerinin tablolarını göremez.

CREATE ROLE expenses_svc LOGIN PASSWORD 'expenses_pwd';
CREATE ROLE notifications_svc LOGIN PASSWORD 'notifications_pwd';

CREATE SCHEMA expenses AUTHORIZATION expenses_svc;
CREATE SCHEMA notifications AUTHORIZATION notifications_svc;

-- public schema'yı kimse kullanmasın.
REVOKE ALL ON SCHEMA public FROM PUBLIC;
