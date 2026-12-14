-- Run once as a MySQL admin AFTER schema.sql. Change the password, then put the same one in config.ini.
CREATE USER IF NOT EXISTS 'cis_app'@'localhost' IDENTIFIED BY 'CHANGE_ME_STRONG_PASSWORD';
GRANT SELECT, INSERT, UPDATE, DELETE ON criminal_id.* TO 'cis_app'@'localhost';
FLUSH PRIVILEGES;
